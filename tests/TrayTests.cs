using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class TrayTests
{
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int command);

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr handle,int index);
    // ContainsFocus is local to our UI thread even when another app owns the keyboard.
    private static void CheckCard(BiteCard card,IntPtr before)
    {
        Require(card!=null && card.TopMost && IsWindowVisible(card.Handle)
            && Screen.AllScreens.Any(screen=>screen.WorkingArea.Contains(card.Bounds)), "visible countdown");
        Require((GetWindowLong(card.Handle,-20)&0x08000000)!=0 && GetForegroundWindow()==before
            && before!=card.Handle,"countdown preserves foreground window");
    }

    private static bool Inspect<T>(string action) where T : Form
    {
        Application.DoEvents();
        var dialogs = Application.OpenForms.OfType<T>().ToArray();
        var dialog = dialogs.Single();
        bool visible = IsWindowVisible(dialog.Handle);
        bool onScreen = Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(dialog.Bounds));
        Console.WriteLine("{0} count={1} Visible={2} IsWindowVisible={3} onScreen={4}",
            action, dialogs.Length, dialog.Visible, visible, onScreen);
        return visible && onScreen && dialog.WindowState != FormWindowState.Minimized;
    }

    private static int SceneTest(DesktopWeather weather, ContextMenuStrip menu)
    {
        SceneDialog dialog = null;
        SceneOptions saved = new SceneOptions(), value = saved;
        var item = menu.Items.Add("自由设置…", null, delegate {
            if (dialog == null || dialog.IsDisposed)
            {
                dialog = new SceneDialog(weather, saved, x => value = x, x => { saved = x; return true; });
                dialog.FormClosed += delegate { value = saved; };
            }
            WeatherSettings.Present(dialog);
        });
        item.PerformClick();
        bool ok = Inspect<SceneDialog>("first");
        item.PerformClick();
        ok &= Inspect<SceneDialog>("again");
        ShowWindow(dialog.Handle, 0);
        item.PerformClick();
        ok &= Inspect<SceneDialog>("restore-hidden");
        Action<string> click = text => dialog.Controls.OfType<Button>().Single(b => b.Text == text).PerformClick();
        dialog.Controls.OfType<TrackBar>().Single().Value = 1083;
        click(SceneOptions.WaterNames[1]);
        ok &= value.Water==WaterScene.River && saved.Water==WaterScene.Lake;
        click(SceneOptions.WeatherNames[6]);
        click(SceneOptions.SeasonNames[3]);
        ok &= value.Minute == 1083 && value.Weather == WeatherChoice.Thunder && value.Season == SeasonChoice.Autumn;
        click(Ui.S("scene.cancel"));
        ok &= value.Automatic && value.Water==WaterScene.Lake && dialog.IsDisposed;
        item.PerformClick();
        ok &= Inspect<SceneDialog>("reopen");
        dialog.Controls.OfType<DateTimePicker>().Single().Value = DateTime.Today.AddMinutes(425);
        click(SceneOptions.WaterNames[3]);
        click(SceneOptions.WeatherNames[7]);
        click(SceneOptions.SeasonNames[4]);
        click(Ui.S("scene.save"));
        ok &= saved.Water==WaterScene.Sea && saved.Minute == 425 && saved.Season == SeasonChoice.Winter && saved.Weather == WeatherChoice.Snow;
        item.PerformClick();
        ok &= dialog.Controls.OfType<TrackBar>().Single().Value == 425;
        using (var image = new Bitmap(dialog.Width, dialog.Height))
        {
            dialog.DrawToBitmap(image, new Rectangle(Point.Empty, dialog.Size));
            image.Save(Path.Combine(Application.StartupPath, "scene-dialog.png"));
        }
        click(Ui.S("scene.reset"));
        ok &= value.Automatic && value.Water==WaterScene.Sea;
        dialog.Close();
        ok &= value == saved && !saved.Automatic;
        Console.WriteLine("Preview, cancel, save, reopen, reset, close: " + ok);
        return ok ? 0 : 1;
    }

    static int FishTest(ContextMenuStrip menu)
    {
        FishDialog form=null;
        var game=new FishingGame(null,new Random(5),FishingWater.At(null,DateTimeOffset.Now,SeasonChoice.Summer,null),FishingGame.Now);
        var open=menu.Items.Add("湖畔垂钓…",null,delegate {
            if(form==null || form.IsDisposed) form=new FishDialog(game,delegate{game.Lift(FishingGame.Now);});
            WeatherSettings.Present(form);
        });
        open.PerformClick();
        bool ok=Inspect<FishDialog>("first");
        open.PerformClick();ok&=Inspect<FishDialog>("again");
        ShowWindow(form.Handle,0);
        open.PerformClick();ok&=Inspect<FishDialog>("restore-hidden");
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var handler=typeof(FishDialog).GetMethod("OnMouseClick",flags);
        Action<int,int> click=delegate(int x,int y) {
            form.Refresh();
            var e=new MouseEventArgs(MouseButtons.Left,1,x*form.ClientSize.Width/864,y*form.ClientSize.Height/618,0);
            handler.Invoke(form,new object[]{e});
        };
        click(782,318);ok&=!game.Data.Notify;
        click(782,355);ok&=!game.Data.CatchAnimation;
        click(782,355);ok&=game.Data.CatchAnimation;
        click(573,33);click(339,222);
        ok&=game.Data.Stock[1]==5 && game.Data.Coins==72;
        click(275,36);click(264,376);
        ok&=game.Data.Bait==1 && game.Data.Stock[1]==4 && game.Data.Status.Contains(Fish.Baits[1]);
        long due=game.Data.Due;
        click(264,376);
        ok&=game.Data.Stock[1]==4 && game.Data.Due==due;
        game.Data.Due=FishingGame.Now-2200; game.Advance(FishingGame.Now);
        click(681,167);
        ok&=game.Data.Bag.Count==1 && game.Data.Stock[1]==3;
        click(459,29);click(743,185);ok&=game.Data.Bag.Count==1;
        click(738,189);ok&=game.Data.Bag.Count==0 && game.Data.Coins>72;
        game.Data.Due=FishingGame.Now-1000;game.Advance(FishingGame.Now);
        typeof(FishDialog).GetMethod("ProcessCmdKey",flags).Invoke(form,new object[]{new Message(),Keys.Space});
        ok&=game.Data.Bag.Count==1 && game.Data.Stock[1]==2;
        click(275,36);
        click(88,376);click(264,376);
        click(88,376);click(264,376);
        ok&=game.Data.Bait==1 && game.Data.Stock[1]==0;
        click(264,376);click(88,376);
        ok&=game.Data.Bait==0 && game.Data.Stock[1]==0;
        form.Close();open.PerformClick();
        ok&=Inspect<FishDialog>("reopen");
        form.Close();
        Console.WriteLine("Notify, buy, equip, lift, confirm, sale, space: "+ok);
        return ok?0:1;
    }

    static void Require(bool ok,string label)
    {
        if(!ok)throw new Exception(label);
    }

    private static void Snapshot(Form f,string name)
    {
        using(var bmp=new Bitmap(f.Width,f.Height))
        {
            f.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
            bmp.Save(Path.Combine(Application.StartupPath,name+".png"));
        }
    }

    private static int LanguageTest(DesktopWeather weather)
    {
        long now=FishingGame.Now;
        var city=Cities.Find(1815577);
        var game=new FishingGame(null,new Random(38),FishingWater.At(city,DateTimeOffset.Now,SeasonChoice.Summer,null),now);
        var original=new SceneOptions();
        var choice=original;
        using(var scene=new SceneDialog(weather,original,x=>choice=x,x=>true))
        using(var form=new WeatherDialog(weather))
        using(var fish=new FishDialog(game,delegate{}))
        {
            WeatherSettings.Present(scene);
            var slider=scene.Controls.OfType<TrackBar>().Single();
            slider.Value=1023;
            scene.Controls.OfType<Button>().Single(b=>b.Text==SceneOptions.WaterNames[2]).PerformClick();
            WeatherSettings.Present(form);
            var query=form.Controls.OfType<TextBox>().Single();
            var results=form.Controls.OfType<ListBox>().Single();
            query.Text="Changsha";
            results.Items.Add(city);
            results.SelectedIndex=0;
            var consent=form.Controls.OfType<CheckBox>().Single();
            consent.Checked=true;
            WeatherSettings.Present(fish);
            game.Data.Coins=392;
            for(int i=0;i<30;i++)
            {
                var row=new Landing {Id=i,Grams=1430,At=now,Place="Changsha  ·  温水湖  ·  夏季  ·  17:03  ·  多云  ·  小鱼虾"};
                game.Data.Bag.Add(row);
                game.Data.Count[i]=1;
                game.Data.Best[i]=row.Grams;
                game.Data.Last=row;
            }
            game.Data.Message="图鉴点亮  ·  镜鲤  1.43 kg";
            string[] title={"湖光 · 湖畔垂钓","湖光 · 湖畔垂釣","LakeView · Lakeside fishing"};
            string[] names={"长沙市","長沙市","Changsha"};
            long due=game.Data.Due;
            foreach(var code in new[]{"zh-CN","zh-TW","en-US"})
            {
                Ui.Select(null,code);
                form.ApplyLanguage();
                scene.ApplyLanguage();
                fish.ApplyLanguage();
                game.Water=FishingWater.At(city,new DateTimeOffset(2026,8,1,17,3,0,TimeSpan.Zero),SeasonChoice.Summer,null);
                Application.DoEvents();
                Require(city.name==names[Ui.Column] && results.SelectedIndex==0 && query.Text=="Changsha" && consent.Checked,"preserve selection");
                Require(choice.Water==WaterScene.Stream && scene.Controls.OfType<Button>().Any(b=>b.Text==SceneOptions.WaterNames[2]),"localized water");
                Require(choice.Minute==1023 && slider.Value==1023 && !scene.Controls.OfType<CheckBox>().Single().Checked,"preserve scene");
                Require(fish.Text==title[Ui.Column] && game.Data.Due==due && game.Data.Coins==392 && game.Data.Bag.Count==30,"preserve progress");
                Require(game.Data.Status.Contains(Fish.All[29].Name) && game.Data.Last.DisplayPlace.Contains(Fish.Baits[3]),"legacy catch translation");
                foreach(var control in form.Controls.OfType<Button>().Concat(scene.Controls.OfType<Button>()))
                    Require(TextRenderer.MeasureText(control.Text,control.Font).Width<=control.Width-5,"button width "+control.Text);
                Snapshot(form,"weather-live-"+code);
                Snapshot(scene,"scene-"+code);
                for(int tab=0;tab<4;tab++)
                {
                    fish.ShowPage(tab);
                    Snapshot(fish,"fishing-"+code+"-"+tab);
                }
                Console.WriteLine("PASS: live language "+code+" with pending query, consent, scene and catch history");
            }
            game.Data.Due=now-120000;
            game.Advance(now);
            var hook=game.Data.Hook;
            foreach(var code in new[]{"en-US","zh-TW","zh-CN"})
            {
                Ui.Select(null,code);
                city.ApplyLanguage();
                game.Water=FishingWater.At(city,DateTimeOffset.Now,SeasonChoice.Summer,null);
                fish.ApplyLanguage();
                fish.ShowPage(0);
                Snapshot(fish,"bite-"+code);
                Require(hook!=null && hook==game.Data.Hook && game.Countdown(now)=="8:00","hook state survives language change");
            }
            // DrawToBitmap is synchronous, but the last language change also
            // queued normal window messages. Finish those before tearing down.
            Application.DoEvents();
            fish.Close();
            form.Close();
            scene.Close();
            Application.DoEvents();
            Require(fish.IsDisposed && form.IsDisposed && scene.IsDisposed &&
                Application.OpenForms.Count==0,"language windows closed");
            Console.WriteLine("PASS: language windows closed");
        }
        return 0;
    }

    private static int PermissionTest(DesktopWeather weather)
    {
        int prompted=0,opened=0,attempts=0;
        using (var dialog=new WeatherDialog(weather,delegate {
            attempts++;
            if(attempts<=2) throw new UnauthorizedAccessException();
            if(attempts==3) throw new TimeoutException();
            return System.Threading.Tasks.Task.FromResult(new[]{Cities.Find(1815577)});
        }, delegate{opened++;}))
        using(var timer=new Timer { Interval=65 })
        {
            WeatherSettings.Present(dialog);
            var locate=(Button)dialog.Controls["Locate"];
            timer.Tick+=delegate {
                var prompt=Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x.Name=="LocationPermission");
                if(prompt==null)return;
                prompted++;
                Snapshot(prompt,"permission-"+System.Globalization.CultureInfo.CurrentUICulture.Name);
                ((Button)prompt.Controls[prompted==1 ? "ManualSearch" : "OpenPrivacy"]).PerformClick();
            };
            timer.Start();
            locate.PerformClick();
            Require(prompted==1 && opened==0 && locate.Enabled,"permission manual path");
            locate.PerformClick();
            Require(prompted==2 && opened==1 && locate.Enabled,"permission settings path");
            locate.PerformClick();
            Require(prompted==2 && opened==1,"timeout should not prompt");
            locate.PerformClick();
            Require(dialog.Controls.OfType<ListBox>().Single().Items.Count==1 && weather.City==null,"retry and await selection");
            Console.WriteLine("PASS: simulated denial, cancel, settings, timeout and retry without real location");
        }
        return 0;
    }

    private static int AlertTest()
    {
        long now=FishingGame.Now;
        var game=new FishingGame(null,new Random(19),FishingWater.At(null,DateTimeOffset.Now,SeasonChoice.Summer,null),now);
        int caught=0;
        bool ready=true;
        using(var normal=new Icon(typeof(TrayTests).Assembly.GetManifestResourceStream("LakeView.ico"),32,32))
        using(var mark=new Icon(typeof(TrayTests).Assembly.GetManifestResourceStream("Bite.ico"),16,16))
        using(var tray=new NotifyIcon { Icon=normal,Visible=false })
        using(var alerts=new BiteAlerts(tray,game,normal,mark,delegate {if(game.Lift(FishingGame.Now)) caught++;},()=>ready))
        {
            Func<BiteCard> current=()=>Application.OpenForms.OfType<BiteCard>().SingleOrDefault();
            Action<BiteCard> click=card=>typeof(BiteCard).GetMethod("OnMouseClick",System.Reflection.BindingFlags.Instance|
                System.Reflection.BindingFlags.NonPublic).Invoke(card,new object[]{new MouseEventArgs(MouseButtons.Left,1,30,40,0)});
            var before=GetForegroundWindow();
            long scheduled=game.Data.Due;
            alerts.Test(now); Application.DoEvents();
            Require(current()!=null && current().Preview && current().Visible,"preview");
            var testCard=current();
            string savedLanguage=Ui.Choice;
            Ui.Select(null,Ui.Chinese ? "en-US" : "zh-TW");
            alerts.ApplyLanguage();
            Require(current()==testCard && current().Text==Ui.S("alert.previewTitle"),"localize the existing preview");
            Ui.Select(null,savedLanguage);
            alerts.ApplyLanguage();
            CheckCard(current(),before);
            click(current());
            Require(!alerts.Testing && current()==null && scheduled==game.Data.Due && caught==0,"preview isolated");
            alerts.Test(now);
            var preview=current();
            game.Data.Due=now;
            game.Bite+=delegate { alerts.Sync(now); };
            game.Advance(now); Application.DoEvents();
            var first=current();
            CheckCard(first,before);
            Require(preview.IsDisposed && !first.Preview && !alerts.Testing && caught==0,"bite supersedes preview");
            Require(!tray.Visible && first.Due==game.Data.Due,"countdown works independently of tray visibility");
            Snapshot(first,"countdown-"+System.Globalization.CultureInfo.CurrentUICulture.Name);
            alerts.Sync(now+120000);
            Require(current()==first && tray.Icon==mark && game.Remaining(now+120000)==480,"visible after 2 minutes");
            ready=false; alerts.Sync(now+121000);
            Require(current()==null && tray.Icon==mark,"presentation hides only the card");
            ready=true; alerts.Sync(now+122000);
            Require(current()!=null,"return to desktop");
            current().Close();
            alerts.Sync(now+123000);
            Require(current()==null && caught==0 && tray.Icon==mark,"dismiss only");
            game.Notifications(); alerts.Sync(now+124000);
            Require(current()==null && tray.Icon==normal,"disabled");
            game.Notifications();alerts.Sync(now+125000);
            Require(current()!=null,"reenable during bite");
            game.Toggle(now+126000);alerts.Sync(now+126000);
            Require(current()==null && tray.Icon==normal,"hidden on mode off");
            game.Toggle(now+127000);alerts.Sync(now+127000);
            Require(current()!=null,"restored in same hook window");
            click(current());alerts.Sync(FishingGame.Now);
            Require(caught==1 && game.Data.Bag.Count==1 && current()==null && tray.Icon==normal,"click reels once");
            game.Data.Due=now;
            game.Advance(now);
            alerts.Sync(now+599999);
            Require(current()!=null && game.Countdown(now+599999)=="0:01","last second");
            game.Advance(now+600000);alerts.Sync(now+600000);
            Require(current()==null && game.Data.Escaped==1 && tray.Icon==normal,"automatic cleanup");
            alerts.Test(now+600001);
            alerts.Sync(now+612001);
            Require(!alerts.Testing && current()==null && caught==1 && tray.Icon==normal,"preview expires without a catch");
            Console.WriteLine("PASS: test, suppression, click, resume and ten-minute alert expiry");
        }
        return 0;
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length>1) System.Threading.Thread.CurrentThread.CurrentUICulture =
                System.Globalization.CultureInfo.GetCultureInfo(args[1]);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // Match the app and send UI exceptions to the failing test, never
            // to a modal exception dialog inside a window callback.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            using (var weather = new DesktopWeather(Path.GetTempPath(), false))
            using (var menu = new ContextMenuStrip())
            using (var controller = new WeatherSettings(weather, SystemIcons.Application))
            {
                if(args.Length>0 && args[0]=="language")return LanguageTest(weather);
                if(args.Length>0 && args[0]=="alert")return AlertTest();
                if(args.Length>0 && args[0]=="permission")return PermissionTest(weather);
                if(args.Length>0 && args[0]=="fish")return FishTest(menu);
                if (args.Length > 0 && args[0] == "scene") return SceneTest(weather, menu);
                var item = menu.Items.Add("天气与位置…", null, delegate { controller.Configure(); });
                item.PerformClick();
                bool ok = Inspect<WeatherDialog>("first");
                item.PerformClick();
                ok &= Inspect<WeatherDialog>("again");
                var first = Application.OpenForms.OfType<WeatherDialog>().Single();
                using (var preview = new Bitmap(first.Width, first.Height))
                {
                    first.DrawToBitmap(preview,new Rectangle(Point.Empty,preview.Size));
                    preview.Save(Path.Combine(Application.StartupPath,"weather-"+System.Globalization.CultureInfo.CurrentUICulture.Name+".png"));
                }
                ShowWindow(first.Handle, 0);
                item.PerformClick();
                ok &= Inspect<WeatherDialog>("restore-hidden");
                first.Close();
                item.PerformClick();
                ok &= Inspect<WeatherDialog>("reopen");
                return ok ? 0 : 1;
            }
        }
        catch(Exception ex) { Console.Error.WriteLine(ex); return 2; }
    }
}
