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
            app.ExerciseLanding();
        }
        return Environment.ExitCode;
    }

    // Use only test views. Rotate the protected display without changing the
    // user's windows, power plan, preference files or physical monitor layout.
    void ExerciseCoverage()
    {
        var options=new RenderOptions { FrameLimit=24 };
        for(int i=0;i<views.Count;i++)
        {
            foreach(var v in views)
            {
                v.SetCoverage(DesktopCoverage.State.Visible);
                v.SetCoverage(DesktopCoverage.State.Covered);
                RequireRecovery(!v.Paused,"ignore a transient occlusion");
                v.SetCoverage(DesktopCoverage.State.Covered);
                int before=v.Painted;
                v.Refresh();
                RequireRecovery(v.Paused && v.Painted==before,"covered screen stops painting");
            }
            for(int j=0;j<views.Count;j++)
            {
                var v=views[j];
                bool terminal=i==j;
                v.SetCoverage(terminal ? DesktopCoverage.State.Terminal : DesktopCoverage.State.Visible);
                v.Configure(options,PowerLineStatus.Offline);
                RequireRecovery(!v.Paused && v.Terminal==terminal && v.Saving!=terminal &&
                    v.Quality==(terminal ? RenderQuality.High : RenderQuality.Economy),"battery quality per display");
                int before=v.Painted;
                double delay=v.Step(100.0+i,false,options,true);
                RequireRecovery(Math.Abs(delay-(terminal ? 1.0/24 : .125))<.000001,"per-display frame deadline");
                v.Refresh();
                RequireRecovery(v.Painted>before,"uncovered screen paints again");
                v.SetCoverage(DesktopCoverage.State.Visible);
                v.Configure(options,PowerLineStatus.Online);
                RequireRecovery(!v.Saving && !v.Terminal && v.Quality==RenderQuality.High,"restore AC quality");
            }
        }
        Console.WriteLine("PASS: transient and full occlusion, Terminal protection, battery to AC on {0} displays",views.Count);

        // Each view was stepped with wildlife disabled above. Start one
        // visitor, then check the next frame deadline on every display.
        options.FrameLimit=0;
        views[0].Animation.Begin(Motion.Visitor.Flock,200);
        foreach(var v in views)
        {
            double delay=v.Step(200,true,options,false);
            double expected=v==views[0] ? .042 : v.Accelerated ? .075 : .160;
            RequireRecovery(Math.Abs(delay-expected)<.000001,"wildlife only accelerates its own display");
            delay=v.Step(201,true,options,true);
            RequireRecovery(Math.Abs(delay-.042)<.000001,"shared motion accelerates every display");
        }
        Console.WriteLine("PASS: independent automatic wildlife cadence and shared weather/bite cadence");
    }

    void ExerciseLanding()
    {
        var data=game.Data;
        long due=data.Due;
        var stock=(int[])data.Stock.Clone();
        previewCatch.PerformClick();
        Application.DoEvents();
        RequireRecovery(catchShow!=null && catchShow.Visible && catchShow.TopMost &&
            catchShow.Bounds==Screen.FromPoint(Cursor.Position).Bounds,"one fullscreen preview");
        catchShow.Close();
        RequireRecovery(catchShow==null && fishingDialog==null && data.Due==due && data.Bag.Count==0 &&
            stock.SequenceEqual(data.Stock),"preview independent");
        data.Due=FishingGame.Now-1000;
        game.Advance(FishingGame.Now);
        Lift();
        RequireRecovery(catchShow!=null && data.Bag.Count==1 && data.Count[data.Last.Id]==1,"save before showing");
        var window=catchShow;
        Application.DoEvents();
        var middle=(IntPtr)((window.ClientSize.Height/2<<16) | (window.ClientSize.Width/2));
        SendMessage(window.Handle,0x0201,(IntPtr)1,middle);
        SendMessage(window.Handle,0x0202,IntPtr.Zero,middle);
        Application.DoEvents();
        Console.WriteLine("Skipped={0} disposed={1} basket={2} awards={3}",catchShow==null,window.IsDisposed,fishingDialog!=null,data.Bag.Count);
        RequireRecovery(catchShow==null && window.IsDisposed && fishingDialog!=null && data.Bag.Count==1,"skip opens basket");
        animateCatch.PerformClick();
        data.Due=FishingGame.Now-1000;
        Lift();
        RequireRecovery(!data.CatchAnimation && catchShow==null && data.Bag.Count==2,"disabled still awards");
        fishingMode.PerformClick();
        RequireRecovery(!previewCatch.Available && !animateCatch.Available && fishingDialog==null,"mode hides both entries");
        Console.WriteLine("PASS: fullscreen preview, topmost, one award, click skip, disabled catch and mode");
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

        ExerciseCoverage();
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

        EnsureDesktop(new Rectangle[0],ResolveDesktop);
        RequireRecovery(views.Count==0 && !closed,"temporarily no displays");
        Signal(DesktopEvents.Session,DesktopEvents.Lock);
        Signal(DesktopEvents.Power,DesktopEvents.Suspend);
        Signal(DesktopEvents.Session,DesktopEvents.Unlock);
        Signal(DesktopEvents.Display,0);
        Signal(desktop.Taskbar,0);
        Pump();
        RequireRecovery(desktop.Sleeping && views.Count==0 && desktop.Rebuild,"defer rebuild until resume");
        Signal(DesktopEvents.Power,DesktopEvents.Resume);
        Pump();
        AssertAttached(monitors);
        RequireRecovery(!desktop.Sleeping && !desktop.Rebuild,"consume pending rebuild after resume");
        ExerciseCoverage();
        Console.WriteLine("PASS: all displays absent, unlock before resume, deferred shell and display changes");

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
