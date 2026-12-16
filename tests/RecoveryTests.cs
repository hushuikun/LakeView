using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Compiled only in Checks.exe. Use the real desktop, but send test messages
// exclusively to this instance. Never restart Explorer or change OS settings.
internal sealed partial class Wallpaper
{
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr wp,ref Rectangle rect);
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr process,int flags);

    static void RequireRecovery(bool success,string check)
    {
        if(!success) throw new Exception("Desktop recovery: "+check);
    }
    void Signal(int message,int code)
    {
        SendMessage(desktop.Handle,message,(IntPtr)code,IntPtr.Zero);
    }
    void Pump()
    {
        Application.DoEvents();
        clock.Restart();
        Tick(null,EventArgs.Empty);
        Application.DoEvents();
    }

    void AssertAttached(Rectangle[] monitors)
    {
        RequireRecovery(views.Count==monitors.Length && views.Select(v=>v.Monitor).SequenceEqual(monitors),"monitor count and bounds");
        foreach(var v in views)
        {
            int frames=v.Painted;
            v.Refresh();
            RequireRecovery(DesktopShell.Matches(v,host,v.Monitor) && v.Painted>frames,"attached and painting");
        }
    }

    internal static int CheckRecovery()
    {
        DesktopShell.EnableDpiScaling();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        using(var app=new Wallpaper(true,""))
        {
            app.timer.Stop();
            app.ExerciseRecovery();
        }
        return Environment.ExitCode;
    }

    void ExerciseRecovery()
    {
        var monitors=Screen.AllScreens.Select(s=>s.Bounds).ToArray();
        RequireRecovery(monitors.Length>0 && desktop.Taskbar!=0,"available desktop");
        Pump();
        AssertAttached(monitors);
        var state=game.Data;
        long cast=state.Start,due=state.Due;
        var stock=(int[])state.Stock.Clone();
        Signal(DesktopEvents.Session,DesktopEvents.Lock);
        Pump();
        int frames=views.Sum(v=>v.Painted);
        Signal(DesktopEvents.Power,DesktopEvents.Suspend);
        Signal(DesktopEvents.Power,DesktopEvents.AutomaticResume);
        Pump();
        RequireRecovery(desktop.Sleeping && views.All(v=>v.Paused) && frames==views.Sum(v=>v.Painted),"resume while locked");
        Signal(DesktopEvents.Session,DesktopEvents.Unlock);
        Pump();
        AssertAttached(monitors);
        Console.WriteLine("PASS: locked, suspended, resumed while locked, unlocked");

        var old=views.ToArray();
        host=IntPtr.Zero;
        EnsureDesktop(monitors,()=>IntPtr.Zero);
        RequireRecovery(views.Count==0 && old.All(v=>v.IsDisposed),"lost host released views");
        EnsureDesktop(monitors,()=>IntPtr.Zero);
        RequireRecovery(views.Count==0 && !closed,"missing host does not exit");
        Signal(desktop.Taskbar,0);
        Pump();
        AssertAttached(monitors);
        Console.WriteLine("PASS: unavailable host, retry and taskbar recovery");
        var one=monitors.Take(1).ToArray();
        EnsureDesktop(one,ResolveDesktop);
        AssertAttached(one);
        var resized=new[]{new Rectangle(one[0].Location,new Size(960,540))};
        EnsureDesktop(resized,ResolveDesktop);
        AssertAttached(resized);
        Signal(DesktopEvents.Display,0);
        Pump();
        AssertAttached(monitors);
        Console.WriteLine("PASS: simulated removal, size change and reconnect on {0} displays",monitors.Length);

        int baselineGdi=0,baselineUser=0;
        for(int i=1;i<=12;i++)
        {
            var previous=views.ToArray();
            if(i%2==0)
            {
                var suggested=new Rectangle(0,0,1200,675);
                SendMessage(desktop.Handle,DesktopEvents.Dpi,(IntPtr)(120|(120<<16)),ref suggested);
            }
            else Signal(desktop.Taskbar,0);
            RequireRecovery(desktop.Rebuild,"received display signal "+i);
            Pump();
            AssertAttached(monitors);
            RequireRecovery(previous.All(v=>v.IsDisposed),"old view disposed at cycle "+i);
            if(i==2 || i==6 || i==12)
            {
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                using(var process=Process.GetCurrentProcess())
                {
                    int gdi=GetGuiResources(process.Handle,0), user=GetGuiResources(process.Handle,1);
                    Console.WriteLine("cycle={0} GDI={1} USER={2} handles={3} privateMiB={4:F1} renderer={5}",
                        i,gdi,user,process.HandleCount,process.PrivateMemorySize64/1048576.0,views[0].Renderer);
                    if(i==2) { baselineGdi=gdi; baselineUser=user; }
                    RequireRecovery(gdi<=baselineGdi+6 && user<=baselineUser+6,"window resource growth");
                }
            }
        }
        RequireRecovery(game.Data==state && state.Start==cast && state.Due==due && stock.SequenceEqual(state.Stock),
            "fishing state unchanged");
        Console.WriteLine("PASS: 12 rebuilds, retained cast and bait");
    }
}
