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
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    // Real-DPI layout: labels used to autosize against the scaled font and
    // overflow the dialog on 150% displays. Run with "realdpi".
    static void PrintLayout(Form form,string name)
    {
        float factor;
        using(var g=form.CreateGraphics()) factor=g.DpiX/96f;
        Console.WriteLine("REALDPI {0} client={1} factor={2} font={3}",name,form.ClientSize,factor,form.Font.Size);
        bool ok=true;
        foreach(Control c in form.Controls)
        {
            if(!c.Visible) continue;
            var text=c.Text.Replace("\n","\\n");
            if(text.Length>18) text=text.Substring(0,18)+"…";
            Console.WriteLine("  {0} bounds={1} font={2} autosize={3} {4}",
                c.GetType().Name,c.Bounds,c.Font.Size,c is Label ? ((Label)c).AutoSize.ToString() : "-",text);
            if(c is Label && !(c is LinkLabel) && !(c is CheckBox))
            {
                var label=(Label)c;
                var need=TextRenderer.MeasureText(label.Text,label.Font,new Size(label.Width,10000),
                    TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
                if(need.Height>label.Height+2) { ok=false; Console.WriteLine("    CLIPPED needs {0}",need); }
            }
            if(c.Right>form.ClientSize.Width+1 || c.Bottom>form.ClientSize.Height+1)
            {
                ok=false; Console.WriteLine("    OUTSIDE client");
            }
        }
        Require(ok,name+" real DPI layout");
    }

    static int RealDpiTest(DesktopWeather weather)
    {
        Ui.Select(null,"zh-CN");
        var game=new FishingGame(null,new Random(31),FishingWater.At(null,DateTimeOffset.Now,SeasonChoice.Summer,null),FishingGame.Now);
        SetProgress(game.Data,50,20,12,12);
        var original=new SceneOptions();
        using(var scene=new SceneDialog(weather,original,game.Data,x=>{},x=>true))
        using(var form=new WeatherDialog(weather))
        using(var guide=new WelcomeDialog(c=>{},()=>{},()=>{},true))
        using(var settings=new SettingsDialog(weather,original,game.Data,x=>{},x=>true))
        {
            WeatherSettings.Present(scene);
            Application.DoEvents();
            Snapshot(scene,"realdpi-scene");
            PrintLayout(scene,"scene");
            WeatherSettings.Present(form);
            Application.DoEvents();
            Snapshot(form,"realdpi-weather");
            PrintLayout(form,"weather");
            WeatherSettings.Present(guide);
            Application.DoEvents();
            Snapshot(guide,"realdpi-welcome");
            PrintLayout(guide,"welcome");
            WeatherSettings.Present(settings);
            Application.DoEvents();
            Snapshot(settings,"realdpi-settings-scene");
            settings.SelectTab(SettingsDialog.TabWeather);
            Application.DoEvents();
            Snapshot(settings,"realdpi-settings-weather");
            settings.Close();
            form.Close(); guide.Close(); scene.Close();
        }
        Console.WriteLine("PASS: real DPI layout");
        return 0;
    }
    static int SettingsTest(DesktopWeather weather)
    {
        Ui.Select(null,"zh-CN");
        var game=new FishingGame(null,new Random(33),FishingWater.At(null,DateTimeOffset.Now,SeasonChoice.Summer,null),FishingGame.Now);
        SetProgress(game.Data,50,20,12,12);
        var original=new SceneOptions(); var choice=original;
        bool saved=false;
        using(var dialog=new SettingsDialog(weather,original,game.Data,x=>choice=x,x=>{saved=true; return true;}))
        {
            WeatherSettings.Present(dialog);
            Application.DoEvents();
            Require(dialog.Visible && dialog.Text==Ui.S("settings.title"),"merged dialog visible");
            Console.WriteLine("SETTINGS dialog={0} sceneVisible={1} sceneNative={2} weatherVisible={3} handle={4} sceneHandle={5} sceneBounds={6}",
                dialog.Bounds,dialog.Scene.Visible,IsWindowVisible(dialog.Scene.Handle),dialog.WeatherTab.Visible,
                dialog.Handle,dialog.Scene.Handle,dialog.Scene.Bounds);
            Snapshot(dialog,"settings-scene");
            Require(dialog.Scene != null && dialog.Scene.Visible,"scene tab shown");
            Require(!dialog.WeatherTab.Visible,"weather tab hidden");
            dialog.Scene.Controls.OfType<TrackBar>().Single().Value=1023;
            Require(choice.Minute==1023,"scene preview works");
            dialog.Scene.Controls.OfType<Button>().Single(b=>b.Text==Ui.S("scene.save")).PerformClick();
            Application.DoEvents();
            Require(saved && dialog.IsDisposed,"scene save closes merged dialog");
        }
        var original2=new SceneOptions();
        using(var dialog=new SettingsDialog(weather,original2,game.Data,x=>{},x=>true,null,null,SettingsDialog.TabWeather))
        {
            WeatherSettings.Present(dialog);
            Application.DoEvents();
            Require(dialog.Visible && dialog.WeatherTab.Visible && !dialog.Scene.Visible,"weather tab opens by request");
            Snapshot(dialog,"settings-weather");
            var query=dialog.WeatherTab.Controls.OfType<TextBox>().Single();
            Require(query.Height==dialog.WeatherTab.Controls.OfType<Button>().First(b=>b.Text==Ui.S("weather.search")).Height,"query aligned");
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(SettingsDialog).GetMethod("ProcessCmdKey",flags).Invoke(dialog,new object[]{new Message(),Keys.Escape});
            Require(dialog.IsDisposed,"escape closes merged dialog");
        }
        Console.WriteLine("PASS: merged scene and weather settings");
        return 0;
    }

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

    static void SetProgress(FishingSave data,int total,int species,int stream=0,int river=0)
    {
        Array.Clear(data.Count,0,data.Count.Length);
        for(int i=0;i<species;i++)
        {
            data.Count[i]=1;
            data.Best[i]=(Fish.All[i].Min+Fish.All[i].Max)/2;
        }
        data.Count[0]=total-species+1;
        data.StreamCatches=stream; data.RiverCatches=river;
    }

    private static int SceneTest(DesktopWeather weather, ContextMenuStrip menu)
    {
        SceneDialog dialog = null;
        var progress=new FishingSave();
        SceneOptions saved = new SceneOptions(), value = saved;
        var item = menu.Items.Add("自由设置…", null, delegate {
            if (dialog == null || dialog.IsDisposed)
            {
                dialog = new SceneDialog(weather, saved, progress, x => value = x, x => { saved = x; return true; });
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
        ok &= !dialog.Controls.OfType<Button>().Any(b => SceneOptions.WaterNames.Contains(b.Text))
            && !dialog.Controls.OfType<Label>().Any(l => (l.Tag as string) == "scene.water");
        dialog.Controls.OfType<TrackBar>().Single().Value = 1083;
        ok &= value.Water == WaterScene.Lake && value.Minute == 1083;
        Snapshot(dialog,"scene-locked");
        dialog.SelectWater(WaterScene.Stream);
        ok &= value.Water == WaterScene.Stream && saved.Water == WaterScene.Lake;
        dialog.SelectWater(WaterScene.Lake);
        click(SceneOptions.WeatherNames[6]);
        click(SceneOptions.SeasonNames[3]);
        ok &= value.Minute == 1083 && value.Weather == WeatherChoice.Thunder && value.Season == SeasonChoice.Autumn;
        click(Ui.S("scene.cancel"));
        ok &= value.Automatic && value.Water==WaterScene.Lake && dialog.IsDisposed;
        item.PerformClick();
        ok &= Inspect<SceneDialog>("reopen");
        dialog.Controls.OfType<DateTimePicker>().Single().Value = DateTime.Today.AddMinutes(425);
        click(SceneOptions.WeatherNames[7]);
        click(SceneOptions.SeasonNames[4]);
        click(Ui.S("scene.save"));
        ok &= saved.Water==WaterScene.Lake && saved.Minute == 425 && saved.Season == SeasonChoice.Winter && saved.Weather == WeatherChoice.Snow;
        item.PerformClick();
        ok &= dialog.Controls.OfType<TrackBar>().Single().Value == 425;
        using (var image = new Bitmap(dialog.Width, dialog.Height))
        {
            dialog.DrawToBitmap(image, new Rectangle(Point.Empty, dialog.Size));
            image.Save(Path.Combine(Application.StartupPath, "scene-dialog.png"));
        }
        click(Ui.S("scene.reset"));
        ok &= value.Automatic && value.Water==WaterScene.Lake;
        dialog.Close();
        ok &= value == saved && !saved.Automatic;
        Console.WriteLine("Preview, cancel, save, reopen, reset, close: " + ok);
        return ok ? 0 : 1;
    }

    static int WelcomeTest()
    {
        var root=Path.Combine(Path.GetTempPath(),"LakeView-"+Guid.NewGuid().ToString("N"));
        var file=Path.Combine(root,"fishing.json.bak");
        try
        {
            Require(WelcomeDialog.FirstLaunch(root),"new profile");
            Directory.CreateDirectory(root);
            File.WriteAllText(file,"{}");
            Require(!WelcomeDialog.FirstLaunch(root),"existing profile");
        }
        finally {File.Delete(file); Directory.Delete(root);}
        int opened=0;
        foreach(var code in new[]{"en-US","zh-TW","zh-CN"})
        {
            using(var guide=new WelcomeDialog(c=>Ui.Select(null,c),()=>opened=1,()=>opened=2,true))
            {
                WeatherSettings.Present(guide);
                Require(Inspect<WelcomeDialog>("welcome"),"welcome visible");
                var combo=guide.Controls.OfType<ComboBox>().Single();
                combo.SelectedIndex=Array.IndexOf(Ui.Codes,code);
                Application.DoEvents();
                Require(Ui.Choice==code && guide.Text==Ui.S("welcome.title"),"welcome language");
                Snapshot(guide,"welcome-"+code);
                var buttons=guide.Controls.OfType<Button>();
                foreach(var b in buttons)
                    Require(TextRenderer.MeasureText(b.Text,b.Font).Width<=b.Width-6,"welcome button width "+b.Text);
                var fish=buttons.Single(b=>(string)b.Tag=="tray.fish");
                int original=guide.Height;
                guide.SetFishing(false);
                Require(!fish.Visible && guide.Height<original,"hide fishing tutorial");
                guide.SetFishing(true);
                Require(fish.Visible && guide.Height==original,"restore guide");
                buttons.Single(b=>(string)b.Tag=="tray.settings").PerformClick();
                Require(opened==1 && guide.IsDisposed,"open merged settings");
            }
        }
        return 0;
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
        click(362,32);
        click(222,98);
        ok&=form.VisibleSpecies().SequenceEqual(Enumerable.Range(0,30));
        SetProgress(game.Data,10,6);
        ok&=form.VisibleSpecies().Length==33 && !form.VisibleSpecies().Contains(37);
        SetProgress(game.Data,5,4);
        game.Data.LegacyStage=1;
        Snapshot(form,"guide-unlocked");
        ok&=form.VisibleSpecies().Length==33 && form.VisibleSpecies().Count(id=>game.Data.Count[id]>0)==4;
        game.Data.LegacyStage=0;
        SetProgress(game.Data,25,12,8);
        ok&=form.VisibleSpecies().Length==36 && !form.VisibleSpecies().Contains(40);
        SetProgress(game.Data,50,20,12,12);
        ok&=form.VisibleSpecies().Length==42;
        click(795,104);
        var keyHandler=typeof(FishDialog).GetMethod("ProcessCmdKey",flags);
        var pageField=typeof(FishDialog).GetField("page",flags);
        foreach(var key in new[]{Keys.Right,Keys.PageDown,Keys.Left,Keys.PageUp})
        {
            keyHandler.Invoke(form,new object[]{new Message(),key});
            int expected=key==Keys.Left ? 1 : key==Keys.PageUp ? 0 : 2;
            ok&=(int)pageField.GetValue(form)==expected;
        }
        click(795,104); click(795,104);
        var lake=game.Water;
        game.Water=lake.In(WaterScene.Sea);
        form.Refresh();
        ok&=form.VisibleSpecies().SequenceEqual(Enumerable.Range(40,6));
        long originalDue=game.Data.Due;
        click(523,98);
        ok&=form.VisibleSpecies().Length==42;
        click(601,137);
        ok&=form.VisibleSpecies().Length==20;
        click(772,137);
        ok&=form.VisibleSpecies().Length==22;
        click(223,98);
        ok&=form.VisibleSpecies().SequenceEqual(Enumerable.Range(20,10));
        click(88,98);
        ok&=form.VisibleSpecies().Length==6;
        click(601,137);
        ok&=form.VisibleSpecies().Length==0;
        click(430,390);
        ok&=form.VisibleSpecies().Length==6 && game.Water.Scene==WaterScene.Sea && game.Data.Due==originalDue;
        Snapshot(form,"guide-sea-filters");
        game.Water=lake;
        click(275,36);
        click(782,376);ok&=!game.Data.Notify;
        click(782,440);ok&=!game.Data.CatchAnimation;
        click(782,440);ok&=game.Data.CatchAnimation;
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
        click(459,29);click(743,210);ok&=game.Data.Bag.Count==1;
        click(738,210);ok&=game.Data.Bag.Count==0 && game.Data.Coins>72;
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

    static void Press(Form form,Keys key)
    {
        if(!form.Visible && form is FishDialog)
        {
            using(var image=new Bitmap(form.ClientSize.Width,form.ClientSize.Height))
            using(var g=Graphics.FromImage(image))
                ((FishDialog)form).PaintFrame(g,image.Size,FishingGame.Now);
        }
        else form.Refresh();
        var handler=form.GetType().GetMethod("ProcessCmdKey",
            System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        Require((bool)handler.Invoke(form,new object[]{new Message(),key}),"key "+key);
    }

    static void FitTest(Form form,Rectangle area,float factor,bool interactive)
    {
        if(interactive) WeatherSettings.Present(form);
        Application.DoEvents();
        // Exercise the actual controls and scrollbars without changing Windows DPI.
        form.AutoScaleMode=AutoScaleMode.None;
        using(var font=new Font(form.Font.FontFamily,form.Font.Size*factor))
        {
            form.Scale(new SizeF(factor,factor));
            form.Font=font;
            int scaledHeight=form.Height;
            if(!interactive) form.AutoScrollMinSize=form.ClientSize;
            PanelTheme.Fit(form,area);
            Application.DoEvents();
            Require(area.Contains(form.Bounds),"bounds "+form.Text+" "+form.Bounds);
            if(factor>1 && scaledHeight>area.Height) Require(form.DisplayRectangle.Height>form.ClientSize.Height,"scrolling enabled "+form.Text);
            foreach(Control control in form.Controls)
            {
                if(control is Label && !(control is LinkLabel) && control.Text.Length>0)
                {
                    var size=TextRenderer.MeasureText(control.Text,control.Font,new Size(control.Width,10000),
                        TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
                    Require(size.Height<=control.Height || ((Label)control).AutoEllipsis,
                        "wrapped text "+control.Text+" "+size.Height+" > "+control.Height);
                }
                if(!control.Enabled || !control.TabStop) continue;
                if(interactive) form.ScrollControlIntoView(control);
                var bounds=interactive ? form.ClientRectangle : form.DisplayRectangle;
                Require(bounds.Contains(control.Bounds) && control.Width<=form.ClientSize.Width &&
                    control.Height<=form.ClientSize.Height,"unreachable "+control.Text+" "+control.Bounds+" "+bounds);
                if(control is Button)
                    Require(TextRenderer.MeasureText(control.Text,control.Font).Width<=control.Width-4,"button "+control.Text);
            }
            if(interactive)
            {
                form.ScrollControlIntoView((Control)form.AcceptButton);
                Require(form.ClientRectangle.Contains(((Control)form.AcceptButton).Bounds),"default button");
            }
            else Require(!form.Visible && Application.OpenForms.Count==0,"no test windows");
            form.Font=SystemFonts.MessageBoxFont;
        }
    }

    static void MapTest(string code)
    {
        var lake=FishingWater.At(null,DateTimeOffset.Now,SeasonChoice.Summer,null);
        var game=new FishingGame(null,new Random(31),lake,FishingGame.Now);
        int switches=0;
        using(var f=new FishDialog(game,delegate{},water=>{
            switches++;
            game.Water=lake.In(water);
            return true;
        }))
        using(var image=new Bitmap(864,618))
        using(var g=Graphics.FromImage(image))
        {
            var handler=typeof(FishDialog).GetMethod("OnMouseClick",
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            Action<int,int> click=(x,y)=>{
                f.PaintFrame(g,image.Size,FishingGame.Now);
                var e=new MouseEventArgs(MouseButtons.Left,1,x*f.ClientSize.Width/864,y*f.ClientSize.Height/618,0);
                handler.Invoke(f,new object[]{e});
            };
            var d=game.Data;
            long due=d.Due;
            int bait=d.Bait;
            d.Wishes=2;
            SetProgress(d,10,6);
            click(700,112);
            f.PaintFrame(g,image.Size,FishingGame.Now);
            image.Save(Path.Combine(Application.StartupPath,"maps-"+code+".png"));
            click(730,540);
            Require(switches==0,"sea remains locked");
            d.Hook=new Landing{Id=0,Scene=WaterScene.Lake};
            click(730,312);
            Require(switches==0,"cannot switch with a bite");
            d.Hook=null;
            click(730,312);
            Require(switches==1 && game.Water.Scene==WaterScene.Stream && d.Bait==bait &&
                d.Wishes==2 && d.Due==due,"switch from dock without recast");
            for(int i=0;i<5;i++) Press(f,Keys.Tab);
            Press(f,Keys.Enter);
            Press(f,Keys.Escape);
            Require(!f.IsDisposed,"return to dock from maps");
            Require(!d.AutoLift && Ui.S("lift.auto").Contains("50%"),"manual lift by default");
            click(782,344);
            Require(d.AutoLift && !d.ManualCast && d.Due==due && d.Wishes==2 && d.Notify && d.CatchAnimation,
                "dock auto-reel leaves the current line and other settings intact");
            f.PaintFrame(g,image.Size,FishingGame.Now);
            image.Save(Path.Combine(Application.StartupPath,"auto-lift-"+code+".png"));
            click(782,344);
            Require(!d.AutoLift && d.Due==due,"dock manual lift restored");
            click(782,312);
            Require(d.ManualCast && !game.Ready && d.Due==due,"toggle leaves live line alone");
            click(782,408);
            Require(!d.CastAnimation && d.CatchAnimation && d.ManualCast && d.Due==due && d.Wishes==2,"dock cast animation only");
            click(700,165);
            Require(!game.Ready,"retrieve needs confirmation");
            click(700,165);
            Require(game.Ready,"retrieve returns to dock");
            f.PaintFrame(g,image.Size,FishingGame.Now);
            image.Save(Path.Combine(Application.StartupPath,"manual-"+code+".png"));
            click(102,506);
            click(782,213);
            f.PaintFrame(g,image.Size,FishingGame.Now);
            image.Save(Path.Combine(Application.StartupPath,"boxes-"+code+".png"));
            int before=d.Coins;
            click(352,514);
            Require(d.Coins==before-10 && d.Stock[Fish.Earthworm]==5,"buy earthworms");
            f.ShowPage(0);
            click(102,506);
            Require(game.Ready && d.Bait==Fish.Earthworm && d.Stock[Fish.Earthworm]==5,"prepare earthworms");
            f.PaintFrame(g,image.Size,FishingGame.Now);
            image.Save(Path.Combine(Application.StartupPath,"worms-"+code+".png"));
            Press(f,Keys.Space);
            Require(!game.Ready && d.Wishes==0 && d.Due>FishingGame.Now && d.Stock[Fish.Earthworm]==4,"space casts once");
            click(782,312);
            Require(!d.ManualCast && !d.CastAnimation,"back to auto with animation off");
            click(782,408);
            Require(d.CastAnimation && !d.ManualCast,"dock animation restored");

            f.ShowPage(2);
            long cast=d.Due;
            int coins=d.Coins;
            var catches=new[]{0,1,2,3,4,5,Fish.Starwake}.Select((id,i)=>new Landing{
                Id=id,Grams=1200+i*102,At=FishingGame.Now-i*1000,BonusPercent=i==6?8:0,
                Place=game.Water.Label
            }).ToArray();
            d.Bag.AddRange(catches);
            Action<string> save=name=>{
                f.PaintFrame(g,image.Size,FishingGame.Now);
                image.Save(Path.Combine(Application.StartupPath,name+"-"+code+".png"));
            };
            save("sales");
            click(404,102);
            click(310,105); click(310,105); // select all, clear
            click(532,105); // no selection
            click(795,187);
            save("sales-select");
            click(802,105);
            click(252,187);
            click(532,105);
            save("sales-review");
            Press(f,Keys.Escape);
            Require(!f.IsDisposed && d.Bag.Count==7 && d.Coins==coins,"cancel preserves catches");
            click(532,105);
            click(532,452);
            Require(d.Bag.SequenceEqual(catches.Where((c,i)=>i!=2 && i!=6)) &&
                d.Coins==coins+catches[2].Value+catches[6].Value && d.Due==cast,"sell across pages after cancel");
            click(532,105);
            click(302,452);
            Require(d.Bag.Count==5,"cancel sell all");
            click(532,105);
            var extra=new Landing{Id=4,Grams=750,At=FishingGame.Now};
            d.Bag.Add(extra);
            click(532,452);
            Require(d.Bag.Single()==extra && d.Coins==coins+catches.Sum(c=>c.Value) && d.Due==cast,
                "sell all includes other pages but excludes later catches");
            click(736,210); click(736,210);
            Require(d.Bag.Count==0 && d.Coins==coins+catches.Sum(c=>c.Value)+extra.Value,"single sale still works");
            Console.WriteLine("PASS: multi-select, sell all, cancel, late catch and individual sale "+code);
        }
    }

    static int SmallPanels(DesktopWeather weather,bool interactive)
    {
        foreach(var code in Ui.Codes.Skip(1))
        foreach(float scale in new[]{1f,1.5f,2f})
        {
            Ui.Select(null,code);
            if(scale==1) MapTest(code);
            var area=new Rectangle(0,0,scale==2 ? 1280 : 1024,680);
            var game=new FishingGame(null,new Random(31),FishingWater.At(null,DateTimeOffset.Now,SeasonChoice.Summer,null),FishingGame.Now);
            SetProgress(game.Data,50,20,12,12);
            using(var guide=new WelcomeDialog(c=>{},()=>{},()=>{},true))
            using(var scene=new SceneDialog(weather,new SceneOptions(),game.Data,x=>{},x=>true))
            using(var form=new WeatherDialog(weather))
            using(var fish=new FishDialog(game,delegate{}))
            {
                FitTest(guide,area,scale,interactive);
                guide.Close();
                FitTest(scene,area,scale,interactive);
                Require(!scene.Controls.OfType<Button>().Any(b => SceneOptions.WaterNames.Contains(b.Text))
                    && !scene.Controls.OfType<Label>().Any(l => (l.Tag as string) == "scene.water"),"water choices removed");
                scene.Close();
                form.Controls.OfType<TextBox>().Single().Text=new string('W',80);
                var list=form.Controls.OfType<ListBox>().Single();
                list.Items.Add(Cities.Find(1815577));
                list.SelectedIndex=0;
                FitTest(form,area,scale,interactive);
                Press(form,Keys.Escape);
                Require(form.IsDisposed && weather.City==null,"escape leaves location unchanged");

                if(interactive) WeatherSettings.Present(fish);
                fish.Fit(area,scale);
                Require(area.Contains(fish.Bounds),"dock bounds");
                game.Data.Coins=5100;
                long due=game.Data.Due;
                Press(fish,Keys.Control|Keys.Shift|Keys.Tab);
                // Four tabs, six bait packs, gear and float styles.
                for(int j=0;j<5+Fish.Baits.Length;j++) Press(fish,Keys.Tab);
                Press(fish,Keys.Enter);
                Press(fish,Keys.Tab);
                Press(fish,Keys.Enter);
                Require(game.Data.Coins==5100 && game.Data.FloatIndex==0,"await color confirmation");
                Press(fish,Keys.Escape);
                Require(!fish.IsDisposed && game.Data.Coins==5100,"cancel color");
                Press(fish,Keys.Enter);
                Press(fish,Keys.Enter);
                Require(game.Data.Coins==4500 && game.Data.FloatIndex==1 && game.Data.Due==due,"keyboard purchase");
                if(scale==2)
                {
                    using(var image=new Bitmap(fish.ClientSize.Width,fish.ClientSize.Height))
                    using(var g=Graphics.FromImage(image))
                    {
                        fish.PaintFrame(g,image.Size,FishingGame.Now);
                        image.Save(Path.Combine(Application.StartupPath,"float-shop-"+code+".png"));
                    }
                }
                Press(fish,Keys.Enter);
                Require(game.Data.FloatIndex==0 && game.Data.Coins==4500,"remove float style");
                Press(fish,Keys.Enter);
                Require(game.Data.FloatIndex==1 && game.Data.Coins==4500,"reuse purchased style");
                fish.ShowPage(3);
                for(int id=0;id<Tackle.Slots;id++)
                {
                    if(id>0) Press(fish,Keys.Right);
                    for(int j=0;j<11+Fish.Baits.Length;j++) Press(fish,Keys.Tab);
                    Press(fish,Keys.Enter);
                    int coins=game.Data.Coins;
                    int bit=1<<id;
                    Require((game.Data.EquippedTools&bit)!=0,"purchase gear");
                    Press(fish,Keys.Enter);
                    Require((game.Data.EquippedTools&bit)==0 && (game.Data.Tools&bit)!=0,"store gear");
                    Press(fish,Keys.Enter);
                    Require((game.Data.EquippedTools&bit)!=0 && game.Data.Coins==coins && game.Data.Due==due,"reequip");
                    if(scale==2)
                    using(var image=new Bitmap(fish.ClientSize.Width,fish.ClientSize.Height))
                    using(var g=Graphics.FromImage(image))
                    {
                        fish.PaintFrame(g,image.Size,FishingGame.Now+5000);
                        image.Save(Path.Combine(Application.StartupPath,"slot-"+code+"-"+id+".png"));
                        if(id==Tackle.Rod || id==Tackle.Reel)
                        {
                            var origin=game.Water;
                            var stage=game.Data.LegacyStage;
                            game.Data.LegacyStage=3;
                            game.Water=origin.In(WaterScene.Sea);
                            fish.PaintFrame(g,image.Size,FishingGame.Now+5000);
                            image.Save(Path.Combine(Application.StartupPath,"sea-slot-"+code+"-"+id+".png"));
                            Require(game.Water.Scene==WaterScene.Sea && game.Data.Due==due &&
                                (game.Data.EquippedTools&bit)!=0 && game.Data.Coins==coins,"shared sea gear");
                            game.Data.LegacyStage=stage;
                            game.Water=origin;
                        }
                    }
                }
                if(scale==2)
                {
                    for(int page=0;page<=3;page+=3)
                    using(var image=new Bitmap(fish.ClientSize.Width,fish.ClientSize.Height))
                    using(var g=Graphics.FromImage(image))
                    {
                        fish.ShowPage(page);
                        fish.PaintFrame(g,image.Size,FishingGame.Now);
                        image.Save(Path.Combine(Application.StartupPath,"gear-"+code+"-"+page+".png"));
                    }
                }
                game.Data.Due=FishingGame.Now-1000;
                Require(game.Lift(FishingGame.Now),"share fixture landed");
                var record=game.Data.Last;
                long next=game.Data.Due;
                fish.ShowPage(2);
                Press(fish,Keys.S);
                if(scale==2)
                using(var image=new Bitmap(fish.ClientSize.Width,fish.ClientSize.Height))
                using(var g=Graphics.FromImage(image))
                {
                    fish.PaintFrame(g,image.Size,FishingGame.Now);
                    image.Save(Path.Combine(Application.StartupPath,"share-panel-"+code+".png"));
                }
                Press(fish,Keys.Escape);
                Require(!fish.IsDisposed,"back from fresh catch");
                fish.ShowPage(2);
                // Four tabs, two sale actions and then the first catch's Share button.
                for(int i=0;i<7;i++) Press(fish,Keys.Tab);
                Press(fish,Keys.Enter);
                Press(fish,Keys.Escape);
                Require(!fish.IsDisposed && game.Data.Bag.Contains(record) && game.Data.Due==next,"basket share keeps record");
                if(!interactive) Require(!fish.Visible && Application.OpenForms.Count==0,"no visible dock");
                Press(fish,Keys.Control|Keys.Tab);
                Press(fish,Keys.Escape);
                Require(fish.IsDisposed,"close fishing");
            }
            Console.WriteLine("PASS: panels {0} scale={1} workingArea={2}",code,scale,area.Size);
        }
        return 0;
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
        SetProgress(game.Data,10,6);
        using(var scene=new SceneDialog(weather,original,game.Data,x=>choice=x,x=>true))
        using(var form=new WeatherDialog(weather))
        using(var fish=new FishDialog(game,delegate{}))
        {
            WeatherSettings.Present(scene);
            var slider=scene.Controls.OfType<TrackBar>().Single();
            slider.Value=1023;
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
            string[] title={"四时闲钓 · 湖畔垂钓","四時閒釣 · 湖畔垂釣","Four Seasons Fishing · Lakeside fishing"};
            string[] names={"长沙市","長沙市","Changsha"};
            long due=game.Data.Due;
            foreach(var code in new[]{"zh-CN","zh-TW","en-US"})
            {
                Ui.Select(null,code);
                form.ApplyLanguage();
                scene.ApplyLanguage();
                using(var font=new Font(Ui.FontName,10F))
                {
                    var almost=new FishingSave {StreamCatches=12,RiverCatches=11};
                    SetProgress(almost,50,20,12,11);
                    foreach(var water in new[]{WaterScene.Stream,WaterScene.River,WaterScene.Sea})
                        Require(TextRenderer.MeasureText(almost.Progress(water),font).Width<=434,"milestone width "+code);
                }
                fish.ApplyLanguage();
                game.Water=FishingWater.At(city,new DateTimeOffset(2026,8,1,17,3,0,TimeSpan.Zero),SeasonChoice.Summer,null);
                Application.DoEvents();
                Require(city.name==names[Ui.Column] && results.SelectedIndex==0 && query.Text=="Changsha" && consent.Checked,"preserve selection");
                Require(choice.Water==WaterScene.Lake && !scene.Controls.OfType<Button>().Any(b=>SceneOptions.WaterNames.Contains(b.Text))
                    && !scene.Controls.OfType<Label>().Any(l=>(l.Tag as string)=="scene.water"),"water choices removed");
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
            if (args.Length>0 && args[0]=="realdpi") SetProcessDPIAware();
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
                if(args.Length==0 || args[0]=="offscreen")return SmallPanels(weather,false);
                if(args[0]=="panels")return SmallPanels(weather,true);
                if(args[0]=="realdpi")return RealDpiTest(weather);
                if(args[0]=="settings")return SettingsTest(weather);
                if(args.Length>0 && args[0]=="welcome")return WelcomeTest();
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
