using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Offline endurance run. Neither attach a wallpaper nor open a real save.
// Exercise the production shaders even while the actual desktop is locked.
internal static class SoakTests
{
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr handle,int flag);
    static int Signature(Bitmap image)
    {
        int hash=17;
        for(int y=48;y<image.Height*4/5;y+=23)
        for(int x=6;x<image.Width;x+=37)
            hash=unchecked(hash*31+image.GetPixel(x,y).ToArgb());
        return hash;
    }
    internal static int Run(string[] args)
    {
        int length;
        if(args.Length!=2 || !int.TryParse(args[1],out length) || length<10 || length>86400)
            throw new ArgumentException("--soak-seconds requires 10..86400 seconds");
        var size=new Size(1280,720);
        var city=new WeatherCity{latitude=28.2,longitude=112.97};
        var start=DateTimeOffset.Parse("2026-07-01T09:30:00+08:00");
        using(var process=Process.GetCurrentProcess())
        using(var window=new Form())
        using(var renderer=new GpuScene(window.Handle,size,true))
        using(var filmFrame=new Bitmap(800,450,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(filmFrame))
        {
            var motion=new Motion(89);
            var weather=new[]{WeatherChoice.Clear,WeatherChoice.Thunder,WeatherChoice.Snow,
                WeatherChoice.Clear,WeatherChoice.Fog,WeatherChoice.Rain,WeatherChoice.Cloudy};
            var timer=Stopwatch.StartNew();
            int slot=-1,frames=0,films=0,previous=0,stale=0,gaps=0;
            double report=0,last=0,lastSky=-100;
            int period=length<120 ? 3 : 300;
            Sky sky=null;
            Console.WriteLine("started={0:o} seconds={1} device={2}",DateTime.UtcNow,length,renderer.Device);
            Console.WriteLine("seconds,frames,water,weather,films,privateMiB,workingMiB,handles,gdi,user,cpuSeconds,gaps");
            while(true)
            {
                double t=timer.Elapsed.TotalSeconds;
                if(t-last>10) gaps++;
                last=t;
                int step=Math.Min(length-1,(int)t)/period;
                bool change=step!=slot;
                if(change || t-lastSky>=15)
                {
                    slot=step;
                    var settings=new SceneOptions{Weather=weather[slot%weather.Length]};
                    var when=start.AddHours((slot/4)%2==0 ? 0 : 13).AddSeconds(t%1800);
                    sky=new Sky(when,city,settings.Conditions(null),(SeasonChoice)(1+(slot+slot/4)%4),true,(WaterScene)(slot%4));
                    lastSky=t;
                }
                if(change)
                {
                    var f=Fish.All[slot%Fish.All.Length];
                    using(var film=new CatchFilm(new Landing{Id=f.Id,Grams=f.Max},sky,filmFrame.Size,false))
                    {
                        film.Paint(g,filmFrame.Size,.15);
                        int first=Signature(filmFrame);
                        for(int k=1;k<24;k++) film.Paint(g,filmFrame.Size,k*film.Duration/24);
                        if(first==Signature(filmFrame))throw new InvalidDataException("Stalled catch presentation");
                        films++;
                    }
                }
                motion.Update(t,sky);
                motion.Fishing=t%120<96;
                motion.BiteAge=t%120<60 ? t%600 : -1;
                motion.WishAge=t%period;
                motion.WishSeed=slot*71;
                renderer.Draw(sky,motion,t,t*sky.Wind,(RenderQuality)(slot%3));
                frames++;
                if(t>=report || change || t>=length)
                {
                    using(var shot=renderer.Snapshot())
                    {
                        int sample=Signature(shot);
                        stale=sample==previous ? stale+1 : 0;
                        if(stale>=2) throw new InvalidDataException("Three identical scene samples");
                        previous=sample;
                    }
                    process.Refresh();
                    Console.WriteLine(String.Format(CultureInfo.InvariantCulture,
                        "{0:F2},{1},{2},{3},{4},{5:F1},{6:F1},{7},{8},{9},{10:F2},{11}",
                        t,frames,sky.Water,weather[slot%weather.Length],films,
                        process.PrivateMemorySize64/1048576.0,process.WorkingSet64/1048576.0,
                        process.HandleCount,GetGuiResources(process.Handle,0),GetGuiResources(process.Handle,1),
                        process.TotalProcessorTime.TotalSeconds,gaps));
                    Console.Out.Flush();
                    report=t+30;
                }
                if(t>=length)break;
                Application.DoEvents();
                int interval=SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Offline ? 500 : 125;
                System.Threading.Thread.Sleep(Math.Max(1,interval-(int)((timer.Elapsed.TotalSeconds-t)*1000)));
            }
            Console.WriteLine("{0} frames={1} films={2} gaps={3} finished={4:o}",gaps==0?"Completed":"Review",frames,films,gaps,DateTime.UtcNow);
        }
        return 0;
    }
}
