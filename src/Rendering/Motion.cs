using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

internal sealed class Motion
{
    internal enum Visitor { None, Flock, Ducks, Fireflies, LeapingFish }
    private readonly Random random;
    private readonly double[] noise = new double[2048];
    internal Visitor Current { get; private set; }
    private double start, duration, next;
    private int count, direction;
    private float height;
    internal bool Enabled = true;
    internal double WishAge=Double.PositiveInfinity;
    internal int WishSeed;
    internal bool Wishing { get { return WishAge>=0 && WishAge<2.25; } }

    internal Motion(int seed)
    {
        random = new Random(seed);
        for (int i = 0; i < noise.Length; ++i) noise[i] = random.NextDouble();
        next = 2 + random.NextDouble() * 4;
    }

    internal void Begin(Visitor kind, double now)
    {
        Current = kind;
        start = now;
        duration = kind == Visitor.Flock ? 18 + random.Next(9) : 29 + random.Next(17);
        count = kind == Visitor.Flock ? random.Next(3, 8) : random.Next(2, 5);
        direction = random.Next(2) == 0 ? 1 : -1;
        height = random.Next(48, 120);
        if (kind==Visitor.LeapingFish) StartLeap();
    }

    internal void Update(double now, Sky sky)
    {
        if (Current != Visitor.None && (!Enabled || now >= start + duration))
        {
            Current = Visitor.None;
            next = now + random.Next(19, 61);
        }
        if (!Enabled || Current != Visitor.None || now < next) return;
        bool wet = Falling(sky);
        if (!wet && random.Next(5)==0) { Begin(Visitor.LeapingFish,now); return; }
        if (sky.Light < 0.28)
            Begin(!wet && random.Next(4) != 0 ? Visitor.Fireflies : Visitor.Ducks, now);
        else
            Begin(random.Next(3) < (wet ? 2 : 1) ? Visitor.Ducks : Visitor.Flock, now);
    }

    internal static bool Falling(Sky sky)
    {
        return sky.Weather != null && (sky.Weather.Rain || sky.Weather.Snow);
    }

    // Only the water and active wildlife need to repaint in dry weather.
    internal Rectangle Dirty(Size size, Sky sky)
    {
        if (Falling(sky) || Wishing) return new Rectangle(Point.Empty, size);
        return Rectangle.FromLTRB(0, (int)(size.Height * (Current == Visitor.Flock ? 0 : sky.Water==WaterScene.Stream ? .48 : .53)),
            size.Width, Current == Visitor.Fireflies ? size.Height : (int)Math.Ceiling(size.Height * 0.82));
    }

    // Match channelY in Lake.frag. Progress is projected along the
    // channel, not screen x: leaves first advance towards the viewer.
    internal static PointF StreamPoint(double s)
    {
        double r=Math.Max(0,1-Math.Max(0,s)/.36);
        double y=.54+Math.Min(0,s)*1.25+.15*(1-r*r*r)-.017*Sky.Ease((s-.52)/.29);
        return new PointF((float)(1000*(.19+s-.8*(y-.54))),(float)(420*y));
    }

    internal static float Channel(double x)
    {
        double lo=0,hi=1;
        for(int i=0;i<10;i++)
        {
            double mid=(lo+hi)*.5;
            if(StreamPoint(mid).X<x*1000)lo=mid;else hi=mid;
        }
        return StreamPoint((lo+hi)*.5).Y;
    }

    internal static bool Passing(Sky sky,double t)
    {
        if(sky.Water==WaterScene.River) return t%263<100;
        return sky.Water==WaterScene.Stream && t%38<23;
    }

    internal static PointF Passage(Sky sky,double t)
    {
        if(sky.Water==WaterScene.River)
        {
            double u=t%263/100;
            return new PointF((float)(1095-1180*u),(float)(274-6*u));
        }
        var point=StreamPoint(-.021+.883*(t%38/23));
        point.X+=1.6f*(float)Math.Sin(t*.62);
        return point;
    }

    const float HullStretch=1.24f;
    static float ShipScale(double t)
    {
        return 1.8f*(float)(1.01-.28*(t%263/100));
    }

    // Include the mast, bow spray, waterline reflection and fading prop wash.
    static RectangleF ShipBounds(PointF point,double t)
    {
        float h=ShipScale(t),w=h*HullStretch;
        return new RectangleF(point.X-36*w,point.Y-16*h,86*w,22.5f*h);
    }

    static void DrawPassage(Graphics g,Sky sky,double t)
    {
        var point=Passage(sky,t);
        var saved=g.Save();
        g.TranslateTransform(point.X,point.Y);
        bool ship=sky.Water==WaterScene.River;
        double u=ship ? t%263/100 : t%38/23;
        int opacity=(int)(255*Sky.Ease(9*Math.Min(u,1-u)));
        double light=.24+.76*sky.Light;
        using(var brush=new SolidBrush(Color.FromArgb(opacity,36,52,59)))
        using(var wake=new Pen(Color.FromArgb(opacity/3,196,217,208),.65f))
        {
            if(ship)
            {
                float scale=ShipScale(t);
                g.ScaleTransform(-HullStretch*scale,scale);
                // Bow spray, two diverging stern wakes and a broken propeller trail.
                wake.Width=.63f;
                for(int i=0;i<16;i++) {
                    float r=(float)((t*.68+i/16.0)%1);
                    float x=-29-20*r;
                    wake.Color=Color.FromArgb((int)(opacity*(1-r)*(.13+.81*light)),197,224,218);
                    float spread=1.1f+4.85f*r+.24f*(float)Math.Sin(3*t+11*r);
                    g.DrawLine(wake,x,spread,x+4,spread-.4f);
                    g.DrawLine(wake,x,-spread*.63f,x+4,-spread*.63f+.25f);
                    g.DrawLine(wake,x,(float)Math.Sin(i*13+t)*r,x+6,0);
                }
                // Broken bow wave curls back along the hull.
                for(int i=0;i<10;i++){
                    float r=(float)((t*.54+i*.1)%1);
                    float y=1.05f+3.6f*r+.26f*(float)Math.Sin(9*r+2*t);
                    float x=30-45*r;
                    wake.Color=Color.FromArgb((int)(opacity*(1-r)*(.16+.48*light)),212,232,230);
                    g.DrawLine(wake,x,y,x-4,y+.27f);
                }
                g.FillPolygon(brush,new[]{new PointF(-33,-5),new PointF(26,-5),new PointF(36,-6),
                    new PointF(30,-.4f),new PointF(23,1),new PointF(-30,0)});
                brush.Color=Color.FromArgb(opacity,(int)(176*light),(int)(66*light),(int)(44*light));
                g.FillRectangle(brush,-30,-1.8f,59,1.55f);
                brush.Color=Color.FromArgb(opacity/2,12,27,36);
                for(int j=0;j<9;j++)g.FillEllipse(brush,-26+j*6.5f,-4.3f,.95f,1.2f);
                brush.Color=Color.FromArgb((int)(opacity*light*.64),198,207,194);
                g.FillRectangle(brush,-31,-5.35f,60,.36f);
                for(int i=0;i<5;i++){
                    float x=-13+i*8;
                    int tint=i==1 || i==4 ? 158 : 62;
                    brush.Color=Color.FromArgb(opacity,(int)(tint*light),(int)((92+i*7)*light),(int)((151-i*19)*light));
                    g.FillRectangle(brush,x,-8,7.7f,3.4f);
                    brush.Color=Color.FromArgb(opacity/2,15,32,44);
                    g.FillRectangle(brush,x+6.95f,-8,.75f,3.4f);
                    g.FillRectangle(brush,x,-5,7.7f,.4f);
                    brush.Color=Color.FromArgb((int)(opacity*.52*light),203,208,184);
                    g.FillRectangle(brush,x,-8,7.7f,.5f);
                    for(int k=1;k<4;k++)g.FillRectangle(brush,x+1.8f*k,-7.5f,.34f,2.5f);
                }
                brush.Color=Color.FromArgb(opacity,(int)(228*light),(int)(223*light),(int)(192*light));
                g.FillRectangle(brush,-29,-11,15,6);
                g.FillRectangle(brush,-25,-16,.44f,6);
                g.FillRectangle(brush,-27,-14.65f,5,.35f);
                g.FillRectangle(brush,-23,-15.3f,.32f,2.6f);
                g.FillRectangle(brush,-30,-8.2f,17,.35f);
                g.FillRectangle(brush,30,-9,.6f,5);
                g.FillRectangle(brush,-32,-6,62,.55f);
                brush.Color=Color.FromArgb(opacity,33,51,58);
                g.FillRectangle(brush,-30,-12,17,1);
                g.FillRectangle(brush,-32,-10,2,5);
                for(int j=0;j<4;j++)g.FillRectangle(brush,-28+3.5f*j,-10,2.6f,1.8f);
                // Raised bridge, aft funnel and handrail along the foredeck.
                brush.Color=Color.FromArgb(opacity,(int)(161*light),(int)(167*light),(int)(151*light));
                g.FillRectangle(brush,-26,-13.4f,8,1.5f);
                g.FillRectangle(brush,-32,-11.4f,2,1.5f);
                g.FillRectangle(brush,24,-7.6f,8,.45f);
                for(int j=0;j<4;j++)g.FillRectangle(brush,24+j*2.5f,-7.5f,.36f,2.3f);
                brush.Color=Color.FromArgb((int)(opacity*.67*(1-sky.Light)),255,190,106);
                g.FillRectangle(brush,-21,-10,2.4f,1.5f);
                wake.Color=Color.FromArgb((int)(opacity*.55*light),225,236,223);
                g.DrawLine(wake,33,-2,28,1);
                g.DrawLine(wake,28,1,20,1.7f);
                brush.Color=Color.FromArgb(opacity,255,201,109);
                g.FillEllipse(brush,-25.4f,-16,1.3f,1.1f);
                // Short, staggered fragments of hull and cabin reflection.
                for(int row=0;row<5;row++)
                for(int j=0;j<9;j++)
                {
                    double phase=t*2.2+row*4.7+j*1.71;
                    float x=-30+j*6.3f+1.6f*(float)Math.Cos(phase*.71);
                    float y=1+row*.98f+.44f*(float)Math.Sin(phase);
                    int a=(int)(opacity*(.38-.065*row)*(.8+.2*Math.Cos(phase)));
                    brush.Color=row==1 ? Color.FromArgb(a,112,54,44) : Color.FromArgb(a,21,42,54);
                    g.FillEllipse(brush,x,y,7+2*(float)Math.Sin(phase*.63),1.07f);
                }
            }
            else
            {
                for(int i=0;i<3;i++) {
                    float x=i*6-7,y=(float)(i*1.4+Math.Sin(t*2+i));
                    g.DrawEllipse(wake,x-2,y-1,6,2);
                    brush.Color=Color.FromArgb(opacity,(int)((182+48*sky.Autumn)*light),(int)((153-51*sky.Autumn)*light),35);
                    g.FillEllipse(brush,x,y-1,3.4f,1.6f);
                }
            }
        }
        g.Restore(saved);
    }

    private float JumpOrigin(Sky sky)
    {
        if(sky.Water==WaterScene.Stream) return 777+((int)jumpX%117)-direction*range*.5f;
        if(sky.Water==WaterScene.River && jumpX<730) return 730;
        return jumpX;
    }

    private float DuckOffset(Sky sky,double progress)
    {
        if(sky.Water==WaterScene.Stream) return (direction>0 ? 291 : -202)-(float)(100*progress);
        if(sky.Water==WaterScene.River) return direction>0 ? 47 : -148;
        return 0;
    }

    // The near lane stays in open water, left of the line and landing site.
    // These coordinates are in the same mirrored space as the duck sprites.
    private PointF DuckLead(Sky sky,double p)
    {
        float x=(float)((direction>0 ? 190 : 690)+185*p)+DuckOffset(sky,p);
        float y=244+height/10;
        if(sky.Water==WaterScene.Stream)y+=42;
        if(sky.Water==WaterScene.River)y+=66+9*(float)Math.Sin(Math.PI*p);
        return new PointF(x,y);
    }

    // Bounds of CPU artwork in the GPU overlay. The rain streaks and flakes
    // have their own batch. Keep room for antialiasing and reflected wakes.
    internal Rectangle OverlayBounds(Size size,Sky sky,double t,Pose pose)
    {
        if(Wishing) return new Rectangle(Point.Empty,size);
        RectangleF area=RectangleF.Empty;
        if(sky.Weather!=null && sky.Weather.Rain)
            area=sky.Water==WaterScene.Stream ? new RectangleF(178,225,568,125) : new RectangleF(198,225,548,125);
        if(Passing(sky,t))
        {
            var point=Passage(sky,t);
            var rectPass=sky.Water==WaterScene.River ? ShipBounds(point,t)
                                                    : new RectangleF(point.X-13,point.Y-5,29,14);
            area=area.IsEmpty ? rectPass : RectangleF.Union(area,rectPass);
        }
        if(Casting)
        {
            var end=pose.RodEnd;
            var foot=pose.Foot;
            var cast=RectangleF.FromLTRB((Math.Min(end.X,foot.X)-60)*1000/1920,
                (Math.Min(end.Y,foot.Y)-64)*420/1080,(Math.Max(end.X,foot.X)+60)*1000/1920,
                (Math.Max(end.Y,foot.Y)+68)*420/1080);
            area=area.IsEmpty ? cast : RectangleF.Union(area,cast);
        }
        if(Enabled && Current!=Visitor.None)
        {
            double p=(t-start)/duration;
            RectangleF animal;
            switch(Current)
            {
                case Visitor.Flock:
                    animal=new RectangleF((float)(-30+p*1210)-190,height-60,220,120);
                    break;
                case Visitor.Ducks:
                    var lead=DuckLead(sky,p);
                    animal=sky.Water==WaterScene.River ? new RectangleF(lead.X-89,lead.Y-19,109,31)
                                                      : new RectangleF(lead.X-100,lead.Y-22,125,36);
                    break;
                case Visitor.Fireflies: animal=new RectangleF(0,322,1000,98);break;
                default:
                    animal=new RectangleF((JumpOrigin(sky)+direction*range*.5f-270)*1000/1920,176,285,166);
                    break;
            }
            if(direction<0 && Current!=Visitor.LeapingFish) animal.X=1000-animal.Right;
            area=area.IsEmpty ? animal : RectangleF.Union(area,animal);
        }
        if(area.IsEmpty) return Rectangle.Empty;
        var rect=Rectangle.FromLTRB((int)Math.Floor(area.Left*size.Width/1000)-2,
            (int)Math.Floor(area.Top*size.Height/420)-2,(int)Math.Ceiling(area.Right*size.Width/1000)+2,
            (int)Math.Ceiling(area.Bottom*size.Height/420)+2);
        rect.Intersect(new Rectangle(Point.Empty,size));
        // A flock exactly tangent to a viewport edge can produce a zero-width
        // intersection with a nonzero origin. Rectangle.IsEmpty misses it.
        return rect.Width>0 && rect.Height>0 ? rect : Rectangle.Empty;
    }

    // Perspective scale increases linearly along the deck. Exponential
    // screen travel keeps the world speed constant as a car approaches.
    internal static double BridgeCar(double t,bool approaching)
    {
        double phase=approaching ? (t+1)%27/18 : (t+12)%39/21;
        if(phase>=1)return -100;
        double scale=.24*Math.Pow(8.9,approaching ? phase : 1-phase);
        return 946+(scale-.24)/.00168;
    }

    static void BridgeTraffic(Graphics g,Sky sky,double t)
    {
        var saved=g.Save();
        g.ScaleTransform(1000f/2048,420f/1152);
        for(int i=0;i<2;i++)
        {
            float x=(float)BridgeCar(t,i==0);
            if(x<0)continue;
            float k=.24f+.00168f*(x-946), y=606-61*k;
            g.FillRectangle(i==0 ? Brushes.SlateGray : Brushes.DarkSlateGray,x-6*k,y-3*k,12*k,3*k);
            g.FillRectangle(Brushes.DarkSlateGray,x-3*k,y-4*k,6*k,1*k);
            if(sky.Light<.65)g.FillEllipse(i==0 ? Brushes.LemonChiffon : Brushes.OrangeRed,
                x+(i==0 ? 4 : -6)*k,y-2.6f*k,2*k,1.6f*k);
        }
        g.Restore(saved);
    }

    internal void Draw(Graphics g, Size size, Sky sky, double t, bool gpu = false, bool particles = true)
    {
        var state = g.Save();
        g.ScaleTransform(size.Width / 1000f, size.Height / 420f);
        float aspect = size.Width * 0.42f / size.Height;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var storm = Storm.At(sky.Weather,t);
        bool thunder = sky.Weather != null && sky.Weather.weather_code >= 95;
        if(Wishing) WishingStars.Draw(g,WishAge,WishSeed);
        if (!gpu && thunder)
        {
            using(var wash = new LinearGradientBrush(new Rectangle(0,0,1000,420),
                Color.FromArgb(152,8,17,39),Color.FromArgb(61,12,31,53),90f))
                g.FillRectangle(wash,0,0,1000,420);
            if (storm.Flash>.002)
            {
                float x=(float)storm.X*1000;
                Landscape.Glow(g,x,95,248,191,Color.LightSteelBlue,(int)(130*storm.Flash));
                Landscape.Glow(g,x,298,118,35,Color.LightCyan,(int)(76*storm.Flash));
                var local=g.Save();
                g.TranslateTransform(x-187.5f,5);
                g.ScaleTransform(1000f/2048f, .245f);
                storm.PaintChannel(g,storm.Flash);
                g.Restore(local);
            }
        }
        if (!gpu && sky.Water==WaterScene.River) BridgeTraffic(g,sky,t);
        if (!gpu) using (var shimmer = new Pen(Color.White, 0.56f))
        {
            for (int i = 0; i < 125; ++i)
            {
                double phase = t * (0.8 + noise[i]) + i * 2.4;
                float x = (float)(230 + 488 * noise[i + 140] + 3 * Math.Sin(phase));
                float y = (float)(232 + 90 * noise[i + 290]);
                if(sky.Water==WaterScene.Stream) {
                    var point=StreamPoint(.054+.75*noise[i+140]+.021*((phase+Math.PI)%(2*Math.PI)-Math.PI));
                    x=point.X;
                    y=point.Y+(float)(noise[i+290]-.5)*18;
                }
                if(sky.Water==WaterScene.River)
                {
                    // Drift downstream and wrap only when the glint has faded out.
                    x=150+660*(float)noise[i+140]-22*(float)((phase+Math.PI)%(2*Math.PI)-Math.PI);
                    y+=19;
                }
                if(sky.Water==WaterScene.Sea) y+=3*(float)Math.Sin(.94*t+x*.027+i);
                shimmer.Color = Color.FromArgb((int)((34 + sky.Light * 38) * (1 + Math.Cos(phase))), 255, 250, 219);
                g.DrawLine(shimmer, x, y, x + 1 + 10 * (float)noise[i + 445], y);
            }
        }
        if(Passing(sky,t)) DrawPassage(g,sky,t);
        if (!gpu || Casting) FloatOnLake(g, sky, t, gpu);
        if (sky.Weather != null && sky.Weather.Rain)
        {
            using (var ring = new Pen(Color.White, 0.4f))
            for (int i = 0; i < (thunder ? 90 + (int)(39*storm.Gust) : 68); ++i)
            {
                double wave = t * (0.48 + noise[i + 40] * 0.75) + noise[i];
                int sample = (int)(wave % (thunder ? 1880 : 1960)) + i;
                float x = 215 + (float)noise[sample] * 513;
                float y = 236 + (float)noise[sample + 11] * 84;
                if(sky.Water==WaterScene.Stream) {
                    var point=StreamPoint(.065+.57*noise[sample]);
                    x=point.X;
                    y=point.Y+(float)(noise[sample+11]-.5)*24;
                }
                if(sky.Water==WaterScene.River) y+=16;
                float age = (float)(wave % 1);
                float radius = (1 + age * 6) * (y - 204) / 105;
                ring.Color = Color.FromArgb((int)((69+60*sky.Light) * (1 - age) * (1 - age)), 238, 249, 252);
                g.DrawEllipse(ring, x - radius, y - radius * 0.22f, 2 * radius, radius * 0.44f);
            }
        }
        double p = duration > 0 ? (t - start) / duration : 0;
        if (Enabled && Current==Visitor.LeapingFish) Jump(g,t,sky);
        else if (Enabled && Current != Visitor.None)
        {
            var local = g.Save();
            if (direction < 0) { g.TranslateTransform(1000, 0); g.ScaleTransform(-1, 1); }
            if (Current == Visitor.Flock) Flock(g, t, p, aspect, sky.Light);
            if (Current == Visitor.Ducks)
            {
                Ducks(g,t,p,aspect,sky);
            }
            if (Current == Visitor.Fireflies) Fireflies(g, t, p, aspect);
            g.Restore(local);
        }
        if (particles && Falling(sky)) Precipitation(g, t, aspect, sky.Weather, storm);
        g.Restore(state);
    }

    // Projected from the same seated camera as the rod in shore.py.
    internal static readonly PointF Tip = new PointF(1219,748);
    static double Range(WaterScene water)
    {
        switch(water)
        {
            case WaterScene.Stream: return 7.75;
            case WaterScene.River: return 7.95;
            case WaterScene.Sea: return 11.6;
            default: return 8.2;
        }
    }
    internal static PointF Bobber(Sky sky, double t)
    {
        double wave=Math.Sin(2.4*t)+.46*Math.Sin(3.81*t);
        bool storm=sky.Weather!=null && sky.Weather.weather_code>=95;
        double z=Range(sky.Water), x=sky.Water==WaterScene.Sea ? 1.03 : .86;
        return new PointF((float)(960+1080*x/z+2.2*Math.Sin(.91*t)),
            (float)(572.4+1188/z+wave*(1.05+.45*sky.Wind+(storm ? .74 : 0))));
    }

    internal bool Fishing=true;
    internal int Gear, Bait, FloatIndex;
    internal int Rig { get { return Fishing ? (Bait<<15)|(Gear & ~Tackle.Mask(Tackle.Probe)) : 0; } }
    internal int FloatRow { get { return Tackle.Model(Gear,Tackle.Probe); } }
    internal int SpriteRow(Sky sky) { return FloatRow+(sky.Water==WaterScene.Sea ? 4 : 0); }
    internal double BiteAge=-1, Pull=1;
    internal int BiteSeed;
    internal bool LineOut=true;
    internal double CastAge=-1;
    internal const double Release=.74, Impact=1.54, CastDuration=2.72;
    internal bool Casting { get { return Fishing && LineOut && BiteAge<0 && CastAge>=0 && CastAge<CastDuration; } }
    internal static readonly PointF Grip=new PointF(1710,944);
    internal struct Pose
    {
        internal PointF Foot, Hand;
        internal float Depth, Lean, Tension, Wake, Bend, Angle, Tilt;
        internal PointF RodEnd
        {
            get
            {
                double c=Math.Cos(Angle),s=Math.Sin(Angle);
                float x=Tip.X-Grip.X,y=Tip.Y+Bend-Grip.Y;
                return new PointF(Hand.X+(float)(x*c-y*s),Hand.Y+(float)(y*c+x*s));
            }
        }
    }
    // Lift clear of both rests, then load the tip as the hand reverses direction.
    // The residual vibration dies out before the blank returns to its supports.
    static void Swing(ref Pose p,double age)
    {
        double up=Sky.Ease(age/.52), forward=Sky.Ease((age-.49)/.36), rest=Sky.Ease((age-1.03)/.91);
        double raised=up-rest, pulse=Math.Max(0,age-.68);
        p.Hand=new PointF(Grip.X+(float)(32*up-55*forward+23*rest),Grip.Y-(float)(85*raised+24*(forward-rest)));
        p.Angle=(float)(.67*up-.35*forward-.32*rest);
        p.Bend=(float)((33*Math.Sin(Math.PI*up)-47*Math.Sin(Math.PI*forward)+
            29*Math.Exp(-5*pulse)*Math.Sin(21*pulse))*(1-rest));
    }
    static PointF Pendant(Pose p,double age)
    {
        var tip=p.RodEnd;
        double extend=Sky.Ease(age/.36);
        return new PointF(tip.X+(float)(extend*(18-80*Sky.Ease((age-.48)/.26))),
            tip.Y+(float)(extend*(176-16*Sky.Ease((age-.53)/.21))));
    }
    static void Throw(ref Pose p,double age,double far)
    {
        Swing(ref p,age);
        if(age<Release)
        {
            p.Foot=Pendant(p,age);
            p.Tilt=(float)(-.12*Sky.Ease(age/.4)+.57*Sky.Ease((age-.5)/.24));
            return;
        }
        if(age<Impact)
        {
            // Project a ballistic flight in metres through the same camera as shore.py.
            var pose=new Pose();
            Swing(ref pose,Release);
            var start=Pendant(pose,Release);
            const double near=4.4, focal=1080, horizon=572.4;
            double u=(age-Release)/(Impact-Release),z=near+(far-near)*u;
            double x=(start.X-960)*near*(1-u)+(p.Foot.X-960)*far*u;
            double y=(start.Y-horizon)*near*(1-u)+(p.Foot.Y-horizon)*far*u-
                .5*9.81*focal*(age-Release)*(Impact-age);
            p.Foot=new PointF(960+(float)(x/z),(float)(horizon+y/z));
            p.Tilt=(float)(.45+.84*Sky.Ease(u));
            return;
        }
        double dt=age-Impact;
        p.Wake=(float)(dt/(CastDuration-Impact));
        p.Depth=(float)(21*Math.Exp(-4.1*dt)*Math.Sin(17*dt));
        p.Tilt=(float)(1.29*Math.Exp(-5.2*dt)*Math.Cos(11*dt));
    }
    // Step response of an underdamped spring. Each short tug has a release,
    // so the float resurfaces with a small overshoot, then settles.
    static double Spring(double seconds,double drag,double speed)
    {
        if(seconds<=0) return 0;
        return 1-Math.Exp(-drag*seconds)*(Math.Cos(speed*seconds)+drag/speed*Math.Sin(speed*seconds));
    }
    internal Pose FloatPose(Sky sky,double t)
    {
        var p=new Pose { Hand=Grip, Foot=Bobber(sky,t), Lean=(float)(.049*Math.Sin(t*2.4)+.03*sky.Wind), Wake=-1 };
        if(Casting) { Throw(ref p,CastAge,Range(sky.Water)); return p; }
        if(!Fishing || BiteAge<0 || BiteAge>=FishingGame.WindowSeconds) return p;
        double a=BiteAge, down=0,slide=0,lean=0,force=0;
        double k=BiteSeed*.731;
        // Evaluate only the impulses that can still affect the spring. The same
        // bite age gives the same force after a restart or on a second display.
        int first=Math.Max(0,(int)((a-5.2)/1.57)+2);
        for(int i=first;i<=first+7;i++)
        {
            double onset=i==0 ? 0 : i==1 ? .48 : 1.12+(i-2)*1.57+.34*Math.Sin(i*2.7+k);
            double dt=a-onset;
            if(dt<0) break;
            if(dt>3.4) continue;
            double length=i<2 ? .15 : .36+.23*(1+Math.Cos(i*1.9+k));
            double power=i<2 ? .34 : .89+.28*Math.Cos(i*2.17+k);
            double direction=Math.Sin(i*1.31+k);
            // Small test taps, then uneven runs interspersed with much quieter lifts.
            double rest=.53+.32*Math.Cos(onset*.49+k)+.21*Math.Sin(onset*.83+2*k);
            double strength=i<5 ? 1 : .10+.90*Sky.Ease(rest);
            power*=strength;
            double impulse=Spring(dt,5.8,10.2)-Spring(dt-length,5.8,10.2);
            double drift=Spring(dt,2.85,4.5)-Spring(dt-length,2.85,4.5);
            down+=power*impulse;
            slide+=power*direction*drift;
            lean+=direction*impulse*strength;
            force+=power*Math.Max(0,drift);
            if(dt<1.55 && strength>.28) p.Wake=(float)(dt/1.55);
        }
        double envelope=Sky.Ease((a-.75)/2.2);
        double run=envelope*Sky.Ease(.49+.38*Math.Sin(a*.47+k)+.18*Math.Cos(a*.93-k));
        double sweep=Math.Sin(a*.88+k)+.32*Math.Sin(a*1.56-2*k);
        double tension=Math.Min(1,Pull*(.59*force+.58*run+.07*envelope));
        p.Depth=(float)Math.Max(-3,Math.Min(16,(down*14+run*3.5)*Pull));
        p.Tension=(float)tension;
        p.Bend=(float)(tension*(20+10*Pull)+tension*(1.8*Math.Sin(a*12+k)+.9*Math.Sin(a*19)));
        p.Lean+=(float)(.40*lean+.24*sweep*run);
        p.Foot.X+=(float)(Pull*(11*slide+18*run*sweep-13*run)+3*Math.Sin(a*1.76)*tension);
        p.Foot.Y+=(float)(2.7*force-7*run+3*tension*Math.Sin(a*2.01));
        return p;
    }

    // A flexible cantilever anchored just beyond the first support. The top
    // segment follows the same displacement curve as the OpenGL rod.
    private void Rod(Graphics g, Pose p, double light,bool sea)
    {
        int model=Tackle.Model(Gear,Tackle.Rod);
        Color paint=model==2 ? Color.FromArgb(135,81,40) : model==3 ? Color.FromArgb(128,35,31) :
            model==1 ? Color.FromArgb(26,45,66) : Color.FromArgb(24,43,48);
        Color highlight=model>=2 ? Color.FromArgb(248,183,94) : Color.FromArgb(159,201,202);
        using(var body=new Pen(Color.FromArgb((int)(paint.R*(.4+.6*light)),(int)(paint.G*(.4+.6*light)),
            (int)(paint.B*(.4+.6*light))),2))
        using(var rim=new Pen(Color.FromArgb((int)(45+130*light),highlight),.85f))
        using(var silk=new Pen(Color.FromArgb((int)(40+95*light),210,237,233),.75f))
        {
            body.StartCap=body.EndCap=LineCap.Round;
            PointF previous=new PointF(), guide=new PointF(Tip.X,Tip.Y+p.Bend);
            for(int i=0;i<=40;i++)
            {
                float t=i/40f, u=1-t;
                float bend=p.Bend*u*u*(1+.5f*t);
                float x=Tip.X+(1400-Tip.X)*t;
                float y=744+35*t+53*t*t-21*t*t*t+bend;
                var q=new PointF(x,y);
                if(i>0)
                {
                    body.Width=1.7f+4.4f*t;
                    g.DrawLine(body,previous,q);
                    g.DrawLine(rim,previous.X,previous.Y-body.Width*.24f,x,y-body.Width*.24f);
                }
                if(!sea && i==0)
                {
                    using(var knot=new Pen(Color.Firebrick,2))
                        g.DrawLine(knot,guide,q);
                }
                if(sea && (i==0 || i==4 || i==10 || i==19 || i==31 || i==40))
                {
                    float r=1.4f+2*t;
                    var eye=new PointF(x,y+4+11*t*t);
                    g.DrawLine(silk,guide,eye);
                    body.Width=1.2f;
                    g.DrawLine(body,x,y,x,eye.Y-r);
                    g.DrawEllipse(body,x-r*.65f,eye.Y-r,r*1.3f,2*r);
                    guide=eye;
                }
                previous=q;
            }
        }
    }
    private void FloatOnLake(Graphics g, Sky sky, double t,bool gpu)
    {
        if(!Fishing) return;
        var state=g.Save();
        g.ScaleTransform(1000f/1920,420f/1080);
        Pose p=FloatPose(sky,t);
        if(!gpu)
        {
            var local=g.Save();
            g.TranslateTransform(p.Hand.X,p.Hand.Y);
            g.RotateTransform(p.Angle*180f/(float)Math.PI);
            g.TranslateTransform(-Grip.X,-Grip.Y);
            using(var shade=new ImageAttributes())
            {
                shade.SetColorMatrix(Landscape.BankTint(sky,Landscape.Overcast(sky.Weather)));
                TackleArt.DrawGrip(g,Gear,sky.Water==WaterScene.Sea,shade);
            }
            Rod(g,p,sky.Light,sky.Water==WaterScene.Sea);
            g.Restore(local);
        }
        if(!LineOut) {g.Restore(state);return;}
        float x=p.Foot.X, y=p.Foot.Y;
        int brightness=(int)(68+187*sky.Light);
        using (var thread=new Pen(Color.FromArgb(brightness/2,217,235,242),.9f))
        using (var tint=new ImageAttributes())
        {
            // Bottom-attached float. The line meets the water below the antenna.
            PointF end=p.RodEnd;
            bool flying=Casting && CastAge<Impact;
            float sag=flying ? (float)(6+38*Math.Sin(Math.PI*Sky.Ease((CastAge-Release)/(Impact-Release)))) : 10*(1-p.Tension);
            if(Casting) thread.Width=1.35f;
            g.DrawBezier(thread,end.X,end.Y,(2*end.X+x)/3,(2*end.Y+y)/3+sag,
                (end.X+2*x)/3,(end.Y+2*y)/3+sag,x,y);
            var body=g.Save();
            if(!flying) g.SetClip(new RectangleF(x-28,y-36,56,36),CombineMode.Intersect);
            float lum=brightness/255f;
            tint.SetColorMatrix(new ColorMatrix {Matrix00=lum,Matrix11=lum,Matrix22=lum});
            g.TranslateTransform(x,y);
            if(Casting)
            {
                g.TranslateTransform(0,p.Depth);
                g.RotateTransform(p.Tilt*180f/(float)Math.PI);
                float size=(float)(1+.42*(1-Sky.Ease((CastAge-Release)/(Impact-Release))));
                g.ScaleTransform(size,size);
            }
            else using(var tilt=new Matrix(1,0,-p.Lean,1,0,p.Depth)) g.MultiplyTransform(tilt);
            g.InterpolationMode=InterpolationMode.Bilinear;
            g.DrawImage(TackleArt.Floats,new Rectangle(-10,-17,20,20),
                FloatIndex*32,SpriteRow(sky)*32,32,32,GraphicsUnit.Pixel,tint);
            if(flying)
            {
                g.DrawLine(thread,0,1,0,11);
                g.FillEllipse(Brushes.SandyBrown,-1.8f,10,3.6f,3.6f);
            }
            g.Restore(body);
            if(flying) { g.Restore(state); return; }
            if(Casting)
            {
                // Droplets fall back into the same expanding rings as the float.
                double dt=CastAge-Impact;
                for(int i=0;i<12;i++)
                {
                    double life=.22+.042*(i%5),u=dt/life;
                    if(u>=1) continue;
                    float dx=(float)((i%2==0 ? 1 : -1)*(12+i*2.4)*u);
                    float dy=(float)(-540*dt*(life-dt)+3*u*Math.Sin(i*2.3));
                    thread.Color=Color.FromArgb((int)(brightness*(1-u)),221,246,250);
                    thread.Width=1.3f+(i%3)*.39f;
                    g.DrawLine(thread,x+dx,y+dy,x+dx*.94f,y+dy+(float)(2.8-5.6*u));
                }
                thread.Width=1.4f;
            }
            float progress=p.Wake<0 ? (float)(t*.41%1) : p.Wake;
            float r=5+progress*(p.Wake<0 ? 17 : 44);
            thread.Color=Color.FromArgb((int)(brightness*(p.Wake<0 ? .42 : .93)*(1-progress)),227,245,250);
            g.DrawEllipse(thread,x-r,y-r*.16f,2*r,.32f*r);
            if(p.Wake>=0) g.DrawEllipse(thread,x-r*.68f,y-r*.12f,1.36f*r,.24f*r);
        }
        g.Restore(state);
    }

    // A short visit with separate launch and landing disturbances. All distances
    // below use the 1920 x 1080 shore camera and the same screen-space gravity.
    private float jumpX, jumpY, sizeFactor, range, airtime;
    internal PointF LeapCenter { get { return new PointF(jumpX + direction*range*.5f,jumpY); } }
    internal double LeapPeak { get { return start+.32+airtime*.5; } }

    private void StartLeap()
    {
        // Keep both the flight and landing clear of the rod and float.
        bool right=random.Next(3)==2;
        jumpX=right ? random.Next(1510,1570) : random.Next(430,853);
        jumpY=right ? random.Next(650,695) : random.Next(654,782);
        sizeFactor=(float)((.70+(jumpY-635)/250.0)*(.94+random.NextDouble()*.28));
        range=(float)((86+random.Next(50))*sizeFactor);
        airtime=(float)(.66+random.NextDouble()*.26);
        duration=.32+airtime+1.75;
    }

    private void Jump(Graphics g,double t,Sky sky)
    {
        double light=sky.Light;
        var frame=g.Save();
        g.ScaleTransform(1000f/1920,420f/1080);
        g.TranslateTransform(JumpOrigin(sky),sky.Water==WaterScene.Stream ? 732+jumpY%18 : jumpY);
        g.ScaleTransform(direction,1);
        double age=t-start-.32;
        float s=sizeFactor;
        // A small surface boil precedes takeoff.
        Splash(g,0,age+.30,s*.56f,light,false);
        Splash(g,0,age,s*.81f,light,true);
        Splash(g,range,age-airtime,s*1.18f,light,true);
        double u=age/airtime;
        if (u>=-.10 && u<=1.10)
        {
            float x=(float)(u*range);
            double height=88*airtime*airtime*s;
            float y=(float)(-4*height*u*(1-u));
            float pitch=(float)(Math.Atan2(4*height*(2*u-1),range)*180/Math.PI);
            float flick=(float)(Math.Sin(18*u+.2)*4.8);
            // Mirrored, foreshortened shadow beneath the fish.
            using (var shadow=new SolidBrush(Color.FromArgb((int)(55+39*light),12,37,47)))
            {
                float half=s*(11+7*(float)Math.Sin(u*Math.PI));
                g.FillEllipse(shadow,x-half,1,2*half,3*s);
                for(int i=0;i<5;++i)
                {
                    float w=half*(1-i*.14f);
                    g.FillEllipse(shadow,x-w+(float)Math.Sin(t*12+i*3)*s*2,-y*.36f+i*1.8f,2*w,1.1f);
                }
            }
            g.SetClip(new RectangleF(-80,-210,360,211),CombineMode.Intersect);
            g.TranslateTransform(x,y);
            g.RotateTransform(pitch);
            g.ScaleTransform(s,s);
            bool marine=sky.Water==WaterScene.Sea;
            if(marine) g.ScaleTransform(1.17f,.85f);
            int v=(int)(light*143);
            using(var paint=new LinearGradientBrush(new PointF(0,-6),new PointF(0,6),
                Color.FromArgb(14,42,48),Color.FromArgb(55+v,81+v,86+v)))
            using(var ink=new SolidBrush(Color.FromArgb(14,37,43)))
            using(var fin=new SolidBrush(Color.FromArgb(56+v/2,66+v/3,58+v/3)))
            using(var shine=new Pen(Color.FromArgb(86+v,232,247,235),.98f))
            using(var body=new GraphicsPath())
            {
                g.FillPolygon(fin,new[]{new PointF(-8,-3),new PointF(-7,-9),new PointF(2,-5)});
                g.FillPolygon(fin,new[]{new PointF(-8,2),new PointF(-5,8),new PointF(0,4)});
                g.FillPolygon(ink,new[]{new PointF(-13,flick*.52f),new PointF(-24,flick-6),
                    new PointF(marine ? -17 : -21,flick),new PointF(-24,flick+6),new PointF(-13,2+flick*.52f)});
                body.AddBezier(-16,flick*.52f,-7,-6,8,-10,17,0);
                body.AddBezier(17,0,11,8,-3,6,-16,flick*.52f+2);
                body.CloseFigure();
                g.FillPath(paint,body);
                if(marine)
                {
                    for(int i=0;i<6;i++) g.DrawLine(shine,-9+i*2,-2,-8+i*2,-.5f);
                    g.FillPolygon(fin,new[]{new PointF(-12,-2),new PointF(-11,-6),new PointF(-9,-3)});
                }
                g.DrawBezier(shine,-9,1,0,0,6,3,13,1);
                g.FillEllipse(ink,9,-3,2.1f,2.1f);
                g.FillPolygon(fin,new[]{new PointF(6,1),new PointF(1,6),new PointF(1,2)});
            }
        }
        g.Restore(frame);
    }

    private void Splash(Graphics g,float x,double age,float s,double light,bool spray)
    {
        if(age<0 || age>1.75) return;
        using(var pen=new Pen(Color.White,1.15f))
        using(var drop=new SolidBrush(Color.FromArgb((int)(72+165*light),223,249,247)))
        {
            for(int j=0;j<3;j++)
            {
                double a=(age-.13*j)/1.36;
                if(a<0 || a>=1) continue;
                float radius=s*(float)(4+56*Math.Pow(a,.71));
                pen.Color=Color.FromArgb((int)((96+140*light)*(1-a)*(1-a)),204,245,248);
                g.DrawEllipse(pen,x-radius,-radius*.17f,radius*2,radius*.34f);
            }
            if (!spray || age>.68) return;
            for(int i=0;i<23;i++)
            {
                double dt=age-.07*noise[1330+i];
                double h=s*dt*(93+135*noise[1370+i]-388*dt);
                if(dt<=0 || h<=0) continue;
                float px=x+(float)(s*(noise[1410+i]-.44)*156*dt);
                float r=(float)((.94+noise[1450+i]*1.68)*s);
                g.FillEllipse(drop,px-r*.5f,(float)-h,r,r*(float)(1.7-dt));
            }
        }
    }

    private void Flock(Graphics g, double t, double p, float aspect, double light)
    {
        using (var ink = new SolidBrush(Color.FromArgb((int)(170 + 45 * light), 27, 49, 65)))
        {
            for (int i = 0; i < count; ++i)
            {
                double beat = t * (10 + noise[i] * 2) + i * 7.1;
                float flap = (float)(Math.Sin(beat) * (0.53 + 0.47 * Math.Cos(beat * 0.12)) - 0.28);
                float x = (float)(-30 + p * 1210 - i * 23 + Math.Sin(i * 4) * 6);
                float y = height + (float)(13 * Math.Sin(p * 5 + i * 0.21) + (i % 2 == 0 ? -1 : 1) * i * 3 + Math.Cos(beat) * 0.6);
                var saved = g.Save();
                g.TranslateTransform(x, y);
                float scale = 0.75f + (float)noise[19 + i] * 0.52f;
                g.ScaleTransform(scale, scale * aspect);
                g.RotateTransform((float)Math.Sin(t + i) * 8);
                g.FillEllipse(ink, -3, -1, 7, 2);
                g.FillPolygon(ink, new[] { new PointF(-2, 0), new PointF(-6, -1), new PointF(-5, 1) });
                for (int side = -1; side <= 1; side += 2)
                {
                    using (var wing = new GraphicsPath())
                    {
                        float tip = 7 * flap + side;
                        wing.AddBezier(-2, 0, side * 3, tip * 0.58f, side * 6, tip - 1, side * 10, tip);
                        wing.AddBezier(side * 10, tip, side * 6, tip - 1.9f, side * 4, tip * 0.72f - 2, 1, 0);
                        g.FillPath(ink, wing);
                    }
                }
                g.Restore(saved);
            }
        }
    }

    private void Ducks(Graphics g, double t, double p, float aspect, Sky sky)
    {
        var lead=DuckLead(sky,p);
        bool river=sky.Water==WaterScene.River;
        double light=sky.Light*(sky.Weather!=null && sky.Weather.Rain ? .78 : 1);
        int alpha = (int)(255 * Sky.Ease(Math.Min(p, 1 - p) * 10));
        using (var body = new SolidBrush(Color.FromArgb(alpha,39+(int)(35*light),39+(int)(19*light),44+(int)(6*light))))
        using (var breast = new SolidBrush(Color.FromArgb(alpha,67+(int)(138*light),79+(int)(114*light),90+(int)(88*light))))
        using (var head = new SolidBrush(Color.FromArgb(alpha,16+(int)(6*light),36+(int)(25*light),43+(int)(15*light))))
        using (var bill = new SolidBrush(Color.FromArgb(alpha,110+(int)(132*light),88+(int)(85*light),58+(int)(22*light))))
        using (var wake = new Pen(Color.White,.7f))
        using (var shade = new SolidBrush(Color.FromArgb(alpha / 3, 21, 52, 63)))
        {
            for (int i = 0; i < count; i++)
            {
                var saved = g.Save();
                float x=lead.X-21*i+(float)((river ? 1.4 : 3)*Math.Sin(i*3+t*.4));
                float y=lead.Y+(float)(Math.Sin(t*.72+i)*1.3+4*Math.Sin(i*4));
                g.TranslateTransform(x,y);
                float scale=i==0 ? 1.52f : .94f;
                if(river)scale*=.80f+.10f*(float)Sky.Ease((y-310)/26);
                g.ScaleTransform(scale,scale*Math.Min(1,aspect));
                // Short, fading ripples behind each foot, offset in phase.
                for(int side=-1;side<=1;side+=2)
                for(int j=0;j<3;j++)
                {
                    float phase=(float)((t*1.35+i*.31+side*.17+j/3.0+1)%1);
                    float dx=-4-12*phase, dy=side*(.95f+2.4f*phase);
                    wake.Color=Color.FromArgb((int)(alpha*(.18+.29*light)*(1-phase)),190,214,222);
                    g.DrawBezier(wake,dx,dy,dx-1,dy,dx-3,dy+.7f*side,dx-4,dy+.68f*side);
                }
                g.FillEllipse(shade, -9, 0, 17, 2.4f);
                g.FillEllipse(breast, -7, -5, 14, 5.5f);
                g.FillEllipse(body, -7.6f, -5, 10.5f, 4);
                g.TranslateTransform(5.5f, -5 + (float)Math.Sin(t * 2 + i) * 0.45f);
                g.FillEllipse(i == 0 ? head : body, -2.5f, -3.3f, 5, 5);
                g.FillEllipse(bill, 1.6f, -1, 3.6f, 1.3f);
                g.Restore(saved);
            }
        }
    }

    private void Fireflies(Graphics g, double t, double p, float aspect)
    {
        double fade = Sky.Ease(Math.Min(p, 1 - p) * 6);
        using (var light = new SolidBrush(Color.White))
        for (int i = 0; i < 31; ++i)
        {
            double a = fade * Math.Pow(0.5 + 0.5 * Math.Sin(i * 4 + t * (0.9 + noise[i])), 2);
            float x = (float)(noise[i + 23] * 1000 + 14 * Math.Sin(t * 0.45 + i * 6.7));
            float y = (float)(348 + 53 * noise[i + 68] + 10 * Math.Cos(i + t * 0.64));
            Landscape.Glow(g, x, y, 8, 8 * aspect, Color.Khaki, (int)(120 * a));
            light.Color = Color.FromArgb((int)(235 * a), 255, 246, 143);
            g.FillEllipse(light, x - 1, y - aspect, 2, 2 * aspect);
        }
    }

    internal void Precipitation(Graphics g, double t, float aspect, WeatherReading weather, Storm storm,
        GpuScene.Particles batch=null)
    {
        bool snow = weather.Snow;
        bool thunder = weather.weather_code >= 95;
        double density = 468 + 256*storm.Gust;
        int n = snow ? 220 : thunder ? (int)density : 350;
        // Integrate the gust rather than multiplying elapsed time by the
        // changing wind speed, so the streaks keep moving continuously.
        double push = thunder ? 128*t - 64*Math.Cos(.68*t) - 20*Math.Cos(1.21*t+.6) - 56*Math.Cos(.23*t+1) : 0;
        using (var rain = batch==null && !snow ? new Pen(Color.FromArgb(95, 217, 233, 243), 0.65f) : null)
        using (var flake = batch==null && snow ? new SolidBrush(Color.FromArgb(188, 244, 249, 255)) : null)
        for (int i = 0; i < n; i++)
        {
            double depth = noise[i + 630];
            double speed = (snow ? 0.075 : thunder ? .79 : 0.61) * (0.6 + depth);
            float y = (float)(((noise[i] + t * speed) % 1) * 450 - 15);
            if (thunder)
            {
                double fall = 450*speed;
                double cross = .23+.09*depth;
                double slope = cross + (48+160*storm.Gust)/fall;
                float px = (float)((noise[i+1310]*1090 + push + y*cross + 1090)%1090-45);
                float length = (float)((2.2+6.5*depth*depth)*(.89+.39*storm.Gust));
                double fade = Sky.Ease((density-i)/48);
                float width=(float)(.27+.36*depth);
                int alpha=(int)(fade*(38+46*depth+24*depth*depth*depth+17*storm.Flash));
                if(batch!=null) { batch.Drop(px,y,length*(float)slope,length,width,alpha); continue; }
                rain.Width = width;
                rain.Color = Color.FromArgb(alpha,201,222,242);
                g.DrawLine(rain,px,y,px+length*(float)slope,y+length);
                continue;
            }
            float x = (float)((noise[i + 1310] * 1040 + (snow ? 21 : 2) * Math.Sin(i + t * 0.6) - y * 0.12 + 1040) % 1040 - 20);
            if(snow)
            {
                float r=(float)(.6+depth*2.3);
                if(batch!=null)batch.Flake(x,y,r);
                else g.FillEllipse(flake,x,y,r,r*aspect);
                continue;
            }
            float span=(float)(1.7+5.2*depth*depth);
            float thickness=(float)(.24+.32*depth);
            int opacity=(int)(36+42*depth+32*depth*depth*depth);
            if(batch!=null)batch.Drop(x,y,-span*.12f,span,thickness,opacity);
            else
            {
                rain.Width=thickness;
                rain.Color=Color.FromArgb(opacity,217,233,243);
                g.DrawLine(rain,x,y,x-span*.12f,y+span);
            }
        }
    }
}
