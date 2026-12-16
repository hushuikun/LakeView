using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class WeatherSettings : IDisposable
{
    private readonly DesktopWeather weather;
    private readonly Icon icon;
    private WeatherDialog settings;

    internal WeatherSettings(DesktopWeather weather, Icon icon)
    {
        this.weather = weather;
        this.icon = icon;
    }

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);

    internal void Configure()
    {
        if (settings == null || settings.IsDisposed)
            settings = new WeatherDialog(weather) { Icon = icon };
        Present(settings);
    }

    internal static void Present(Form settings)
    {
        if (!settings.Visible) settings.Show();
        if (settings.WindowState == FormWindowState.Minimized)
            settings.WindowState = FormWindowState.Normal;

        // STARTUPINFO can override the first top-level Show with SW_HIDE,
        // leaving Form.Visible true even though the native window is hidden.
        const int SW_SHOW = 5;
        if (!IsWindowVisible(settings.Handle)) ShowWindow(settings.Handle, SW_SHOW);
        settings.Activate();
    }

    internal void ApplyLanguage()
    {
        if(settings!=null && !settings.IsDisposed) settings.ApplyLanguage();
    }

    public void Dispose()
    {
        if (settings != null && !settings.IsDisposed) settings.Close();
    }
}
