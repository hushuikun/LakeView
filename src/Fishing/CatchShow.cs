using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The catch has already been committed. This window owns only presentation
// resources and never calls into the fishing economy.
internal sealed class CatchShow : Form
{
    readonly CatchFilm film;
    readonly bool sample;
    internal bool ShareRequested {get;private set;}
    Rectangle ShareButton
    {
        get
        {
            int h=Math.Max(34,Math.Min(56,ClientSize.Height/18));
            return new Rectangle(ClientSize.Width-h*5-h/2,h/2,h*5,h);
        }
    }
    readonly Stopwatch clock=new Stopwatch();
    readonly Timer pulse=new Timer {Interval=25};

    internal CatchShow(Landing item,Sky sky,Rectangle screen,bool preview)
    {
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        TopMost=true;
        DoubleBuffered=true;
        BackColor=Color.FromArgb(9,34,46);
        Bounds=screen;
        Text=Ui.S(preview ? "catch.preview" : "catch.landed");
        sample=preview;
        film=new CatchFilm(item,sky,screen.Size,preview);
        pulse.Tick+=delegate {
            if(clock.Elapsed.TotalSeconds>=film.Duration) Close();
            else Invalidate();
        };
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        clock.Start();
        pulse.Start();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        PaintFrame(e.Graphics,clock.Elapsed.TotalSeconds);
    }
    internal void PaintFrame(Graphics graphics,double seconds)
    {
        film.Paint(graphics,ClientSize,seconds);
        if(sample) return;
        var r=ShareButton;
        using(var shade=new SolidBrush(Color.FromArgb(215,12,60,62)))
        using(var font=new Font(Ui.FontName,r.Height*.38f,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var center=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
        {
            graphics.FillRectangle(shade,r);
            graphics.DrawString(Ui.S("share.latest")+"  [S]",font,Brushes.White,r,center);
        }
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(!sample && key==Keys.S) {ShareRequested=true;Close();return true;}
        if(key==Keys.Escape || key==Keys.Space || key==Keys.Enter) { Close();return true; }
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if(e.Button!=MouseButtons.Left) return;
        ShareRequested=!sample && ShareButton.Contains(e.Location);
        Close();
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing && !IsDisposed)
        {
            pulse.Dispose();
            if(film!=null)film.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal sealed class CatchFilm : IDisposable
{
    const int W=480,H=234;
    readonly Bitmap back,body;
    readonly int[] pixels=new int[W*H],frame=new int[W*(H+120)];
    readonly Landing item;
    readonly bool preview;
    readonly Point mouth;
    readonly bool myth;
    readonly double frequency,flex,weight,release,amplitude,phase,coil;
    readonly Color accent;
    internal readonly double Duration;
    // Tail beats per second, flexibility, launch angle and time spent pulling.
    // IDs distinguish species within a family. Mass damps acceleration.
    static readonly double[,] gait={
        {3.6,21,45,.60},{2.7,29,56,.76},{2.9,24,43,.81},{5.6,27,35,.47},
        {2.2,38,63,.86},{3.7,24,39,.57},{4.2,25,48,.62},{5.1,42,65,.54},
        {3.9,52,69,.73},{4.8,30,33,.52}
    };
    internal CatchFilm(Landing fish,Sky sky,Size size,bool sample)
    {
        item=fish; preview=sample;
        int shape=fish.Species.Shape;
        myth=fish.Species.IsMythic;
        weight=Math.Min(1,Math.Sqrt(fish.Grams/11500.0));
        phase=fish.Id*2.39996;
        frequency=gait[shape,0]*(1.10-.29*weight+.09*Math.Sin(phase));
        flex=gait[shape,1]*(1+.09*Math.Cos(phase));
        amplitude=gait[shape,2]+7*Math.Sin(phase);
        release=gait[shape,3]+.34*weight+.06*Math.Cos(phase);
        coil=shape==8 || shape==7 ? 10.8 : 4.6;
        Duration=release+(myth ? 4.0 : 3.12);
        accent=fish.Species.Secret ? Color.FromArgb(255,218,139) : Color.FromArgb(156,247,225);
        double ratio=Math.Min(1,Math.Min(1920.0/size.Width,1200.0/size.Height));
        back=new Bitmap(Math.Max(1,(int)(size.Width*ratio)),Math.Max(1,(int)(size.Height*ratio)),PixelFormat.Format32bppPArgb);
        body=new Bitmap(W,H+120,PixelFormat.Format32bppPArgb);
        try
        {
            using(var g=Graphics.FromImage(back))
            {
                Landscape.Draw(g,back.Size,sky,false);
                g.ResetTransform();
                using(var shade=new LinearGradientBrush(new Rectangle(Point.Empty,back.Size),
                    Color.FromArgb(88,6,25,41),Color.FromArgb(195,3,22,29),90f))
                    g.FillRectangle(shade,0,0,back.Width,back.Height);
            }
            using(var stream=typeof(CatchFilm).Assembly.GetManifestResourceStream("fish.png"))
            using(var atlas=new Bitmap(stream))
            using(var tile=atlas.Clone(new Rectangle(fish.Id%3*W,fish.Id/3*H,W,H),PixelFormat.Format32bppPArgb))
            {
                var data=tile.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
                try { Marshal.Copy(data.Scan0,pixels,0,pixels.Length); }
                finally {tile.UnlockBits(data);}
            }
            // A sailfish's bill extends well beyond its jaw.
            if(fish.Id==Fish.Sailfish) { mouth=new Point(120,60+128); return; }
            // The frontmost opaque lip is the pivot, including downturned
            // carp and eel mouths that sit well away from the plate centre.
            for(int x=0;x<W;x++)
            for(int y=0;y<H;y++)
                if((uint)pixels[y*W+x]>>24>160) {mouth=new Point(x,y+60);return;}
            throw new InvalidOperationException("Missing species illustration");
        }
        catch {Dispose();throw;}
    }
    public void Dispose() { back.Dispose(); body.Dispose(); }

    void Swim(double t,double strength)
    {
        // A wave travels from the rigid skull towards the tail. Shorten the
        // projected spine when the caudal fin sweeps out of the picture plane.
        Array.Clear(frame,0,frame.Length);
        double a=t*frequency*2*Math.PI+phase;
        for(int px=0;px<W;px++)
        {
            double u=Math.Max(0,(px-85)/395.0);
            double beat=Math.Sin(a-coil*u);
            int x=px+(int)(18*u*u*strength*beat*beat);
            if(x>=W) break;
            int top=60+(int)(flex*strength*u*u*beat);
            for(int y=0;y<H;y++) frame[(top+y)*W+px]=pixels[y*W+x];
        }
        var data=body.LockBits(new Rectangle(0,0,W,H+120),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
        try { Marshal.Copy(frame,0,data.Scan0,frame.Length); }
        finally { body.UnlockBits(data); }
    }

    void Splash(Graphics g,float x,float y,double age)
    {
        if(age<-.35 || age>1.74)return;
        for(int k=0;k<4;k++)
        {
            double a=(age+.32-k*.21)/1.4;
            if(a<0 || a>=1)continue;
            float r=(float)(17+247*Math.Pow(a,.65));
            using(var ring=new Pen(Color.FromArgb((int)(193*(1-a)),177,233,246),3-(float)a*2))
                g.DrawEllipse(ring,x-r,y-r*.135f,r*2,.27f*r);
        }
        using(var spray=new Pen(Color.White))
        {
            spray.StartCap=spray.EndCap=LineCap.Round;
            for(int j=0;j<120;j++)
            {
                double s=age+.07-.26*((j*47)%113)/113;
                double vx=Math.Sin(j*37.5+phase)*(90+j%37*6);
                double vy=(250+((j*91)%467))*(.85+.36*weight)-.24*Math.Abs(vx);
                if(s<=0 || s>vy/760) continue;
                float px=x+(float)(vx*(s+.08)),py=y+(float)(s*(760*s-vy));
                spray.Color=Color.FromArgb((int)(213*(1-760*s/vy)),212,246,255);
                spray.Width=1.2f+(j%7)*.59f;
                g.DrawLine(spray,px,py,px+(float)vx*.013f,py+(float)(1520*s-vy)*.013f);
            }
        }
    }
    static void TextAt(Graphics g,string text,float x,float y,float size,Color ink,bool bold)
    {
        using(var font=new Font(Ui.FontName,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(ink))
        using(var shadow=new SolidBrush(Color.FromArgb(ink.A*2/3,0,17,26)))
        using(var format=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
        {
            g.DrawString(text,font,shadow,x+1,y+2,format);
            g.DrawString(text,font,brush,x,y,format);
        }
    }
    internal void Paint(Graphics g,Size size,double t)
    {
        var initial=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode=InterpolationMode.HighQualityBilinear;
        g.DrawImage(back,new Rectangle(Point.Empty,size));
        float scale=Math.Min(size.Width/1280f,size.Height/900f);
        g.TranslateTransform(size.Width*.5f,size.Height*.5f);
        g.ScaleTransform(scale,scale);
        float height=size.Height/scale, surface=height*.197f;
        double a=t-release;
        double pull=Sky.Ease(t/release), rise=Sky.Ease(a/.98), settle=Sky.Ease((a-.32)/1.03);
        double effort=1-.84*settle;
        float entry=(float)(80*Math.Sin(phase+.73));
        float x=(float)(entry+(1-pull)*(121+48*Math.Sin(t*frequency*5+phase))-
            (entry+229+41*weight)*rise+effort*38*Math.Sin(6*a)*pull);
        if(item.Id==Fish.Sailfish) x+=(float)(122*rise);
        float y=(float)(surface-(surface+99)*rise-42*settle-121*Math.Sin(Math.PI*rise)+
            13*Math.Sin(a*6)*settle-12*Math.Sin(pull*Math.PI));
        float angle=(float)(amplitude*(1-settle)+7*settle+Math.Sin(t*frequency*4+phase)*(16*effort)+
            Math.Sin(5*a)*(6-3*settle));
        float zoom=(float)((.58+.49*rise)*(1+weight*.19));
        float lineX=(float)(-210+96*Math.Cos(t*2.3)*effort);
        using(var line=new Pen(Color.FromArgb(220,218,248,251),1.9f))
        {
            float slack=(float)(effort*30*Math.Cos(phase+t*11));
            g.DrawBezier(line,lineX,-height*.51f,lineX+slack,-height*.24f,x+slack,y-106,x,y);
        }
        if(a>0)
        {
            Swim(t,effort);
            var state=g.Save();
            g.SetClip(new RectangleF(-1100,-height,2200,height+surface+3));
            if(myth || settle>.01)
                Landscape.Glow(g,0,-52,521,255,myth ? Color.Turquoise : Color.LightCyan,(int)((myth ? 162 : 76)*settle));
            g.TranslateTransform(x,y);
            g.RotateTransform(angle);
            g.ScaleTransform(zoom,zoom);
            g.DrawImage(body,-mouth.X,-mouth.Y,W,H+120);
            g.Restore(state);
            if(myth)
            {
                using(var star=new Pen(accent,2))
                for(int i=0;i<26;i++)
                {
                    float b=(float)((a*.42+i*.618)%1);
                    float px=(float)(Math.Sin(i*37+phase)*(243+b*144));
                    float py=(float)(Math.Cos(i*37+phase)*168-95*b);
                    float r=(float)(Math.Sin(b*Math.PI)*6*rise);
                    g.DrawLine(star,px-r,py,px+r,py);
                    g.DrawLine(star,px,py-r*1.6f,px,py+r*1.6f);
                }
            }
        }
        Splash(g,entry,surface,a);
        int alpha=(int)(255*Sky.Ease((a-.93)/.45));
        if(alpha>0)
        {
            string rank=preview?"catch.preview":myth?"guide.myth":item.Species.Secret?"guide.secret":"catch.landed";
            TextAt(g,Ui.S(rank),0,146,25,Color.FromArgb(alpha,accent),true);
            TextAt(g,item.Species.Name,0,209,54,Color.FromArgb(alpha,Color.White),true);
            TextAt(g,Fish.Mass(item.Grams),0,274,30,Color.FromArgb(alpha,Color.White),false);
        }
        TextAt(g,Ui.S("catch.skip"),0,height*.5f-44,20,Color.FromArgb(215,235,250,248),false);
        g.Restore(initial);
    }
}
