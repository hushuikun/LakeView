using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// An independent, non-activating countdown for the current hook only.
internal sealed class BiteCard : Form
{
    internal readonly long Due;
    internal readonly bool Preview;
    private readonly Icon icon;
    private readonly Action click;
    private readonly float scale;
    private int seconds, duration;
    private bool overClose;
    private static string T(string cn,string tw,string en) { return WeatherText.T(cn,tw,en); }

    internal BiteCard(Icon mark, long due, int remaining, bool test, Action reel)
    {
        Due=due;
        Preview=test;
        icon=mark;
        click=reel;
        seconds=remaining;
        duration=test ? 12 : FishingGame.WindowSeconds;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;
        DoubleBuffered=true;
        TopMost=true;
        BackColor=Color.FromArgb(15,48,57);
        Cursor=Cursors.Hand;
        Text=test ? T("湖光 · 测试提醒","湖光 · 測試提醒","LakeView · Test alert") :
            T("湖光 · 有鱼咬钩","湖光 · 有魚上鉤","LakeView · Fish on");
        AccessibleName=Text;
        using (var g=CreateGraphics()) scale=g.DpiX/96f;
        ClientSize=new Size(Px(342),Px(94));
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        Location=new Point(Math.Max(area.Left,area.Right-Width-Px(16)),area.Top+Px(16));
        using (var path=new GraphicsPath())
        {
            int r=Px(24);
            path.AddArc(0,0,r,r,180,90);
            path.AddArc(Width-r,0,r,r,270,90);
            path.AddArc(Width-r,Height-r,r,r,0,90);
            path.AddArc(0,Height-r,r,r,90,90);
            path.CloseFigure();
            Region=new Region(path);
        }
    }

    private int Px(double v) { return (int)Math.Round(scale*v); }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var p=base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x80; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return p;
        }
    }
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr handle,int command);
    internal void Present()
    {
        Show();
        // Handle a hidden STARTUPINFO without activating the card.
        ShowWindow(Handle,4);
    }
    internal void UpdateTime(int value)
    {
        if (seconds==value) return;
        seconds=value;
        Invalidate();
    }
    private bool CloseArea(Point p) { return p.X>=Width-Px(38) && p.Y<Px(40); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool hover=CloseArea(e.Location);
        if (hover!=overClose) { overClose=hover; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e) { overClose=false; Invalidate(); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button!=MouseButtons.Left) return;
        if (CloseArea(e.Location) || Preview) Close();
        else click();
    }
    private void Label(Graphics g,string text,int x,int y,int width,int height,int size,bool bold,Color color)
    {
        var r=new Rectangle(Px(x),Px(y),Px(width),Px(height));
        using (var font=new Font(WeatherText.Chinese ? "Microsoft YaHei UI" : "Segoe UI",Px(size),
            bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,text,font,r,color,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|
                TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        if (icon!=null) g.DrawIcon(icon,new Rectangle(Px(16),Px(20),Px(42),Px(42)));
        Label(g,Preview ? T("测试提醒","測試提醒","Test alert") : T("有鱼咬钩！","有魚上鉤！","Fish on!"),
            72,10,164,31,18,true,Color.White);
        Label(g,Preview ? T("点击关闭 · 不影响鱼获","按一下關閉 · 不影響漁獲","Click to close · No catch affected") :
            T("点击这里立即提竿","按這裡立即提竿","Click here to reel in"),
            72,42,250,26,14,false,Color.FromArgb(182,234,221));
        Label(g,FishingGame.Clock(seconds),234,10,68,31,18,true,Color.FromArgb(255,219,148));
        Label(g,"×",313,5,24,30,20,false,overClose ? Color.White : Color.FromArgb(176,198,205));
        using (var track=new Pen(Color.FromArgb(50,82,88),Px(4)))
        using (var bar=new Pen(seconds<=10 && !Preview ? Color.Coral : Color.FromArgb(90,233,199),Px(4)))
        {
            track.StartCap=track.EndCap=bar.StartCap=bar.EndCap=LineCap.Round;
            g.DrawLine(track,Px(19),Px(78),Px(323),Px(78));
            g.DrawLine(bar,Px(19),Px(78),Px(19+304.0*seconds/duration),Px(78));
        }
    }
}

internal sealed class BiteAlerts : IDisposable
{
    private readonly NotifyIcon tray;
    private readonly FishingGame game;
    private readonly Action lift;
    private readonly Icon normal, biting;
    private readonly Func<bool> mayShow;
    private BiteCard card;
    private long shownDue, hiddenDue, testEnd;
    private bool marked;
    internal bool Testing { get { return testEnd!=0; } }

    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
    private static bool DesktopReady()
    {
        int state;
        return SHQueryUserNotificationState(out state)==0 && state==5;
    }

    internal BiteAlerts(NotifyIcon tray, FishingGame game, Icon normal, Icon biting, Action lift, Func<bool> ready=null)
    {
        this.tray=tray;
        this.game=game;
        this.normal=normal;
        this.biting=biting;
        this.lift=lift;
        mayShow=ready ?? DesktopReady;
        tray.BalloonTipClicked+=OnBalloon;
    }

    private void OnBalloon(object sender,EventArgs args)
    {
        if (Testing) { Clear(); return; }
        Reel(shownDue);
    }

    private void Reel(long id)
    {
        if (id!=0 && id==game.Data.Due && game.Active && game.Data.Notify && game.Data.Hook!=null &&
            game.Remaining(FishingGame.Now)>0) lift();
    }

    internal void Test(long now)
    {
        if (!game.Active || !game.Data.Notify || game.Data.Hook!=null || Testing) return;
        Clear();
        testEnd=now+12000;
        Sync(now);
    }

    private void CloseCard()
    {
        if (card==null) return;
        var old=card;
        card=null;
        old.Dispose();
    }

    private void Mark(bool value)
    {
        if (marked==value) return;
        marked=value;
        tray.Icon=value ? biting : normal;
    }

    private void Clear()
    {
        CloseCard();
        if (shownDue!=0 && tray.Visible)
        {
            tray.Visible=false;
            tray.Visible=true;
        }
        testEnd=shownDue=hiddenDue=0;
        Mark(false);
    }

    internal void Sync(long now)
    {
        bool hooked=game.Active && game.Data.Hook!=null && game.Remaining(now)>0;
        if (Testing && (hooked || now>=testEnd || !game.Active || !game.Data.Notify)) Clear();
        if (!Testing && (!hooked || !game.Data.Notify)) { Clear(); return; }
        long id=Testing ? -testEnd : game.Data.Due;
        if (shownDue!=0 && id!=shownDue) Clear();
        Mark(true);
        if (!mayShow()) { CloseCard(); return; }
        int seconds=Testing ? (int)Math.Ceiling((testEnd-now)/1000.0) : game.Remaining(now);
        if (shownDue!=id)
        {
            shownDue=id;
            string title=Testing ? WeatherText.T("湖光 · 测试通知","湖光 · 測試通知","LakeView · Test") :
                WeatherText.T("湖光 · 有鱼咬钩！","湖光 · 有魚上鉤！","LakeView · Fish on!");
            string text=Testing ? WeatherText.T("这是一条测试提醒，不影响钓鱼进度。","這是測試提醒，不影響釣魚進度。","Test only. Your fishing progress is unchanged.") :
                WeatherText.T("点击通知或右上角倒计时提竿。","按通知或右上角倒數計時提竿。","Click the notification or countdown to reel in.");
            try { tray.ShowBalloonTip(30000,title,text,ToolTipIcon.Info); }
            catch (System.ComponentModel.Win32Exception) { /* Keep the independent card. */ }
        }
        if (hiddenDue==id) return;
        if (card==null)
        {
            var next=new BiteCard(normal,id,seconds,Testing,delegate{Reel(id);});
            card=next;
            next.FormClosed+=delegate {
                if (card!=next) return;
                card=null;
                hiddenDue=id;
                if (Testing) Clear();
            };
            next.Present();
        }
        else card.UpdateTime(seconds);
    }

    public void Dispose()
    {
        tray.BalloonTipClicked-=OnBalloon;
        CloseCard();
    }
}
