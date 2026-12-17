using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class WeatherCity
{
    public string zone { get; set; }
    public bool sync { get; set; }
    public int id { get; set; }
    public string name { get; set; }
    public string admin1 { get; set; }
    public string admin2 { get; set; }
    public string country { get; set; }
    public string feature_code { get; set; }
    public long? population { get; set; }
    public double latitude { get; set; }
    public double longitude { get; set; }
    // Present the same city in a new language without changing its ID, cache or consent.
    internal string[] names;
    internal void ApplyLanguage()
    {
        if (names==null) return;
        name=Ui.Chinese ? Ui.LocalName(names[0]) : names[3];
        admin1=Ui.Chinese ? Ui.LocalName(names[1]) : names[4];
        country=Ui.Chinese && names[5]=="CN" ? Ui.S("city.china") : names[2];
    }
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
            if (weather_code >= 95) return Ui.S("sky.thunder");
            if (Snow) return Ui.S("sky.snow");
            if (Rain) return Ui.S("sky.rain");
            if (Fog) return Ui.S("sky.fog");
            if (weather_code == 0) return Ui.S("sky.clear");
            return weather_code == 3 ? Ui.S("sky.overcast") : Ui.S("sky.cloudy");
        }
    }
}

internal sealed class WeatherForecast
{
    internal bool FromMet;
    internal long Updated;
    public WeatherReading current { get; set; }
}

internal sealed class DesktopWeather : IDisposable
{
    private sealed class Cache
    {
        public string Key { get; set; }
        public long Updated { get; set; }
        public long Due { get; set; }
        public long Modified { get; set; }
        public int Errors { get; set; }
        public bool Deprecated { get; set; }
        public WeatherReading[] Hours { get; set; }
    }

    private readonly string locationFile, cacheRoot;
    private readonly HttpClient http;
    private readonly Random jitter = new Random();
    private readonly Func<DateTimeOffset> clock;
    private readonly JavaScriptSerializer json = new JavaScriptSerializer();
    private TimeZoneInfo zone;
    private Cache cache;
    private bool refreshing, disposed;
    private long pausedUntil;
    private int generation;
    private long nextCityRequest;
    internal WeatherCity City { get; private set; }
    internal event Action Changed;
    internal bool Online { get { return City != null && City.sync; } }
    internal bool Failed { get { return cache != null && cache.Errors > 0; } }
    internal bool EstimatedZone { get { return City != null && zone == null; } }

    internal DesktopWeather(string folder, bool useSavedCity, HttpMessageHandler handler = null, Func<DateTimeOffset> utcNow = null)
    {
        clock = utcNow ?? (() => DateTimeOffset.UtcNow);
        http = new HttpClient(handler ?? new HttpClientHandler {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            AllowAutoRedirect = true
        });
        http.Timeout = TimeSpan.FromSeconds(14);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("FourSeasonsFishing/0.2 (https://github.com/hushuikun/LakeView)");
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        locationFile = Path.Combine(folder, "weather-location.json");
        cacheRoot = Path.Combine(folder, "forecast-v2");
        pausedUntil = Read<long>(Path.Combine(cacheRoot,"cooldown.json"));
        if (!useSavedCity) return;
        var saved = Read<WeatherCity>(locationFile);
        if (saved == null || String.IsNullOrWhiteSpace(saved.name) || !(Math.Abs(saved.latitude)<=90 && Math.Abs(saved.longitude)<=180)) return;
        var match = Cities.Find(saved.id);
        // Legacy settings keep their city, but sharing with a new provider is opt-in.
        if (match != null) match.sync = saved.sync;
        else saved.sync = false;
        Select(match ?? saved);
    }

    private T Read<T>(string path)
    {
        try { if (File.Exists(path)) return json.Deserialize<T>(File.ReadAllText(path)); }
        catch (Exception e)
        {
            if (!(e is IOException || e is UnauthorizedAccessException || e is ArgumentException ||
                e is InvalidOperationException || e is FormatException || e is OverflowException)) throw;
        }
        return default(T);
    }

    private void Write(string path, object value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp = path+".next";
        File.WriteAllText(temp, json.Serialize(value));
        if (File.Exists(path)) File.Replace(temp,path,null);
        else File.Move(temp,path);
    }

    private bool SaveCache(string name, object record)
    {
        try { Write(Path.Combine(cacheRoot,name+".json"),record); return true; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal DateTimeOffset CityTime(DateTimeOffset now)
    {
        if (City == null) return now.ToLocalTime();
        if (zone != null) return TimeZoneInfo.ConvertTime(now,zone);
        return now.ToOffset(TimeSpan.FromHours(Math.Round(City.longitude/15)));
    }

    internal Task<WeatherCity[]> FindCities(string query)
    {
        return Task.Run(() => Cities.Search(query));
    }

    internal void SetCity(WeatherCity city, bool online)
    {
        var selected = city == null ? null : Cities.Find(city.id);
        if (city != null && selected == null) throw new ArgumentException("Unknown city");
        if (selected != null) selected.sync = online;
        Write(locationFile,selected);
        Select(selected);
        NotifyChanged();
    }

    private void Select(WeatherCity city)
    {
        generation++;
        City = city;
        zone = null;
        if (city != null && !String.IsNullOrEmpty(city.zone))
        {
            try { zone = TimeZoneInfo.FindSystemTimeZoneById(city.zone); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        cache = null;
        if (!Online) return;
        string key = Key(city);
        var saved = Read<Cache>(Path.Combine(cacheRoot,key+".json"));
        cache = saved != null && saved.Key == key ? saved : new Cache { Key=key };
    }

    private static string Key(WeatherCity city)
    {
        return String.Format(CultureInfo.InvariantCulture,"lat={0:F2}&lon={1:F2}",city.latitude,city.longitude);
    }

    internal WeatherForecast At(DateTimeOffset now)
    {
        long t = now.ToUnixTimeSeconds();
        var w = Online && cache != null && cache.Updated>0 && t-cache.Updated <= 48*3600
            ? ForecastModel.Sample(cache.Hours,t) : null;
        return new WeatherForecast { current = w ?? ForecastModel.Offline(City,CityTime(now)),
            FromMet = w != null, Updated = w == null ? 0 : cache.Updated };
    }

    internal string Source(WeatherForecast f)
    {
        if (f.FromMet) return "MET Norway" + (Failed ? Ui.S("met.cached") : "") +
            (cache.Deprecated ? Ui.S("met.deprecated") : "");
        if (Online && refreshing) return Ui.S("met.loading");
        return Ui.S("met.offline");
    }

    internal async Task RefreshIfDue()
    {
        var now = clock();
        long start = now.ToUnixTimeSeconds();
        if (disposed || !Online || refreshing || start < cache.Due || start < pausedUntil || start < nextCityRequest) return;
        int request = generation;
        Cache record = cache;
        refreshing = true;
        nextCityRequest = start + 10;
        // Persist the reservation before sending. City switches and restarts must not bypass throttling.
        record.Due = start + 10800 + jitter.Next(60,601);
        try
        {
            if (!SaveCache(record.Key,record)) { record.Errors++; return; }
            using (var query = new HttpRequestMessage(HttpMethod.Get,
                "https://api.met.no/weatherapi/locationforecast/2.0/compact?"+record.Key))
            {
                if (record.Modified > 0 && record.Modified <= start && record.Hours != null)
                    query.Headers.IfModifiedSince = DateTimeOffset.FromUnixTimeSeconds(record.Modified);
                using (var response = await http.SendAsync(query))
                {
                    long t = clock().ToUnixTimeSeconds();
                    if (response.Content != null && response.Content.Headers.Expires.HasValue)
                        record.Due = Math.Max(record.Due,response.Content.Headers.Expires.Value.ToUnixTimeSeconds()+jitter.Next(60,601));
                    var retry = response.Headers.RetryAfter;
                    if (retry != null)
                        record.Due = Math.Max(record.Due, retry.Date.HasValue ? retry.Date.Value.ToUnixTimeSeconds() :
                            t+(long)retry.Delta.GetValueOrDefault().TotalSeconds);
                    if ((int)response.StatusCode == 429 || (int)response.StatusCode == 403)
                    {
                        pausedUntil = Math.Max(record.Due,t+21600+jitter.Next(600));
                        SaveCache("cooldown",pausedUntil);
                    }
                    if (response.StatusCode != HttpStatusCode.NotModified)
                    {
                        response.EnsureSuccessStatusCode();
                        if (response.Content == null) throw new FormatException("Empty response");
                        var hours = ForecastModel.Parse(await response.Content.ReadAsStringAsync());
                        if (ForecastModel.Sample(hours,t) == null) throw new FormatException("Missing hourly forecast");
                        var changed = response.Content.Headers.LastModified;
                        record.Hours = hours;
                        record.Modified = changed.HasValue ? changed.Value.ToUnixTimeSeconds() : 0;
                        record.Deprecated = (int)response.StatusCode == 203;
                    }
                    else if (ForecastModel.Sample(record.Hours,t) == null) throw new FormatException("Expired forecast");
                    record.Updated = t;
                    record.Errors = 0;
                }
            }
        }
        catch (Exception e)
        {
            if (!(e is HttpRequestException || e is OperationCanceledException || e is IOException ||
                e is ArgumentException || e is InvalidOperationException || e is FormatException || e is OverflowException)) throw;
            record.Errors = Math.Max(1,Math.Min(5,record.Errors+1));
            record.Due = Math.Max(record.Due,start + (10800L << Math.Min(record.Errors-1,3)) + jitter.Next(600));
        }
        finally
        {
            refreshing = false;
            SaveCache(record.Key,record);
            if (!disposed && Online && cache.Key == record.Key)
            {
                if (request != generation) cache = record;
                NotifyChanged();
            }
        }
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
