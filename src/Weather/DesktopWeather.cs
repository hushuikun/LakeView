using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal sealed class WeatherCity
{
    public int id { get; set; }
    public string name { get; set; }
    public string admin1 { get; set; }
    public string admin2 { get; set; }
    public string country { get; set; }
    public string feature_code { get; set; }
    public long? population { get; set; }
    public double latitude { get; set; }
    public double longitude { get; set; }
    public override string ToString()
    {
        return String.Join(" · ", new[] { name, admin1, admin2, country }.Where(value => !String.IsNullOrWhiteSpace(value)).Distinct());
    }
}

internal sealed class WeatherReading
{
    public long time { get; set; }
    public int weather_code { get; set; }
    public double cloud_cover { get; set; }
    public double? temperature_2m { get; set; }
    public double? wind_speed_10m { get; set; }
    public double precipitation { get; set; }
    internal bool Snow { get { return (weather_code >= 71 && weather_code <= 77) || weather_code == 85 || weather_code == 86; } }
    internal bool Rain { get { return !Snow && (precipitation > 0 || (weather_code >= 51 && weather_code <= 67) || (weather_code >= 80 && weather_code <= 82) || weather_code >= 95); } }
    internal bool Fog { get { return weather_code == 45 || weather_code == 48; } }
    internal string Description
    {
        get
        {
            if (weather_code >= 95) return "雷雨";
            if (Snow) return "降雪";
            if (Rain) return "降雨";
            if (Fog) return "雾";
            if (weather_code == 0) return "晴";
            return weather_code == 3 ? "阴" : "多云";
        }
    }
}

internal sealed class WeatherForecast
{
    public int? utc_offset_seconds { get; set; }
    public WeatherReading current { get; set; }
}

internal sealed class DesktopWeather : IDisposable
{
    private sealed class CityResults
    {
        public WeatherCity[] results { get; set; }
        internal Exception Error;
    }

    private readonly string locationFile;
    private readonly HttpClient http;
    private readonly JavaScriptSerializer json = new JavaScriptSerializer();
    private DateTimeOffset nextRequest;
    private bool refreshing;
    private bool disposed;
    private WeatherForecast forecast;
    internal WeatherCity City { get; private set; }
    internal event Action Changed;
    internal bool Failed { get; private set; }

    internal DesktopWeather(string folder, bool useSavedCity, HttpMessageHandler handler = null)
    {
        http = handler == null ? new HttpClient() : new HttpClient(handler);
        http.Timeout = TimeSpan.FromSeconds(12);
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        locationFile = Path.Combine(folder, "weather-location.json");
        if (!useSavedCity) return;
        string source = locationFile;
        if (!File.Exists(source))
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (string app in new[] { "CyberPlants", "YejianDesktop" })
            {
                string previous = Path.Combine(root, app, "weather-location.json");
                if (File.Exists(previous)) { source = previous; break; }
            }
        }
        try
        {
            if (File.Exists(source))
            {
                var saved = json.Deserialize<WeatherCity>(File.ReadAllText(source));
                if (ValidCity(saved)) City = saved;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
    }

    internal WeatherForecast At(DateTimeOffset now)
    {
        return forecast != null && Math.Abs(now.ToUnixTimeSeconds() - (double)forecast.current.time) <= 90 * 60 ? forecast : null;
    }

    internal bool EstimatedZone { get { return City != null && (forecast == null || !forecast.utc_offset_seconds.HasValue); } }

    internal DateTimeOffset CityTime(DateTimeOffset now)
    {
        if (City == null) return now.ToLocalTime();
        int seconds = EstimatedZone ? (int)Math.Round(City.longitude / 15) * 3600 : forecast.utc_offset_seconds.Value;
        return now.ToOffset(TimeSpan.FromMinutes(Math.Max(-840, Math.Min(840, seconds / 60))));
    }

    private static bool ValidCity(WeatherCity city)
    {
        return city != null && !String.IsNullOrWhiteSpace(city.name) && city.latitude >= -90 && city.latitude <= 90 && city.longitude >= -180 && city.longitude <= 180;
    }

    internal async Task<WeatherCity[]> FindCities(string query)
    {
        query = (query ?? "").Trim();
        if (query.Length < 2) return new WeatherCity[0];
        // Two-character names are exact matches at the provider: 长沙 omits
        // 长沙市. Search the usual Chinese city suffix as well, without a fixed
        // city/coordinate table that would become stale or miss other cities.
        bool chineseName = query.Length <= 8 && query.All(c => c >= '\u3400' && c <= '\u9fff') &&
            !new[] { "市", "区", "县", "镇", "乡", "省" }.Any(suffix => query.EndsWith(suffix, StringComparison.Ordinal));
        var queries = chineseName ? new[] { query, query + "市" } : new[] { query };
        var replies = await Task.WhenAll(queries.Select(SearchCityName));
        if (replies.All(reply => reply.Error != null)) throw replies[0].Error;
        return replies.SelectMany(reply => reply.results ?? new WeatherCity[0]).Where(ValidCity)
            .OrderByDescending(city => String.Equals(CityNameKey(city.name), CityNameKey(query), StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(city => CityPriority(city.feature_code)).ThenByDescending(city => city.population ?? 0)
            .GroupBy(city => city.id > 0 ? "id:" + city.id.ToString(CultureInfo.InvariantCulture) :
                city.latitude.ToString("R", CultureInfo.InvariantCulture) + "," + city.longitude.ToString("R", CultureInfo.InvariantCulture))
            .Select(group => group.First()).Take(32).ToArray();
    }

    private async Task<CityResults> SearchCityName(string query)
    {
        try
        {
            string result = await http.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=32&language=zh&name=" + Uri.EscapeDataString(query));
            return new JavaScriptSerializer().Deserialize<CityResults>(result) ?? new CityResults();
        }
        catch (Exception error)
        {
            if (!(error is HttpRequestException || error is TaskCanceledException || error is ArgumentException || error is InvalidOperationException)) throw;
            return new CityResults { Error = error };
        }
    }

    private static string CityNameKey(string name)
    {
        return name.EndsWith("市", StringComparison.Ordinal) ? name.Substring(0, name.Length - 1) : name;
    }

    private static int CityPriority(string feature)
    {
        switch (feature)
        {
            case "PPLC": return 6;
            case "PPLA": return 5;
            case "PPLA2": return 4;
            case "PPLA3": return 3;
            case "PPLA4": return 2;
            default: return 1;
        }
    }

    internal void SetCity(WeatherCity city)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(locationFile));
        string temporary = locationFile + ".next";
        File.WriteAllText(temporary, json.Serialize(city));
        if (File.Exists(locationFile)) File.Replace(temporary, locationFile, null);
        else File.Move(temporary, locationFile);
        City = city;
        forecast = null;
        Failed = false;
        nextRequest = DateTimeOffset.MinValue;
        NotifyChanged();
    }

    internal async Task RefreshIfDue()
    {
        if (disposed || City == null || refreshing || DateTimeOffset.UtcNow < nextRequest) return;
        var requested = City;
        refreshing = true;
        try
        {
            string endpoint = String.Format(CultureInfo.InvariantCulture,
                "https://api.open-meteo.com/v1/forecast?latitude={0:F2}&longitude={1:F2}&current=weather_code,cloud_cover,precipitation,temperature_2m,wind_speed_10m&timeformat=unixtime&timezone=auto&forecast_days=1",
                requested.latitude, requested.longitude);
            var received = json.Deserialize<WeatherForecast>(await http.GetStringAsync(endpoint));
            if (received == null || received.current == null || received.current.time <= 0 ||
                Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (double)received.current.time) > 90 * 60)
                throw new InvalidOperationException("缺少当前天气数据。");
            if (!disposed && City == requested)
            {
                forecast = received;
                Failed = false;
                nextRequest = DateTimeOffset.UtcNow.AddMinutes(15);
            }
        }
        catch (Exception error)
        {
            if (!(error is HttpRequestException || error is TaskCanceledException || error is ArgumentException || error is InvalidOperationException)) throw;
            if (!disposed && City == requested)
            {
                Failed = true;
                nextRequest = DateTimeOffset.UtcNow.AddMinutes(2);
            }
        }
        finally { refreshing = false; }
        if (!disposed && City == requested) NotifyChanged();
        else if (!disposed && City != null) await RefreshIfDue();
    }

    private void NotifyChanged()
    {
        if (Changed != null) Changed();
    }

    public void Dispose()
    {
        disposed = true;
        http.Dispose();
    }
}

internal sealed class WeatherDialog : Form
{
    private readonly DesktopWeather weather;
    private readonly TextBox query = new TextBox { Width = 288, MaxLength = 80 };
    private readonly Button search = new Button { Text = "搜索", AutoSize = true };
    private readonly ListBox results = new ListBox { Width = 380, Height = 120, IntegralHeight = false };
    private readonly Label status = new Label { Width = 380, Height = 44 };
    private readonly Button apply = new Button { Text = "使用所选城市", AutoSize = true, Enabled = false };
    private readonly Button off = new Button { Text = "关闭天气同步", AutoSize = true };

    internal WeatherDialog(DesktopWeather weather)
    {
        this.weather = weather;
        Text = "湖光 · 天气与位置";
        Font = new Font("Microsoft YaHei UI", 9F);
        ClientSize = new Size(414, 285);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), AutoScroll = true };
        panel.Controls.Add(new Label { Text = "搜索城市或地区", Width = 380, Height = 23 });
        panel.Controls.Add(query);
        panel.Controls.Add(search);
        panel.SetFlowBreak(search, true);
        panel.Controls.Add(results);
        panel.SetFlowBreak(results, true);
        panel.Controls.Add(status);
        panel.Controls.Add(apply);
        panel.Controls.Add(off);
        Controls.Add(panel);
        AcceptButton = search;
        search.Click += async delegate { await Search(); };
        apply.Click += delegate { Save(results.SelectedItem as WeatherCity); };
        off.Click += delegate { Save(null); };
        results.SelectedIndexChanged += delegate { apply.Enabled = results.SelectedIndex >= 0; };
        weather.Changed += RefreshStatus;
        FormClosed += delegate { weather.Changed -= RefreshStatus; };
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        off.Enabled = weather.City != null;
        if (weather.City == null) { status.Text = "天气同步未开启。数据来自 Open-Meteo。"; return; }
        var forecast = weather.At(DateTimeOffset.UtcNow);
        string detail = forecast == null ? (weather.Failed ? "天气暂不可用，稍后重试" : "正在获取天气") :
            forecast.current.Description + " · 数据时间 " + weather.CityTime(DateTimeOffset.FromUnixTimeSeconds(forecast.current.time)).ToString("HH:mm") + (weather.Failed ? "（上次获取）" : "");
        status.Text = weather.City + "\n" + detail + " · Open-Meteo";
    }

    private async Task Search()
    {
        string text = query.Text.Trim();
        if (text.Length < 2) { status.Text = "请输入至少两个字。"; return; }
        search.Enabled = false;
        results.Items.Clear();
        status.Text = "正在搜索城市…";
        try
        {
            var cities = await weather.FindCities(text);
            if (IsDisposed) return;
            results.Items.AddRange(cities);
            status.Text = cities.Length == 0 ? "没有找到匹配的城市，可试试拼音或英文。" : "请选择城市。";
        }
        catch (Exception error)
        {
            if (!(error is HttpRequestException || error is TaskCanceledException || error is ArgumentException || error is InvalidOperationException)) throw;
            if (!IsDisposed) status.Text = "暂时无法搜索城市。请检查网络后重试。";
        }
        finally { if (!IsDisposed) search.Enabled = true; }
    }

    private void Save(WeatherCity city)
    {
        try
        {
            weather.SetCity(city);
            Close();
        }
        catch (Exception error)
        {
            if (!(error is IOException || error is UnauthorizedAccessException)) throw;
            if (!IsDisposed) status.Text = "无法保存天气设置。";
        }
    }
}
