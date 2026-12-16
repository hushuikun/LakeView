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
        click("雷雨");
        click("秋");
        ok &= value.Minute == 1083 && value.Weather == WeatherChoice.Thunder && value.Season == SeasonChoice.Autumn;
        click("取消");
        ok &= value.Automatic && dialog.IsDisposed;
        item.PerformClick();
        ok &= Inspect<SceneDialog>("reopen");
        dialog.Controls.OfType<DateTimePicker>().Single().Value = DateTime.Today.AddMinutes(425);
        click("下雪");
        click("冬");
        click("保存");
        ok &= saved.Minute == 425 && saved.Season == SeasonChoice.Winter && saved.Weather == WeatherChoice.Snow;
        item.PerformClick();
        ok &= dialog.Controls.OfType<TrackBar>().Single().Value == 425;
        using (var image = new Bitmap(dialog.Width, dialog.Height))
        {
            dialog.DrawToBitmap(image, new Rectangle(Point.Empty, dialog.Size));
            image.Save(Path.Combine(Application.StartupPath, "scene-dialog.png"));
        }
        click("全部跟随现实");
        ok &= value.Automatic;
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
        click(573,33);click(339,222);
        ok&=game.Data.Stock[1]==5 && game.Data.Coins==72;
        click(275,36);click(264,376);ok&=game.Data.Bait==1;
        game.Data.Due=FishingGame.Now-2200; game.Advance(FishingGame.Now);
        click(681,167);
        ok&=game.Data.Bag.Count==1 && game.Data.Stock[1]==4;
        click(459,29);click(743,185);ok&=game.Data.Bag.Count==1;
        click(738,189);ok&=game.Data.Bag.Count==0 && game.Data.Coins>72;
        game.Data.Due=FishingGame.Now-1000;game.Advance(FishingGame.Now);
        typeof(FishDialog).GetMethod("ProcessCmdKey",flags).Invoke(form,new object[]{new Message(),Keys.Space});
        ok&=game.Data.Bag.Count==1;
        form.Close();open.PerformClick();
        ok&=Inspect<FishDialog>("reopen");
        form.Close();
        Console.WriteLine("Notify, buy, equip, lift, confirm, sale, space: "+ok);
        return ok?0:1;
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
            using (var weather = new DesktopWeather(Path.GetTempPath(), false))
            using (var menu = new ContextMenuStrip())
            using (var controller = new WeatherSettings(weather, SystemIcons.Application))
            {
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
