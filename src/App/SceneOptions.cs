using System;
using System.IO;
using System.Web.Script.Serialization;

internal enum WaterScene { Lake, River, Stream, Sea }
internal enum SeasonChoice { Auto, Spring, Summer, Autumn, Winter }
internal enum WeatherChoice { Auto, Clear, Cloudy, Overcast, Fog, Rain, Thunder, Snow }

internal sealed class SceneOptions
{
    public WaterScene Water { get; set; }
    internal static string[] WaterNames { get { return Ui.Group("scene.waters"); } }
    internal static string Shore(WaterScene water, bool fishing)
    {
        if(water==WaterScene.Sea) return fishing ? "sea-shore.png" : "sea-bare.png";
        return fishing ? "shore.png" : "bare.png";
    }
    internal static string Panorama(WaterScene water)
    {
        switch(water)
        {
            case WaterScene.River: return "estuary.png";
            case WaterScene.Stream: return "stream.png";
            case WaterScene.Sea: return "coast.png";
            default: return "woods.png";
        }
    }

    public int? Minute { get; set; }
    public WeatherChoice Weather { get; set; }
    public SeasonChoice Season { get; set; }

    internal static string[] WeatherNames { get { return Ui.Group("conditions"); } }
    internal static string[] SeasonNames { get { return Ui.Group("seasons"); } }
    internal static string SeasonLabel(int index) { return SeasonNames[index]+(Ui.Chinese && index>0 ? "季" : ""); }
    internal bool Automatic { get { return Minute == null && Weather == WeatherChoice.Auto && Season == SeasonChoice.Auto; } }

    internal static SceneOptions Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var value = new JavaScriptSerializer().Deserialize<SceneOptions>(File.ReadAllText(path));
                if (value != null && !(value.Minute < 0 || value.Minute >= 1440) &&
                    Enum.IsDefined(typeof(WeatherChoice), value.Weather) &&
                    Enum.IsDefined(typeof(SeasonChoice), value.Season))
                {
                    if(!Enum.IsDefined(typeof(WaterScene),value.Water)) value.Water=WaterScene.Lake;
                    return value;
                }
            }
        }
        catch (Exception e)
        {
            if (!(e is IOException || e is UnauthorizedAccessException || e is ArgumentException ||
                e is InvalidOperationException || e is FormatException || e is OverflowException)) throw;
        }
        return new SceneOptions();
    }

    internal void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp = path + ".next";
        File.WriteAllText(temp, new JavaScriptSerializer().Serialize(this));
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }

    // Only the sky clock is overridden. Cache age and network refresh use UTC now.
    internal DateTimeOffset Instant(DateTimeOffset cityNow)
    {
        if (!Minute.HasValue) return cityNow;
        return new DateTimeOffset(cityNow.Date.AddMinutes(Minute.Value), cityNow.Offset);
    }

    internal WeatherReading Conditions(WeatherReading current)
    {
        var w = new WeatherReading();
        switch (Weather)
        {
            case WeatherChoice.Clear: w.weather_code = 0; w.cloud_cover = 5; break;
            case WeatherChoice.Cloudy: w.weather_code = 2; w.cloud_cover = 48; break;
            case WeatherChoice.Overcast: w.weather_code = 3; w.cloud_cover = 99; break;
            case WeatherChoice.Fog: w.weather_code = 45; w.cloud_cover = 90; break;
            case WeatherChoice.Rain: w.weather_code = 63; w.cloud_cover = 95; w.precipitation = 3; break;
            case WeatherChoice.Thunder: w.weather_code = 95; w.cloud_cover = 100; w.precipitation = 9; break;
            case WeatherChoice.Snow: w.weather_code = 73; w.cloud_cover = 93; w.precipitation = 2; break;
            default: return current;
        }
        w.wind_speed_10m = Weather == WeatherChoice.Thunder ? 30 : w.Rain ? 18 : w.Fog ? 3 : 10;
        w.temperature_2m = w.Snow ? -2 : current == null ? null : current.temperature_2m;
        return w;
    }
}
