using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class SceneDialog : Form
{
    private static readonly Color Ink = Color.FromArgb(29, 58, 74);
    private static readonly Color Teal = Color.FromArgb(20, 105, 112);
    private static readonly Color Muted = Color.FromArgb(74, 100, 112);
    private readonly CheckBox live = new CheckBox { Text = "跟随现实", AutoSize = true };
    private readonly DateTimePicker time = new DateTimePicker {
        Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true };
    private readonly TrackBar slider = new TrackBar {
        Minimum = 0, Maximum = 1439, TickFrequency = 180, LargeChange = 60, SmallChange = 1, AutoSize = false };
    private readonly Button[] weatherButtons, seasonButtons;
    private readonly Label city;
    private readonly DesktopWeather weather;
    private readonly Action<SceneOptions> preview;
    private readonly Func<SceneOptions, bool> save;
    private WeatherChoice weatherChoice;
    private SeasonChoice seasonChoice;
    private bool changing;

    internal SceneDialog(DesktopWeather weather, SceneOptions initial,
        Action<SceneOptions> preview, Func<SceneOptions, bool> save)
    {
        this.weather = weather;
        this.preview = preview;
        this.save = save;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "湖光 · 自由设置";
        Font = new Font("Microsoft YaHei UI", 10F);
        ForeColor = Ink;
        BackColor = Color.FromArgb(245, 249, 249);
        ClientSize = new Size(482, 456);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        AutoScroll = true;

        Caption("时间", 24, 19, 68, true);
        city = Caption("", 96, 19, 362, false);
        city.TextAlign = ContentAlignment.MiddleRight;
        city.AutoEllipsis = true;
        live.Location = new Point(24, 61);
        Controls.Add(live);
        time.SetBounds(351, 57, 107, 30);
        time.AccessibleName = "固定时间";
        Controls.Add(time);
        Caption("拖动或输入时间即可固定", 133, 57, 215, false);
        slider.SetBounds(16, 94, 450, 34);
        slider.AccessibleName = "一天中的分钟";
        Controls.Add(slider);
        string[] ticks = { "00:00", "06:00", "12:00", "18:00", "23:59" };
        for (int i = 0; i < ticks.Length; ++i)
        {
            var label = Caption(ticks[i], 12 + 102 * i, 123, 50, false);
            label.TextAlign = ContentAlignment.MiddleCenter;
        }
        Caption("天气", 24, 161, 200, true);
        weatherButtons = Choices(SceneOptions.WeatherNames, 4, 196, delegate(int i) {
            weatherChoice = (WeatherChoice)i;
            Changed();
        });
        Caption("季节", 24, 287, 200, true);
        seasonButtons = Choices(SceneOptions.SeasonNames, 5, 322, delegate(int i) {
            seasonChoice = (SeasonChoice)i;
            Changed();
        });

        Caption("桌面实时预览，取消或关闭可撤销本次调整。", 24, 364, 434, false);
        var reset = MakeButton("全部跟随现实", 24, 399, 148);
        var cancel = MakeButton("取消", 260, 399, 90);
        var apply = MakeButton("保存", 358, 399, 100);
        Style(apply, true);
        AcceptButton = apply;
        CancelButton = cancel;
        cancel.Click += delegate { Close(); };
        apply.Click += delegate { if (save(Read())) Close(); };
        reset.Click += delegate { ShowValues(new SceneOptions()); Changed(); };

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
        ShowValues(initial);
        ResumeLayout(true);
    }

    private Label Caption(string text, int x, int y, int width, bool heading)
    {
        var label = new Label { Text = text, ForeColor = heading ? Ink : Muted, TextAlign = ContentAlignment.MiddleLeft };
        if (heading) label.Font = new Font(Font.FontFamily, 11F, FontStyle.Bold);
        label.SetBounds(x, y, width, 28);
        Controls.Add(label);
        return label;
    }

    private static void Style(Button button, bool selected)
    {
        button.BackColor = selected ? Teal : Color.White;
        button.ForeColor = selected ? Color.White : Ink;
        button.FlatAppearance.BorderColor = selected ? Teal : Color.FromArgb(200, 216, 219);
        button.FlatAppearance.MouseOverBackColor = selected ? Teal : Color.FromArgb(224, 240, 240);
    }

    private Button MakeButton(string text, int x, int y, int width)
    {
        var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false };
        b.SetBounds(x, y, width, 36);
        Style(b, false);
        Controls.Add(b);
        return b;
    }

    private Button[] Choices(string[] names, int columns, int y, Action<int> select)
    {
        var buttons = new Button[names.Length];
        for (int i = 0; i < buttons.Length; ++i)
        {
            int index = i, col = i % columns;
            int x = col * 442 / columns;
            var b = MakeButton(names[i], 24 + x, y + (i / columns) * 44, (col + 1) * 442 / columns - x - 8);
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

    internal void RefreshClock()
    {
        var now = weather.CityTime(DateTimeOffset.UtcNow);
        string location = weather.City == null ? "电脑本地" : weather.City.name;
        city.Text = location + (weather.EstimatedZone ? " · 估算时区" : "") + "   现在 " + now.ToString("MM月dd日  HH:mm");
        if (live.Checked) SetMinute(now.Hour * 60 + now.Minute, true);
    }

    private void ShowValues(SceneOptions options)
    {
        weatherChoice = options.Weather;
        seasonChoice = options.Season;
        SetMinute(options.Minute ?? 0, !options.Minute.HasValue);
        RefreshClock();
        Highlight();
    }

    private void Highlight()
    {
        for (int i = 0; i < weatherButtons.Length; i++) Style(weatherButtons[i], i == (int)weatherChoice);
        for (int i = 0; i < seasonButtons.Length; i++) Style(seasonButtons[i], i == (int)seasonChoice);
    }

    private SceneOptions Read()
    {
        return new SceneOptions { Minute = live.Checked ? (int?)null : slider.Value,
            Weather = weatherChoice, Season = seasonChoice };
    }

    private void Changed()
    {
        Highlight();
        preview(Read());
    }
}
