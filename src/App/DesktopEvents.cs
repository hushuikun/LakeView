using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A hidden top-level window survives the loss of Explorer's wallpaper children.
// Collect signals on the UI thread and rebuild only from the next timer tick.
internal sealed class DesktopEvents : NativeWindow, IDisposable
{
    internal const int Session=0x02B1, Power=0x0218, Display=0x007E, Dpi=0x02E0;
    internal const int Lock=7, Unlock=8, Suspend=4, Resume=7, AutomaticResume=18;
    internal readonly int Taskbar=RegisterWindowMessage("TaskbarCreated");
    const string Caption="LakeView.DesktopEvents";
    internal static readonly int ActivateMessage=RegisterWindowMessage("LakeView.Activate.1");
    static readonly string[] Commands={"","--customize","--settings","--fish"};
    internal string PendingCommand;
    bool registered, locked, suspended;
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string type,string name);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h,int msg,IntPtr wp,IntPtr lp,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(IntPtr processId);
    internal static bool Forward(string command)
    {
        int code=Array.IndexOf(Commands,command ?? "");
        if(code<0 || ActivateMessage==0) return false;
        // The first copy may still be loading when the second starts.
        for(int i=0;i<20;i++)
        {
            IntPtr target=FindWindow(null,Caption);
            if(target!=IntPtr.Zero)
            {
                // This process was launched by the user's click, so it may pass
                // the foreground permission to the running instance. Keep the
                // grant alive until the timer tick has shown and activated it.
                AllowSetForegroundWindow(new IntPtr(-1));
                IntPtr reply;
                bool sent=SendMessageTimeout(target,ActivateMessage,(IntPtr)code,IntPtr.Zero,2,2000,out reply)!=IntPtr.Zero && reply==(IntPtr)1;
                if(sent) System.Threading.Thread.Sleep(600);
                return sent;
            }
            System.Threading.Thread.Sleep(50);
        }
        return false;
    }
    internal bool Sleeping { get { return locked || suspended; } }
    internal bool Rebuild, Refresh, RestoreTray;

    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("wtsapi32.dll")] static extern bool WTSRegisterSessionNotification(IntPtr handle,int flags);
    [DllImport("wtsapi32.dll")] static extern bool WTSUnRegisterSessionNotification(IntPtr handle);

    // WTSINFOEXW on x64: 4-byte level, 4 bytes padding, then
    // the level-one session ID, connection state and lock flags.
    [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformationW(IntPtr server,int session,int info,out IntPtr buffer,out int bytes);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr buffer);
    internal static int LockFlag()
    {
        IntPtr data; int length;
        if(!WTSQuerySessionInformationW(IntPtr.Zero,-1,25,out data,out length)) return -1;
        try {return length>=20 && Marshal.ReadInt32(data)==1 ? Marshal.ReadInt32(data,16) : -1;}
        finally {WTSFreeMemory(data);}
    }

    internal DesktopEvents(bool verify)
    {
        CreateHandle(new CreateParams { Caption=verify ? Caption+".Verify" : Caption, ExStyle=0x80 });
        RegisterSession();
        // Starting during a lock misses the previous WM_WTSSESSION_CHANGE.
        if(!verify && registered) locked=LockFlag()==0;
    }

    internal void RegisterSession()
    {
        if(!registered) registered=WTSRegisterSessionNotification(Handle,0);
    }

    protected override void WndProc(ref Message m)
    {
        int code=unchecked((int)m.WParam.ToInt64());
        if(m.Msg==ActivateMessage && ActivateMessage!=0 && code>=0 && code<Commands.Length)
        {
            PendingCommand=Commands[code];
            Refresh=true;
            m.Result=(IntPtr)1;
            return;
        }
        if(m.Msg==Taskbar && Taskbar!=0) RestoreTray=Rebuild=Refresh=true;
        if(m.Msg==Display || m.Msg==Dpi) Rebuild=Refresh=true;
        if(m.Msg==Session)
        {
            if(code==Lock) locked=true;
            if(code==Unlock) { locked=false; Refresh=true; }
        }
        if(m.Msg==Power)
        {
            if(code==Suspend) suspended=true;
            if(code==AutomaticResume || code==Resume || code==6)
            {
                if(suspended || code!=Resume) Rebuild=true;
                suspended=false;
                Refresh=true;
            }
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if(registered) WTSUnRegisterSessionNotification(Handle);
        DestroyHandle();
    }
}
