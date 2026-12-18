using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

// One window for scene preview and weather/location settings. The two
// existing panels keep their own validation and save rules; closing either
// closes the shared dialog.
internal sealed class SettingsDialog : Form
{
    internal const int TabScene = 0, TabWeather = 1;
    private readonly SceneDialog scene;
    private readonly WeatherDialog weatherTab;
    private readonly TabControl tabs;

    internal SettingsDialog(DesktopWeather weather, SceneOptions initial, FishingSave progress,
        Action<SceneOptions> preview, Func<SceneOptions, bool> save,
        Func<Task<WeatherCity[]>> locate = null, Action privacy = null, int tab = TabScene)
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.None;
        Text = Ui.S("settings.title");
        Font = new Font(Ui.FontName, 10F);
        ForeColor = PanelTheme.Ink;
        BackColor = PanelTheme.Paper;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        AutoScroll = true;

        float factor;
        using (var g = CreateGraphics()) factor = g.DpiX / 96f;

        scene = new SceneDialog(weather, initial, progress, preview, save, true) { CloseRequested = Close };
        weatherTab = new WeatherDialog(weather, locate, privacy, true) { CloseRequested = Close, DialogOwner = this };
        scene.Dock = weatherTab.Dock = DockStyle.Fill;

        var scenePage = new TabPage(Ui.S("settings.scene")) { BackColor = PanelTheme.Paper };
        var weatherPage = new TabPage(Ui.S("settings.weather")) { BackColor = PanelTheme.Paper };
        scenePage.Controls.Add(scene);
        weatherPage.Controls.Add(weatherTab);
        tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(12, 4) };
        tabs.TabPages.AddRange(new[] { scenePage, weatherPage });
        Controls.Add(tabs);
        scene.Show();
        weatherTab.Show();
        tabs.SelectedIndex = tab == TabWeather ? TabWeather : TabScene;
        ClientSize = new Size((int)Math.Ceiling(568 * factor) + 24, (int)Math.Ceiling(508 * factor) + 42);
        Load += delegate { PanelTheme.Fit(this, Screen.FromPoint(Cursor.Position).WorkingArea); };
        ApplyLanguage();
        ResumeLayout(true);
    }

    internal SceneDialog Scene { get { return scene; } }
    internal WeatherDialog WeatherTab { get { return weatherTab; } }

    internal void SelectTab(int tab)
    {
        tabs.SelectedIndex = tab == TabWeather ? TabWeather : TabScene;
    }

    internal void RefreshWaters() { scene.RefreshWaters(); }
    internal void SelectWater(WaterScene water) { scene.SelectWater(water); }
    internal void RefreshClock() { scene.RefreshClock(); }

    internal void ApplyLanguage()
    {
        Text = Ui.S("settings.title");
        tabs.TabPages[0].Text = Ui.S("settings.scene");
        tabs.TabPages[1].Text = Ui.S("settings.weather");
        scene.ApplyLanguage();
        weatherTab.ApplyLanguage();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        if (tabs.SelectedIndex == TabWeather && weatherTab.HandleKey(keyData)) return true;
        if (keyData == Keys.Enter)
        {
            var button = (tabs.SelectedIndex == TabScene ? scene.AcceptButton : weatherTab.AcceptButton) as Button;
            if (button != null && button.Enabled) { button.PerformClick(); return true; }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
