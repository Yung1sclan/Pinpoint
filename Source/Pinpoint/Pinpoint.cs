using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using P = PinWindow;

partial class Desk
{
    record PinRule(P.Placement Position,P.Look Appearance);
    Dictionary<string,PinRule> pinRules = new();
    readonly Dictionary<IntPtr,P.Edit> pinEdits = new();
    readonly Dictionary<IntPtr,uint> pinSeen = new();
    readonly StackPanel pinPage = new();
    string pinFile;
    P.Target pinTarget;
    bool pinChooseKey, pinResetKey, pinPicking;
    const int PinChoose=631, PinReset=632;

    void Pinpoint()
    {
        Width=Math.Min(690,SystemParameters.WorkArea.Width);
        Height=Math.Min(612,SystemParameters.WorkArea.Height);
        pinFile=testing ? Path.Combine(Path.GetTempPath(),"pinpoint-"+Guid.NewGuid()+".json")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Interrupted","Pinpoint","rules.json");
        Bottom(Pair(status,Btn("Reset all",ResetPins)));
        Scroll(pinPage);
        PinStatus("Closing Pinpoint restores window styles.");
        if(testing)return;
        try {
            if(File.Exists(pinFile)) pinRules=JsonSerializer.Deserialize<Dictionary<string,PinRule>>(File.ReadAllText(pinFile))??new();
        } catch(Exception e){PinStatus(e.Message,true);}
        var poll=new DispatcherTimer { Interval=TimeSpan.FromSeconds(3) };
        IntPtr hwnd=0;
        Loaded+=(_,_)=>{
            hwnd=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(PinKey);
            pinChooseKey=P.RegisterHotKey(hwnd,PinChoose,0x4003,0x50);
            pinResetKey=P.RegisterHotKey(hwnd,PinReset,0x4003,0x55);
            if(!pinResetKey)PinStatus("Ctrl + Alt + U unavailable. Click-through disabled.",true);
            else if(!pinChooseKey)PinStatus("Ctrl + Alt + P unavailable. Use Choose window.",true);
            pinTarget=P.List().FirstOrDefault();
            DrawPin();
            PollPins();
            poll.Start();
        };
        poll.Tick+=(_,_)=>PollPins();
        Closing+=(_,e)=>{
            if(!UndoPinChanges() && MessageBox.Show(this,"A window could not be reset. Close anyway?","Pinpoint",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)e.Cancel=true;
        };
        Closed+=(_,_)=>{
            poll.Stop();
            if(pinChooseKey)P.UnregisterHotKey(hwnd,PinChoose);
            if(pinResetKey)P.UnregisterHotKey(hwnd,PinReset);
        };
    }
    IntPtr PinKey(IntPtr hwnd,int message,IntPtr key,IntPtr data,ref bool handled)
    {
        if(message!=0x312 || ((int)key!=PinChoose && (int)key!=PinReset))return 0;
        handled=true;
        if((int)key==PinReset)ResetPins();
        else{
            var item=P.Identify(P.GetForegroundWindow());
            if(item!=null) {pinTarget=item;DrawPin();}
            else ChoosePin();
        }
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        Activate();Topmost=true;Topmost=false;
        return 0;
    }
    void PinStatus(string text,bool error=false)
    {
        status.Text=text;status.ToolTip=text;status.Foreground=error?red:soft;
    }
    void PinTry(Action operation)
    {
        try {operation();}
        catch(Exception ex){PinStatus(ex.Message,true);}
    }
    P.Edit WindowEdit(P.Target target)
    {
        if(pinEdits.TryGetValue(target.Handle,out var edit) && edit.Item.Live)return edit;
        return pinEdits[target.Handle]=new P.Edit(target);
    }
    void PollPins()
    {
        foreach(var e in pinEdits.Values.ToArray()) if(!e.Item.Live)pinEdits.Remove(e.Item.Handle);
        if(pinTarget!=null&&!pinTarget.Live){pinTarget=null;if(!pinPicking)DrawPin();}
        if(!pinRules.Values.Any(r=>r.Appearance!=null))return;
        foreach(var h in pinSeen.Keys.ToArray()) if(!pinEdits.ContainsKey(h))pinSeen.Remove(h);
        foreach(var item in P.List()){
            if(!pinRules.TryGetValue(item.Key,out var rule) || rule.Appearance==null)continue;
            if(pinSeen.TryGetValue(item.Handle,out var id)&&id==item.Pid)continue;
            pinSeen[item.Handle]=item.Pid;
            PinTry(()=>{
                var edit=WindowEdit(item);
                edit.Set(rule.Appearance with { Pass=edit.Original.Pass });
                if(rule.Position!=null)P.Move(item,rule.Position);
                if(item.Handle==pinTarget?.Handle && !pinPicking)DrawPin();
            });
        }
    }
    void SavePin(string key,PinRule rule)
    {
        var saved=new Dictionary<string,PinRule>(pinRules);
        if(rule==null || (rule.Appearance==null && rule.Position==null))saved.Remove(key);
        else saved[key]=rule;
        Directory.CreateDirectory(Path.GetDirectoryName(pinFile));
        File.WriteAllText(pinFile+".tmp",JsonSerializer.Serialize(saved));
        File.Move(pinFile+".tmp",pinFile,true);
        pinRules=saved;
    }
    bool UndoPinChanges()
    {
        bool ok=true;
        foreach(var edit in pinEdits.Values){
            if(!edit.Item.Live || edit.Current==edit.Original)continue;
            try{edit.Set(edit.Original);}catch{ok=false;}
        }
        return ok;
    }
    void ResetPins()
    {
        var ok=UndoPinChanges();
        PinStatus(ok?"Window styles reset. Saved rules kept.":"Some windows could not be reset. Retry when responsive.",!ok);
        DrawPin();
    }
    void ChoosePin()
    {
        pinPicking=true;
        pinPage.Children.Clear();
        pinPage.Children.Add(Pair(Label("Choose a window",24,white,true),Row(Btn("Refresh",ChoosePin),Btn("Back",DrawPin))));
        var list=P.List();
        if(list.Count==0)pinPage.Children.Add(Label("Open another application first.",15,soft));
        foreach(var item in list){
            var title=Label(item.Title,14,soft);title.ToolTip=item.Title;
            var line=Box(Pair(Column(Label(item.Name,16,white,true),title),Btn("Select",()=>{pinTarget=item;DrawPin();},pinTarget?.Handle==item.Handle)),11);
            line.Margin=new Thickness(0,9,0,0);pinPage.Children.Add(line);
        }
    }
    void SavedPins()
    {
        pinPicking=true;
        pinPage.Children.Clear();
        pinPage.Children.Add(Pair(Label("Saved apps",24,white,true),Btn("Back",DrawPin)));
        foreach(var pair in pinRules){
            var note=Label(pair.Key,13,soft);note.ToolTip=pair.Key;
            string detail=pair.Value.Appearance==null?"Position":pair.Value.Position==null?"Auto style":"Auto style and position";
            var card=Box(Pair(Column(Label(Path.GetFileNameWithoutExtension(pair.Key),16,white,true),note),
                Row(Label(detail,14,soft),Btn("Forget",()=>PinTry(()=>{
                    SavePin(pair.Key,null);
                    if(pinRules.Count==0)DrawPin();else SavedPins();
                })))));
            card.Margin=new Thickness(0,10,0,0);pinPage.Children.Add(card);
        }
    }
    void DrawPin()
    {
        pinPicking=false;
        pinPage.Children.Clear();
        var item=pinTarget;
        var saved=Btn("Saved apps",SavedPins);saved.IsEnabled=pinRules.Count>0;
        var headline=Label(item?.Name??"Select a window",24,white,true);
        var title=Label(item?.Title??"Switch to an app and press Ctrl + Alt + P.",14,soft);title.ToolTip=title.Text;
        var headingRow=Pair(Column(headline,title),Row(saved,Btn("Choose window",ChoosePin,true)));
        headingRow.Margin=new Thickness(0,0,0,16);
        pinPage.Children.Add(headingRow);
        if(item==null)return;
        PinTry(()=>{
            var edit=WindowEdit(item);
            var rule=pinRules.GetValueOrDefault(item.Key)??new PinRule(null,null);
            Button Toggle(string text,bool enabled,Func<P.Look,P.Look> change){
                var b=Btn(text,()=>PinTry(()=>{
                    edit.Set(change(edit.Current));
                    PinStatus(edit.Current.Pass?"Ctrl + Alt + U restores mouse input.":"Window style updated.");
                    DrawPin();
                }),enabled);
                b.HorizontalAlignment=HorizontalAlignment.Stretch;
                return b;
            }
            var pin=Toggle("Always on top",edit.Current.Pinned,x=>x with {Pinned=!x.Pinned});
            var frame=Toggle("Borderless",edit.Current.Bare,x=>x with {Bare=!x.Bare});
            frame.IsEnabled=!edit.Original.Bare;
            var pass=Toggle("Click-through",edit.Current.Pass,x=>x with {Pass=!x.Pass});
            pass.IsEnabled=pinResetKey && edit.AlphaSupported && !edit.Original.Pass;
            var controls=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(-5,0,0,10)};
            controls.Children.Add(pin);controls.Children.Add(frame);controls.Children.Add(pass);
            var percent=Label(edit.Current.Percent+"%",15,lime,true);percent.Width=60;percent.TextAlignment=TextAlignment.Right;
            var opacity=new Slider {Template=volumeTemplate,Minimum=15,Maximum=100,Value=edit.Current.Percent,IsMoveToPointEnabled=true,
                IsSnapToTickEnabled=true,SmallChange=1,LargeChange=5,Height=34,IsEnabled=edit.AlphaSupported,Margin=new Thickness(20,0,0,0)};
            opacity.ValueChanged+=(_,_)=>{
                try{
                    edit.Set(edit.Current with {Percent=(int)opacity.Value});
                    percent.Text=edit.Current.Percent+"%";
                }catch(Exception ex){
                    PinStatus(ex.Message,true);
                    opacity.IsEnabled=false;
                    pass.IsEnabled=false;
                    opacity.Value=edit.Current.Percent;
                }
            };
            var slider=new DockPanel();
            slider.Children.Add(Label("Opacity",16,white,true));slider.Children.Add(Pair(opacity,percent));
            pinPage.Children.Add(Box(Column(controls,slider)));
            var position=rule.Position;
            var summary=position==null?"Save this window’s size and monitor.":$"{position.Width} × {position.Height}   ·   {position.Monitor.Split('\\').Last()}    ({position.X}, {position.Y})";
            var move=Btn("Restore",()=>PinTry(()=>{P.Move(item,position);PinStatus("Position restored.");}));
            move.IsEnabled=position!=null;
            pinPage.Children.Add(Box(Pair(Column(Label("Position",17,white,true),Label(summary,14,soft)),Row(
                Btn("Save",()=>PinTry(()=>{SavePin(item.Key,rule with {Position=P.Location(item)});DrawPin();PinStatus("Position saved for this app.");})),move))));
            bool automatic=rule.Appearance!=null;
            void Remember(bool keep)=>PinTry(()=>{
                SavePin(item.Key,rule with {Appearance=keep?edit.Current with {Pass=false}:null});
                pinSeen[item.Handle]=item.Pid;
                DrawPin();PinStatus(keep?"Rule saved. Click-through stays manual.":"Automatic styling off.");
            });
            var update=Btn("Update",()=>Remember(true));update.Visibility=automatic?Visibility.Visible:Visibility.Collapsed;
            pinPage.Children.Add(Box(Pair(Column(Label("Apply to new windows",17,white,true),
                Label("Use this style and saved position for this app.",14,soft)),Row(update,Btn(automatic?"Disable":"Enable",()=>Remember(!automatic),automatic)))));
            var reset=Btn("Reset window",()=>PinTry(()=>{edit.Set(edit.Original);DrawPin();PinStatus("Original window style restored.");}));
            pinPage.Children.Add(Pair(Label("Ctrl + Alt + P    Pick window       Ctrl + Alt + U    Reset all",14,soft),reset));
        });
    }
}
