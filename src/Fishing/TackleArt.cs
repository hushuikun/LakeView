using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

internal static class TackleArt
{
    // Top row of the small sprite strip is the standard mount, bottom row
    // includes the finder sensor. Use the same silhouettes in both renderers.
    internal const int Cell=32;
    internal static readonly Bitmap Floats=MakeFloats();

    internal static Bitmap Read(string name)
    {
        using(var stream=typeof(TackleArt).Assembly.GetManifestResourceStream(name))
        using(var bmp=new Bitmap(stream)) return new Bitmap(bmp);
    }

    internal static void Icon(Graphics g,Bitmap art,int index,Rectangle bounds)
    {
        g.DrawImage(art,bounds,index%4*160,index/4*160,160,160,GraphicsUnit.Pixel);
    }

    static Bitmap MakeFloats()
    {
        var sprites=new Bitmap(Cell*4,Cell*4,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(sprites))
        using(var art=Read("tackle.png"))
        {
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            for(int i=0;i<4;i++)
            for(int model=0;model<=Tackle.Models;model++)
            {
                int x=i*Cell+Cell/2, y=model*Cell;
                Icon(g,art,12+i,new Rectangle(i*Cell,y,Cell,Cell));
                if(model==1)
                {
                    g.FillEllipse(Brushes.MidnightBlue,x-6,y+5,12,7);
                    g.FillEllipse(Brushes.Turquoise,x-4,y+6,8,4);
                    g.FillEllipse(Brushes.White,x-2,y+6,3,2);
                }
                if(model==2)
                {
                    g.FillRectangle(Brushes.MidnightBlue,x-8,y+4,16,5);
                    g.FillRectangle(Brushes.Gold,x-7,y+5,5,3);
                    g.FillRectangle(Brushes.Gold,x+2,y+5,5,3);
                }
                if(model==3)
                {
                    g.FillPolygon(Brushes.Indigo,new[]{new Point(x,y+12),new Point(x-8,y+2),new Point(x,y+5),new Point(x+8,y+2)});
                    g.FillEllipse(Brushes.Plum,x-3,y+4,6,6);
                }
            }
        }
        return sprites;
    }

    internal static int GearIcon(int id) {return id<6 ? 6+id : 16+id-6;}

    // The source rectangles match the independently drawn layers in shore.py.
    // Probe and float style animate separately and never invalidate this cache.
    static void Part(Graphics g,Bitmap[] sets,int model,int u,int v,int x,int y,int w,int h)
    {
        if(sets[model]==null) sets[model]=Read("rig-"+model+".png");
        g.DrawImage(sets[model],new Rectangle(x,y-540,w,h),u,v,w,h,GraphicsUnit.Pixel);
    }
    internal static Bitmap Shore(WaterScene water,bool fishing,int rig)
    {
        int gear=rig&0x7fff;
        var layer=Read(SceneOptions.Shore(water,fishing && gear==0));
        if(!fishing) return layer;
        using(var g=Graphics.FromImage(layer))
        {
            if(gear!=0)
            {
                var sets=new Bitmap[Tackle.Models+1];
                try
                {
                    Part(g,sets,Tackle.Model(gear,Tackle.Basket),720,0,1700,720,220,360);
                    Part(g,sets,Tackle.Model(gear,Tackle.Rest),940,0,1350,745,200,300);
                    Part(g,sets,Tackle.Model(gear,Tackle.Rod),0,0,1200,600,720,480);
                    Part(g,sets,Tackle.Model(gear,Tackle.Reel),940,300,1550,860,200,180);
                }
                finally { foreach(var set in sets) if(set!=null) set.Dispose(); }
            }
            using(var dishes=Read("bait-dishes.png"))
                g.DrawImage(dishes,new Rectangle(1486,473,96,60),96*(rig>>15),0,96,60,GraphicsUnit.Pixel);
        }
        return layer;
    }
}
