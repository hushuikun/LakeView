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
    private GpuScene gpu;
    private double travel;
    internal string Renderer { get; private set; }
    internal bool Accelerated { get { return gpu != null; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ClassStyle |= 0x20; // CS_OWNDC: WGL's pixel format belongs to this view.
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
    private bool coveredOnce;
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

    internal View(IntPtr host, Rectangle monitor, int seed)
    {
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
            DesktopShell.Place(this, host, monitor);
        }
        catch { Dispose(); throw; }
        if (Environment.GetEnvironmentVariable("LAKEVIEW_SOFTWARE") != "1")
        {
            try
            {
                gpu = new GpuScene(Handle, monitor.Size, false);
                Renderer = gpu.Device;
            }
            catch (Exception error) { Renderer = "GDI: " + error.Message; }
        }
        else Renderer = "GDI";
        DoubleBuffered = gpu == null;
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    private static Bitmap MakeFrame(Size size, Sky scene, bool fishing)
    {
        var frame = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(frame)) Landscape.Draw(g, size, scene, fishing);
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
                var frame = cache == null ? MakeFrame(size, requested,fishing) : await Task.Run(() => MakeFrame(size, requested,fishing));
                if (IsDisposed || requested != sky || fishing!=Animation.Fishing ||
                    size!=RenderOptions.Resolution(Monitor.Size,Quality)) { frame.Dispose(); continue; }
                if(size!=Monitor.Size)
                {
                    using(var small=frame) frame=new Bitmap(small,Monitor.Size);
                }
                if (cache != null) cache.Dispose();
                cache = frame;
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
        if (gpu != null || old != Animation.Current) Invalidate();
        else Invalidate(Animation.Dirty(ClientSize, sky));
        return nextFrame-seconds;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Paused) return;
        if (gpu != null && sky != null)
        {
            try
            {
                gpu.Draw(sky, Animation, time, travel, Quality);
                Painted++;
                return;
            }
            catch (Exception error)
            {
                Renderer = "GDI: " + error.Message;
                gpu.Dispose();
                gpu = null;
                DoubleBuffered = true;
                SetSky(sky);
            }
        }
        if (cache == null || sky == null) { base.OnPaintBackground(e); return; }
        var rect = Rectangle.Intersect(ClientRectangle, e.ClipRectangle);
        if (rect.IsEmpty) return;
        e.Graphics.DrawImage(cache, rect, rect, GraphicsUnit.Pixel);
        Animation.Draw(e.Graphics, ClientSize, sky, time);
        Painted++;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && gpu != null) { gpu.Dispose(); gpu = null; }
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
    private IntPtr host, hiddenPlant;
    private readonly DesktopEvents desktop;
    private Action openOnStart;
    private bool wasSleeping;
    private readonly WeatherSettings settings;
    private static readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LakeView");
    private static readonly string scenePath = Path.Combine(folder, "scene.json");
    private static readonly string graphicsPath=Path.Combine(folder,"render.json");
    private SceneOptions saved, scene;
    private SceneDialog sceneDialog;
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
    private readonly ToolStripMenuItem animateCatch=new ToolStripMenuItem {Tag="catch.switch"};
    private readonly ToolStripMenuItem previewCatch=new ToolStripMenuItem {Tag="catch.preview"};
    private int previewIndex;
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
                if(sceneDialog!=null) sceneDialog.ApplyLanguage();
                if(fishingDialog!=null) fishingDialog.ApplyLanguage();
                biteAlerts.ApplyLanguage();
                foreach(View v in views) v.Text=Ui.S("app.view");
                UpdateSky();
                RefreshFishing(FishingGame.Now);
            };
            language.DropDownItems.Add(item);
        }
        menu.Items.Add(language);
    }
    private void LocalizeMenu()
    {
        foreach(ToolStripItem item in menu.Items)
            if(item.Tag is string) item.Text=Ui.S((string)item.Tag).Replace("&","&&");
        graphicsMenu.Localize();
        language.DropDownItems[0].Text=Ui.S("app.system");
        foreach(ToolStripMenuItem item in language.DropDownItems) item.Checked=(string)item.Tag==Ui.Choice;
    }

    private void AddFishing()
    {
        menu.Items.Add(fishingMode);
        menu.Items.Add(quickLift);
        menu.Items.Add(fishMenu);
        menu.Items.Add(alerts);
        menu.Items.Add(testAlert);
        menu.Items.Add(animateCatch);
        menu.Items.Add(previewCatch);
        animateCatch.Click+=delegate {
            game.ToggleAnimation();
            RefreshFishing(FishingGame.Now);
        };
        previewCatch.Click+=delegate {
            if(!game.Active || catchShow!=null || game.Data.Hook!=null) return;
            var f=Fish.All[previewIndex++ % Fish.Common];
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
        quickLift.Click+=delegate { Lift(); };
        tray.MouseClick+=delegate(object sender,MouseEventArgs e) {
            if(game.Enabled && game.Data.Hook!=null && e.Button==MouseButtons.Left) Lift();
        };
        tray.MouseDoubleClick+=delegate(object sender,MouseEventArgs e) {
            if(e.Button!=MouseButtons.Left || !game.Enabled) return;
            // The first click may already have landed a fish and opened the basket.
            if(FishingGame.Now-lastLift>SystemInformation.DoubleClickTime) OpenFishing(0);
        };
        menu.Items.Add(new ToolStripSeparator());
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

    private void OpenFishing(int page)
    {
        if(!game.Enabled) return;
        if(fishingDialog==null || fishingDialog.IsDisposed)
        {
            fishingDialog=new FishDialog(game,Lift) { Icon=icon };
            fishingDialog.FormClosed+=delegate {fishingDialog=null;};
        }
        fishingDialog.ShowPage(page);
        WeatherSettings.Present(fishingDialog);
    }
    private void Lift()
    {
        if(!game.Active) return;
        bool success=game.Lift(FishingGame.Now);
        RefreshFishing(FishingGame.Now);
        if(success)
        {
            lastLift=FishingGame.Now;
            if(catchShow!=null) catchShow.Close();
            if(!game.Data.CatchAnimation || !PlayCatch(game.Data.Last,false)) ShowBasket();
        }
    }
    private void ShowBasket()
    {
        if(closed || !game.Enabled || desktop.Sleeping) return;
        OpenFishing(2);
        fishingDialog.Say(game.Data.Status);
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
            catchShow.FormClosed+=delegate {
                catchShow=null;
                if(!preview) ShowBasket();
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
        revision=game.Revision; nextFishUi=now+500;
        fishingMode.Checked=game.Enabled;
        fishMenu.Visible=alerts.Visible=animateCatch.Visible=previewCatch.Visible=game.Enabled;
        animateCatch.Checked=game.Data.CatchAnimation;
        previewCatch.Enabled=game.Active && game.Data.Hook==null && catchShow==null;
        alerts.Checked=game.Data.Notify;
        bool biting=game.Active && game.Data.Hook!=null;
        quickLift.Visible=biting;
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
    private void UpdateBite(long now, Motion motion)
    {
        var c=game.Data.Hook;
        motion.Fishing=game.Enabled;
        motion.BiteAge=game.Active && c!=null ? (now-game.Data.Due)/1000.0 : -1;
        if(c!=null)
        {
            motion.BiteSeed=c.Id+(int)(game.Data.Due%71);
            motion.Pull=.81+.47*Math.Min(1,Math.Sqrt(c.Grams/4000.0));
        }
    }

    private Wallpaper(bool verify, string startup)
    {
        this.verify = verify;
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
        menu.Items.Add(status);
        menu.Items.Add(positions);
        menu.Items.Add(new ToolStripSeparator());
        AddFishing();
        var settingsItem = menu.Items.Add("", null, delegate { settings.Configure(); });
        var customize = menu.Items.Add("", null, delegate { Customize(); });
        settingsItem.Tag="tray.weather";
        customize.Tag="tray.scene";
        restore.Click += delegate {
            if (SaveScene(new SceneOptions { Water=saved.Water }) && sceneDialog != null) sceneDialog.Close();
        };
        menu.Items.Add(restore);
        menu.Items.Add(animals);
        menu.Items.Add(autoPause);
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
        graphics=verify ? new RenderOptions() : RenderOptions.Load(graphicsPath);
        if(verifyPower) graphics.FrameLimit=24;
        graphicsMenu=new RenderMenu(graphics,delegate {
            ApplyGraphics();
            if(!verify && !graphics.Save(graphicsPath)) MessageBox.Show(Ui.S("render.error"),Ui.S("app.name"));
        });
        menu.Items.Add(graphicsMenu);
        AddLanguages();
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("", null, delegate { ExitThread(); }).Tag="tray.quit";
        LocalizeMenu();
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
            bool hidden=!game.Enabled && !fishMenu.Available && !animateCatch.Available && !previewCatch.Available && !alerts.Available && !testAlert.Available && !quickLift.Available &&
                views.All(v=>!v.Animation.Fishing);
            fishingMode.PerformClick();
            bool visible=game.Enabled && fishMenu.Available && animateCatch.Available && previewCatch.Available && alerts.Available && testAlert.Available &&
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
            sceneDialog = new SceneDialog(weather, saved, delegate(SceneOptions value) {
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

    private bool SaveScene(SceneOptions value)
    {
        try { value.Save(scenePath); }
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
        var water=FishingWater.At(weather.City,instant,scene.Season,conditions);
        if(game==null) game=new FishingGame(verify ? null : Path.Combine(folder,"fishing.json"),new Random(),water,FishingGame.Now);
        else game.Water=water;
        sky = new Sky(instant, observer, conditions, scene.Season, !scene.Minute.HasValue, scene.Water);
        if (sceneDialog != null) sceneDialog.RefreshClock();
        restore.Enabled = !scene.Automatic || !saved.Automatic;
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
        trayLabel = Ui.S("app.prefix") + label.Substring(0, Math.Min(51, label.Length));
        if(game.Data.Hook==null || !game.Enabled) tray.Text=trayLabel;
        status.Text = label.Replace("&","&&") + (scene.Weather == WeatherChoice.Auto ? "   /   "+weather.Source(current) : "");
        positions.Text = String.Format(Ui.S("tray.positions"),
            sky.Sun.Azimuth, sky.Sun.Altitude, sky.Moon.Azimuth, sky.Moon.Altitude, sky.Fraction);
        foreach (View v in views) { UpdateBite(FishingGame.Now,v.Animation); v.SetSky(sky); }
    }

    private void Detach()
    {
        foreach(View v in views) v.Dispose();
        views.Clear();
        host=IntPtr.Zero;
        nextCoverage=0;
        DesktopShell.PlantVisible(hiddenPlant,true);
        hiddenPlant=IntPtr.Zero;
    }

    private void EnsureDesktop()
    {
        desktop.RegisterSession();
        EnsureDesktop(Screen.AllScreens.Select(s=>s.Bounds).ToArray(),ResolveDesktop);
    }

    private static IntPtr ResolveDesktop()
    {
        return DesktopShell.FindWallpaperHost(DesktopShell.FindHost());
    }

    private void EnsureDesktop(Rectangle[] screens,Func<IntPtr> resolve)
    {
        if(!DesktopShell.Ready(host) || views.Any(v=>!DesktopShell.Attached(v,host)) ||
            !views.Select(v=>v.Monitor).SequenceEqual(screens)) Detach();
        if(screens.Length==0 || screens.Any(s=>s.Width<=0 || s.Height<=0)) return;
        try
        {
            if(host==IntPtr.Zero)
            {
                host=resolve();
                if(host==IntPtr.Zero) return;
                DesktopShell.EnableDpiScaling();
                foreach(var bounds in screens)
                {
                    var v=new View(host,bounds,seeds.Next());
                    views.Add(v);
                    UpdateBite(FishingGame.Now,v.Animation);
                    v.SetSky(sky);
                    v.Show();
                }
            }
            foreach(View v in views)
            {
                if(!DesktopShell.Matches(v,host,v.Monitor) || !DesktopShell.InFrontOfRoom(v,host))
                    DesktopShell.Place(v,host,v.Monitor);
                if(!DesktopShell.Matches(v,host,v.Monitor)) { Detach(); return; }
            }
            CoverPlant();
        }
        // Explorer may destroy the parent during SetParent or SetWindowPos.
        // Release even a half-built layout and retry at the next health check.
        catch(System.ComponentModel.Win32Exception) { Detach(); }
        catch(ObjectDisposedException) { Detach(); }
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
        var open=openOnStart;
        openOnStart=null;
        if(open!=null) open();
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
        if(!desktop.Sleeping && seconds>=nextCoverage) CheckCoverage(seconds);
        bool clear=!desktop.Sleeping && WishingStars.Clear(sky,scene);
        wishes.Step(game,now,seconds,clear && views.Any(v=>!v.Paused));
        game.Advance(now);
        if(revision!=game.Revision || now>=nextFishUi || now<nextFishUi-1000) RefreshFishing(now);
        if(desktop.Sleeping) { timer.Interval=250; return; }
        double age=clear && game.Active ? wishes.Age(seconds) : double.PositiveInfinity;
        bool sharedMotion = age<2.25 || Motion.Falling(sky) || (game.Active && game.Data.Hook!=null);
        double delay=.2;
        foreach (View v in views)
        {
            bool previouslyWishing=v.Animation.Wishing;
            v.Animation.WishAge=age;
            v.Animation.WishSeed=wishes.Flight;
            if(previouslyWishing && !v.Animation.Wishing && !v.Paused) v.Invalidate();
            UpdateBite(now,v.Animation);
            delay=Math.Min(delay,v.Step(seconds,animals.Checked,graphics,sharedMotion));
        }
        timer.Interval=Math.Max(1,(int)Math.Ceiling(delay*1000));
        if (verify && seconds >= 12)
        {
            if(views.Count==0 || views.Count!=Screen.AllScreens.Length) Environment.ExitCode=1;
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
            timer.Dispose();
            desktop.Dispose();
            biteAlerts.Dispose();
            tray.Visible = false;
            if(fishingDialog!=null && !fishingDialog.IsDisposed) fishingDialog.Close();
            if(sceneDialog!=null && !sceneDialog.IsDisposed) sceneDialog.Close();
            settings.Dispose();
            tray.Dispose();
            icon.Dispose();
            normalIcon.Dispose();
            biteIcon.Dispose();
            menu.Dispose();
            weather.Dispose();
            foreach (View v in views) v.Dispose();
            DesktopShell.PlantVisible(hiddenPlant, true);
            if (!verify && !DesktopShell.IsWindow(hiddenPlant)) DesktopShell.RefreshWallpaper();
            if (verify)
            {
                for (int i = 0; i < 30 && hiddenPlant != IntPtr.Zero && !DesktopShell.Visible(hiddenPlant); ++i)
                    System.Threading.Thread.Sleep(30);
                bool restored = hiddenPlant == IntPtr.Zero || DesktopShell.Visible(hiddenPlant);
                if (!restored) Environment.ExitCode = 1;
                report.Add("restored=" + restored);
                File.WriteAllLines(Path.Combine(Application.StartupPath, "desktop-check.txt"), report);
            }
        }
        base.Dispose(disposing);
    }

    internal static int Run(string[] args)
    {
        bool verify = args.Length == 1 && (args[0] == "--verify" || args[0] == "--verify-power");
        using (var singleton = new System.Threading.Mutex(false, @"Local\LakeView.Wallpaper" + (verify ? ".Verify" : "")))
        {
            try { if (!singleton.WaitOne(0)) return verify ? 2 : 0; }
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
