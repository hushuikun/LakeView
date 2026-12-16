using System;
using System.Drawing;
using System.Drawing.Drawing2D;

// One clock for the desktop. A suspended or hidden desktop never earns a
// backlog of invisible meteors. Exponential intervals are memoryless on resume.
internal sealed class WishingStars
{
    readonly Random random;
    double last=-1, left, litAt=Double.NegativeInfinity;
    long cast=-1;
    int flight;
    internal WishingStars(Random dice) { random=dice; }
    internal static bool Clear(Sky sky,SceneOptions scene)
    {
        return sky.Live && !scene.Minute.HasValue && scene.Weather==WeatherChoice.Auto &&
               sky.Sun.Altitude<=-6 && Landscape.Overcast(sky.Weather)<=.33 &&
               StarField.Visibility(sky)>.65;
    }
    internal double Age(double seconds) { return seconds-litAt; }
    internal int Flight { get {return flight;} }
    internal bool Step(FishingGame game,long now,double seconds,bool visible)
    {
        var d=game.Data;
        if(!visible || !game.Active || d.Hook!=null || d.Wishes>=3 || now<d.Start || now>=d.Due)
        {
            last=-1;
            return false;
        }
        double elapsed=seconds-last;
        if(last<0 || cast!=d.Start || elapsed<0 || elapsed>2)
        {
            cast=d.Start;
            left=-14400*Math.Log(1-random.NextDouble());
            elapsed=0;
        }
        last=seconds;
        // Shorter reel waits get a proportionally faster wishing clock.
        left-=elapsed/((d.Tools&2)!=0 ? .81 : 1);
        if(left>0 || Age(seconds)<2.3) return false;
        last=-1;
        if(!game.Wish(now)) return false;
        litAt=seconds;
        flight=random.Next(10000);
        return true;
    }

    // Gold core, fading train and small fragments, drawn in the shared
    // wildlife layer so GDI and OpenGL project the same event.
    internal static void Draw(Graphics g,double age,int seed)
    {
        if(age<0 || age>=2.25) return;
        var state=g.Save();
        if((seed&1)==1) {g.TranslateTransform(1000,0);g.ScaleTransform(-1,1);}
        float x=218+seed%360, y=14+seed%19;
        float dx=218+seed%81, dy=54+seed%24;
        float u=(float)(age/2.25);
        int a=(int)(255*Math.Min(1,u*9)*Math.Min(1,(1-u)*4));
        using(var line=new Pen(Color.White))
        {
            for(int k=0;k<37;k++)
            {
                float p=u-k*.008f;
                if(p<0) break;
                float fade=1-k/37f;
                line.Color=Color.FromArgb((int)(a*fade*.28),255,170,50);
                line.Width=5*fade;
                g.DrawLine(line,x+p*dx,y+p*dy,x+(p+.009f)*dx,y+(p+.009f)*dy);
                line.Width=1.3f*fade;
                line.Color=Color.FromArgb((int)(a*fade),255,238,177);
                g.DrawLine(line,x+p*dx,y+p*dy,x+(p+.009f)*dx,y+(p+.009f)*dy);
            }
            for(int i=0;i<22;i++)
            {
                float f=(float)((age*1.8+i*.618)%1),p=u-f*.24f;
                if(p<0) continue;
                float px=x+p*dx,py=y+p*dy+f*f*(float)(4+Math.Sin(i*32)*9);
                line.Color=Color.FromArgb((int)(a*(1-f)),255,220,121);
                line.Width=1;
                g.DrawLine(line,px,py,px+1.7f,py+.44f);
            }
        }
        x+=dx*u; y+=dy*u;
        Landscape.Glow(g,x,y,19,13,Color.Gold,a);
        using(var brush=new SolidBrush(Color.FromArgb(a,255,255,234)))
            g.FillEllipse(brush,x-2,y-1.5f,4,3);
        g.Restore(state);
    }
}
