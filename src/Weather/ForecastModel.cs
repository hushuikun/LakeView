using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

internal static class ForecastModel
{
    private sealed class Document { public Properties properties { get; set; } }
    private sealed class Properties { public Entry[] timeseries { get; set; } }
    private sealed class Entry { public string time { get; set; } public Data data { get; set; } }
    private sealed class Data
    {
        public Period instant { get; set; }
        public Period next_1_hours { get; set; }
    }
    private sealed class Period
    {
        public Details details { get; set; }
        public Symbol summary { get; set; }
    }
    private sealed class Symbol { public string symbol_code { get; set; } }
    private sealed class Details
    {
        public double? air_temperature { get; set; }
        public double? wind_speed { get; set; }
        public double? cloud_area_fraction { get; set; }
        public double? precipitation_amount { get; set; }
    }

    internal static int Code(string symbol, double clouds, double rain, double temperature)
    {
        symbol = symbol ?? "";
        if (symbol.Contains("thunder")) return 95;
        if (symbol.Contains("snow") || symbol.Contains("sleet")) return 73;
        if (symbol.Contains("rain")) return 63;
        if (rain > 0) return temperature <= 0 ? 73 : 63;
        if (symbol.Contains("fog")) return 45;
        if (symbol.StartsWith("clearsky")) return 0;
        if (symbol.StartsWith("cloudy")) return 3;
        return clouds < 13 ? 0 : clouds > 89 ? 3 : 2;
    }

    internal static WeatherReading[] Parse(string response)
    {
        var doc = new JavaScriptSerializer().Deserialize<Document>(response);
        if (doc == null || doc.properties == null || doc.properties.timeseries == null)
            throw new FormatException("Missing series");
        var hours = new List<WeatherReading>();
        foreach (var e in doc.properties.timeseries)
        {
            if (e == null || e.data == null || e.data.instant == null) continue;
            var d = e.data.instant.details;
            var period = e.data.next_1_hours;
            DateTimeOffset t;
            if (d == null || d.air_temperature == null || d.wind_speed == null || d.cloud_area_fraction == null ||
                !DateTimeOffset.TryParse(e.time, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out t)) continue;
            string symbol = period == null || period.summary == null ? "" : period.summary.symbol_code;
            double amount = period == null || period.details == null ? 0 : period.details.precipitation_amount ?? 0;
            if (!Valid(d.air_temperature.Value, d.wind_speed.Value*3.6, d.cloud_area_fraction.Value, amount)) continue;
            hours.Add(new WeatherReading {
                time=t.ToUnixTimeSeconds(), temperature_2m=d.air_temperature, wind_speed_10m=d.wind_speed*3.6,
                cloud_cover=d.cloud_area_fraction.Value, precipitation=amount,
                weather_code=Code(symbol, d.cloud_area_fraction.Value, amount, d.air_temperature.Value)
            });
            // Only use the hourly horizon. Coarser six-hour totals are not hourly rainfall.
            if (period == null || hours.Count >= 60) break;
        }
        return hours.ToArray();
    }

    private static bool Valid(double temperature, double wind, double clouds, double precipitation)
    {
        return temperature >= -100 && temperature <= 70 && wind >= 0 && wind <= 500 &&
            clouds >= 0 && clouds <= 100 && precipitation >= 0 && precipitation <= 1000;
    }

    internal static WeatherReading Sample(WeatherReading[] series, long now)
    {
        if (series == null) return null;
        for (int i=1; i<series.Length; i++)
        {
            var a = series[i-1];
            var b = series[i];
            if (a == null || b == null || now < a.time || now >= b.time || b.time-a.time != 3600) continue;
            if (!Valid(a.temperature_2m ?? 999, a.wind_speed_10m ?? -1, a.cloud_cover, a.precipitation) ||
                !Valid(b.temperature_2m ?? 999, b.wind_speed_10m ?? -1, b.cloud_cover, b.precipitation)) return null;
            return Blend(a,b,now,(now-a.time)/3600.0);
        }
        return null;
    }

    private static WeatherReading Blend(WeatherReading a, WeatherReading b, long now, double mix)
    {
        // Instantaneous variables interpolate. Rain, snow and thunder refer to the current interval.
        return new WeatherReading {
            time=now, temperature_2m=a.temperature_2m+(b.temperature_2m-a.temperature_2m)*mix,
            wind_speed_10m=a.wind_speed_10m+(b.wind_speed_10m-a.wind_speed_10m)*mix,
            cloud_cover=a.cloud_cover+(b.cloud_cover-a.cloud_cover)*mix,
            precipitation=a.precipitation, weather_code=a.weather_code
        };
    }

    // The same city at the same moment has the same offline sky after a restart.
    internal static WeatherReading Offline(WeatherCity city, DateTimeOffset local)
    {
        long now = local.ToUnixTimeSeconds();
        long slot = now / 10800;
        double u = (now-slot*10800)/10800.0;
        var a = Simulate(city,local,slot);
        var b = Simulate(city,local,slot+1);
        double blend = u*u*(3-2*u);
        var w = Blend(a,b,now,blend);
        w.precipitation = a.precipitation+(b.precipitation-a.precipitation)*blend;
        if (w.cloud_cover < 68 || w.precipitation < .1) w.precipitation = 0;
        string eventType = w.precipitation > 4 && w.temperature_2m > 16 ? "thunder" :
            local.Hour < 8 && w.wind_speed_10m < 5 && w.cloud_cover > 60 ? "fog" : "";
        w.weather_code = Code(eventType, w.cloud_cover, w.precipitation, w.temperature_2m.Value);
        return w;
    }

    private static WeatherReading Simulate(WeatherCity city, DateTimeOffset local, long slot)
    {
        double lat = city == null ? 32 : city.latitude;
        var rng = new Random(unchecked((int)slot*7919 ^ (city == null ? 0 : city.id)));
        double summer = Math.Cos((local.DayOfYear-200)*Math.PI/182.625)*Math.Sign(lat);
        double temp = 28-Math.Abs(lat)*.52 + summer*Math.Min(19, Math.Abs(lat)*.34)
            + 4*Math.Cos((local.TimeOfDay.TotalHours-14)*Math.PI/12);
        double cover = Math.Min(100, rng.NextDouble()*114);
        return new WeatherReading { cloud_cover=cover, temperature_2m=temp,
            wind_speed_10m=2+rng.NextDouble()*18, precipitation=cover>78 ? rng.NextDouble()*7 : 0 };
    }
}
