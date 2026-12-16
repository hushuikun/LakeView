using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Web.Script.Serialization;

// Table columns: name, water, grams (min/max), value, abundance, bait,
// seasons, time bands, weather codes, stable sprite ID, colour, body type.
internal sealed class Fish
{
    internal const int Common = 30, Mythic = 33;
    internal readonly int Shape;
    internal readonly string Seasons, Hours, Weather, Colour;
    internal string Name { get { return Ui.Group("species")[Id]; } }
    internal readonly int Id, Zone, Min, Max, Price, Base, Bait;
    internal bool Secret { get { return Id>=Common; } }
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
    }
    internal static string[] Waters { get { return Ui.Group("waters"); } }
    internal static string[] Periods { get { return Ui.Group("periods"); } }
    internal static string[] Baits { get { return Ui.Group("baits"); } }
    internal static readonly int[] Costs={0,8,10,15,12,10};
    internal static string[] Lures { get { return Ui.Group("lures"); } }
    internal static string[] Tools { get { return Ui.Group("tools"); } }
    internal static string[] Effects { get { return Ui.Group("effects"); } }
    internal static readonly int[] Prices={120,180,280};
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
            if(Id==Mythic) return Ui.S("guide.stars");
            string comma=Ui.Chinese ? "、" : ", ";
            return String.Join("   ·   ",Waters[Zone],
                String.Join(comma,Seasons.Select(c=>SceneOptions.SeasonNames[c-'0'])),
                String.Join(comma,Hours.Select(c=>Periods[c-'0'])),
                String.Join(comma,Weather.Select(c=>SceneOptions.WeatherNames[c-'0'])), Baits[Bait]);
        }
    }
}

internal sealed class FishingWater
{
    internal int Zone, Season, Band, Weather, Site;
    internal string City, Label;
    internal static FishingWater At(WeatherCity city,DateTimeOffset local,SeasonChoice season,WeatherReading w)
    {
        double latitude=city==null ? 30 : city.latitude, abs=Math.Abs(latitude);
        int month=(local.Month-1+(latitude<0 ? 6 : 0))%12+1;
        int s=season!=SeasonChoice.Auto ? (int)season : month<3||month==12 ? 4 : month<6 ? 1 : month<9 ? 2 : 3;
        int h=local.Hour, band=h<5||h>=20 ? 3 : h<9 ? 0 : h<17 ? 1 : 2;
        int zone=abs<24 ? 3 : abs>=39 ? 2 : 1;
        int weather=w==null ? 2 : w.weather_code>=95 ? 6 : w.Snow ? 7 : w.Rain ? 5 : w.Fog ? 4 :
            w.weather_code==3 ? 3 : w.weather_code==0 ? 1 : 2;
        int site=city==null ? 0 : (int)Math.Round((latitude+90)*100)*397 ^ (int)Math.Round((city.longitude+180)*100);
        string name=city==null ? Ui.S("water.sample") : city.name;
        return new FishingWater {Zone=zone,Season=s,Weather=weather,Band=band,Site=site,City=name,
            Label=name+"  ·  "+Fish.Waters[zone]+"  ·  "+SceneOptions.SeasonLabel(s)+"  ·  "+
                local.ToString("HH:mm")+"  ·  "+SceneOptions.WeatherNames[weather]};
    }
    internal double Weight(Fish f,int bait,int tools)
    {
        // A game population, not a survey of a real body of water.
        if(f.Id==Fish.Mythic) return 0;
        double habitat=f.Zone==0 ? 1 : f.Zone==Zone ? 1.8 : f.Zone+Zone==5 ? 0 : .36;
        if(f.Secret) habitat=.22;
        double locality=.70+(.6/100)*new Random(Site ^ (f.Id+1)*7919).Next(101);
        double season=f.Seasons.IndexOf((char)('0'+Season))>=0 ? 1.65 : .48;
        double hour=f.Hours.IndexOf((char)('0'+Band))>=0 ? 1.9 : .57;
        double weather=f.Weather.IndexOf((char)('0'+Weather))>=0 ? 1.75 : .83;
        double food=f.Bait==bait ? (bait==0 ? 1.3 : 4.4) : 1;
        double equipment=((tools&1)!=0 && f.Max>=4000 ? 1.6 : 1)*((tools&4)!=0 && f.Secret ? 2 : 1);
        return habitat*locality*f.Base*season*hour*weather*food*equipment;
    }
    internal Fish Pick(Random random,int bait,int tools)
    {
        var weights=Fish.All.Select(f=>Weight(f,bait,tools)).ToArray();
        double target=random.NextDouble()*weights.Sum();
        foreach(var f in Fish.All) if((target-=weights[f.Id])<0) return f;
        return Fish.All[0];
    }
    internal long Wait(Random random,int tools)
    {
        // Truncated exponential with a 10 minute quiet period and a long tail.
        double scale=Band==0||Band==2 ? 74 : Band==3 ? 91 : 82;
        if(Weather==5) scale*=.94;
        if(Weather==6||Weather==7) scale*=1.14;
        if((tools&2)!=0) scale*=.81;
        double minutes=10-scale*Math.Log(1-random.NextDouble()*(1-Math.Exp(-590/scale)));
        return Math.Min(36000000L,Math.Max(600000L,(long)(minutes*60000)));
    }
}

internal sealed class Landing
{
    public int Id {get;set;}
    public int Grams {get;set;}
    public string Place {get;set;}
    public long At {get;set;}
    // Retain the city text and local time as captured, including legacy saves.
    internal string DisplayPlace
    {
        get
        {
            if(String.IsNullOrEmpty(Place)) return "";
            var parts=Place.Split(new[]{"  ·  "},StringSplitOptions.None);
            if(parts.Length!=6) return Place;
            parts[0]=Ui.Translate("water.sample",parts[0]);
            parts[1]=Ui.Translate("waters",parts[1]);
            parts[2]=Ui.Translate("seasons",parts[2].TrimEnd('季'))+(Ui.Chinese ? "季" : "");
            parts[4]=Ui.Translate("conditions",parts[4]);
            parts[5]=Ui.Translate("baits",parts[5]);
            return String.Join("  ·  ",parts);
        }
    }
    internal Fish Species {get {return Fish.All[Id];}}
    internal int Value {get {return Species.Value(Grams);}}
}
internal sealed class FishingSave
{
    public int Coins {get;set;}
    public int Bait {get;set;}
    public int Tools {get;set;}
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
    public int Wishes {get;set;}
    public long DisabledAt {get;set;}
    public string Message {get;set;}
    public int Escaped {get;set;}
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
                case "log.recast": return Ui.F("log.recast",Fish.Baits[Bait]);
                case "log.cast": case "log.restored": case "log.escape": case "log.bite": return Ui.S(Message);
            }
            string key=Message ?? "";
            if(key.StartsWith("图鉴点亮")) key="log.first";
            if(key.StartsWith("发现隐藏鱼")) key="log.hidden";
            if(key.StartsWith("成功入篓")) key="log.catch";
            if(Last!=null && (key=="log.first" || key=="log.hidden" || key=="log.catch"))
                return Ui.S(key)+"  ·  "+Last.Species.Name+"  "+Fish.Mass(Last.Grams);
            return Message ?? "";
        }
    }
    public FishingSave()
    {
        Coins=80; Notify=true; CatchAnimation=true;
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
    internal FishingWater Water;
    private string errorKey;
    internal string Error { get { return errorKey==null ? null : Ui.S(errorKey); } }
    internal int Revision;
    internal event Action Bite;
    readonly string path;
    readonly Random random;
    readonly JavaScriptSerializer json=new JavaScriptSerializer {MaxJsonLength=16777216};
    long retry;
    bool blocked;

    internal FishingGame(string file,Random dice,FishingWater water,long now)
    {
        random=dice; path=file; Water=water;
        Data=new FishingSave();
        if(path!=null && File.Exists(path))
        {
            try { Data=Load(path); }
            catch(Exception)
            {
                try { Data=Load(path+".bak"); Data.Message="log.restored"; }
                catch(Exception) { blocked=true; errorKey="error.read"; return; }
            }
        }
        if(Data.Due==0 && Enabled) {Cast(now); Save(); }
    }

    FishingSave Load(string file)
    {
        var d=json.Deserialize<FishingSave>(File.ReadAllText(file));
        // Preserve the original 33 stable IDs in old saves and their backups.
        if(d!=null && d.Count!=null && d.Best!=null && d.Count.Length==Fish.Mythic && d.Best.Length==Fish.Mythic)
        {
            d.Count=d.Count.Concat(new int[Fish.All.Length-d.Count.Length]).ToArray();
            d.Best=d.Best.Concat(new int[Fish.All.Length-d.Best.Length]).ToArray();
        }
        if(d==null || d.Wishes<0 || d.Wishes>3 || d.Count==null || d.Best==null || d.Stock==null || d.Bag==null ||
           d.Coins<0 || d.Bait<0 || d.Bait>=Fish.Baits.Length || d.Stock.Length!=Fish.Baits.Length ||
           d.Stock.Any(n=>n<0) || d.Count.Length!=Fish.All.Length || d.Best.Length!=Fish.All.Length ||
           d.Bag.Concat(new[]{d.Hook,d.Last}).Any(c=>c!=null && (c.Id<0||c.Id>=Fish.All.Length||c.Grams<=0)) ||
           d.Bag.Any(c=>c==null || c.At<0 || c.At>253402214399999L) || d.Start<0 || d.Due<0 || d.Due>253402300799999L)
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
            File.WriteAllText(path+".next",json.Serialize(Data));
            if(File.Exists(path)) File.Replace(path+".next",path,path+".bak");
            else File.Move(path+".next",path);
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
        Data.Start=now; Data.Due=now+Water.Wait(random,Data.Tools);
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
        if(!Active || now<Data.Due) return;
        bool fresh=Data.Hook==null;
        if(fresh)
        {
            int bait=Data.Bait;
            Fish f=Data.Wishes==3 ? Fish.All[Fish.Mythic] : Water.Pick(random,bait,Data.Tools);
            int mass=f.Min+(int)Math.Round((f.Max-f.Min)*Math.Pow(random.NextDouble(),2.2));
            Data.Hook=new Landing {Id=f.Id,Grams=mass,Place=Water.Label+"  ·  "+Fish.Baits[bait],At=Data.Due};
        }
        if(now>=Data.Due+Window)
        {
            Data.Escaped++;
            Data.Bait=0;
            Data.Message="log.escape";
            Cast(now); Save();
        }
        else if(fresh)
        {
            Data.Message="log.bite";
            Save();
            if(Data.Notify && Bite!=null) Bite();
        }
    }
    internal bool Lift(long now)
    {
        Advance(now);
        Landing c=Data.Hook;
        if(!Active || c==null || now<Data.Due || now>=Data.Due+Window) return false;
        Data.Last=c;
        bool first=Data.Count[c.Id]++==0;
        Data.Best[c.Id]=Math.Max(Data.Best[c.Id],c.Grams);
        Data.Bag.Add(c);
        Data.Message=first ? (c.Species.Secret ? "log.hidden" : "log.first") : "log.catch";
        Cast(now); Save(); return true;
    }
    internal void Toggle(long now)
    {
        if(Enabled) Data.DisabledAt=now;
        else
        {
            long gap=Math.Max(0,now-Data.DisabledAt);
            if(Data.Hook==null && Data.DisabledAt<Data.Due)
            {
                Data.Start+=gap; Data.Due+=gap;
            }
            Data.DisabledAt=0;
            if(Data.Due==0) Cast(now);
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
        Data.Message="log.recast";
        Cast(now); Save(); return true;
    }
    internal bool Buy(int id,bool gear,long now)
    {
        Advance(now);
        if(!Active || id<0 || (gear ? id>=Fish.Prices.Length || (Data.Tools&(1<<id))!=0 : id==0 || id>=Fish.Costs.Length)) return false;
        int cost=gear ? Fish.Prices[id] : Fish.Costs[id];
        if(Data.Coins<cost) return false;
        Data.Coins-=cost;
        if(gear) Data.Tools|=1<<id;
        else Data.Stock[id]+=5;
        Save(); return true;
    }
    internal bool Sell(Landing item)
    {
        if(!Active || item==null || !Data.Bag.Remove(item)) return false;
        Data.Coins+=item.Value; Save(); return true;
    }
}
