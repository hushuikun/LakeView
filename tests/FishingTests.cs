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
    static void ShareCards()
    {
        var original=Ui.Choice;
        try
        {
            using(var atlas=TackleArt.Read("fish.png"))
            foreach(string lang in Ui.Codes.Skip(1))
            {
                Ui.Select(null,lang);
                foreach(var fish in Fish.All)
                {
                    var item=new Landing{Id=fish.Id,Grams=(fish.Min+fish.Max)/2,Scene=fish.Scenes[0],
                        Place="Private city",At=1797501600000L};
                    using(var card=CatchCard.Render(item,atlas))
                    {
                        Assert(card.Size==new Size(1200,900),"share resolution");
                        if(fish.Id==0 || fish.Id==35 || fish.Id==38 || fish.Id==46 || fish.Id==47)
                            card.Save("dist/card-"+lang+"-"+fish.Id+".png",ImageFormat.Png);
                        if(fish.Id==0)
                        {
                            item.Place="Other location";
                            using(var copy=CatchCard.Render(item,atlas))
                            using(var a=new MemoryStream())
                            using(var b=new MemoryStream())
                            {
                                card.Save(a,ImageFormat.Png); copy.Save(b,ImageFormat.Png);
                                Assert(a.ToArray().SequenceEqual(b.ToArray()),"city-independent PNG");
                            }
                        }
                    }
                }
            }
        }
        finally { Ui.Select(null,original); }
        Console.WriteLine("PASS: 144 catch cards, four waters, no city in export");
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
                Assert(Ui.Choice==code && Ui.Group("species").Length==48 &&
                    Fish.All.Select(f=>f.Name).Distinct().Count()==48,"language and species");
                Assert(Ui.Group("shop.palette").Length==FloatStyle.All.Length,"palette labels");
                Assert(Fish.Baits.Length==Fish.Costs.Length && Fish.Lures.Length==Fish.Baits.Length &&
                    Fish.Tools.Length==Fish.Prices.Length && Fish.Effects.Length==Fish.Tools.Length,"inventory translations");
                Assert(Ui.Group("tools.inland").Length==Fish.Prices.Length &&
                    Ui.Group("shop.inland").Length==Tackle.Slots,"inland gear labels");
                for(int id=0;id<Fish.Prices.Length;id++)
                {
                    bool changes=id%Tackle.Slots<=Tackle.Reel;
                    Assert((Ui.Group("tools.inland")[id]!=Fish.Tools[id])==changes &&
                        (TackleArt.GearIcon(id,false)!=TackleArt.GearIcon(id,true))==changes,"shared gear "+id);
                }
                Assert(Fish.All.All(f=>f.IsMythic ? f.Hint.Contains(Ui.S("guide.stars")) : f.Hint.Contains(Fish.Baits[f.Bait])),"species hints");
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
            Console.WriteLine("PASS: language preference, fallback, 48 species, hints and gear");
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
    sealed class ShortWait : Random
    {
        public override double NextDouble() { return 1-Math.Exp(-1.1/14400); }
    }

    static void Wishes()
    {
        var water=Water(28,113,23,7,0);
        var now=FishingGame.Now;
        var path=Path.GetFullPath("dist/diagnostics/"+Guid.NewGuid().ToString("N")+".json");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        try
        {
            // A 33-species legacy save with no animation or wish fields.
            var legacy=new {Start=now, Due=now+3600000,Stock=new[]{0,5,0,0,0,0},
                Count=Enumerable.Range(0,33).ToArray(), Best=Enumerable.Range(10,33).ToArray(), Coins=712};
            File.WriteAllText(path,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(legacy));
            var game=new FishingGame(path,new Random(31),water,now);
            Assert(game.Error==null && game.Data.CastAnimation && game.Data.CatchAnimation && game.Data.Wishes==0 &&
                game.Data.Count.Length==48 && game.Data.Count[32]==32 && game.Data.Best[32]==42 &&
                game.Data.Count[33]==0 && game.Data.Coins==712 && game.Data.Due==legacy.Due,"legacy 33 migration");
            var clock=new WishingStars(new ShortWait());
            Assert(!clock.Step(game,now,0,true) && !clock.Step(game,now+1000,1,true),"no early event");
            Assert(!clock.Step(game,now+2000,2,false) && !clock.Step(game,now+60000,60,true),"hidden clock paused");
            Assert(!clock.Step(game,now+61000,61,true) && clock.Step(game,now+61500,61.5,true) &&
                !clock.Step(game,now+61500,61.5,true) && game.Data.Wishes==1,"two displays one event");
            Assert(game.Equip(1,now+63000) && game.Data.Stock[1]==4 && game.Data.Wishes==0,"recast resets");
            game.ToggleAnimation();
            game.Wish(now+64000); game.Wish(now+65000);
            var resumed=new FishingGame(path,new Random(32),water,now+66000);
            Assert(!resumed.Data.CatchAnimation && resumed.Data.Wishes==2 && resumed.Data.Stock[1]==4,"resume same line");
            Shot(resumed,0,"wishes",now+66000);
            int bites=0;
            resumed.Bite+=delegate{bites++;};
            long min=resumed.Data.Start+600000;
            Assert(resumed.Wish(now+68000) && resumed.Data.Due==min && resumed.Data.Hook==null && !resumed.Wish(now+69000),"ten minute floor");
            resumed.Advance(min);
            using(var panel=new FishDialog(resumed,delegate{}))
            {
                Assert(resumed.Data.Hook.Id==Fish.Starwake && !panel.VisibleSpecies().Contains(Fish.Starwake) && bites==1,"hidden until reeled");
                Assert(resumed.Lift(min+500) && !resumed.Lift(min+501) && panel.VisibleSpecies().Contains(Fish.Starwake) &&
                    resumed.Data.Wishes==0 && resumed.Data.Stock[1]==3 && resumed.Data.Count[Fish.Starwake]==1,"one catch, one new cast");
            }
            var other=new FishingGame(null,new Random(10),water,now);
            other.Data.Due=now+7200000;
            other.Data.Tools=2; other.Data.ReelOnCast=true;
            var fast=new WishingStars(new ShortWait());
            Assert(!fast.Step(other,now,0,true) && fast.Step(other,now+1000,1,true),"reel compensation");
            other.Wish(now+200000);
            Assert(other.Wish(now+905000) && other.Data.Hook.Id==Fish.Starwake && other.Data.Due==now+905000,"instant mythic");
            other.Advance(other.Data.Due+FishingGame.Window);
            Assert(other.Data.Wishes==0 && other.Data.Escaped==1 && other.Data.Count[Fish.Starwake]==0,"escape hides mythic");
            Assert(!other.Wish(other.Data.Due),"late star cannot replace regular bite");
            Console.WriteLine("PASS: legacy migration, wish clock, reel, reload, mythical hook, escape, guide");
        }
        finally
        {
            foreach(string suffix in new[]{"",".bak",".next"}) if(File.Exists(path+suffix)) File.Delete(path+suffix);
        }
    }
    static void Film()
    {
        var sky=new Sky(DateTimeOffset.Parse("2026-06-21T23:30:00+08:00"),new WeatherCity{latitude=28.2,longitude=112.97},
            new WeatherReading{weather_code=0,cloud_cover=8},SeasonChoice.Summer,true,WaterScene.Sea);
        Assert(WishingStars.Clear(sky,new SceneOptions()) && !WishingStars.Clear(sky,new SceneOptions{Minute=1140}) &&
              !WishingStars.Clear(sky,new SceneOptions{Weather=WeatherChoice.Clear}),"live unforced sky");
        var day=new Sky(DateTimeOffset.Parse("2026-06-21T09:30:00+08:00"),new WeatherCity{latitude=28.2,longitude=112.97},
            new WeatherReading{weather_code=0,cloud_cover=8},SeasonChoice.Summer,true,WaterScene.Stream);
        Assert(!WishingStars.Clear(day,new SceneOptions()),"daylight excluded");
        using(var b=new Bitmap(800,450))
        using(var g=Graphics.FromImage(b))
        {
            var motion=new Motion(13){Enabled=false,WishAge=1.24,WishSeed=284};
            motion.Draw(g,b.Size,sky,1.24);
            Assert(motion.Dirty(b.Size,sky).Top==0 && Enumerable.Range(0,100).Any(y=>Enumerable.Range(350,200).Any(x=>b.GetPixel(x,y).A>160)),"gold train without wildlife");
            var durations=new System.Collections.Generic.HashSet<double>();
            foreach(var f in Fish.All)
            {
                var landed=new Landing{Id=f.Id, Grams=(f.Min+f.Max)/2};
                using(var film=new CatchFilm(landed,f.Secret ? sky : day,b.Size,false))
                {
                    Assert(durations.Add(film.Duration) && film.Duration<6,"unique timing "+f.Id);
                    film.Paint(g,b.Size,1.4);
                    film.Paint(g,b.Size,2.65);
                    if(f.IsMythic || f.Id==23 || f.Id==15) b.Save("dist/landing-"+f.Id+".png",ImageFormat.Png);
                    if(f.Id==1)
                    {
                        Directory.CreateDirectory("dist/landing-frames");
                        for(int i=0;i<film.Duration*20;i++)
                        {
                            film.Paint(g,b.Size,i/20.0);
                            b.Save("dist/landing-frames/"+i.ToString("D3")+".jpg",ImageFormat.Jpeg);
                        }
                    }
                }
            }
        }
        Console.WriteLine("PASS: 48 landing sequences, artwork, eligibility, software wishing stars");
    }
    static void Waters()
    {
        var rng=new Random(1928);
        int rolls=0;
        foreach(WaterScene scene in Enum.GetValues(typeof(WaterScene)))
        {
            var seen=new bool[Fish.All.Length];
            foreach(int lat in new[]{12,30,55})
            foreach(int weather in new[]{0,2,3,45,63,95,73})
            foreach(int month in new[]{1,4,7,10})
            foreach(int hour in new[]{6,12,18,23})
            foreach(int bait in Enumerable.Range(0,Fish.Baits.Length))
            {
                var w=Water(lat,113,hour,month,weather).In(scene);
                var sample=w.Preview(rolls);
                Assert(sample.LivesIn(scene) && !sample.Secret,"preview pool");
                Assert(w.MythicFish.Id==(scene==WaterScene.Sea ? Fish.Sailfish : Fish.Starwake),"mythic habitat");
                foreach(var f in Fish.All)
                {
                    Assert(f.LivesIn(WaterScene.Sea)==(f.Id>=40),"saltwater boundary");
                    if(!f.LivesIn(scene) || f.IsMythic) Assert(w.Weight(f,bait,7)==0,"no cross-map weight");
                }
                for(int n=0;n<4;n++)
                {
                    var result=w.Pick(rng,bait,n==0?0:7);
                    Assert(result.LivesIn(scene) && !result.IsMythic,"map isolation");
                    seen[result.Id]=true;
                    rolls++;
                }
            }
            Assert(Fish.All.All(f=>seen[f.Id]==(f.LivesIn(scene)&&!f.IsMythic)),"all ordinary and rare species reachable "+scene);
        }
        long now=FishingGame.Now;
        string file=Path.GetFullPath("dist/diagnostics/"+Guid.NewGuid().ToString("N")+".json");
        var lake=Water(28,113,7,4,0);
        var sea=lake.In(WaterScene.Sea);
        try
        {
            var fresh=new FishingGame(file,rng,lake,now);
            fresh.Data.Count[0]=8;
            fresh.Notifications();
            Assert(!new FishingGame(file,rng,sea,now).Data.Unlocked(WaterScene.Stream),"new save cannot inherit old milestones");
            foreach(var stage in new[]{1,2,3})
            {
                var old=new {Start=now,Due=now+3600000,Stock=new int[6],
                    Count=new[]{stage==1 ? 5 : 8}.Concat(new int[stage==1 ? 33 : 47]).ToArray(),
                    Best=new int[stage==1 ? 34 : 48],StreamCatches=stage==3 ? 2 : 0,RiverCatches=stage==3 ? 2 : 0};
                File.WriteAllText(file,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(old));
                var migrated=new FishingGame(file,rng,sea,now);
                migrated.Notifications();
                var copy=new FishingGame(file,rng,sea,now).Data;
                Assert(copy.LegacyStage==stage && copy.Unlocked(WaterScene.Stream) &&
                    copy.Unlocked(WaterScene.River)==(stage>=2) && copy.Unlocked(WaterScene.Sea)==(stage==3),"preserve existing maps");
            }
            var legacy=new {Start=now,Due=now+3600000,Stock=new[]{0,5,0,0,0,0},
                Count=new[]{2}.Concat(new int[33]).ToArray(),Best=new[]{480}.Concat(new int[33]).ToArray(),Coins=103,Bait=1,Wishes=1};
            File.WriteAllText(file,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(legacy));
            var game=new FishingGame(file,rng,sea,now);
            var d=game.Data;
            Assert(game.Error==null && d.Total==2 && d.Best[0]==480 && d.Count.Length==48 &&
                game.Water.Scene==WaterScene.Lake && d.Coins==103 && d.Due==legacy.Due && d.Stock[1]==5 &&
                d.Wishes==1 && !d.Unlocked(WaterScene.Stream),"legacy 34 and locked startup");
            game.Advance(d.Due+FishingGame.Window);
            Assert(d.Total==2 && !d.Unlocked(WaterScene.Stream),"escapes do not count");
            // A migrated save below the old threshold cannot unlock on a later restart.
            d.Count[0]=6;
            game.Notifications();
            game=new FishingGame(file,rng,sea,now);
            d=game.Data;
            Assert(d.LegacyStage==0 && !d.Unlocked(WaterScene.Stream),"restart cannot grant legacy access");
            foreach(var target in new[]{
                new {Scene=WaterScene.Stream,Total=10,Species=6,Stream=0,River=0},
                new {Scene=WaterScene.River,Total=25,Species=12,Stream=8,River=0},
                new {Scene=WaterScene.Sea,Total=50,Species=20,Stream=12,River=12}})
            {
                var map=target.Scene==WaterScene.Stream ? WaterScene.Lake :
                    target.Scene==WaterScene.River ? WaterScene.Stream : WaterScene.River;
                Array.Clear(d.Count,0,d.Count.Length);
                d.Count[0]=target.Total-target.Species+1;
                for(int i=1;i<target.Species;i++) d.Count[i]=1;
                d.StreamCatches=target.Stream; d.RiverCatches=target.River;
                Assert(d.Unlocked(target.Scene),"exact threshold "+target.Scene);
                d.Count[1]--; d.Count[0]++;
                Assert(!d.Unlocked(target.Scene),"species required");
                d.Count[1]++; d.Count[0]-=2;
                Assert(!d.Unlocked(target.Scene),"total required");
                d.Count[0]++;
                if(target.Stream>0)
                {
                    d.StreamCatches--;
                    Assert(!d.Unlocked(target.Scene),"stream required");
                    d.StreamCatches++;
                }
                if(target.River>0)
                {
                    d.RiverCatches--;
                    Assert(!d.Unlocked(target.Scene),"wide river required");
                    d.RiverCatches++;
                }
                d.Count[0]--;
                if(map==WaterScene.Stream) d.StreamCatches--;
                if(map==WaterScene.River) d.RiverCatches--;
                long due=d.Due;
                int bait=d.Stock[1];
                game.Water=lake.In(map);
                Assert(game.Water.Scene==map && d.Due==due && d.Stock[1]==bait && !d.Unlocked(target.Scene),"change without recast");
                game.Advance(due);
                game.Water=sea;
                Assert(d.Hook.Scene==map && game.Water.Scene==map && d.Hook.Species.LivesIn(map),"lock during bite");
                Assert(game.Lift(due+1) && !game.Lift(due+2) && game.Sell(d.Last),"one catch, one sale");
                Assert(d.Unlocked(target.Scene),"land to unlock");
            }
            game=new FishingGame(file,rng,sea,game.Data.Start);
            d=game.Data;
            Assert(game.Water.Scene==WaterScene.Sea && d.Unlocked(WaterScene.Sea) && d.Bag.Count==0 &&
                d.Total==50 && d.StreamCatches==12 && d.RiverCatches==12,"permanent unlock after selling and reload");
            using(var panel=new FishDialog(game,delegate{}))
            {
                Assert(panel.VisibleSpecies().SequenceEqual(Enumerable.Range(40,6)),"sea silhouettes only");
                game.Advance(d.Due);
                game.Water=lake;
                Assert(game.Water.Scene==WaterScene.Sea && d.Hook.Id>=40 && game.Lift(d.Due+1),"sea bite stays in sea");
                long start=d.Start;
                game.Wish(start+1);game.Wish(start+2);game.Wish(start+3);
                game.Advance(d.Due);
                Assert(d.Hook.Id==47 && !panel.VisibleSpecies().Contains(47),"sea mythic remains hidden");
                var copy=new FishingGame(file,rng,lake,d.Due+1);
                Assert(copy.Water.Scene==WaterScene.Sea && copy.Data.Hook.Id==47 && copy.Lift(d.Due+1),"resume marine hook");
                Assert(copy.Data.Last.DisplayPlace.Contains(SceneOptions.WaterNames[(int)WaterScene.Sea]),"catch map");
                Shot(copy,1,"sea-guide",d.Due+2);
                Shot(copy,2,"sea-bag",d.Due+2);
            }
        }
        finally
        {
            foreach(string suffix in new[]{"",".bak",".next"}) if(File.Exists(file+suffix))File.Delete(file+suffix);
        }
        Console.WriteLine("PASS: {0} habitat rolls, unlocks, legacy 34, sales, reload, preview and sea mythic",rolls);
    }

    // One city per run, no paid bait, no wishes, every bite landed. Move
    // through the newly unlocked waters and sell each catch immediately.
    internal static int Balance()
    {
        const int runs=60;
        foreach(int lat in new[]{12,30,55})
        {
            var stream=new int[runs]; var river=new int[runs]; var sea=new int[runs];
            var gear=new int[runs]; var hours=new double[runs];
            for(int i=0;i<runs;i++)
            {
                var start=new DateTimeOffset(2026,1+i%12,1,i%24,0,0,TimeSpan.Zero);
                var city=new WeatherCity{name="sample",latitude=lat,longitude=92+i};
                var game=new FishingGame(null,new Random(17+i+lat*100),
                    FishingWater.At(city,start,SeasonChoice.Auto,null),start.ToUnixTimeMilliseconds());
                var data=game.Data;
                while(data.Total<300 && !data.Unlocked(WaterScene.Sea))
                {
                    var map=stream[i]==0 ? WaterScene.Lake :
                        data.StreamCatches<12 ? WaterScene.Stream :
                        river[i]==0 ? WaterScene.Lake :
                        data.RiverCatches<12 ? WaterScene.River : (WaterScene)(data.Total%3);
                    var at=DateTimeOffset.FromUnixTimeMilliseconds(data.Due);
                    var code=new[]{0,2,3,63,2,0,45}[(i+data.Total/4)%7];
                    game.Water=FishingWater.At(city,at,SeasonChoice.Auto,new WeatherReading{weather_code=code},map);
                    Assert(game.Water.Scene==map && game.Lift(data.Due+1) && game.Sell(data.Last),"progression cast");
                    if(gear[i]==0 && data.Coins>=Fish.Prices.Take(Tackle.Slots).Sum()) gear[i]=data.Total;
                    if(stream[i]==0 && data.Unlocked(WaterScene.Stream)) stream[i]=data.Total;
                    if(river[i]==0 && data.Unlocked(WaterScene.River)) river[i]=data.Total;
                }
                Assert(data.Unlocked(WaterScene.Sea) && stream[i]>=10 && river[i]>=25 && data.Total>=50,"reachable sea lat="+lat+" seed="+i+" total="+data.Total+" species="+data.Species+" stream="+stream[i]+"/"+data.StreamCatches+" river="+river[i]+"/"+data.RiverCatches);
                sea[i]=data.Total;
                hours[i]=(data.Start-start.ToUnixTimeMilliseconds())/3600000.0;
            }
            Array.Sort(gear); Array.Sort(stream); Array.Sort(river); Array.Sort(sea); Array.Sort(hours);
            Console.WriteLine("lat={0} runs={1} median catches stream={2} river={3} sea={4} gear={5} sea_p90={6} medianHours={7:F1}",
                lat,runs,stream[runs/2],river[runs/2],sea[runs/2],gear[runs/2],sea[runs*9/10-1],hours[runs/2]);
        }
        Economy(0,1,0);
        Economy(30,4,15);
        Economy(68,6,30);
        return 0;
    }

    // These are scenarios, not telemetry. Keep player choices on a separate
    // random stream so a change to the catch algorithm cannot change the policy.
    static void Economy(int missed,int batch,int change)
    {
        const int runs=90;
        var gear=new int[runs]; var hours=new double[runs]; var balance=new int[runs];
        var sea=new int[runs]; var spending=new int[runs];
        for(int i=0;i<runs;i++)
        {
            var start=new DateTimeOffset(2026,1+i%12,1,i%24,0,0,TimeSpan.Zero);
            var city=new WeatherCity{name="sample",latitude=new[]{12,30,55}[i%3],longitude=92+i};
            var choices=new Random(700+i);
            var game=new FishingGame(null,new Random(100+i),FishingWater.At(city,start,SeasonChoice.Auto,null),
                start.ToUnixTimeMilliseconds());
            var d=game.Data;
            int revenue=0;
            while(d.Total<100 && d.Escaped<1000)
            {
                var map=d.Unlocked(WaterScene.Sea) ? WaterScene.Sea :
                    !d.Unlocked(WaterScene.Stream) ? WaterScene.Lake :
                    d.StreamCatches<12 ? WaterScene.Stream :
                    !d.Unlocked(WaterScene.River) ? WaterScene.Lake :
                    d.RiverCatches<12 ? WaterScene.River : (WaterScene)(d.Total%3);
                long now=d.Start;
                var code=new[]{0,2,3,63,2,0,45}[(i+(d.Total+d.Escaped)/4)%7];
                game.Water=FishingWater.At(city,DateTimeOffset.FromUnixTimeMilliseconds(now),SeasonChoice.Auto,
                    new WeatherReading{weather_code=code},map);
                if(change>0 && (d.Bait==0 || choices.Next(100)<change))
                {
                    int id=choices.Next(1,Fish.Baits.Length);
                    if(d.Stock[id]==0 && game.Buy(id,false,now)) spending[i]+=Fish.Costs[id];
                    if(d.Stock[id]>0) Assert(game.Equip(id,now+60000),"paid recast");
                }
                now=d.Due;
                game.Water=FishingWater.At(city,DateTimeOffset.FromUnixTimeMilliseconds(now),SeasonChoice.Auto,
                    new WeatherReading{weather_code=code},map);
                if(choices.Next(100)<missed)
                {
                    game.Advance(now+FishingGame.Window);
                    Assert(d.Hook==null && d.Bait==0,"missed bite returns to dough");
                    continue;
                }
                now+=choices.Next(1,300000);
                Assert(game.Lift(now),"economic simulation landing");
                if(d.Bag.Count>=batch || d.Total==100)
                    foreach(var fish in d.Bag.ToArray())
                    {
                        revenue+=fish.Value;
                        Assert(game.Sell(fish),"batch sale");
                    }
                for(int j=0;j<Fish.Prices.Length;j++) game.Buy(j,true,now);
                if(gear[i]==0 && (d.Tools&31)==31)
                {
                    gear[i]=d.Total;
                    hours[i]=(now-start.ToUnixTimeMilliseconds())/3600000.0;
                }
                if(sea[i]==0 && d.Unlocked(WaterScene.Sea)) sea[i]=d.Total;
            }
            Assert(d.Total==100 && gear[i]>0 && d.Coins==80+revenue-Fish.Prices.Where((cost,id)=>(d.Tools&(1<<id))!=0).Sum()-spending[i] &&
                d.Stock.All(n=>n>=0),"100 catches and balanced ledger");
            balance[i]=d.Coins;
        }
        Array.Sort(gear); Array.Sort(hours); Array.Sort(balance); Array.Sort(spending);
        Console.WriteLine("Economy runs={0} missed={1}% batch={2} change={3}% median gearCatch={4} gearHours={5:F1} gearP90={6} baitCost100={7} coins100={8} coinsP10={9} seaReached={10}",
            runs,missed,batch,change,gear[runs/2],hours[runs/2],gear[runs*9/10-1],spending[runs/2],
            balance[runs/2],balance[runs/10-1],sea.Count(n=>n>0));
    }

    static void GearChanges()
    {
        long now=FishingGame.Now;
        var water=Water(28,113,7,4,0);
        string file=Path.GetFullPath("dist/diagnostics/"+Guid.NewGuid().ToString("N")+".json");
        Func<FishingGame> load=()=>new FishingGame(file,new Random(13),water,now);
        try
        {
            var legacy=new { Tools=3,Coins=280,Start=now,Due=now+3600000,Stock=new[]{0,4,0,0,0,0},
                Count=new int[48],Best=new int[48],Bait=1,Wishes=1 };
            File.WriteAllText(file,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(legacy));
            var game=load();
            var d=game.Data;
            Assert(d.EquippedTools==3 && d.ReelOnCast==true && !game.ToggleGear(-1,now) &&
                !game.ToggleGear(2,now) && !game.ToggleGear(3,now),"legacy loadout and ownership");
            Assert(game.Buy(2,true,now) && d.EquippedTools==7 && d.Coins==0,"purchase equips");
            for(int i=0;i<3;i++) Assert(game.ToggleGear(i,now+1),"put away gear");
            game=load(); d=game.Data;
            Assert(d.Tools==7 && d.EquippedTools==0 && d.Coins==0 && d.ReelOnCast==true && d.Bait==1 &&
                d.Wishes==1 && d.Stock[1]==4 && d.Start==legacy.Start && d.Due==legacy.Due,"stored gear reload keeps cast");
            d.Coins=1000;
            Assert(!game.Buy(0,true,now+2) && d.Coins==1000,"no duplicate purchase");
            Assert(game.Lift(d.Due+1) && d.ReelOnCast==false && d.Stock[1]==3,"next cast without reel");
            long due=d.Due;
            Assert(game.ToggleGear(1,d.Start+1) && d.ReelOnCast==false && d.Due==due,"late reel no retroactive bonus");
            game.Advance(due);
            var hook=d.Hook;
            Assert(hook!=null && game.ToggleGear(0,due+10) && game.ToggleGear(2,due+20) && d.Hook==hook &&
                d.Due==due && d.Coins==1000 && d.EquippedTools==7,"gear switch never rerolls");
            Assert(game.Lift(due+30) && d.ReelOnCast==true && d.Stock[1]==2,"next cast with reel");
            game.Toggle(due+40);
            Assert(!game.ToggleGear(0,due+50) && load().Data.EquippedTools==7,"disabled guard");
            game.Toggle(due+60);
            d.Coins=Fish.Prices.Skip(3).Sum();
            long start=d.Start,deadline=d.Due;
            for(int id=3;id<Fish.Prices.Length;id++)
            {
                int mask=Tackle.Mask(id%Tackle.Slots);
                int unchanged=d.EquippedTools&~mask;
                Assert(game.Buy(id,true,start+100) && !game.Buy(id,true,start+100) &&
                    d.EquippedTools==(unchanged|(1<<id)),"exclusive slot "+id);
            }
            Assert(d.Coins==0 && d.Due==deadline && d.CastScale==.81 && d.Stock[1]==2,"swaps preserve cast");
            game=load(); d=game.Data;
            Assert(d.Tools==32767 && d.EquippedTools==(31<<10),"all models saved");
            for(int slot=0;slot<5;slot++)
                Assert(game.ToggleGear(slot,start+101) && Tackle.Model(d.EquippedTools,slot)==1,"wear first set");
            water.Band=3;
            game.Advance(deadline);
            Assert(d.Hook.BonusPercent==8 && game.ToggleGear(14,deadline+1) && game.ToggleGear(11,deadline+1) &&
                game.Lift(deadline+2) && d.Last.BonusPercent==8 && d.CastScale==.68,"locked price and night reel");
            game=load(); d=game.Data;
            var sold=d.Bag.Last();
            Assert(sold.BonusPercent==8 && sold.Value>sold.Species.Value(sold.Grams) && game.Sell(sold) &&
                d.Coins==sold.Value && d.CastScale==.68,"bonus after reload");
            Assert(Tackle.SaleBonus(1<<9,1999)==0 && Tackle.SaleBonus(1<<9,2000)==15 &&
                Tackle.SaleBonus(1<<14,999)==20 && Tackle.SaleBonus(1<<14,1000)==0,"box boundaries");
            var fish=Fish.All.First(f=>f.Max>4000 && !f.Secret && f.LivesIn(water.Scene) && water.Weight(f,0,0)>0);
            water.Weather=5;
            Assert(water.Mass(fish,.5,1<<8)>water.Mass(fish,.5,1<<13) &&
                water.Mass(fish,.5,1<<13)>water.Mass(fish,.5,1<<3) &&
                water.Mass(fish,1,1<<8)==fish.Max,"rest bonuses and cap");
            water.Band=0;
            Assert(water.ReelScale(1<<6)==.75 && water.ReelScale(1<<11)==1,"dawn reel");
            d.Count[fish.Id]=0;
            water.Season=fish.Seasons[0]-'0';
            Assert(water.Weight(fish,fish.Bait,1<<10)>water.Weight(fish,fish.Bait,0) &&
                water.Weight(fish,0,1<<12)>water.Weight(fish,0,0) &&
                water.Weights(0,1<<7,d)[fish.Id]>water.Weights(0,0,d)[fish.Id],"rod and probes");
            Console.WriteLine("PASS: 15 models, five independent slots, catch value, reels and weight limits");
            Console.WriteLine("PASS: legacy equipment, storage, free reuse, timer, wishes, bait and locked bite");
        }
        finally { File.Delete(file); File.Delete(file+".bak"); }
    }

    static void FloatShop()
    {
        string file=Path.GetFullPath("dist/diagnostics/"+Guid.NewGuid().ToString("N")+".json");
        var w=Water(28,113,7,4,0);
        long now=FishingGame.Now;
        Func<FishingGame> load=()=>new FishingGame(file,new Random(14),w,now);
        try
        {
            var game=load();
            var d=game.Data;
            Assert(d.FloatIndex==0 && !game.SelectFloat(-1,true) && !game.SelectFloat(4,true) &&
                !game.SelectFloat(1,true) && d.Coins==80,"default and insufficient funds");
            d.Coins=5100;
            var due=d.Due;
            var stock=(int[])d.Stock.Clone();
            game.Wish(now+1000);
            for(int i=1;i<FloatStyle.All.Length;i++)
                Assert(!game.SelectFloat(i,false) && game.SelectFloat(i,true) && game.SelectFloat(i,true) &&
                    d.FloatIndex==i && d.OwnsFloat(i),"confirmed once");
            game=load(); d=game.Data;
            Assert(d.Coins==0 && d.FloatIndex==3 && d.Tools==0 && d.Due==due && d.Wishes==1 &&
                d.Stock.SequenceEqual(stock),"cosmetic reload preserves cast");
            game.Advance(due);
            var hook=d.Hook;
            Assert(hook!=null && game.SelectFloat(0,false) && game.SelectFloat(2,false) &&
                d.Hook==hook && d.Due==due && d.Coins==0,"free switch during bite");
            game.Toggle(due+1);
            Assert(!game.SelectFloat(0,false),"no purchases when disabled");
            Console.WriteLine("PASS: float purchase, persistence, free switch and active bite");
        }
        finally { File.Delete(file); File.Delete(file+".bak"); }
    }

    static void DiscoveryBonus()
    {
        var d=new FishingSave {LegacyStage=0};
        var water=Water(55,0,7,4,0);
        var original=water.Weights(0,7,null);
        d.Count[0]=9;
        Assert(!d.NeedsSpecies && original.SequenceEqual(water.Weights(0,7,d)),"no early discovery boost");
        d.Count[0]++;
        var raised=water.Weights(0,7,d);
        Assert(d.NeedsSpecies && Math.Abs(raised.Sum()-original.Sum())<1e-8 &&
            Math.Abs(raised[1]/raised[0]-2*original[1]/original[0])<1e-8,"ordinary species relative weight");
        Assert(Fish.All.All(f=> (!f.Secret && original[f.Id]!=0) || raised[f.Id]==original[f.Id]),
            "preserve secrets, mythology and excluded habitats");
        for(int i=1;i<=5;i++) d.Count[i]=1;
        Assert(d.Unlocked(WaterScene.Stream) && !d.NeedsSpecies,"stop bonus after unlock");
        d.Count[0]=20;
        Assert(!d.NeedsSpecies,"per-water requirement still outstanding");
        d.StreamCatches=8;
        Assert(d.NeedsSpecies,"wide river species requirement");
        Console.WriteLine("PASS: discovery boost only for eligible ordinary species at a milestone");
    }

    static void SaveRecovery()
    {
        var dir=Path.GetFullPath("dist/diagnostics/"+Guid.NewGuid().ToString("N"));
        var path=Path.Combine(dir,"fishing.json");
        long now=FishingGame.Now;
        Func<FishingGame> load=()=>new FishingGame(path,new Random(9),Water(30,117,8,7,0),now);
        try
        {
            var game=load();
            Assert(File.Exists(path+".bak"),"first cast has a backup");
            game.Buy(1,false,now);
            game.Equip(1,now+1000);
            game.Notifications();
            string good=File.ReadAllText(path+".bak");
            using(var lease=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None))
                Assert(!load().Active,"inaccessible save never rolled back");
            File.WriteAllText(path,"{}");
            var recovered=load();
            Assert(recovered.Data.Message=="log.restored" && recovered.Data.Stock[1]==4 &&
                recovered.Data.Due==game.Data.Due && recovered.Data.Coins==game.Data.Coins &&
                File.ReadAllText(path+".bak")==good && Directory.GetFiles(dir,"*.damaged-*").Length==1,"preserve valid backup and quarantine corrupt save");
            File.Delete(path);
            Assert(load().Data.Stock[1]==4 && File.Exists(path),"missing main file");
            File.WriteAllText(path,"{");
            File.WriteAllText(path+".bak","null");
            var broken=load();
            broken.Toggle(now);
            broken.Advance(now+50000);
            Assert(!broken.Active && broken.Error!=null && !broken.Buy(1,false,now) &&
                File.ReadAllText(path)=="{" && File.ReadAllText(path+".bak")=="null","unreadable files untouched");
            File.WriteAllText(path+".next",good);
            Assert(load().Data.Stock[1]==4 && load().Active && File.ReadAllText(path+".next")==good,
                "interrupted write recovery");
            Console.WriteLine("PASS: initial backup, missing, corrupt and interrupted saves");
        }
        finally
        {
            if(Directory.Exists(dir))
            {
                foreach(var file in Directory.GetFiles(dir)) File.Delete(file);
                Directory.Delete(dir);
            }
        }
    }

    static void ManualCasting()
    {
        string dir=Path.Combine(Path.GetTempPath(),"FSF-Cast-"+Guid.NewGuid().ToString("N"));
        string file=Path.Combine(dir,"fishing.json");
        var lake=Water(28,113,7,4,0);
        long now=FishingGame.Now;
        Func<FishingGame> load=()=>new FishingGame(file,new Random(37),lake,now);
        try
        {
            var game=load();
            var d=game.Data;
            long due=d.Due;
            Assert(!d.ManualCast && game.CastNumber==1 && due>now,"default automatic cast");
            Assert(d.CastAnimation,"cast animation on by default");
            game.ToggleCastAnimation();
            Assert(!d.CastAnimation && !d.ManualCast && d.CatchAnimation && d.Due==due,"animation only");
            game.ToggleCast(now+1000);
            Assert(d.ManualCast && d.Due==due && !game.CastNow(now+2000),"manual preserves line");
            Assert(game.Buy(1,false,now+2100) && game.Equip(1,now+2200) && game.Ready &&
                d.Due==0 && d.Stock[1]==5 && game.CastNumber==1,"prepare bait without paying");
            now+=86400000;
            game.Advance(now);
            Assert(d.Hook==null && d.Escaped==0 && !game.Wish(now) && !game.Lift(now),"idle has no events");
            game.Toggle(now); game.Toggle(now+1);
            game=load(); d=game.Data;
            Assert(!d.CastAnimation && d.CatchAnimation,"cast animation persists independently");
            Assert(game.Ready && game.CastNumber==0 && d.Stock[1]==5,"idle persists through pause and reload");
            Assert(game.CastNow(now) && !game.CastNow(now) && d.Stock[1]==4 && game.CastNumber==1,"exactly one debit");
            due=d.Due;
            game=load(); d=game.Data;
            Assert(d.Due==due && game.CastNumber==0 && !game.Ready && d.Stock[1]==4,"no replay on reload");
            game.Advance(due);
            Assert(!game.Retrieve(due) && !game.CastNow(due) && !game.Equip(0,due),"bite protected");
            Assert(game.Lift(due+1) && game.Ready && d.Bag.Count==1 && d.Stock[1]==4 && d.Bait==1,"land then wait");
            now=due+2;
            Assert(game.CastNow(now) && d.Stock[1]==3 && game.Retrieve(now+1) && game.Ready &&
                d.Stock[1]==3 && !game.Retrieve(now+2),"retrieve without refund");
            Assert(game.CastNow(now+3),"second manual line");
            now=d.Due+FishingGame.Window;
            game.Advance(now);
            Assert(d.Escaped==1 && d.Bait==0 && game.Ready && d.Hook==null && d.Stock[1]==2,"manual escape to idle");
            Assert(game.Equip(1,now+1),"select after escape");
            game.ToggleCast(now+2);
            due=d.Due;
            Assert(!d.ManualCast && due>now && d.Stock[1]==1 && !game.Retrieve(now+3),"auto resumes once");
            game.ToggleCast(now+4);
            Assert(game.Lift(due+1) && game.Ready && game.CastNow(due+2) && d.Stock[1]==0,"use last portion");
            Assert(game.Lift(d.Due+1) && d.Bait==0 && game.Ready,"fallback with no stock");
            Console.WriteLine("PASS: manual cast, idle, no replay, stock, retrieve, bite, escape, resume");
        }
        finally
        {
            if(Directory.Exists(dir))
            {
                foreach(var path in Directory.GetFiles(dir)) File.Delete(path);
                Directory.Delete(dir);
            }
        }
    }

    static void Earthworms()
    {
        const int bait=Fish.Earthworm;
        var water=Water(28,113,7,4,0);
        foreach(WaterScene map in Enum.GetValues(typeof(WaterScene)))
        {
            var w=water.In(map);
            foreach(int gear in new[]{0,7,31<<10})
            {
                var a=new Random(782); var b=new Random(782);
                for(int i=0;i<1000;i++)
                {
                    long normal=w.Wait(a,gear), shortened=w.Wait(b,gear,bait);
                    Assert(shortened>=600000 && shortened==normal-(normal-600000)/20,"gentle universal wait");
                }
                Assert(w.Weights(bait,gear,null).SequenceEqual(w.Weights(-1,gear,null)),"no bait affinity "+map);
            }
        }
        long now=FishingGame.Now;
        string file=Path.GetFullPath("dist/diagnostics/"+Guid.NewGuid().ToString("N")+".json");
        try
        {
            var old=new {Tools=Tackle.Mask(Tackle.Box),StoredTools=(1<<4)|(1<<14),Coins=10,
                Start=now,Due=now+3600000,Stock=new[]{0,4,3,2,1,0},Bait=5,Count=new int[48],Best=new int[48],
                Bag=new[]{new Landing{Id=1,Grams=2200,At=now,BonusPercent=15}},
                Hook=new Landing{Id=2,Grams=650,At=now+3600000,BonusPercent=20}};
            File.WriteAllText(file,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(old));
            Func<FishingGame> load=()=>new FishingGame(file,new Random(13),water,now);
            var game=load(); var d=game.Data;
            Assert(game.Active && !d.AutoLift && d.Tools==old.Tools && d.EquippedTools==(1<<9) && d.Due==old.Due &&
                d.Stock.SequenceEqual(old.Stock.Concat(new[]{0})) && d.Bait==5 &&
                d.Bag.Single().BonusPercent==15 && d.Hook.BonusPercent==20,"old boxes and six bait slots");
            now=old.Due+1;
            Assert(game.Lift(now) && game.Buy(bait,false,now) && d.Stock[bait]==5 && d.Coins==0,"worm purchase");
            for(int i=4;i>=0;i--)
            {
                Assert(game.Equip(bait,++now) && d.Stock[bait]==i && d.Start==now,"worm recast");
                if(i!=0) Assert(game.Equip(0,++now),"return to dough");
            }
            var copy=load();
            Assert(copy.Data.Bait==bait && copy.Data.Stock[bait]==0 && copy.Data.Due==d.Due &&
                copy.Lift(d.Due+1) && copy.Data.Last.Place.EndsWith(Fish.Baits[bait]) && copy.Data.Bait==0,
                "last worm survives reload then switches to dough");
        }
        finally { File.Delete(file); File.Delete(file+".bak"); }
        Console.WriteLine("PASS: universal bait, 12000 paired waits, old inventory, boxes and locked prices");
    }

    sealed class LiftRoll : Random
    {
        internal int Rolls;
        public override int Next(int maxValue)
        {
            Assert(maxValue==2,"two equally likely auto-reel outcomes");
            return Rolls++%2;
        }
    }

    static void AutomaticLift()
    {
        var lake=Water(28,113,7,4,0);
        long now=FishingGame.Now;
        string file=Path.GetFullPath("dist/diagnostics/"+Guid.NewGuid().ToString("N")+".json");
        var dice=new LiftRoll();
        Func<FishingGame> load=()=>new FishingGame(file,dice,lake,now);
        try
        {
            var game=load();
            var d=game.Data;
            Assert(!d.AutoLift && game.Buy(1,false,now) && game.Equip(1,now),"manual lift default and paid line");
            long due=d.Due;
            game.ToggleAutoLift(now+1);
            game=load(); d=game.Data;
            Assert(d.AutoLift && d.Due==due && d.Stock[1]==4 && dice.Rolls==0,"persist without recasting");
            int alerts=0;
            game.Bite+=delegate {alerts++;};
            game.Advance(due);
            game.Advance(due);
            Assert(!game.Lift(due+1) && dice.Rolls==1 && d.Total==1 && d.Last==d.Bag.Single() &&
                d.Best[d.Last.Id]==d.Last.Grams && d.Escaped==0 && d.Stock[1]==3 && d.Hook==null &&
                d.Due>due && game.CastNumber==1 && alerts==0,"one silent landing and one paid recast");
            now=d.Due;
            game.Advance(now);
            Assert(dice.Rolls==2 && d.Escaped==1 && d.Total==1 && d.Stock[1]==3 && d.Bait==0 &&
                game.CastNumber==2 && d.Due>now && d.Status==Ui.S("log.autoMiss") && alerts==0,
                "miss once and recast dough");
            game.ToggleCast(now+1);
            game.ToggleAutoLift(now+2);
            now=d.Due;
            game.Advance(now);
            var hook=d.Hook;
            Assert(hook!=null && alerts==1 && dice.Rolls==2,"manual alerts restored");
            game.ToggleAutoLift(now+FishingGame.Window-1);
            Assert(game.Ready && d.Last==hook && d.Total==2 && dice.Rolls==3,"take over unexpired bite");
            game=load(); d=game.Data;
            game.Advance(now+FishingGame.Window);
            Assert(game.Ready && d.AutoLift && d.Total==2 && dice.Rolls==3,"no duplicate on reload");
            game.CastNow(now+FishingGame.Window);
            now=d.Due+FishingGame.Window;
            game.Advance(now);
            Assert(game.Ready && d.Escaped==2 && dice.Rolls==3,"no expired offline catch");
            game.CastNow(now+1);
            d.Wishes=3;
            now=d.Due; game.Advance(now);
            Assert(game.Ready && d.Escaped==3 && d.Count[Fish.Starwake]==0 && dice.Rolls==4,"mythic can escape");
            game.CastNow(now+1);
            d.Wishes=3;
            now=d.Due; game.Advance(now);
            Assert(game.Ready && d.Last.Id==Fish.Starwake && dice.Rolls==5 && d.Total==3,"auto mythic counts");
            game.ToggleAutoLift(now);
            Assert(!load().Data.AutoLift,"manual lift persists");
            game.CastNow(now+1);
            Assert(game.Lift(d.Due) && dice.Rolls==5 && d.Total==4,"manual lift never rolls");
        }
        finally { File.Delete(file); File.Delete(file+".bak"); }

        var sample=new FishingGame(null,new Random(808),lake,now);
        sample.ToggleAutoLift(now);
        for(int i=0;i<10000;i++) sample.Advance(sample.Data.Due);
        int landed=sample.Data.Bag.Count;
        Assert(landed+sample.Data.Escaped==10000 && Math.Abs(landed-5000)<250,"balanced auto-reel sample");
        Console.WriteLine("PASS: auto-reel {0}/10000, no retries, manual and automatic casts, paid bait and reload",landed);
    }

    static void BatchSales()
    {
        var lake=Water(28,113,7,4,0);
        long now=FishingGame.Now;
        string file=Path.GetFullPath("dist/diagnostics/"+Guid.NewGuid().ToString("N")+".json");
        Func<FishingGame> load=()=>new FishingGame(file,new Random(19),lake,now);
        try
        {
            var game=load();
            for(int i=0;i<8;i++) Assert(game.Lift(game.Data.Due),"sale fixture");
            var d=game.Data;
            var first=d.Bag[0];
            first.BonusPercent=20;
            var twin=new Landing{Id=first.Id,At=first.At,Grams=first.Grams,BonusPercent=20};
            d.Bag.Insert(1,twin);
            var last=d.Last;
            int coins=d.Coins, revision=game.Revision;
            var remaining=d.Bag.Skip(1).Take(d.Bag.Count-2).ToArray();
            Assert(!game.SellMany(null) && !game.SellMany(new Landing[0]) &&
                !game.SellMany(new[]{first,null}) && !game.SellMany(new[]{first,new Landing()}) &&
                d.Bag.Count==9 && d.Coins==coins && game.Revision==revision,"reject invalid selection without partial sale");
            d.Coins=int.MaxValue;
            Assert(!game.SellMany(d.Bag) && d.Bag.Count==9 && game.Revision==revision,"balance overflow");
            d.Coins=coins;
            Assert(game.SellMany(new[]{first,last,first}) && d.Bag.SequenceEqual(remaining) &&
                d.Coins==coins+first.Value+last.Value && game.Revision==revision+1,"one save, one payment per selected catch");
            Assert(!game.SellMany(new[]{twin,last}) && d.Bag.SequenceEqual(remaining) &&
                game.Revision==revision+1,"stale selection rejected as a unit");
            var copy=load();
            int balance=d.Coins+remaining.Sum(c=>c.Value);
            Assert(copy.Data.Bag.Count==remaining.Length && copy.Data.Coins==d.Coins && copy.SellMany(copy.Data.Bag),"sell all after restart");
            var after=load().Data;
            Assert(after.Bag.Count==0 && after.Coins==balance && after.Last.At==last.At &&
                after.Count.SequenceEqual(d.Count) && after.Best.SequenceEqual(d.Best) && after.Stock.SequenceEqual(d.Stock) &&
                after.Start==d.Start && after.Due==d.Due,"bulk sale preserves records, stock and cast on disk");
        }
        finally { File.Delete(file); File.Delete(file+".bak"); }
        Console.WriteLine("PASS: batch sales, duplicates, stale selections, bonus prices, full sale and reload");
    }

    internal static void Run()
    {
        BatchSales();
        AutomaticLift();
        Earthworms();
        ManualCasting();
        SaveRecovery();
        GearChanges();
        ShareCards();
        FloatShop();
        DiscoveryBonus();
        Languages();
        Wishes(); Waters(); Film();
        Assert(Fish.All.Length==48 && Fish.All.Select((f,i)=>f.Id==i && f.Min>0 && f.Max>f.Min).All(x=>x),"species data");
        var water=Water(28,113,7,4,0);
        var random=new Random(128);
        double total=0,min=600,max=0;
        foreach(int h in new[]{6,12,18,22})
        foreach(int weather in new[]{0,2,3,45,63,95,73})
        foreach(int tools in new[]{0,7,1<<6,1<<11})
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
        Console.WriteLine("560000 waits (minutes) avg={0:F2} min={1:F2} max={2:F2}",total/560000,min,max);
        var carp=Fish.All[1];var grass=Fish.All[2];
        double baseWeight=water.Weight(grass,0,0);
        Assert(water.Weight(carp,1,0)>water.Weight(carp,0,0),"preferred food");
        Assert(Water(28,113,7,7,0).Weight(grass,0,0)>baseWeight,"season");
        Assert(Water(28,113,22,4,0).Weight(grass,0,0)<baseWeight,"hour");
        Assert(Water(28,113,7,4,63).Weight(grass,0,0)<baseWeight,"weather");
        Assert(Water(28,114,7,4,0).Weight(grass,0,0)!=baseWeight,"site");
        Assert(Water(-41,114,7,4,0).Season==3 && Water(47,114,7,4,0).Weight(Fish.All[17],1,0)==0,"south / polar habitat");
        var found=new bool[Fish.All.Length];
        for(int n=0;n<12000;n++)found[water.Pick(random,n%Fish.Baits.Length,7).Id]=true;
        Assert(Fish.All.All(f=>found[f.Id]==(f.LivesIn(WaterScene.Lake) && !f.IsMythic)),"ordinary rolls exclude mythic");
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
                Assert(pose.RodEnd.Y>pose.Foot.Y+16 && pose.RodEnd.Y<804 && pose.Foot.X>1000 && pose.Foot.X<Motion.Tip.X-45,"line endpoints");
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
        var star=new Motion(71){Enabled=false,Fishing=false,WishSeed=284};
        gpu.Draw(sky,star,6,6);
        using(var before=gpu.Snapshot())
        {
            star.WishAge=1.24;
            gpu.Draw(sky,star,6,6);
            using(var during=gpu.Snapshot())
            {
                int changed=0;
                for(int y=0;y<240;y++)
                for(int x=790;x<1230;x++) if(during.GetPixel(x,y).R>before.GetPixel(x,y).R+24) changed++;
                Assert(changed>60,"GPU wish train on separate layer");
            }
        }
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
