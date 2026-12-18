using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class View : Form
{
    private Bitmap cache;
    // One UI-thread writer at a time. The dock owns and reuses the small bitmap.
    internal sealed class BannerRequest
    {
        internal Bitmap Target;
        internal Sky Scene;
        internal Action Ready;
    }
    internal BannerRequest NextBanner;
    internal static Bitmap BannerBase(Sky scene)
    {
        return MakeFrame(new Size(808,454),scene,false,0);
    }
    internal static void DrawBanner(Bitmap target,Bitmap background,Motion motion,Sky scene,double seconds)
    {
        var area=Landscape.Horizon(background.Size);
        using(var g=Graphics.FromImage(target))
        {
            g.DrawImage(background,new Rectangle(Point.Empty,target.Size),area,GraphicsUnit.Pixel);
            g.ScaleTransform((float)target.Width/area.Width,(float)target.Height/area.Height);
            g.TranslateTransform(-area.X,-area.Y);
            motion.Draw(g,background.Size,scene,seconds);
        }
    }
    private Sky cachedSky;
    private GpuScene gpu;
    // WS_EX_LAYERED and CS_OWNDC are mutually exclusive. Keep WGL on
    // a private invisible window when Explorer composites our child.
    private sealed class GlSurface : Form
    {
        protected override CreateParams CreateParams
        {
            get { var p=base.CreateParams; p.ClassStyle|=0x20; return p; }
        }
    }
    private GlSurface surface;
    private readonly bool layered;
    private int previousPaint=-1;
    internal bool Stalled()
    {
        bool stale=!Paused && Painted==previousPaint;
        previousPaint=Paused ? -1 : Painted;
        if(!stale) return false;
        Refresh();
        return Painted==previousPaint;
    }
    private double travel;
    internal string Renderer { get; private set; }
    internal bool Accelerated { get { return gpu != null; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            if(!layered) p.ClassStyle |= 0x20; // CS_OWNDC: WGL's pixel format belongs to this view.
            return p;
        }
    }
    private Sky sky;
    private double time;
    private bool rendering;
    internal readonly Motion Animation;
    internal readonly Rectangle Monitor;
    internal int Painted;
    internal bool Paused { get; private set; }
    private bool coveredOnce,wasCasting;
    internal bool Terminal { get; private set; }
    internal bool Saving { get; private set; }
    internal RenderQuality Quality { get; private set; }
    private double nextFrame, previousPeriod;
    internal void Configure(RenderOptions options, PowerLineStatus power)
    {
        Saving=options.Saving(power,Terminal);
        var quality=Saving ? RenderQuality.Economy : options.Quality;
        if(Quality==quality) return;
        Quality=quality;
        if(!Paused) SetSky(sky);
    }
    internal void SetCoverage(DesktopCoverage.State state)
    {
        Terminal=state==DesktopCoverage.State.Terminal;
        bool covered=state==DesktopCoverage.State.Covered;
        bool pause=covered && coveredOnce;
        coveredOnce=covered;
        SetPaused(pause);
    }

    internal void SetPaused(bool pause)
    {
        if(Paused==pause) return;
        Paused=pause;
        nextFrame=0;
        if(!Paused) SetSky(sky);
    }

    internal View(DesktopHost host, Rectangle monitor, int seed)
    {
        layered=host.Raised;
        Monitor = monitor;
        Animation = new Motion(seed);
        Text = Ui.S("app.view");
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.FromArgb(28, 56, 76);
        try
        {
            DesktopShell.Attach(this, host);
            DesktopShell.Place(this, host, monitor,false);
        }
        catch { Dispose(); throw; }
        if (Environment.GetEnvironmentVariable("LAKEVIEW_SOFTWARE") != "1")
        {
            try
            {
                if(layered) surface=new GlSurface();
                gpu = new GpuScene(layered ? surface.Handle : Handle, monitor.Size, layered);
                Renderer = gpu.Device+(layered ? " (layered)" : "");
            }
            catch (Exception error) { ReleaseGraphics(); Renderer = "GDI: " + error.Message; }
        }
        else Renderer = "GDI";
        DoubleBuffered = gpu == null;
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    private static Bitmap MakeFrame(Size size, Sky scene, bool fishing,int rig)
    {
        var frame = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(frame)) Landscape.Draw(g, size, scene, fishing,rig);
        return frame;
    }

    internal async void SetSky(Sky current)
    {
        sky = current;
        if (Paused) return;
        if (gpu != null) { Invalidate(); return; }
        if (rendering) return;
        rendering = true;
        try
        {
            while (!IsDisposed && !Paused)
            {
                var requested = sky;
                var size = RenderOptions.Resolution(Monitor.Size,Quality);
                var fishing=Animation.Fishing;
                int rig=Animation.Rig;
                var frame = cache == null ? MakeFrame(size, requested,fishing,rig) : await Task.Run(() => MakeFrame(size, requested,fishing,rig));
                if (IsDisposed || requested != sky || fishing!=Animation.Fishing || rig!=Animation.Rig ||
                    size!=RenderOptions.Resolution(Monitor.Size,Quality)) { frame.Dispose(); continue; }
                if(size!=Monitor.Size)
                {
                    using(var small=frame) frame=new Bitmap(small,Monitor.Size);
                }
                if (cache != null) cache.Dispose();
                cache = frame;
                cachedSky=requested;
                Invalidate();
                break;
            }
        }
        finally { rendering = false; }
    }

    internal double Step(double seconds, bool animals, RenderOptions options, bool sharedMotion)
    {
        if (Paused) return .2;
        // Weather and bites span the desktop. Wildlife belongs to this view.
        bool active=sharedMotion || (animals && Animation.Current!=Motion.Visitor.None);
        double period=options.Period(Saving,active,Accelerated);
        // Keep each monitor's deadlines independent. Carry timer jitter forward
        // but never render a backlog after a stall, sleep or policy change.
        if(period!=previousPeriod) { previousPeriod=period; nextFrame=seconds; }
        if(seconds<nextFrame) return nextFrame-seconds;
        nextFrame+=period;
        if(nextFrame<=seconds) nextFrame=seconds+period;
        var old = Animation.Current;
        travel += Math.Max(0, seconds - time) * sky.Wind;
        time = seconds;
        Animation.Enabled = animals;
        Animation.Update(seconds, sky);
        if (gpu != null || old != Animation.Current || Animation.Casting || wasCasting) Invalidate();
        else Invalidate(Animation.Dirty(ClientSize, sky));
        wasCasting=Animation.Casting;
        return nextFrame-seconds;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Paused) return;
        if (gpu != null && sky != null)
        {
            try
            {
                var banner=NextBanner!=null && NextBanner.Scene==sky ? NextBanner : null;
                gpu.Draw(sky, Animation, time, travel, Quality,banner==null ? null : banner.Target);
                if(banner!=null) { NextBanner=null; banner.Ready(); }
                if(layered) gpu.Present(e.Graphics);
                Painted++;
                return;
            }
            catch (Exception error)
            {
                Renderer = "GDI: " + error.Message;
                ReleaseGraphics();
                DoubleBuffered = true;
                SetSky(sky);
            }
        }
        if (cache == null || sky == null) { base.OnPaintBackground(e); return; }
        var rect = Rectangle.Intersect(ClientRectangle, e.ClipRectangle);
        if (rect.IsEmpty) return;
        e.Graphics.DrawImage(cache, rect, rect, GraphicsUnit.Pixel);
        Animation.Draw(e.Graphics, ClientSize, sky, time);
        if(NextBanner!=null && NextBanner.Scene==sky && cachedSky==sky)
        {
            var request=NextBanner;
            NextBanner=null;
            DrawBanner(request.Target,cache,Animation,sky,time);
            request.Ready();
        }
        Painted++;
    }

    private void ReleaseGraphics()
    {
        if(gpu!=null) { gpu.Dispose(); gpu=null; }
        if(surface!=null) { surface.Dispose(); surface=null; }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ReleaseGraphics();
        if (disposing && cache != null) { cache.Dispose(); cache = null; }
        base.Dispose(disposing);
    }
}

internal sealed partial class Wallpaper : ApplicationContext
{
    private readonly List<View> views = new List<View>();
    private readonly Timer timer = new Timer { Interval = 50 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly DesktopWeather weather;
    private readonly ContextMenuStrip menu = new ContextMenuStrip();
    private readonly NotifyIcon tray = new NotifyIcon();
    private readonly ToolStripMenuItem more = new ToolStripMenuItem { Tag="tray.more" };
    private readonly ToolStripMenuItem skyInfo = new ToolStripMenuItem { Tag="tray.sky" };
    private readonly ToolStripMenuItem fishingOptions = new ToolStripMenuItem { Tag="tray.fishingOptions" };
    private readonly ToolStripMenuItem enableFishing = new ToolStripMenuItem { Tag="tray.enableFishing" };
    private readonly ToolStripMenuItem retryNow = new ToolStripMenuItem { Tag="tray.retryFailed" };
    private readonly ToolStripMenuItem showWallpaper=new ToolStripMenuItem {Tag="tray.wallpaper"};
    private readonly ToolStripMenuItem animals = new ToolStripMenuItem { Tag="tray.animals", Checked = true, CheckOnClick = true };
    private readonly RenderOptions graphics;
    private readonly RenderMenu graphicsMenu;
    private PowerLineStatus power=PowerLineStatus.Unknown;
    private readonly ToolStripMenuItem autoPause = new ToolStripMenuItem { Tag="tray.autoPause", Checked=true, CheckOnClick=true };
    private readonly ToolStripMenuItem status = new ToolStripMenuItem { Enabled = false };
    private readonly ToolStripMenuItem positions = new ToolStripMenuItem { Enabled = false };
    private readonly Icon icon;
    private readonly Random seeds = new Random();
    private readonly bool verify, verifyPower;
    private DesktopHost host;
    private IntPtr hiddenPlant;
    private string attachIssue;
    private readonly ToolStripMenuItem retryWallpaper=new ToolStripMenuItem{Tag="tray.retry"};
    private readonly DesktopEvents desktop;
    private Action openOnStart;
    private bool wasSleeping;
    private readonly WeatherSettings settings;
    private static readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LakeView");
    private static readonly string scenePath = Path.Combine(folder, "scene.json");
    private static readonly string graphicsPath=Path.Combine(folder,"render.json");
    private SceneOptions saved, scene;
    private SceneDialog sceneDialog;
    private WelcomeDialog welcome;

    private void ShowWelcome()
    {
        if(welcome==null)
        {
            welcome=new WelcomeDialog(delegate(string code) {
                language.DropDownItems[Array.IndexOf(Ui.Codes,code)].PerformClick();
            },settings.Configure,Customize,delegate { OpenFishing(0); },game.Enabled) { Icon=icon };
            welcome.FormClosed+=delegate { welcome=null; };
        }
        WeatherSettings.Present(welcome);
    }
    private readonly ToolStripMenuItem restore = new ToolStripMenuItem { Tag="tray.reset" };
    private Sky sky;
    private DateTimeOffset lastSky;
    private double nextCheck, nextCoverage;
    private int verifyPhase=-1;
    private bool closed;
    private readonly List<string> report = new List<string>();

    private FishingGame game;
    private readonly WishingStars wishes=new WishingStars(new Random(Guid.NewGuid().GetHashCode()));
    private FishDialog fishingDialog;
    private CatchShow catchShow;
    private int playedCast;
    private double castStarted=double.NegativeInfinity,castAge=-1;
    private readonly ToolStripMenuItem automaticLift=new ToolStripMenuItem {Tag="lift.auto"};
    private readonly ToolStripMenuItem automaticCast=new ToolStripMenuItem {Tag="cast.auto"};
    private readonly ToolStripMenuItem animateCast=new ToolStripMenuItem {Tag="cast.animation"};
    private readonly ToolStripMenuItem animateCatch=new ToolStripMenuItem {Tag="catch.switch"};
    private readonly ToolStripMenuItem previewCatch=new ToolStripMenuItem {Tag="catch.preview"};
    private int previewIndex;
    private WaterScene? unlocked;
    private readonly ToolStripMenuItem fishingMode=new ToolStripMenuItem { Tag="tray.mode" };
    private readonly ToolStripMenuItem fishMenu=new ToolStripMenuItem { Tag="tray.fish" };
    private readonly ToolStripMenuItem quickLift=new ToolStripMenuItem { Tag="tray.reel" };
    private readonly ToolStripMenuItem alerts=new ToolStripMenuItem { Tag="alert.switch" };
    private long nextFishUi, lastLift;
    private readonly Icon normalIcon, biteIcon;
    private readonly BiteAlerts biteAlerts;
    private readonly ToolStripMenuItem testAlert=new ToolStripMenuItem { Tag="alert.test" };
    private int revision=-1;
    private string trayLabel;

    private readonly ToolStripMenuItem language = new ToolStripMenuItem { Tag="app.language" };
    private void AddLanguages()
    {
        string[] labels={Ui.S("app.system"),"简体中文","繁體中文","English"};
        for(int i=0;i<labels.Length;i++)
        {
            string code=Ui.Codes[i];
            var item=new ToolStripMenuItem(labels[i]) { Tag=code };
            item.Click+=delegate {
                if(code==Ui.Choice) return;
                if(!Ui.Select(verify ? null : folder,code))
                {
                    MessageBox.Show(Ui.S("app.langError"),Ui.S("app.name"));
                    return;
                }
                LocalizeMenu();
                if(weather.City!=null) weather.City.ApplyLanguage();
                settings.ApplyLanguage();
                if(welcome!=null) welcome.ApplyLanguage();
                if(sceneDialog!=null) sceneDialog.ApplyLanguage();
                if(fishingDialog!=null) fishingDialog.ApplyLanguage();
                biteAlerts.ApplyLanguage();
                foreach(View v in views) v.Text=Ui.S("app.view");
                UpdateSky();
                RefreshFishing(FishingGame.Now);
            };
            language.DropDownItems.Add(item);
        }
        more.DropDownItems.Add(language);
    }
    private void LocalizeItems(ToolStripItemCollection items)
    {
        foreach(ToolStripItem item in items)
        {
            if(item.Tag is string) item.Text=Ui.S((string)item.Tag).Replace("&","&&");
            var group=item as ToolStripMenuItem;
            // The language choices carry culture codes, not translation keys.
            if(group!=null && group!=language && group.HasDropDownItems)
                LocalizeItems(group.DropDownItems);
        }
    }
    private void LocalizeMenu()
    {
        LocalizeItems(menu.Items);
        more.Text+="    v"+AppVersion.Number;
        graphicsMenu.Localize();
        language.DropDownItems[0].Text=Ui.S("app.system");
        foreach(ToolStripMenuItem item in language.DropDownItems) item.Checked=(string)item.Tag==Ui.Choice;
    }

    // Draw only the primary shortcuts. Leave checks, arrows and selection to Windows.
    private static void ShortcutIcon(ToolStripItem item,Color color,Action<Graphics,Pen> draw)
    {
        if(SystemInformation.HighContrast) return;
        int size=item.Owner.ImageScalingSize.Width;
        var bitmap=new Bitmap(size,size);
        using(var g=Graphics.FromImage(bitmap))
        using(var pen=new Pen(color,1.5f))
        {
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.ScaleTransform(size/16f,size/16f);
            pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
            draw(g,pen);
        }
        item.Image=bitmap;
        item.Disposed+=delegate { bitmap.Dispose(); };
    }

    private void StyleShortcuts(ToolStripItem customize,ToolStripItem location)
    {
        ShortcutIcon(fishMenu,PanelTheme.Teal,delegate(Graphics g,Pen p) {
            g.DrawBezier(p,4,8,7,3,12,3,15,8);
            g.DrawBezier(p,4,8,7,13,12,13,15,8);
            g.DrawPolygon(p,new[]{new Point(4,8),new Point(1,5),new Point(1,11)});
            g.DrawEllipse(p,11,7,0.6f,0.6f);
        });
        ShortcutIcon(customize,PanelTheme.Teal,delegate(Graphics g,Pen p) {
            g.DrawEllipse(p,10,2,3,3);
            g.DrawLines(p,new[]{new Point(1,13),new Point(6,5),new Point(10,11),new Point(12,8),new Point(15,13),new Point(1,13)});
        });
        ShortcutIcon(location,PanelTheme.Teal,delegate(Graphics g,Pen p) {
            g.DrawBezier(p,8,15,-8,-3,24,-3,8,15);
            g.DrawEllipse(p,6,5,4,4);
        });
        ShortcutIcon(quickLift,Color.FromArgb(210,82,24),delegate(Graphics g,Pen p) {
            g.DrawLine(p,8,1,8,4);
            g.DrawEllipse(p,5,4,6,9);
            g.DrawLine(p,1,9,15,9);
        });
    }

    private void AddFishing()
    {
        fishingOptions.DropDownItems.AddRange(new ToolStripItem[] {
            fishingMode, automaticCast, automaticLift, new ToolStripSeparator(), alerts, testAlert,
            new ToolStripSeparator(), animateCast, animateCatch, previewCatch
        });
        enableFishing.Click+=delegate { if(!game.Enabled) fishingMode.PerformClick(); };
        automaticLift.Click+=delegate {
            game.ToggleAutoLift(FishingGame.Now);
            RefreshFishing(FishingGame.Now);
        };
        automaticCast.Click+=delegate {
            game.ToggleCast(FishingGame.Now);
            RefreshFishing(FishingGame.Now);
        };
        animateCast.Click+=delegate {
            game.ToggleCastAnimation();
            RefreshFishing(FishingGame.Now);
        };
        animateCatch.Click+=delegate {
            game.ToggleAnimation();
            RefreshFishing(FishingGame.Now);
        };
        previewCatch.Click+=delegate {
            if(!game.Active || catchShow!=null || game.Data.Hook!=null) return;
            var f=game.Water.In(sky.Water).Preview(previewIndex++);
            PlayCatch(new Landing{Id=f.Id,Grams=(f.Min+f.Max)/2},true);
        };
        testAlert.Click+=delegate {
            if (biteAlerts!=null) biteAlerts.Test(FishingGame.Now);
        };
        fishingMode.Click+=delegate {
            game.Toggle(FishingGame.Now);
            if(!game.Enabled && catchShow!=null) catchShow.Close();
            if(!game.Enabled && fishingDialog!=null) fishingDialog.Close();
            UpdateSky();
            RefreshFishing(FishingGame.Now);
        };
        alerts.Click+=delegate {
            game.Notifications();
            RefreshFishing(FishingGame.Now);
        };
        fishMenu.Click+=delegate { OpenFishing(0); };
        quickLift.Click+=delegate {
            if(game.Ready) { game.CastNow(FishingGame.Now); RefreshFishing(FishingGame.Now); }
            else Lift();
        };
        tray.MouseClick+=delegate(object sender,MouseEventArgs e) {
            if(game.Enabled && game.Data.Hook!=null && e.Button==MouseButtons.Left) Lift();
        };
        tray.MouseDoubleClick+=delegate(object sender,MouseEventArgs e) {
            if(e.Button!=MouseButtons.Left || !game.Enabled) return;
            // The first click may already have landed a fish and opened the basket.
            if(FishingGame.Now-lastLift>SystemInformation.DoubleClickTime) OpenFishing(0);
        };
    }

    private void NotifyBite()
    {
        if (!verify && biteAlerts!=null) biteAlerts.Sync(FishingGame.Now);
    }

    private static Icon ReadIcon(string name, int size)
    {
        using (var stream=typeof(Wallpaper).Assembly.GetManifestResourceStream(name))
        using (var loaded=new Icon(stream,size,size))
            return (Icon)loaded.Clone();
    }

    private Sky dockSky, bannerBaseSky;
    private View.BannerRequest bannerRequest;
    private View bannerSource;
    private Bitmap bannerBase;
    private readonly Motion bannerMotion=new Motion(52){Fishing=false,Enabled=false};
    private bool renderingBanner;
    private double requestedAt, nextOfflineFrame;

    private void StopBanner()
    {
        if(bannerSource!=null) bannerSource.NextBanner=null;
        bannerSource=null;
        bannerRequest=null;
        if(bannerBase!=null) { bannerBase.Dispose(); bannerBase=null; }
        bannerBaseSky=null;
        nextOfflineFrame=0;
    }

    private async void PrepareBanner(View.BannerRequest request)
    {
        renderingBanner=true;
        try
        {
            var image=await Task.Run(()=>View.BannerBase(request.Scene));
            if(closed || request!=bannerRequest || request.Scene!=dockSky) { image.Dispose(); return; }
            if(bannerBase!=null) bannerBase.Dispose();
            bannerBase=image;
            bannerBaseSky=request.Scene;
            nextOfflineFrame=0;
        }
        catch(Exception error) { Debug.WriteLine(error); }
        finally { renderingBanner=false; }
    }

    private double RefreshBanner(double seconds)
    {
        if(desktop.Sleeping || fishingDialog==null || !fishingDialog.NeedsBanner || dockSky==null)
        {
            if(bannerRequest!=null) StopBanner();
            return .25;
        }
        var source=!graphics.WallpaperOff && dockSky==sky ? views.FirstOrDefault(v=>!v.Paused) : null;
        if(bannerRequest==null || bannerRequest.Scene!=dockSky || bannerSource!=source)
        {
            StopBanner();
            bannerSource=source;
            var panel=fishingDialog;
            var requested=dockSky;
            bannerRequest=new View.BannerRequest { Target=panel.BannerBuffer, Scene=requested,
                Ready=delegate { panel.ShowBanner(requested.Water); } };
        }
        if(source!=null)
        {
            // Leave a pending request in place between monitor deadlines. A
            // covered window may stop receiving WM_PAINT before auto-pause.
            if(source.NextBanner==null)
            {
                source.NextBanner=bannerRequest;
                requestedAt=seconds;
            }
            if(seconds-requestedAt<.35) return .25;
        }
        // Animate just the horizon, never wake a covered or disabled desktop.
        double period=Math.Max(1.0/15,graphics.Period(graphics.Saving(power,false),true,false));
        if(seconds<nextOfflineFrame) return nextOfflineFrame-seconds;
        nextOfflineFrame=seconds+period;
        if(bannerBaseSky!=dockSky)
        {
            if(!renderingBanner) PrepareBanner(bannerRequest);
        }
        else
        {
            View.DrawBanner(bannerRequest.Target,bannerBase,bannerMotion,dockSky,seconds);
            bannerRequest.Ready();
        }
        return period;
    }

    private void OpenFishing(int page)
    {
        if(!game.Enabled) return;
        if(fishingDialog==null || fishingDialog.IsDisposed)
        {
            fishingDialog=new FishDialog(game,Lift,SwitchWater) { Icon=icon };
            fishingDialog.FormClosed+=delegate {
                StopBanner();
                fishingDialog=null;
            };
        }
        fishingDialog.ShowPage(page);
        WeatherSettings.Present(fishingDialog);
        RefreshBanner(clock.Elapsed.TotalSeconds);
        timer.Interval=10;
    }
    private void Lift()
    {
        if(!game.Active) return;
        var locked=Enum.GetValues(typeof(WaterScene)).Cast<WaterScene>().Where(w=>!game.Data.Unlocked(w)).ToArray();
        bool success=game.Lift(FishingGame.Now);
        RefreshFishing(FishingGame.Now);
        if(success)
        {
            unlocked=locked.Where(game.Data.Unlocked).Select(w=>(WaterScene?)w).FirstOrDefault();
            lastLift=FishingGame.Now;
            if(catchShow!=null) catchShow.Close();
            if(!game.Data.CatchAnimation || !PlayCatch(game.Data.Last,false)) ShowBasket();
        }
    }
    private void ShowBasket(bool share=false)
    {
        if(closed || !game.Enabled || desktop.Sleeping) return;
        OpenFishing(2);
        fishingDialog.Say(unlocked.HasValue ? Ui.F("scene.unlock",SceneOptions.WaterNames[(int)unlocked.Value]) : game.Data.Status);
        if(share) fishingDialog.Share(game.Data.Last);
        unlocked=null;
    }
    private bool PlayCatch(Landing item,bool preview)
    {
        if(desktop.Sleeping || closed) return false;
        try
        {
            var screen=Screen.FromPoint(Cursor.Position);
            if(!preview && fishingDialog!=null && fishingDialog.ContainsFocus &&
                Control.MouseButtons==MouseButtons.None && !fishingDialog.Bounds.Contains(Cursor.Position))
                screen=Screen.FromControl(fishingDialog);
            catchShow=new CatchShow(item,sky,screen.Bounds,preview);
            var show=catchShow;
            show.FormClosed+=delegate {
                catchShow=null;
                if(!preview) ShowBasket(show.ShareRequested);
            };
            catchShow.Show();
            catchShow.Activate();
            return true;
        }
        catch(Exception error)
        {
            if(catchShow!=null) catchShow.Dispose();
            catchShow=null;
            Trace.WriteLine(error);
            return false;
        }
    }
    private void RefreshFishing(long now)
    {
        if(sceneDialog!=null && revision!=game.Revision)
        {
            sceneDialog.RefreshWaters();
            // A bite during an uncommitted preview belongs to the saved map.
            if(game.Data.Hook!=null && scene.Water!=game.Data.Hook.Scene)
            {
                scene.Water=game.Data.Hook.Scene;
                UpdateSky();
            }
        }
        revision=game.Revision; nextFishUi=now+500;
        fishingMode.Checked=game.Enabled;
        if(welcome!=null) welcome.SetFishing(game.Enabled);
        enableFishing.Visible=!game.Enabled;
        fishingOptions.Visible=fishMenu.Visible=alerts.Visible=automaticCast.Visible=automaticLift.Visible=animateCast.Visible=animateCatch.Visible=previewCatch.Visible=game.Enabled;
        animateCast.Checked=game.Data.CastAnimation;
        animateCatch.Checked=game.Data.CatchAnimation;
        previewCatch.Enabled=game.Active && game.Data.Hook==null && catchShow==null;
        alerts.Checked=game.Data.Notify;
        bool biting=game.Active && game.Data.Hook!=null;
        automaticCast.Checked=!game.Data.ManualCast;
        automaticLift.Checked=game.Data.AutoLift;
        quickLift.Visible=biting || game.Ready;
        if(game.Ready) quickLift.Text=Ui.S("cast.go");
        if (!verify && biteAlerts!=null) biteAlerts.Sync(now);
        testAlert.Visible=game.Enabled;
        testAlert.Enabled=game.Active && game.Data.Notify && !biting && biteAlerts!=null && !biteAlerts.Testing;
        if(biting)
        {
            quickLift.Text=String.Format(Ui.S("tray.quick"),game.Countdown(now));
            tray.Text=String.Format(Ui.S("tray.bite"),game.Countdown(now));
        }
        else tray.Text=trayLabel;
        if(fishingDialog!=null) fishingDialog.Redraw();
    }
    private void UpdateCastClock(double seconds)
    {
        // One monotonic cast clock for every display. Let the landing finish first.
        if(!game.Data.CastAnimation || !game.Enabled || game.Data.Due==0 || game.Data.Hook!=null || desktop.Sleeping || graphics.WallpaperOff)
        {
            playedCast=game.CastNumber;
            castStarted=double.NegativeInfinity;
        }
        else if(playedCast!=game.CastNumber && catchShow==null)
        {
            playedCast=game.CastNumber;
            castStarted=seconds;
        }
        castAge=seconds-castStarted;
    }

    private void UpdateBite(long now, Motion motion)
    {
        var c=game.Data.Hook;
        motion.Fishing=game.Enabled;
        motion.LineOut=game.Data.Due>0 && playedCast==game.CastNumber;
        motion.CastAge=castAge;
        motion.Gear=game.Data.EquippedTools;
        motion.Bait=game.Data.Bait;
        motion.FloatIndex=game.Data.FloatIndex;
        motion.BiteAge=game.Active && c!=null ? (now-game.Data.Due)/1000.0 : -1;
        if(c!=null)
        {
            motion.BiteSeed=c.Id+(int)(game.Data.Due%71);
            motion.Pull=.81+.47*Math.Min(1,Math.Sqrt(c.Grams/4000.0));
        }
    }

    private Wallpaper(bool verify, string startup,RenderOptions testOptions=null)
    {
        this.verify = verify;
        if(!verify && String.IsNullOrEmpty(startup) && WelcomeDialog.FirstLaunch(folder)) openOnStart=ShowWelcome;
        verifyPower=startup=="--verify-power";
        saved = scene = SceneOptions.Load(scenePath);
        weather = new DesktopWeather(folder, true);
        weather.Changed += UpdateSky;
        desktop=new DesktopEvents(verify);
        icon = ReadIcon("LakeView.ico",32);
        int small=SystemInformation.SmallIconSize.Width;
        normalIcon=ReadIcon("LakeView.ico",small);
        biteIcon=ReadIcon("Bite.ico",small);
        settings = new WeatherSettings(weather, icon);
        AddFishing();
        menu.Items.Add(quickLift);
        menu.Items.Add(retryNow);
        menu.Items.Add(fishMenu);
        var customize = menu.Items.Add("", null, delegate { Customize(); });
        customize.Tag="tray.scene";
        var settingsItem = menu.Items.Add("", null, delegate { settings.Configure(); });
        settingsItem.Tag="tray.weather";
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(fishingOptions);
        menu.Items.Add(more);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("", null, delegate { ExitThread(); }).Tag="tray.quit";
        StyleShortcuts(customize,settingsItem);

        menu.Opening+=delegate { SyncWallpaperMenu(); };
        EventHandler retry=delegate { desktop.Rebuild=desktop.Refresh=true; };
        retryNow.Click+=retry;
        retryWallpaper.Click+=retry;
        skyInfo.DropDownItems.Add(status);
        skyInfo.DropDownItems.Add(positions);
        restore.Click += delegate {
            if (SaveScene(new SceneOptions { Water=saved.Water }) && sceneDialog != null) sceneDialog.Close();
        };
        autoPause.Checked=!File.Exists(Path.Combine(folder,"keep-rendering"));
        autoPause.Click+=delegate {
            string path=Path.Combine(folder,"keep-rendering");
            try
            {
                if(autoPause.Checked) File.Delete(path);
                else
                {
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(path,"");
                }
            }
            catch(Exception e)
            {
                if(!(e is IOException || e is UnauthorizedAccessException)) throw;
                MessageBox.Show(Ui.S("tray.pauseSaveError"),Ui.S("app.name"));
            }
            ApplyGraphics();
        };
        graphics=verify ? (testOptions ?? new RenderOptions()) : RenderOptions.Load(graphicsPath);
        showWallpaper.Click+=delegate { SetWallpaper(graphics.WallpaperOff); };
        if(verifyPower) graphics.FrameLimit=24;
        graphicsMenu=new RenderMenu(graphics,delegate {
            ApplyGraphics();
            if(!verify && !graphics.Save(graphicsPath)) MessageBox.Show(Ui.S("render.error"),Ui.S("app.name"));
        });
        graphicsMenu.DropDownItems.Add(autoPause);
        more.DropDownItems.AddRange(new ToolStripItem[] {
            showWallpaper, graphicsMenu, animals, enableFishing, skyInfo, restore, retryWallpaper, new ToolStripSeparator()
        });
        AddLanguages();
        more.DropDownItems.Add("", null, delegate { ShowWelcome(); }).Tag="tray.guide";
        LocalizeMenu();
        SyncWallpaperMenu();
        tray.ContextMenuStrip = menu;
        tray.Icon = normalIcon;
        UpdateSky();
        EnsureDesktop();
        tray.Visible = !verify;
        biteAlerts=new BiteAlerts(tray,game,normalIcon,biteIcon,Lift);
        game.Bite+=NotifyBite;
        game.Advance(FishingGame.Now);
        RefreshFishing(FishingGame.Now);
        if(verify)
        {
            // The verification instance never touches the user's fishing save.
            fishingMode.PerformClick();
            bool hidden=!game.Enabled && !fishMenu.Available && !automaticLift.Available && !animateCast.Available && !animateCatch.Available && !previewCatch.Available && !alerts.Available && !testAlert.Available && !quickLift.Available &&
                views.All(v=>!v.Animation.Fishing);
            fishingMode.PerformClick();
            bool visible=game.Enabled && fishMenu.Available && automaticLift.Available && animateCast.Available && animateCatch.Available && previewCatch.Available && alerts.Available && testAlert.Available &&
                views.All(v=>v.Animation.Fishing);
            report.Add("fishing hidden="+hidden+" restored="+visible);
            if(!hidden || !visible) Environment.ExitCode=1;
        }
        timer.Tick += Tick;
        timer.Start();
        if (startup == "--settings") openOnStart=settingsItem.PerformClick;
        if (startup == "--fish" && game.Enabled) openOnStart=fishMenu.PerformClick;
        if (startup == "--customize") openOnStart=customize.PerformClick;
    }

    private void Customize()
    {
        if (sceneDialog == null)
        {
            sceneDialog = new SceneDialog(weather, saved, game.Data, delegate(SceneOptions value) {
                if(game.Data.Resolve(value.Water)!=value.Water) return;
                scene = value;
                UpdateSky();
            }, SaveScene) { Icon = icon };
            sceneDialog.FormClosed += delegate {
                sceneDialog = null;
                scene = saved;
                UpdateSky();
            };
        }
        WeatherSettings.Present(sceneDialog);
    }

    private bool SwitchWater(WaterScene water)
    {
        if(!game.Active || game.Data.Hook!=null || !game.Data.Unlocked(water)) return false;
        // Save just the fishing spot. Keep any unconfirmed clock/weather edits in the preview.
        var next=new SceneOptions { Water=water, Minute=saved.Minute, Weather=saved.Weather, Season=saved.Season };
        if(!SaveScene(next)) return false;
        if(sceneDialog!=null) sceneDialog.SelectWater(water);
        return true;
    }

    private bool SaveScene(SceneOptions value)
    {
        game.Advance(FishingGame.Now);
        if(game.Data.Resolve(value.Water)!=value.Water)
        {
            RefreshFishing(FishingGame.Now);
            return false;
        }
        try { if(!verify) value.Save(scenePath); }
        catch (Exception e)
        {
            if (!(e is IOException || e is UnauthorizedAccessException)) throw;
            MessageBox.Show(sceneDialog, Ui.S("app.saveError")+"\n" + e.Message, Ui.S("app.name"));
            return false;
        }
        saved = scene = value;
        if (sceneDialog == null) UpdateSky();
        return true;
    }

    private void UpdateSky()
    {
        if (closed) return;
        lastSky = DateTimeOffset.UtcNow;
        var current = weather.At(lastSky);
        // Without a configured city, an approximate local solar day is enough
        // for the offline illustration. Never send fallback coordinates.
        var observer = weather.City ?? new WeatherCity {
            latitude = 30, longitude = TimeZoneInfo.Local.BaseUtcOffset.TotalHours * 15
        };
        var instant = scene.Instant(weather.CityTime(lastSky));
        var conditions = scene.Conditions(current.current);
        // Scene previews never change which fish can bite or earn map progress.
        var water=FishingWater.At(weather.City,instant,scene.Season,conditions,saved.Water);
        if(game==null)
        {
            game=new FishingGame(verify ? null : Path.Combine(folder,"fishing.json"),new Random(),water,FishingGame.Now);
            saved.Water=game.Water.Scene;
        }
        else game.Water=water;
        sky = new Sky(instant, observer, conditions, scene.Season, !scene.Minute.HasValue, scene.Water);
        // Keep an unsaved map preview out of the active fishing spot.
        dockSky=sky.Water==game.Water.Scene ? sky :
            new Sky(instant,observer,conditions,scene.Season,!scene.Minute.HasValue,game.Water.Scene);
        if (sceneDialog != null) sceneDialog.RefreshClock();
        restore.Visible = !scene.Automatic || !saved.Automatic;
        string place = weather.City == null ? Ui.S("app.local") : weather.City.name;
        string label = place + " · " + conditions.Description;
        if(scene.Water!=WaterScene.Lake) label += " · " + SceneOptions.WaterNames[(int)scene.Water];
        if (!scene.Automatic)
        {
            label = (scene != saved ? Ui.S("app.preview") : Ui.S("app.custom"))
                + " · " + label + " · " + instant.ToString("t",Ui.Culture);
            if (scene.Season != SeasonChoice.Auto)
                label += " · " + SceneOptions.SeasonLabel((int)scene.Season);
        }
        trayLabel = Ui.S("app.prefix")+label;
        if(trayLabel.Length>63) trayLabel=trayLabel.Substring(0,Char.IsHighSurrogate(trayLabel[62]) ? 62 : 63);
        if(game.Data.Hook==null || !game.Enabled) tray.Text=trayLabel;
        status.Text = label.Replace("&","&&") + (scene.Weather == WeatherChoice.Auto ? "   /   "+weather.Source(current) : "");
        positions.Text = String.Format(Ui.S("tray.positions"),
            sky.Sun.Azimuth, sky.Sun.Altitude, sky.Moon.Azimuth, sky.Moon.Altitude, sky.Fraction);
        foreach (View v in views) { UpdateBite(FishingGame.Now,v.Animation); v.SetSky(sky); }
    }

    private void SyncWallpaperMenu()
    {
        bool enabled=!graphics.WallpaperOff;
        showWallpaper.Checked=enabled;
        retryNow.Visible=enabled && host==null;
        retryWallpaper.Visible=enabled && host!=null;
        animals.Enabled=graphicsMenu.Enabled=enabled;
    }

    private void SetWallpaper(bool enabled)
    {
        graphics.WallpaperOff=!enabled;
        if(!enabled)
        {
            bool repaint=host!=null && hiddenPlant==IntPtr.Zero;
            Detach();
            TackleArt.ReleaseSheets();
            if(repaint && !verify) DesktopShell.RefreshWallpaper();
        }
        else
        {
            nextCheck=nextCoverage=0;
            timer.Interval=10;
        }
        SyncWallpaperMenu();
        if(!verify && !graphics.Save(graphicsPath)) MessageBox.Show(Ui.S("render.error"),Ui.S("app.name"));
    }

    private void Detach()
    {
        StopBanner();
        foreach(View v in views) v.Dispose();
        views.Clear();
        host=null;
        nextCoverage=0;
        DesktopShell.PlantVisible(hiddenPlant,true);
        hiddenPlant=IntPtr.Zero;
    }

    private void EnsureDesktop()
    {
        desktop.RegisterSession();
        if(graphics.WallpaperOff) return;
        EnsureDesktop(Screen.AllScreens.Select(s=>s.Bounds).ToArray(),ResolveDesktop);
    }

    private static DesktopHost ResolveDesktop()
    {
        return DesktopShell.FindWallpaperHost();
    }

    private void EnsureDesktop(Rectangle[] screens,Func<DesktopHost> resolve)
    {
        if(graphics.WallpaperOff) return;
        if(!DesktopShell.Ready(host) || views.Any(v=>!DesktopShell.Attached(v,host)) ||
            !views.Select(v=>v.Monitor).SequenceEqual(screens)) Detach();
        if(screens.Length==0 || screens.Any(s=>s.Width<=0 || s.Height<=0))
        {
            attachIssue="no usable display bounds";
            return;
        }
        try
        {
            if(host==null)
            {
                host=resolve();
                if(host==null) { attachIssue="missing shell or wallpaper layer"; return; }
                if(verify) report.Add("desktop="+(host.Raised ? "layered Progman" : "WorkerW")+
                    " parent="+host.Parent+" icons="+host.Icons+" worker="+host.Worker);
                DesktopShell.EnableDpiScaling();
                foreach(var bounds in screens)
                {
                    var v=new View(host,bounds,seeds.Next());
                    views.Add(v);
                    UpdateBite(FishingGame.Now,v.Animation);
                    v.SetSky(sky);
                    v.Show();
                    DesktopShell.Place(v,host,bounds);
                    v.Refresh();
                }
            }
            foreach(View v in views)
            {
                if(!DesktopShell.Matches(v,host,v.Monitor) || !DesktopShell.InFrontOfRoom(v,host))
                    DesktopShell.Place(v,host,v.Monitor);
                if(!DesktopShell.Matches(v,host,v.Monitor) || v.Stalled())
                {
                    attachIssue="view bounds, visibility, order or paint failed on "+v.Monitor+" frames="+v.Painted;
                    Detach(); return;
                }
            }
            attachIssue=null;
            CoverPlant();
        }
        // Explorer may destroy the parent during SetParent or SetWindowPos.
        // Release even a half-built layout and retry at the next health check.
        catch(System.ComponentModel.Win32Exception error) { attachIssue=error.Message+" "+error.NativeErrorCode; Detach(); }
        catch(ObjectDisposedException) { attachIssue="shell destroyed the view"; Detach(); }
    }

    private void CoverPlant()
    {
        var plant = DesktopShell.Plant();
        if (DesktopShell.Visible(plant))
        {
            hiddenPlant = plant;
            DesktopShell.PlantVisible(plant, false);
        }
    }

    private void ApplyGraphics()
    {
        CheckCoverage(clock.Elapsed.TotalSeconds);
        timer.Interval=10;
    }

    private void CheckCoverage(double seconds)
    {
        // The desktop probe has a live interval between two unpaused samples.
        int phase=seconds<3 ? 0 : seconds<4 ? 1 : seconds<8 ? 2 : seconds<9 ? 3 : 4;
        bool sample=phase>=1 && phase<=3;
        bool enabled=verify ? !verifyPower && sample : autoPause.Checked;
        if(verifyPower) power=sample ? PowerLineStatus.Offline : PowerLineStatus.Online;
        // Battery protection still needs Terminal detection when auto-pause is off.
        bool detect=enabled || graphics.Saving(power,false);
        var windows=detect ? DesktopCoverage.Snapshot() : null;
        foreach(View v in views)
        {
            var state=detect ? DesktopCoverage.Evaluate(v.Monitor,Screen.GetWorkingArea(v.Monitor),windows)
                              : DesktopCoverage.State.Visible;
            if(!enabled && state==DesktopCoverage.State.Covered) state=DesktopCoverage.State.Visible;
            v.SetCoverage(state);
            v.Configure(graphics,power);
            if(verify && phase!=verifyPhase)
            {
                report.Add(String.Format("t={0:F2} {1} frames={2} state={3} paused={4} quality={5} saving={6}",
                    seconds,v.Monitor,v.Painted,state,v.Paused,v.Quality,v.Saving));
                if(verifyPower && (v.Paused || v.Saving!=(sample && !v.Terminal) ||
                    v.Quality!=(v.Saving ? RenderQuality.Economy : RenderQuality.High))) Environment.ExitCode=1;
            }
        }
        if(verify) verifyPhase=phase;
        nextCoverage=seconds+.2;
    }

    private async void Tick(object sender, EventArgs args)
    {
        double seconds = clock.Elapsed.TotalSeconds;
        if(!desktop.Sleeping && desktop.PendingCommand!=null)
        {
            string command=desktop.PendingCommand;
            desktop.PendingCommand=null;
            if(command=="--settings") openOnStart=settings.Configure;
            else if(command=="--fish") openOnStart=delegate { OpenFishing(0); };
            else openOnStart=Customize;
        }
        var open=desktop.Sleeping ? null : openOnStart;
        if(open!=null) { openOnStart=null; open(); }
        if(desktop.Sleeping)
        {
            if(!wasSleeping)
            {
                wasSleeping=true;
                if(catchShow!=null) catchShow.Close();
                foreach(View v in views) v.SetPaused(true);
            }
        }
        else if(wasSleeping || desktop.Refresh)
        {
            bool rebuild=desktop.Rebuild;
            if(desktop.RestoreTray && !verify) { tray.Visible=false; tray.Visible=true; }
            desktop.RestoreTray=desktop.Rebuild=desktop.Refresh=wasSleeping=false;
            if(rebuild) Detach();
            nextCheck=nextCoverage=0;
            nextFishUi=0;
            lastSky=DateTimeOffset.MinValue;
        }
        if(!desktop.Sleeping && seconds >= nextCheck)
        {
            nextCheck = seconds + 2;
            if(!verify)
            {
                var supply=SystemInformation.PowerStatus.PowerLineStatus;
                if(power!=supply) { power=supply; nextCoverage=0; }
            }
            EnsureDesktop();
            if (Math.Abs((DateTimeOffset.UtcNow - lastSky).TotalSeconds) >= 15) UpdateSky();
            if (scene.Weather == WeatherChoice.Auto && !verify) await weather.RefreshIfDue();
            if (closed) return;
        }
        seconds = clock.Elapsed.TotalSeconds;
        long now=FishingGame.Now;
        if(!graphics.WallpaperOff && !desktop.Sleeping && seconds>=nextCoverage) CheckCoverage(seconds);
        bool clear=!desktop.Sleeping && WishingStars.Clear(sky,scene);
        wishes.Step(game,now,seconds,clear && views.Any(v=>!v.Paused));
        game.Advance(now);
        if(revision!=game.Revision || now>=nextFishUi || now<nextFishUi-1000) RefreshFishing(now);
        double bannerDelay=RefreshBanner(seconds);
        UpdateCastClock(seconds);
        if(desktop.Sleeping || graphics.WallpaperOff) { timer.Interval=Math.Max(1,(int)Math.Ceiling(bannerDelay*1000)); return; }
        double age=clear && game.Active ? wishes.Age(seconds) : double.PositiveInfinity;
        bool sharedMotion = castAge<Motion.CastDuration || age<2.25 || Motion.Falling(sky) || (game.Active && game.Data.Hook!=null);
        double delay=Math.Min(.2,bannerDelay);
        foreach (View v in views)
        {
            bool previouslyWishing=v.Animation.Wishing;
            v.Animation.WishAge=age;
            v.Animation.WishSeed=wishes.Flight;
            if(previouslyWishing && !v.Animation.Wishing && !v.Paused) v.Invalidate();
            int rig=v.Animation.Rig;
            UpdateBite(now,v.Animation);
            if(!v.Accelerated && rig!=v.Animation.Rig) v.SetSky(sky);
            delay=Math.Min(delay,v.Step(seconds,animals.Checked,graphics,sharedMotion));
        }
        timer.Interval=Math.Max(1,(int)Math.Ceiling(delay*1000));
        if (verify && seconds >= 12)
        {
            report.Add(DesktopShell.Diagnostics());
            if(views.Count==0 || views.Count!=Screen.AllScreens.Length)
            {
                Environment.ExitCode=1;
                report.Add("attached=False views="+views.Count+" screens="+Screen.AllScreens.Length+" issue="+attachIssue);
            }
            foreach (View v in views)
            {
                bool ok = DesktopShell.Matches(v, host, v.Monitor) && DesktopShell.InFrontOfRoom(v, host) && v.Painted >= 2;
                report.Add(v.Monitor + " frames=" + v.Painted + " attached=" + ok + " renderer=" + v.Renderer);
                if (!ok) Environment.ExitCode = 1;
            }
            using (var process = Process.GetCurrentProcess())
                report.Add(String.Format("elapsed={0:F2}s cpu={1:F2}s working_set={2:F1}MiB logical_cores={3}",
                    seconds, process.TotalProcessorTime.TotalSeconds, process.WorkingSet64 / 1048576.0, Environment.ProcessorCount));
            report.Add("weather=" + status.Text + " precipitation=" + Motion.Falling(sky));
            report.Add("animals=" + String.Join(",", views.Select(v => v.Animation.Current.ToString())));
            report.Add("plant detected=" + (hiddenPlant != IntPtr.Zero) + " hidden=" + !DesktopShell.Visible(hiddenPlant));
            if (DesktopShell.Visible(hiddenPlant)) Environment.ExitCode = 1;
            ExitThread();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !closed)
        {
            closed = true;
            if(catchShow!=null) catchShow.Close();
            StopBanner();
            timer.Dispose();
            desktop.Dispose();
            biteAlerts.Dispose();
            tray.Visible = false;
            if(fishingDialog!=null && !fishingDialog.IsDisposed) fishingDialog.Close();
            if(sceneDialog!=null && !sceneDialog.IsDisposed) sceneDialog.Close();
            if(welcome!=null) welcome.Close();
            settings.Dispose();
            tray.Dispose();
            icon.Dispose();
            normalIcon.Dispose();
            biteIcon.Dispose();
            menu.Dispose();
            weather.Dispose();
            foreach (View v in views) v.Dispose();
            DesktopShell.PlantVisible(hiddenPlant, true);
            if (!verify && !graphics.WallpaperOff && !DesktopShell.IsWindow(hiddenPlant)) DesktopShell.RefreshWallpaper();
            if (verify && !graphics.WallpaperOff)
            {
                for (int i = 0; i < 30 && hiddenPlant != IntPtr.Zero && !DesktopShell.Visible(hiddenPlant); ++i)
                    System.Threading.Thread.Sleep(30);
                bool restored = hiddenPlant == IntPtr.Zero || DesktopShell.Visible(hiddenPlant);
                if (!restored) Environment.ExitCode = 1;
                report.Add("restored=" + restored);
                const string file="desktop-check.txt";
                try { File.WriteAllLines(Path.Combine(Application.StartupPath,file),report); }
                catch(Exception error)
                {
                    if(!(error is IOException || error is UnauthorizedAccessException)) throw;
                    Directory.CreateDirectory(folder);
                    File.WriteAllLines(Path.Combine(folder,file),report);
                }
            }
        }
        base.Dispose(disposing);
    }

    internal static int Run(string[] args)
    {
        bool verify = args.Length == 1 && (args[0] == "--verify" || args[0] == "--verify-power");
        using (var singleton = new System.Threading.Mutex(false, @"Local\LakeView.Wallpaper" + (verify ? ".Verify" : "")))
        {
            try
            {
                if(!singleton.WaitOne(0))
                {
                    if(verify) return 2;
                    if(DesktopEvents.Forward(args.Length==1 ? args[0] : "")) return 0;
                    Ui.Load(folder);
                    MessageBox.Show(Ui.S("app.running"),Ui.S("app.name"));
                    return 2;
                }
            }
            catch (System.Threading.AbandonedMutexException) { }
            try
            {
                Ui.Load(folder);
                DesktopShell.EnableDpiScaling();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                using (var app = new Wallpaper(verify, args.Length == 1 ? args[0] : null)) Application.Run(app);
                return Environment.ExitCode;
            }
            finally { singleton.ReleaseMutex(); }
        }
    }
}
