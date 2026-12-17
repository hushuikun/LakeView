using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

// A private WGL context per monitor. Pass one renders the actual sky and far
// shore. Pass two samples it above and below the waterline, then adds the
// fishing bank and transparent wildlife. Layered desktops present an offscreen frame via GDI.
internal sealed class GpuScene : IDisposable
{
    readonly IntPtr window;
    IntPtr dibPixels;
    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo
    {
        internal uint bytes;
        internal int width,height;
        internal ushort planes,bits;
        internal uint compression,imageSize;
        internal int xDensity,yDensity;
        internal uint colours,important;
    }
    [DllImport("gdi32.dll")]
    static extern int SetDIBitsToDevice(IntPtr dc,int x,int y,uint width,uint height,int sx,int sy,
        uint start,uint lines,IntPtr pixels,ref BitmapInfo header,uint mode);

    // GL and a positive-height DIB both start at the bottom left. Reuse
    // one BGRA buffer instead of allocating and flipping a bitmap per frame.
    internal void Present(Graphics target)
    {
        if(previewBuffer==0) throw new InvalidOperationException("No offscreen target");
        if(dibPixels==IntPtr.Zero) dibPixels=Marshal.AllocHGlobal(checked(size.Width*size.Height*4));
        glReadPixels(0,0,size.Width,size.Height,0x80E1,0x1401,dibPixels);
        CheckError();
        var info=new BitmapInfo{bytes=(uint)Marshal.SizeOf(typeof(BitmapInfo)),width=size.Width,
            height=size.Height,planes=1,bits=32};
        var destination=target.GetHdc();
        try
        {
            if(SetDIBitsToDevice(destination,0,0,(uint)size.Width,(uint)size.Height,0,0,0,
                (uint)size.Height,dibPixels,ref info,0)<=0) throw new InvalidOperationException("Layered blit failed");
        }
        finally { target.ReleaseHdc(destination); }
    }
    IntPtr dc, context;
    readonly Size size;
    internal Size SceneSize { get; private set; }
    uint program, fbo, sceneTexture, motionTexture, previewBuffer;
    readonly Dictionary<string,int> locations = new Dictionary<string,int>();
    readonly Bitmap overlay;
    uint boltTexture, starTexture, shoreTexture, panoramaTexture;
    WaterScene? panorama;
    WaterScene? shoreWater;
    bool shoreFishing;
    int shoreRig=-1;
    int[] stars;
    Sky starSky;
    double starEpoch;
    int? lastShape;
    internal string Device {get; private set;}

    delegate uint NewShader(uint kind);
    delegate void Source(uint shader,int count,ref IntPtr bytes,IntPtr length);
    delegate void ObjectAction(uint name);
    delegate void Info(uint id,int maximum,out int length,StringBuilder text);
    delegate void Check(uint id,uint key,out int value);
    delegate uint NewProgram();
    delegate void Attach(uint program,uint shader);
    delegate int Location(uint program,string name);
    delegate void SetSampler(int id,int unit);
    delegate void Set4(int id,float a,float b,float c,float d);
    delegate int SwapInterval(int interval);
    ActiveTexture active;
    delegate void ActiveTexture(uint unit);
    GenFramebuffers gen;
    BindFramebuffer bind;
    FramebufferTexture attach;
    CheckFramebuffer check;
    Set4 set;
    Location locate;
    ObjectAction use;

    internal GpuScene(IntPtr handle,Size resolution,bool preview)
    {
        window=handle;
        size=resolution;
        try
        {
            dc=GetDC(handle);
            var format=new PixelFormat {Size=(ushort)Marshal.SizeOf(typeof(PixelFormat)),Version=1,Flags=0x25,ColorBits=32,AlphaBits=8};
            int id=ChoosePixelFormat(dc,ref format);
            if(id==0 || !SetPixelFormat(dc,id,ref format)) throw new InvalidOperationException("No GL pixel format");
            context=wglCreateContext(dc);
            MakeCurrent();
            Device=Marshal.PtrToStringAnsi(glGetString(0x1F01)) ?? "unknown";
            if(Device.Contains("GDI Generic")) throw new NotSupportedException("No graphics driver");
            try { Load<SwapInterval>("wglSwapIntervalEXT")(0); } catch(NotSupportedException) {}
            active=Load<ActiveTexture>("glActiveTexture");
            gen=Load<GenFramebuffers>("glGenFramebuffers");
            bind=Load<BindFramebuffer>("glBindFramebuffer");
            attach=Load<FramebufferTexture>("glFramebufferTexture2D");
            check=Load<CheckFramebuffer>("glCheckFramebufferStatus");
            set=Load<Set4>("glUniform4f");
            locate=Load<Location>("glGetUniformLocation");
            use=Load<ObjectAction>("glUseProgram");
            program=Build();
            use(program);
            var sampler=Load<SetSampler>("glUniform1i");
            string[] names={"field","relief","grove","reflection","visitors","bolt","starMap","shore"};
            for(int i=0;i<names.Length;i++) sampler(Index(names[i]),i);
            for(int i=0;i<2;i++)
            {
                using(var stream=Resource(i==0 ? "noise.png" : "terrain.png"))
                using(var bmp=new Bitmap(stream))
                    Upload(Texture(i,bmp.Size,i==0),bmp);
            }
            panoramaTexture=Texture(2,new Size(2048,1152),false);
            SceneSize=size;
            sceneTexture=Texture(3,size,false);
            fbo=Target(sceneTexture);
            if(preview) previewBuffer=Target(Texture(3,size,false));
            overlay=new Bitmap(1280,720,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            motionTexture=Texture(4,overlay.Size,false);
            boltTexture=Texture(5,new Size(Storm.Width,Storm.Height),false);
            starTexture=Texture(6,new Size(size.Width,(size.Height+1)/2),false);
            // Below the bank, the float strip and movable pole share one texture slot.
            shoreTexture=Texture(7,new Size(1920,1020),false);
            Upload(shoreTexture,TackleArt.Floats,540);
            glViewport(0,0,size.Width,size.Height);
            CheckError();
        }
        catch { Dispose(); throw; }
    }

    static Stream Resource(string name)
    {
        var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if(stream==null) throw new FileNotFoundException(name);
        return stream;
    }

    uint Build()
    {
        string text;
        using(var r=new StreamReader(Resource("Lake.frag"))) text=r.ReadToEnd();
        uint shader=Load<NewShader>("glCreateShader")(0x8B30);
        IntPtr source=Marshal.StringToHGlobalAnsi(text);
        try { Load<Source>("glShaderSource")(shader,1,ref source,IntPtr.Zero); }
        finally {Marshal.FreeHGlobal(source);}
        Load<ObjectAction>("glCompileShader")(shader);
        Validate(shader,true);
        uint p=Load<NewProgram>("glCreateProgram")();
        Load<Attach>("glAttachShader")(p,shader);
        Load<ObjectAction>("glLinkProgram")(p);
        Validate(p,false);
        Load<ObjectAction>("glDeleteShader")(shader);
        return p;
    }

    static void Validate(uint handle,bool shader)
    {
        int result;
        Load<Check>(shader?"glGetShaderiv":"glGetProgramiv")(handle,shader?0x8B81u:0x8B82u,out result);
        if(result!=0) return;
        var error=new StringBuilder(8192);
        Load<Info>(shader?"glGetShaderInfoLog":"glGetProgramInfoLog")(handle,error.Capacity,out result,error);
        throw new InvalidOperationException(error.ToString());
    }

    uint Target(uint texture)
    {
        uint target;
        gen(1,out target);
        bind(0x8D40,target);
        attach(0x8D40,0x8CE0,0x0DE1,texture,0);
        if(check(0x8D40)!=0x8CD5) throw new InvalidOperationException("Incomplete GL target");
        return target;
    }

    uint Texture(int slot,Size resolution,bool repeat)
    {
        uint tex;
        active(0x84C0u+(uint)slot);
        glGenTextures(1,out tex);
        glBindTexture(0x0DE1,tex);
        glTexParameteri(0x0DE1,0x2801,0x2601);
        glTexParameteri(0x0DE1,0x2800,0x2601);
        glTexParameteri(0x0DE1,0x2802,repeat?0x2901:0x812F);
        glTexParameteri(0x0DE1,0x2803,repeat?0x2901:0x812F);
        glTexImage2D(0x0DE1,0,0x8058,resolution.Width,resolution.Height,0,0x80E1,0x1401,IntPtr.Zero);
        return tex;
    }

    static void Upload(uint texture,Bitmap image,int y=0,int x=0)
    {
        var rect=new Rectangle(Point.Empty,image.Size);
        var data=image.LockBits(rect,ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try
        {
            glBindTexture(0x0DE1,texture);
            glTexSubImage2D(0x0DE1,0,x,y,rect.Width,rect.Height,0x80E1,0x1401,data.Scan0);
        }
        finally {image.UnlockBits(data);}
    }

    int Index(string name)
    {
        int loc;
        if(!locations.TryGetValue(name,out loc)) locations[name]=loc=locate(program,name);
        return loc;
    }
    void Four(string name,double a,double b,double c,double d)
    {
        set(Index(name),(float)a,(float)b,(float)c,(float)d);
    }

    static void Quad(float lower)
    {
        glBegin(7);
        glVertex2f(-1,lower);glVertex2f(1,lower);glVertex2f(1,1);glVertex2f(-1,1);
        glEnd();
    }

    internal void Draw(Sky sky,Motion movement,double t,double travel,RenderQuality quality=RenderQuality.High,Action<Bitmap> banner=null)
    {
        MakeCurrent();
        // Share the existing grove slot. Switching scenes reuses one allocation.
        if(panorama!=sky.Water)
        {
            active(0x84C2);
            using(var stream=Resource(SceneOptions.Panorama(sky.Water)))
            using(var bmp=new Bitmap(stream)) Upload(panoramaTexture,bmp);
            panorama=sky.Water;
        }
        var w=sky.Weather;
        double visibility=StarField.Visibility(sky);
        if (visibility>0 && sky!=starSky)
        {
            int rows=(size.Height+1)/2;
            if(stars==null) stars=new int[size.Width*rows];
            StarField.Render(stars,size,sky);
            active(0x84C6);
            glBindTexture(0x0DE1,starTexture);
            UploadStars(0x0DE1,0,0,0,size.Width,rows,0x80E1,0x1401,stars);
            starSky=sky;
            starEpoch=t;
        }
        // Between 15-second sky samples, compensate for sidereal rotation.
        double angle=sky.Live ? Math.Min(18,Math.Max(0,t-starEpoch))*(2*Math.PI/86164.09) : 0;
        Four("starlight",visibility,size.Height/(double)((size.Height+1)/2),Math.Cos(sky.Latitude),Math.Sin(sky.Latitude));
        Four("pole",sky.GalacticPole.x,sky.GalacticPole.y,sky.GalacticPole.z,angle);
        Four("center",sky.GalacticCenter.x,sky.GalacticCenter.y,sky.GalacticCenter.z,0);
        var storm=Storm.At(w,t);
        if (storm.Flash>.002 && lastShape!=storm.Shape)
        {
            using(var mask=new Bitmap(Storm.Width,Storm.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using(var g=Graphics.FromImage(mask)) storm.PaintChannel(g);
                active(0x84C5);
                Upload(boltTexture,mask);
            }
            lastShape=storm.Shape;
        }
        bool sea=sky.Water==WaterScene.Sea;
        if(shoreWater!=sky.Water || shoreFishing!=movement.Fishing || shoreRig!=movement.Rig)
        {
            active(0x84C7);
            using(var bmp=TackleArt.Shore(sky.Water,movement.Fishing,movement.Rig)) Upload(shoreTexture,bmp);
            if(movement.Fishing)
                using(var pole=TackleArt.Pole(movement.Gear,sea)) Upload(shoreTexture,pole,540,128);
            shoreRig=movement.Rig;
            shoreWater=sky.Water;
            shoreFishing=movement.Fishing;
        }
        var pose=movement.FloatPose(sky,t);
        Four("swing",Math.Cos(pose.Angle),Math.Sin(pose.Angle),pose.Hand.X,pose.Hand.Y);
        Four("blank",pose.Bend,movement.Fishing ? 1 : 0,Motion.Grip.X,Motion.Grip.Y);
        Four("fishing",movement.Fishing && movement.LineOut && !movement.Casting ? pose.RodEnd.X : -1,
            pose.RodEnd.Y,pose.Foot.X,pose.Foot.Y);
        var paint=FloatStyle.All[movement.FloatIndex].Paint;
        Four("floatPaint",paint.R/255.0,paint.G/255.0,paint.B/255.0,movement.FloatIndex+4*movement.SpriteRow(sky));
        Four("tug",pose.Depth,pose.Lean,pose.Tension,pose.Wake);
        Four("squall",storm.Gust,storm.Flash,storm.X,(int)sky.Water);
        bool animated=movement.Casting || movement.Wishing || movement.Current!=Motion.Visitor.None || Motion.Falling(sky);
        if(animated)
        {
            using(var g=Graphics.FromImage(overlay))
            {
                g.Clear(Color.Transparent);
                movement.Draw(g,overlay.Size,sky,t,true);
            }
            active(0x84C4);
            Upload(motionTexture,overlay);
        }
        Four("sun",sky.Sun.X/1000,sky.Sun.Y/420,sky.SunStrength,sky.Light);
        Four("moon",sky.Moon.X/1000,sky.Moon.Y/420,sky.MoonStrength,sky.Fraction);
        Four("season",sky.Spring,sky.Autumn,sky.Frost,sky.Snow);
        Four("air",Landscape.Overcast(w),sky.Warmth,sky.Dawn,sky.Wind);
        Four("conditions",w!=null&&w.Rain?1:0,w!=null&&w.Fog?1:0,w!=null&&w.weather_code>=95?1:0,sky.Limb*Sky.Rad);
        Four("clock",t,travel,animated?1:0,1.0*size.Width/size.Height);
        // Scale only the distant scene sampled by the sky and lake. Composite the
        // water, fishing tackle, shore and wildlife at the native viewport.
        var target=RenderOptions.Resolution(size,quality);
        active(0x84C3);
        bind(0x8D40,fbo);
        if(target!=SceneSize)
        {
            glBindTexture(0x0DE1,sceneTexture);
            glTexImage2D(0x0DE1,0,0x8058,target.Width,target.Height,0,0x80E1,0x1401,IntPtr.Zero);
            if(check(0x8D40)!=0x8CD5) throw new InvalidOperationException("Incomplete scene target");
            SceneSize=target;
        }
        glBindTexture(0x0DE1,0);
        Four("starGrid",size.Width,(size.Height+1)/2,0,0);
        Four("screen",target.Width,target.Height,0,0);
        glViewport(0,0,target.Width,target.Height);
        Quad(sky.Water==WaterScene.Stream ? -.37f : -.29f);
        bind(0x8D40,previewBuffer);
        glViewport(0,0,size.Width,size.Height);
        glBindTexture(0x0DE1,sceneTexture);
        Four("screen",size.Width,size.Height,1,0);
        Quad(-1);
        CheckError();
        // Read only our own horizon strip, before swapping the back buffer.
        if(banner!=null)
        {
            var area=Landscape.Horizon(size);
            using(var strip=ReadFrame(area)) banner(new Bitmap(strip,808,182));
        }
        if(previewBuffer==0 && !SwapBuffers(dc)) throw new InvalidOperationException("Swap failed");
    }

    internal Bitmap Snapshot()
    {
        if(previewBuffer==0) throw new InvalidOperationException("No preview buffer");
        return ReadFrame(new Rectangle(Point.Empty,size));
    }

    Bitmap ReadFrame(Rectangle area)
    {
        var frame=new Bitmap(area.Width,area.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            var data=frame.LockBits(new Rectangle(Point.Empty,area.Size),ImageLockMode.WriteOnly,frame.PixelFormat);
            try { glReadPixels(area.X,size.Height-area.Bottom,area.Width,area.Height,0x80E1,0x1401,data.Scan0); }
            finally {frame.UnlockBits(data);}
            CheckError();
            frame.RotateFlip(RotateFlipType.RotateNoneFlipY);
            return frame;
        }
        catch { frame.Dispose(); throw; }
    }

    public void Dispose()
    {
        if(dibPixels!=IntPtr.Zero){Marshal.FreeHGlobal(dibPixels);dibPixels=IntPtr.Zero;}
        if(overlay!=null) overlay.Dispose();
        if(context!=IntPtr.Zero)
        {
            wglMakeCurrent(IntPtr.Zero,IntPtr.Zero);
            wglDeleteContext(context);
            context=IntPtr.Zero;
        }
        if(dc!=IntPtr.Zero){ReleaseDC(window,dc);dc=IntPtr.Zero;}
    }
    [DllImport("opengl32.dll",EntryPoint="glTexSubImage2D")] static extern void UploadStars(uint target,int level,int x,int y,int w,int h,uint format,uint type,[In] int[] data);
    [DllImport("opengl32.dll")] static extern void glTexSubImage2D(uint target,int level,int x,int y,int w,int h,uint format,uint type,IntPtr data);
    [DllImport("gdi32.dll")] static extern bool SwapBuffers(IntPtr dc);
    private static T Load<T>(string name) where T : class
    {
        IntPtr address = wglGetProcAddress(name);
        if (address == IntPtr.Zero || address.ToInt64() == -1 || address.ToInt64() <= 3)
            throw new NotSupportedException(name + " unavailable.");
        return Marshal.GetDelegateForFunctionPointer(address, typeof(T)) as T;
    }

    private void MakeCurrent()
    {
        if (context == IntPtr.Zero || !wglMakeCurrent(dc, context))
            throw new InvalidOperationException("OpenGL context unavailable.");
    }

    private static void CheckError()
    {
        uint error = glGetError();
        if (error != 0) throw new InvalidOperationException("OpenGL error 0x" + error.ToString("X") + ".");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PixelFormat
    {
        internal ushort Size, Version;
        internal uint Flags;
        internal byte Type, ColorBits, RedBits, RedShift, GreenBits, GreenShift, BlueBits, BlueShift,
            AlphaBits, AlphaShift, AccumBits, AccumRedBits, AccumGreenBits, AccumBlueBits, AccumAlphaBits,
            DepthBits, StencilBits, AuxBuffers, LayerType, Reserved;
        internal uint LayerMask, VisibleMask, DamageMask;
    }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void GenFramebuffers(int count, out uint id);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void BindFramebuffer(uint target, uint id);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void FramebufferTexture(uint target, uint attachment, uint textureTarget, uint texture, int level);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate uint CheckFramebuffer(uint target);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern int ChoosePixelFormat(IntPtr dc, ref PixelFormat format);
    [DllImport("gdi32.dll")] private static extern bool SetPixelFormat(IntPtr dc, int index, ref PixelFormat format);
    [DllImport("opengl32.dll")] private static extern IntPtr wglCreateContext(IntPtr dc);
    [DllImport("opengl32.dll")] private static extern bool wglMakeCurrent(IntPtr dc, IntPtr context);
    [DllImport("opengl32.dll")] private static extern bool wglDeleteContext(IntPtr context);
    [DllImport("opengl32.dll", CharSet = CharSet.Ansi)] private static extern IntPtr wglGetProcAddress(string name);
    [DllImport("opengl32.dll")] private static extern IntPtr glGetString(uint name);
    [DllImport("opengl32.dll")] private static extern uint glGetError();
    [DllImport("opengl32.dll")] private static extern void glGenTextures(int count, out uint id);
    [DllImport("opengl32.dll")] private static extern void glBindTexture(uint target, uint id);
    [DllImport("opengl32.dll")] private static extern void glTexParameteri(uint target, uint name, int value);
    [DllImport("opengl32.dll")] private static extern void glTexImage2D(uint target, int level, int format, int width, int height, int border, uint inputFormat, uint type, IntPtr data);
    [DllImport("opengl32.dll")] private static extern void glViewport(int x, int y, int width, int height);
    [DllImport("opengl32.dll")] private static extern void glBegin(uint mode);
    [DllImport("opengl32.dll")] private static extern void glEnd();
    [DllImport("opengl32.dll")] private static extern void glVertex2f(float x, float y);
    [DllImport("opengl32.dll")] private static extern void glReadPixels(int x, int y, int width, int height, uint format, uint type, IntPtr pixels);
}
