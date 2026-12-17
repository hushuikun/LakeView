using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class SceneDialog : Form
{
    private static readonly Color Ink=PanelTheme.Ink, Teal=PanelTheme.Teal, Muted=PanelTheme.Muted;
    private readonly CheckBox live = new CheckBox { AutoSize = true };
    private readonly DateTimePicker time = new DateTimePicker {
        Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true };
    private readonly TrackBar slider = new TrackBar {
        Minimum = 0, Maximum = 1439, TickFrequency = 180, LargeChange = 60, SmallChange = 1, AutoSize = false };
    private readonly Button[] weatherButtons, seasonButtons, waterButtons;
    private WaterScene waterChoice;
    private readonly FishingSave progress;
    private readonly Label notice;
    private readonly Label[] milestones=new Label[3];
    private static readonly WaterScene[] route={WaterScene.Stream,WaterScene.River,WaterScene.Sea};
    private readonly Label city;
    private readonly DesktopWeather weather;
    private readonly Action<SceneOptions> preview;
    private readonly Func<SceneOptions, bool> save;
    private WeatherChoice weatherChoice;
    private SeasonChoice seasonChoice;
    private bool changing;

    internal SceneDialog(DesktopWeather weather, SceneOptions initial, FishingSave progress,
        Action<SceneOptions> preview, Func<SceneOptions, bool> save)
    {
        this.weather = weather;
        this.progress = progress;
        this.preview = preview;
        this.save = save;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = Ui.S("scene.title");
        Font = new Font(Ui.FontName, 10F);
        ForeColor = Ink;
        BackColor = PanelTheme.Paper;
        ClientSize = new Size(482, 615);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        AutoScroll = true;
        Load+=delegate { PanelTheme.Fit(this,Screen.FromPoint(Cursor.Position).WorkingArea); };

        Caption("scene.time", 24, 19, 68, true);
        city = Caption("", 96, 19, 362, false);
        city.TextAlign = ContentAlignment.MiddleRight;
        city.AutoEllipsis = true;
        live.Location = new Point(24, 61);
        Controls.Add(live);
        time.SetBounds(351, 57, 107, 30);
        Controls.Add(time);
        Caption("scene.hint", 133, 57, 215, false);
        slider.SetBounds(16, 94, 450, 34);
        Controls.Add(slider);
        string[] ticks = { "00:00", "06:00", "12:00", "18:00", "23:59" };
        for (int i = 0; i < ticks.Length; ++i)
        {
            var label = Caption(ticks[i], 12 + 102 * i, 123, 50, false);
            label.TextAlign = ContentAlignment.MiddleCenter;
        }
        Caption("scene.weather", 24, 161, 200, true);
        weatherButtons = Choices(SceneOptions.WeatherNames, 4, 196, delegate(int i) {
            weatherChoice = (WeatherChoice)i;
            Changed();
        });
        Caption("scene.season", 24, 287, 200, true);
        seasonButtons = Choices(SceneOptions.SeasonNames, 5, 322, delegate(int i) {
            seasonChoice = (SeasonChoice)i;
            Changed();
        });

        Caption("scene.water", 24, 366, 200, true);
        waterButtons = Choices(SceneOptions.WaterNames, 4, 401, delegate(int i) {
            waterChoice = (WaterScene)i;
            Changed();
        });
        // Display in unlock order without changing the persisted enum values.
        int left=waterButtons[1].Left;
        waterButtons[1].Left=waterButtons[2].Left;
        waterButtons[2].Left=left;
        int first=waterButtons[0].TabIndex;
        for(int i=0;i<route.Length;i++) waterButtons[(int)route[i]].TabIndex=first+i+1;
        for(int i=0;i<route.Length;i++) milestones[i]=Caption("",24,444+i*25,434,false);
        notice=Caption("",24,522,434,false);
        var reset = MakeButton("scene.reset", 24, 558, 148);
        var cancel = MakeButton("scene.cancel", 260, 558, 90);
        var apply = MakeButton("scene.save", 358, 558, 100);
        PanelTheme.Style(apply, true);
        AcceptButton = apply;
        CancelButton = cancel;
        cancel.Click += delegate { Close(); };
        apply.Click += delegate { if (save(Read())) Close(); };
        reset.Click += delegate { ShowValues(new SceneOptions { Water = waterChoice }); Changed(); };

        live.CheckedChanged += delegate {
            if (changing) return;
            if (live.Checked) RefreshClock();
            Changed();
        };
        slider.ValueChanged += delegate {
            if (changing) return;
            SetMinute(slider.Value, false);
            Changed();
        };
        time.ValueChanged += delegate {
            if (changing) return;
            SetMinute(time.Value.Hour * 60 + time.Value.Minute, false);
            Changed();
        };
        ApplyLanguage();
        ShowValues(initial);
        ResumeLayout(true);
    }

    private Label Caption(string text, int x, int y, int width, bool heading)
    {
        var label = new Label { UseMnemonic=false, Text = text, Tag = text.StartsWith("scene.") ? text : null, ForeColor = heading ? Ink : Muted, TextAlign = ContentAlignment.MiddleLeft };
        if (heading) label.Font = new Font(Font.FontFamily, 11F, FontStyle.Bold);
        label.AutoEllipsis=true;
        label.SetBounds(x, y, width, 28);
        Controls.Add(label);
        return label;
    }

    private Button MakeButton(string text, int x, int y, int width)
    {
        var b = new Button { Text = text, Tag = text.StartsWith("scene.") ? text : null, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false };
        b.SetBounds(x, y, width, 36);
        PanelTheme.Style(b, false);
        Controls.Add(b);
        return b;
    }

    private Button[] Choices(string[] names, int columns, int y, Action<int> select)
    {
        var buttons = new Button[names.Length];
        for (int i = 0; i < buttons.Length; ++i)
        {
            int index = i, col = i % columns;
            // Leave room for "Thunderstorm" even when changing language in place.
            int x = col * 442 / columns;
            int end = (col + 1) * 442 / columns;
            if (columns==4 && names.Length>4)
            {
                if(col==1) end-=14;
                if(col==2) { x-=14; end+=14; }
                if(col==3) x+=14;
            }
            var b = MakeButton(names[i], 24 + x, y + (i / columns) * 44, end - x - 8);
            b.Click += delegate { select(index); };
            buttons[i] = b;
        }
        return buttons;
    }

    private void SetMinute(int minute, bool follow)
    {
        changing = true;
        live.Checked = follow;
        slider.Value = minute;
        if (time.Value.Hour * 60 + time.Value.Minute != minute)
            time.Value = DateTime.Today.AddMinutes(minute);
        changing = false;
    }

    internal void ApplyLanguage()
    {
        Text=Ui.S("scene.title");
        foreach(Control c in Controls) if(c.Tag is string) c.Text=Ui.S((string)c.Tag);
        for(int i=0;i<weatherButtons.Length;i++) weatherButtons[i].Text=SceneOptions.WeatherNames[i];
        for(int i=0;i<seasonButtons.Length;i++) seasonButtons[i].Text=SceneOptions.SeasonNames[i];
        live.Text=Ui.S("scene.follow");
        time.AccessibleName=Ui.S("scene.fixed");
        slider.AccessibleName=Ui.S("scene.slider");
        RefreshWaters();
        RefreshClock();
    }

    internal void RefreshWaters()
    {
        bool fishing=progress.DisabledAt==0;
        if(progress.Hook!=null) waterChoice=progress.Hook.Scene;
        for(int i=0;i<waterButtons.Length;i++)
        {
            var water=(WaterScene)i;
            var button=waterButtons[i];
            button.Text=SceneOptions.WaterNames[i];
            button.Enabled=progress.Resolve(water)==water;
            PanelTheme.Style(button,waterChoice==water);
            if(!button.Enabled) button.BackColor=Color.FromArgb(228,235,235);
            button.AccessibleDescription=progress.Unlocked(water) ? Ui.S("scene.ready") :
                fishing ? progress.Progress(water) : Ui.S("scene.locked");
        }
        for(int i=0;i<route.Length;i++)
        {
            var label=milestones[i];
            var water=route[i];
            bool open=progress.Unlocked(water);
            label.ForeColor=open ? Teal : Muted;
            label.Text=open || !fishing ? SceneOptions.WaterNames[(int)water]+"   ·   "+
                Ui.S(open ? "scene.ready" : "scene.locked") : progress.Progress(water);
        }
        notice.Text=Ui.S(!fishing ? "scene.preview" : progress.Hook!=null ? "scene.hooked" :
            progress.NeedsSpecies ? "scene.collect" : "scene.switch");
    }

    internal void RefreshClock()
    {
        var now = weather.CityTime(DateTimeOffset.UtcNow);
        string location = weather.City == null ? Ui.S("scene.city") : weather.City.name;
        city.Text = location + (weather.EstimatedZone ? " · "+Ui.S("scene.estimate") : "") + "   " +
            Ui.F("scene.now",now.ToString(Ui.Chinese ? "MM月dd日  HH:mm" : "MMM d  HH:mm", Ui.Culture));
        if (live.Checked) SetMinute(now.Hour * 60 + now.Minute, true);
    }

    private void ShowValues(SceneOptions options)
    {
        waterChoice = progress.Resolve(options.Water);
        weatherChoice = options.Weather;
        seasonChoice = options.Season;
        SetMinute(options.Minute ?? 0, !options.Minute.HasValue);
        RefreshClock();
        Highlight();
    }

    private void Highlight()
    {
        RefreshWaters();
        for (int i = 0; i < weatherButtons.Length; i++) PanelTheme.Style(weatherButtons[i], i == (int)weatherChoice);
        for (int i = 0; i < seasonButtons.Length; i++) PanelTheme.Style(seasonButtons[i], i == (int)seasonChoice);
    }

    private SceneOptions Read()
    {
        return new SceneOptions { Minute = live.Checked ? (int?)null : slider.Value,
            Water = waterChoice, Weather = weatherChoice, Season = seasonChoice };
    }

    private void Changed()
    {
        Highlight();
        preview(Read());
    }
}
