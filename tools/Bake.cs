// Offline, deterministic maps for the fragment shader. Only the resulting
// PNGs are embedded. Red is ridge proximity, green is exposure, blue is rock.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

internal static class Bake
{
    const int W = 2048, H = 1152;
    static Random dice = new Random(32580);
    static byte[] table = new byte[65536];
    static float R() { return (float)dice.NextDouble(); }
    static double S(double t) { return t*t*(3-2*t); }
    static double N(double x, double y, int mask = 255)
    {
        int a = (int)Math.Floor(x), b = (int)Math.Floor(y);
        double u = S(x-a), v = S(y-b);
        int i = a & mask, j = (a+1) & mask, k = (b & mask)*256, l = ((b+1)&mask)*256;
        return ((table[k+i]*(1-u)+table[k+j]*u)*(1-v)+(table[l+i]*(1-u)+table[l+j]*u)*v)/255;
    }
    static int Byte(double v) { return Math.Max(0,Math.Min(255,(int)(v*255+0.5))); }
    static int Packed(double r,double g,double b) { return unchecked((int)0xff000000) | (Byte(r)<<16) | (Byte(g)<<8) | Byte(b); }

    static void Map(string path, int w, int h, int[] pixels)
    {
        using(var bmp=new Bitmap(w,h,PixelFormat.Format32bppArgb))
        {
            var data=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,bmp.PixelFormat);
            Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
            bmp.UnlockBits(data);
            bmp.Save("dist/"+path+".png",ImageFormat.Png);
        }
    }

    static void Clouds()
    {
        const int n=1024;
        int[] field = new int[n*n];
        Parallel.For(0,n,y=>{
            for(int x=0;x<n;x++)
            {
                double a=0, amp=0.47;
                for (int f=8; f<=256; f*=2)
                {
                    a += amp*N(x*f/(double)n+151,y*f/(double)n+9,f-1);
                    amp *= 0.55;
                }
                field[y*n+x]=Packed(a,N(x/8.0,y/8.0,127),N(x/4.0+151,y/4.0+6));
            }
        });
        Map("noise",n,n,field);
    }

    // Five separate height fields. March from the far edge toward the viewer.
    // Store only the nearest exposed slope at each pixel, with a depth signal
    // that allows changing light, snow line and mist after the bake.
    static readonly double[][] contours = {
        new[]{.325,.305,.362,.311,.356,.271,.363,.409,.43,.419,.369,.322,.39,.312,.279,.319,.336},
        new[]{.382,.411,.407,.36,.343,.412,.449,.483,.462,.427,.406,.399,.357,.404,.411,.391,.378},
        new[]{.432,.403,.447,.455,.49,.462,.493,.505,.529,.509,.478,.454,.491,.445,.424,.46,.413},
        new[]{.501,.51,.516,.527,.536,.56,.571,.557,.572,.558,.537,.528,.514,.505,.492,.50,.471},
        new[]{.54,.546,.56,.576,.57,.59,.617,.626,.635,.629,.596,.591,.568,.56,.564,.533,.535}
    };
    static double Profile(double x,int layer)
    {
        double u=Math.Max(0,Math.Min(15.999,x*16));
        int i=(int)u;
        return contours[layer][i]+(contours[layer][i+1]-contours[layer][i])*(u-i);
    }
    static void Relief()
    {
        int[] map=new int[W*H];
        for (int layer=0;layer<5;layer++)
        {
            int steps=280-layer*34;
            var height=new double[steps+1,W];
            Parallel.For(0,steps+1,k=>{
                double d=k/(double)steps, v=17*layer+d*0.88;
                for(int i=0;i<W;i++)
                {
                    double u=i/(double)W;
                    double x=u + d*(u-0.5)*0.13 + (N(39*u,v+62)-.5)*.017;
                    double f=0, weight=.07;
                    double a=x*14.7+38, b=v;
                    for(int octave=0;octave<7;octave++)
                    {
                        f+=(Math.Abs(N(a,b)-0.48)-0.16)*weight;
                        double t=a;
                        a=1.94*a+0.83*b; b=-0.83*t+1.94*b;
                        weight*=.55;
                    }
                    height[k,i] = Profile(x,layer) + (f + .036*(N(12*x,layer*4.7+4)-.5))*(1.28-layer*.18)
                        + (0.39-layer*.067)*d;
                }
            });
            Parallel.For(0,W,i=>{
                int left=Math.Max(0,i-1),right=Math.Min(W-1,i+1);
                int prev=(int)(height[0,i]*H);
                for(int k=1;k<=steps;k++)
                {
                    double h=height[k,i];
                    int y=(int)(h*H);
                    if(y>=prev && prev<746)
                    {
                        double slope=(height[k,right]-height[k,left])*H*.5;
                        double z=(height[k,i]-height[k-1,i])*H;
                        double normal = slope/Math.Sqrt(0.65+slope*slope+z*z*.21);
                        double rock= 0.31+Math.Min(.37,z*.11)+.18*(N(i*.096,k*.07)-.5)+.11*(N(i*.63,k*.38)-.5);
                        double prox=0.13+layer*.174 + .118*k/steps;
                        int pixel=Packed(prox, .5+normal*.48, rock);
                        for (int row=Math.Max(0,prev);row<=Math.Min(y,746);row++) map[row*W+i]=pixel;
                    }
                    prev=y;
                }
            });
        }
        Map("terrain",W,H,map);
    }

    static Color RGB(int hex) {return Color.FromArgb(255,Color.FromArgb(hex));}
    static Color Shade(Color c,float factor)
    {
        return Color.FromArgb(Math.Min(255,(int)(c.R*factor)), Math.Min(255,(int)(c.G*factor)), Math.Min(255,(int)(c.B*factor)));
    }
    static void Rect(Graphics g,Color c,float x,float y,float w,float h)
    {
        using (var brush=new SolidBrush(c)) g.FillRectangle(brush,x,y,w,h);
    }
    static void Poly(Graphics g,Color c,params float[] xy)
    {
        var p=new PointF[xy.Length/2];
        for(int i=0;i<p.Length;i++) p[i]=new PointF(xy[2*i],xy[2*i+1]);
        using (var brush=new SolidBrush(c)) g.FillPolygon(brush,p);
    }
    static void Pine(Graphics g,float x,float baseY,float h,Color color)
    {
        float lean=h*(R()-.5f)*.089f, width=.12f+R()*.103f;
        var state=g.Save();
        g.TranslateTransform(x,baseY);
        g.RotateTransform(lean/h*57);
        Poly(g,Shade(color,.81f),0,-h,h*.018f,0,-h*.017f,0);
        int layers=(int)Math.Min(25,5+h*.119f);
        for(int k=layers;k>=0;k--)
        {
            float f=(k+R()*.7f)/(layers+1), root=h*(-.99f+.79f*f);
            for(int sign=-1;sign<=1;sign+=2)
            {
                float w=sign*h*width*(.62f+R()*.51f)*(.10f+.90f*f);
                float drop=h*(.02f+.06f*R()+.08f*f);
                Color c=Shade(color,.79f+R()*.28f+(sign==1?.082f:0));
                Poly(g,c,0,root-h*.032f,w*.36f,root+drop*.42f,w*.46f,root+drop*.31f,
                    w*.52f,root+drop*.53f,w,root+drop*.83f,w*.79f,root+drop,
                    w*.87f,root+drop*1.15f,w*.45f,root+drop,w*.52f,root+drop+h*.029f,0,root+drop*.87f+h*.04f);
                if(h>56)
                    for(int j=0;j<6;j++)
                    {
                        float t=R(), px=w*t,py=root+drop*t;
                        Poly(g,c,px,py,px+w*(.15f+R()*.24f),py+R()*drop*.59f,px,py+h*.038f);
                    }
            }
        }
        g.Restore(state);
    }
    static void Maple(Graphics g,float x,float y,float h,Color c)
    {
        Rect(g,Shade(c,.56f),x-.024f*h,y-h*.8f,.05f*h,h*.8f);
        using(var b=new SolidBrush(c))
        for(int j=0;j<42;j++)
        {
            float t=R()*6.283f, d=(float)Math.Sqrt(R())*.35f;
            float dx=(float)Math.Cos(t)*d,dy=(float)Math.Sin(t)*d;
            float r=h*(.064f+.133f*R());
            b.Color=Shade(c,.84f+R()*.26f-.46f*dy+.14f*dx);
            g.FillEllipse(b,x+dx*h-r,y+(dy-.60f)*h-r,2*r,2*r);
        }
    }

    // Two RGB strips in the unused sky portion of the woodland atlas.
    // Each window belongs to one channel, so its core and halo fade together.
    static readonly System.Collections.Generic.List<PointF> windows = new System.Collections.Generic.List<PointF>();
    static void WindowLights(Bitmap bmp)
    {
        const int top=688, rows=64;
        var light=new double[6,rows,W];
        for(int i=0;i<windows.Count;i++)
        {
            var p=windows[i];
            int group=(i*5+i/3*2)%6;
            double gain=.76+.24*N(i*2.37,42);
            // Read the finished facade, including trees in front of the glass.
            for(int y=(int)p.Y-3;y<=(int)p.Y+3;y++)
            for(int x=(int)p.X-2;x<=(int)p.X+2;x++)
            {
                Color c=bmp.GetPixel(x,y);
                double visible=Math.Min(1,(c.R-c.B-104)/144.0);
                if(visible<=0) continue;
                double energy=gain*visible;
                light[group,y-top,x]+=.79*energy;
                for(int dy=-17;dy<=17;dy++)
                for(int dx=-17;dx<=17;dx++)
                {
                    double r2=dx*dx+dy*dy;
                    light[group,y-top+dy,x+dx]+=energy*(.031*Math.Exp(-r2/16)+.006*Math.Exp(-r2/94));
                }
            }
        }
        for(int ch=0;ch<6;ch+=3)
        for(int y=0;y<rows;y++)
        for(int x=0;x<W;x++)
            bmp.SetPixel(x,y+rows*(ch/3),Color.FromArgb(Packed(light[ch,y,x],light[ch+1,y,x],light[ch+2,y,x])));
    }

    static void House(Graphics g,float x,float y,float scale,bool chimney)
    {
        var s=g.Save();
        g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);
        var roof=RGB(0x42495b);
        Rect(g,RGB(0xb39272),-14,-13,15,13);
        Rect(g,RGB(0xf5d7a5),1,-13,13,13);
        Poly(g,RGB(0xffedc2),1,-13,7,-21,14,-13);
        Rect(g,RGB(0x65483d),-15,-2,30,2);
        if(chimney) Rect(g,RGB(0x664c4a),-8,-25,3,11);
        Poly(g,roof,-17,-12,-10,-21,7,-21,.5f,-12);
        Poly(g,RGB(0x342f3a),5.6f,-21,8,-21,16,-12,13,-12);
        Rect(g,RGB(0x745041),2,-9,4.5f,8);
        for(int j=0;j<3;j++)
        {
            float px=j==2?9:-12+6*j;
            Rect(g,roof,px-.6f,-9,4,5);
            windows.Add(new PointF(x+(px+1.35f)*scale,y-6.7f*scale));
            Rect(g,RGB(0xff7807),px,-8.5f,2.7f,3.6f);
        }
        Rect(g,roof,6,-15,2.5f,2.5f);
        g.Restore(s);
    }

    static void Woodland()
    {
        using(var bmp=new Bitmap(W,H,PixelFormat.Format32bppArgb))
        using(var g=Graphics.FromImage(bmp))
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            const float bank=732;
            for(int layer=0;layer<2;layer++)
            for(int i=-10;i<W+10;i+=3)
            {
                float u=i/(float)W;
                float f=(float)Math.Pow(Math.Abs(u-.49)*2,2);
                float h=(8+f*63+14*(float)N(i*.013,layer+88))*(.52f+.55f*R());
                if(u>.36 && u<.66) h*=.36f;
                if(layer==0) Pine(g,i,bank+2,h,RGB(0x40706b));
                else if(R()<.53f) Maple(g,i,bank,h*.53f, R()<.21f?RGB(0x9a963d):RGB(0x527146));
            }
            Rect(g,RGB(0x3c534b),0,bank-5,W,5);
            float[] homes={.111f,.137f,.156f,.191f,.214f,.234f,.266f,.301f,.322f,.686f,.707f,.73f,.772f,.792f,.807f,.848f,.873f};
            for(int i=0;i<homes.Length;i++)
            {
                float size=.68f+R()*.51f;
                if(i==4||i==11) size=1.21f;
                House(g,homes[i]*W,bank-2-R()*3,size,i==4||i==11||i==14);
            }
            for(int i=0;i<150;i++)
            {
                float x=R()*W;
                if(x>W*.34 && x<W*.676) continue;
                if(i%3==0) Pine(g,x,bank,7+R()*19,RGB(0x284d46));
                else Maple(g,x,bank,3+R()*8,RGB(0x45634a));
            }
            Rect(g,RGB(0x253f41),0,bank-2,W,2);
            // Bottom of the atlas is the foreground. Stagger silhouettes so
            // ducks have open water and the two shores are distinct.
            for(int layer=0;layer<4;layer++)
            {
                Color c=RGB(new[]{0x427b71,0x255e53,0x194740,0x0b3335}[layer]);
                // Paint the base first so subsequent rows never cover other trees.
                for(int x=0;x<W;x+=4)
                {
                    double u=x/(double)W, edge=Math.Min(1,Math.Abs(u-.495)*2);
                    float y=(float)(1080+layer*79-211*Math.Pow(edge,1.52)+74*(N(u*6,layer+31)-.5));
                    if (y<H) Rect(g,c,x,y,4.5f,H-y+1);
                }
                for(int x=-30;x<W+40;x+=4+layer*4)
                {
                    double u=x/(double)W, edge=Math.Min(1,Math.Abs(u-.495)*2);
                    float y=(float)(1080+layer*79-211*Math.Pow(edge,1.52)+74*(N(u*6,layer+31)-.5));
                    float h=(float)((22+layer*12+(24+layer*41)*edge*edge)*(.44+R()*.82));
                    if(y-h>H+5) continue;

                    if(layer<4)
                    {
                        // Stagger the interior canopy instead of stretching the
                        // first line of silhouettes into a flat hillside.
                        for(float sy=y+9;sy<H+45;sy+=10+layer*6)
                        {
                            float px=x+R()*9;
                            Color t=Shade(c,.67f+R()*.49f);
                            float ht=(24+layer*18)*(.73f+R()*.61f);
                            if(R()<.21f) Maple(g,px,sy,ht*.61f,R()<.33f?RGB(0x838239):RGB(0x416148));
                            else Pine(g,px,sy,ht,t);
                        }
                    }
                    Pine(g,x,y,h,Shade(c,.77f+R()*.42f));
                    if(R()<.27) Maple(g,x+8,y,h*.57f,R()<.63f?RGB(0x7c8038):RGB(0x345435));
                }
            }
            Pine(g,94,1149,342,RGB(0x0d292c));
            Pine(g,179,1188,300,RGB(0x153635));
            Pine(g,1993,1163,404,RGB(0x092528));
            Pine(g,1899,1158,257,RGB(0x0a3130));
            g.Flush();
            WindowLights(bmp);
            bmp.Save("dist/woods.png",ImageFormat.Png);
        }
    }
    static void Main()
    {
        dice.NextBytes(table);
        Clouds(); Relief(); Woodland();
    }
}
