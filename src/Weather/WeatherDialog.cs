using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class WeatherText
{
    private static string Locale { get { return CultureInfo.CurrentUICulture.Name.ToLowerInvariant(); } }
    internal static bool Chinese { get { return Locale.StartsWith("zh"); } }
    private static bool Traditional
    {
        get { return Locale.Contains("hant") || Locale.EndsWith("-tw") || Locale.EndsWith("-hk") || Locale.EndsWith("-mo"); }
    }
    internal static string T(string cn, string tw, string en) { return !Chinese ? en : Traditional ? tw : cn; }

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    private static extern int LCMapStringW(uint locale, uint flags, string source, int count, StringBuilder dest, int length);
    internal static string LocalName(string text)
    {
        if (!Traditional || String.IsNullOrEmpty(text)) return text;
        var result = new StringBuilder(text.Length*2+2);
        return LCMapStringW(0x0404,0x04000000,text,-1,result,result.Capacity)>0 ? result.ToString() : text;
    }
}

internal sealed class WeatherDialog : Form
{
    private readonly DesktopWeather weather;
    private readonly TextBox query = new TextBox { MaxLength = 80 };
    private readonly ListBox results = new ListBox { IntegralHeight=false, HorizontalScrollbar=true };
    private readonly Label status = new Label();
    private readonly CheckBox online = new CheckBox();
    private readonly Button search = new Button(), nearby = new Button(), apply = new Button(), clear = new Button();
    private bool busy;
    private readonly Func<Task<WeatherCity[]>> locateCities;
    private readonly Action openPrivacy;

    private void OpenPrivacy()
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:privacy-location") { UseShellExecute=true }); }
        catch (Exception e)
        {
            if (!(e is System.ComponentModel.Win32Exception || e is InvalidOperationException)) throw;
            status.Text=T("请打开 Windows 设置 → 隐私和安全性 → 位置。",
                "請開啟 Windows 設定 → 隱私權與安全性 → 位置。",
                "Open Windows Settings → Privacy & security → Location.");
        }
    }

    private void PermissionHelp()
    {
        using (var prompt = new Form {
            Text=T("湖光 · 需要位置权限","湖光 · 需要位置權限","LakeView · Location permission"),
            Name="LocationPermission", StartPosition=FormStartPosition.CenterParent, Font=Font,
            FormBorderStyle=FormBorderStyle.FixedDialog, ShowInTaskbar=false,
            AutoScaleMode=AutoScaleMode.Dpi, AutoScaleDimensions=new SizeF(96,96),
            BackColor=BackColor, ForeColor=ForeColor, MaximizeBox=false, MinimizeBox=false,
            ClientSize=new Size(460,222) })
        {
            var title=new Label { Text=T("允许湖光查找附近城市","允許湖光尋找附近城市","Allow LakeView to find nearby cities"),
                AutoSize=false, Bounds=new Rectangle(19,15,428,32) };
            using (var heading=new Font(Font.FontFamily,12,FontStyle.Bold))
            {
                title.Font=heading;
                var explanation=new Label { Bounds=new Rectangle(19,54,422,110),
                    Text=T("请在 Windows 中开启“定位服务”，并允许桌面应用访问位置。返回后再点一次“使用 Windows 定位”。\n\n湖光只用这次定位在本机查找附近城市。你也可以手动搜索。",
                        "請在 Windows 開啟「定位服務」，並允許桌面應用程式存取位置。返回後再按一次「使用 Windows 定位」。\n\n湖光只會在本機尋找附近城市。你也可以手動搜尋。",
                        "Turn on Location services and allow desktop apps to access your location. Return here and click Use Windows location again.\n\nLakeView matches nearby cities on this device. You can also search manually.") };
                var cancel=new Button { Name="ManualSearch",Text=T("手动搜索","手動搜尋","Search manually"),
                    DialogResult=DialogResult.Cancel,Bounds=new Rectangle(18,170,177,36) };
                var open=new Button { Name="OpenPrivacy", Text=T("打开位置设置","開啟位置設定","Open location settings"),
                    BackColor=Color.FromArgb(15,107,101), ForeColor=Color.White, FlatStyle=FlatStyle.Flat,
                    DialogResult=DialogResult.OK, Bounds=new Rectangle(218,170,224,36) };
                prompt.Controls.AddRange(new Control[]{title,explanation,cancel,open});
                prompt.AcceptButton=open;
                prompt.CancelButton=cancel;
                if (prompt.ShowDialog(this)==DialogResult.OK) openPrivacy();
            }
        }
    }

    private static string T(string cn,string tw,string en) { return WeatherText.T(cn,tw,en); }

    private void Place(Control c, string text, int x, int y, int width, int height)
    {
        c.Text = text;
        c.SetBounds(x,y,width,height);
        Controls.Add(c);
    }

    internal WeatherDialog(DesktopWeather weather, Func<Task<WeatherCity[]>> locate=null, Action privacy=null)
    {
        this.weather = weather;
        locateCities=locate ?? WindowsLocation.Nearby;
        openPrivacy=privacy ?? OpenPrivacy;
        Text = T("湖光 · 天气与位置","湖光 · 天氣與位置","LakeView · Weather & location");
        Font = new Font(WeatherText.Chinese ? "Microsoft YaHei UI" : "Segoe UI", 10F);
        BackColor = Color.FromArgb(245,248,247);
        ForeColor = Color.FromArgb(22,59,61);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96,96);
        ClientSize = new Size(568,508);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = MinimizeBox = false;
        Place(status,"",20,14,528,49);
        Place(query,"",20,70,268,30);
        Place(search,T("搜索","搜尋","Search"),296,66,86,32);
        nearby.Name="Locate";
        Place(nearby,T("使用 Windows 定位","使用 Windows 定位","Use Windows location"),390,66,158,32);
        Place(results,"",20,106,528,139);
        Place(new Label(),T("离线搜索城市。Windows 定位只查找附近城市，设备坐标不会被湖光保存或上传。",
            "離線搜尋城市。Windows 定位只尋找附近城市，湖光不會儲存或上傳裝置座標。",
            "Search offline or use Windows location once to list nearby cities. LakeView never saves or sends your device coordinates."),20,254,528,50);
        Place(online,T("同步所选城市的天气预报","同步所選城市的天氣預報","Use online forecasts for the selected city"),20,303,528,27);
        online.Checked = weather.Online;
        Place(new Label(),T("开启后，MET Norway 会在挪威记录 IP 和城市中心坐标。取消勾选并保存可切换到本地模拟。预报经插值用于湖景，城市数据来自 GeoNames。",
            "開啟後，MET Norway 會在挪威記錄 IP 和城市中心座標。取消勾選並儲存可改用本機模擬。預報經插值用於湖景，城市資料來自 GeoNames。",
            "MET Norway logs your IP and the city centre coordinates in Norway. Uncheck and save for offline simulation. LakeView interpolates forecasts and uses an adapted GeoNames city index."),20,336,528,71);
        Link(T("使用条款","使用條款","Terms"),"https://docs.api.met.no/doc/TermsOfService",20,98);
        Link(T("隐私说明","隱私權說明","Privacy"),"https://www.met.no/en/About-us/privacy",120,90);
        Link("MET Norway + GeoNames · CC BY 4.0","https://creativecommons.org/licenses/by/4.0/",216,327);
        Place(clear,T("清除城市并离线","清除城市並離線","Clear city and go offline"),20,450,202,37);
        Place(apply,T("保存城市与天气设置","儲存城市與天氣設定","Save weather settings"),317,450,231,37);
        apply.FlatAppearance.BorderSize = 0;
        apply.BackColor = Color.FromArgb(15,107,101);
        apply.ForeColor = Color.White;
        apply.FlatStyle = FlatStyle.Flat;
        AcceptButton = search;
        query.TextChanged += delegate { results.Items.Clear(); Buttons(); };
        search.Click += async delegate { await Find(false); };
        nearby.Click += async delegate { await Find(true); };
        apply.Click += delegate { Save(results.SelectedItem as WeatherCity ?? weather.City); };
        clear.Click += delegate { Save(null); };
        results.SelectedIndexChanged += delegate { Buttons(); };
        weather.Changed += ShowWeather;
        FormClosed += delegate { weather.Changed -= ShowWeather; };
        ShowWeather();
        Buttons();
    }

    private void Link(string text, string url,int x,int width)
    {
        var link = new LinkLabel { LinkColor=Color.Teal };
        Place(link,text,x,410,width,30);
        link.LinkClicked += delegate {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute=true }); }
            catch (System.ComponentModel.Win32Exception) { MessageBox.Show(this,url); }
        };
    }

    private void Buttons()
    {
        query.Enabled = search.Enabled = nearby.Enabled = !busy;
        clear.Enabled = !busy && weather.City != null;
        apply.Enabled = !busy && (results.SelectedItem != null || (results.Items.Count == 0 && query.Text.Trim().Length == 0 && weather.City != null));
    }

    private void ShowWeather()
    {
        if (busy || IsDisposed || results.Items.Count > 0) return;
        var now = DateTimeOffset.UtcNow;
        var forecast = weather.At(now);
        var city = weather.City;
        string place = city == null ? T("未选择城市","未選擇城市","No city selected") : city.ToString();
        status.Text = place + "   ·   " + weather.CityTime(now).ToString("t") + "\n" +
            forecast.current.Description + "   ·   " + weather.Source(forecast) +
            (forecast.FromMet ? "   ·   " + T("获取于 ","取得於 ","Fetched ") +
                weather.CityTime(DateTimeOffset.FromUnixTimeSeconds(forecast.Updated)).ToString("g") :
                weather.Failed ? T(" · 同步失败，稍后重试"," · 同步失敗，稍後重試"," · retry scheduled") : weather.Online ? T(" · 等待预报"," · 等待預報"," · forecast pending") : "");
    }

    private async Task Find(bool locate)
    {
        if (busy) return;
        if (locate) Activate();
        string text = query.Text.Trim();
        if (!locate && text.Length == 0) { query.Focus(); return; }
        busy = true;
        results.Items.Clear();
        Buttons();
        status.Text = T("正在查找城市…","正在尋找城市…","Finding cities…");
        try
        {
            var cities = locate ? await locateCities() : await weather.FindCities(text);
            if (IsDisposed) return;
            results.Items.AddRange(cities);
            status.Text = cities.Length == 0 ? T("未找到城市，请试试其他名称。","找不到城市，請試試其他名稱。","No cities found. Try another name.") :
                T("请选择城市，再保存设置。","請選擇城市，再儲存設定。","Select a city, then save your settings.");
        }
        catch (Exception e)
        {
            if (IsDisposed) return;
            if (locate && (e is UnauthorizedAccessException || e.HResult == unchecked((int)0x800704EC)))
            {
                status.Text=T("未授权定位。设置后请重试，或手动搜索城市。",
                    "未授權定位。設定後請重試，或手動搜尋城市。",
                    "Location access denied. Try again after changing settings or search manually.");
                PermissionHelp();
            }
            else status.Text = locate ?
                T("暂时无法定位。请检查网络或手动输入城市。","暫時無法定位。請檢查網路或手動輸入城市。",
                    "Location unavailable. Check connectivity or search manually.") :
                T("无法查询离线城市库。","無法查詢離線城市庫。","The offline city index is unavailable.");
        }
        finally { busy = false; if (!IsDisposed) Buttons(); }
    }

    private void Save(WeatherCity city)
    {
        try { weather.SetCity(city,online.Checked); Close(); }
        catch (Exception error)
        {
            if (!(error is IOException || error is UnauthorizedAccessException || error is ArgumentException)) throw;
            status.Text = T("保存失败，请重新选择城市并检查写入权限。","儲存失敗，請重新選擇城市並檢查寫入權限。",
                "Cannot save. Select a city from the list and check file permissions.");
        }
    }
}
