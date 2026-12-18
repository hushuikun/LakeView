using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Web.Script.Serialization;

// Table columns: name, climate, grams (min/max), value, abundance, bait,
// seasons, time bands, weather codes, stable sprite ID, colour, body type,
// eligible scenes and rarity. Stable IDs also index existing saves.
internal enum Rarity { Common, Rare, Mythic }
internal sealed class Fish
{
    internal const int Starwake = 33, Sailfish = 47;
    internal readonly WaterScene[] Scenes;
    readonly Rarity rarity;
    internal bool IsMythic { get { return rarity==Rarity.Mythic; } }
    internal bool LivesIn(WaterScene scene) { return Array.IndexOf(Scenes,scene)>=0; }
    internal string Habitat
    {
        get { return String.Join(" / ",Scenes.Select(s=>Ui.Group("water.names")[(int)s])); }
    }
    internal readonly int Shape;
    internal readonly string Seasons, Hours, Weather, Colour;
    internal string Name { get { return Ui.Group("species")[Id]; } }
    internal readonly int Id, Zone, Min, Max, Price, Base, Bait;
    internal bool Secret { get { return rarity!=Rarity.Common; } }
    internal static readonly Fish[] All=Read();
    static Fish[] Read()
    {
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("fish.txt"))
        using(var reader=new StreamReader(input))
            return reader.ReadToEnd().Trim().Split('\n').Select(row=>new Fish(row.Trim().Split('|'))).ToArray();
    }
    Fish(string[] a)
    {
        Zone=int.Parse(a[1]); Min=int.Parse(a[2]); Max=int.Parse(a[3]);
        Price=int.Parse(a[4]); Base=int.Parse(a[5]); Bait=int.Parse(a[6]);
        Seasons=a[7]; Hours=a[8]; Weather=a[9]; Id=int.Parse(a[10]); Colour=a[11]; Shape=int.Parse(a[12]);
        Scenes=a[13].Split(',').Select(s=>(WaterScene)Enum.Parse(typeof(WaterScene),s)).ToArray();
        rarity=(Rarity)Enum.Parse(typeof(Rarity),a[14]);
    }
    internal static string[] Periods { get { return Ui.Group("periods"); } }
    internal static string[] Baits { get { return Ui.Group("baits"); } }
    internal const int Earthworm=6;
    internal static readonly int[] Costs={0,8,10,15,12,10,10};
    internal static string[] Lures { get { return Ui.Group("lures"); } }
    internal static string[] Tools { get { return Ui.Group("tools"); } }
    internal static string[] Effects { get { return Ui.Group("effects"); } }
    internal static readonly int[] Prices={120,180,280,160,200, 150,240,360,220,310, 260,260,420,260,290};
    internal static string Mass(int grams)
    {
        return grams<1000 ? grams+" g" : (grams/1000.0).ToString("0.00")+" kg";
    }
    internal int Value(int grams)
    {
        return Price+(int)Math.Round(Price*Math.Sqrt(grams/1000.0)*.75);
    }
    internal string Hint
    {
        get
        {
            if(IsMythic) return Habitat+"   ·   "+Ui.S("guide.stars");
            string comma=Ui.Chinese ? "、" : ", ";
            return String.Join("   ·   ",Habitat+(Zone==0 ? "" : " / "+Ui.Group("water.climate")[Zone]),
                String.Join(comma,Seasons.Select(c=>SceneOptions.SeasonNames[c-'0'])),
                String.Join(comma,Hours.Select(c=>Periods[c-'0'])),
                String.Join(comma,Weather.Select(c=>SceneOptions.WeatherNames[c-'0'])), Baits[Bait]);
        }
    }
}

// The low three bits retain their original meaning. Rows hold alternatives,
// columns hold mutually exclusive slots. Zero is the free starter item.
internal static class Tackle
{
    internal const int Rod=0, Reel=1, Probe=2, Rest=3, Box=4, Slots=5, Models=3;
    internal static int Mask(int slot) {return (1 | 1<<Slots | 1<<(2*Slots))<<slot;}
    internal static int Model(int tools,int slot)
    {
        for(int i=Models-1;i>=0;i--) if((tools&(1<<(slot+i*Slots)))!=0) return i+1;
        return 0;
    }
    internal static int SaleBonus(int tools,int grams)
    {
        switch(Model(tools,Box))
        {
            case 1:return 8;
            case 2:return grams>=2000 ? 15 : 0;
            case 3:return grams<1000 ? 20 : 0;
            default:return 0;
        }
    }
}

internal sealed class FishingWater
{
    internal int Zone, Season, Band, Weather, Site;
    internal WaterScene Scene { get; private set; }
    internal string City;
    string clock;
    internal string Label
    {
        get { return City+"  ·  "+SceneOptions.WaterNames[(int)Scene]+"  ·  "+SceneOptions.SeasonLabel(Season)+"  ·  "+
                 clock+"  ·  "+SceneOptions.WeatherNames[Weather]; }
    }
    internal FishingWater In(WaterScene scene)
    {
        var copy=(FishingWater)MemberwiseClone();
        copy.Scene=scene;
        return copy;
    }
    internal Fish MythicFish { get { return Fish.All.Single(f=>f.IsMythic && f.LivesIn(Scene)); } }
    internal Fish Preview(int index)
    {
        var pool=Fish.All.Where(f=>!f.Secret && f.LivesIn(Scene)).ToArray();
        return pool[index%pool.Length];
    }
    internal static FishingWater At(WeatherCity city,DateTimeOffset local,SeasonChoice season,WeatherReading w,WaterScene scene=WaterScene.Lake)
    {
        double latitude=city==null ? 30 : city.latitude, abs=Math.Abs(latitude);
        int month=(local.Month-1+(latitude<0 ? 6 : 0))%12+1;
        int s=season!=SeasonChoice.Auto ? (int)season : month<3||month==12 ? 4 : month<6 ? 1 : month<9 ? 2 : 3;
        int h=local.Hour, band=h<5||h>=20 ? 3 : h<9 ? 0 : h<17 ? 1 : 2;
        int zone=abs<24 ? 3 : abs>=39 ? 2 : 1;
        int weather=w==null ? 2 : w.weather_code>=95 ? 6 : w.Snow ? 7 : w.Rain ? 5 : w.Fog ? 4 :
            w.weather_code==3 ? 3 : w.weather_code==0 ? 1 : 2;
        int site=city==null ? 0 : (int)Math.Round((latitude+90)*100)*397 ^ (int)Math.Round((city.longitude+180)*100);
        string name=city==null ? Ui.S("water.local") : city.name;
        return new FishingWater {Zone=zone,Season=s,Weather=weather,Band=band,Site=site,City=name,
            Scene=scene,clock=local.ToString("HH:mm")};
    }
    internal double Weight(Fish f,int bait,int tools)
    {
        // A game population, not a survey of a real body of water.
        if(!f.LivesIn(Scene) || f.IsMythic) return 0;
        double habitat=f.Zone==0 ? 1 : f.Zone==Zone ? 1.8 : f.Zone+Zone==5 ? 0 : .36;
        if(f.Secret) habitat=.22;
        double locality=.70+(.6/100)*new Random(Site ^ (f.Id+1)*7919).Next(101);
        double season=f.Seasons.IndexOf((char)('0'+Season))>=0 ? 1.65 : .48;
        double hour=f.Hours.IndexOf((char)('0'+Band))>=0 ? 1.9 : .57;
        double weather=f.Weather.IndexOf((char)('0'+Weather))>=0 ? 1.75 : .83;
        double food=f.Bait==bait ? (bait==0 ? 1.3 : 4.4) : 1;
        double equipment=1;
        switch(Tackle.Model(tools,Tackle.Rod))
        {
            case 1:if(f.Max>=4000) equipment*=1.6;break;
            case 2:if(f.Max<4000) equipment*=1.8;break;
            case 3:if(f.Bait==bait) equipment*=1.5;break;
        }
        switch(Tackle.Model(tools,Tackle.Probe))
        {
            case 1:if(f.Secret) equipment*=2;break;
            case 3:if(season>1) equipment*=1.7;break;
        }
        return habitat*locality*f.Base*season*hour*weather*food*equipment;
    }
    internal double[] Weights(int bait,int tools,FishingSave progress)
    {
        var weights=Fish.All.Select(f=>Weight(f,bait,tools)).ToArray();
        if(progress!=null && Tackle.Model(tools,Tackle.Probe)==2)
            foreach(var f in Fish.All)
                if(!f.Secret && progress.Count[f.Id]==0) weights[f.Id]*=1.8;
        if(progress!=null && progress.NeedsSpecies)
        {
            // Redistribute only the ordinary pool. Zero weights stay zero,
            // and the absolute probability of a rare bite stays unchanged.
            double before=0,after=0;
            foreach(var f in Fish.All)
            {
                if(f.Secret) continue;
                before+=weights[f.Id];
                if(progress.Count[f.Id]==0) weights[f.Id]*=2;
                after+=weights[f.Id];
            }
            if(after>before)
                foreach(var f in Fish.All) if(!f.Secret) weights[f.Id]*=before/after;
        }
        return weights;
    }
    internal Fish Pick(Random random,int bait,int tools,FishingSave progress=null)
    {
        var weights=Weights(bait,tools,progress);
        double target=random.NextDouble()*weights.Sum();
        Fish last=null;
        foreach(var f in Fish.All)
        {
            if(weights[f.Id]<=0) continue;
            last=f;
            if((target-=weights[f.Id])<0) return f;
        }
        if(last==null) throw new InvalidDataException("No fish for "+Scene);
        return last;
    }
    internal double ReelScale(int tools)
    {
        switch(Tackle.Model(tools,Tackle.Reel))
        {
            case 1:return .81;
            case 2:return Band==0 || Band==2 ? .75 : 1;
            case 3:return Band==3 ? .68 : 1;
            default:return 1;
        }
    }
    internal int Mass(Fish f,double roll,int tools)
    {
        double extra=0;
        switch(Tackle.Model(tools,Tackle.Rest))
        {
            case 1:extra=.05;break;
            case 2:if(Weather>=5) extra=.15;break;
            case 3:if(Band==3) extra=.12;break;
        }
        var grams=f.Min+(int)Math.Round((f.Max-f.Min)*Math.Pow(roll,2.2));
        return Math.Min(f.Max,(int)Math.Round(grams*(1+extra)));
    }
    internal long Wait(Random random,int tools,int bait=0)
    {
        // Truncated exponential with a 10 minute quiet period and a long tail.
        double scale=Band==0||Band==2 ? 74 : Band==3 ? 91 : 82;
        if(Weather==5) scale*=.94;
        if(Weather==6||Weather==7) scale*=1.14;
        scale*=ReelScale(tools);
        double minutes=10-scale*Math.Log(1-random.NextDouble()*(1-Math.Exp(-590/scale)));
        // The universal bait only trims the random wait. It never changes
        // species weights, habitat eligibility or the first ten minutes.
        long wait=Math.Min(36000000L,Math.Max(600000L,(long)(minutes*60000)));
        return bait==Fish.Earthworm ? wait-(wait-600000L)/20 : wait;
    }
}

internal sealed class Landing
{
    public int Id {get;set;}
    public int Grams {get;set;}
    public string Place {get;set;}
    public WaterScene Scene {get;set;}
    public long At {get;set;}
    // Retain the city text and local time as captured, including legacy saves.
    internal string DisplayPlace
    {
        get
        {
            if(String.IsNullOrEmpty(Place)) return "";
            var parts=Place.Split(new[]{"  ·  "},StringSplitOptions.None);
            if(parts.Length!=6) return Place;
            parts[0]=Ui.Translate("water.local",Ui.Translate("water.sample",parts[0]));
            parts[1]=Ui.Translate("scene.waters",Ui.Translate("waters",parts[1]));
            parts[2]=Ui.Translate("seasons",parts[2].TrimEnd('季'))+(Ui.Chinese ? "季" : "");
            parts[4]=Ui.Translate("conditions",parts[4]);
            parts[5]=Ui.Translate("baits",parts[5]);
            return String.Join("  ·  ",parts);
        }
    }
    internal Fish Species {get {return Fish.All[Id];}}
    public int BonusPercent {get;set;}
    internal int Value
    {
        get {int price=Species.Value(Grams); return price+(price*BonusPercent+50)/100;}
    }
}
// Stable indices in the save. The original float is always available.
internal sealed class FloatStyle
{
    internal readonly int Cost;
    internal readonly System.Drawing.Color Paint;
    FloatStyle(int cost,int rgb)
    {
        Cost=cost;
        Paint=System.Drawing.Color.FromArgb(255,System.Drawing.Color.FromArgb(rgb));
    }
    internal static readonly FloatStyle[] All={
        new FloatStyle(0,0xff3711), new FloatStyle(600,0xffc436),
        new FloatStyle(1500,0x20ebcc), new FloatStyle(3000,0xff6cab)
    };
}

internal sealed class FishingSave
{
    public int Coins {get;set;}
    public int Bait {get;set;}
    // Tools always records ownership. Earlier saves have nothing put away.
    public int Tools {get;set;}
    public int StoredTools {get;set;}
    public bool? ReelOnCast {get;set;}
    public int ReelPercent {get;set;}
    internal double CastScale {get {return ReelOnCast==true ? .81 : ReelPercent>0 ? ReelPercent/100.0 : 1;}}
    internal void Wear(int id)
    {
        StoredTools=(StoredTools | (Tools & Tackle.Mask(id%Tackle.Slots))) & ~(1<<id);
    }
    internal int EquippedTools {get {return Tools & ~StoredTools;}}
    public int FloatColors {get;set;}
    public int FloatIndex {get;set;}
    internal bool OwnsFloat(int id)
    {
        return id>=0 && id<FloatStyle.All.Length && (id==0 || (FloatColors&(1<<id))!=0);
    }
    public int[] Stock {get;set;}
    public int[] Count {get;set;}
    public int[] Best {get;set;}
    public List<Landing> Bag {get;set;}
    public Landing Hook {get;set;}
    public Landing Last {get;set;}
    public long Start {get;set;}
    public long Due {get;set;}
    public bool Notify {get;set;}
    public bool CatchAnimation {get;set;}
    public bool CastAnimation {get;set;}
    public bool ManualCast {get;set;}
    public bool AutoLift {get;set;}
    public int Wishes {get;set;}
    public long DisabledAt {get;set;}
    public string Message {get;set;}
    public int Escaped {get;set;}
    public int RiverCatches {get;set;}
    public int StreamCatches {get;set;}
    // A missing value identifies a save from before the new milestones.
    // Preserve its highest earned stage once, never infer it from scene.json.
    public int? LegacyStage {get;set;}
    internal int Total { get { return Count.Sum(); } }
    internal int Species { get { return Count.Count(n=>n>0); } }
    sealed class Goal
    {
        internal readonly int Stage, Catches, Species, Stream, River;
        internal Goal(int stage,int catches,int species,int stream=0,int river=0)
        {
            Stage=stage; Catches=catches; Species=species; Stream=stream; River=river;
        }
    }
    static readonly Dictionary<WaterScene,Goal> Goals=new Dictionary<WaterScene,Goal>{
        {WaterScene.Stream,new Goal(1,10,6)},
        {WaterScene.River,new Goal(2,25,12,8)},
        {WaterScene.Sea,new Goal(3,50,20,12,12)}
    };
    internal bool Unlocked(WaterScene scene)
    {
        if(scene==WaterScene.Lake) return true;
        Goal goal;
        return Goals.TryGetValue(scene,out goal) && (LegacyStage>=goal.Stage ||
            (Total>=goal.Catches && Species>=goal.Species && StreamCatches>=goal.Stream && RiverCatches>=goal.River));
    }
    internal bool NeedsSpecies
    {
        get
        {
            foreach(var item in Goals.OrderBy(p=>p.Value.Stage))
            {
                if(Unlocked(item.Key)) continue;
                var goal=item.Value;
                return Total>=goal.Catches && StreamCatches>=goal.Stream &&
                    RiverCatches>=goal.River && Species<goal.Species;
            }
            return false;
        }
    }
    internal string Progress(WaterScene scene)
    {
        var goal=Goals[scene];
        string label=Ui.F("scene.total",Math.Min(Total,goal.Catches),
            goal.Catches,Math.Min(Species,goal.Species),goal.Species);
        if(goal.Stream>0) label+=Ui.F("scene.stream",Math.Min(StreamCatches,goal.Stream),goal.Stream);
        if(goal.River>0) label+=Ui.F("scene.river",Math.Min(RiverCatches,goal.River),goal.River);
        return label;
    }
    internal WaterScene Resolve(WaterScene scene)
    {
        // Legacy hooks predate map selection and are freshwater catches.
        if(Hook!=null) return Hook.Scene;
        return Unlocked(scene) ? scene : WaterScene.Lake;
    }
    internal string Status
    {
        get
        {
            // Older versions saved a whole sentence in simplified Chinese.
            switch(Message)
            {
                case "已用免费面团抛竿，关掉窗口也能等鱼。": return Ui.S("log.cast");
                case "已恢复上次备份": return Ui.S("log.restored");
                case "鱼已逃走。已换回免费面团，重新抛竿。": return Ui.S("log.escape");
                case "浮漂有动静，快提竿！": return Ui.S("log.bite");
                case "log.idle": case "log.missed": case "log.autoMiss": return Ui.S(Message);
                case "log.thrown": return Ui.F(Message,Fish.Baits[Bait]);
                case "log.recast": return Ui.F("log.recast",Fish.Baits[Bait]);
                case "log.cast": case "log.restored": case "log.escape": case "log.bite": return Ui.S(Message);
            }
            string key=Message ?? "";
            if(key.StartsWith("图鉴点亮")) key="log.first";
            if(key.StartsWith("发现隐藏鱼")) key="log.hidden";
            if(key.StartsWith("成功入篓")) key="log.catch";
            if(Last!=null && (key=="log.first" || key=="log.hidden" || key=="log.catch" || key=="log.autoCatch"))
                return Ui.S(key)+"  ·  "+Last.Species.Name+"  "+Fish.Mass(Last.Grams);
            return Message ?? "";
        }
    }
    public FishingSave()
    {
        Coins=80; Notify=true; CatchAnimation=true; CastAnimation=true;
        Stock=new int[Fish.Baits.Length]; Count=new int[Fish.All.Length]; Best=new int[Fish.All.Length];
        Bag=new List<Landing>(); Message="log.cast";
    }
}

internal sealed class FishingGame
{
    internal const int WindowSeconds=10*60;
    internal const long Window=WindowSeconds*1000L;
    internal static string Clock(int seconds)
    {
        return String.Format("{0}:{1:00}",seconds/60,seconds%60);
    }
    internal string Countdown(long now) { return Clock(Remaining(now)); }
    internal static long Now {get {return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();}}
    internal FishingSave Data {get;private set;}
    FishingWater water;
    internal FishingWater Water
    {
        get { return water; }
        set
        {
            var selected=Data.Resolve(value.Scene);
            water=selected==value.Scene ? value : value.In(selected);
        }
    }
    private string errorKey;
    internal string Error { get { return errorKey==null ? null : Ui.S(errorKey); } }
    internal int Revision;
    internal event Action Bite;
    // Runtime only. Restoring or resuming an existing line never replays a cast.
    internal int CastNumber {get;private set;}
    internal bool Ready {get {return Active && Data.ManualCast && Data.Due==0;}}
    readonly string path;
    readonly Random random;
    readonly JavaScriptSerializer json=new JavaScriptSerializer {MaxJsonLength=16777216};
    long retry;
    bool blocked,repair;

    internal FishingGame(string file,Random dice,FishingWater water,long now)
    {
        random=dice; path=file;
        Data=new FishingSave {LegacyStage=0};
        if(path!=null) Restore();
        Water=water;
        if(Data.Due==0 && !Data.ManualCast && Active) {Cast(now); Save(); }
        else if(repair) Save();
    }

    void Restore()
    {
        // Prefer committed files. A fully written temporary file can be the
        // only surviving copy if the first launch was interrupted.
        foreach(string file in new[]{path,path+".bak",path+".next"})
        {
            if(!File.Exists(file)) continue;
            try { Data=Load(file); }
            catch(Exception e)
            {
                // A sharing or permission failure does not imply corrupt data.
                // Never replace an inaccessible save with an older generation.
                if(e is IOException || e is UnauthorizedAccessException)
                {
                    blocked=true; errorKey="error.read"; return;
                }
                if(!(e is InvalidDataException || e is ArgumentException || e is InvalidOperationException || e is FormatException ||
                    e is OverflowException || e is InvalidCastException || e is System.Reflection.TargetInvocationException)) throw;
                blocked=true;
                continue;
            }
            blocked=false;
            repair=file!=path;
            if(repair) Data.Message="log.restored";
            return;
        }
        if(blocked) errorKey="error.read";
    }

    FishingSave Load(string file)
    {
        var fields=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(file));
        // Constructor defaults alone must not turn a truncated profile into a new game.
        if(fields==null || !fields.ContainsKey("Count") || !fields.ContainsKey("Best") || !fields.ContainsKey("Stock"))
            throw new InvalidDataException();
        var d=json.ConvertToType<FishingSave>(fields);
        // Pre-earthworm saves have six stock slots. Preserve the bait already
        // on the line, including a paid last portion with zero spares.
        if(d!=null && d.Stock!=null && d.Stock.Length==Fish.Earthworm && d.Bait<d.Stock.Length)
            d.Stock=d.Stock.Concat(new[]{0}).ToArray();
        // Both released layouts are prefixes of the expanded atlas.
        if(d!=null && d.Count!=null && d.Best!=null && d.Count.Length==d.Best.Length &&
           (d.Count.Length==33 || d.Count.Length==34))
        {
            d.Count=d.Count.Concat(new int[Fish.All.Length-d.Count.Length]).ToArray();
            d.Best=d.Best.Concat(new int[Fish.All.Length-d.Best.Length]).ToArray();
        }
        if(d==null || d.Wishes<0 || d.Wishes>3 || d.Count==null || d.Best==null || d.Stock==null || d.Bag==null ||
           d.LegacyStage<0 || d.LegacyStage>3 || d.RiverCatches<0 || d.StreamCatches<0 || d.Count.Any(n=>n<0) || d.Best.Any(n=>n<0) ||
           d.Count.Sum(n=>(long)n)>int.MaxValue || (long)d.RiverCatches+d.StreamCatches>d.Total ||
           d.Coins<0 || d.Bait<0 || d.Bait>=Fish.Baits.Length || d.Stock.Length!=Fish.Baits.Length ||
           d.Stock.Any(n=>n<0) || d.Count.Length!=Fish.All.Length || d.Best.Length!=Fish.All.Length ||
           d.Bag.Concat(new[]{d.Hook,d.Last}).Any(c=>c!=null && (c.Id<0||c.Id>=Fish.All.Length||c.Grams<=0)) ||
           d.Bag.Any(c=>c==null || c.At<0 || c.At>253402214399999L) || d.Start<0 || d.Due<0 || d.Due>253402300799999L)
            throw new InvalidDataException();
        if(d.ReelPercent!=0 && d.ReelPercent!=68 && d.ReelPercent!=75 && d.ReelPercent!=81 && d.ReelPercent!=100 ||
           d.Bag.Concat(new[]{d.Hook,d.Last}).Any(c=>c!=null && (c.BonusPercent<0 || c.BonusPercent>20)))
            throw new InvalidDataException();
        d.StoredTools &= d.Tools;
        for(int slot=0;slot<Tackle.Slots;slot++)
        {
            int model=Tackle.Model(d.EquippedTools,slot);
            if(model>0) d.Wear(slot+(model-1)*Tackle.Slots);
        }
        if(!d.ReelOnCast.HasValue) d.ReelOnCast=(d.EquippedTools&2)!=0;
        if(!d.OwnsFloat(d.FloatIndex)) d.FloatIndex=0;
        if(!d.LegacyStage.HasValue)
            d.LegacyStage=d.Total>=6 ? (d.RiverCatches>=2 && d.StreamCatches>=2 ? 3 : 2) : d.Total>=3 ? 1 : 0;
        if(d.Hook!=null && (d.Due==0 || !d.Unlocked(d.Hook.Scene) || !d.Hook.Species.LivesIn(d.Hook.Scene)))
            throw new InvalidDataException();
        return d;
    }

    void Save()
    {
        Revision++;
        if(blocked || path==null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+(repair ? ".repair" : ".next");
            File.WriteAllText(temp,json.Serialize(Data));
            if(File.Exists(path))
            {
                string backup=repair ? path+".damaged-"+Guid.NewGuid().ToString("N") : path+".bak";
                File.Replace(temp,path,backup);
            }
            else File.Move(temp,path);
            repair=false;
            if(!File.Exists(path+".bak")) File.Copy(path,path+".bak");
            retry=0; errorKey=null;
        }
        catch(Exception e)
        {
            if(!(e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException)) throw;
            errorKey="error.write"; retry=Now+15000;
        }
    }
    void Cast(long now)
    {
        // Bait is on the line. Stock counts spare portions only, even after a reload.
        if(Data.Bait!=0)
        {
            if(Data.Stock[Data.Bait]>0) Data.Stock[Data.Bait]--;
            else Data.Bait=0;
        }
        Data.Hook=null;
        Data.Wishes=0;
        Data.ReelOnCast=(Data.EquippedTools&2)!=0;
        Data.ReelPercent=(int)Math.Round(Water.ReelScale(Data.EquippedTools)*100);
        Data.Start=now; Data.Due=now+Water.Wait(random,Data.EquippedTools,Data.Bait);
        CastNumber++;
    }
    void FinishLine(long now)
    {
        if(!Data.ManualCast) { Cast(now); return; }
        Data.Hook=null;
        Data.Start=Data.Due=0;
        Data.Wishes=0;
        if(Data.Bait!=0 && Data.Stock[Data.Bait]==0) Data.Bait=0;
    }
    internal bool CastNow(long now)
    {
        if(!Ready) return false;
        Data.Message="log.thrown";
        Cast(now);
        Save();
        return true;
    }
    internal void ToggleCast(long now)
    {
        if(!Active) return;
        Advance(now);
        Data.ManualCast=!Data.ManualCast;
        if(!Data.ManualCast && Data.Due==0)
        {
            Data.Message="log.thrown";
            Cast(now);
        }
        Save();
    }
    internal bool Retrieve(long now)
    {
        Advance(now);
        if(!Active || !Data.ManualCast || Data.Due==0 || Data.Hook!=null) return false;
        FinishLine(now);
        Data.Message="log.idle";
        Save();
        return true;
    }
    internal bool Enabled {get {return Data.DisabledAt==0;}}
    internal bool Active {get {return !blocked && Enabled;}}
    internal int Remaining(long now)
    {
        return Data.Hook==null ? 0 : (int)Math.Max(0,Math.Min(WindowSeconds,Math.Ceiling((Data.Due+Window-now)/1000.0)));
    }
    internal void Advance(long now)
    {
        if(retry>0 && now>=retry) Save();
        if(!Active || Data.Due==0 || now<Data.Due) return;
        bool fresh=Data.Hook==null;
        if(fresh)
        {
            int bait=Data.Bait;
            Fish f=Data.Wishes==3 ? Water.MythicFish : Water.Pick(random,bait,Data.EquippedTools,Data);
            int mass=Water.Mass(f,random.NextDouble(),Data.EquippedTools);
            Data.Hook=new Landing {Id=f.Id,Scene=Water.Scene,Grams=mass,BonusPercent=Tackle.SaleBonus(Data.EquippedTools,mass),
                Place=Water.Label+"  ·  "+Fish.Baits[bait],At=Data.Due};
        }
        if(now>=Data.Due+Window)
            Escape(now,Data.ManualCast ? "log.missed" : "log.escape");
        else if(Data.AutoLift)
        {
            // Settle the bite exactly once, before raising any manual alerts.
            if(random.Next(2)==0) Land(now);
            else Escape(now,"log.autoMiss");
        }
        else if(fresh)
        {
            Data.Message="log.bite";
            Save();
            if(Data.Notify && Bite!=null) Bite();
        }
    }
    internal void ToggleAutoLift(long now)
    {
        if(!Active) return;
        Data.AutoLift=!Data.AutoLift;
        // A live bite can be taken over. Advance saves the preference and
        // outcome together, including the original deadline on an expired bite.
        if(Data.AutoLift && Data.Due!=0 && now>=Data.Due) Advance(now);
        else Save();
    }
    void Escape(long now,string message)
    {
        Data.Escaped++;
        Data.Bait=0;
        Data.Message=message;
        FinishLine(now); Save();
    }
    internal bool Lift(long now)
    {
        Advance(now);
        if(!Active || Data.Hook==null || now<Data.Due || now>=Data.Due+Window) return false;
        Land(now);
        return true;
    }
    void Land(long now)
    {
        Landing c=Data.Hook;
        Data.Last=c;
        if(c.Scene==WaterScene.River) Data.RiverCatches++;
        if(c.Scene==WaterScene.Stream) Data.StreamCatches++;
        bool first=Data.Count[c.Id]++==0;
        Data.Best[c.Id]=Math.Max(Data.Best[c.Id],c.Grams);
        Data.Bag.Add(c);
        Data.Message=first ? (c.Species.Secret ? "log.hidden" : "log.first") :
            Data.AutoLift ? "log.autoCatch" : "log.catch";
        FinishLine(now); Save();
    }
    internal void Toggle(long now)
    {
        if(blocked) return;
        if(Enabled) Data.DisabledAt=now;
        else
        {
            long gap=Math.Max(0,now-Data.DisabledAt);
            if(Data.Hook==null && Data.DisabledAt<Data.Due)
            {
                Data.Start+=gap; Data.Due+=gap;
            }
            Data.DisabledAt=0;
            if(Data.Due==0 && !Data.ManualCast) Cast(now);
        }
        Save();
        Advance(now);
    }
    internal bool Wish(long now)
    {
        if(!Active || Data.Hook!=null || now<Data.Start || now>=Data.Due || Data.Wishes>=3) return false;
        if(++Data.Wishes==3)
        {
            Data.Due=Math.Max(now,Data.Start+600000L);
            if(now>=Data.Due) { Advance(now); return true; }
        }
        Save();
        return true;
    }
    internal void ToggleCastAnimation()
    {
        if(!Active) return;
        Data.CastAnimation=!Data.CastAnimation; Save();
    }
    internal void ToggleAnimation()
    {
        if(!Active) return;
        Data.CatchAnimation=!Data.CatchAnimation; Save();
    }
    internal void Notifications()
    {
        if(blocked) return;
        Data.Notify=!Data.Notify; Save();
    }
    internal bool Equip(int id,long now)
    {
        Advance(now);
        if(!Active || Data.Hook!=null || id<0 || id>=Fish.Baits.Length) return false;
        if(id==Data.Bait) return true;
        if(id!=0 && Data.Stock[id]<1) return false;
        Data.Bait=id;
        Data.Message=Data.ManualCast ? "log.idle" : "log.recast";
        FinishLine(now); Save(); return true;
    }
    internal bool Buy(int id,bool gear,long now)
    {
        Advance(now);
        if(!Active || id<0 || (gear ? id>=Fish.Prices.Length || (Data.Tools&(1<<id))!=0 : id==0 || id>=Fish.Costs.Length)) return false;
        int cost=gear ? Fish.Prices[id] : Fish.Costs[id];
        if(Data.Coins<cost) return false;
        Data.Coins-=cost;
        if(gear) { Data.Tools|=1<<id; Data.Wear(id); }
        else Data.Stock[id]+=5;
        Save(); return true;
    }
    internal bool ToggleGear(int id,long now)
    {
        if(!Active || id<0 || id>=Fish.Tools.Length || (Data.Tools&(1<<id))==0) return false;
        // Resolve a bite already due with the previous tackle. Swapping gear
        // never rolls another fish, consumes bait or changes the cast deadline.
        Advance(now);
        if((Data.EquippedTools&(1<<id))==0) Data.Wear(id);
        else Data.StoredTools|=1<<id;
        Save();
        return true;
    }
    internal bool SelectFloat(int id,bool purchase)
    {
        if(!Active || id<0 || id>=FloatStyle.All.Length) return false;
        if(!Data.OwnsFloat(id))
        {
            int cost=FloatStyle.All[id].Cost;
            if(!purchase || Data.Coins<cost) return false;
            Data.Coins-=cost;
            Data.FloatColors|=1<<id;
        }
        if(Data.FloatIndex!=id) { Data.FloatIndex=id; Save(); }
        return true;
    }
    internal bool Sell(Landing item)
    {
        return SellMany(new[]{item});
    }
    internal bool SellMany(IEnumerable<Landing> items)
    {
        if(!Active || items==null) return false;
        // Identity matters: two catches may have identical species, weight and time.
        // Validate the whole selection before mutating the bag or crediting coins.
        var sale=new HashSet<Landing>(items);
        if(sale.Count==0 || sale.Contains(null) || !sale.IsSubsetOf(Data.Bag)) return false;
        long credit=sale.Sum(c=>(long)c.Value);
        if(credit>int.MaxValue-Data.Coins) return false;
        Data.Bag.RemoveAll(sale.Contains);
        Data.Coins+=(int)credit;
        Save();
        return true;
    }
}
