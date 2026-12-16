using System;
using CosineKitty;

// Angles in degrees. Use the same UTC instant and observer for both bodies.
internal sealed class Sky
{
    internal const double Rad = Math.PI / 180;
    internal struct BodyPosition
    {
        internal double Azimuth, Altitude;
        internal float X, Y;
        internal BodyPosition(Topocentric p)
        {
            Azimuth = p.azimuth;
            Altitude = p.altitude;
            // A wide east-to-west panorama. Project the east component so that
            // crossing north or passing the zenith cannot jump across the screen.
            double alt = Altitude * Rad;
            X = (float)(500 - 433 * Math.Sin(Azimuth * Rad) * Math.Cos(alt));
            Y = (float)(188 - 159 * Math.Pow(Math.Max(0, Math.Sin(alt)), 0.82));
        }
    }

    internal readonly RotationMatrix Horizon;
    internal readonly AstroVector GalacticPole, GalacticCenter;
    internal readonly double Latitude;
    internal readonly bool Live;
    internal readonly WaterScene Water;
    internal readonly BodyPosition Sun, Moon;
    internal readonly double Fraction, Light, SunStrength, MoonStrength;
    internal readonly float Limb;
    internal readonly double Warmth, Spring, Autumn, Frost, Snow, Wind, Dawn;
    internal readonly WeatherReading Weather;
    internal static double Ease(double t)
    {
        t = Math.Max(0, Math.Min(1, t));
        return t * t * (3 - 2 * t);
    }

    private static BodyPosition Locate(Body body, AstroTime time, Observer observer)
    {
        var eq = Astronomy.Equator(body, time, observer, EquatorEpoch.OfDate, Aberration.Corrected);
        return new BodyPosition(Astronomy.Horizon(time, observer, eq.ra, eq.dec, Refraction.Normal));
    }

    internal Sky(DateTimeOffset now, WeatherCity city, WeatherReading weather, SeasonChoice selected = SeasonChoice.Auto, bool live = false, WaterScene water = WaterScene.Lake)
    {
        Water = water;
        Weather = weather;
        // Seasonal weights are continuous through New Year and inverted south
        // of the equator. Cold weather deepens winter colours without making
        // the forest change season every time the temperature swings.
        DateTime local = now.UtcDateTime.AddHours(city.longitude / 15);
        double year = (local.DayOfYear - 1 + local.TimeOfDay.TotalDays) /
            (DateTime.IsLeapYear(local.Year) ? 366 : 365);
        double season = (year - 0.04) * 2 * Math.PI + (city.latitude < 0 ? Math.PI : 0);
        double strength = Ease(Math.Abs(city.latitude) / 27);
        double temperature = weather == null ? 16 : weather.temperature_2m ?? 16;
        double cold = 1 - Ease((temperature + 4) / 20);
        Spring = strength * Ease((Math.Sin(season) - 0.52) / 0.48);
        Autumn = strength * Ease((-Math.Sin(season - 0.18) - 0.43) / 0.57) * (0.80 + 0.2 * cold);
        Frost = strength * Ease((Math.Cos(season) - 0.42) / 0.58) * (0.31 + 0.69 * cold);
        // A chosen season changes the palette, never the astronomical date.
        if (selected != SeasonChoice.Auto)
        {
            Spring = selected == SeasonChoice.Spring ? 1 : 0;
            Autumn = selected == SeasonChoice.Autumn ? 1 : 0;
            Frost = selected == SeasonChoice.Winter ? 1 : 0;
        }
        Snow = weather != null && weather.Snow ? 1 : selected == SeasonChoice.Winter ? 0.58 : Frost * (1 - Ease((temperature + 4) / 7)) * 0.76;
        Wind = 0.35 + 1.65 * Ease((weather == null ? 10 : weather.wind_speed_10m ?? 10) / 31);
        var time = new AstroTime(now.UtcDateTime);
        var observer = new Observer(city.latitude, city.longitude, 0);
        Horizon = Astronomy.Rotation_EQJ_HOR(time,observer);
        Latitude=city.latitude*Rad;
        Live=live;
        var galactic=Astronomy.CombineRotation(Astronomy.Rotation_GAL_EQJ(),Horizon);
        GalacticPole=Astronomy.RotateVector(galactic,new AstroVector(0,0,1,time));
        GalacticCenter=Astronomy.RotateVector(galactic,new AstroVector(1,0,0,time));
        Sun = Locate(Body.Sun, time, observer);
        Moon = Locate(Body.Moon, time, observer);
        Fraction = Astronomy.Illumination(Body.Moon, time).phase_fraction;

        // Project sunlight onto the Moon's local right/up tangent plane.
        double d = (Sun.Azimuth - Moon.Azimuth) * Rad;
        double s = Sun.Altitude * Rad, m = Moon.Altitude * Rad;
        double right = Math.Cos(s) * Math.Sin(d);
        if (city.latitude < 0) right = -right;
        double up = Math.Sin(s) * Math.Cos(m) - Math.Cos(s) * Math.Sin(m) * Math.Cos(d);
        Limb = (float)(Math.Atan2(-up, right) / Rad);
        Light = 0.74 * Ease((Sun.Altitude + 9) / 15) + 0.26 * Ease((Sun.Altitude - 5) / 24);
        Warmth = Ease((21 - Sun.Altitude) / 18) * Ease((Sun.Altitude + 11) / 10);
        Dawn = Ease((18 - Sun.Altitude) / 13) * Ease((Sun.Altitude + 8) / 8) *
            Ease((500 - Sun.X) / 180);
        double clear = 1 - Ease((Landscape.Overcast(weather) - 0.18) / 0.58);
        if (weather != null && (weather.Fog || weather.Rain || weather.Snow || weather.weather_code == 3)) clear = 0;
        SunStrength = clear * Ease(Sun.Altitude / 1.5);
        MoonStrength = clear * Ease(Moon.Altitude / 1.5) * Ease(Fraction / 0.04) * (1 - 0.66 * Light);
    }
}
