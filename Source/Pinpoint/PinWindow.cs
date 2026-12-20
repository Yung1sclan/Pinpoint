using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

internal static class PinWindow
{
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int L,T,R,B; }
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct MonitorInfo
    {
        public int Size;
        public Rect Bounds, Work;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string Device;
    }
    delegate bool WindowCallback(IntPtr window, IntPtr context);
    delegate bool MonitorCallback(IntPtr monitor, IntPtr dc, ref Rect bounds, IntPtr context);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCallback callback, IntPtr data);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr w, int flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr w, int which);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w, int attribute, out int value, int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr w, StringBuilder text, int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr w, StringBuilder text, int size);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out Rect rect);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int Read(IntPtr w,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW",SetLastError=true)] static extern int Write(IntPtr w,int index,int value);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,int flags);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetLayeredWindowAttributes(IntPtr w,uint color,byte alpha,uint flags);
    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr w,out uint color,out byte alpha,out uint flags);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr w,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr w,int id);

    const int Style=-16, Extended=-20, Top=8, Transparent=0x20, Layered=0x80000, Frame=0xc40000;
    internal record Placement(string Monitor,int X,int Y,int Width,int Height);
    internal record Target(IntPtr Handle,uint Pid,string File,string Title,string Class)
    {
        public string Key => File.ToUpperInvariant();
        public string Name => Path.GetFileNameWithoutExtension(File);
        public bool Live => GetWindowThreadProcessId(Handle,out var current)!=0 && current==Pid && ClassName(Handle)==Class;
        public void Check()
        {
            if (!Live || IsHungAppWindow(Handle)) throw new IOException("This window is unavailable. Select another.");
        }
    }
    static string ClassName(IntPtr h)
    {
        var text=new StringBuilder(256);GetClassName(h,text,text.Capacity);return text.ToString();
    }
    internal static Target Identify(IntPtr h, bool sample=false)
    {
        if (h==0 || !IsWindowVisible(h) || IsHungAppWindow(h)) return null;
        GetWindowThreadProcessId(h,out var pid);
        if (sample ? pid!=Environment.ProcessId : pid==Environment.ProcessId) return null;
        if (!sample && (GetWindow(h,4)!=0 || (Read(h,Extended)&0x80)!=0 ||
            (DwmGetWindowAttribute(h,14,out int cloaked,4)==0 && cloaked!=0))) return null;
        var title=new StringBuilder(512);
        if (GetWindowText(h,title,title.Capacity)==0) return null;
        var cls=ClassName(h);
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "#32770" or "Shell_SecondaryTrayWnd") return null;
        try {
            using var proc=Process.GetProcessById((int)pid);
            string path=proc.MainModule?.FileName;
            return path==null?null:new Target(h,pid,path,title.ToString(),cls);
        } catch (Exception ex) when (ex is Win32Exception or ArgumentException or InvalidOperationException or NotSupportedException) { return null; }
    }
    public static List<Target> List()
    {
        var items=new List<Target>();
        EnumWindows((w,_)=>{ var item=Identify(w); if(item!=null) items.Add(item); return true; },0);
        return items;
    }
    static MonitorInfo Screen(IntPtr monitor)
    {
        var info=new MonitorInfo { Size=Marshal.SizeOf<MonitorInfo>() };
        Require(GetMonitorInfo(monitor,ref info));return info;
    }
    static void Require(bool ok)
    {
        if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    static void Normal(Target target)
    {
        target.Check();
        if(IsIconic(target.Handle)||IsZoomed(target.Handle))
            throw new IOException("Unminimise or unmaximise the window to change its position.");
    }
    public static Placement Location(Target target)
    {
        Normal(target);
        var monitor=Screen(MonitorFromWindow(target.Handle,2));
        Require(GetWindowRect(target.Handle,out var r));
        return new(monitor.Device,r.L-monitor.Work.L,r.T-monitor.Work.T,r.R-r.L,r.B-r.T);
    }
    public static void Move(Target target, Placement p)
    {
        Normal(target);
        var screen=Screen(MonitorFromWindow(target.Handle,2));
        var monitors=new List<IntPtr>();
        EnumDisplayMonitors(0,0,(IntPtr m, IntPtr dc, ref Rect r, IntPtr ctx)=>{monitors.Add(m);return true;},0);
        foreach(var handle in monitors){
            var info=Screen(handle);
            if(info.Device==p.Monitor){screen=info;break;}
        }
        var area=screen.Work;
        int width=Math.Clamp(p.Width,1,area.R-area.L), height=Math.Clamp(p.Height,1,area.B-area.T);
        int x=Math.Clamp(p.X,0,area.R-area.L-width), y=Math.Clamp(p.Y,0,area.B-area.T-height);
        Require(SetWindowPos(target.Handle,0,area.L+x,area.T+y,width,height,0x14));
    }

    internal record Look(bool Pinned,bool Bare,int Percent,bool Pass);
    // Record only the bits owned by Pinpoint. Other flags may change as the target runs.
    internal sealed class Edit
    {
        public readonly Target Item;
        readonly int frame,extended;
        readonly uint color,flags;
        readonly byte alpha;
        public readonly Look Original;
        public Look Current {get;private set;}
        public bool AlphaSupported {get;private set;}
        IntPtr H=>Item.Handle;

        public Edit(Target target)
        {
            Item=target;target.Check();
            frame=Read(H,Style)&Frame;
            extended=Read(H,Extended);
            alpha=255;
            AlphaSupported=(extended&Layered)==0 || GetLayeredWindowAttributes(H,out color,out alpha,out flags);
            Original=Current=new Look((extended&Top)!=0,frame==0,
                (flags&2)==0?100:(int)Math.Round(alpha*100.0/255),(extended&Transparent)!=0);
        }
        void Bits(int index,int mask,int value)
        {
            int before=Read(H,index),after=(before&~mask)|(value&mask);
            if(before!=after && Write(H,index,after)==0 && Marshal.GetLastWin32Error()!=0)
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        public void Set(Look next)
        {
            Item.Check();
            if(!AlphaSupported && (next.Percent!=Current.Percent || next.Pass!=Current.Pass))
                throw new IOException("This app draws its own transparent surface.");
            if(Current.Pass!=next.Pass || Current.Percent!=next.Percent){
                bool reset=next.Pass==Original.Pass && next.Percent==Original.Percent;
                int old=Read(H,Extended);
                int modifiers=reset?extended:Layered|(next.Pass?Transparent:0);
                Bits(Extended,Layered|Transparent,modifiers);
                try {
                    if((modifiers&Layered)!=0){
                        if((Read(H,Extended)&Layered)==0){
                            AlphaSupported=false;
                            throw new IOException("This app controls its own opacity. Try another window.");
                        }
                        byte level=(byte)Math.Round(Math.Clamp(next.Percent,15,100)*2.55);
                        Require(SetLayeredWindowAttributes(H,color,reset?alpha:level,reset?flags:flags|2));
                    }
                } catch { Bits(Extended,Layered|Transparent,old);throw; }
                Current=Current with { Pass=next.Pass, Percent=next.Percent };
            }
            if(next.Pinned!=Current.Pinned){
                Require(SetWindowPos(H,next.Pinned?-1:-2,0,0,0,0,0x13));
                Current=Current with { Pinned=next.Pinned };
            }
            if(next.Bare!=Current.Bare && frame!=0){
                Bits(Style,Frame,next.Bare?0:frame);
                Current=Current with { Bare=next.Bare };
                Require(SetWindowPos(H,0,0,0,0,0,0x37));
            }
        }
    }
}
