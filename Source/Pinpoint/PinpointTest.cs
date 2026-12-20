using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using P = PinWindow;

partial class Desk
{
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint="CreateWindowExW", CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr PinSample(int ex,string cls,string title,int style,int x,int y,int width,int height,IntPtr owner,IntPtr menu,IntPtr module,IntPtr data);
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint="DestroyWindow")]
    static extern bool DestroyPinSample(IntPtr window);

    async Task TestPinpoint(Action<bool,string> check)
    {
        var hwnd=new WindowInteropHelper(this).Handle;
        foreach(var (id,key,label) in new[]{(PinChoose,0x50u,"Ctrl + Alt + P"),(PinReset,0x55u,"Ctrl + Alt + U")})
        {
            if(P.RegisterHotKey(hwnd,id,0x4003,key))check(P.UnregisterHotKey(hwnd,id),label+" registered and released");
            else check(true,label+" already reserved");
        }
        var sample=new Window{Title="Preview window",ShowActivated=false,ShowInTaskbar=false,
            Width=320,Height=220,Left=-14000,Top=-14000,WindowStartupLocation=WindowStartupLocation.Manual};
        IntPtr child=0;
        try{
            sample.Show();
            await Task.Yield();
            // WPF owns its layered flags. Use an owned native test surface for the style round-trip.
            child=PinSample(0x08000080,"STATIC","Preview window",0x10cf0000,-14000,-14000,300,180,new WindowInteropHelper(sample).Handle,0,0,0);
            pinTarget=P.Identify(child,true);
            check(pinTarget!=null,"Disposable window identified");
            var edit=WindowEdit(pinTarget);
            var original=edit.Original;
            edit.Set(original with {Pinned=true,Percent=65,Pass=true,Bare=true});
            var now=new P.Edit(pinTarget).Original;
            check(now.Pinned && now.Pass && now.Bare && now.Percent==65,"Pin, transparency, borderless and click-through applied");
            pinResetKey=true;
            ResetPins();
            check(new P.Edit(pinTarget).Original==original,"Reset restored original native flags");
            sample.Hide();
            var placement=P.Location(pinTarget) with {X=40,Y=40};
            P.Move(pinTarget,placement);
            var result=P.Location(pinTarget);
            check(result.X==40 && result.Y==40,"Position restored on work area");
            SavePin(pinTarget.Key,new PinRule(result,original));
            var saved=JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string,PinRule>>(File.ReadAllText(pinFile));
            check(saved[pinTarget.Key].Position==result,"Rule and monitor position persisted");
            SavePin(pinTarget.Key,null);
            check(!pinRules.ContainsKey(pinTarget.Key),"Rule removed");
            pinTarget=pinTarget with {File="Sample app.exe"};
            DrawPin();
        }finally{
            if(child!=0)DestroyPinSample(child);
            sample.Close();
            if(File.Exists(pinFile))File.Delete(pinFile);
        }
    }
}
