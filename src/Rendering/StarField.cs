using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using CosineKitty;

// Radiance from individual HYG stars. Build only when the sky clock changes.
// The GPU reads RGB as additive light and A as the star's scintillation seed.
internal static class StarField
{
    private struct Star
    {
        internal AstroVector Vector;
        internal double Flux, Size, Red, Green, Blue;
        internal int Seed;
    }

    private static readonly Star[] catalog = ReadCatalog();
    internal static int Count { get { return catalog.Length; } }

    private static Star[] ReadCatalog()
    {
        using(var file=Assembly.GetExecutingAssembly().GetManifestResourceStream("HYG.bin"))
        using(var reader=new BinaryReader(file))
        {
            var result=new Star[file.Length/16];
            var epoch=new AstroTime(0.0);
            var seeds=new Random(943872);
            for(int i=0;i<result.Length;i++)
            {
                double ra=reader.ReadSingle(), dec=reader.ReadSingle();
                double mag=reader.ReadSingle(), bv=reader.ReadSingle();
                double blue=Sky.Ease((.54-bv)/.84), gold=Sky.Ease((bv-.41)/1.36);
                double bright=Sky.Ease((5.7-mag)/5.2);
                result[i]=new Star {
                    Vector=new AstroVector(Math.Cos(dec)*Math.Cos(ra),Math.Cos(dec)*Math.Sin(ra),Math.Sin(dec),epoch),
                    // Compress the magnitude range for a desktop display.
                    Flux=1.40/(1+Math.Exp(.73*(mag-3.56))),
                    Size=.68+.71*bright+.19*Sky.Ease((1-mag)/2),
                    Red=1-.34*blue, Green=.978-.115*blue-.23*gold, Blue=1-.5*gold,
                    Seed=seeds.Next(1,256)
                };
            }
            return result;
        }
    }

    internal static double Visibility(Sky sky)
    {
        var w=sky.Weather;
        if(w!=null && (w.Rain || w.Snow || w.Fog || w.weather_code==3)) return 0;
        return (1-Sky.Ease((sky.Light-.01)/.40))*(1-Sky.Ease((Landscape.Overcast(w)-.07)/.78));
    }

    internal static void Render(int[] pixels, Size size, Sky sky)
    {
        Array.Clear(pixels,0,pixels.Length);
        double visibility=Visibility(sky);
        if(visibility<=0) return;
        int width=size.Width, rows=pixels.Length/width;
        double scale=Math.Max(.86,size.Height/980.0);
        double moon=sky.MoonStrength*sky.Fraction;
        foreach(var star in catalog)
        {
            var v=Astronomy.RotateVector(sky.Horizon,star.Vector);
            if(v.z<=0 || v.x>.96) continue;
            // Stereographic panorama centred on the southern horizon.
            // Horizontal basis: north, west, up. East is on the left.
            double zoom=1.04*size.Height/(1-v.x);
            double x=.5*width+zoom*v.y-.5;
            double y=188.0/420*size.Height-zoom*v.z-.5;
            if(x < -20*scale || x>width+20*scale || y < -20*scale || y>rows+20*scale) continue;
            double dx=(x-sky.Moon.X*width/1000)/size.Height;
            double dy=(y-sky.Moon.Y*size.Height/420)/size.Height;
            double distance=Math.Sqrt(dx*dx+dy*dy);
            double glare=1-moon*.85*Math.Exp(-distance*distance/.024);
            if(sky.MoonStrength>0) glare*=Sky.Ease((distance-.025)/.012);
            double attenuation=Sky.Ease((v.z-.025)/.31);
            double intensity=visibility*attenuation*glare*star.Flux*(1-moon*(.29-.17*star.Size));
            if(intensity<.008) continue;
            double radius=star.Size*scale;
            double halo=.046+.117*Sky.Ease((star.Flux-.35)/.85);
            int span=(int)Math.Ceiling(radius*(intensity>.28 ? 9 : 4));
            int left=Math.Max(0,(int)x-span), right=Math.Min(width-1,(int)x+span);
            int top=Math.Max(0,(int)y-span), bottom=Math.Min(rows-1,(int)y+span);
            for(int row=top;row<=bottom;row++)
            for(int col=left;col<=right;col++)
            {
                double r2=((row-y)*(row-y)+(col-x)*(col-x))/(radius*radius);
                double power=255*intensity*(Math.Exp(-.86*r2)+halo*Math.Exp(-.091*r2)+.025*star.Flux*Math.Exp(-.019*r2));
                if(power<.5) continue;
                int index=row*width+col;
                int old=pixels[index];
                int red=Math.Min(255,((old>>16)&255)+(int)(power*star.Red+.5));
                int green=Math.Min(255,((old>>8)&255)+(int)(power*star.Green+.5));
                int blue=Math.Min(255,(old&255)+(int)(power*star.Blue+.5));
                int phase=power>((old>>8)&255) ? star.Seed : (old>>24)&255;
                pixels[index]=(phase<<24)|(red<<16)|(green<<8)|blue;
            }
        }
    }

    internal static void DrawSoftware(Graphics g,Size size,Sky sky)
    {
        if(Visibility(sky)<=0) return;
        int rows=(size.Height+1)/2;
        var pixels=new int[rows*size.Width];
        Render(pixels,size,sky);
        for(int i=0;i<pixels.Length;i++)
        {
            int rgb=pixels[i]&0xffffff;
            if(rgb==0) continue;
            int alpha=Math.Max(rgb>>16,Math.Max((rgb>>8)&255,rgb&255));
            pixels[i]=(alpha<<24)|rgb;
        }
        using(var image=new Bitmap(size.Width,rows,PixelFormat.Format32bppPArgb))
        {
            var data=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.WriteOnly,image.PixelFormat);
            Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
            image.UnlockBits(data);
            var saved=g.Save();
            g.ResetTransform();
            g.DrawImageUnscaled(image,0,0);
            g.Restore(saved);
        }
    }
}
