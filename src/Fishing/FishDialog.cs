using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

// Coordinates are in a fixed design space, scaled once for DPI and small screens.
internal sealed class FishDialog : Form
{
    const int W=864,H=618;
    readonly FishingGame game;
    readonly Action lift;
    readonly Bitmap plates, banner;
    readonly List<KeyValuePair<Rectangle,Action>> hits=new List<KeyValuePair<Rectangle,Action>>();
    int tab,page,selection,focus=-1;
    Landing confirm;
    Graphics g;
    Point mouse=new Point(-1,-1);
    string feedback="";
    long until;
    long now;
    static Color C(int n) {return Color.FromArgb(255,Color.FromArgb(n));}
    static readonly Color Ink=C(0x193e42), Muted=C(0x536e70), Sea=C(0x116c67),
        Soft=C(0xe4f1eb), Paper=C(0xf3f6f2), White=Color.White, Gold=C(0x9a571b), Edge=C(0xd8e4df);
    static Bitmap LoadImage(string name)
    {
        using(var s=typeof(FishDialog).Assembly.GetManifestResourceStream(name))
        using(var b=new Bitmap(s)) return new Bitmap(b);
    }
    internal FishDialog(FishingGame value,Action reel)
    {
        game=value; lift=reel;
        Text=Ui.S("fish.title");
        FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen; AutoScaleMode=AutoScaleMode.None;
        BackColor=Paper; DoubleBuffered=true; KeyPreview=true;
        using(var dc=CreateGraphics())
        {
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            float scale=Math.Min(dc.DpiX/96f,Math.Min((area.Height-58f)/H,(area.Width-20f)/W));
            ClientSize=new Size((int)(W*scale),(int)(H*scale));
        }
        plates=LoadImage("fish.png"); banner=LoadImage("fishing-banner.jpg");
    }
    protected override void Dispose(bool disposing)
    {
        // Window teardown can still dispatch a paint. Keep the artwork alive
        // until the native handle has been destroyed.
        bool release=disposing && !IsDisposed;
        try { base.Dispose(disposing); }
        finally
        {
            if(release) { if(plates!=null)plates.Dispose(); if(banner!=null)banner.Dispose(); }
        }
    }
    internal void ApplyLanguage()
    {
        Text=Ui.S("fish.title");
        until=0;
        Invalidate();
    }
    internal void ShowPage(int target)
    {
        tab=target;page=0;selection=0;confirm=null;focus=-1;until=0;
        hits.Clear(); Invalidate();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(key==Keys.Escape) {Close();return true;}
        if(key==Keys.Space) {if(game.Data.Hook!=null)lift();return true;}
        if(key==Keys.Tab || key==(Keys.Shift|Keys.Tab))
        {
            if(hits.Count>0) focus=(focus+(key==Keys.Tab?1:hits.Count-1))%hits.Count;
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
        if(e.Button==MouseButtons.Left) ClickAt(FindAt(Design(e.Location)));
    }
    void ClickAt(int index)
    {
        if(index<0 || index>=hits.Count) return;
        var action=hits[index].Value;
        hits.Clear();focus=-1;action();Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if(tab==1 || tab==2) Turn(e.Delta<0 ? 1 : -1);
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
        if(r.Contains(mouse)||focus==hits.Count)
            using(var p=new Pen(focus==hits.Count?Gold:Sea,1.65f))
            using(var path=Curve(r,8))g.DrawPath(p,path);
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
    internal int[] VisibleSpecies()
    {
        return Fish.All.Where(f=>!f.Secret||game.Data.Count[f.Id]>0).Select(f=>f.Id).ToArray();
    }
    int Pages {get {return tab==1 ? (VisibleSpecies().Length+14)/15 : Math.Max(1,(game.Data.Bag.Count+3)/4);}}
    void Turn(int n)
    {
        page=Math.Max(0,Math.Min(Pages-1,page+n));
        selection=page*15;confirm=null;focus=-1;Invalidate();
    }
    void Paging()
    {
        ButtonAt(Ui.S("fish.prev"),616,87,72,page>0?(Action)(()=>Turn(-1)):null);
        T((page+1)+" / "+Pages,688,87,76,34,14,Ink,true,1);
        ButtonAt(Ui.S("fish.next"),764,87,72,page+1<Pages?(Action)(()=>Turn(1)):null);
    }
    internal void Redraw() {if(Visible && WindowState!=FormWindowState.Minimized) Invalidate();}
    protected override void OnPaint(PaintEventArgs e)
    {
        if(game==null || plates==null) return;
        PaintFrame(e.Graphics,ClientSize,FishingGame.Now);
    }
    internal void PaintFrame(Graphics target,Size size,long time)
    {
        var state=target.Save();
        g=target;now=time;hits.Clear();
        g.ScaleTransform(size.Width/(float)W,size.Height/(float)H);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.Clear(Paper);
        var d=game.Data;
        g.FillRectangle(Brushes.White,0,0,W,68);
        // Small ink-water mark.
        using(var p=new Pen(Sea,2.6f))
        {
            g.DrawArc(p,29,14,37,37,184,172);
            for(int i=0;i<3;i++)g.DrawBezier(p,30+i*3,35+i*6,41,27+i*6,53,44+i*6,65-i*3,34+i*6);
        }
        T(Ui.S("fish.brand"),77,0,140,66,21,Ink,true);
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
        if(tab==0) Home();
        if(tab==1) Atlas();
        if(tab==2) Basket();
        if(tab==3) Store();
        if(game.Error!=null || until>now)
        {
            Box(120,555,624,47,Ink,12);
            T(game.Error??feedback,124,555,616,47,15,White,true,1);
        }
        target.Restore(state);g=null;
    }
    void Home()
    {
        var d=game.Data;
        bool biting=d.Hook!=null;
        var area=new Rectangle(28,89,808,182);
        var save=g.Save();
        using(var shape=Curve(area,15))g.SetClip(shape);
        g.DrawImage(banner,area);
        using(var wash=new LinearGradientBrush(area,Color.FromArgb(249,10,53,58),Color.FromArgb(24,10,55,60),0f))
            g.FillRectangle(wash,area);
        g.Restore(save);
        T(game.Water.Label,52,104,702,28,15,White,true);
        var elapsed=TimeSpan.FromMilliseconds(Math.Max(0,now-d.Start));
        string stamp=((int)elapsed.TotalHours).ToString("00")+elapsed.ToString(@"\:mm\:ss");
        T(biting?Ui.S("fish.bite"):Ui.F("fish.wait",stamp),51,139,490,49,30,White,true);
        T(Ui.S(biting?"fish.limit":"fish.background"),53,190,520,27,15,White);
        T(Ui.F("fish.stats",d.Count.Sum(),d.Count.Count(n=>n>0),d.Escaped),53,225,520,25,14,White);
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
        Box(28,289,495,303,White,14);
        T(Ui.S("fish.choose"),48,302,144,35,18,Ink,true);
        T(Ui.S("fish.cost"),188,302,315,35,13,Muted,false,2);
        for(int j=0;j<6;j++)
        {
            int id=j,x=48+j%3*154,y=350+j/3*83;
            bool selected=d.Bait==id,stock=id==0||d.Stock[id]>0;
            Box(x,y,145,72,selected?Sea:Paper);
            T(Fish.Baits[id],x+10,y+6,119,30,16,selected?White:Ink,true);
            string label=id==0 ? Ui.S("fish.free") : stock ? Ui.F("fish.left",d.Stock[id]) :
                Ui.S(selected ? "fish.lastBait" : "fish.refill");
            T(label,x+10,y+35,125,25,13,selected?White:Muted);
            if(selected)
            {
                T("✓",x+117,y+34,22,25,15,White,true,1);
                continue;
            }
            Hit(x,y,145,72,delegate{
                if(!stock) ShowPage(3);
                else if(!game.Equip(id,FishingGame.Now)) Say(Ui.S("fish.busy"));
            });
        }
        T(Fish.Baits[d.Bait]+"  ·  "+Fish.Lures[d.Bait],48,518,452,28,14,Sea,true);
        T(Ui.S("fish.dough"),48,549,455,25,13,Muted);
        Box(541,289,295,303,White,14);
        T(Ui.S("alert.switch"),560,303,145,34,17,Ink,true);
        Box(760,307,52,26,d.Notify?Sea:C(0x94aaa8),13);
        g.FillEllipse(Brushes.White,d.Notify?789:763,310,20,20);
        Hit(559,301,255,38,game.Notifications);
        T(Ui.S("catch.switch"),560,338,197,34,17,Ink,true);
        Box(760,342,52,26,d.CatchAnimation?Sea:C(0x94aaa8),13);
        g.FillEllipse(Brushes.White,d.CatchAnimation?789:763,345,20,20);
        Hit(559,339,255,33,game.ToggleAnimation);
        T(Ui.S("fish.shortcut"),560,373,261,24,13,Muted);
        using(var pen=new Pen(Edge))g.DrawLine(pen,562,402,814,402);
        T(Ui.S("fish.log"),560,410,200,35,16,Ink,true);
        if(d.Last!=null && !biting && d.Message!="log.recast")Art(d.Last.Id,611,443,150,true);
        else
        {
            using(var p=new Pen(Sea,2)) {g.DrawEllipse(p,630,484,114,14);g.DrawLine(p,687,450,687,490);}
            using(var b=new SolidBrush(C(0xe3743d)))g.FillEllipse(b,681,472,12,18);
        }
        T(d.Status,548,503,281,40,13,Sea,true,1,true);
        ButtonAt(Ui.F("fish.toBasket",d.Bag.Count),560,545,255,()=>ShowPage(2));
    }
    void Atlas()
    {
        int[] ids=VisibleSpecies();
        var d=game.Data;
        T(Ui.Group("fish.tabs")[1],28,81,138,44,21,Ink,true);
        T(Ui.F("guide.count",ids.Count(i=>d.Count[i]>0),ids.Length),153,84,449,41,14,Muted);
        Paging();
        for(int j=0;j<15 && page*15+j<ids.Length;j++)
        {
            int slot=page*15+j,id=ids[slot],x=28+j%5*164,y=137+j/5*119;
            bool known=d.Count[id]>0;
            Box(x,y,152,109,slot==selection?Soft:White);
            Art(id,x+9,y+5,134,known);
            T(known?Fish.All[id].Name:Ui.S("guide.unknown"),x,y+67,152,40,Ui.Chinese?14:13,known?(id>=Fish.Common?Gold:Ink):Muted,true,1,true);
            if(slot==selection) using(var path=Curve(new Rectangle(x,y,152,109),10))
                using(var p=new Pen(Sea,2))g.DrawPath(p,path);
            Hit(x,y,152,109,()=>selection=slot);
        }
        int choice=ids[selection];var f=Fish.All[choice];
        Box(28,502,808,90,Ink,12);
        T(d.Count[choice]==0?Ui.F("guide.clue",(selection+1).ToString("00")):
            (f.Secret?Ui.S(f.Id==Fish.Mythic?"guide.myth":"guide.secret")+"   ·   ":"")+Ui.F("guide.best",f.Name,d.Count[choice],Fish.Mass(d.Best[choice])),
            48,511,760,32,16,White,true);
        T(f.Id==Fish.Mythic ? f.Hint : Ui.F("guide.hint",f.Hint),48,543,764,43,14,C(0xb9ddd3),false,0,true);
    }
    void Basket()
    {
        var bag=game.Data.Bag;
        page=Math.Min(page,Pages-1);
        T(Ui.Group("fish.tabs")[2],28,81,80,44,21,Ink,true);
        T(Ui.F("basket.count",bag.Count,bag.Sum(v=>v.Value)),110,84,490,41,14,Muted);
        Paging();
        if(bag.Count==0)
        {
            Box(28,138,808,450,White,16);
            Art(0,335,227,194,false);
            T(Ui.S("basket.empty"),90,338,684,37,20,Ink,true,1);
            T(Ui.S("basket.help"),90,380,684,36,15,Muted,false,1);
            ButtonAt(Ui.S("basket.back"),358,436,148,()=>ShowPage(0),true);
        }
        for(int j=0;j<4 && page*4+j<bag.Count;j++)
        {
            int y=137+j*115;
            var c=bag[bag.Count-1-page*4-j];
            Box(28,y,808,104,White);
            Art(c.Id,44,y+11,160,true);
            T(c.Species.Name+"   ·   "+Fish.Mass(c.Grams),219,y+11,378,30,17,Ink,true);
            T(c.DisplayPlace,219,y+39,449,38,13,Muted,false,0,true);
            T(Ui.F("basket.time",DateTimeOffset.FromUnixTimeMilliseconds(c.At).ToLocalTime().ToString("yyyy.MM.dd   HH:mm")),219,y+77,411,22,12,Muted);
            ButtonAt(confirm==c?Ui.S("basket.confirm"):Ui.F("basket.sell",c.Value),674,y+35,140,delegate{
                if(confirm!=c) {confirm=c;return;}
                if(game.Sell(c)) Say(Ui.F("basket.sold",c.Species.Name,c.Value));
                confirm=null;
            },confirm==c);
        }
    }
    void Store()
    {
        var d=game.Data;
        T(Ui.S("shop.title"),28,81,138,44,21,Ink,true);
        T(Ui.S("shop.hint"),166,84,600,41,14,Muted);
        Box(28,137,407,455,White,14);Box(451,137,385,455,White,14);
        T(Ui.S("shop.bait"),48,151,200,30,17,Ink,true);
        T(Ui.S("shop.pack"),269,151,144,30,14,Muted,false,2);
        for(int j=1;j<Fish.Baits.Length;j++)
        {
            int id=j,y=195+(j-1)*74,price=Fish.Costs[id];
            T(Fish.Baits[j]+"    × "+d.Stock[j],48,y,220,28,16,Sea,true);
            T(Fish.Lures[j],48,y+30,220,24,13,Muted);
            ButtonAt(Ui.F("shop.price",price),289,y+10,124,d.Coins<price?null:(Action)delegate{
                if(game.Buy(id,false,FishingGame.Now)) Say(Ui.F("shop.bought",Fish.Baits[id]));
            });
        }
        T(Ui.S("shop.select"),48,554,364,22,13,Muted);
        T(Ui.S("shop.gear"),472,151,216,30,17,Ink,true);
        T(Ui.S("shop.permanent"),677,151,139,30,14,Muted,false,2);
        for(int j=0;j<Fish.Tools.Length;j++)
        {
            int id=j,y=193+j*122,price=Fish.Prices[j];
            bool owned=(d.Tools&(1<<j))!=0;
            Box(470,y,347,109,Paper);
            T(Fish.Tools[id],485,y+12,178,34,17,Ink,true);
            T(Fish.Effects[id],485,y+51,313,48,14,Muted,false,0,true);
            ButtonAt(owned?Ui.S("shop.equipped"):Ui.F("fish.coins",price),683,y+12,119,
                owned||d.Coins<price?null:(Action)delegate{
                    if(game.Buy(id,true,FishingGame.Now)) Say(Ui.F("shop.equip",Fish.Tools[id]));
                },!owned&&d.Coins>=price);
        }
        T(Ui.S("shop.stack"),472,554,344,22,13,Muted);
    }
}
