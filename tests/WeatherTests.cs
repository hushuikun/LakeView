using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static class WeatherTests
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("Weather: "+name);
    }

    private sealed class Responses : HttpMessageHandler
    {
        internal DateTimeOffset Now;
        internal int Calls;
        internal HttpStatusCode Status = HttpStatusCode.OK;
        internal bool Conditional;
        internal string Path;
        internal TaskCompletionSource<HttpResponseMessage> Blocked;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Check(request.RequestUri.Host == "api.met.no" && request.RequestUri.Scheme=="https","host");
            Check(request.Headers.UserAgent.ToString().Contains("hushuikun/LakeView"),"identification");
            Path = request.RequestUri.Query;
            Calls++;
            Conditional = request.Headers.IfModifiedSince.HasValue;
            if (Blocked != null) return Blocked.Task;
            var body = new { properties = new { timeseries = Enumerable.Range(0,36).Select(i =>
                new {
                    time=Now.AddHours(i).UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ",CultureInfo.InvariantCulture),
                    data=new {
                        instant=new { details=new {air_temperature=10+i,wind_speed=5,cloud_area_fraction=10+i} },
                        next_1_hours=new {summary=new {symbol_code="rainshowers_day"}, details=new { precipitation_amount=2 } }
                    }
                }).ToArray()
            }};
            var response = new HttpResponseMessage(Status) {
                Content=new StringContent(new JavaScriptSerializer().Serialize(body))
            };
            response.Content.Headers.LastModified=Now.AddMinutes(-30);
            response.Content.Headers.Expires=Now.AddHours(4);
            return Task.FromResult(response);
        }
    }

    private static void International()
    {
        var thread=Thread.CurrentThread;
        var culture=thread.CurrentUICulture;
        try
        {
            thread.CurrentUICulture=CultureInfo.GetCultureInfo("zh-CN");
            Check(Cities.Search("长沙")[0].ToString()=="长沙市 · 湖南 · 中国","Changsha");
            thread.CurrentUICulture=CultureInfo.GetCultureInfo("zh-TW");
            Check(Cities.Search("長沙")[0].name=="長沙市","traditional name");
            thread.CurrentUICulture=CultureInfo.GetCultureInfo("fr-FR");
            Check(Cities.Search("Changsha")[0].name=="Changsha","English fallback");
            Check(Cities.Search("東京")[0].id==1850147,"Tokyo");
            Check(Cities.Search("Москва")[0].id==524901,"Moscow");
            Check(Cities.Search("القاهرة")[0].id==360630,"Cairo");
            Check(Cities.Search("서울")[0].id==1835848,"Seoul");
            Check(Cities.Search("Sao Paulo")[0].id==3448439,"accent fallback");
            Check(Cities.Nearby(-33.8688,151.2093).Any(c=>c.id==2147714),"Sydney");
            var fiji=Cities.Nearby(-16.8,179.95);
            Check(fiji.Length>0 && fiji.All(c=>Math.Abs(c.longitude)>176),"dateline");
            Check(Cities.Search("not-a-place-02938457").Length==0,"no results");
        }
        finally { thread.CurrentUICulture=culture; }
        Console.WriteLine("PASS: multilingual offline city search, fallback and nearest cities");
    }

    internal static int Main(string[] args)
    {
        International();
        // Resolve the WinRT geolocation method without requesting the user's location.
        var method=typeof(WindowsLocation).GetMethod("Nearby",System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        var asyncType=((System.Runtime.CompilerServices.AsyncStateMachineAttribute)Attribute.GetCustomAttribute(
            method,typeof(System.Runtime.CompilerServices.AsyncStateMachineAttribute))).StateMachineType;
        var body=asyncType.GetMethod("MoveNext",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(body.MethodHandle);
        var jan = new DateTimeOffset(2026,1,10,0,0,0,TimeSpan.Zero);
        var july = jan.AddMonths(6);
        var input = new Responses { Now=jan };
        string root=Path.Combine("dist","diagnostics",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var legacy = Cities.Find(1815577);
        File.WriteAllText(Path.Combine(root,"weather-location.json"),
            "{\"id\":1815577,\"name\":\"Changsha\",\"latitude\":28.19874,\"longitude\":112.97087}");
        using (var app=new DesktopWeather(root,true,input,()=>input.Now))
        {
            Check(app.City.id==legacy.id && !app.Online,"opt-in migration");
            app.RefreshIfDue().GetAwaiter().GetResult();
            Check(!app.At(jan).FromMet && input.Calls==0,"offline privacy");
            app.SetCity(Cities.Find(5128581),false);
            Check(app.CityTime(jan).Offset.TotalHours==-5 && app.CityTime(july).Offset.TotalHours==-4,"NY DST");
            app.SetCity(Cities.Find(2147714),false);
            Check(app.CityTime(jan).Offset.TotalHours==11 && app.CityTime(july).Offset.TotalHours==10,"Sydney DST");
            Check(app.At(jan).current.temperature_2m>app.At(july).current.temperature_2m,"southern seasons");
            app.SetCity(Cities.Find(1261481),false);
            Check(app.CityTime(jan).Offset.TotalMinutes==330,"India");
            app.SetCity(legacy,true);
            app.RefreshIfDue().GetAwaiter().GetResult();
            Check(input.Path=="?lat=28.20&lon=112.97","city precision");
            var f=app.At(jan.AddMinutes(30));
            Check(f.FromMet && f.current.Rain && f.current.temperature_2m==10.5 && f.current.wind_speed_10m==18,"forecast conversion");
            app.SetCity(legacy,true);
            app.RefreshIfDue().GetAwaiter().GetResult();
            Check(input.Calls==1,"same city");
        }
        input=new Responses { Now=jan.AddMinutes(235) };
        using (var app=new DesktopWeather(root,true,input,()=>input.Now))
        {
            app.RefreshIfDue().GetAwaiter().GetResult();
            Check(input.Calls==0 && app.At(input.Now).FromMet,"restart and Expires");
            input.Status=HttpStatusCode.NotModified;
            input.Now=jan.AddHours(5);
            app.RefreshIfDue().GetAwaiter().GetResult();
            Check(input.Conditional && !app.Failed && app.At(input.Now).FromMet,"conditional 304");
            input.Status=(HttpStatusCode)429;
            input.Now=jan.AddHours(10);
            app.RefreshIfDue().GetAwaiter().GetResult();
            Check(app.Failed && app.At(input.Now).FromMet,"preserve good data");
            app.SetCity(Cities.Find(2147714),true);
            app.RefreshIfDue().GetAwaiter().GetResult();
            Check(input.Calls==2 && !app.At(input.Now).FromMet,"global throttle");
            input.Now=jan.AddHours(20);
            input.Blocked=new TaskCompletionSource<HttpResponseMessage>();
            var pending=app.RefreshIfDue();
            app.SetCity(legacy,false);
            input.Blocked.SetResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            pending.GetAwaiter().GetResult();
            Check(!app.Online && !app.Failed && !app.At(input.Now).FromMet,"late response");
            app.SetCity(null,false);
            Check(app.City==null && !app.At(jan).FromMet,"clear");
        }
        Check(ForecastModel.Code("heavyrainandthunder",99,4,21)==95 &&
            ForecastModel.Code("snowshowers_night",90,1,-4)==73 &&
            ForecastModel.Code("fog",88,0,2)==45,"symbols");
        Check(ForecastModel.Sample(new WeatherReading[0],0)==null,"empty");
        Console.WriteLine("PASS: DST, opt-in, hourly data, units, cache, provider backoff and city switches");
        return 0;
    }
}
