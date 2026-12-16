using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.IO;
using System.Windows.Forms;

internal static class FishingTests
{
    static void Assert(bool ok,string label)
    {
        if(!ok)throw new Exception("Fishing: "+label);
    }
    static FishingWater Water(double lat,double lon,int hour,int month,int code)
    {
        return FishingWater.At(new WeatherCity{name="长沙市",latitude=lat,longitude=lon},
            new DateTimeOffset(2026,month,19,hour,15,0,TimeSpan.FromHours(8)),SeasonChoice.Auto,new WeatherReading{weather_code=code});
    }
    static void Shot(FishingGame game,int page,string name,long now)
    {
        using(var f=new FishDialog(game,delegate{game.Lift(now);}))
        using(var b=new Bitmap(864,618))
        using(var g=Graphics.FromImage(b))
        {
            f.ShowPage(page);
            f.PaintFrame(g,b.Size,now);
            b.Save("dist/fish-"+name+".png",ImageFormat.Png);
        }
    }
    static void Languages()
    {
        var initial=Ui.Choice;
        string dir=Path.GetFullPath("dist/diagnostics/"+Guid.NewGuid().ToString("N"));
        string path=Path.Combine(dir,"language.txt");
        try
        {
            foreach(var code in Ui.Codes)
            {
                Assert(Ui.Select(dir,code),"write language");
                Ui.Select(null,"auto");
                Ui.Load(dir);
                Assert(Ui.Choice==code && Ui.Group("species").Length==33 &&
                    Fish.All.Select(f=>f.Name).Distinct().Count()==33,"language and species");
                Assert(Fish.Baits.Length==Fish.Costs.Length && Fish.Lures.Length==Fish.Baits.Length &&
                    Fish.Tools.Length==Fish.Prices.Length && Fish.Effects.Length==Fish.Tools.Length,"inventory translations");
                Assert(Fish.All.All(f=>f.Hint.Contains(Fish.Baits[f.Bait])),"species hints");
                Assert(!Ui.Select(dir,"unknown") && Ui.Choice==code,"invalid selection");
            }
            Ui.Select(dir,"zh-CN");
            string file=Path.Combine(dir,"fishing.json");
            var water=Water(28,113,7,4,0);
            var original=new FishingGame(file,new Random(12),water,FishingGame.Now);
            original.Advance(original.Data.Due);
            Assert(original.Lift(original.Data.Due+1),"sample landing");
            long due=original.Data.Due;
            original.Advance(due);
            string before=File.ReadAllText(file);
            foreach(string language in new[]{"en-US","zh-TW","zh-CN"})
            {
                Ui.Select(dir,language);
                Ui.Load(dir);
                var copy=new FishingGame(file,new Random(8),water,due+90000);
                copy.Advance(due+90000);
                Assert(copy.Countdown(due+90000)=="8:30" && copy.Data.Hook.Id==original.Data.Hook.Id &&
                    copy.Data.Last.Id==original.Data.Last.Id && copy.Data.Bag.Count==1 &&
                    copy.Data.Bag[0].DisplayPlace.Contains(Fish.Baits[0]) && copy.Data.Status==Ui.S("log.bite") &&
                    File.ReadAllText(file)==before,"reload with a bite in another language");
            }
            File.WriteAllText(path,"unknown");
            Ui.Load(dir);
            Assert(Ui.Choice=="auto","recover invalid preference");
            Console.WriteLine("PASS: language preference, fallback, 33 species, hints and gear");
        }
        finally
        {
            Ui.Select(null,initial);
            foreach(string name in new[]{"language.txt","fishing.json","fishing.json.bak","fishing.json.next"})
            {
                string file=Path.Combine(dir,name);
                if(File.Exists(file)) File.Delete(file);
            }
            if(Directory.Exists(dir)) Directory.Delete(dir);
        }
    }
    internal static void Run()
    {
        Languages();
        Assert(Fish.All.Length==33 && Fish.All.Select((f,i)=>f.Id==i && f.Min>0 && f.Max>f.Min).All(x=>x),"species data");
        var water=Water(28,113,7,4,0);
        var random=new Random(128);
        double total=0,min=600,max=0;
        foreach(int h in new[]{6,12,18,22})
        foreach(int weather in new[]{0,2,3,45,63,95,73})
        foreach(int tools in new[]{0,7})
        {
            var w=Water(28,113,h,4,weather);
            double sum=0;
            for(int i=0;i<5000;i++)
            {
                double wait=w.Wait(random,tools)/60000.0;
                min=Math.Min(min,wait); max=Math.Max(max,wait);
                Assert(wait>=10 && wait<=600,"waiting bounds");sum+=wait;
            }
            Assert(sum/5000>=60 && sum/5000<=120,"mean per condition");
            total+=sum;
        }
        Console.WriteLine("280000 waits (minutes) avg={0:F2} min={1:F2} max={2:F2}",total/280000,min,max);
        var carp=Fish.All[1];var grass=Fish.All[2];
        double baseWeight=water.Weight(grass,0,0);
        Assert(water.Weight(carp,1,0)>water.Weight(carp,0,0),"preferred food");
        Assert(Water(28,113,7,7,0).Weight(grass,0,0)>baseWeight,"season");
        Assert(Water(28,113,22,4,0).Weight(grass,0,0)<baseWeight,"hour");
        Assert(Water(28,113,7,4,63).Weight(grass,0,0)<baseWeight,"weather");
        Assert(Water(28,114,7,4,0).Weight(grass,0,0)!=baseWeight,"site");
        Assert(Water(-41,114,7,4,0).Season==3 && Water(47,114,7,4,0).Weight(Fish.All[17],1,0)==0,"south / polar habitat");
        var found=new bool[Fish.All.Length];
        for(int n=0;n<12000;n++)found[water.Pick(random,n%6,7).Id]=true;
        Assert(found.All(b=>b),"all species attainable");
        long now=FishingGame.Now;
        string file=Path.GetFullPath("dist/diagnostics/"+Guid.NewGuid().ToString("N")+".json");
        try
        {
            var game=new FishingGame(file,random,water,now);
            Shot(game,0,"home",now+180000);Shot(game,1,"locked",now);
            Shot(game,3,"shop",now);
            using(var f=new FishDialog(game,delegate{}))
            {
                Assert(f.VisibleSpecies().Length==30,"no secret silhouettes");
                int gold=game.Data.Coins;
                Assert(!game.Buy(2,true,now) && game.Data.Coins==gold,"no overdraft");
                Assert(game.Buy(3,false,now) && game.Data.Stock[3]==5,"buy bait");
                long oldDue=game.Data.Due;
                Assert(game.Equip(3,now+1000) && game.Data.Stock[3]==4 && game.Data.Start==now+1000 &&
                    game.Data.Due!=oldDue && game.Data.Due>=now+601000,"changing bait casts and consumes one portion");
                var due=game.Data.Due;
                Assert(game.Equip(3,now+1200) && !game.Equip(2,now+1500) && game.Data.Stock[3]==4 &&
                    game.Data.Due==due && game.Data.Start==now+1000,"same or unavailable bait preserves the cast");
                game.Toggle(now+2000); game.Advance(due+120000);
                Assert(!game.Enabled && game.Data.Hook==null && !game.Equip(0,now+3000),"mode off");
                game.Toggle(now+122000);
                Assert(game.Enabled && game.Data.Due==due+120000 && game.Data.Stock[3]==4,"resume");
                due=game.Data.Due; int events=0;
                game.Bite+=delegate {events++;};
                Assert(!game.Lift(due-1),"too early");
                game.Advance(due);game.Advance(due+100);
                Assert(events==1 && game.Data.Stock[3]==4 && game.Remaining(due)==600 && game.Countdown(due)=="10:00","single bite without spending more bait");
                Assert(!game.Equip(0,due+100) && game.Data.Bait==3 && game.Data.Due==due,"cannot replace hooked bait");
                Shot(game,0,"bite",due+9000);
                var restored=new FishingGame(file,new Random(5),water,due+300000);
                restored.Advance(due+300000);
                Assert(restored.Countdown(due+300000)=="5:00" && restored.Data.Hook!=null &&
                    restored.Data.Stock[3]==4 && restored.Data.Due==due,"mid-bite reload");
                game.Advance(due+60000);
                Assert(game.Countdown(due+60000)=="9:00" && game.Data.Escaped==0,"old deadline is no longer active");
                Assert(game.Lift(due+599999) && !game.Lift(due+599999),"before cutoff once");
                var item=game.Data.Last;
                Assert(game.Data.Count[item.Id]==1 && game.Data.Bag.Count==1 && game.Data.Stock[3]==3,"landing and automatic recast");
                int coins=game.Data.Coins;
                Assert(game.Sell(item) && !game.Sell(item) && game.Data.Coins==coins+item.Value && game.Data.Best[item.Id]>0,"sale and permanent record");
                game.Notifications();
                due=game.Data.Due;
                game.Advance(due);
                Assert(events==1,"alerts off");
                game.Toggle(due+1000);game.Toggle(due+599000);
                Assert(game.Remaining(due+599000)==1 && !game.Lift(due+600000) && game.Data.Escaped==1 && game.Data.Bait==0 && game.Data.Stock[3]==3,"escape at cutoff");
                due=game.Data.Due;game.Advance(due+86400000);
                Assert(game.Data.Escaped==2 && game.Data.Due>due+86400000,"resume after long absence");
                due=game.Data.Due;game.Advance(due);
                game.Data.Hook=new Landing{Id=30,Grams=1900,At=due,Place="测试"};
                Assert(f.VisibleSpecies().Length==30 && game.Lift(due+1) && f.VisibleSpecies().SequenceEqual(Enumerable.Range(0,31)),"discover only landed secret");
                game.Data.Coins=1000;
                Assert(game.Buy(1,true,due+1) && !game.Buy(1,true,due+1),"permanent gear only once");
                game.Toggle(due+2);
                var copy=new FishingGame(file,random,water,due+20);
                Assert(!copy.Enabled && copy.Data.Tools==2 && copy.Data.Bag.Count==1 && copy.Data.Count[30]==1 && !copy.Data.Notify,"saved progress");
            }

            // Use the remaining three portions from the saved game, switching back and forth.
            long change=game.Data.DisabledAt+1000;
            game.Toggle(change++);
            for(int spare=2;spare>=0;spare--)
            {
                Assert(game.Equip(3,change) && game.Data.Stock[3]==spare && game.Data.Start==change,"recast with paid bait");
                change++;
                if(spare>0) Assert(game.Equip(0,change) && game.Data.Start==change && game.Data.Stock[3]==spare,
                    "switching to dough recasts without refund");
                change++;
            }
            var resumed=new FishingGame(file,new Random(41),water,change);
            long bite=resumed.Data.Due;
            Assert(resumed.Data.Bait==3 && resumed.Data.Stock[3]==0 && bite==game.Data.Due &&
                resumed.Data.Start==game.Data.Start && resumed.Equip(3,change) && resumed.Data.Due==bite,"last portion survives reload");
            string language=Ui.Choice;
            foreach(var code in new[]{"zh-CN","zh-TW","en-US"})
            {
                Ui.Select(null,code);
                resumed.Water=FishingWater.At(null,DateTimeOffset.FromUnixTimeMilliseconds(change),SeasonChoice.Spring,null);
                Assert(resumed.Data.Status.Contains(Fish.Baits[3]),"localized recast");
                Shot(resumed,0,"last-"+code,change);
            }
            Ui.Select(null,language);
            resumed.Advance(bite);
            Assert(resumed.Data.Hook.Place.EndsWith(Fish.Baits[3]) && resumed.Data.Stock[3]==0,"last portion attracts fish");
            Assert(resumed.Lift(bite+1) && resumed.Data.Bait==0 && resumed.Data.Stock[3]==0,"next cast falls back to dough");
        }
        finally
        {
            foreach(string suffix in new[]{"",".bak",".next"}) if(File.Exists(file+suffix))File.Delete(file+suffix);
        }
        var demo=new FishingGame(null,random,water,now);
        foreach(int i in new[]{0,2,4,6,9,10,11,1})
        {
            long due=demo.Data.Due;
            demo.Data.Hook=new Landing{Id=i,Grams=(Fish.All[i].Min+Fish.All[i].Max)/3,Place=water.Label+"  ·  面团",At=now-i*4200000};
            demo.Lift(due+1);
        }
        Shot(demo,1,"guide",now); Shot(demo,2,"bag",now);
        Console.WriteLine("PASS: fishing mode, ecology, timing, bite, escape, discovery, wallet, storage and UI");
    }

    internal static void Animations(Sky day, GpuScene gpu)
    {
        var rod=new Motion(77) { Enabled=false, Fishing=true, Pull=1.16, BiteSeed=19 };
        for (int minute=0;minute<10;minute++)
        {
            double high=0, low=99, left=2000, right=0;
            for(int frame=0;frame<600;frame++)
            {
                double age=60*minute+frame*.1;
                rod.BiteAge=age;
                var pose=rod.FloatPose(day,age);
                high=Math.Max(high,pose.Bend); low=Math.Min(low,pose.Bend);
                left=Math.Min(left,pose.Foot.X); right=Math.Max(right,pose.Foot.X);
                Assert(pose.RodEnd.Y<pose.Foot.Y-16 && pose.Foot.X>1000 && pose.Foot.X<1218,"line endpoints");
            }
            Assert(high>22 && low<6 && right-left>29,"fight and rest minute "+minute);
        }
        rod.BiteAge=600;
        Assert(rod.FloatPose(day,600).Bend==0,"no pull after timeout");
        rod.BiteAge=542;
        rod.Fishing=false;
        Assert(rod.FloatPose(day,542).Bend==0,"no gear when off");
        var leap=new Motion(14) {Fishing=false};
        leap.Begin(Motion.Visitor.LeapingFish,0);
        var frameSize=new Size(1600,900);
        var center=leap.LeapCenter;
        int cx=(int)(center.X*1600/1920),cy=(int)(center.Y*900/1080);
        Console.WriteLine("Leap center {0} {1}, peak {2}",cx,cy,leap.LeapPeak);
        using(var a=new Bitmap(1600,900))
        using(var g=Graphics.FromImage(a))
        {
            leap.Draw(g,frameSize,day,leap.LeapPeak);
            int pixels=0;
            for(int y=cy-100;y<cy-10;y++)
            for(int x=cx-30;x<cx+30;x++) if(a.GetPixel(x,y).A>90) pixels++;
            Assert(pixels>25,"leaping fish visible above lake without gear");
            leap.Enabled=false;
            leap.Update(leap.LeapPeak,day);
            Assert(leap.Current==Motion.Visitor.None,"random wildlife off cancels leap");
            g.Clear(Color.Transparent);
            leap.Draw(g,frameSize,day,leap.LeapPeak);
            for(int y=cy-100;y<cy-10;y++)
            for(int x=cx-30;x<cx+30;x++) Assert(a.GetPixel(x,y).A==0,"no jump when disabled");
            if(gpu==null)
            {
                rod.Fishing=true;
                Landscape.Draw(g,frameSize,day);
                rod.Draw(g,frameSize,day,542);
                a.Save("dist/fight-software.png",ImageFormat.Png);
            }
        }
        if(gpu!=null)
        {
            // A wild fish can leap independently of a hooked fish on the same screen.
            var simultaneous=new Motion(14) { Fishing=true, BiteAge=544, BiteSeed=19, Pull=1.16 };
            simultaneous.Begin(Motion.Visitor.LeapingFish,0);
            double peak=simultaneous.LeapPeak;
            gpu.Draw(day,simultaneous,peak,peak);
            using(var scene=gpu.Snapshot())
            {
                scene.Save("dist/leap-with-bite.png",ImageFormat.Png);
                var alone=new Motion(14) { Fishing=true, BiteAge=544, BiteSeed=19, Pull=1.16 };
                gpu.Draw(day,alone,peak,peak);
                using(var compare=gpu.Snapshot())
                {
                    int pixels=0;
                    for(int y=cy-110;y<cy-10;y++)
                    for(int x=cx-30;x<cx+30;x++)
                        if(scene.GetPixel(x,y)!=compare.GetPixel(x,y)) pixels++;
                    Assert(pixels>25,"jump visible while fighting");
                    for(int y=510;y<640;y+=2)
                    for(int x=850;x<1170;x+=2)
                        Assert(scene.GetPixel(x,y)==compare.GetPixel(x,y),"leap clear of tackle");
                }
            }
            leap.Enabled=true;
            leap.Begin(Motion.Visitor.LeapingFish,0);
            center=leap.LeapCenter;
            cx=(int)(center.X*1600/1920);cy=(int)(center.Y*900/1080);
            Directory.CreateDirectory("dist/jump-frames");
            Directory.CreateDirectory("dist/run-frames");
            for(int i=0;i<75;i++)
            {
                double t=i/25.0;
                gpu.Draw(day,leap,t,t);
                using(var b=gpu.Snapshot())
                using(var crop=b.Clone(new Rectangle(cx-170,cy-116,340,166),PixelFormat.Format32bppArgb))
                    crop.Save("dist/jump-frames/"+i.ToString("D3")+".png",ImageFormat.Png);
            }
            rod.Fishing=true;
            for(int i=0;i<150;i++)
            {
                double t=540+i/20.0;
                rod.BiteAge=t;
                gpu.Draw(day,rod,t,10+t-540);
                using(var b=gpu.Snapshot())
                using(var crop=b.Clone(new Rectangle(811,482,432,208),PixelFormat.Format32bppArgb))
                    crop.Save("dist/run-frames/"+i.ToString("D3")+".png",ImageFormat.Png);
            }
        }
        Console.WriteLine("PASS: random fish, hidden gear, 10 minutes of flex and lateral pulls");
    }

    internal static void Render(GpuScene gpu)
    {
        var sky=new Sky(DateTimeOffset.Parse("2026-06-21T09:30:00+08:00"),new WeatherCity{latitude=28.2,longitude=112.97},new WeatherReading{weather_code=0,cloud_cover=8});
        var movement=new Motion(37);
        movement.Enabled=false;movement.Fishing=false;
        gpu.Draw(sky,movement,7,7);
        using(var frame=gpu.Snapshot())
        {
            frame.Save("dist/fish-off.png",ImageFormat.Png);
            using(var small=new Bitmap(frame,800,450))small.Save("dist/fish-off-small.png",ImageFormat.Png);
            movement.Fishing=true;
            gpu.Draw(sky,movement,7,7);
            using(var on=gpu.Snapshot())
            {
                int changed=0;
                for(int y=530;y<900;y+=3)
                for(int x=900;x<1600;x+=3)if(frame.GetPixel(x,y)!=on.GetPixel(x,y))changed++;
                Assert(changed>1000,"bare bank differs");
                gpu.Draw(sky,new Motion(37){Fishing=false},7,7);
                using(var off=gpu.Snapshot())Assert(off.GetPixel(1557,797)==frame.GetPixel(1557,797),"mode restore");
            }
        }
        Directory.CreateDirectory("dist/bite-frames");
        double deep=0,high=0;
        movement.BiteSeed=19;movement.Pull=1.16;
        for(int i=0;i<120;i++)
        {
            double t=7+i/20.0;
            movement.BiteAge=i/20.0-.6;
            var p=movement.FloatPose(sky,t);
            deep=Math.Max(deep,p.Depth);high=Math.Min(high,p.Depth);
            gpu.Draw(sky,movement,t,7);
            using(var frame=gpu.Snapshot())
            using(var cut=frame.Clone(new Rectangle(800,493,370,161),PixelFormat.Format32bppArgb))
                cut.Save("dist/bite-frames/"+i.ToString("D3")+".png",ImageFormat.Png);
        }
        Assert(deep>13 && high<-.3,"dip and rebound");
        Console.WriteLine("PASS: fishing toggles and float physics "+high+" .. "+deep);
    }
}
