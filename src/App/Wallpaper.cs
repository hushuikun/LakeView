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

    internal View(IntPtr host, Rectangle monitor, int seed)
    {
        Monitor = monitor;
        Animation = new Motion(seed);
        Text = WeatherText.T("湖光 · 山水","湖光 · 山水","LakeView · Lakeshore");
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.FromArgb(28, 56, 76);
        DesktopShell.Attach(this, host);
        DesktopShell.Place(this, host, monitor);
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
        if (gpu != null) { Invalidate(); return; }
        if (rendering) return;
        rendering = true;
        try
        {
            while (!IsDisposed)
            {
                var requested = sky;
                var size = Monitor.Size;
                var fishing=Animation.Fishing;
                var frame = cache == null ? MakeFrame(size, requested,fishing) : await Task.Run(() => MakeFrame(size, requested,fishing));
                if (IsDisposed || requested != sky) { frame.Dispose(); continue; }
                if (cache != null) cache.Dispose();
                cache = frame;
                Invalidate();
                break;
            }
        }
        finally { rendering = false; }
    }

    internal void Step(double seconds, bool animals)
    {
        var old = Animation.Current;
        travel += Math.Max(0, seconds - time) * sky.Wind;
        time = seconds;
        Animation.Enabled = animals;
        Animation.Update(seconds, sky);
        if (gpu != null || old != Animation.Current) Invalidate();
        else Invalidate(Animation.Dirty(ClientSize, sky));
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (gpu != null && sky != null)
        {
            try
            {
                gpu.Draw(sky, Animation, time, travel);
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

internal sealed class Wallpaper : ApplicationContext
{
    private readonly List<View> views = new List<View>();
    private readonly Timer timer = new Timer { Interval = 50 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly DesktopWeather weather;
    private readonly ContextMenuStrip menu = new ContextMenuStrip();
    private readonly NotifyIcon tray = new NotifyIcon();
    private readonly ToolStripMenuItem animals = new ToolStripMenuItem(WeatherText.T("随机动物","隨機動物","Wildlife")) { Checked = true, CheckOnClick = true };
    private readonly ToolStripMenuItem economy = new ToolStripMenuItem(WeatherText.T("节能模式","節能模式","Power saver")) { CheckOnClick = true };
    private readonly ToolStripMenuItem status = new ToolStripMenuItem { Enabled = false };
    private readonly ToolStripMenuItem positions = new ToolStripMenuItem { Enabled = false };
    private readonly Icon icon;
    private readonly Random seeds = new Random();
    private readonly bool verify;
    private IntPtr host, hiddenPlant;
    private readonly WeatherSettings settings;
    private static readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LakeView");
    private static readonly string scenePath = Path.Combine(folder, "scene.json");
    private SceneOptions saved, scene;
    private SceneDialog sceneDialog;
    private readonly ToolStripMenuItem restore = new ToolStripMenuItem(WeatherText.T("恢复现实同步","恢復現實同步","Reset scene overrides"));
    private Sky sky;
    private DateTimeOffset lastSky;
    private double nextCheck;
    private bool closed;
    private readonly List<string> report = new List<string>();

    private FishingGame game;
    private FishDialog fishingDialog;
    private readonly ToolStripMenuItem fishingMode=new ToolStripMenuItem(WeatherText.T("钓鱼模式","釣魚模式","Fishing mode"));
    private readonly ToolStripMenuItem fishMenu=new ToolStripMenuItem(WeatherText.T("湖畔垂钓…","湖畔垂釣…","Fishing…"));
    private readonly ToolStripMenuItem quickLift=new ToolStripMenuItem(WeatherText.T("提竿","提竿","Reel in"));
    private readonly ToolStripMenuItem alerts=new ToolStripMenuItem(WeatherText.T("上鱼提醒","上鉤提醒","Bite alerts"));
    private long nextFishUi, lastLift;
    private readonly Icon normalIcon, biteIcon;
    private readonly BiteAlerts biteAlerts;
    private readonly ToolStripMenuItem testAlert=new ToolStripMenuItem(
        WeatherText.T("测试上鱼提醒","測試上鉤提醒","Test bite alert"));
    private int revision=-1;
    private string trayLabel;

    private void AddFishing()
    {
        menu.Items.Add(fishingMode);
        menu.Items.Add(quickLift);
        menu.Items.Add(fishMenu);
        menu.Items.Add(alerts);
        menu.Items.Add(testAlert);
        testAlert.Click+=delegate {
            if (biteAlerts!=null) biteAlerts.Test(FishingGame.Now);
        };
        fishingMode.Click+=delegate {
            game.Toggle(FishingGame.Now);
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
            OpenFishing(2);
            fishingDialog.Say(game.Data.Message);
        }
    }
    private void RefreshFishing(long now)
    {
        revision=game.Revision; nextFishUi=now+500;
        fishingMode.Checked=game.Enabled;
        fishMenu.Visible=alerts.Visible=game.Enabled;
        alerts.Checked=game.Data.Notify;
        bool biting=game.Active && game.Data.Hook!=null;
        quickLift.Visible=biting;
        if (!verify && biteAlerts!=null) biteAlerts.Sync(now);
        testAlert.Visible=game.Enabled;
        testAlert.Enabled=game.Active && game.Data.Notify && !biting && biteAlerts!=null && !biteAlerts.Testing;
        if(biting)
        {
            quickLift.Text=String.Format(WeatherText.T("立即提竿 · 剩余 {0}","立即提竿 · 剩餘 {0}","Reel in · {0} left"),game.Countdown(now));
            tray.Text=String.Format(WeatherText.T("湖光 · 有鱼咬钩！单击提竿 {0}","湖光 · 有魚上鉤！按一下提竿 {0}","LakeView · Fish on! Click to reel in · {0}"),game.Countdown(now));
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
        saved = scene = SceneOptions.Load(scenePath);
        weather = new DesktopWeather(folder, true);
        weather.Changed += UpdateSky;
        host = DesktopShell.FindWallpaperHost(DesktopShell.FindHost());
        if (host == IntPtr.Zero) throw new InvalidOperationException(WeatherText.T("未找到 Windows 桌面壁纸层，请在资源管理器启动后重试。","找不到 Windows 桌布層，請在檔案總管啟動後重試。","Windows desktop not found. Start Explorer and try again."));
        icon = ReadIcon("LakeView.ico",32);
        int small=SystemInformation.SmallIconSize.Width;
        normalIcon=ReadIcon("LakeView.ico",small);
        biteIcon=ReadIcon("Bite.ico",small);
        settings = new WeatherSettings(weather, icon);
        menu.Items.Add(status);
        menu.Items.Add(positions);
        menu.Items.Add(new ToolStripSeparator());
        AddFishing();
        var settingsItem = menu.Items.Add(WeatherText.T("天气与位置…","天氣與位置…","Weather & location…"), null, delegate { settings.Configure(); });
        var customize = menu.Items.Add(WeatherText.T("自由设置…","自訂設定…","Customize scene…"), null, delegate { Customize(); });
        restore.Click += delegate {
            if (SaveScene(new SceneOptions()) && sceneDialog != null) sceneDialog.Close();
        };
        menu.Items.Add(restore);
        menu.Items.Add(animals);
        menu.Items.Add(economy);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(WeatherText.T("退出湖光","退出湖光","Exit LakeView"), null, delegate { ExitThread(); });
        tray.ContextMenuStrip = menu;
        tray.Icon = normalIcon;
        UpdateSky();
        Layout();
        tray.Visible = !verify;
        biteAlerts=new BiteAlerts(tray,game,normalIcon,biteIcon,Lift);
        game.Bite+=NotifyBite;
        game.Advance(FishingGame.Now);
        RefreshFishing(FishingGame.Now);
        if(verify)
        {
            // The verification instance never touches the user's fishing save.
            fishingMode.PerformClick();
            bool hidden=!game.Enabled && !fishMenu.Available && !alerts.Available && !testAlert.Available && !quickLift.Available &&
                views.All(v=>!v.Animation.Fishing);
            fishingMode.PerformClick();
            bool visible=game.Enabled && fishMenu.Available && alerts.Available && testAlert.Available &&
                views.All(v=>v.Animation.Fishing);
            report.Add("fishing hidden="+hidden+" restored="+visible);
            if(!hidden || !visible) Environment.ExitCode=1;
        }
        CoverPlant();
        timer.Tick += Tick;
        timer.Start();
        if (startup == "--settings") views[0].BeginInvoke(new Action(settingsItem.PerformClick));
        if (startup == "--fish" && game.Enabled) views[0].BeginInvoke(new Action(fishMenu.PerformClick));
        if (startup == "--customize") views[0].BeginInvoke(new Action(customize.PerformClick));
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
            MessageBox.Show(sceneDialog, "保存失败，请检查文件权限或可用空间。\n" + e.Message, "湖光");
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
        sky = new Sky(instant, observer, conditions, scene.Season, !scene.Minute.HasValue);
        if (sceneDialog != null) sceneDialog.RefreshClock();
        restore.Enabled = !scene.Automatic || !saved.Automatic;
        string place = weather.City == null ? WeatherText.T("本地","本機","Local") : weather.City.name;
        string label = place + " · " + conditions.Description;
        if (!scene.Automatic)
        {
            label = (scene != saved ? WeatherText.T("预览","預覽","Preview") : WeatherText.T("自由","自訂","Custom"))
                + " · " + label + " · " + instant.ToString("t");
            if (scene.Season != SeasonChoice.Auto)
                label += " · " + (WeatherText.Chinese ? SceneOptions.SeasonNames[(int)scene.Season]+"季" : scene.Season.ToString());
        }
        trayLabel = WeatherText.T("湖光 · ","湖光 · ","LakeView · ") + label.Substring(0, Math.Min(51, label.Length));
        if(game.Data.Hook==null || !game.Enabled) tray.Text=trayLabel;
        status.Text = label + (scene.Weather == WeatherChoice.Auto ? "   /   "+weather.Source(current) : "");
        positions.Text = String.Format(WeatherText.T("太阳   方位 {0:F1}°   高度 {1:F1}°\n月亮   方位 {2:F1}°   高度 {3:F1}°   照亮 {4:P0}","太陽   方位 {0:F1}°   高度 {1:F1}°\n月亮   方位 {2:F1}°   高度 {3:F1}°   照亮 {4:P0}","Sun   Az {0:F1}°   Alt {1:F1}°\nMoon   Az {2:F1}°   Alt {3:F1}°   Lit {4:P0}"),
            sky.Sun.Azimuth, sky.Sun.Altitude, sky.Moon.Azimuth, sky.Moon.Altitude, sky.Fraction);
        foreach (View v in views) { UpdateBite(FishingGame.Now,v.Animation); v.SetSky(sky); }
    }

    private void Layout()
    {
        foreach (View v in views) v.Dispose();
        views.Clear();
        foreach (Screen screen in Screen.AllScreens)
        {
            var v = new View(host, screen.Bounds, seeds.Next());
            views.Add(v);
            UpdateBite(FishingGame.Now,v.Animation);
            v.SetSky(sky);
            v.Show();
            DesktopShell.Place(v, host, screen.Bounds);
        }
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

    private async void Tick(object sender, EventArgs args)
    {
        double seconds = clock.Elapsed.TotalSeconds;
        if (seconds >= nextCheck)
        {
            nextCheck = seconds + 2;
            if (!DesktopShell.IsWindow(host)) { ExitThread(); return; }
            if (!views.Select(v => v.Monitor).SequenceEqual(Screen.AllScreens.Select(s => s.Bounds)) ||
                views.Any(v => v.IsDisposed || !v.IsHandleCreated)) Layout();
            foreach (View v in views)
                if (!DesktopShell.Matches(v, host, v.Monitor) || !DesktopShell.InFrontOfRoom(v, host))
                    DesktopShell.Place(v, host, v.Monitor);
            CoverPlant();
            if (Math.Abs((DateTimeOffset.UtcNow - lastSky).TotalSeconds) >= 15) UpdateSky();
            if (scene.Weather == WeatherChoice.Auto && !verify) await weather.RefreshIfDue();
            if (closed) return;
        }
        seconds = clock.Elapsed.TotalSeconds;
        long now=FishingGame.Now;
        game.Advance(now);
        if(revision!=game.Revision || now>=nextFishUi || now<nextFishUi-1000) RefreshFishing(now);
        bool active = Motion.Falling(sky) || (game.Active && game.Data.Hook!=null);
        foreach (View v in views)
        {
            UpdateBite(now,v.Animation);
            v.Step(seconds, animals.Checked);
            if (v.Animation.Current != Motion.Visitor.None) active = true;
        }
        timer.Interval = economy.Checked ? 125 : active ? 42 : (views.Any(v => v.Accelerated) ? 75 : 160);
        if (verify && seconds >= 12)
        {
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
            timer.Dispose();
            biteAlerts.Dispose();
            tray.Visible = false;
            if (sceneDialog != null) sceneDialog.Dispose();
            if(fishingDialog!=null) fishingDialog.Dispose();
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
        bool verify = args.Length == 1 && args[0] == "--verify";
        using (var singleton = new System.Threading.Mutex(false, @"Local\LakeView.Wallpaper" + (verify ? ".Verify" : "")))
        {
            try { if (!singleton.WaitOne(0)) return verify ? 2 : 0; }
            catch (System.Threading.AbandonedMutexException) { }
            try
            {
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
