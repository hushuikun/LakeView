using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// Only linked into Checks.exe. Use the actual renderer with a fixed clock,
// an in-memory save and a hidden GL context. Never read the desktop or user files.
internal static class StoreCapture
{
    const string Root="dist/steam/media/";
    static readonly Size HD=new Size(1920,1080);
    static readonly WeatherCity City=new WeatherCity {latitude=28.19874,longitude=112.97087};
    const int Fps=30;
    static Sky Scene(string date,WaterScene water,SeasonChoice season,WeatherChoice weather)
    {
        return new Sky(DateTimeOffset.Parse(date+":00+08:00"),City,
            new SceneOptions {Weather=weather}.Conditions(null),season,false,water);
    }

    static Bitmap Panel(int tab)
    {
        var water=FishingWater.At(null,DateTimeOffset.Parse("2026-06-21T09:30:00+08:00"),SeasonChoice.Summer,null);
        var game=new FishingGame(null,new Random(17),water,FishingGame.Now);
        game.Data.Coins=1460;
        foreach(int i in new[]{0,1,3,5,8})
        {
            game.Data.Count[i]=1;
            game.Data.Best[i]=(Fish.All[i].Min+Fish.All[i].Max)/2;
        }
        using(var form=new FishDialog(game,delegate{}))
        {
            form.Fit(new Rectangle(Point.Empty,HD),1.5f);
            form.ShowPage(tab);
            var panel=new Bitmap(form.ClientSize.Width,form.ClientSize.Height);
            using(var g=Graphics.FromImage(panel)) form.PaintFrame(g,panel.Size,FishingGame.Now);
            return panel;
        }
    }

    static void Shot(GpuScene gpu,Stream video,string name,Sky sky,Motion.Visitor kind,
                     double start,int seconds,int gear,int tab=-1,bool bite=false)
    {
        var motion=new Motion(7) {Gear=gear,FloatIndex=gear==0 ? 0 : 2,Bait=gear==0 ? 0 : 2};
        motion.Begin(kind,0);
        using(var panel=tab<0 ? null : Panel(tab))
        for(int i=0;i<(video==null ? 1 : seconds*Fps);i++)
        {
            double t=start+i/(double)Fps;
            if(bite) {motion.BiteAge=.4+i/(double)Fps;motion.BiteSeed=23;}
            gpu.Draw(sky,motion,t,t*sky.Wind);
            using(var frame=gpu.Snapshot())
            {
                if(panel!=null)
                    using(var g=Graphics.FromImage(frame))
                        g.DrawImageUnscaled(panel,(HD.Width-panel.Width)/2,(HD.Height-panel.Height)/2);
                Write(frame,video,name);
            }
        }
    }

    static void Write(Bitmap frame,Stream video,string name)
    {
        if(video==null) frame.Save(Root+name+".png",ImageFormat.Png);
        else frame.Save(video,ImageFormat.Bmp);
    }

    static void Catch(Stream video,Sky sky,string language)
    {
        var fish=new Landing {Id=1,Grams=3270,Scene=WaterScene.Lake};
        using(var show=new CatchShow(fish,sky,new Rectangle(Point.Empty,HD),false))
        using(var frame=new Bitmap(HD.Width,HD.Height))
        {
            if(show.Visible || show.IsHandleCreated) throw new Exception("Capture must stay offscreen");
            for(int i=0;i<(video==null ? 1 : 4*Fps);i++)
            {
                using(var g=Graphics.FromImage(frame)) show.PaintFrame(g,video==null ? 2.8 : i/(double)Fps);
                Write(frame,video,"screenshots/02-carp-"+language);
            }
        }
    }

    internal static int Run(string[] args)
    {
        Storm.SessionSeed=1234;
        Directory.CreateDirectory(Root+"screenshots");
        var lake=Scene("2026-06-21T09:30",WaterScene.Lake,SeasonChoice.Summer,WeatherChoice.Clear);
        var sunset=Scene("2026-09-21T18:03",WaterScene.Lake,SeasonChoice.Spring,WeatherChoice.Clear);
        var autumn=Scene("2026-10-12T16:20",WaterScene.Stream,SeasonChoice.Autumn,WeatherChoice.Clear);
        var sea=Scene("2026-04-13T06:52",WaterScene.Sea,SeasonChoice.Spring,WeatherChoice.Clear);
        var snow=Scene("2026-01-15T10:05",WaterScene.River,SeasonChoice.Winter,WeatherChoice.Snow);
        var night=Scene("2026-12-09T22:00",WaterScene.Lake,SeasonChoice.Summer,WeatherChoice.Clear);
        bool movie=args.Contains("--movie");
        if(movie && !Console.IsOutputRedirected) throw new Exception("Pipe frames to the video encoder");
        string language=args.FirstOrDefault(x=>Ui.Codes.Contains(x)) ?? "en-US";
        Ui.Select(null,language);
        using(var video=movie ? Console.OpenStandardOutput() : null)
        using(var canvas=new Form())
        {
            using(var gpu=new GpuScene(canvas.Handle,HD,true))
            {
                Shot(gpu,video,"screenshots/01-lake",lake,Motion.Visitor.Flock,7,4,0,-1,true);
                foreach(string lang in Ui.Codes.Skip(1))
                {
                    if(movie && lang!=language) continue;
                    Ui.Select(null,lang);
                    Catch(video,lake,lang);
                    Shot(gpu,video,"screenshots/08-guide-"+lang,lake,Motion.Visitor.Flock,11,3,0,1);
                    Shot(gpu,video,"screenshots/09-shop-"+lang,lake,Motion.Visitor.Flock,14,2,0,3);
                }
                Shot(gpu,video,"screenshots/03-stream",autumn,Motion.Visitor.Ducks,17,3,31);
                Shot(gpu,video,"screenshots/04-river",snow,Motion.Visitor.None,4,3,31<<5);
                Shot(gpu,video,"screenshots/05-sea",sea,Motion.Visitor.Flock,8,3,31<<10);
                Shot(gpu,video,"screenshots/06-stars",night,Motion.Visitor.Fireflies,7,3,0);
                Shot(gpu,video,"screenshots/07-sunset",sunset,Motion.Visitor.Flock,7,4,0);
            }
            if(!movie)
            using(var surface=new Form())
            using(var wide=new GpuScene(surface.Handle,new Size(3840,2160),true))
                Shot(wide,null,"key-art",sunset,Motion.Visitor.Flock,8,1,0);
        }
        return 0;
    }
}
