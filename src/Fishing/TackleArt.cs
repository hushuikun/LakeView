using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

internal static class TackleArt
{
    // Four styles across, four probe variants per water type.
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
        var sprites=new Bitmap(Cell*4,Cell*8,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(sprites))
        {
            // The body shown in the shop sits under water. Keep the interchangeable
            // antenna tips and the sensor's narrow indicator bands above the surface.
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var ink=new SolidBrush(Color.FromArgb(23,42,43)))
            for(int i=0;i<4;i++)
            using(var dye=new SolidBrush(FloatStyle.All[i].Paint))
            for(int model=0;model<=Tackle.Models;model++)
            {
                int x=i*Cell+Cell/2, y=model*Cell;
                // The sea float rides half submerged. Its centre band carries
                // the same probe indicator as the long freshwater antenna.
                int cy=y+4*Cell+23, w=i==1 ? 10 : 8;
                g.FillEllipse(ink,x-w-1,cy-8,w*2+2,16);
                g.FillEllipse(dye,x-w,cy-7,w*2,14);
                if(i==2) g.FillPolygon(dye,new[]{new Point(x,cy-12),new Point(x+8,cy),new Point(x-8,cy)});
                if(i==3) {
                    g.FillEllipse(dye,x-7,cy-10,7,7);
                    g.FillEllipse(dye,x,cy-10,7,7);
                }
                g.FillEllipse(Brushes.LightYellow,x-5,cy-5,5,3);
                g.FillRectangle(ink,x-w,cy+1,w*2,4);
                g.FillRectangle(model==0 ? Brushes.Ivory : model==1 ? Brushes.Turquoise :
                    model==2 ? Brushes.Gold : Brushes.Plum,x-w,cy+1,w*2,model==0 ? 1 : 3);
                g.FillRectangle(ink,x-2,y+3,4,28);
                g.FillRectangle(Brushes.Ivory,x-1,y+6,2,21);
                if(i==0) {
                    g.FillRectangle(dye,x-2,y+2,4,20);
                    for(int j=7;j<=17;j+=5) g.FillRectangle(Brushes.Khaki,x-2,y+j,4,2);
                }
                if(i==1) {
                    g.FillEllipse(ink,x-5,y+1,10,11);
                    g.FillEllipse(dye,x-4,y+2,8,9);
                }
                if(i==2) {
                    g.FillPolygon(dye,new[]{new Point(x,y+1),new Point(x+6,y+10),
                        new Point(x,y+18),new Point(x-6,y+10)});
                }
                if(i==3) {
                    g.FillEllipse(dye,x-7,y+2,6,8);
                    g.FillEllipse(dye,x+1,y+2,6,8);
                    g.FillEllipse(dye,x-4,y+9,8,6);
                }
                g.FillRectangle(ink,x-2,y+14,4,2);
                g.FillRectangle(dye,x-2,y+16,4,5);
                if(model>0)
                {
                    Brush color=model==1 ? Brushes.Turquoise : model==2 ? Brushes.Gold : Brushes.Plum;
                    g.FillRectangle(ink,x-3,y+16,6,8);
                    g.FillRectangle(color,x-3,y+17,6,5);
                    if(model==2) g.FillRectangle(ink,x-3,y+19,6,1);
                    if(model==3) g.FillRectangle(Brushes.Ivory,x-1,y+17,2,5);
                }
            }
        }
        return sprites;
    }

    // Cell 6 belongs to the carbon rod in the original atlas.
    internal static int BaitIcon(int id) { return id==Fish.Earthworm ? 25 : id; }

    internal static int GearIcon(int id,bool sea)
    {
        int slot=id%Tackle.Slots;
        if(!sea && slot<=Tackle.Reel) return 26+2*(id/Tackle.Slots)+slot;
        return id<6 ? 6+id : 16+id-6;
    }

    // Each model has a marine row and an inland row. Only the sea reel
    // follows the grip. Winders, supports and seat boxes stay on the bank.
    // The software renderer can still be finishing a frame when wallpaper is
    // disabled. Hold the same lock for drawing, decoding and releasing sheets.
    static readonly Bitmap[] sheets=new Bitmap[4];
    static Bitmap seats;
    static Bitmap Sheet(int id)
    {
        return sheets[id] ?? (sheets[id]=Read("rig-"+id+".png"));
    }
    internal static void ReleaseSheets()
    {
        lock(sheets)
        {
            for(int i=0;i<sheets.Length;i++)
            {
                if(sheets[i]!=null) sheets[i].Dispose();
                sheets[i]=null;
            }
            if(seats!=null) seats.Dispose();
            seats=null;
        }
    }
    static void Part(Graphics g,int model,int u,int v,int x,int y,int w,int h)
    {
        lock(sheets) g.DrawImage(Sheet(model),new Rectangle(x,y,w,h),u,v,w,h,GraphicsUnit.Pixel);
    }
    internal static Bitmap Pole(int gear,bool sea)
    {
        var pole=new Bitmap(720,480,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(pole))
        {
            Part(g,Tackle.Model(gear,Tackle.Rod),0,sea ? 0 : 480,0,0,720,480);
            if(sea) Part(g,Tackle.Model(gear,Tackle.Reel),940,300,350,260,200,180);
        }
        return pole;
    }
    internal static void DrawGrip(Graphics g,int gear,bool sea,ImageAttributes tint)
    {
        lock(sheets)
        {
            g.DrawImage(Sheet(Tackle.Model(gear,Tackle.Rod)),new Rectangle(1400,600,520,480),200,sea ? 0 : 480,520,480,GraphicsUnit.Pixel,tint);
            if(sea) g.DrawImage(Sheet(Tackle.Model(gear,Tackle.Reel)),new Rectangle(1550,860,200,180),940,300,200,180,GraphicsUnit.Pixel,tint);
        }
    }
    internal static Bitmap Shore(WaterScene water,bool fishing,int rig)
    {
        bool sea=water==WaterScene.Sea;
        var layer=Read(sea ? "sea-bare.png" : water==WaterScene.Stream ? "stream-bank.png" :
                       water==WaterScene.River ? "estuary-bank.png" : "bare.png");
        if(!fishing) return layer;
        int gear=rig&0x7fff, rest=Tackle.Model(gear,Tackle.Rest), box=Tackle.Model(gear,Tackle.Box);
        using(var g=Graphics.FromImage(layer))
        {
            // Keep the starter box in its local colours. Equipped models
            // use the same finish in every water and retain their old slot IDs.
            int tile=box==0 ? (int)water : 3+box;
            lock(sheets)
            {
                if(seats==null) seats=Read("seats.png");
                g.DrawImage(seats,new Rectangle(1680,140,240,400),tile*400,0,240,400,GraphicsUnit.Pixel);
            }
            if(sea)
            {
                Part(g,rest,940,0,1310,205,200,300);
                Part(g,0,1140,0,1708,400,60,140);
            }
            else
            {
                Part(g,rest,720,480,1320,220,460,320);
                Part(g,Tackle.Model(gear,Tackle.Reel),720,800,1554,430,120,80);
            }
            using(var dishes=Read("bait-dishes.png"))
                g.DrawImage(dishes,new Rectangle(1466,443,96,60),96*(rig>>15),0,96,60,GraphicsUnit.Pixel);
        }
        return layer;
    }
}
