using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

internal static class WeatherTests
{
    // Minimal responses captured from Open-Meteo on 2026-12-04: the short name
    // omits the Hunan capital, while its full name returns the correct city.
    private const string Town = "{\"id\":8400146,\"name\":\"长沙\",\"admin1\":\"重庆市\",\"admin2\":\"重庆市\",\"country\":\"中国\",\"latitude\":30.99997,\"longitude\":108.30463,\"feature_code\":\"PPLA4\",\"population\":47170}";
    private const string Capital = "{\"id\":1815577,\"name\":\"长沙市\",\"admin1\":\"湖南\",\"admin2\":\"长沙市\",\"country\":\"中国\",\"latitude\":28.19874,\"longitude\":112.97087,\"feature_code\":\"PPLA\",\"population\":3093980}";
    private const string London = "{\"id\":2643743,\"name\":\"London\",\"country\":\"United Kingdom\",\"latitude\":51.50853,\"longitude\":-0.12574}";
    private const string Invalid = "{\"name\":\"无效城市\",\"latitude\":181,\"longitude\":0}";

    private sealed class Responses : HttpMessageHandler
    {
        internal readonly List<string> Queries = new List<string>();
        internal Func<string, string> Reply;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            string query = request.RequestUri.Query.TrimStart('?').Split('&').Single(p => p.StartsWith("name=")).Substring(5);
            query = Uri.UnescapeDataString(query);
            Queries.Add(query);
            string body = Reply(query);
            return Task.FromResult(new HttpResponseMessage(body == null ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK) {
                Content = new StringContent(body ?? "unavailable", Encoding.UTF8, "application/json")
            });
        }
    }

    private static string Cities(params string[] entries) { return "{\"results\":[" + String.Join(",", entries) + "]}"; }
    private static void Check(bool passes, string message) { if (!passes) throw new InvalidOperationException(message); }
    private static WeatherCity[] Search(string query, Responses handler)
    {
        using (var weather = new DesktopWeather(Path.GetTempPath(), false, handler))
            return weather.FindCities(query).GetAwaiter().GetResult();
    }

    private static void Offline()
    {
        var source = new Responses { Reply = q => q == "长沙市" ? Cities(Capital) : Cities(Town) };
        var found = Search("长沙", source);
        Check(found.Length == 2 && found[0].admin1 == "湖南", "FAIL: searching 长沙 must offer 湖南长沙 first and retain the other town.");
        Check(found[0].latitude == 28.19874 && found[0].longitude == 112.97087, "Wrong coordinates selected.");
        Check(source.Queries.Contains("长沙") && source.Queries.Contains("长沙市"), "The actual search must query the full city name too.");
        Check(found[0].ToString() == "长沙市 · 湖南 · 中国", "The city label repeats the same district.");
        Check(new WeatherCity { name = "同名镇", admin1 = "示例省", admin2 = "示例市" }.ToString() == "同名镇 · 示例省 · 示例市",
            "Same-named towns need administrative context.");

        source = new Responses { Reply = q => Cities(Capital, Capital, Invalid) };
        found = Search("长沙市", source);
        Check(found.Length == 1 && source.Queries.SequenceEqual(new[] { "长沙市" }), "Full city names must be deduplicated without a doubled suffix.");
        source = new Responses { Reply = q => Cities(Capital, Town) };
        Check(Search("长沙", source).Length == 2, "Merge must remove duplicate results across both queries.");

        source = new Responses { Reply = q => q == "长沙市" ? null : Cities(Town) };
        Check(Search("长沙", source).Single().admin1 == "重庆市", "An unavailable supplementary lookup must retain original matches.");
        source = new Responses { Reply = q => q == "长沙市" ? Cities(Capital) : null };
        Check(Search("长沙", source).Single().admin1 == "湖南", "An unavailable original lookup must retain supplementary matches.");
        source = new Responses { Reply = q => null };
        bool failed = false;
        try { Search("长沙", source); } catch (HttpRequestException) { failed = true; }
        Check(failed, "Total service failure must be reported instead of pretending there are no cities.");

        source = new Responses { Reply = q => Cities(London) };
        Check(Search(" London ", source).Length == 1 && source.Queries.SequenceEqual(new[] { "London" }), "Non-Chinese searches must remain unchanged and trimmed.");
        source = new Responses { Reply = q => "{}" };
        Check(Search("长沙", source).Length == 0, "An empty result should remain empty.");
        Console.WriteLine("PASS: Chinese city names, ranking, labels, deduplication, partial failures and non-Chinese searches.");
    }

    private static void Live()
    {
        using (var weather = new DesktopWeather(Path.GetTempPath(), false))
        {
            var found = weather.FindCities("长沙").GetAwaiter().GetResult();
            Check(found.Length > 0 && found[0].admin1 == "湖南" && Math.Abs(found[0].latitude - 28.19874) < 0.01,
                "FAIL: the live search must place 湖南长沙 first.");
            foreach (var city in found.Take(5)) Console.WriteLine(city + " @ " + city.latitude + "," + city.longitude);
            Console.WriteLine("PASS: live 长沙 search.");
        }
    }

    internal static int Main(string[] args)
    {
        try { Offline(); if (args.Contains("--live")) Live(); return 0; }
        catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
    }
}
