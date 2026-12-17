using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("四时闲钓 · Four Seasons Fishing")]
[assembly: System.Reflection.AssemblyProduct("四时闲钓 · Four Seasons Fishing")]

[assembly: System.Reflection.AssemblyVersion(AppVersion.Number)]
[assembly: System.Reflection.AssemblyFileVersion(AppVersion.Number + ".0")]
[assembly: System.Reflection.AssemblyInformationalVersion(AppVersion.Number)]

internal static class AppVersion
{
    internal const string Number = "0.6.0";
}

// Keep all three HWNDs. Explorer can replace the wallpaper or icon layer
// without replacing Progman, including during a theme or display change.
internal sealed class DesktopHost
{
    internal readonly IntPtr Parent, Icons, Worker;
    internal bool Raised { get { return Parent!=Worker; } }
    internal DesktopHost(IntPtr parent,IntPtr icons,IntPtr worker)
    {
        Parent=parent; Icons=icons; Worker=worker;
    }
}

internal static class DesktopShell
{
    const int ExtendedStyle=-20, Layered=0x80000, NoRedirection=0x200000;
    [DllImport("user32.dll",SetLastError=true)] private static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
    [DllImport("user32.dll")] private static extern bool GetLayeredWindowAttributes(IntPtr h,out uint key,out byte alpha,out uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    private const int StyleIndex = -16;
    private const int Child = 0x40000000;
    private const int Popup = unchecked((int)0x80000000);
    private const uint NoActivate = 0x10;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string className, string title);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr window);
    private const uint SetDesktopWallpaper = 0x0014;
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SystemParametersInfo(uint action, uint value, IntPtr data, uint flags);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rectangle bounds);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wp, IntPtr lp, uint flags, uint timeout, out IntPtr result);

    private delegate bool WindowVisitor(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowVisitor callback, IntPtr parameter);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetParent(IntPtr window, IntPtr parent);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong(IntPtr window, int index, int value);
    [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr window);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

    [DllImport("user32.dll")] private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    internal static void EnableDpiScaling()
    {
        // Child HWNDs use Explorer's coordinate space, including on scaled secondary monitors.
        var host = FindHost();
        if (host != IntPtr.Zero)
        {
            try
            {
                if (SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(host)) != IntPtr.Zero) return;
            }
            catch (EntryPointNotFoundException) { }
        }
        SetProcessDPIAware();
    }

    private static bool SameShell(IntPtr a,IntPtr b)
    {
        int first,second;
        return a!=IntPtr.Zero && b!=IntPtr.Zero && GetWindowThreadProcessId(a,out first)!=0 &&
            GetWindowThreadProcessId(b,out second)!=0 && first==second;
    }

    private static IntPtr Manager()
    {
        var shell=GetShellWindow();
        var name=new StringBuilder(40);
        if(shell!=IntPtr.Zero && GetClassName(shell,name,name.Capacity)>0 && name.ToString()=="Progman") return shell;
        var manager=FindWindow("Progman",null);
        return shell==IntPtr.Zero || SameShell(manager,shell) ? manager : IntPtr.Zero;
    }

    internal static IntPtr FindHost()
    {
        var manager=Manager();
        if(manager==IntPtr.Zero) return IntPtr.Zero;
        var direct=FindWindowEx(manager,IntPtr.Zero,"SHELLDLL_DefView",null);
        if(Visible(manager) && SameShell(manager,direct)) return direct;
        IntPtr result = IntPtr.Zero;
        EnumWindows(delegate(IntPtr window, IntPtr parameter) {
            var name = new StringBuilder(40);
            GetClassName(window, name, name.Capacity);
            if (name.ToString() != "WorkerW" || !SameShell(manager,window) || !Visible(window)) return true;
            var view = FindWindowEx(window, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (!SameShell(manager,view)) return true;
            result = view;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    internal static bool IsRaised(IntPtr manager,IntPtr icons)
    {
        return manager!=IntPtr.Zero && icons!=IntPtr.Zero && GetParent(icons)==manager &&
            ((GetWindowLong(manager,ExtendedStyle)&NoRedirection)!=0 ||
             (GetWindowLong(icons,ExtendedStyle)&Layered)!=0);
    }

    internal static bool Ready(DesktopHost host)
    {
        if(host==null || !Visible(host.Parent) || !Visible(host.Worker) || !IsWindow(host.Icons)) return false;
        var current=Locate(Manager(),FindHost());
        return current!=null && current.Parent==host.Parent && current.Worker==host.Worker && current.Icons==host.Icons;
    }

    internal static bool Attached(Form view, DesktopHost host)
    {
        return host!=null && !view.IsDisposed && view.IsHandleCreated && IsWindow(view.Handle) &&
            GetParent(view.Handle)==host.Parent && (GetWindowLong(view.Handle,StyleIndex)&Child)!=0;
    }

    internal static DesktopHost FindWallpaperHost()
    {
        var manager=Manager();
        if(manager==IntPtr.Zero) return null;
        // A raised desktop can have a WorkerW before the icon surface is
        // transparent. Request composition once per attach, not on each poll.
        IntPtr ignored;
        bool responded=SendMessageTimeout(manager,0x052C,IntPtr.Zero,IntPtr.Zero,2,500,out ignored)!=IntPtr.Zero;
        // Explorer can move or recreate the icon view during this request.
        manager=Manager();
        var icons=FindHost();
        var current=Locate(manager,icons);
        if(current!=null || !responded || !SameShell(manager,icons)) return current;
        // Some shells need an explicit request to create the wallpaper layer.
        SendMessageTimeout(manager,0x052C,(IntPtr)0xD,(IntPtr)1,2,500,out ignored);
        return Locate(Manager(),FindHost());
    }

    internal static string Diagnostics()
    {
        var manager=Manager();
        var icons=FindHost();
        return String.Format("windows={0} Progman={1} ex={2:X} icons={3} ex={4:X} raised={5}",
            Environment.OSVersion.Version,manager,GetWindowLong(manager,ExtendedStyle),
            icons,GetWindowLong(icons,ExtendedStyle),IsRaised(manager,icons));
    }

    internal static DesktopHost Locate(IntPtr manager,IntPtr icons)
    {
        if(!SameShell(manager,icons)) return null;
        var parent=GetParent(icons);
        if(!Visible(parent)) return null;
        var nested=NextWallpaperWorker(manager,manager,parent==manager ? icons : IntPtr.Zero);
        if(IsRaised(manager,icons))
        {
            if(nested==IntPtr.Zero || !Above(icons,nested)) return null;
            return new DesktopHost(manager,icons,nested);
        }
        var worker=nested!=IntPtr.Zero ? nested : NextWallpaperWorker(manager,IntPtr.Zero,parent);
        return worker==IntPtr.Zero ? null : new DesktopHost(worker,icons,worker);
    }

    private static IntPtr NextWallpaperWorker(IntPtr manager,IntPtr parent,IntPtr after)
    {
        var primary=Screen.PrimaryScreen;
        if(primary==null) return IntPtr.Zero;
        for(int i=0;i<256 && (after=FindWindowEx(parent,after,"WorkerW",null))!=IntPtr.Zero;i++)
        {
            Rectangle bounds;
            if (SameShell(manager,after) && IsWindowVisible(after) &&
                FindWindowEx(after,IntPtr.Zero,"SHELLDLL_DefView",null)==IntPtr.Zero &&
                GetClientRect(after,out bounds) && bounds.Width>=primary.Bounds.Width/2 &&
                bounds.Height>=primary.Bounds.Height/2) return after;
        }
        return IntPtr.Zero;
    }

    internal static void Attach(Form window, DesktopHost host)
    {
        IntPtr handle=window.Handle;
        SetWindowLong(handle,StyleIndex,(GetWindowLong(handle,StyleIndex)&~Popup)|Child);
        SetParent(handle,host.Parent);
        if(!Attached(window,host)) throw new Win32Exception(Ui.S("app.attachError"));
        if(host.Raised)
        {
            SetWindowLong(handle,ExtendedStyle,GetWindowLong(handle,ExtendedStyle)|Layered|0x08000000|0x20);
            if(!SetLayeredWindowAttributes(handle,0,255,2)) throw new Win32Exception(Ui.S("app.attachError"));
        }
    }

    [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr window, ref Point point);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);

    internal static void Place(Form window, DesktopHost host, Rectangle bounds,bool show=true)
    {
        Point origin=bounds.Location;
        if(!Attached(window,host) || !ScreenToClient(host.Parent,ref origin))
            throw new Win32Exception(Ui.S("app.sizeError"));
        var after=host.Raised ? host.Icons : IntPtr.Zero;
        if(host.Raised && (GetParent(after)!=host.Parent || !Above(after,host.Worker)))
            throw new Win32Exception(Ui.S("app.attachError"));
        const uint FrameChanged=0x20, Show=0x40;
        if(!SetWindowPos(window.Handle,after,origin.X,origin.Y,bounds.Width,bounds.Height,
            NoActivate|FrameChanged|(show ? Show : 0)))
            throw new Win32Exception(Ui.S("app.sizeError"));
    }

    // Bounded walk: a concurrently recreated shell must never hang the UI.
    internal static bool Above(IntPtr upper, IntPtr lower)
    {
        if(upper==IntPtr.Zero || lower==IntPtr.Zero || upper==lower) return false;
        for(int i=0;i<256;i++)
        {
            lower=GetWindow(lower,3); // GW_HWNDPREV
            if(lower==IntPtr.Zero) return false;
            if(lower==upper) return true;
        }
        return false;
    }

    internal static bool Matches(Form window, DesktopHost host, Rectangle bounds)
    {
        if(!Attached(window,host) || !IsWindowVisible(window.Handle) ||
            window.PointToScreen(Point.Empty)!=bounds.Location || window.ClientSize!=bounds.Size) return false;
        if(!host.Raised) return true;
        byte alpha; uint key,flags;
        return Above(host.Icons,window.Handle) && Above(window.Handle,host.Worker) &&
            GetLayeredWindowAttributes(window.Handle,out key,out alpha,out flags) && (flags&2)!=0 && alpha==255;
    }

    internal static bool InFrontOfRoom(Form window, DesktopHost host)
    {
        IntPtr room = FindWindowEx(host.Parent, IntPtr.Zero, null, "赛博绿植 · 桌面场景");
        return room==IntPtr.Zero || !Above(room,window.Handle);
    }

    // The plant is a separate child above the wallpaper. Only touch the known
    // canvas in the icon host. Keep its simulation and tray controller alive.
    internal static IntPtr Plant()
    {
        var icons = FindHost();
        if (icons == IntPtr.Zero) return IntPtr.Zero;
        var canvas = FindWindowEx(icons, IntPtr.Zero, null, "赛博绿植 · 触碰叶片");
        int id;
        if (canvas == IntPtr.Zero || GetWindowThreadProcessId(canvas, out id) == 0) return IntPtr.Zero;
        try
        {
            using (var process = Process.GetProcessById(id))
                return process.ProcessName == "CyberPlants" ? canvas : IntPtr.Zero;
        }
        catch (ArgumentException) { return IntPtr.Zero; }
        catch (InvalidOperationException) { return IntPtr.Zero; }
    }

    internal static bool Visible(IntPtr h) { return h != IntPtr.Zero && IsWindowVisible(h); }
    internal static void PlantVisible(IntPtr h, bool visible)
    {
        if (h != IntPtr.Zero && h == Plant()) ShowWindowAsync(h, visible ? 4 : 0);
    }

    internal static void RefreshWallpaper()
    {
        SystemParametersInfo(SetDesktopWallpaper, 0, IntPtr.Zero, 0);
    }
}
