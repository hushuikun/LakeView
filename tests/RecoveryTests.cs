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

    // A transparent off-screen host keeps the dock visible to WinForms without
    // touching Explorer. Feed a pair of simulated monitors at 15 Hz.
    internal static void CheckDockMotion()
    {
        using(var app=new Wallpaper(true,"",new RenderOptions{WallpaperOff=true,FrameLimit=15}))
        using(var parent=new RaisedDesktop{ShowInTaskbar=false,Opacity=0,StartPosition=FormStartPosition.Manual,
            Location=new Point(-30000,-30000),ClientSize=new Size(900,650)})
        using(var panel=new FishDialog(app.game,delegate{}){TopLevel=false,Parent=parent,Location=Point.Empty})
        {
            app.timer.Stop();
            app.nextCheck=app.nextCoverage=double.MaxValue;
            app.desktop.Refresh=false;
            app.game.Data.LegacyStage=3;
            app.scene=app.saved=new SceneOptions{Water=WaterScene.Stream,Season=SeasonChoice.Winter,
                Weather=WeatherChoice.Snow,Minute=1300};
            app.UpdateSky();
            app.fishingDialog=panel;
            parent.Show();
            panel.Show();
            var h=parent.Handle;
            var layout=new DesktopHost(h,IntPtr.Zero,h);
            var bounds=parent.RectangleToScreen(new Rectangle(0,0,640,360));
            var a=new View(layout,bounds,17);
            app.views.Add(a);
            var b=new View(layout,bounds,18);
            app.views.Add(b);
            a.SetSky(app.sky); b.SetSky(app.sky);
            app.graphics.WallpaperOff=false;
            int frames=0;
            for(int i=0;i<12;i++)
            {
                if(i==6) a.SetPaused(true);
                app.Tick(null,EventArgs.Empty);
                foreach(var v in app.views)
                {
                    var receive=v.NextBanner;
                    if(receive==null) continue;
                    RequireRecovery(!v.Paused,"no capture from paused screen");
                    v.NextBanner=null;
                    RequireRecovery(receive.Target==panel.BannerBuffer,"reuse the dock buffer");
                    receive.Ready();
                    frames++;
                }
                System.Threading.Thread.Sleep(67);
            }
            Console.WriteLine("Dock received {0}/12 desktop frames",frames);
            RequireRecovery(frames==12,"dock must follow successive frames across monitor changes");
            b.SetPaused(true);
            app.UpdateSky();
            var watch=Stopwatch.StartNew();
            int changed=0;
            long previous=0;
            while(watch.ElapsedMilliseconds<1250)
            {
                app.Tick(null,EventArgs.Empty);
                Application.DoEvents();
                long sample=panel.SampleBanner();
                if(sample!=previous) changed++;
                previous=sample;
                System.Threading.Thread.Sleep(app.timer.Interval);
            }
            Console.WriteLine("Dock with both screens paused: {0} distinct samples",changed);
            RequireRecovery(changed>=5 && a.Paused && b.Paused,"animated fallback without waking monitors");
            panel.CheckBannerFocus();
            app.graphics.WallpaperOff=true;
            app.Tick(null,EventArgs.Empty);
            RequireRecovery(app.timer.Interval<=67 && app.views.All(v=>v.Paused),"dock refreshes with wallpaper off");
            panel.ShowPage(1);
            app.Tick(null,EventArgs.Empty);
            RequireRecovery(app.bannerRequest==null && app.bannerBase==null,"stop when leaving the dock");
            RequireRecovery(app.timer.Interval==250,"return to idle timer");
            app.fishingDialog=null;
        }
    }

    // No test views, visible windows, user settings writes or real shell changes.
    internal static void CheckFishingOnly()
    {
        using(var app=new Wallpaper(true,"",new RenderOptions{WallpaperOff=true}))
        {
            app.timer.Stop();
            app.LocalizeMenu();
            RequireRecovery(app.more.Text==Ui.S("tray.more")+"    v"+typeof(Wallpaper).Assembly.GetName().Version.ToString(3),
                "one tray version matching assembly");
            app.SyncWallpaperMenu();
            var d=app.game.Data;
            RequireRecovery(app.views.Count==0 && !app.showWallpaper.Checked && !app.retryNow.Available &&
                !app.retryWallpaper.Available && app.game.Enabled && app.fishMenu.Available,"fishing only startup");
            long due=d.Due;
            RequireRecovery(!app.SwitchWater(WaterScene.Stream),"cannot visit a locked map");
            d.LegacyStage=1;
            d.Wishes=1;
            app.saved=app.scene=new SceneOptions { Minute=417, Weather=WeatherChoice.Cloudy, Season=SeasonChoice.Spring };
            using(var panel=new SettingsDialog(app.weather,app.saved,d,x=>{app.scene=x; app.UpdateSky();},app.SaveScene))
            {
                app.sceneDialog=panel;
                panel.Scene.Controls.OfType<TrackBar>().Single().Value=600;
                RequireRecovery(app.SwitchWater(WaterScene.Stream) && app.game.Water.Scene==WaterScene.Stream &&
                    app.saved.Water==WaterScene.Stream && app.saved.Minute==417 && app.saved.Weather==WeatherChoice.Cloudy &&
                    app.saved.Season==SeasonChoice.Spring && app.scene.Minute==600 && app.scene.Water==WaterScene.Stream &&
                    d.Wishes==1 && d.Due==due,"dock switches map without saving other previews or recasting");
                app.sceneDialog=null;
                app.scene=app.saved;
                app.UpdateSky();
            }
            int bites=0;
            app.game.Bite+=delegate {bites++;};
            d.Notify=true;
            d.Due=FishingGame.Now-1000;
            app.desktop.Refresh=app.desktop.Rebuild=true;
            app.Tick(null,EventArgs.Empty);
            var hook=d.Hook;
            RequireRecovery(!app.SwitchWater(WaterScene.Lake) && app.game.Water.Scene==WaterScene.Stream,"bite pins dock location");
            RequireRecovery(app.views.Count==0 && hook!=null && bites==1 && app.quickLift.Available &&
                app.game.Remaining(FishingGame.Now)>590,"bite with wallpaper disabled");
            int tries=0;
            Func<DesktopHost> probe=delegate {tries++;return null;};
            var screens=new[]{new Rectangle(0,0,1024,768)};
            app.EnsureDesktop(screens,probe);
            RequireRecovery(tries==0,"no shell resolution when off");
            app.showWallpaper.PerformClick();
            app.EnsureDesktop(screens,probe);
            RequireRecovery(tries==1 && app.showWallpaper.Checked && app.retryNow.Available,"reapply enabled");
            app.showWallpaper.PerformClick();
            RequireRecovery(app.graphics.WallpaperOff && d.Hook==hook && app.game.Lift(FishingGame.Now) &&
                d.Bag.Count==1 && d.Due>FishingGame.Now,"land and recast while off");
            app.automaticCast.PerformClick();
            RequireRecovery(!app.automaticCast.Checked && app.game.Retrieve(FishingGame.Now),"manual tray switch");
            app.RefreshFishing(FishingGame.Now);
            RequireRecovery(app.quickLift.Available && app.quickLift.Text==Ui.S("cast.go"),"tray cast action");
            int count=app.game.CastNumber;
            app.quickLift.PerformClick();
            RequireRecovery(!app.quickLift.Available && app.game.CastNumber==count+1 && d.Due>FishingGame.Now,
                "tray casts once even with wallpaper off");
            long end=d.Due;
            app.graphics.WallpaperOff=false;
            app.UpdateCastClock(5);
            var motion=new Motion(1);
            app.UpdateBite(FishingGame.Now,motion);
            RequireRecovery(motion.Casting && app.animateCast.Checked,"pending cast animates");
            app.animateCast.PerformClick();
            app.UpdateCastClock(5.1);
            app.UpdateBite(FishingGame.Now,motion);
            RequireRecovery(!motion.Casting && motion.LineOut && !app.animateCast.Checked && d.CatchAnimation &&
                d.Due==end && d.ManualCast,"skip cast in progress, retain timer");
            RequireRecovery(app.game.Retrieve(FishingGame.Now) && app.game.CastNow(FishingGame.Now),"throw while disabled");
            app.UpdateCastClock(6);
            app.UpdateBite(FishingGame.Now,motion);
            RequireRecovery(!motion.Casting && motion.LineOut,"new cast settles immediately");
            app.animateCast.PerformClick();
            app.UpdateCastClock(6.1);
            app.UpdateBite(FishingGame.Now,motion);
            RequireRecovery(!motion.Casting && motion.LineOut && app.animateCast.Checked,"no replay on enable");
            app.graphics.WallpaperOff=true;
            RequireRecovery(!app.automaticLift.Checked && app.automaticLift.Available,"tray manual lift default");
            app.automaticLift.PerformClick();
            RequireRecovery(app.automaticLift.Checked && d.AutoLift && d.ManualCast,"independent tray auto-reel");
            d.Due=FishingGame.Now-100;
            app.Tick(null,EventArgs.Empty);
            RequireRecovery(app.game.Ready && d.Hook==null && d.Escaped+d.Bag.Count==2 && bites==1 &&
                app.catchShow==null && app.fishingDialog==null && app.quickLift.Text==Ui.S("cast.go"),
                "one silent auto-reel without wallpaper or auto-cast");
            app.automaticLift.PerformClick();
            RequireRecovery(!app.automaticLift.Checked && !d.AutoLift && app.game.Ready,"tray switch off");
        }
        Console.WriteLine("PASS: wallpaper off, no desktop retries, tray bite, re-enable, land and recast");
    }

    internal static int CheckRecovery(bool interactive)
    {
        DesktopShell.EnableDpiScaling();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        using(var app=new Wallpaper(true,""))
        {
            app.timer.Stop();
            if(interactive) app.ExerciseTray();
            app.ExerciseRecovery(interactive);
            if(interactive)
            {
                app.ExerciseLayered();
                app.ExerciseLanding();
            }
            else Console.WriteLine("Skipped visible menus, dialog activation and fullscreen landing (interactive only).");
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
            double expected=(v==views[0] || v.Accelerated) ? .042 : .160;
            RequireRecovery(Math.Abs(delay-expected)<.000001,"steady GPU water and local software wildlife cadence");
            delay=v.Step(201,true,options,true);
            RequireRecovery(Math.Abs(delay-.042)<.000001,"shared motion cadence on every display");
        }
        Console.WriteLine("PASS: independent automatic wildlife cadence and shared weather/bite cadence");
    }

    // Register only in the test process. The real shell is never reparented.
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct WindowClass
    {
        public uint style;
        public IntPtr proc;
        public int classBytes,windowBytes;
        public IntPtr instance,icon,cursor,background,menu;
        public string name;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern ushort RegisterClass(ref WindowClass entry);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex,string type,string title,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr param);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr module,string name);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int command);
    class RaisedDesktop : Form
    {
        protected override CreateParams CreateParams
        {
            get { var p=base.CreateParams; p.ExStyle|=0x200000; return p; }
        }
        protected override bool ShowWithoutActivation { get {return true;} }
    }
    void ExerciseLayered()
    {
        Signal(DesktopEvents.ActivateMessage,99);
        RequireRecovery(desktop.PendingCommand==null,"ignore unknown activation");
        Signal(DesktopEvents.ActivateMessage,0);
        Pump();
        RequireRecovery(fishingDialog!=null && fishingDialog.Visible,"second launch opens fishing dock while enabled");
        fishingDialog.Close();
        fishingMode.PerformClick();
        RequireRecovery(!game.Enabled && fishingDialog==null,"disable fishing mode");
        Signal(DesktopEvents.ActivateMessage,0);
        Pump();
        RequireRecovery(sceneDialog!=null && sceneDialog.Visible,"second launch opens customization while fishing disabled");
        sceneDialog.Close();
        fishingMode.PerformClick();
        RequireRecovery(game.Enabled,"restore fishing mode");
        var zero=IntPtr.Zero;
        var wc=new WindowClass{instance=GetModuleHandle(null),name="WorkerW",
            proc=GetProcAddress(GetModuleHandle("user32.dll"),"DefWindowProcW")};
        RequireRecovery(RegisterClass(ref wc)!=0,"register simulated worker");
        using(var parent=new RaisedDesktop{ClientSize=new Size(640,360),ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None})
        {
            parent.Show();
            var h=parent.Handle;
            var screen=Screen.PrimaryScreen.Bounds;
            var icons=CreateWindowEx(0x80000,"Static","",0x50000000,0,0,640,360,h,zero,zero,zero);
            RequireRecovery(SetLayeredWindowAttributes(icons,0,1,2) && DesktopShell.IsRaised(h,icons),"raised icons");
            RequireRecovery(DesktopShell.Locate(h,icons)==null,"worker still missing");
            var worker=CreateWindowEx(0,"WorkerW","",0x50000000,0,0,screen.Width,screen.Height,h,zero,wc.instance,zero);
            SetWindowPos(worker,(IntPtr)1,0,0,0,0,19);
            var layout=DesktopShell.Locate(h,icons);
            RequireRecovery(layout!=null && layout.Raised && layout.Parent==h && layout.Worker==worker,"raised host detection");
            var bounds=parent.RectangleToScreen(parent.ClientRectangle);
            using(var view=new View(layout,bounds,17))
            {
                view.SetSky(sky);
                view.Show();
                DesktopShell.Place(view,layout,bounds);
                Application.DoEvents();
                view.Refresh();
                int frames=view.Painted;
                view.Refresh();
                Console.WriteLine("Layered renderer={0} frames={1}",view.Renderer,view.Painted);
                RequireRecovery(frames>0 && view.Painted>frames && DesktopShell.Matches(view,layout,bounds),"layered frames and placement");
                if(views[0].Accelerated) RequireRecovery(view.Accelerated,"offscreen GPU submission");
                SetWindowPos(view.Handle,(IntPtr)1,0,0,0,0,19);
                RequireRecovery(!DesktopShell.Matches(view,layout,bounds),"detect layer behind wallpaper");
                DesktopShell.Place(view,layout,bounds);
                RequireRecovery(DesktopShell.Matches(view,layout,bounds),"restore layer order");
                ShowWindow(view.Handle,0);
                RequireRecovery(!DesktopShell.Matches(view,layout,bounds),"detect hidden view");
                DesktopShell.Place(view,layout,bounds);
                RequireRecovery(DesktopShell.Matches(view,layout,bounds),"restore hidden view");
                DestroyWindow(worker);
                RequireRecovery(!DesktopShell.Matches(view,layout,bounds) && DesktopShell.Locate(h,icons)==null,"worker replaced");
                DestroyWindow(icons);
                RequireRecovery(!DesktopShell.IsRaised(h,icons),"icons removed");
            }
        }
        Console.WriteLine("PASS: activation, simulated raised desktop, layered presentation, order and visibility repair");
    }

    void CheckMenu(string expected,string snapshot)
    {
        menu.Show(Screen.PrimaryScreen.WorkingArea.Location);
        try
        {
            var tags=menu.Items.Cast<ToolStripItem>().Where(i=>i.Available)
                .Select(i=>i is ToolStripSeparator ? "-" : (string)i.Tag);
            string actual=String.Join(" ",tags);
            RequireRecovery(actual==expected,"tray order: "+actual);
            if(Environment.GetEnvironmentVariable("LAKEVIEW_TRAY_IMAGES")=="1")
            {
                SnapshotMenu(menu,snapshot);
                if(snapshot=="zh-CN")
                {
                    foreach(var group in new[]{fishingOptions,more})
                    {
                        group.ShowDropDown();
                        SnapshotMenu(group.DropDown,(string)group.Tag);
                        group.HideDropDown();
                    }
                }
            }
        }
        finally { menu.Close(); }
    }

    static void SnapshotMenu(ToolStrip strip,string snapshot)
    {
        using(var image=new Bitmap(strip.Width,strip.Height))
        {
            strip.DrawToBitmap(image,strip.ClientRectangle);
            image.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tray-"+snapshot+".png"));
        }
    }

    const string normalMenu="tray.fish tray.settings - tray.fishingOptions tray.more - tray.quit";
    void ExerciseTray()
    {
        string original=Ui.Choice;
        foreach(string code in Ui.Codes.Skip(1))
        {
            language.DropDownItems[Array.IndexOf(Ui.Codes,code)].PerformClick();
            CheckMenu(normalMenu,code);
            RequireRecovery(Ui.Choice==code && more.Text==Ui.S("tray.more")+"    v"+AppVersion.Number &&
                fishingOptions.Text==Ui.S("tray.fishingOptions") && alerts.Text==Ui.S("alert.switch") &&
                automaticLift.Text==Ui.S("lift.auto") &&
                autoPause.Text==Ui.S("tray.autoPause") && skyInfo.Text==Ui.S("tray.sky").Replace("&","&&") &&
                language.DropDownItems[0].Text==Ui.S("app.system") &&
                language.DropDownItems.Cast<ToolStripMenuItem>().Single(i=>i.Checked).Tag.ToString()==code,"tray languages");
        }
        fishingMode.PerformClick();
        CheckMenu("tray.settings - tray.more - tray.quit","disabled");
        RequireRecovery(enableFishing.Available && enableFishing.OwnerItem==more,"enable inside settings");
        enableFishing.PerformClick();
        RequireRecovery(game.Enabled && !enableFishing.Available && !quickLift.Available,"restore fishing");
        language.DropDownItems[Array.IndexOf(Ui.Codes,original)].PerformClick();
        CheckMenu(normalMenu,"normal");
        Console.WriteLine("PASS: compact tray, nested translations, mode off and on");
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
        RefreshFishing(FishingGame.Now);
        CheckMenu("tray.reel "+normalMenu,"bite");
        RequireRecovery(!previewCatch.Enabled && !testAlert.Enabled,"no preview during bite");
        quickLift.PerformClick();
        RequireRecovery(!quickLift.Available,"hide countdown after landing");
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

    void ExerciseRecovery(bool interactive)
    {
        var monitors=Screen.AllScreens.Select(s=>s.Bounds).ToArray();
        RequireRecovery(monitors.Length>0 && desktop.Taskbar!=0,"available desktop");
        Pump();
        AssertAttached(monitors);
        var first=views[0];
        ShowWindow(first.Handle,0);
        EnsureDesktop();
        RequireRecovery(views[0]==first && DesktopShell.Matches(first,host,first.Monitor),"recover a hidden view in place");
        retryWallpaper.PerformClick();
        Pump();
        AssertAttached(monitors);
        RequireRecovery(first.IsDisposed,"manual reapply releases previous views");
        Console.WriteLine("PASS: hidden wallpaper and manual reapply");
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
        host=null;
        EnsureDesktop(monitors,()=>null);
        RequireRecovery(views.Count==0 && old.All(v=>v.IsDisposed),"lost host released views");
        EnsureDesktop(monitors,()=>null);
        RequireRecovery(views.Count==0 && !closed,"missing host does not exit");
        if(interactive)
        {
            CheckMenu("tray.retryFailed "+normalMenu,"recovery");
            RequireRecovery(!retryWallpaper.Available,"one retry action");
            retryNow.PerformClick();
            RequireRecovery(desktop.Rebuild && desktop.Refresh,"retry from tray");
        }
        Signal(desktop.Taskbar,0);
        Pump();
        AssertAttached(monitors);
        if(interactive) CheckMenu(normalMenu,"restored");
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

internal sealed partial class FishDialog
{
    internal void CheckBannerFocus()
    {
        using(var image=new Bitmap(ClientSize.Width,ClientSize.Height))
        using(var g=Graphics.FromImage(image))
        {
            PaintFrame(g,ClientSize,FishingGame.Now);
            var message=new Message();
            ProcessCmdKey(ref message,Keys.Tab);
            var original=hits.ToArray();
            int index=focus;
            var clip=BannerBounds();
            g.SetClip(clip);
            using(var paint=new PaintEventArgs(g,clip)) OnPaint(paint);
            if(index<0 || focus!=index || !hits.SequenceEqual(original))
                throw new Exception("Dock repaint changed keyboard focus or click targets");
        }
    }
    internal long SampleBanner()
    {
        long sample=0;
        if(banner!=null)
            for(int y=10;y<182;y+=7)
            for(int x=10;x<808;x+=9) sample=unchecked(sample*31+banner.GetPixel(x,y).ToArgb());
        return sample;
    }
}
