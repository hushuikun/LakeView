using System;
using System.Drawing;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal enum RenderQuality { High, Balanced, Economy }

internal sealed class RenderOptions
{
    internal static readonly int[] Rates={0,8,15,24,30,60};
    public RenderQuality Quality { get; set; }
    public int FrameLimit { get; set; }
    public bool WallpaperOff { get; set; }
    public bool BatterySaver { get; set; }

    public RenderOptions() { BatterySaver=true; }

    internal static Size Resolution(Size native, RenderQuality quality)
    {
        int scale=quality==RenderQuality.High ? 4 : quality==RenderQuality.Balanced ? 3 : 2;
        return new Size(Math.Max(1,native.Width*scale/4),Math.Max(1,native.Height*scale/4));
    }

    internal bool Saving(PowerLineStatus power, bool terminal)
    {
        return BatterySaver && power==PowerLineStatus.Offline && !terminal;
    }

    internal double Period(bool saving, bool active, bool accelerated)
    {
        // GPU water moves continuously, even without wildlife or precipitation.
        double period=FrameLimit!=0 ? 1.0/FrameLimit : (active || accelerated) ? .042 : .160;
        return saving ? Math.Max(.125,period) : period;
    }

    internal static RenderOptions Load(string path)
    {
        try
        {
            if(File.Exists(path))
            {
                var value=new JavaScriptSerializer().Deserialize<RenderOptions>(File.ReadAllText(path));
                if(value!=null && Enum.IsDefined(typeof(RenderQuality),value.Quality) &&
                   Array.IndexOf(Rates,value.FrameLimit)>=0) return value;
            }
        }
        catch(Exception e)
        {
            if(!(e is IOException || e is UnauthorizedAccessException || e is ArgumentException ||
                 e is InvalidOperationException || e is FormatException || e is OverflowException)) throw;
        }
        return new RenderOptions();
    }

    internal bool Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path+".next",new JavaScriptSerializer().Serialize(this));
            if(File.Exists(path)) File.Replace(path+".next",path,null);
            else File.Move(path+".next",path);
            return true;
        }
        catch(IOException) { return false; }
        catch(UnauthorizedAccessException) { return false; }
    }
}

internal sealed class RenderMenu : ToolStripMenuItem
{
    readonly RenderOptions options;
    readonly ToolStripMenuItem quality=new ToolStripMenuItem();
    readonly ToolStripMenuItem limit=new ToolStripMenuItem();
    readonly ToolStripMenuItem battery=new ToolStripMenuItem();
    readonly Action changed;

    internal RenderMenu(RenderOptions options, Action changed)
    {
        this.options=options;
        this.changed=changed;
        foreach(RenderQuality q in Enum.GetValues(typeof(RenderQuality)))
            quality.DropDownItems.Add("",null,delegate { options.Quality=q; Apply(); });
        foreach(int fps in RenderOptions.Rates)
            limit.DropDownItems.Add("",null,delegate { options.FrameLimit=fps; Apply(); });
        battery.Click+=delegate { options.BatterySaver=!options.BatterySaver; Apply(); };
        DropDownItems.Add(quality);
        DropDownItems.Add(limit);
        DropDownItems.Add(new ToolStripSeparator());
        DropDownItems.Add(battery);
        Localize();
    }

    void Apply()
    {
        Localize();
        changed();
    }

    internal void Localize()
    {
        Text=Ui.S("render.menu").Replace("&","&&");
        var names=Ui.Group("render.levels");
        quality.Text=Ui.F("render.quality",names[(int)options.Quality]);
        for(int i=0;i<quality.DropDownItems.Count;i++)
        {
            var item=(ToolStripMenuItem)quality.DropDownItems[i];
            item.Text=names[i];
            item.Checked=i==(int)options.Quality;
        }
        for(int i=0;i<RenderOptions.Rates.Length;i++)
        {
            int fps=RenderOptions.Rates[i];
            var item=(ToolStripMenuItem)limit.DropDownItems[i];
            item.Text=fps==0 ? Ui.S("render.auto") : fps+" FPS";
            item.Checked=fps==options.FrameLimit;
            if(item.Checked) limit.Text=Ui.F("render.rate",item.Text);
        }
        battery.Text=Ui.S("render.battery");
        battery.Checked=options.BatterySaver;
        battery.ToolTipText=Ui.S("render.except");
    }
}
