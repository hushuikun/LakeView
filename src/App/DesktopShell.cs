using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("湖光")]
[assembly: System.Reflection.AssemblyProduct("湖光")]

internal static class DesktopShell
{
    private const int StyleIndex = -16;
    private const int Child = 0x40000000;
    private const int Popup = unchecked((int)0x80000000);
    private const uint NoActivate = 0x10;
    private static readonly IntPtr Top = IntPtr.Zero;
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

    internal static IntPtr FindHost()
    {
        IntPtr result = IntPtr.Zero;
        EnumWindows(delegate(IntPtr window, IntPtr parameter) {
            var name = new StringBuilder(40);
            GetClassName(window, name, name.Capacity);
            if (name.ToString() != "Progman" && name.ToString() != "WorkerW") return true;
            var view = FindWindowEx(window, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (view == IntPtr.Zero || FindWindowEx(view, IntPtr.Zero, "SysListView32", null) == IntPtr.Zero) return true;
            result = view;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    internal static bool Ready(IntPtr host)
    {
        if(host==IntPtr.Zero || !IsWindowVisible(host)) return false;
        var name=new StringBuilder(32);
        return GetClassName(host,name,name.Capacity)>0 && name.ToString()=="WorkerW" &&
            FindWindowEx(host,IntPtr.Zero,"SHELLDLL_DefView",null)==IntPtr.Zero;
    }

    internal static bool Attached(Form view, IntPtr host)
    {
        return !view.IsDisposed && view.IsHandleCreated && IsWindow(view.Handle) && GetParent(view.Handle)==host;
    }

    internal static IntPtr FindWallpaperHost(IntPtr icons)
    {
        // Explorer creates a WorkerW behind the icon view when its wallpaper layer is requested.
        var manager = FindWindow("Progman", null);
        if (manager == IntPtr.Zero || icons == IntPtr.Zero) return IntPtr.Zero;
        IntPtr ignored;
        SendMessageTimeout(manager, 0x052C, IntPtr.Zero, IntPtr.Zero, 2, 1000, out ignored);
        var nested = NextWallpaperWorker(manager, IntPtr.Zero);
        return nested != IntPtr.Zero ? nested : NextWallpaperWorker(IntPtr.Zero, GetParent(icons));
    }

    private static IntPtr NextWallpaperWorker(IntPtr parent, IntPtr after)
    {
        var primary=Screen.PrimaryScreen;
        if(primary==null) return IntPtr.Zero;
        while ((after = FindWindowEx(parent, after, "WorkerW", null)) != IntPtr.Zero)
        {
            Rectangle bounds;
            if (IsWindowVisible(after) && FindWindowEx(after, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero &&
                GetClientRect(after, out bounds) && bounds.Width >= primary.Bounds.Width / 2 &&
                bounds.Height >= primary.Bounds.Height / 2) return after;
        }
        return IntPtr.Zero;
    }

    internal static void Attach(Form window, IntPtr shellView)
    {
        if (shellView == IntPtr.Zero) throw new InvalidOperationException(Ui.S("app.noDesktop"));
        IntPtr handle = window.Handle;
        SetWindowLong(handle, StyleIndex, (GetWindowLong(handle, StyleIndex) & ~Popup) | Child);
        SetParent(handle, shellView);
        if (GetParent(handle) != shellView) throw new Win32Exception(Ui.S("app.attachError"));

    }

    [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr window, ref Point point);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);

    internal static void Place(Form window, IntPtr host, Rectangle bounds)
    {
        Point origin = bounds.Location;
        if(!ScreenToClient(host, ref origin)) throw new Win32Exception(Ui.S("app.sizeError"));
        if (!SetWindowPos(window.Handle, Top, origin.X, origin.Y, bounds.Width, bounds.Height, NoActivate))
            throw new Win32Exception(Ui.S("app.sizeError"));
    }

    internal static bool Matches(Form window, IntPtr host, Rectangle bounds)
    {
        return window.IsHandleCreated && GetParent(window.Handle) == host &&
            window.PointToScreen(Point.Empty) == bounds.Location && window.ClientSize == bounds.Size &&
            IsWindowVisible(window.Handle);
    }

    internal static bool InFrontOfRoom(Form window, IntPtr host)
    {
        IntPtr room = FindWindowEx(host, IntPtr.Zero, null, "赛博绿植 · 桌面场景");
        if (room == IntPtr.Zero) return true;
        for (IntPtr h = GetWindow(window.Handle, 3); h != IntPtr.Zero; h = GetWindow(h, 3))
            if (room == h) return false;
        return true;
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
