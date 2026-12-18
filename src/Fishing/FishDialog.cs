using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

// Coordinates are in a fixed design space, scaled once for DPI and small screens.
internal sealed partial class FishDialog : Form
{
    const int W=864,H=618;
    readonly FishingGame game;
    readonly Action lift;
    readonly Func<WaterScene,bool> switchWater;
    Bitmap waterCards;
    bool showingMaps;
    readonly Bitmap plates, tackle;
    Bitmap banner;
    WaterScene? bannerWater;
    static readonly Rectangle BannerArea=new Rectangle(28,89,808,182);
    internal Bitmap BannerBuffer
    {
        get { return banner ?? (banner=new Bitmap(BannerArea.Width,BannerArea.Height,PixelFormat.Format32bppArgb)); }
    }
    internal bool NeedsBanner
    {
        get { return !IsDisposed && Visible && WindowState!=FormWindowState.Minimized && tab==0 && !showingMaps && card==null; }
    }
    internal void ShowBanner(WaterScene water)
    {
        bannerWater=water;
        if(!NeedsBanner) return;
        Invalidate(BannerBounds());
    }
    bool repaintingBanner;
    Rectangle BannerBounds()
    {
        var r=BannerArea;
        float sx=ClientSize.Width/(float)W,sy=ClientSize.Height/(float)H;
        return Rectangle.FromLTRB((int)(r.Left*sx),(int)(r.Top*sy),
            (int)Math.Ceiling(r.Right*sx),(int)Math.Ceiling(r.Bottom*sy));
    }
    readonly List<KeyValuePair<Rectangle,Action>> hits=new List<KeyValuePair<Rectangle,Action>>();
    int tab,page,selection,focus=-1;
    enum Discovery { All, Found, Missing }
    Discovery discovery;
    WaterScene? selectedWater;
    WaterScene guideScene;
    static readonly WaterScene[] route={WaterScene.Lake,WaterScene.Stream,WaterScene.River,WaterScene.Sea};
    Landing confirm;
    HashSet<Landing> saleSelection;
    Landing[] pendingSale;
    bool styles;
    int gearSlot;
    int confirmStyle=-1;
    Rectangle? keyboardTarget;
    Graphics g;
    Point mouse=new Point(-1,-1);
    string feedback="";
    long until, retrieveUntil;
    long now;
    static Color C(int n) {return Color.FromArgb(255,Color.FromArgb(n));}
    static readonly Color Ink=C(0x193e42), Muted=C(0x536e70), Sea=C(0x116c67),
        Soft=C(0xe4f1eb), Paper=C(0xf3f6f2), White=Color.White, Gold=C(0x9a571b), Edge=C(0xd8e4df);
    static Bitmap LoadImage(string name)
    {
        using(var s=typeof(FishDialog).Assembly.GetManifestResourceStream(name))
        using(var b=new Bitmap(s)) return new Bitmap(b);
    }
    internal FishDialog(FishingGame value,Action reel,Func<WaterScene,bool> switchWater=null)
    {
        game=value; lift=reel; this.switchWater=switchWater;
        ResetGuide();
        Text=Ui.S("fish.title");
        FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen; AutoScaleMode=AutoScaleMode.None;
        BackColor=Paper; DoubleBuffered=true; KeyPreview=true;
        using(var dc=CreateGraphics())
        {
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            Fit(area,dc.DpiX/96f);
        }
        tackle=TackleArt.Read("tackle.png"); plates=LoadImage("fish.png");
    }
    internal void Fit(Rectangle area,float scale)
    {
        var frame=SizeFromClientSize(Size.Empty);
        scale=Math.Min(scale,Math.Min((area.Height-frame.Height-12f)/H,(area.Width-frame.Width-12f)/W));
        ClientSize=new Size(Math.Max(1,(int)(W*scale)),Math.Max(1,(int)(H*scale)));
        StartPosition=FormStartPosition.Manual;
        Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
    }
    protected override void Dispose(bool disposing)
    {
        // Window teardown can still dispatch a paint. Keep the artwork alive
        // until the native handle has been destroyed.
        bool release=disposing && !IsDisposed;
        try { base.Dispose(disposing); }
        finally
        {
            if(release) { CloseShare(); if(waterCards!=null)waterCards.Dispose(); if(tackle!=null)tackle.Dispose(); if(plates!=null)plates.Dispose(); if(banner!=null)banner.Dispose(); }
        }
    }
    internal void ApplyLanguage()
    {
        Text=Ui.S("fish.title");
        if(shared!=null) Share(shared);
        until=0;
        Invalidate();
    }
    internal void ShowPage(int target)
    {
        CloseShare();
        ResetGuide();
        retrieveUntil=0;
        saleSelection=null; pendingSale=null;
        showingMaps=false;tab=target;page=0;selection=0;confirm=null;focus=-1;until=0;
        styles=false; confirmStyle=-1; keyboardTarget=null;
        hits.Clear(); Invalidate();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(key==Keys.Escape)
        {
            if(showingMaps) ShowPage(0);
            else if(card!=null) Share(null);
            else if(pendingSale!=null || saleSelection!=null) CancelSale();
            else if(confirm!=null || confirmStyle>=0) { confirm=null; confirmStyle=-1; Invalidate(); }
            else Close();
            return true;
        }
        if(key==(Keys.Control|Keys.Tab) || key==(Keys.Control|Keys.Shift|Keys.Tab))
        {
            ShowPage((tab+((key&Keys.Shift)!=0 ? 3 : 1))%4);
            return true;
        }
        if(key==Keys.Space)
        {
            if(game.Data.Hook!=null) lift();
            else if(tab==0 && !showingMaps && card==null) game.CastNow(FishingGame.Now);
            Invalidate();
            return true;
        }
        if(card!=null && (key==(Keys.Control|Keys.C) || key==(Keys.Control|Keys.S)))
        {
            Export(key==(Keys.Control|Keys.C));return true;
        }
        if(card==null && pendingSale==null && tab==2 && key==Keys.S && game.Data.Last!=null)
        {
            Share(game.Data.Last);return true;
        }
        if(tab==3 && !styles && (key==Keys.Left || key==Keys.Right))
        {
            gearSlot=(gearSlot+(key==Keys.Left ? Tackle.Slots-1 : 1))%Tackle.Slots;
            focus=-1;keyboardTarget=null;hits.Clear();Invalidate();return true;
        }
        if(card==null && pendingSale==null && (tab==1 || tab==2))
        {
            if(key==Keys.PageUp || key==Keys.Left) { Turn(-1); return true; }
            if(key==Keys.PageDown || key==Keys.Right) { Turn(1); return true; }
        }
        if(key==Keys.Tab || key==(Keys.Shift|Keys.Tab))
        {
            if(hits.Count>0) focus=key==Keys.Tab ? (focus+1)%hits.Count :
                (focus<=0 ? hits.Count-1 : focus-1);
            if(focus>=0 && focus<hits.Count) keyboardTarget=hits[focus].Key;
            Invalidate();return true;
        }
        if(key==Keys.Enter && focus>=0 && focus<hits.Count) {ClickAt(focus);return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
    Point Design(Point p) {return new Point(p.X*W/ClientSize.Width,p.Y*H/ClientSize.Height);}
    int FindAt(Point p) {return hits.FindLastIndex(pair=>pair.Key.Contains(p));}
    protected override void OnMouseMove(MouseEventArgs e)
    {
        Point p=Design(e.Location);
        if(FindAt(mouse)!=FindAt(p)) Invalidate();
        mouse=p; Cursor=FindAt(mouse)<0?Cursors.Default:Cursors.Hand;
    }
    protected override void OnMouseLeave(EventArgs e) {mouse=new Point(-1,-1);Invalidate();}
    protected override void OnMouseClick(MouseEventArgs e)
    {
        if(e.Button==MouseButtons.Left)
        {
            keyboardTarget=null;
            ClickAt(FindAt(Design(e.Location)));
        }
    }
    void ClickAt(int index)
    {
        if(index<0 || index>=hits.Count) return;
        var action=hits[index].Value;
        hits.Clear();focus=-1;action();Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if(card==null && pendingSale==null && (tab==1 || tab==2)) Turn(e.Delta<0 ? 1 : -1);
    }
    internal void Say(string text) {feedback=text;until=FishingGame.Now+4300;}
    static GraphicsPath Curve(Rectangle r,int a)
    {
        var p=new GraphicsPath(); int d=a*2;
        p.AddArc(r.X,r.Y,d,d,180,90); p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.X,r.Bottom-d,d,d,90,90);
        p.CloseFigure();return p;
    }
    void Box(int x,int y,int w,int h,Color c,int r=10)
    {
        using(var path=Curve(new Rectangle(x,y,w,h),r))
        using(var brush=new SolidBrush(c)) g.FillPath(brush,path);
    }
    void T(string s,int x,int y,int w,int h,float size,Color c,bool bold=false,int align=0,bool wrap=false)
    {
        using(var f=new Font(Ui.FontName,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(c))
        using(var sf=new StringFormat {Alignment=(StringAlignment)align,LineAlignment=StringAlignment.Center,
            Trimming=StringTrimming.EllipsisCharacter,FormatFlags=wrap ? 0 : StringFormatFlags.NoWrap})
            g.DrawString(s??"",f,brush,new RectangleF(x,y,w,h),sf);
    }
    void Hit(int x,int y,int w,int h,Action fn)
    {
        if(fn==null) return;
        var r=new Rectangle(x,y,w,h);
        bool focused=keyboardTarget==r;
        if(r.Contains(mouse)||focused)
            using(var p=new Pen(focused?Gold:Sea,1.65f))
            using(var path=Curve(r,8))g.DrawPath(p,path);
        if(repaintingBanner) return;
        if(focused) focus=hits.Count;
        hits.Add(new KeyValuePair<Rectangle,Action>(r,fn));
    }
    void ButtonAt(string text,int x,int y,int w,Action fn,bool primary=false)
    {
        Box(x,y,w,34,fn==null?Paper:primary?Sea:Soft,8);
        T(text,x,y,w,34,14,fn==null?Muted:primary?White:Sea,true,1);
        Hit(x,y,w,34,fn);
    }
    void Art(int id,int x,int y,int w,bool known)
    {
        var src=new Rectangle((id%3)*480,(id/3)*234,480,234);
        var dst=new Rectangle(x,y,w,w*234/480);
        if(known) g.DrawImage(plates,dst,src,GraphicsUnit.Pixel);
        else using(var attr=new ImageAttributes())
        {
            var m=new ColorMatrix();
            m.Matrix00=m.Matrix11=m.Matrix22=0;
            m.Matrix40=.24f;m.Matrix41=.36f;m.Matrix42=.37f;
            attr.SetColorMatrix(m);
            g.DrawImage(plates,dst,src.X,src.Y,src.Width,src.Height,GraphicsUnit.Pixel,attr);
        }
    }
    void ResetGuide()
    {
        guideScene=game.Water.Scene;
        SelectGuide(guideScene,Discovery.All);
    }
    void SelectGuide(WaterScene? water,Discovery filter)
    {
        selectedWater=water;
        discovery=filter;
        selection=page=0;
        focus=-1;
        Invalidate();
    }
    int[] GuidePool()
    {
        // A guide filter never changes the cast or reveals an unlanded secret.
        var d=game.Data;
        return Fish.All.Where(f=>(!selectedWater.HasValue || f.LivesIn(selectedWater.Value)) &&
            (d.Count[f.Id]>0 || (!f.Secret && f.Scenes.Any(d.Unlocked)))).Select(f=>f.Id).ToArray();
    }
    int[] Filter(int[] pool)
    {
        if(discovery==Discovery.All) return pool;
        return pool.Where(id=>(game.Data.Count[id]>0)==(discovery==Discovery.Found)).ToArray();
    }
    internal int[] VisibleSpecies() {return Filter(GuidePool());}
    int Pages {get {return Math.Max(1,tab==1 ? (VisibleSpecies().Length+14)/15 : (game.Data.Bag.Count+3)/4);}}
    void Turn(int n)
    {
        int next=Math.Max(0,Math.Min(Pages-1,page+n));
        if(next==page) return;
        page=next;
        selection=page*15;confirm=null;focus=-1;keyboardTarget=null;hits.Clear();Invalidate();
    }
    void Paging()
    {
        int y=tab==1 ? 80 : 87;
        ButtonAt(Ui.S("fish.prev"),616,y,72,page>0?(Action)(()=>Turn(-1)):null);
        T((page+1)+" / "+Pages,688,y,76,34,14,Ink,true,1);
        ButtonAt(Ui.S("fish.next"),764,y,72,page+1<Pages?(Action)(()=>Turn(1)):null);
    }
    internal void Redraw() {if(Visible && WindowState!=FormWindowState.Minimized) Invalidate();}
    protected override void OnPaint(PaintEventArgs e)
    {
        if(game==null || plates==null) return;
        // Wallpaper frames must not rebuild the hit list or reset keyboard focus.
        if(NeedsBanner && hits.Count>0 && BannerBounds().Contains(e.ClipRectangle))
        {
            var state=e.Graphics.Save();
            repaintingBanner=true;
            try
            {
                BeginPaintFrame(e.Graphics,ClientSize,FishingGame.Now);
                PaintBanner();
            }
            finally { repaintingBanner=false; e.Graphics.Restore(state); g=null; }
            return;
        }
        PaintFrame(e.Graphics,ClientSize,FishingGame.Now);
    }
    void BeginPaintFrame(Graphics target,Size size,long time)
    {
        g=target;now=time;
        g.ScaleTransform(size.Width/(float)W,size.Height/(float)H);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
    }
    internal void PaintFrame(Graphics target,Size size,long time)
    {
        var state=target.Save();
        BeginPaintFrame(target,size,time);
        hits.Clear();focus=-1;
        g.Clear(Paper);
        var d=game.Data;
        g.FillRectangle(Brushes.White,0,0,W,68);
        // Small ink-water mark.
        using(var p=new Pen(Sea,2.6f))
        {
            g.DrawArc(p,29,14,37,37,184,172);
            for(int i=0;i<3;i++)g.DrawBezier(p,30+i*3,35+i*6,41,27+i*6,53,44+i*6,65-i*3,34+i*6);
        }
        T(Ui.S("app.name"),77,0,154,66,Ui.Chinese ? 21 : 14,Ink,true);
        string[] names=Ui.Group("fish.tabs");
        for(int j=0;j<4;j++)
        {
            int id=j,x=226+j*100;
            if(tab==id)Box(x+24,61,44,4,Sea,2);
            T(names[id],x,10,92,46,16,tab==id?Sea:Muted,tab==id,1);
            Hit(x,10,92,46,()=>ShowPage(id));
        }
        if(d.Hook!=null)
        {
            Box(660,12,176,44,C(0xad471d));
            T(Ui.F("fish.reelKey",game.Countdown(now)),660,12,176,44,16,White,true,1);
            Hit(660,12,176,44,lift);
        }
        else
        {
            Box(688,16,148,36,C(0xfcf0d5),18);
            T(Ui.F("fish.coins",d.Coins),688,16,148,36,16,Gold,true,1);
        }
        if(card!=null) SharePanel();
        else if(showingMaps) Maps();
        else if(tab==0) Home();
        else if(tab==1) Atlas();
        else if(tab==2) Basket();
        else if(tab==3) Store();
        if(game.Error!=null || until>now)
        {
            Box(120,555,624,47,Ink,12);
            T(game.Error??feedback,124,555,616,47,15,White,true,1);
        }
        if(focus<0) keyboardTarget=null;
        target.Restore(state);g=null;
    }
    void Switch(string key,int center,bool enabled,Action change)
    {
        T(Ui.S(key),560,center-16,197,32,16,Ink,true);
        Box(760,center-13,52,26,enabled?Sea:C(0x94aaa8),13);
        g.FillEllipse(Brushes.White,enabled?789:763,center-10,20,20);
        Hit(559,center-16,255,32,change);
    }
    void PaintBanner()
    {
        var d=game.Data;
        bool biting=d.Hook!=null;
        var area=BannerArea;
        var save=g.Save();
        using(var shape=Curve(area,15))g.SetClip(shape);
        if(banner!=null && bannerWater==game.Water.Scene) g.DrawImage(banner,area);
        else
        {
            if(waterCards==null) waterCards=LoadImage("water-cards.jpg");
            int tile=waterCards.Height/route.Length, h=waterCards.Width*area.Height/area.Width;
            g.DrawImage(waterCards,area,new Rectangle(0,(int)game.Water.Scene*tile+(tile-h)/2,waterCards.Width,h),GraphicsUnit.Pixel);
        }
        using(var wash=new LinearGradientBrush(area,Color.FromArgb(249,10,53,58),Color.FromArgb(24,10,55,60),0f))
            g.FillRectangle(wash,area);
        g.Restore(save);
        T(game.Water.Label,52,104,532,28,15,White,true);
        Box(602,99,202,36,White,10);
        T(MapTitle()+"   ›",602,99,202,36,15,Sea,true,1);
        Hit(602,99,202,36,delegate { showingMaps=true; keyboardTarget=null; until=0; });
        bool ready=game.Ready;
        var elapsed=TimeSpan.FromMilliseconds(ready ? 0 : Math.Max(0,now-d.Start));
        string stamp=((int)elapsed.TotalHours).ToString("00")+elapsed.ToString(@"\:mm\:ss");
        T(ready ? Ui.S("cast.ready") : biting ? Ui.S("fish.bite") : Ui.F("fish.wait",stamp),51,139,490,49,30,White,true);
        T(Ui.S(biting ? "fish.limit" : ready ? "cast.hint" : d.AutoLift ? "lift.hint" : d.ManualCast ? "cast.manual" : "fish.background"),53,190,540,27,15,White);
        T(Ui.F("fish.stats",d.Total,d.Count.Count(n=>n>0),d.Escaped),53,225,520,25,14,White);
        if(d.Wishes>0)
        {
            Box(560,218,244,35,C(0x183a49),14);
            T(Ui.F("fish.wishes",d.Wishes),560,218,244,35,14,C(0xffdf91),true,1);
        }
        if(biting)
        {
            Box(602,138,202,66,C(0xb34821),13);
            T(Ui.F("fish.reel",game.Countdown(now)),602,138,202,66,22,White,true,1);
            Hit(602,138,202,66,lift);
        }
        else if(ready)
        {
            Box(602,146,202,55,Sea,12);
            T(Ui.S("cast.key"),602,146,202,55,20,White,true,1);
            Hit(602,146,202,55,delegate { retrieveUntil=0; game.CastNow(FishingGame.Now); });
        }
        else if(d.ManualCast && game.Active)
        {
            ButtonAt(Ui.S(now<retrieveUntil ? "cast.confirm" : "cast.retrieve"),602,151,202,delegate {
                long clicked=FishingGame.Now;
                if(clicked<retrieveUntil) { retrieveUntil=0; game.Retrieve(clicked); }
                else retrieveUntil=clicked+3500;
            });
        }
    }
    void Home()
    {
        PaintBanner();
        var d=game.Data;
        bool biting=d.Hook!=null;
        Box(28,289,495,303,White,14);
        T(Ui.S("fish.choose"),48,302,144,35,18,Ink,true);
        T(Ui.S(d.ManualCast ? "cast.cost" : "fish.cost"),188,302,315,35,13,Muted,false,2);
        for(int j=0;j<Fish.Baits.Length;j++)
        {
            int id=j,x=48+j%3*154,y=344+j/3*67;
            bool selected=d.Bait==id,stock=id==0||d.Stock[id]>0;
            Box(x,y,145,60,selected?Sea:Paper);
            TackleArt.Icon(g,tackle,TackleArt.BaitIcon(id),new Rectangle(x+6,y+3,32,32));
            T(Fish.Baits[id],x+42,y+3,102,29,Ui.Chinese?16:13,selected?White:Ink,true);
            string label=id==0 ? Ui.S("fish.free") : stock ? Ui.F("fish.left",d.Stock[id]) :
                Ui.S(selected ? "fish.lastBait" : "fish.refill");
            T(label,x+10,y+30,125,24,13,selected?White:Muted);
            if(selected)
            {
                T("✓",x+117,y+29,22,25,15,White,true,1);
                continue;
            }
            Hit(x,y,145,60,delegate{
                if(!stock) ShowPage(3);
                else { retrieveUntil=0; if(!game.Equip(id,FishingGame.Now)) Say(Ui.S("fish.busy")); }
            });
        }
        T(Fish.Baits[d.Bait],208,479,291,27,15,Sea,true);
        T(Fish.Lures[d.Bait],208,505,291,29,14,Muted);
        T(Ui.S("fish.dough"),48,549,455,25,13,Muted);
        Box(541,289,295,303,White,14);
        Switch("cast.auto",312,!d.ManualCast,delegate { retrieveUntil=0; game.ToggleCast(FishingGame.Now); });
        Switch("lift.auto",344,d.AutoLift,delegate { retrieveUntil=0; game.ToggleAutoLift(FishingGame.Now); });
        Switch("alert.switch",376,d.Notify,game.Notifications);
        Switch("cast.animation",408,d.CastAnimation,game.ToggleCastAnimation);
        Switch("catch.switch",440,d.CatchAnimation,game.ToggleAnimation);
        using(var pen=new Pen(Edge))g.DrawLine(pen,562,461,814,461);
        T(Ui.S("fish.log"),560,462,135,40,16,Ink,true);
        if(d.Last!=null && !biting && d.Message!="log.recast" && d.Message!="log.autoMiss")Art(d.Last.Id,715,462,84,true);
        else
        {
            using(var p=new Pen(Sea,2)) g.DrawEllipse(p,719,491,72,8);
            TackleArt.Icon(g,tackle,FloatIcon(d.FloatIndex),new Rectangle(736,462,38,38));
        }
        T(d.Status,548,503,281,40,13,Sea,true,1,true);
        bool canShare=d.Last!=null && !biting;
        ButtonAt(Ui.F("fish.toBasket",d.Bag.Count),560,545,canShare?164:255,()=>ShowPage(2));
        if(canShare) ButtonAt(Ui.S("share.action"),732,545,83,delegate {ShowPage(2);Share(d.Last);},true);
    }
    string MapTitle()
    {
        return Ui.S("maps.title")+"   "+route.Count(game.Data.Unlocked)+" / "+route.Length;
    }
    void Maps()
    {
        var d=game.Data;
        if(waterCards==null) waterCards=LoadImage("water-cards.jpg");
        T(MapTitle(),32,79,420,37,21,Ink,true);
        ButtonAt(Ui.S("maps.back"),690,82,146,()=>ShowPage(0));
        T(Ui.S(d.Hook!=null ? "scene.hooked" : d.NeedsSpecies ? "scene.collect" : "maps.keep"),
            33,117,790,26,14,d.Hook!=null ? Gold : Muted);
        for(int i=0;i<route.Length;i++)
        {
            var water=route[i];
            bool open=d.Unlocked(water), here=game.Water.Scene==water;
            int y=154+i*112;
            Box(28,y,808,102,here ? Soft : White,14);
            var photo=new Rectangle(40,y+9,164,84);
            var state=g.Save();
            using(var clip=Curve(photo,9)) g.SetClip(clip);
            int tile=waterCards.Height/route.Length;
            g.DrawImage(waterCards,photo,new Rectangle(0,(int)water*tile,waterCards.Width,tile),GraphicsUnit.Pixel);
            g.Restore(state);
            T(SceneOptions.WaterNames[(int)water],225,y+14,330,35,19,Ink,true);
            if(open)
            {
                var species=Fish.All.Where(f=>f.LivesIn(water) && (!f.Secret || d.Count[f.Id]>0)).ToArray();
                T(Ui.F("maps.found",species.Count(f=>d.Count[f.Id]>0),species.Length),225,y+48,444,30,14,Muted);
                if(here) T(Ui.S("maps.here"),690,y+34,124,34,15,Sea,true,1);
                else ButtonAt(Ui.S("maps.go"),690,y+34,124,
                    d.Hook!=null || !game.Active || switchWater==null ? null : (Action)delegate {
                        if(switchWater(water)) ShowPage(0);
                    },true);
            }
            else
            {
                T(Ui.S("scene.locked"),690,y+34,124,34,14,Muted,true,1);
                T(d.Progress(water),225,y+46,454,42,14,Muted,false,0,true);
            }
        }
    }
    void Atlas()
    {
        if(guideScene!=game.Water.Scene) ResetGuide();
        var d=game.Data;
        var pool=GuidePool();
        int found=pool.Count(id=>d.Count[id]>0);
        int[] ids=Filter(pool);
        if(selection>=ids.Length) selection=page=0;
        // Keep the current location first and mark it even while browsing another.
        int xTab=28;
        foreach(var map in route.Where(d.Unlocked).OrderBy(w=>w==guideScene ? 0 : 1))
        {
            var water=map;
            string title=Ui.Group("water.names")[(int)water];
            bool current=water==guideScene;
            int width=current ? 134 : 94;
            ButtonAt(current ? Ui.F("guide.current",title) : title,xTab,80,width,
                ()=>SelectGuide(water,discovery),selectedWater==water);
            xTab+=width+6;
        }
        ButtonAt(Ui.S("guide.all"),xTab,80,132,()=>SelectGuide(null,discovery),!selectedWater.HasValue);
        Paging();
        T(Ui.F("guide.progress",found,pool.Length),28,118,363,31,14,Ink,true);
        Box(30,150,294,5,Edge,2);
        if(found>0) Box(30,150,Math.Max(5,294*found/pool.Length),5,Sea,2);
        for(int i=0;i<3;i++)
        {
            var filter=(Discovery)i;
            int count=i==0 ? pool.Length : i==1 ? found : pool.Length-found;
            ButtonAt(Ui.Group("guide.filters")[i]+"  "+count,395+i*149,124,143,
                ()=>SelectGuide(selectedWater,filter),filter==discovery);
        }
        if(ids.Length==0)
        {
            Box(28,174,808,418,White,14);
            T(Ui.S(discovery==Discovery.Found ? "guide.none" : "guide.complete"),60,291,744,52,20,Ink,true,1);
            ButtonAt(Ui.S("guide.reset"),342,374,180,()=>SelectGuide(selectedWater,Discovery.All),true);
            return;
        }
        for(int j=0;j<15 && page*15+j<ids.Length;j++)
        {
            int slot=page*15+j,id=ids[slot],x=28+j%5*164,y=171+j/5*110;
            bool known=d.Count[id]>0;
            Box(x,y,152,102,slot==selection?Soft:White);
            Art(id,x+12,y+3,128,known);
            T(known?Fish.All[id].Name:Ui.S("guide.unknown"),x,y+62,152,39,Ui.Chinese?14:13,known?(Fish.All[id].Secret?Gold:Ink):Muted,true,1,true);
            if(slot==selection) using(var path=Curve(new Rectangle(x,y,152,102),10))
                using(var p=new Pen(Sea,2))g.DrawPath(p,path);
            Hit(x,y,152,102,()=>selection=slot);
        }
        int choice=ids[selection];var f=Fish.All[choice];
        Box(28,502,808,90,Ink,12);
        T(d.Count[choice]==0?Ui.F("guide.clue",(Array.IndexOf(pool,choice)+1).ToString("00")):
            (f.Secret?Ui.S(f.IsMythic?"guide.myth":"guide.secret")+"   ·   ":"")+Ui.F("guide.best",f.Name,d.Count[choice],Fish.Mass(d.Best[choice])),
            48,511,760,32,16,White,true);
        T(f.IsMythic ? f.Hint : Ui.F("guide.hint",f.Hint),48,543,764,43,14,C(0xb9ddd3),false,0,true);
    }
    void CancelSale()
    {
        if(pendingSale!=null) pendingSale=null;
        else saleSelection=null;
        focus=-1; keyboardTarget=null; hits.Clear(); Invalidate();
    }
    void ReviewSale(IEnumerable<Landing> catches)
    {
        // Automatic reeling may append to the bag while the player reviews the price.
        pendingSale=catches.ToArray();
        confirm=null; keyboardTarget=null; until=0;
    }
    void SaleReview()
    {
        var items=pendingSale;
        long total=items.Sum(c=>(long)c.Value);
        int mythic=items.Count(c=>c.Species.IsMythic);
        int rare=items.Count(c=>c.Species.Secret)-mythic;
        Box(90,118,684,420,White,20);
        T(Ui.F(saleSelection==null?"basket.reviewAll":"basket.review",items.Length),104,153,656,44,23,Ink,true,1);
        Box(233,219,398,76,C(0xfcf0d5),18);
        T("+"+Ui.F("fish.coins",total),238,219,388,76,30,Gold,true,1);
        if(rare+mythic>0)
        {
            string warning=rare==0 ? Ui.F("basket.mythic",mythic) : mythic==0 ?
                Ui.F("basket.rare",rare) : Ui.F("basket.special",rare,mythic);
            T(warning,104,311,656,34,17,C(0xad471d),true,1);
        }
        T(Ui.S("basket.records"),104,354,656,36,15,Muted,false,1);
        ButtonAt(Ui.S("scene.cancel"),236,437,182,CancelSale);
        ButtonAt(Ui.S("basket.confirm"),446,437,182,delegate {
            bool sold=game.SellMany(items);
            pendingSale=null; saleSelection=null; keyboardTarget=null;
            Say(sold ? Ui.F("basket.soldMany",items.Length,total) : Ui.S("basket.failed"));
        },true);
    }
    void Basket()
    {
        if(pendingSale!=null) { SaleReview(); return; }
        var bag=game.Data.Bag;
        page=Math.Min(page,Pages-1);
        if(saleSelection==null)
        {
            T(Ui.Group("fish.tabs")[2],28,81,94,44,20,Ink,true);
            T(Ui.F("basket.count",bag.Count,bag.Sum(v=>(long)v.Value)),124,84,220,41,14,Muted);
            if(bag.Count>0)
            {
                ButtonAt(Ui.S("basket.batch"),348,87,122,delegate {
                    confirm=null; saleSelection=new HashSet<Landing>(); keyboardTarget=null; until=0;
                });
                ButtonAt(Ui.S("basket.all"),480,87,120,()=>ReviewSale(bag),true);
            }
        }
        else
        {
            T(Ui.F("basket.selected",saleSelection.Count,saleSelection.Sum(v=>(long)v.Value)),28,84,226,41,14,Sea,true);
            bool all=saleSelection.Count==bag.Count;
            ButtonAt(Ui.S(all?"basket.clear":"basket.selectAll"),258,87,104,delegate {
                if(all) saleSelection.Clear(); else saleSelection.UnionWith(bag);
            });
            ButtonAt(Ui.S("scene.cancel"),372,87,88,CancelSale);
            ButtonAt(Ui.S("basket.sellSelected"),470,87,130,saleSelection.Count==0 ? null :
                (Action)(()=>ReviewSale(saleSelection)),true);
        }
        Paging();
        if(bag.Count==0)
        {
            Box(28,138,808,450,White,16);
            Art(game.Water.Preview(0).Id,335,227,194,false);
            T(Ui.S("basket.empty"),90,338,684,37,20,Ink,true,1);
            T(Ui.S("basket.help"),90,380,684,36,15,Muted,false,1);
            ButtonAt(Ui.S("basket.back"),358,436,148,()=>ShowPage(0),true);
        }
        for(int j=0;j<4 && page*4+j<bag.Count;j++)
        {
            int y=137+j*115;
            var c=bag[bag.Count-1-page*4-j];
            bool selected=saleSelection!=null && saleSelection.Contains(c);
            Box(28,y,808,104,selected ? C(0xd9eee6) : White);
            Art(c.Id,44,y+11,160,true);
            T(c.Species.Name+"   ·   "+Fish.Mass(c.Grams),219,y+11,378,30,17,Ink,true);
            T(c.DisplayPlace,219,y+39,saleSelection==null?449:410,38,13,Muted,false,0,true);
            T(Ui.F("basket.time",DateTimeOffset.FromUnixTimeMilliseconds(c.At).ToLocalTime().ToString("yyyy.MM.dd   HH:mm")),219,y+77,411,22,12,Muted);
            if(c.BonusPercent>0) T("+"+c.BonusPercent+"%",552,y+12,106,26,14,Gold,true,2);
            if(saleSelection!=null)
            {
                T("+"+Ui.F("fish.coins",c.Value),642,y+35,122,34,15,Gold,true,2);
                Box(782,y+38,28,28,selected?Sea:C(0xb4cbc4),7);
                if(selected) T("✓",782,y+36,28,31,18,White,true,1);
                else Box(784,y+40,24,24,White,5);
                Hit(28,y,808,104,delegate { if(!saleSelection.Add(c)) saleSelection.Remove(c); });
                continue;
            }
            bool latest=page==0 && j==0 && game.Data.Last!=null && game.Data.Last.At==c.At;
            ButtonAt(Ui.S(latest?"share.latest":"share.action"),674,y+13,140,delegate {Share(c);},latest);
            ButtonAt(confirm==c?Ui.S("basket.confirm"):Ui.F("basket.sell",c.Value),674,y+57,140,delegate{
                if(confirm!=c) {confirm=c;return;}
                Say(game.Sell(c) ? Ui.F("basket.sold",c.Species.Name,c.Value) : Ui.S("basket.failed"));
                confirm=null;
            },confirm==c);
        }
    }
    void Store()
    {
        var d=game.Data;
        T(Ui.S("shop.title"),28,81,138,44,21,Ink,true);
        T(Ui.S(game.Water.Scene==WaterScene.Sea ? "shop.sea" : "shop.fresh"),166,84,652,41,14,Muted);
        Box(28,137,407,455,White,14);Box(451,137,385,455,White,14);
        T(Ui.S("shop.bait"),48,151,200,30,17,Ink,true);
        T(Ui.S("shop.pack"),269,151,144,30,14,Muted,false,2);
        for(int j=1;j<Fish.Baits.Length;j++)
        {
            int id=j,y=188+(j-1)*60,price=Fish.Costs[id];
            TackleArt.Icon(g,tackle,TackleArt.BaitIcon(id),new Rectangle(42,y+1,53,53));
            T(Fish.Baits[j]+"   × "+d.Stock[j],103,y,182,28,Ui.Chinese?16:15,Sea,true);
            T(Fish.Lures[j],103,y+25,185,32,13,Muted,false,0,true);
            ButtonAt(Ui.F("shop.price",price),289,y+10,124,d.Coins<price?null:(Action)delegate{
                confirmStyle=-1;
                if(game.Buy(id,false,FishingGame.Now)) Say(Ui.F("shop.bought",Fish.Baits[id]));
            });
        }
        T(Ui.S("shop.select"),48,554,364,22,13,Muted);
        ButtonAt(Ui.S("shop.gear"),470,148,169,delegate {styles=false;confirmStyle=-1;},!styles);
        ButtonAt(Ui.S("shop.colors"),647,148,170,delegate {styles=true;confirmStyle=-1;},styles);
        if(styles) { FloatStyles(); return; }
        bool sea=game.Water.Scene==WaterScene.Sea;
        var labels=Ui.Group(sea ? "shop.slots" : "shop.inland");
        var names=Ui.Group(sea ? "tools" : "tools.inland");
        for(int i=0;i<Tackle.Slots;i++)
        {
            int slot=i,x=470+70*i;
            ButtonAt(labels[i],x,193,66,delegate {gearSlot=slot;},gearSlot==slot);
            if((d.EquippedTools&Tackle.Mask(i))!=0)
                g.FillEllipse(gearSlot==i ? Brushes.PaleTurquoise : Brushes.Teal,x+56,197,5,5);
        }
        for(int j=0;j<Tackle.Models;j++)
        {
            int id=gearSlot+j*Tackle.Slots,y=238+j*104,price=Fish.Prices[id];
            bool owned=(d.Tools&(1<<id))!=0, equipped=(d.EquippedTools&(1<<id))!=0;
            Box(470,y,347,96,Paper);
            if(equipped) Box(470,y+14,4,68,Sea,2);
            TackleArt.Icon(g,tackle,TackleArt.GearIcon(id,sea),new Rectangle(480,y+15,64,64));
            T(names[id],550,y+10,153,34,16,Ink,true);
            T(Fish.Effects[id],550,y+43,255,48,14,Muted,false,0,true);
            var label=owned ? Ui.S(equipped?"shop.remove":"shop.wear") : Ui.F("fish.coins",price);
            ButtonAt(label,699,y+10,106,!owned && d.Coins<price ? null : (Action)delegate {
                bool ok=owned ? game.ToggleGear(id,FishingGame.Now) : game.Buy(id,true,FishingGame.Now);
                if(ok) Say(Ui.F(equipped?"shop.removed":"shop.equip",names[id]));
            },!equipped && (owned||d.Coins>=price));
        }
        T(Ui.S("shop.stack"),472,554,344,22,13,Muted);
    }
    int FloatIcon(int id) {return (game.Water.Scene==WaterScene.Sea ? 32 : 12)+id;}
    void FloatStyles()
    {
        var d=game.Data;
        for(int i=0;i<FloatStyle.All.Length;i++)
        {
            int id=i,y=194+i*89;
            var style=FloatStyle.All[id];
            bool owned=d.OwnsFloat(id), active=d.FloatIndex==id;
            Box(470,y,347,79,active?Soft:Paper);
            Box(480,y+9,62,61,Ink,9);
            using(var ripple=new Pen(C(0x619493),1.3f))
            {
                g.DrawEllipse(ripple,489,y+55,44,8);
                g.DrawEllipse(ripple,497,y+56,28,5);
            }
            TackleArt.Icon(g,tackle,FloatIcon(id),new Rectangle(481,y+8,60,60));
            T(Ui.Group("shop.palette")[id],553,y+19,127,41,16,Ink,true);
            string label=active ? Ui.S(id==0 ? "shop.active" : "shop.remove") : owned ? Ui.S("shop.use") :
                Ui.F(confirmStyle==id ? "shop.confirm" : "fish.coins",style.Cost);
            ButtonAt(label,680,y+22,128,(active && id==0) || (!owned && d.Coins<style.Cost) ? null : (Action)delegate {
                if(!owned && confirmStyle!=id) {confirmStyle=id;return;}
                game.SelectFloat(active?0:id,confirmStyle==id);
                confirmStyle=-1;
            },confirmStyle==id || owned && !active);
        }
        T(Ui.S("shop.colorHint"),470,548,347,36,13,Muted,false,0,true);
    }
}
