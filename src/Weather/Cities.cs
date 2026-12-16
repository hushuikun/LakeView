using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;

internal static class Cities
{
    // Stream one ID at startup. Only build a searchable index on a worker
    // thread, and allow GC to reclaim it when the dialog is closed.
    private static readonly WeakReference<string[]> index = new WeakReference<string[]>(null);
    private static IEnumerable<string> Rows()
    {
        string[] rows;
        if (!index.TryGetTarget(out rows))
        {
            rows=Load().ToArray();
            index.SetTarget(rows);
        }
        return rows;
    }

    private static IEnumerable<string> Load()
    {
        using (var stream = typeof(Cities).Assembly.GetManifestResourceStream("cities.gz"))
        using (var input = new GZipStream(stream, CompressionMode.Decompress))
        using (var text = new StreamReader(input))
        {
            string row;
            while ((row=text.ReadLine()) != null)
                if (row.Length != 0) yield return row;
        }
    }

    private static WeatherCity Parse(string row)
    {
        var f = row.Split('\t');
        bool zh = WeatherText.Chinese;
        return new WeatherCity {
            id = int.Parse(f[0]), name = zh ? WeatherText.LocalName(f[1]) : f[9], admin1 = zh ? WeatherText.LocalName(f[2]) : f[10], country = zh && f[11]=="CN" ? WeatherText.T("中国","中國","China") : f[3],
            latitude = double.Parse(f[4], CultureInfo.InvariantCulture),
            longitude = double.Parse(f[5], CultureInfo.InvariantCulture),
            feature_code = f[6], population = long.Parse(f[7]), zone = f[8]
        };
    }

    internal static WeatherCity Find(int id)
    {
        string key = id.ToString(CultureInfo.InvariantCulture) + "\t";
        string[] buffered;
        string row = (index.TryGetTarget(out buffered) ? buffered : Load()).FirstOrDefault(r => r.StartsWith(key, StringComparison.Ordinal));
        return row == null ? null : Parse(row);
    }

    internal static WeatherCity[] Search(string query)
    {
        string q = (query ?? "").Trim();
        if (q.EndsWith("市") && q.Length > 2) q = q.Substring(0, q.Length-1);
        if (q.Length == 0) return new WeatherCity[0];
        var found = new List<KeyValuePair<int, WeatherCity>>();
        foreach (string row in Rows())
        {
            if (row.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
            string names = row.Substring(row.LastIndexOf('\t') + 1);
            int score = 0;
            foreach (string alias in names.Split('|'))
            {
                int pos = alias.IndexOf(q, StringComparison.OrdinalIgnoreCase);
                if (pos < 0) continue;
                score = Math.Max(score, pos != 0 ? 1 : alias.Length == q.Length ? 3 : 2);
            }
            if (score > 0) found.Add(new KeyValuePair<int, WeatherCity>(score, Parse(row)));
        }
        return found.OrderByDescending(p => p.Key).ThenByDescending(p => p.Value.population)
            .Take(32).Select(p => p.Value).ToArray();
    }

    internal static WeatherCity[] Nearby(double lat, double lon)
    {
        // Rank by haversine without the final monotonic arcsine, including across the dateline.
        const double rad = Math.PI/180;
        var nearest = new SortedList<double, WeatherCity>();
        foreach (string row in Rows())
        {
            int start = 0;
            for (int i = 0; i < 4; ++i) start = row.IndexOf('\t', start) + 1;
            int end = row.IndexOf('\t', start);
            double y = double.Parse(row.Substring(start, end-start), CultureInfo.InvariantCulture);
            if (Math.Abs(lat-y) > 2) continue;
            start = end + 1;
            double x = double.Parse(row.Substring(start, row.IndexOf('\t',start)-start), CultureInfo.InvariantCulture);
            double a = Math.Sin((y-lat)*rad/2), b = Math.Sin((x-lon)*rad/2);
            double distance = a*a + Math.Cos(lat*rad)*Math.Cos(y*rad)*b*b;
            if (distance > .000305 || nearest.ContainsKey(distance)) continue;
            if (nearest.Count == 12 && nearest.Keys[11] < distance) continue;
            nearest.Add(distance, Parse(row));
            if (nearest.Count > 12) nearest.RemoveAt(12);
        }
        return nearest.Values.ToArray();
    }
}
