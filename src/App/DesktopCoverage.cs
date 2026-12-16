using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

// Inspect window geometry only. Never read terminal titles, buffers or settings.
internal static class DesktopCoverage
{
    internal enum State { Visible, Terminal, Covered }
    internal struct Window
    {
        internal readonly Rectangle Bounds;
        internal readonly bool Maximized, Terminal;
        internal Window(Rectangle bounds, bool maximized, string name)
        {
            Bounds=bounds;
            Maximized=maximized;
            Terminal=name=="CASCADIA_HOSTING_WINDOW_CLASS" || name=="ConsoleWindowClass";
        }
    }

    // Windows are in front-to-back order. A maximized window can extend a few
    // pixels onto a neighbouring display, including on mixed-DPI desktops.
    internal static State Evaluate(Rectangle monitor, Rectangle work, List<Window> windows)
    {
        foreach(var window in windows)
        {
            Rectangle bounds=window.Bounds;
            if(!monitor.IntersectsWith(bounds)) continue;
            if(window.Maximized && !monitor.Contains(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2))
                continue;
            if(window.Terminal) return State.Terminal;
            if(bounds.Contains(monitor) || (window.Maximized && work.Width>0 && work.Height>0 && bounds.Contains(work)))
                return State.Covered;
        }
        return State.Visible;
    }

    const int ExtendedFrameBounds=9, Cloaked=14, ExtendedStyle=-20;
    const int Layered=0x80000, Transparent=0x20, ToolWindow=0x80, NoActivate=0x8000000;
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { internal int Left, Top, Right, Bottom; }
    delegate bool Visitor(IntPtr h,IntPtr unused);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visitor visitor, IntPtr unused);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int length);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h,int index);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out Rect value,int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out int value,int size);

    internal static List<Window> Snapshot()
    {
        var result=new List<Window>();
        var name=new StringBuilder(128);
        bool ok=EnumWindows(delegate(IntPtr h, IntPtr unused) {
            int hidden;
            Rect r;
            if(!IsWindowVisible(h) || IsIconic(h) ||
                DwmGetWindowAttribute(h,Cloaked,out hidden,4)!=0 || hidden!=0 ||
                DwmGetWindowAttribute(h,ExtendedFrameBounds,out r,16)!=0 || r.Right<=r.Left || r.Bottom<=r.Top ||
                GetClassName(h,name,name.Capacity)==0) return true;
            string cls=name.ToString();
            if(cls=="WorkerW" || cls=="Progman" || cls=="Shell_TrayWnd" || cls=="Shell_SecondaryTrayWnd") return true;
            var window=new Window(Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom),IsZoomed(h),cls);
            // Terminal may use composition transparency without the layered style.
            // Keep the exception even when it is layered or not the foreground app.
            if(!window.Terminal && (GetWindowLongW(h,ExtendedStyle)&(Layered|Transparent|ToolWindow|NoActivate))!=0)
                return true;
            result.Add(window);
            return true;
        },IntPtr.Zero);
        if(!ok) result.Clear();
        return result;
    }
}
