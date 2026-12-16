using System;
using System.Drawing;
using System.Drawing.Drawing2D;

// Stateless sampling keeps both monitors and the fallback renderer in step.
// Sampling a different instant never changes the next strike or the wildlife RNG.
internal struct Storm
{
    internal const int Width = 768, Height = 576;
    internal static int SessionSeed = Environment.TickCount;
    internal double Gust, Flash, X;
    internal int Shape;

    private static double Unit(int key)
    {
        unchecked
        {
            uint v=(uint)(key ^ SessionSeed);
            v ^= v >> 16; v *= 0x7feb352d;
            v ^= v >> 15; v *= 0x846ca68b;
            v ^= v >> 16;
            return v / 4294967296.0;
        }
    }

    private static double Pulse(double age)
    {
        // A quick rise and a soft fall, long enough for the low-power frame rate.
        if (age < -.115 || age > .68) return 0;
        return age < 0 ? Sky.Ease(1 + age/.115) : Math.Exp(-age*8.7);
    }

    internal static Storm At(WeatherReading weather, double t)
    {
        if (weather == null || weather.weather_code < 95) return new Storm();
        int cycle = (int)Math.Floor(t/34);
        int key = unchecked(17 + 11*cycle);
        double peak = cycle == 0 ? 6 : 5 + 21*Unit(key);
        double age = t - cycle*34.0 - peak;
        // Sometimes a second, distinct stroke follows a few seconds later.
        double gap = 2.4 + 1.9*Unit(key+1);
        if (Unit(key+2) < .32 && age > gap-1)
        {
            age -= gap;
            key += 5;
        }
        double light = Pulse(age);
        if (cycle == 0 || Unit(key+3) < .55)
            light += .56*Pulse(age - .39 - .12*Unit(key+4));
        return new Storm {
            X = .21 + .58*Unit(key+5),
            Flash = Math.Min(1,light),
            Shape = unchecked(SessionSeed ^ (key*7919)),
            Gust = .5 + .27*Math.Sin(t*.68) + .15*Math.Sin(t*1.21+.6) + .08*Math.Sin(t*.23+1)
        };
    }

    // Midpoint displacement gives each stroke a continuous, irregular channel.
    // Branches start on existing vertices and get finer towards their tips.
    private static PointF[] Channel(Random random, PointF from, PointF to, int steps, float width)
    {
        var points = new PointF[steps+1];
        points[0]=from;
        points[steps]=to;
        for (int span=steps;span>=2;span/=2)
        {
            for (int i=0;i<steps;i+=span)
            {
                PointF a=points[i], b=points[i+span];
                points[i+span/2]=new PointF(
                    (a.X+b.X)*.5f + width*((float)random.NextDouble()-.5f),
                    (a.Y+b.Y)*.5f + width*.34f*((float)random.NextDouble()-.5f));
            }
            width*=.57f;
        }
        return points;
    }

    private static void Stroke(Graphics g, PointF[] path, float width, int alpha)
    {
        using (var pen = new Pen(Color.White))
        {
            pen.LineJoin=LineJoin.Round;
            for (int i=0;i<3;i++)
            {
                pen.Width = width*(i==0 ? 13 : i==1 ? 4 : 1);
                pen.Color=Color.FromArgb(i==0 ? alpha/15 : i==1 ? alpha/4 : alpha,Color.White);
                g.DrawLines(pen,path);
            }
        }
    }

    internal void PaintChannel(Graphics g, double opacity = 1)
    {
        var rng=new Random(Shape);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var trunk=Channel(rng,new PointF(Width/2,96),new PointF(Width/2+rng.Next(-107,108),Height),128,153);
        for(int i=0;i<6;i++)
        {
            int side=i%2==0 ? 1 : -1;
            PointF start=trunk[19+i*10+rng.Next(9)];
            var branch=Channel(rng,start,new PointF(start.X+side*rng.Next(50,148),start.Y+rng.Next(57,160)),32,65);
            Stroke(g,branch,1.08f,(int)(154*opacity));
            PointF fork=branch[rng.Next(8,21)];
            Stroke(g,Channel(rng,fork,new PointF(fork.X+side*rng.Next(-24,48),fork.Y+rng.Next(28,75)),16,28),.8f,(int)(93*opacity));
        }
        Stroke(g,trunk,2.15f,(int)(255*opacity));
    }
}
