using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Only use the artwork, weight, water and date. The free-form Place string
// can contain the player's city and is deliberately excluded from the card.
internal static class CatchCard
{
    static Color C(int rgb) {return Color.FromArgb(255,Color.FromArgb(rgb));}
    static void Label(Graphics g,string text,int x,int y,int width,int height,int size,Color color,bool bold,bool right=false)
    {
        using(var brush=new SolidBrush(color))
        using(var format=new StringFormat {Alignment=right ? StringAlignment.Far : StringAlignment.Near,
            LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
        {
            for(int pt=size;pt>=14;pt-=2)
            using(var font=new Font(Ui.FontName,pt,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel))
            {
                if(g.MeasureString(text,font).Width>width && pt>14) continue;
                g.DrawString(text,font,brush,new RectangleF(x,y,width,height),format);
                break;
            }
        }
    }
    static void SkyLine(Graphics g,WaterScene water,bool night,Color ridge)
    {
        var random=new Random(202612+(int)water);
        using(var glow=new SolidBrush(Color.FromArgb(35,255,247,192)))
        using(var sun=new SolidBrush(night ? C(0xffefc1) : C(0xfff4cb)))
        {
            g.FillEllipse(glow,790,57,270,270);
            g.FillEllipse(glow,819,86,212,212);
            g.FillEllipse(sun,850,117,150,150);
            if(night)
            {
                for(int i=0;i<95;i++)
                {
                    int x=random.Next(1200),y=random.Next(96,354),r=random.Next(1,5);
                    g.FillEllipse(sun,x,y,r,r);
                }
                for(int i=0;i<3;i++)
                {
                    var point=new Point(125+i*148,199-i%2*41);
                    using(var streak=new LinearGradientBrush(point,new Point(point.X+130,point.Y-61),sun.Color,Color.Transparent))
                    using(var pen=new Pen(streak,3)) g.DrawLine(pen,point.X,point.Y,point.X+130,point.Y-61);
                    g.FillEllipse(sun,point.X-4,point.Y-4,8,8);
                }
            }
        }
        int horizon=water==WaterScene.Sea ? 406 : 461;
        for(int layer=0;layer<3;layer++)
        using(var ink=new SolidBrush(Color.FromArgb(70+layer*64,ridge)))
        {
            var path=new Point[123];
            double noise=0;
            for(int i=0;i<=120;i++)
            {
                double u=i/120.0, end=Math.Pow(Math.Abs(u-.5)*2,1.65);
                noise=noise*.78+random.NextDouble()*15-7;
                double height=water==WaterScene.Sea ? 49*end :
                    136+end*132-layer*47+45*Math.Sin(13*u+layer*2)+25*Math.Cos(27*u+layer);
                int y=Math.Min(horizon,(int)(horizon-height+noise));
                path[i]=new Point(i*10,y);
                if(water==WaterScene.Stream && layer>0 && end>.31)
                {
                    int h=random.Next(22,89);
                    for(int k=0;k<3;k++)
                    {
                        int w=(int)(h*(.11+.045*k)),b=y-h+(int)(h*(.46+.28*k));
                        g.FillPolygon(ink,new[]{new Point(i*10-w,b),new Point(i*10,b-h/2),new Point(i*10+w,b)});
                    }
                }
            }
            path[121]=new Point(1200,horizon); path[122]=new Point(0,horizon);
            g.FillPolygon(ink,path);
        }
        using(var ink=new SolidBrush(ridge))
        using(var edge=new Pen(ridge,6))
        {
            if(water==WaterScene.Sea)
            {
                g.FillPolygon(ink,new[]{new Point(1040,395),new Point(1056,257),new Point(1084,257),new Point(1100,395)});
                g.FillRectangle(ink,1041,255,58,11);
                g.FillRectangle(ink,1050,223,40,32);
                g.FillRectangle(Brushes.Cornsilk,1056,228,28,20);
                g.FillPolygon(ink,new[]{new Point(1044,223),new Point(1070,202),new Point(1096,223)});
            }
            if(water==WaterScene.River)
            {
                g.FillRectangle(ink,0,341,1200,10);
                for(int x=105;x<=1200;x+=330)
                {
                    g.FillRectangle(ink,x,194,12,274);
                    g.DrawBezier(edge,x+6,194,x+100,369,x+230,369,x+336,194);
                    for(int k=0;k<5;k++) g.DrawLine(edge,x+6,194,x+18+k*25,341);
                }
            }
        }
        using(var lake=new LinearGradientBrush(new Rectangle(0,horizon,1200,640-horizon),
            Color.FromArgb(148,ridge),ridge,90f))
            g.FillRectangle(lake,0,horizon,1200,640-horizon);
        for(int i=0;i<145;i++)
        {
            int x=random.Next(-30,1200),y=random.Next(horizon,632);
            using(var pen=new Pen(Color.FromArgb(random.Next(14,72),255,252,202),random.Next(1,4)))
                g.DrawLine(pen,x,y,x+random.Next(8,102),y);
        }
    }

    internal static Bitmap Render(Landing item,Bitmap plates)
    {
        var card=new Bitmap(1200,900,PixelFormat.Format24bppRgb);
        try
        {
            var fish=item.Species;
            bool night=fish.IsMythic;
            Color accent=night ? C(0x233057) : item.Scene==WaterScene.Sea ? C(0x155773) :
                item.Scene==WaterScene.Stream ? C(0x215946) : item.Scene==WaterScene.River ? C(0x394f68) : C(0x15575b);
            Color paper=C(0xfffaee), muted=C(0x526964), ink=C(0x123c40);
            using(var g=Graphics.FromImage(card))
            using(var sky=new LinearGradientBrush(new Rectangle(0,0,1200,642),
                night ? C(0x101836) : fish.Secret ? C(0xf2a372) : C(0x83ced2),
                night ? C(0x6171ab) : C(0xffe9b4),90f))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.Clear(paper);
                g.FillRectangle(sky,0,0,1200,640);
                SkyLine(g,item.Scene,night,accent);
                var top=night ? paper : ink;
                using(var pen=new Pen(top,5))
                    for(int i=0;i<3;i++) g.DrawBezier(pen,57+i*4,50+10*i,72,34+10*i,95,68+10*i,115-i*4,50+10*i);
                Label(g,Ui.S("app.name"),131,24,580,70,32,top,true);
                Label(g,Ui.S("share.record"),726,24,420,70,25,top,true,true);
                using(var shadow=new SolidBrush(Color.FromArgb(48,5,26,36)))
                    g.FillEllipse(shadow,298,570,604,23);
                if(fish.Secret && !night)
                {
                    using(var ray=new Pen(paper,3))
                    foreach(var sparkle in new[]{new Point(151,243),new Point(193,188),new Point(1013,478)})
                    {
                        g.DrawLine(ray,sparkle.X-11,sparkle.Y,sparkle.X+11,sparkle.Y);
                        g.DrawLine(ray,sparkle.X,sparkle.Y-18,sparkle.X,sparkle.Y+18);
                    }
                }
                using(var tile=plates.Clone(new Rectangle(item.Id%3*480,item.Id/3*234,480,234),PixelFormat.Format32bppArgb))
                    g.DrawImage(tile,new Rectangle(176,154,848,414));
                using(var band=new SolidBrush(fish.Secret ? C(0xd99e4e) : C(0x47a793)))
                    g.FillRectangle(band,0,634,1200,7);
                Label(g,Ui.S(night?"guide.myth":fish.Secret?"guide.secret":"share.common"),57,656,640,43,25,muted,true);
                Label(g,fish.Name,52,694,796,87,62,ink,true);
                Label(g,Ui.S("share.mass"),865,656,279,43,25,muted,true,true);
                Label(g,Fish.Mass(item.Grams),837,694,311,87,54,accent,true,true);
                using(var line=new Pen(C(0xdadfce),2)) g.DrawLine(line,60,793,1140,793);
                var water=Enum.IsDefined(typeof(WaterScene),item.Scene) ? item.Scene : WaterScene.Lake;
                Label(g,Ui.S("share.where")+"   /   "+SceneOptions.WaterNames[(int)water],57,807,553,64,28,muted,false);
                string date=item.At>0 && item.At<=253402214399999L ?
                    DateTimeOffset.FromUnixTimeMilliseconds(item.At).ToLocalTime().ToString("yyyy.MM.dd") : "—";
                Label(g,Ui.S("share.date")+"   /   "+date,625,807,520,64,28,muted,false,true);
            }
            return card;
        }
        catch { card.Dispose();throw; }
    }
}

internal sealed partial class FishDialog
{
    Bitmap card;
    Landing shared;
    void CloseShare()
    {
        if(card!=null) card.Dispose();
        card=null;shared=null;
        confirm=null;focus=-1;keyboardTarget=null;until=0;hits.Clear();
    }
    internal void Share(Landing item)
    {
        CloseShare();
        if(item!=null)
        {
            shared=item;
            card=CatchCard.Render(item,plates);
        }
        Invalidate();
    }
    void Export(bool copy)
    {
        if(card==null) return;
        try
        {
            if(copy)
            {
                Clipboard.SetImage(card);
                Say(Ui.S("share.copied"));
            }
            else using(var dialog=new SaveFileDialog { Title=Ui.S("share.save"),DefaultExt="png",
                AddExtension=true,Filter="PNG (*.png)|*.png",RestoreDirectory=true,OverwritePrompt=true,
                FileName="FourSeasonsFishing-"+shared.Species.Name+"-"+shared.At+".png" })
            {
                var current=card;
                if(dialog.ShowDialog(this)!=DialogResult.OK || current!=card) return;
                card.Save(dialog.FileName,ImageFormat.Png);
                Say(Ui.S("share.saved"));
            }
        }
        catch(Exception error)
        {
            if(!(error is IOException || error is ExternalException || error is UnauthorizedAccessException ||
                error is System.Threading.ThreadStateException || error is ArgumentException)) throw;
            Say(Ui.S("share.error"));
        }
        Invalidate();
    }
    void SharePanel()
    {
        Box(28,92,808,482,White,16);
        g.DrawImage(card,44,111,592,444);
        T(Ui.S("share.title"),652,147,165,50,21,Ink,true,1);
        T(Ui.S("share.hint"),657,193,155,112,14,Muted,false,1,true);
        ButtonAt(Ui.S("share.copy"),655,321,158,delegate{Export(true);},true);
        ButtonAt(Ui.S("share.save"),655,371,158,delegate{Export(false);});
        ButtonAt(Ui.S("share.back"),655,447,158,delegate{Share(null);});
    }
}
