using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;

internal static class Checks
{
    static WeatherCity city = new WeatherCity { name = "长沙市", latitude = 28.19874, longitude = 112.97087 };
    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("Failed: " + name);
    }

    static GpuScene gpu;
    static Sky Render(string file, string when, int code, double cloud, Motion.Visitor kind, double? sample = null,
        WaterScene water = WaterScene.Lake, SeasonChoice season = SeasonChoice.Auto, RenderQuality quality = RenderQuality.High)
    {
        var reading = new WeatherReading { weather_code = code, cloud_cover = cloud };
        if (sample.HasValue) reading = new SceneOptions { Weather = code == 95 ? WeatherChoice.Thunder : WeatherChoice.Rain }.Conditions(null);
        var scene = new Sky(DateTimeOffset.Parse(when), city, reading, season, false, water);
        var watch = Stopwatch.StartNew();
        using (var image = new Bitmap(1600, 900, PixelFormat.Format32bppPArgb))
        using (var g = Graphics.FromImage(image))
        {

            var movement = new Motion(7);
            movement.Begin(kind, 0);
            double t = sample ?? (kind == Motion.Visitor.Flock ? 7 : 17);
            if (gpu == null)
            {
                Landscape.Draw(g, image.Size, scene);
                movement.Draw(g, image.Size, scene, t);
            }
            else
            {
                gpu.Draw(scene, movement, t, t*scene.Wind, quality);
                using (var result = gpu.Snapshot()) g.DrawImageUnscaled(result, 0, 0);
            }
            Console.WriteLine("{0}: sun {1:F1}/{2:F1} moon {3:F1}/{4:F1} phase {5:P0} {6}ms", file, scene.Sun.Azimuth, scene.Sun.Altitude, scene.Moon.Azimuth, scene.Moon.Altitude, scene.Fraction, watch.ElapsedMilliseconds);
            image.Save("dist/" + file + ".png", ImageFormat.Png);
            using (var small = new Bitmap(image, 800, 450)) small.Save("dist/" + file + "-small.png", ImageFormat.Png);
        }
        return scene;
    }

    // A window should be a small light source. The old one-row glow
    // produced long warm columns extending through the roofs and shore.
    static void CheckWindows(Sky night)
    {
        var idle = new Motion(17);
        foreach (double t in new[] { 17.0, 64.0, 132.0 })
        {
            gpu.Draw(night, idle, t, t*night.Wind);
            using (var frame = gpu.Snapshot())
            {
                int longest = 0, bright = 0;
                for (int x = 1060; x < 1440; ++x)
                {
                    int run = 0;
                    for (int y = 446; y < 477; ++y)
                    {
                        var color = frame.GetPixel(x,y);
                        run = color.R - color.B > 30 ? run + 1 : 0;
                        if (color.R - color.B > 72) bright++;
                        longest = Math.Max(longest, run);
                    }
                }
                Console.WriteLine("Windows t={0} bright={1} longest={2}px", t, bright, longest);
                Check(bright >= 4 && longest <= 7, "visible window cores without vertical streaks");
            }
        }
    }

    static PointF FloatCenter(Bitmap frame,Sky sky)
    {
        int count=0, sumX=0, sumY=0;
        var target=Motion.Bobber(sky,0);
        int cx=(int)(target.X*frame.Width/1920), cy=(int)(target.Y*frame.Height/1080);
        for(int y=cy-19; y<cy+4; y++)
        for(int x=cx-12; x<cx+12; x++)
        {
            Color c=frame.GetPixel(x,y);
            if(c.R<=c.B+60 || c.R<=c.G+60) continue;
            count++; sumX+=x; sumY+=y;
        }
        Check(count>=5, "red float on open water");
        return new PointF((float)sumX/count,(float)sumY/count);
    }

    static void CheckRigs(bool accelerated)
    {
        var motion=new Motion(17){ Enabled=false };
        var instant=DateTimeOffset.Parse("2026-06-21T09:30:00+08:00");
        var weather=new WeatherReading {weather_code=0,cloud_cover=9};
        var lake=new Sky(instant,city,weather);
        var sea=new Sky(instant,city,weather,water:WaterScene.Sea);
        using(var first=GearFrame(motion,lake,accelerated))
        using(var coast=GearFrame(motion,sea,accelerated))
        {
            Check(motion.SpriteRow(lake)==0 && motion.SpriteRow(sea)==4,"sea float strip");
            Check(Motion.Bobber(sea,0).Y<Motion.Bobber(lake,0).Y-30,"longer sea cast");
            FloatCenter(coast,sea);
            for(int row=0;row<3;row++)
            {
                motion.Gear=1<<(row*Tackle.Slots+Tackle.Reel);
                using(var inland=GearFrame(motion,lake,accelerated))
                using(var marine=GearFrame(motion,sea,accelerated))
                {
                    var reel=new Rectangle(1320,775,102,64);
                    Changed(coast,marine,reel,300,"moving sea reel "+row);
                    Changed(first,inland,new Rectangle(1303,815,85,55),300,"fixed freshwater winder "+row);
                    for(int x=1320;x<1410;x+=2)
                    for(int y=775;y<813;y+=2)
                        Check(inland.GetPixel(x,y)==first.GetPixel(x,y),"no spinning reel on pole");
                }
            }
            motion.Gear=0;
            motion.CastAge=.52;
            using(var raised=GearFrame(motion,sea,accelerated))
            {
                Changed(coast,raised,new Rectangle(1320,775,102,64),700,"sea reel lifts");
                Check(raised.GetPixel(1540,776)==coast.GetPixel(1540,776),"seat stays still");
            }
            motion.CastAge=Motion.Impact;
            Check(motion.FloatPose(sea,.5).Foot==Motion.Bobber(sea,.5),"sea cast target");
            motion.CastAge=-1;
            using(var restored=GearFrame(motion,lake,accelerated))
            {
                for(int y=570;y<900;y+=7)
                for(int x=860;x<1600;x+=7)
                    Check(first.GetPixel(x,y)==restored.GetPixel(x,y),"sea to lake, no stale kit");
            }
        }
        Console.WriteLine("PASS: seat, pole, winder, sea rod, reel and water transitions GPU="+accelerated);
    }

    static void CheckTackle(Sky sky)
    {
        var motion=new Motion(17) {Enabled=false};
        for(int i=0;i<4;i++)
        {
            for(int j=0;j<i;j++)
            {
                int different=0;
                for(int y=0;y<32;y++)
                for(int x=0;x<32;x++)
                    if((TackleArt.Floats.GetPixel(i*32+x,y).A>=128)!=(TackleArt.Floats.GetPixel(j*32+x,y).A>=128))
                        different++;
                Check(different>25,"distinct silhouettes "+i+" / "+j);
            }
        }
        foreach(bool accelerated in new[]{false,true})
        {
            if(accelerated && gpu==null) continue;
            CheckRigs(accelerated);
            foreach(var style in FloatStyle.All)
            {
                motion.FloatIndex=Array.IndexOf(FloatStyle.All,style);
                if(accelerated) gpu.Draw(sky,motion,.5,.5*sky.Wind);
                using(var frame=accelerated ? gpu.Snapshot() : new Bitmap(1600,900))
                {
                    if(!accelerated)
                        using(var g=Graphics.FromImage(frame)) motion.Draw(g,frame.Size,sky,.5);
                    int match=0;
                    for(int y=580;y<605;y++)
                    for(int x=882;x<908;x++)
                    {
                        var c=frame.GetPixel(x,y);
                        if(c.A>180 && Math.Abs(c.R-style.Paint.R)+Math.Abs(c.G-style.Paint.G)+Math.Abs(c.B-style.Paint.B)<70)
                            match++;
                    }
                    using(var crop=frame.Clone(new Rectangle(874,571,42,40),PixelFormat.Format32bppArgb))
                        crop.Save("dist/float-"+accelerated+"-"+motion.FloatIndex+".png",ImageFormat.Png);
                    Check(match>=3,"visible "+style.Paint+" GPU="+accelerated+" pixels="+match);
                }
            }
            motion.FloatIndex=0;
            using(var original=GearFrame(motion,sky,accelerated))
            {
                foreach(int part in new[]{1,2,4,7})
                {
                    motion.Gear=part;
                    using(var variant=GearFrame(motion,sky,accelerated))
                    {
                        if((part&1)!=0) Changed(original,variant,new Rectangle(1360,762,140,67),150,"rod");
                        if((part&2)!=0) Changed(original,variant,new Rectangle(1303,815,85,55),300,"winder");
                        if((part&4)!=0) Changed(original,variant,new Rectangle(884,580,24,25),3,"sensor");
                    }
                }
                motion.Gear=0;
                for(int i=1;i<Fish.Baits.Length;i++)
                {
                    motion.Bait=i;
                    using(var variant=GearFrame(motion,sky,accelerated))
                        Changed(original,variant,new Rectangle(1221,819,81,51),35,"dish "+i);
                }
                motion.Bait=0;
                using(var reset=GearFrame(motion,sky,accelerated))
                    Check(reset.GetPixel(1345,835)==original.GetPixel(1345,835),"restore original winder");
                for(int row=0;row<3;row++)
                {
                    motion.Gear=31<<(row*Tackle.Slots);
                    using(var variant=GearFrame(motion,sky,accelerated))
                    using(var crop=variant.Clone(new Rectangle(850,498,750,402),PixelFormat.Format32bppArgb))
                    {
                        crop.Save("dist/set-"+row+"-"+accelerated+".png",ImageFormat.Png);
                        Changed(original,variant,new Rectangle(1360,762,140,67),150,"rod "+row);
                        Changed(original,variant,new Rectangle(1303,815,85,55),300,"winder "+row);
                        Changed(original,variant,new Rectangle(884,580,24,25),3,"probe "+row);
                        Changed(original,variant,new Rectangle(1140,670,170,121),450,"rest "+row);
                        Changed(original,variant,new Rectangle(1410,580,190,310),3500,"box "+row);
                    }
                    motion.Gear=1<<(Tackle.Box+row*Tackle.Slots);
                    using(var box=GearFrame(motion,sky,accelerated))
                    {
                        Changed(original,box,new Rectangle(1410,580,190,310),3500,"box alone "+row);
                        for(int y=680;y<847;y+=4)
                        for(int x=970;x<1121;x+=4)
                            Check(original.GetPixel(x,y)==box.GetPixel(x,y),"clear bank");
                    }
                }
                motion.Gear=(1<<0)|(1<<11)|(1<<7)|(1<<8)|(1<<4);
                motion.Bait=3; motion.FloatIndex=3;
                using(var mixed=GearFrame(motion,sky,accelerated))
                using(var crop=mixed.Clone(new Rectangle(850,498,750,402),PixelFormat.Format32bppArgb))
                {
                    crop.Save("dist/mixed-set-"+accelerated+".png",ImageFormat.Png);
                    Check(motion.FloatRow==2,"probe independent of style");
                    motion.Gear^=1<<7;
                    using(var bareProbe=GearFrame(motion,sky,accelerated))
                    {
                        Changed(mixed,bareProbe,new Rectangle(884,580,24,25),3,"swap probe");
                        Check(mixed.GetPixel(1380,790)==bareProbe.GetPixel(1380,790),"probe keeps other layers");
                    }
                }
                motion.Gear=7; motion.Bait=3; motion.FloatIndex=3;
                using(var variant=GearFrame(motion,sky,accelerated))
                using(var crop=variant.Clone(new Rectangle(850,498,750,402),PixelFormat.Format32bppArgb))
                    crop.Save("dist/gear-bank-"+accelerated+".png",ImageFormat.Png);
                motion.Gear=0; motion.Bait=0; motion.FloatIndex=0;
                using(var reset=GearFrame(motion,sky,accelerated))
                    Check(original.GetPixel(1500,790)==reset.GetPixel(1500,790),"original box restored");
            }
            Console.WriteLine("PASS: distinct floats, probes, rods, reels, rests, boxes, mixed sets and bait dishes GPU="+accelerated);
        }
    }

    static Bitmap GearFrame(Motion motion,Sky sky,bool accelerated)
    {
        if(accelerated) { gpu.Draw(sky,motion,.5,.5*sky.Wind); return gpu.Snapshot(); }
        var image=new Bitmap(1600,900);
        using(var g=Graphics.FromImage(image))
        {
            Landscape.Draw(g,image.Size,sky,motion.Fishing,motion.Rig);
            motion.Draw(g,image.Size,sky,.5);
        }
        return image;
    }

    static void Changed(Bitmap before,Bitmap after,Rectangle area,int minimum,string label)
    {
        int changed=0;
        for(int y=area.Top;y<area.Bottom;y++)
        for(int x=area.Left;x<area.Right;x++)
        {
            var a=before.GetPixel(x,y);
            var b=after.GetPixel(x,y);
            if(Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)>50) changed++;
        }
        Check(changed>=minimum,label+" changed pixels "+changed);
    }

    static void CheckCasting(Sky sky)
    {
        var motion=new Motion(17) {Enabled=false,LineOut=false};
        foreach(bool accelerated in new[]{false,true})
        {
            if(accelerated && gpu==null) continue;
            motion.LineOut=false;
            motion.CastAge=-1;
            using(var ready=GearFrame(motion,sky,accelerated))
            {
                motion.LineOut=true;
                motion.CastAge=.52;
                var raised=motion.FloatPose(sky,.5);
                Check(raised.RodEnd.Y<450 && raised.Foot.Y>raised.RodEnd.Y,"line below raised tip");
                using(var up=GearFrame(motion,sky,accelerated))
                {
                    Changed(ready,up,new Rectangle(1150,260,280,320),160,"pole lifts");
                    Check(ready.GetPixel(1214,803)==up.GetPixel(1214,803),"bank support stays planted");
                }
                motion.CastAge=Motion.Impact;
                var impact=motion.FloatPose(sky,.5);
                Check(impact.Foot==Motion.Bobber(sky,.5) && impact.Wake==0,"float lands on target");
                motion.CastAge=Motion.Impact+.09;
                Check(motion.FloatPose(sky,.5).Depth>8,"brief dip");
                motion.CastAge=Motion.CastDuration;
                var still=motion.FloatPose(sky,.5);
                Check(!motion.Casting && still.RodEnd==Motion.Tip && still.Wake<0,"clean handoff to drifting float");
                using(var settled=GearFrame(motion,sky,accelerated))
                    Changed(ready,settled,new Rectangle(882,578,28,32),6,"idle hides float");
            }
        }
        Console.WriteLine("PASS: cast, support, float impact, idle and recovery");
    }

    static void CheckFishing(Sky sky)
    {
        CheckCasting(sky);
        Motion idle=new Motion(17) { Enabled=false };
        PointF first;
        gpu.Draw(sky,idle,.5,.5*sky.Wind);
        using(var frame=gpu.Snapshot())
        {
            first=FloatCenter(frame,sky);
            using(var bare=GearFrame(new Motion(17){Fishing=false,Enabled=false},sky,true))
            {
                Changed(bare,frame,new Rectangle(1450,705,150,82),7000,"seat box shell");
                Changed(bare,frame,new Rectangle(1303,815,85,48),900,"winder on bank");
            }
        }
        gpu.Draw(sky,idle,1.94,1.94*sky.Wind);
        using(var frame=gpu.Snapshot())
        {
            var second=FloatCenter(frame,sky);
            float scale=frame.Width/1920f;
            Check(first.X<(Motion.Tip.X-60)*scale && first.Y<(Motion.Tip.Y-24)*scale &&
                  second.Y<721*scale, "float beyond the shallows");
            Check(first.Y>second.Y+.5, "float bobs with wildlife disabled");
            Console.WriteLine("Float: {0} -> {1}",first,second);
        }
    }

    static void Animated(Sky sky)
    {
        var idle = new Motion(17);
        gpu.Draw(sky,idle,1,sky.Wind);
        using(var first = gpu.Snapshot())
        {
            gpu.Draw(sky,idle,6,6*sky.Wind);
            using(var second = gpu.Snapshot())
            {
                int clouds = 0, lake = 0, reeds = 0;
                for(int y=0;y<900;y+=6)
                for(int x=0;x<1600;x+=6)
                {
                    var a=first.GetPixel(x,y);
                    var b=second.GetPixel(x,y);
                    if(Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)<8) continue;
                    if(y<210) clouds++;
                    if(y>498 && y<715 && x>400 && x<1200) lake++;
                    if(y>505 && y<677 && (x<159 || x>1515)) reeds++;
                }
                Console.WriteLine("Moving sample counts: sky={0}, water={1}, reeds={2}",clouds,lake,reeds);
                Check(clouds>200 && lake>120 && reeds>30,"animated scenery without visitors");
            }
        }
    }

    static void CheckCatalog(Sky day, Sky night)
    {
        Check(StarField.Count==8920 && StarField.Visibility(day)==0, "catalogue or daylight");
        DateTimeOffset now=DateTimeOffset.Parse("2026-07-14T23:00:00+08:00");
        var sky=new Sky(now,city,new WeatherReading { cloud_cover=4 });
        var size=new Size(1600,900);
        int[] pixels=new int[size.Width*size.Height/2], other=new int[pixels.Length];
        StarField.Render(pixels,size,sky);
        StarField.Render(other,size,new Sky(now.ToUniversalTime(),city,sky.Weather));
        Check(pixels.SequenceEqual(other),"identical star field for same instant");
        int cool=0,warm=0,bright=0,faint=0;
        foreach(int p in pixels)
        {
            int r=(p>>16)&255, g=(p>>8)&255, b=p&255;
            if(r-b>22) warm++;
            if(b-r>22) cool++;
            if(g>120) bright++;
            if(g>=10 && g<60) faint++;
        }
        Console.WriteLine("Star pixels: warm={0}, cool={1}, bright={2}, faint={3}",warm,cool,bright,faint);
        Check(cool>5 && warm>5 && bright>12 && faint>bright*4, "stellar hues and brightness distribution");
        StarField.Render(other,size,new Sky(now.AddHours(1),city,sky.Weather));
        Check(!pixels.SequenceEqual(other),"rotation with time");
        StarField.Render(other,size,new Sky(now,new WeatherCity{latitude=-31,longitude=19},sky.Weather));
        Check(!pixels.SequenceEqual(other),"location-dependent sky");
        StarField.Render(other,size,night);
        int moon=(int)(night.Moon.Y*size.Height/420)*size.Width+(int)(night.Moon.X*size.Width/1000);
        Check(other[moon]==0, "moon occlusion");
        foreach(int code in new[]{3,45,63,73,95})
        {
            StarField.Render(other,size,new Sky(now,city,new WeatherReading{ weather_code=code }));
            Check(!other.Any(p=>p!=0),"hidden stars in weather "+code);
        }
        if(gpu==null) return;
        var motion=new Motion(21);
        gpu.Draw(sky,motion,1,0);
        using(var a=gpu.Snapshot())
        {
            gpu.Draw(sky,motion,1.75,0);
            using(var b=gpu.Snapshot())
            {
                int rises=0,falls=0;
                for(int y=0;y<270;y++)
                for(int x=0;x<size.Width;x++)
                {
                    int row=(int)((y+.5)*(732.0/1152)/.53);
                    if(((pixels[row*size.Width+x]>>8)&255)<52) continue;
                    int delta=b.GetPixel(x,y).G-a.GetPixel(x,y).G;
                    if(delta>3) rises++;
                    if(delta< -3) falls++;
                }
                Console.WriteLine("Twinkling pixels: {0} brighter, {1} dimmer",rises,falls);
                Check(rises>10 && falls>10,"independent twinkle");
            }
        }
    }

    static void TestStorm()
    {
        var weather = new WeatherReading { weather_code=95 };
        var rain = new WeatherReading { weather_code=63 };
        var first = Storm.At(weather,6);
        Check(first.Flash == 1 && Storm.At(weather,6.45).Flash > .2 && Storm.At(weather,6.45).Shape==first.Shape, "stroke and return");
        Check(Storm.At(null,6).Flash==0 && Storm.At(rain,6).Flash==0, "no lightning outside storms");
        int events=0, previous=0, last=-100, minGap=9999, maxGap=0;
        double minGust=1, maxGust=0;
        for(int i=0;i<36000;i++)
        {
            var s=Storm.At(weather,i*.1);
            Check(s.Flash>=0 && s.Flash<=1 && s.X>=.2 && s.X<=.8, "bounded flash");
            minGust=Math.Min(minGust,s.Gust);
            maxGust=Math.Max(maxGust,s.Gust);
            if(s.Flash<.36 || previous==s.Shape) continue;
            if(events!=0) { minGap=Math.Min(minGap,i-last); maxGap=Math.Max(maxGap,i-last); }
            last=i; previous=s.Shape; events++;
        }
        Console.WriteLine("Storm simulation: {0} distinct strikes/hour, gaps {1:F1}-{2:F1}s",events,minGap*.1,maxGap*.1);
        Check(events>=105 && minGap>=22 && minGap<50 && maxGap>350 && maxGap<560, "clusters and irregular timing");
        Check(minGust<.12 && maxGust>.88, "variable wind");
        const string noon="2026-07-12T15:20:00+08:00", night="2026-07-12T22:20:00+08:00";
        Render("storm-calm",noon,95,100,Motion.Visitor.None,5.75);
        Render("shower",noon,63,95,Motion.Visitor.None,5.75);
        Render("thunder",noon,95,100,Motion.Visitor.None,6);
        Render("storm-night",night,95,100,Motion.Visitor.None,5.75);
        Render("strike-night",night,95,100,Motion.Visitor.None,6);
        if (gpu == null) return;
        using(var calm=new Bitmap("dist/storm-calm.png"))
        using(var wet=new Bitmap("dist/shower.png"))
        using(var strike=new Bitmap("dist/thunder.png"))
        {
            Check(Luma(calm,0,0,1600,210) < Luma(wet,0,0,1600,210)*.77, "low dark storm clouds");
            Check(Luma(strike,250,292,1350,410) > Luma(calm,250,292,1350,410)+6, "lit mountain slopes");
            Check(Luma(strike,400,603,1200,704) > Luma(calm,400,603,1200,704)+4, "reflected flash");
            Check(Luma(strike,0,809,1600,900) > Luma(calm,0,809,1600,900)+4, "shore response");
        }
    }

    static double Luma(Bitmap image,int left,int top,int right,int bottom)
    {
        double sum=0; int count=0;
        for(int y=top;y<bottom;y+=5)
        for(int x=left;x<right;x+=5)
        {
            var c=image.GetPixel(x,y);
            sum+=.21*c.R+.72*c.G+.07*c.B; count++;
        }
        return sum/count;
    }

    static void StormReel()
    {
        Directory.CreateDirectory("dist/storm-frames");
        var weather = new SceneOptions { Weather=WeatherChoice.Thunder }.Conditions(null);
        var sky = new Sky(DateTimeOffset.Parse("2026-07-12T15:20:00+08:00"),city,weather);
        var motion=new Motion(7);
        using(var form=new Form())
        using(var player=new GpuScene(form.Handle,new Size(800,450),true))
        for(int i=0;i<120;i++)
        {
            double t=3.0+i/20.0;
            player.Draw(sky,motion,t,t*sky.Wind);
            using(var bmp=player.Snapshot()) bmp.Save("dist/storm-frames/"+i.ToString("D3")+".png",ImageFormat.Png);
        }
    }

    static void Reel()
    {
        Directory.CreateDirectory("dist/frames");
        string[] dates = {"2026-09-21T17:49:00+08:00","2026-06-21T09:30:00+08:00","2026-12-24T21:00:00+08:00"};
        var kinds = new[]{Motion.Visitor.Flock,Motion.Visitor.Ducks,Motion.Visitor.Fireflies};
        using(var canvas = new Form())
        using(var player = new GpuScene(canvas.Handle,new Size(768,432),true))
        for(int clip=0;clip<3;clip++)
        {
            var atmosphere = new WeatherReading { weather_code=clip==1?63:0, cloud_cover=clip==1?97:8,wind_speed_10m=17 };
            var sky = new Sky(DateTimeOffset.Parse(dates[clip]),city,atmosphere);
            var motion = new Motion(7);
            motion.Begin(kinds[clip],0);
            for(int frame=0;frame<48;frame++)
            {
                double t = (clip==0?6:17)+frame/16.0;
                player.Draw(sky,motion,t,t*sky.Wind);
                using(var bitmap=player.Snapshot())
                    bitmap.Save("dist/frames/"+(clip*48+frame).ToString("D3")+".png",ImageFormat.Png);
            }
        }
    }

    static void CheckGraphics()
    {
        string path=Path.GetFullPath("dist/diagnostics/graphics-"+Guid.NewGuid().ToString("N")+".json");
        string initial=Ui.Choice;
        try
        {
            var settings=RenderOptions.Load(path);
            Check(!settings.WallpaperOff && settings.Quality==RenderQuality.High && settings.FrameLimit==0 && settings.BatterySaver,"graphics defaults");
            Check(settings.Saving(PowerLineStatus.Offline,false) && !settings.Saving(PowerLineStatus.Offline,true) &&
                !settings.Saving(PowerLineStatus.Online,false) && !settings.Saving(PowerLineStatus.Unknown,false),"battery and Terminal");
            Check(settings.Period(false,false,true)==.042 && settings.Period(false,true,true)==.042 &&
                settings.Period(true,false,true)==.125,"steady GPU water cadence and battery cap");
            Check(settings.Period(false,false,false)==.160 && settings.Period(false,true,false)==.042 &&
                settings.Period(true,false,false)==.160,"software cadence unchanged");
            int saves=0;
            using(var menu=new RenderMenu(settings,delegate { Check(settings.Save(path),"save graphics"); saves++; }))
            {
                var quality=(ToolStripMenuItem)menu.DropDownItems[0];
                var rate=(ToolStripMenuItem)menu.DropDownItems[1];
                var battery=(ToolStripMenuItem)menu.DropDownItems[3];
                foreach(string language in new[]{"en-US","zh-TW","zh-CN"})
                {
                    Ui.Select(null,language);
                    menu.Localize();
                    Check(battery.Text==Ui.S("render.battery") && quality.DropDownItems.Count==3,"localized render menu");
                    quality.DropDownItems[1].PerformClick();
                    Check(quality.Text.Contains(Ui.Group("render.levels")[1]) && settings.Quality==RenderQuality.Balanced,
                        "select balanced");
                    for(int i=0;i<RenderOptions.Rates.Length;i++)
                    {
                        rate.DropDownItems[i].PerformClick();
                        int fps=RenderOptions.Rates[i];
                        Check(rate.DropDownItems.OfType<ToolStripMenuItem>().Count(x=>x.Checked)==1 &&
                            settings.FrameLimit==fps && settings.Period(true,true,true)==.125 &&
                            (fps==0 || settings.Period(false,false,true)==1.0/fps),"frame limit and battery cap");
                    }
                }
                settings.WallpaperOff=true;
                battery.PerformClick();
                Check(!settings.Saving(PowerLineStatus.Offline,false) && !battery.Checked && saves>0,"disable battery saver");
                var loaded=RenderOptions.Load(path);
                Check(loaded.WallpaperOff && loaded.Quality==RenderQuality.Balanced && loaded.FrameLimit==60 && !loaded.BatterySaver,"graphics restart");
                File.WriteAllText(path,"{\"FrameLimit\":-1}");
                Check(RenderOptions.Load(path).FrameLimit==0,"invalid frame limit");
                File.WriteAllText(path,"{");
                Check(RenderOptions.Load(path).BatterySaver,"damaged settings");
            }
        }
        finally
        {
            Ui.Select(null,initial);
            if(File.Exists(path)) File.Delete(path);
        }
        Console.WriteLine("PASS: graphics menu, frame limits, power, Terminal, language and persistence");
    }

    static void CheckQuality()
    {
        var sky=new Sky(DateTimeOffset.Parse("2026-06-21T09:30:00+08:00"),city,new WeatherReading{weather_code=0,cloud_cover=8});
        var motion=new Motion(37);
        gpu.Draw(sky,motion,7,7);
        using(var reference=gpu.Snapshot())
        {
            foreach(var quality in new[]{RenderQuality.Balanced,RenderQuality.Economy,RenderQuality.High})
            {
                gpu.Draw(sky,motion,7,7,quality);
                int width=quality==RenderQuality.High ? 1600 : quality==RenderQuality.Balanced ? 1200 : 800;
                Check(gpu.SceneSize==new Size(width,width*9/16),"scaled sky and reflections");
                using(var frame=gpu.Snapshot())
                {
                    Check(frame.Size==reference.Size,"native output");
                    int different=0;
                    for(int y=0;y<900;y+=5)
                    for(int x=0;x<1600;x+=5)
                        if(frame.GetPixel(x,y)!=reference.GetPixel(x,y)) different++;
                    Check(quality==RenderQuality.High ? different==0 : different>300,"quality switch and lossless restore");
                    frame.Save("dist/quality-"+quality+".png",ImageFormat.Png);
                }
            }
        }
        using(var initial=gpu.Snapshot())
        {
            gpu.Draw(sky,motion,7.042,7.042);
            using(var next=gpu.Snapshot())
            {
                for(int y=10;y<420;y+=13)
                for(int x=10;x<1590;x+=13)
                    Check(initial.GetPixel(x,y)==next.GetPixel(x,y),"daylight backdrop reused");
                Changed(initial,next,new Rectangle(420,530,340,156),50,"water during backdrop reuse");
            }
            gpu.Draw(sky,motion,7.13,7.13);
            using(var updated=gpu.Snapshot())
            {
                int drift=0;
                for(int y=10;y<420;y+=7)
                for(int x=10;x<1590;x+=7)
                    if(initial.GetPixel(x,y)!=updated.GetPixel(x,y)) drift++;
                Check(drift>10,"daylight backdrop refreshes");
            }
        }
        // A cached frame must match a fresh draw during a strike, throughout
        // the decorative meteor flight and on the first frame after it.
        var midnight=DateTimeOffset.Parse("2026-06-21T23:30:00+08:00");
        foreach(var weather in new[]{WeatherChoice.Clear,WeatherChoice.Thunder})
        {
            var night=new Sky(midnight,city,new SceneOptions{Weather=weather}.Conditions(null),water:WaterScene.River);
            double flight=8+((52.982*(14*.00583715))%1)*63;
            var samples=weather==WeatherChoice.Clear ? new[]{flight+.71,flight+1.56} : new[]{5.92,6.0};
            foreach(double t in samples)
            {
                gpu.Draw(night,motion,t-.042,(t-.042)*night.Wind);
                gpu.Draw(night,motion,t,t*night.Wind);
                using(var sequential=gpu.Snapshot())
                {
                    gpu.Draw(sky,motion,7,7);
                    gpu.Draw(night,motion,t,t*night.Wind);
                    using(var fresh=gpu.Snapshot())
                    for(int y=0;y<420;y+=3)
                    for(int x=0;x<1600;x+=3)
                        Check(sequential.GetPixel(x,y)==fresh.GetPixel(x,y),"night effect or trailing frame stale");
                }
            }
        }
        Console.WriteLine("PASS: OpenGL quality, daylight cache, moving water, meteors and lightning");
    }

    static void CheckOverlay()
    {
        var now=DateTimeOffset.Parse("2026-06-21T09:30:00+08:00");
        var clear=new Sky(now,city,new WeatherReading{weather_code=0});
        var flock=new Motion(52);
        flock.Begin(Motion.Visitor.Flock,0);
        var bounds=flock.OverlayBounds(new Size(1280,720),clear,10,flock.FloatPose(clear,10));
        Check(bounds.Width>0 && bounds.Height>0 && bounds.Width*bounds.Height<1280*720/5,"local flock upload");
        for(int i=0;i<700;i++)
        {
            double t=i*.042;
            var region=flock.OverlayBounds(new Size(1280,720),clear,t,flock.FloatPose(clear,t));
            Check(region.IsEmpty || (region.Width>0 && region.Height>0),"flock leaving screen must not lock zero pixels");
        }
        gpu.Draw(clear,flock,10,10);
        using(var original=gpu.Snapshot())
        {
            foreach(var weather in new[]{WeatherChoice.Rain,WeatherChoice.Thunder,WeatherChoice.Snow})
            {
                var wet=new Sky(now,city,new SceneOptions{Weather=weather}.Conditions(null));
                gpu.Draw(wet,new Motion(34),10,10);
                using(var first=gpu.Snapshot())
                {
                    // Same backdrop, different particle seeds. The top strip
                    // excludes the water rings rendered by the CPU.
                    gpu.Draw(wet,new Motion(81),10,10);
                    using(var second=gpu.Snapshot())
                        Changed(first,second,new Rectangle(0,0,1600,320),40,weather+" batch");
                }
            }
            gpu.Draw(clear,flock,10,10);
            using(var restored=gpu.Snapshot())
            for(int y=0;y<900;y+=4)
            for(int x=0;x<1600;x+=4)
                Check(restored.GetPixel(x,y)==original.GetPixel(x,y),"stale weather after partial upload");
        }
        Console.WriteLine("PASS: local animal overlay, rain and snow batches, clear sky restored");
    }

    static void CheckCoverage()
    {
        var left=new Rectangle(-1920,132,1920,1080);
        var right=new Rectangle(0,0,1920,1080);
        var leftWork=new Rectangle(-1920,132,1920,1008);
        var rightWork=new Rectangle(0,0,1920,1032);
        var windows=new System.Collections.Generic.List<DesktopCoverage.Window>();
        var terminal=new DesktopCoverage.Window(Rectangle.FromLTRB(-1922,121,2,1142),true,"CASCADIA_HOSTING_WINDOW_CLASS");
        var app=new DesktopCoverage.Window(Rectangle.FromLTRB(-1,-8,1921,1033),true,"App");
        windows.Add(app);
        windows.Add(terminal);
        Check(DesktopCoverage.Evaluate(left,leftWork,windows)==DesktopCoverage.State.Terminal,"unfocused Terminal left");
        Check(DesktopCoverage.Evaluate(right,rightWork,windows)==DesktopCoverage.State.Covered,"opaque maximized right");
        windows.Reverse();
        Check(DesktopCoverage.Evaluate(right,rightWork,windows)==DesktopCoverage.State.Covered,"ignore Terminal frame overhang");
        windows.Clear();
        windows.Add(new DesktopCoverage.Window(right,false,"CASCADIA_HOSTING_WINDOW_CLASS"));
        windows.Add(new DesktopCoverage.Window(left,false,"Game"));
        Check(DesktopCoverage.Evaluate(left,leftWork,windows)==DesktopCoverage.State.Covered,"fullscreen left");
        Check(DesktopCoverage.Evaluate(right,rightWork,windows)==DesktopCoverage.State.Terminal,"fullscreen Terminal right");
        windows.Insert(0,new DesktopCoverage.Window(right,false,"Game"));
        Check(DesktopCoverage.Evaluate(right,rightWork,windows)==DesktopCoverage.State.Covered,"opaque fullscreen in front");
        windows.RemoveAt(0);
        windows[0]=new DesktopCoverage.Window(new Rectangle(-450,200,900,450),false,"CASCADIA_HOSTING_WINDOW_CLASS");
        Check(DesktopCoverage.Evaluate(left,leftWork,windows)==DesktopCoverage.State.Terminal &&
            DesktopCoverage.Evaluate(right,rightWork,windows)==DesktopCoverage.State.Terminal,"windowed Terminal spanning displays");
        windows.Clear();
        windows.Add(new DesktopCoverage.Window(new Rectangle(0,0,1919,1080),false,"App"));
        Check(DesktopCoverage.Evaluate(right,rightWork,windows)==DesktopCoverage.State.Visible,"partly covered");
        windows.Clear();
        Check(DesktopCoverage.Evaluate(left,leftWork,windows)==DesktopCoverage.State.Visible,"uncovered");
        Console.WriteLine("PASS: per-display coverage, Terminal, focus, monitor edges and fullscreen");
    }

    static void CastPreview(bool allWaters)
    {
        var size=new Size(1920,1080);
        var instant=DateTimeOffset.Parse("2026-06-21T09:30:00+08:00");
        var motion=new Motion(52){Enabled=false};
        var waters=allWaters ? (WaterScene[])Enum.GetValues(typeof(WaterScene)) : new[]{WaterScene.Lake};
        using(var canvas=new Form())
        using(var renderer=new GpuScene(canvas.Handle,size,true))
        foreach(var water in waters)
        using(var bank=allWaters ? null : new Bitmap(size.Width,size.Height))
        {
            var day=new Sky(instant,city,new WeatherReading {weather_code=0,cloud_cover=9},water:water);
            string folder=allWaters ? "dist/rigs/"+water : "dist/casts";
            if(bank!=null)
                using(var g=Graphics.FromImage(bank)) Landscape.Draw(g,size,day);
            Directory.CreateDirectory(folder);
            for(int i=0;i<102;i++)
            {
                double t=i/30.0;
                motion.Gear=0;
                motion.LineOut=i>=6;
                motion.CastAge=(i-6)/30.0;
                renderer.Draw(day,motion,t,t*day.Wind);
                var rect=new Rectangle(960,300,960,780);
                using(var frame=renderer.Snapshot())
                using(var crop=frame.Clone(rect,PixelFormat.Format24bppRgb))
                {
                    crop.Save(folder+"/"+i.ToString("000")+".png");
                    if(i==101) frame.Save(folder+"/full.png");
                }
                if(bank!=null && i%4==0)
                using(var frame=new Bitmap(bank))
                {
                    using(var g=Graphics.FromImage(frame)) motion.Draw(g,size,day,t);
                    using(var crop=frame.Clone(rect,PixelFormat.Format24bppRgb))
                        crop.Save(folder+"/gdi-"+i.ToString("000")+".png");
                }
            }
            if(!allWaters) continue;
            for(int i=0;i<3;i++)
            {
                motion.Gear=31<<(i*Tackle.Slots);
                motion.FloatIndex=i+1; motion.Bait=Fish.Earthworm;
                renderer.Draw(day,motion,1,day.Wind);
                using(var frame=renderer.Snapshot())
                using(var crop=frame.Clone(new Rectangle(960,600,960,480),PixelFormat.Format24bppRgb))
                    crop.Save(folder+"/set-"+i+".png");
            }
            motion.FloatIndex=0; motion.Bait=0;
        }
    }

    internal static int Run(string[] args)
    {
        if(args.Contains("--rig-preview")) { CastPreview(true); return 0; }
        if(args.Contains("--cast-preview")) { CastPreview(false); return 0; }
        if(args.Contains("--gear"))
        {
            using(var canvas=new Form())
            using(gpu=new GpuScene(canvas.Handle,new Size(1600,900),true))
            {
                var sky=new Sky(DateTimeOffset.Parse("2026-06-21T09:30:00+08:00"),city,new WeatherReading {weather_code=0,cloud_cover=9});
                CheckTackle(sky);
                CheckFishing(sky);
                CheckWaters();
            }
            return 0;
        }
        if(args.Contains("--store-media")) return StoreCapture.Run(args);
        if(args.Contains("--soak-seconds")) return SoakTests.Run(args);
        if(args.Contains("--balance")) return FishingTests.Balance();
        if(args.Contains("--dock-motion")) { Wallpaper.CheckDockMotion(); return 0; }
        if(args.Contains("--recovery")) return Wallpaper.CheckRecovery(args.Contains("--interactive"));
        Wallpaper.CheckDockMotion();
        Storm.SessionSeed=1234;
        if (args.Contains("--storm-reel")) { StormReel(); return 0; }
        if (args.Contains("--reel")) { Reel(); return 0; }
        // Creating the guide form installs a WinForms context. The console suite has no message pump.
        System.Windows.Forms.WindowsFormsSynchronizationContext.AutoInstall=false;
        if(!args.Contains("--gpu")) CheckCasting(new Sky(DateTimeOffset.Parse("2026-06-21T09:30:00+08:00"),city,new WeatherReading {weather_code=0}));
        CheckGraphics();
        Wallpaper.CheckFishingOnly();
        CheckCoverage();
        FishingTests.Run();
        System.Threading.SynchronizationContext.SetSynchronizationContext(null);
        if (args.Contains("--gpu"))
        {
            using(var canvas = new Form())
            using(gpu = new GpuScene(canvas.Handle, new Size(1600,900), true))
            {
                // No WinForms message loop in the offline test executable.
                System.Threading.SynchronizationContext.SetSynchronizationContext(null);
                Console.WriteLine("OpenGL: "+gpu.Device);
                CheckQuality();
                CheckOverlay();
                FishingTests.Render(gpu);
                Render("spring","2026-04-13T06:52:00+08:00",1,28,Motion.Visitor.Flock);
                Render("fall","2026-10-24T14:45:00+08:00",1,31,Motion.Visitor.Ducks);
                Render("fog","2026-04-12T08:50:00+08:00",45,90,Motion.Visitor.None);
                return Suite(args);
            }
        }
        return Suite(args);
    }

    private static void SeasonPreview(DateTimeOffset now)
    {
        using (var grid = new Bitmap(1280,720))
        using (var g = Graphics.FromImage(grid))
        {
            for (int i = 0; i < 4; ++i)
            {
                var option = new SceneOptions { Minute = 840, Weather = WeatherChoice.Clear, Season = (SeasonChoice)(i+1) };
                var sky = new Sky(option.Instant(now), city, option.Conditions(null), option.Season);
                var rect = new Rectangle(i%2*640, i/2*360, 640, 360);
                if (gpu != null)
                {
                    gpu.Draw(sky, new Motion(17), 5, 5*sky.Wind);
                    using (var frame = gpu.Snapshot()) g.DrawImage(frame, rect);
                }
                else
                {
                    var state = g.Save();
                    g.SetClip(rect);
                    g.TranslateTransform(rect.X, rect.Y);
                    Landscape.Draw(g,rect.Size,sky);
                    g.Restore(state);
                }
            }
            grid.Save(gpu == null ? "dist/options-gdi.jpg" : "dist/options-gpu.jpg", ImageFormat.Jpeg);
        }
    }

    static void CheckDock()
    {
        string initial=Ui.Choice;
        try
        {
            Ui.Select(null,"zh-CN");
            var instant=DateTimeOffset.Parse("2026-06-21T09:30:00+08:00");
            var motion=new Motion(52){Enabled=false,Bait=Fish.Earthworm};
            var water=FishingWater.At(city,instant,SeasonChoice.Summer,null);
            long now=FishingGame.Now;
            var game=new FishingGame(null,new Random(22),water,now);
            game.Data.LegacyStage=3;
            game.Buy(Fish.Earthworm,false,now);
            game.Equip(Fish.Earthworm,now);
            using(var panel=new FishDialog(game,delegate{}))
            using(var frame=new Bitmap(864,618))
            using(var g=Graphics.FromImage(frame))
            foreach(WaterScene map in Enum.GetValues(typeof(WaterScene)))
            {
                double daylight=0;
                for(int i=0;i<4;i++)
                {
                    var at=instant.AddHours(i==1 ? 13 : 0);
                    var season=i==3 ? SeasonChoice.Winter : SeasonChoice.Summer;
                    var weather=new WeatherReading{weather_code=new[]{0,0,63,73}[i],cloud_cover=i<2?9:95};
                    var scene=new Sky(at,city,weather,season,false,map);
                    game.Water=FishingWater.At(city,at,season,weather,map);
                    Bitmap banner=panel.BannerBuffer;
                    if(gpu==null)
                    {
                        using(var background=View.BannerBase(scene))
                            View.DrawBanner(banner,background,new Motion(52){Fishing=false,Enabled=false},scene,1);
                    }
                    else
                    {
                        gpu.Draw(scene,motion,1,scene.Wind,banner:banner);
                        int diff=0,samples=0;
                        using(var original=gpu.Snapshot())
                        using(var strip=original.Clone(Landscape.Horizon(original.Size),original.PixelFormat))
                        using(var expected=new Bitmap(strip,808,182))
                        for(int y=5;y<182;y+=16)
                        for(int x=5;x<808;x+=16)
                        {
                            var a=banner.GetPixel(x,y);
                            var b=expected.GetPixel(x,y);
                            diff+=Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);
                            samples+=3;
                        }
                        // GL linear filtering rounds differently from GDI+ scaling.
                        Check(diff<samples*2,"dock matches desktop crop, mean channel error "+(double)diff/samples);
                    }
                    Check(banner.Size==new Size(808,182) && game.Water.Scene==map,"dock dimensions and water");
                    double light=Luma(banner,20,10,788,160);
                    if(i==0) daylight=light;
                    if(i==1) Check(daylight>light+15,"dock responds to night");
                    panel.ShowBanner(map);
                    if(gpu!=null && map==WaterScene.Stream && i==3)
                    {
                        var previous=panel.SampleBanner();
                        int changed=0;
                        var watch=System.Diagnostics.Stopwatch.StartNew();
                        for(int n=1;n<=12;n++)
                        {
                            double t=1+n/15.0;
                            gpu.Draw(scene,motion,t,t*scene.Wind,banner:banner);
                            long sample=panel.SampleBanner();
                            if(sample!=previous) changed++;
                            previous=sample;
                        }
                        Console.WriteLine("GPU dock: {0}/12 changed frames, {1} ms incl. sampling",changed,watch.ElapsedMilliseconds);
                        Check(changed==12,"continuous dock animation");
                    }
                    panel.PaintFrame(g,frame.Size,now+180000);
                    frame.Save("dist/dock-"+(gpu==null?"offline":"gpu")+"-"+map+"-"+i+".png",ImageFormat.Png);
                }
            }
            Console.WriteLine("PASS: dock scenes, day/night, rain, snow, GPU="+(gpu!=null));
        }
        finally { Ui.Select(null,initial); }
    }

    static void CheckWaters()
    {
        CheckDock();
        var instant=DateTimeOffset.Parse("2026-06-21T08:05:00+08:00");
        Check(Motion.BridgeCar(3,true)<Motion.BridgeCar(12,true) &&
              Motion.BridgeCar(2,false)>Motion.BridgeCar(7,false),"opposing bridge traffic");
        Check(Motion.BridgeCar(19,true)<0 && Motion.BridgeCar(19,false)<0,"bridge traffic gaps");
        foreach(var map in new[]{WaterScene.Stream,WaterScene.River})
        {
            var sky=new Sky(instant,city,null,water:map);
            var drift=new Motion(101);
            var size=new Size(1280,720);
            using(var bank=TackleArt.Shore(map,false,0))
            {
                Check(bank.Size==new Size(1920,540),"bank atlas dimensions");
                for(int i=0;i<60;i++)
                {
                    double t=6+i*.26;
                    var foot=Motion.Bobber(sky,t);
                    Check(bank.GetPixel((int)foot.X,(int)foot.Y-540).A==0,"float in open water "+map);
                    var area=drift.OverlayBounds(size,sky,t,drift.FloatPose(sky,t));
                    Check(area.IsEmpty!=Motion.Passing(sky,t),"passage upload bounds "+map);
                    Check(area.Width*area.Height<size.Width*size.Height/50,"localized passage "+map);
                }
                Check(!Motion.Passing(sky,102),"quiet channel "+map);
                if(map==WaterScene.River)
                {
                    // Isolate each overlay at a time when the other one is absent.
                    var ship=drift.OverlayBounds(size,sky,64,drift.FloatPose(sky,64));
                    Check(ship.Width>size.Width*.15 && ship.Height>size.Height*.07,
                        "freighter has a substantial profile at mid-channel");
                    bool left=false,right=false;
                    for(int seed=0;seed<16;seed++)
                    {
                        var flock=new Motion(seed);
                        flock.Begin(Motion.Visitor.Ducks,110);
                        var first=flock.OverlayBounds(size,sky,113,flock.FloatPose(sky,113));
                        var last=flock.OverlayBounds(size,sky,136,flock.FloatPose(sky,136));
                        left|=first.X>last.X;
                        right|=first.X<last.X;
                        for(int step=3;step<=26;step++)
                        {
                            var rect=flock.OverlayBounds(size,sky,110+step,flock.FloatPose(sky,110+step));
                            Check(!rect.IsEmpty && rect.Top>ship.Bottom+20 && rect.Right<size.Width*.56,
                                "ducks stay inshore, clear of freighter and line");
                        }
                    }
                    Check(left && right,"both duck directions");
                }
                if(map==WaterScene.Stream)
                {
                    var entry=Motion.Passage(sky,0);
                    var bend=Motion.Passage(sky,2);
                    var exit=Motion.Passage(sky,10);
                    var downstream=Motion.Passage(sky,15);
                    Check(bend.Y-entry.Y>2*Math.Abs(bend.X-entry.X),"stream approaches through arch");
                    Check(downstream.X-exit.X>5*Math.Abs(downstream.Y-exit.Y),"stream turns downstream");
                    using(var art=new Bitmap(typeof(Motion).Assembly.GetManifestResourceStream("stream.png")))
                    for(int step=0;step<=230;step++)
                    {
                        var point=Motion.Passage(sky,step/10.0);
                        int px=(int)(point.X*1.92), py=(int)(point.Y*1080/420);
                        var row=art.GetPixel((int)(point.X*2.048),1151);
                        int edge=611+row.R-row.B;
                        Check(point.Y*1152/420>edge,"leaves clear the far bank");
                        Check(bank.GetPixel(px,py-540).A<140,"leaves clear exposed rocks");
                    }
                }
            }
        }
        string tag=gpu==null ? "software" : "gpu";
        var motion=new Motion(77);
        var hashes=new System.Collections.Generic.HashSet<long>();
        long original=0;
        foreach(var water in new[]{WaterScene.Lake,WaterScene.River,WaterScene.Stream,WaterScene.Sea,WaterScene.Lake})
        {
            // Alternate order to change the environment with the same gear state.
            for(int step=0;step<2;step++)
            {
                int hour=(step+(int)water)%2;
                var scene=new Sky(instant.AddHours(hour*13),city,new WeatherReading {weather_code=0,cloud_cover=10},SeasonChoice.Summer,false,water);
                using(var image=new Bitmap(1600,900,PixelFormat.Format32bppPArgb))
                using(var g=Graphics.FromImage(image))
                {
                    motion.Fishing=hour==0;
                    if(gpu!=null)
                    {
                        gpu.Draw(scene,motion,7,7*scene.Wind);
                        using(var result=gpu.Snapshot())g.DrawImageUnscaled(result,0,0);
                    }
                    else
                    {
                        Landscape.Draw(g,image.Size,scene,motion.Fishing);
                        motion.Draw(g,image.Size,scene,7);
                    }
                    if(hour==0)
                    {
                        if(gpu!=null)
                        {
                            FloatCenter(image,scene);
                            gpu.Draw(scene,motion,9,9*scene.Wind);
                            using(var later=gpu.Snapshot())
                            {
                                int changed=0;
                                for(int y=520;y<650;y+=9)
                                for(int x=550;x<870;x+=11)
                                    if(Math.Abs(later.GetPixel(x,y).G-image.GetPixel(x,y).G)>2)changed++;
                                Check(changed>20,"moving water "+water);
                            }
                        }
                        long hash=17;
                        for(int y=260;y<594;y+=13)
                            for(int x=4;x<1590;x+=17)hash=unchecked(hash*31+image.GetPixel(x,y).ToArgb());
                        if(hashes.Count==0)original=hash;
                        if(hashes.Count==4)Check(original==hash,"restored lake");
                        else Check(hashes.Add(hash),"distinct land and water "+water);
                    }
                    string path="dist/water-"+tag+"-"+water+"-"+hour;
                    image.Save(path+".png",ImageFormat.Png);
                    using(var small=new Bitmap(image,800,450))small.Save(path+"-small.png",ImageFormat.Png);
                }
            }
        }
        Render("water-"+tag+"-autumn","2026-10-12T16:20:00+08:00",1,21,Motion.Visitor.Ducks,
            null,WaterScene.Stream,SeasonChoice.Autumn,RenderQuality.Balanced);
        Render("water-"+tag+"-snow","2026-01-15T10:05:00+08:00",73,93,Motion.Visitor.None,
            null,WaterScene.River,SeasonChoice.Winter,RenderQuality.Economy);
        Render("water-"+tag+"-storm","2026-07-05T13:30:00+08:00",95,100,Motion.Visitor.None,
            10,WaterScene.Sea,SeasonChoice.Summer);
        Console.WriteLine("PASS: four waters, day and night, restore original, "+tag);
    }

    private static void CheckOptions()
    {
        var now = DateTimeOffset.Parse("2026-12-15T01:11:00+08:00");
        CheckWaters();
        SeasonPreview(now);
        var current = new WeatherReading { weather_code = 63, cloud_cover = 91 };
        var options = new SceneOptions();
        Check(options.Automatic && options.Instant(now) == now && options.Conditions(current) == current, "sync defaults");
        options.Minute = 0;
        Check(options.Instant(now) == DateTimeOffset.Parse("2026-12-14T16:00:00Z"), "city midnight");
        options.Minute = 1439;
        Check(options.Instant(now.AddHours(6)) == DateTimeOffset.Parse("2026-12-15T15:59:00Z"), "fixed late time");
        options.Minute = 720;
        options.Season = SeasonChoice.Winter;
        options.Weather = WeatherChoice.Clear;
        var winter = new Sky(options.Instant(now), city, options.Conditions(current), options.Season);
        Check(winter.SunStrength > 0 && !Motion.Falling(winter) && winter.Frost == 1 && winter.Snow > 0, "sunny winter");
        foreach (SeasonChoice season in Enum.GetValues(typeof(SeasonChoice)))
        {
            var sky = new Sky(options.Instant(now), city, options.Conditions(null), season);
            Check(sky.Sun.Altitude == winter.Sun.Altitude && sky.Moon.Azimuth == winter.Moon.Azimuth, "season independent of sky");
            if (season == SeasonChoice.Spring) Check(sky.Spring == 1 && sky.Frost == 0, "forced spring");
            if (season == SeasonChoice.Summer) Check(sky.Spring + sky.Frost + sky.Autumn + sky.Snow == 0, "forced summer");
            if (season == SeasonChoice.Autumn) Check(sky.Autumn == 1 && sky.Frost == 0, "forced autumn");
        }
        int[] codes = {63, 0, 2, 3, 45, 63, 95, 73};
        foreach (WeatherChoice w in Enum.GetValues(typeof(WeatherChoice)))
        {
            options.Weather = w;
            var sky = new Sky(options.Instant(now), city, options.Conditions(current), SeasonChoice.Summer);
            Check(sky.Weather.weather_code == codes[(int)w], "weather preset " + w);
            Check(Motion.Falling(sky) == (w == WeatherChoice.Auto || w >= WeatherChoice.Rain), "precipitation " + w);
            if (w == WeatherChoice.Snow) Check(sky.Snow == 1 && sky.Frost == 0, "summer snowfall");
        }
        Check(current.weather_code == 63 && current.cloud_cover == 91, "original data unmodified");
        string file = Path.Combine(Path.GetTempPath(), "LakeView-" + Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(file,"{\"Minute\":107}");
            Check(SceneOptions.Load(file).Water==WaterScene.Lake && SceneOptions.Load(file).Minute==107,"legacy lake preset");
            File.WriteAllText(file,"{\"Minute\":108,\"Water\":99}");
            Check(SceneOptions.Load(file).Water==WaterScene.Lake && SceneOptions.Load(file).Minute==108,"unknown water preserves clock");
            foreach(WaterScene water in Enum.GetValues(typeof(WaterScene)))
            {
                var live=new SceneOptions { Water=water };
                live.Save(file);
                Check(SceneOptions.Load(file).Water==water && live.Automatic,"live water "+water);
            }
            options.Water=WaterScene.River;
            options.Save(file);
            var loaded = SceneOptions.Load(file);
            Check(loaded.Water==WaterScene.River && loaded.Minute == 720 && loaded.Weather == WeatherChoice.Snow && loaded.Season == SeasonChoice.Winter, "reload settings");
            new SceneOptions().Save(file);
            Check(SceneOptions.Load(file).Automatic, "saved reset");
            File.WriteAllText(file, "{\"Minute\":1440}");
            Check(SceneOptions.Load(file).Automatic, "invalid minute");
            File.WriteAllText(file, "broken");
            Check(SceneOptions.Load(file).Automatic, "corrupt file");
        }
        finally { if (File.Exists(file)) File.Delete(file); }
        Console.WriteLine("PASS: time, season, weather, reset and persistence");
    }

    static int Suite(string[] args)
    {
        CheckOptions();
        TestStorm();
        if (WeatherTests.Main(new string[0]) != 0) return 1;
        Sky day = Render("day", "2026-06-21T09:30:00+08:00", 0, 9, Motion.Visitor.Flock);
        Sky evening = Render("evening", "2026-12-15T16:35:00+08:00", 1, 16, Motion.Visitor.Ducks);
        Sky sunset = Render("sunset", "2026-09-21T18:03:00+08:00", 0, 6, Motion.Visitor.Flock);
        Render("stars-july","2026-07-14T23:00:00+08:00",0,4,Motion.Visitor.None);
        Render("stars-winter","2026-12-09T22:00:00+08:00",0,4,Motion.Visitor.None);
        Sky night = Render("night", "2026-12-24T21:00:00+08:00", 0, 4, Motion.Visitor.Fireflies);
        CheckCatalog(day,night);
        Sky snow = Render("snow", "2026-12-15T12:00:00+08:00", 73, 93, Motion.Visitor.Ducks);
        Sky rain = Render("rain", "2026-06-21T09:30:00+08:00", 63, 98, Motion.Visitor.Ducks);
        Check(snow.Snow==1 && rain.Snow==0, "snow coverage");
        var cold = new Sky(DateTimeOffset.Parse("2026-12-21T04:00:00Z"),city,new WeatherReading{ temperature_2m=-5,wind_speed_10m=32 });
        var south = new Sky(DateTimeOffset.Parse("2026-12-21T04:00:00Z"),new WeatherCity{ latitude=-30,longitude=113 },null);
        Check(cold.Frost>0.7 && south.Frost<0.05 && cold.Wind>day.Wind, "season, hemisphere, wind");
        CheckTackle(day);
        if (gpu!=null) { Animated(day); CheckFishing(day); CheckWindows(night); }
        Check(day.Sun.X < 500 && day.SunStrength > 0.9 && day.MoonStrength == 0, "morning");
        Check(evening.Sun.X > 500 && evening.MoonStrength > 0, "daytime moon");
        Check(sunset.SunStrength > 0 && sunset.Sun.Altitude < 10, "sunset");
        Check(night.SunStrength == 0 && night.MoonStrength > 0.95 && night.Fraction > 0.95, "full moon");
        Check(snow.SunStrength == 0 && snow.MoonStrength == 0 && snow.Weather.Snow && !snow.Weather.Rain, "snow");
        Check(rain.Weather.Rain && rain.SunStrength == 0, "rain");
        var other = new Sky(DateTimeOffset.Parse("2026-06-21T01:30:00Z"), city, null);
        Check(Math.Abs(other.Sun.Altitude-day.Sun.Altitude)<0.0001, "same instant across time zones");
        var motion = new Motion(99);
        motion.Update(7, night);
        Check(motion.Current != Motion.Visitor.None && motion.Current != Motion.Visitor.Flock, "night animals");
        motion.Update(60, night);
        Check(motion.Current == Motion.Visitor.None, "animals leave");
        motion.Update(130, new Sky(DateTimeOffset.Parse("2026-12-24T21:00:00+08:00"), city, rain.Weather));
        Check(motion.Current == Motion.Visitor.Ducks, "rain animals");
        motion.Enabled = false;
        motion.Update(132, day);
        Check(motion.Current == Motion.Visitor.None, "animals disabled");
        var fog = new Sky(DateTimeOffset.Parse("2026-12-15T16:35:00+08:00"), city, new WeatherReading { weather_code = 45 });
        Check(fog.SunStrength == 0 && fog.MoonStrength == 0, "fog hides both bodies");
        var elsewhere = new Sky(DateTimeOffset.Parse("2026-06-21T01:30:00Z"),
            new WeatherCity { latitude = 38.9, longitude = -77.0 }, null);
        Check(elsewhere.SunStrength == 0, "different longitude, same instant");
        var later = new Sky(DateTimeOffset.Parse("2026-06-21T01:31:00Z"), city, null);
        Check(later.Sun.X > day.Sun.X && later.Sun.Y < day.Sun.Y && later.Moon.X != day.Moon.X, "moving sky");
        var kinds = new System.Collections.Generic.HashSet<Motion.Visitor>();
        for (int i = 0; i < 50; ++i)
        {
            var visit = new Motion(i);
            visit.Update(7, i % 2 == 0 ? day : night);
            kinds.Add(visit.Current);
        }
        Check(kinds.Count == 4 && !kinds.Contains(Motion.Visitor.None), "random encounters");
        FishingTests.Animations(day,gpu);
        if (args.Contains("--live"))
        {
            using (var service = new DesktopWeather(Path.Combine("dist","live-test"), true))
            {
                service.SetCity(Cities.Find(1815577),true);
                service.RefreshIfDue().GetAwaiter().GetResult();
                var forecast = service.At(DateTimeOffset.UtcNow);
                Check(forecast.FromMet, "live MET weather unavailable or outside the hourly forecast window");
                Check(!service.EstimatedZone, "city timezone");
                Console.WriteLine("City offset: " + service.CityTime(DateTimeOffset.UtcNow).Offset);
                Check(forecast.current.wind_speed_10m.HasValue && forecast.current.temperature_2m.HasValue, "live wind and temperature");
                Console.WriteLine("Live: " + service.City + " " + forecast.current.Description + " " + forecast.current.cloud_cover + "%");
            }
        }
        Console.WriteLine("PASS: astronomy, weather visibility, animal timing and all scene renders");
        return 0;
    }
}
