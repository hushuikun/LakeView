// Procedural scenery for the desktop. Coordinates inside the landscape are in
// a 1000 x 420 design space. No texture downloads or per-frame random values.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal static class Landscape
{
    private static Color Mix(Color a, Color b, double t)
    {
        t = Clamp(t);
        return Color.FromArgb((int)(a.R + (b.R - a.R) * t + 0.5),
            (int)(a.G + (b.G - a.G) * t + 0.5), (int)(a.B + (b.B - a.B) * t + 0.5));
    }
    private static Color Rgb(int hex) { return Color.FromArgb(255, Color.FromArgb(hex)); }
    private static double Clamp(double t) { return Math.Min(1, Math.Max(0, t)); }
    private static double Smooth(double t) { t = Clamp(t); return t * t * (3 - 2 * t); }

    internal static double Overcast(WeatherReading weather)
    {
        if (weather == null) return 0.15;
        double coverage = Clamp(weather.cloud_cover / 100);
        if (weather.Fog) return Math.Max(0.9, coverage);
        return weather.Rain || weather.Snow ? Math.Max(0.7, coverage) : coverage;
    }

    private static void Wash(Graphics g, RectangleF bounds, Color from, Color to, float angle = 90)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        using (var brush = new LinearGradientBrush(bounds, from, to, angle)) g.FillRectangle(brush, bounds);
    }

    internal static void Glow(Graphics g, float x, float y, float rx, float ry, Color color, int alpha)
    {
        if (rx <= 0 || ry <= 0 || alpha <= 0) return;
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(x - rx, y - ry, rx * 2, ry * 2);
            using (var brush = new PathGradientBrush(path))
            {
                brush.CenterColor = Color.FromArgb(alpha, color);
                brush.SurroundColors = new[] { Color.FromArgb(0, color) };
                brush.Blend = new Blend { Positions = new[] { 0f, 0.28f, 0.72f, 1f }, Factors = new[] { 0f, 0.13f, 0.85f, 1f } };
                g.FillPath(brush, path);
            }
        }
    }

    private static readonly byte[] samples = MakeNoise();
    private static byte[] MakeNoise()
    {
        var result = new byte[256 * 256];
        new Random(17391).NextBytes(result);
        return result;
    }

    // Wrap the same grid at every resolution. The grain, clouds and hills stay
    // in place as daylight changes and after Windows exposes part of a window.
    private static double Noise(double x, double y)
    {
        int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
        x -= ix; y -= iy;
        x *= x * (3 - 2 * x); y *= y * (3 - 2 * y);
        int i = ix & 255, j = (ix + 1) & 255, a = (iy & 255) << 8, b = ((iy + 1) & 255) << 8;
        double top = samples[a + i] * (1 - x) + samples[a + j] * x;
        double bottom = samples[b + i] * (1 - x) + samples[b + j] * x;
        return (top * (1 - y) + bottom * y) / 255;
    }

    private static int Pixel(Color baseColor, double offset)
    {
        int r = Math.Max(0, Math.Min(255, (int)(baseColor.R + offset)));
        int g = Math.Max(0, Math.Min(255, (int)(baseColor.G + offset)));
        int b = Math.Max(0, Math.Min(255, (int)(baseColor.B + offset)));
        return unchecked((int)0xff000000) | (r << 16) | (g << 8) | b;
    }

    private static void Texture(Graphics g, int[] pixels, int width, int height, RectangleF dest)
    {
        using (var bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
        using (var attributes = new ImageAttributes())
        {
            var rect = new Rectangle(0, 0, width, height);
            var bits = bitmap.LockBits(rect, ImageLockMode.WriteOnly, bitmap.PixelFormat);
            try { Marshal.Copy(pixels, 0, bits.Scan0, pixels.Length); }
            finally { bitmap.UnlockBits(bits); }
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(bitmap, Rectangle.Round(dest), 0, 0, width, height, GraphicsUnit.Pixel, attributes);
        }
    }

    internal static Rectangle Horizon(Size size)
    {
        int w=Math.Min(size.Width,Math.Max(1,size.Height*2));
        int h=Math.Max(1,(int)Math.Round(w*182.0/808));
        return new Rectangle((size.Width-w)/2,(size.Height-h)/2,w,h);
    }

    internal static void Draw(Graphics g, Size size, Sky scene, bool fishing=true, int rig=0)
    {
        WeatherReading weather = scene.Weather;
        double light = scene.Light;
        double cover = Overcast(weather);
        bool snow = scene.Snow >= 0.5;
        double twilight = Math.Sin(Math.PI * light) * (1 - cover);
        var sky = Mix(Mix(Rgb(0x0b1939), Rgb(0x438ec2), light),
            Mix(Rgb(0x19223a), Rgb(0x8495a5), light), cover);
        var haze = Mix(Mix(Rgb(0x475981), Rgb(0xfff2d6), light), Rgb(0xff9666), twilight);
        haze = Mix(haze, Mix(Rgb(0x35455c), Rgb(0xd2dddc), light), cover);
        var state = g.Save();
        try
        {
            g.Clear(haze);
            g.ScaleTransform(size.Width / 1000f, size.Height / 420f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var lakeView = g.Save();
            const float vertical = .53f * 420 / 276;
            g.ScaleTransform(1, vertical);
            PaintSky(g, size, sky, haze, light, cover, scene, size.Width * 0.42f / size.Height / vertical);
            var ridge = Mix(Rgb(0x14263f), Rgb(0x365e65), light);
            ridge = Mix(ridge, Rgb(0x744f5f), twilight * 0.46);
            ridge = Mix(ridge, Rgb(0x6aa35c), scene.Spring * light * 0.58);
            ridge = Mix(ridge, Rgb(0xb45427), scene.Autumn * light * 0.77);
            ridge = Mix(ridge, Rgb(0x7892a4), scene.Frost * light * 0.62);
            if (snow) ridge = Mix(ridge, haze, 0.28);
            if(scene.Water==WaterScene.Lake)
            {
                Mountains(g, haze, ridge, light, snow);
                Lake(g, ridge, haze, light, scene);
            }
            g.Restore(lakeView);
            if(scene.Water!=WaterScene.Lake) WaterView(g,scene,haze,cover);
            Bank(g, scene, cover, fishing,rig);
            if (weather != null && weather.Fog)
                Wash(g, new RectangleF(0, 0, 1000, 420), Color.FromArgb(58, haze), Color.FromArgb(169, haze));
        }
        finally { g.Restore(state); }
    }

    private static void PaintSky(Graphics g, Size size, Color sky, Color haze, double light, double cover, Sky scene, float aspect)
    {
        // A small continuous cloud field avoids hard discs and scales to high DPI.
        const int w = 900, h = 270;
        int[] pixels = new int[w * h];
        var cloud = Mix(Mix(Rgb(0x495674), Rgb(0xfffdf2), light), haze, 0.28);
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)h;
            Color baseColor = Mix(sky, haze, Smooth(v * 1.07));
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)w;
                double a = u * 6 + 32.2, b = 8 + v * (3.5 + 2.4 * v);
                double density = 0.54 * Noise(a, b) + 0.25 * Noise(2.3 * a, 2.3 * b) +
                    0.13 * Noise(5.2 * a, 5.2 * b) + 0.08 * Noise(12 * a, 12 * b);
                double fluff = Smooth((density - 0.54 + 0.28 * cover) * 4) * (1 - v * v);
                var color = Mix(baseColor, cloud, fluff * (0.20 + 0.70 * light) * (1 - 0.39 * cover));
                pixels[y * w + x] = Pixel(color, (samples[(x + y * w) & 65535] - 128) * 0.012);
            }
        }
        Texture(g, pixels, w, h, new RectangleF(0, 0, 1000, 270));
        StarField.DrawSoftware(g,size,scene);

        double intensity = scene.SunStrength;
        float xSun = scene.Sun.X, ySun = scene.Sun.Y;
        float rSun = Math.Min(25, 14 / aspect);
        Glow(g, xSun, ySun, 268, 180, Rgb(0xffdf98), (int)(122 * intensity));
        Glow(g, xSun, ySun, rSun * 4, rSun * 4 * aspect, Rgb(0xfff4c3), (int)(185 * intensity));
        using (var sun = new SolidBrush(Color.FromArgb((int)(252 * intensity), 255, 253, 229)))
            g.FillEllipse(sun, xSun - rSun, ySun - rSun * aspect, 2 * rSun, 2 * rSun * aspect);

        if (scene.MoonStrength <= 0) return;
        float radius = Math.Min(23, 12 / aspect);
        float mx = scene.Moon.X, my = scene.Moon.Y;
        double brightness = scene.MoonStrength;
        Glow(g, mx, my, 6 * radius, 6 * radius * aspect, Rgb(0xc3e2ff),
            (int)(95 * brightness * Math.Sqrt(scene.Fraction)));
        var state = g.Save();
        g.TranslateTransform(mx, my);
        g.ScaleTransform(radius, radius * aspect);
        g.RotateTransform(scene.Limb);
        // The terminator is a projected semicircle. At first quarter it is a line.
        var points = new PointF[130];
        for (int i = 0; i <= 64; ++i)
        {
            double a = Math.PI * i / 64;
            float x = (float)Math.Sin(a), y = (float)Math.Cos(a);
            points[i] = new PointF(x, y);
            points[129 - i] = new PointF(x * (float)(1 - 2 * scene.Fraction), y);
        }
        using (var dark = new SolidBrush(Color.FromArgb((int)(130 * brightness * (1 - light)), 29, 46, 76)))
        using (var moon = new SolidBrush(Color.FromArgb((int)(252 * brightness), 255, 250, 223)))
        {
            g.FillEllipse(dark, -1, -1, 2, 2);
            g.FillPolygon(moon, points);
        }
        g.Restore(state);
    }

    private static float RidgeHeight(int i, int layer)
    {
        double x = i / 500.0;
        double contour = 62 * Noise(x * 5.6, 2.3 + layer) + 22 * Noise(x * 14, 12 + layer) +
            11 * Noise(x * 39, 20 + layer) + 4 * Noise(x * 121, 52 + layer);
        double valley = 32 * Math.Sin(Math.PI * x) + 10 * Math.Cos(13 * x + 4 * layer);
        return (float)(205 + 24 * layer + valley - contour - Noise(i * 0.69, layer) * layer * 1.2);
    }

    private static void Mountains(Graphics g, Color haze, Color ridge, double light, bool snow)
    {
        for (int layer = 0; layer < 4; layer++)
        {
            float y = 205 + 24 * layer;
            var color = Mix(haze, ridge, 0.24 + 0.16 * layer);
            var points = new PointF[503];
            for (int i = 0; i <= 500; i++)
                points[i] = new PointF(i * 2, RidgeHeight(i, layer));
            points[501] = new PointF(1000, 320); points[502] = new PointF(0, 320);
            using (var brush = new LinearGradientBrush(new PointF(0, y - 100), new PointF(0, y + 55),
                color, Mix(color, haze, 0.54))) g.FillPolygon(brush, points);
            if (snow)
                using (var line = new Pen(Color.FromArgb((int)(110 * light + 32), 233, 244, 251), 3))
                {
                    Array.Resize(ref points, 501);
                    g.DrawLines(line, points);
                }
        }
    }

    private static void Lake(Graphics g, Color ridge, Color haze, double light, Sky scene)
    {
        var water = Mix(Rgb(0x193559), Rgb(0x449699), light);
        Wash(g, new RectangleF(0, 276, 1000, 246), Mix(water, haze, 0.8), water);
        // Broken, foreshortened reflection of the near ridge.
        using (var mirror = new Pen(ridge, 1.4f))
        for (int j = 0; j < 38; ++j)
        {
            for (int i = 0; i < 500; i += 3)
            {
                float depth = (276 - RidgeHeight(i, 3)) * 0.57f;
                if (depth <= j) continue;
                mirror.Color = Color.FromArgb((int)(58 * (1 - j / depth)), ridge);
                float u = 2 * i + (float)(12 * Noise(i * 0.07, j + 14));
                g.DrawLine(mirror, u, 277 + j, u + 6, 277 + j);
            }
        }
        var random = new Random(113);
        using (var line = new Pen(ridge))
        {
            for (int i = 0; i < 650; i++)
            {
                int x = random.Next(1000), y = random.Next(277, 520);
                line.Color = Color.FromArgb(random.Next(12, 60), (i % 3 == 0) ? ridge : haze);
                g.DrawLine(line, x, y, x + random.Next(2, 34), y);
            }
            for (int i = 0; i < 104; i++)
            {
                float y = random.Next(278, 507);
                float x = (scene.SunStrength > 0 ? scene.Sun.X : scene.Moon.X) + (float)(random.NextDouble() - 0.5) * (y - 250);
                line.Color = Color.FromArgb((int)(random.Next(30, 165) * Math.Max(scene.SunStrength, scene.MoonStrength * scene.Fraction)), 255, 240, 188);
                g.DrawLine(line, x - 4, y, x + random.Next(4, 23), y);
            }
        }
        // The shore leads into the valley. Keep gaps between houses, with
        // different silhouettes and broken reflections just below the bank.
        using (var roof = new SolidBrush(Mix(ridge, haze, 0.20)))
        using (var plaster = new SolidBrush(Mix(ridge, haze, 0.74)))
        using (var lamp = new SolidBrush(Mix(Rgb(0xffd18e), ridge, light)))
        using (var trees = new SolidBrush(Mix(ridge, haze, 0.35)))
        using (var reflection = new Pen(Color.FromArgb(52, lamp.Color)))
        {
            for (int i = 0; i < 170; i++)
            {
                int x = i < 85 ? i * 4 : i * 4 + 324;
                float h = (float)(Noise(x * 0.025, 27.5) * 10 + random.Next(5));
                g.FillPie(trees, x - 6, 276 - h, 13, h * 2, 180, 180);
            }
            for (int x = 45; x < 943; x += random.Next(16, 39))
            {
                if (x > 282 && x < 730) continue;
                int w = random.Next(7, 17), h = random.Next(4, 9);
                float y = 275 - h - random.Next(4);
                g.FillRectangle(plaster, x, y, w, 275 - y);
                g.FillRectangle(trees, x + w * 0.68f, y, w * 0.32f, 275 - y);
                g.FillPolygon(roof, new[] {new PointF(x - 1, y), new PointF(x + w * 0.35f, y - 5),
                    new PointF(x + w * 0.74f, y - 5), new PointF(x + w + 1, y)});
                g.FillRectangle(lamp, x + 2, y + 1, 2, 2);
                if (light < 0.55) Glow(g, x + 3, y + 2, 6, 6, lamp.Color, (int)(97 * (1 - light)));
                for (int j = 0; j < 3; j++)
                    g.DrawLine(reflection, x + random.Next(4), 279 + j * 3, x + random.Next(5, 10), 279 + j * 3);
            }
        }
    }

    // Use the same daylight artwork and shoreline profile as OpenGL. Reflect
    // each column around its own waterline before tinting the whole panorama.
    private static void WaterView(Graphics g, Sky scene, Color haze, double cover)
    {
        bool sea=scene.Water==WaterScene.Sea, stream=scene.Water==WaterScene.Stream;
        double light=scene.Light;
        Color water=Mix(Rgb(0x142944),Rgb(sea ? 0x126387 : stream ? 0x296f65 : 0x448494),light);
        water=Mix(water,haze,.27*cover+.13*scene.Warmth);
        Wash(g,new RectangleF(0,stream ? 192 : 222,1000,stream ? 230 : 200),Mix(water,haze,sea ? .32 : .57),water);
        using(var input=typeof(Landscape).Assembly.GetManifestResourceStream(SceneOptions.Panorama(scene.Water)))
        using(var art=new Bitmap(input))
        {
            int w=art.Width,h=art.Height;
            int[] data=new int[w*h];
            var bits=art.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
            try
            {
                Marshal.Copy(bits.Scan0,data,0,data.Length);
                int[] edge=new int[w];
                for(int x=0;x<w;x++)
                {
                    int row=data[(h-1)*w+x];
                    edge[x]=611+((row>>16)&255)-(stream ? row&255 : 0);
                    data[(h-1)*w+x]=0;
                }
                Color upstream=Mix(water,haze,.22);
                if(stream)
                {
                    for(int x=0;x<w;x++)
                    {
                        int span=data[(h-2)*w+x];
                        int start=500+((span>>16)&255), end=500+((span>>8)&255);
                        for(int y=start;y<end && y<edge[x];y++)
                            data[y*w+x]=upstream.ToArgb();
                        data[(h-2)*w+x]=0;
                    }
                }
                double sun=light*(1-.27*cover),warm=scene.Warmth*(1-cover);
                double red=.09+sun*(.97+.16*warm),green=.16+sun*(.88-.33*warm),blue=.29+sun*(.72-.55*warm);
                for(int y=0;y<790;y++)
                for(int x=0;x<w;x++)
                {
                    int k=x+y*w,p=data[k];
                    if(y>=edge[x]) {data[k]=0;continue;}
                    if(p==0) continue;
                    int r=(p>>16)&255,v=(p>>8)&255,b=p&255;
                    bool leaf=v>b+10 && v>=r;
                    double snow=scene.Snow*(leaf ? .41 : .095);
                    double lamp=r>215 && r-b>95 && v>94 ? 1-light : 0;
                    int rr=(int)((r+(leaf ? 83*scene.Autumn+18*scene.Spring : 0))*red+snow*123+lamp*230+3);
                    int gg=(int)((v+(leaf ? -32*scene.Autumn+22*scene.Spring : 0))*green+snow*131+lamp*132+5);
                    int bb=(int)(b*blue+snow*144+lamp*41+10);
                    data[k]=(p&unchecked((int)0xff000000)) | Math.Min(255,rr)<<16 | Math.Max(0,Math.Min(255,gg))<<8 | Math.Min(255,bb);
                }
                for(int y=stream ? 530 : 611;y<1020;y++)
                for(int x=0;x<w;x++)
                {
                    int depth=y-edge[x];
                    if(depth<0 || depth>=295) continue;
                    int ripple=(samples[(y*173+x/19)&65535]-128)*(3+depth/8)/128;
                    int plane=edge[x];
                    if(stream && x<760)
                        plane+=(int)((545-plane)*Sky.Ease((760-x)/180.0));
                    int p=data[(Math.Min(edge[x]-1,plane-1-Math.Abs(y-plane+ripple)))*w+x];
                    int alpha=(int)((uint)p>>24)*(295-depth)/ (sea ? 606 : 433);
                    if(stream && y<660)
                    {
                        double weight=Sky.Ease((y-555)/105.0);
                        int opacity=(int)(255+(alpha-255)*weight);
                        var blend=Mix(upstream,Color.FromArgb(p),weight*alpha/Math.Max(1,opacity));
                        data[y*w+x]=(opacity<<24)|(blend.ToArgb()&0xffffff);
                        continue;
                    }
                    data[y*w+x]=(alpha<<24)|(p&0xffffff);
                }
                Marshal.Copy(data,0,bits.Scan0,data.Length);
            }
            finally {art.UnlockBits(bits);}
            g.DrawImage(art,new Rectangle(0,0,1000,420));
        }
        var rng=new Random(87);
        using(var pen=new Pen(haze,.54f))
        for(int k=0;k<1300;k++)
        {
            int x=rng.Next(1000), y=rng.Next(224,390);
            if(stream && (x<220 || Math.Abs(y-Motion.Channel(x/1000.0))>14))continue;
            if(scene.Water==WaterScene.River && (y<258 || y>345))continue;
            if(sea && y<229)continue;
            bool shine=Math.Abs(x-(scene.SunStrength>0 ? scene.Sun.X : scene.Moon.X))<(y-210)*.64;
            int glow=shine ? (int)(113*Math.Max(scene.SunStrength,scene.MoonStrength*scene.Fraction)) : 0;
            pen.Color=Color.FromArgb(rng.Next(9,sea ? 70 : 42)+glow,glow>0 ? Rgb(0xffe9b0) : haze);
            g.DrawLine(pen,x,y,x+rng.Next(2,sea ? 34 : 17),y+(stream ? .54f : 0));
        }
        if(sea) Glow(g,163,127,22,12,Rgb(0xffcf80),(int)(215*(1-light)));
    }

    private static void Bank(Graphics g, Sky scene, double cover, bool fishing,int rig)
    {
        using (var layer = TackleArt.Shore(scene.Water,fishing,rig))
        using (var tint = new ImageAttributes())
        {
            tint.SetColorMatrix(BankTint(scene,cover));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(layer, new Rectangle(0,210,1000,210),0,0,layer.Width,layer.Height,GraphicsUnit.Pixel,tint);
        }
    }
    internal static ColorMatrix BankTint(Sky scene,double cover)
    {
        float light = (float)(scene.Light * (1-.26*cover));
        float warmth = (float)(scene.Warmth*(1-cover));
        float snow = (float)scene.Snow;
        var color = new ColorMatrix();
        color.Matrix00 = .14f + light*(.85f+.18f*warmth);
        color.Matrix11 = .19f + light*(.83f-.17f*warmth);
        color.Matrix22 = .27f + light*(.74f-.46f*warmth);
        color.Matrix40 = .10f*snow;
        color.Matrix41 = .12f*snow+.015f;
        color.Matrix42 = .15f*snow+.04f;
        return color;
    }
}
