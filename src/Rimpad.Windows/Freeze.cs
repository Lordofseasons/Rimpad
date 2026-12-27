using System;
using System.Threading;
using System.Runtime.InteropServices;

// The hook loop alone owns this state. No keyboard events are stored.
sealed class TrialKeys {
    public const int F23=0x86;
    int modifiers;
    readonly int alternate;
    public TrialKeys(int key=0){alternate=key;}
    bool claimed,held,disqualified;
    public bool Armed {get;private set;}
    public int Epoch {get;private set;}
    public bool Bypass {get;private set;}
    public int Unmatched;
    static int Modifier(int key)=>key switch{91=>1,92=>2,160=>4,161=>8,16=>4,_=>0};
    // Check before Input mutates the physical state. The chord's modifier
    // repeats must not invalidate a committed lift while waiting for key-up.
    public bool InterruptsSelection(int key,bool down)=>
        down && !(Armed && (alternate!=0?key==alternate:key==F23 || (modifiers&Modifier(key))!=0));
    public bool Input(int key,bool down,bool injected,bool conflict){
        if(injected)return false;
        if(alternate!=0){
            if(key==alternate){
                if(!down){bool eat=claimed;held=claimed=Armed=Bypass=false;return eat;}
                if(held)return claimed;
                held=true;
                if(conflict)return false;
                Armed=claimed=true;Epoch++;return true;
            }
            if(down && Armed){Armed=false;Bypass=true;}
            return false;
        }
        int bit=Modifier(key);
        if(key==F23){
            if(!down){
                bool eat=claimed;
                held=claimed=Armed=Bypass=false;
                if(modifiers==0)disqualified=false;
                return eat;
            }
            if(held)return claimed;
            held=true;
            if(disqualified || conflict || modifiers is not (5 or 6 or 9 or 10)){
                Unmatched++;return false;
            }
            claimed=Armed=true;Bypass=false;Epoch++;
            return true;
        }
        if(bit!=0){
            if(down && (modifiers&bit)!=0)return false;
            if(down)modifiers|=bit;else modifiers&=~bit;
            if(Armed){Armed=false;Bypass=down;}
            if(modifiers==0 && !held)disqualified=false;
        }else if(down && (modifiers!=0 || held)){
            disqualified=true;
            if(Armed){Armed=false;Bypass=true;}
        }
        return false;
    }
    public void CancelForRecovery(){
        // Preserve ownership of the original key-up and block auto-repeat.
        Armed=Bypass=false;
        disqualified=held || modifiers!=0;
    }
    public bool Matches(bool win,bool shift)=>!Armed || win && shift;
    public bool Route(InputSafety safety,int vk,bool down,bool injected,bool conflict,int stamp){
        bool was=Armed;
        bool eat=Input(vk,down,injected,conflict);
        if(was && !Armed)safety.Release(Bypass);
        if(safety.State==Mode.ShortcutBypass && !Bypass)safety.Release(false);
        if(!was && Armed)safety.Arm(stamp);
        return eat;
    }
}
// A single outstanding request verifies that the dispatcher is still processing work.
// A timer on a separate thread must never acknowledge its own request.
sealed class TrialWatch {
    readonly Action<Action> post;
    readonly Action acknowledge;
    long last,next;
    int waiting;
    public TrialWatch(Action<Action> enqueue){
        post=enqueue;acknowledge=Acknowledge;
    }
    public long Last=>Interlocked.Read(ref last);
    public void Acknowledge()=>Respond(Environment.TickCount64);
    public void Respond(long now){
        Interlocked.Exchange(ref last,now);
        Volatile.Write(ref waiting,0);
    }
    public void Request(long now){
        if(now<next || Interlocked.CompareExchange(ref waiting,1,0)!=0)return;
        next=now+60;
        post(acknowledge);
    }
    public static string Fault(long ui,long hook){
        if(ui>500 && hook>500)return "Both loops delayed";
        if(hook>500)return "Hook loop delayed";
        return ui>500?"Window delayed":null;
    }
}
sealed partial class Freeze {
    [StructLayout(LayoutKind.Sequential)] struct Point {public int X,Y;}
    [StructLayout(LayoutKind.Sequential)] struct Msg {public IntPtr hwnd;public uint id;public UIntPtr w;public IntPtr l;public uint time;public Point pt;public uint extra;}
    delegate IntPtr Callback(int code,IntPtr w,IntPtr l);
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookExW(int id,Callback cb,IntPtr module,uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern bool PeekMessageW(out Msg m,IntPtr h,uint min,uint max,uint remove);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessageW(ref Msg m);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("kernel32.dll")] static extern int GetTickCount();
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandleW(IntPtr name);
    const int EscapeId=3912,Tag=0x52494D50;
    readonly TrialKeys keys;
    readonly Profile profile;
    readonly Callback keyboard,mouse;
    readonly Thread thread;
    readonly uint emergency;
    readonly TrialWatch watch;
    long pressed,loop,peakUi,peakHook;
    Point anchor;
    volatile int epoch;
    readonly FrameQueue frames=new();
    readonly ReportGuard reports=new();
    public bool Recovering=>reports.Waiting;
    public void RejectReport(){
        if(!Stopping && !done)reports.Reject();
    }
    void ResetInvalidGesture(){
        if(!reports.ResetNeeded())return;
        revision++;stroke=null;engine.Cancel();
        keys.CancelForRecovery();
        if(epoch!=0)Interlocked.Exchange(ref duration,Elapsed(pressed,Environment.TickCount64));
        epoch=0;
        safety.Disable();safety.Enable(true);
    }
    readonly InputSafety safety=new();
    readonly bool clearAtStart;
    volatile bool ready,done;
    string reason;
    int blocked,passes; long duration;
    readonly PadEngine engine;
    static readonly ControlLoop controls=MakeLoop();
    static ControlLoop MakeLoop(){var loop=new ControlLoop(()=>new SystemControl());loop.Start();return loop;}
    volatile Stroke stroke;
    readonly double aspect;
    volatile int revision;
    public Feedback Feedback{
        get{
            var v=engine.View;
            if(epoch!=0 && !v.Finished){
                if(v.Area==Zone.Top && v.Button>=0)return new(profile.Buttons[v.Button].Label(),-1,v.Button);
                if(v.Area==Zone.Middle && v.Path!=null)return new(v.Text,-1,-1,v.Path);
            }
            return stroke?.Status;
        }
    }
    public int Activation=>Recovering?0:epoch;
    public (int X,int Y) Cursor=>(anchor.X,anchor.Y);
    public bool Stopping=>Volatile.Read(ref reason)!=null;
    public Preview View=>engine.View;
    public Freeze(uint hotkey,Action<Action> enqueue,bool clear,Calibration settings,Profile options=null){
        profile=options??new Profile();keys=new TrialKeys(profile.Key);
        engine=new PadEngine(settings);
        aspect=settings.Aspect;
        clearAtStart=clear;
        watch=new TrialWatch(enqueue);
        emergency=hotkey;keyboard=Keyboard;mouse=Mouse;
        thread=new Thread(Run){IsBackground=true,Name="Rimpad input safety"};
    }
    internal bool HasActivated=>keys.Epoch!=0;
    public bool Done=>done;
    internal const string EscapePause="Esc - paused for this session";
    internal bool Ready=>ready && !Stopping && !done;
    internal string StopReason=>Volatile.Read(ref reason);
    internal static bool PersistStop(string why)=>why!=null && why!="Stopped" && why!="Paused" &&
        why!=EscapePause && why!="Session ending" && !why.StartsWith("Session changed") &&
        why!="Devices changed" && why!=BusyAtStart;
    internal const string BusyAtStart="Release modifiers and mouse buttons, then retry";
    internal static bool Busy(int key)=>Down(91)||Down(92)||Down(TrialKeys.F23)||Conflict() || key!=0 && Down(key);
    internal static string CheckShortcut(uint code){
        if(!RegisterHotKey(IntPtr.Zero,EscapeId,0x4003,code))return Win.Error().ToString();
        return UnregisterHotKey(IntPtr.Zero,EscapeId)?"OK":"Release failed";
    }
    public void Start(){watch.Acknowledge();thread.Start();}
    public void Stop(string why="Stopped")=>Interlocked.CompareExchange(ref reason,why,null);
    public void Close(){Stop();if(thread.IsAlive)thread.Join(300);}
    int activeFrames;
    public void Frame(System.Collections.Generic.List<Finger> contacts,int stamp){
        if(Volatile.Read(ref reason)!=null)return;
        int stream=reports.Stream;
        if(!ContactEvent.From(safety.Generation,stamp,contacts,out var frame)){Stop("Invalid contact");return;}
        frame=frame with {Stream=stream};
        if(!frames.Push(frame))Stop("Queue full • paused");
    }
    void Drain(){
        for(int i=0;i<FrameQueue.Limit && frames.Pop(out var f);i++){
            if(Volatile.Read(ref reason)!=null)return;
            ResetInvalidGesture();
            if(reports.ConsumeRecovery(f))continue;
            int stream=f.Stream;
            ulong prior=safety.Primary;
            if(!safety.Accept(f)){Stop("Contact continuity lost - paused");return;}
            engine.Consume(safety,prior,f);
            if(prior==0 && safety.Primary!=0){
                revision++;
                int token=epoch;
                Stroke created=null;
                created=engine.Active && engine.Live?new Stroke(engine.View.Area.Value,()=>reports.Valid(stream) && epoch==token && token!=0 && !Stopping && stroke==created):null;
                stroke=created;
            }
            if(prior!=0 && safety.Primary==0 && engine.View.Finished && engine.View.Area is Zone.Top or Zone.Middle){
                var v=engine.View;
                if(v.Area==Zone.Top && v.Button<0 || v.Area==Zone.Middle && v.Path==null)continue;
                if(unchecked((uint)(GetTickCount()-f.Stamp))>350){Stop("Delayed lift - paused");return;}
                int version=revision;
                var one=new Stroke(v.Area.Value,()=>reports.Valid(stream) && revision==version && !Stopping){
                    Selection=new Commit(v,aspect,()=>epoch==0,()=>Stop("Incomplete shortcut - paused"),profile),Status=new("Checking selection")
                };
                stroke=one;
                controls.Submit(one,0,true);
                continue;
            }
            if(prior!=0 && !engine.Active && !engine.View.Finished)stroke=null;
            if(stroke!=null && stroke.Selection==null && (prior!=0 || safety.Primary!=0))
                controls.Submit(stroke,engine.Offset,!engine.Active);
            if(f.Down!=0 && safety.State==Mode.ActiveContact)activeFrames++;
        }
    }
    internal static long Elapsed(long start,long end)=>Math.Max(0,end-start);
    public string Status{
        get{
            string state=Volatile.Read(ref reason)??(!ready?"Preparing":Recovering?"Lift all fingers and release the activation key":epoch!=0?"Key held":"Ready");
            long ms=epoch==0?Interlocked.Read(ref duration):Math.Max(0,Environment.TickCount64-Interlocked.Read(ref pressed));
            return $"{state}   |   {safety.State}   •   Holds {keys.Epoch}   •   {ms} ms   •   Blocked {blocked}\nStarted {safety.Started}     Lifted {safety.Completed}     Cancelled {safety.Cancelled}     Bypasses {passes}     Frames {activeFrames}\nPeak gaps    Window {peakUi} ms    Hook {peakHook} ms"+(safety.Suppress && safety.Waiting?"     Lift all fingers":"");
        }
    }
    static bool Down(int k)=>GetAsyncKeyState(k)<0;
    static bool Conflict()=>Down(16)||Down(17)||Down(18)||Down(1)||Down(2)||Down(4)||Down(5)||Down(6);
    bool Healthy(){
        long t=Environment.TickCount64;
        long ui=t-watch.Last,hook=t-loop;
        peakUi=Math.Max(peakUi,ui);peakHook=Math.Max(peakHook,hook);
        string fault=TrialWatch.Fault(ui,hook);
        if(fault!=null)Stop(fault);
        else if(controls.Stalled(t))Stop("Device call timed out - paused");
        return ready && Volatile.Read(ref reason)==null;
    }
    IntPtr Keyboard(int code,IntPtr w,IntPtr l){
        try{
            if(code==0 && Healthy() && (Marshal.ReadInt32(l,8)&0x10)==0 && Marshal.ReadIntPtr(l,16)!=(IntPtr)Tag){
                int vk=Marshal.ReadInt32(l);bool down=w==(IntPtr)0x100 || w==(IntPtr)0x104;
                if(keys.InterruptsSelection(vk,down)){
                    revision++;
                    var pending=stroke;
                    if(pending?.Selection!=null && !pending.Closed){
                        stroke=null;
                        engine.Cancel();
                    }
                }
                if(vk==27 && down)Stop(EscapePause);
                if(vk==emergency && down && Down(17) && Down(18))Stop("Emergency stop • paused");
                ResetInvalidGesture();
                if(Recovering){
                    if(keys.Input(vk,down,false,true))return (IntPtr)1;
                    return CallNextHookEx(IntPtr.Zero,code,w,l);
                }
                bool was=keys.Armed;int before=keys.Epoch;
                bool suppress=keys.Route(safety,vk,down,false,down && (profile.Key!=0?vk==profile.Key && (Conflict()||Down(91)||Down(92)):vk==TrialKeys.F23 && (Down(17)||Down(18)||Down(1)||Down(2)||Down(4)||Down(5)||Down(6))),Marshal.ReadInt32(l,12));
                if(was && !keys.Armed){
                    if(engine.Active){stroke=null;engine.Cancel();}
                    Interlocked.Exchange(ref duration,Elapsed(pressed,Environment.TickCount64));
                }
                if(was && keys.Bypass)passes++;
                if(keys.Armed && before!=keys.Epoch){
                    revision++;stroke=null;
                    if(!safety.Suppress){Stop("Activation out of sequence");return CallNextHookEx(IntPtr.Zero,code,w,l);}
                    pressed=Environment.TickCount64;
                    if(!GetCursorPos(out anchor))Stop("Cursor unavailable");
                }
                epoch=keys.Armed?keys.Epoch:0;
                if(suppress)return (IntPtr)1;
            }
        }catch{Stop("Keyboard fault");}
        return CallNextHookEx(IntPtr.Zero,code,w,l);
    }
    IntPtr Mouse(int code,IntPtr w,IntPtr l){
        try{
            if(code==0 && Healthy() && !Recovering && keys.Armed && safety.Suppress && (Marshal.ReadInt32(l,12)&1)==0 && Marshal.ReadIntPtr(l,24)!=(IntPtr)Tag){
                blocked++;return (IntPtr)1;
            }
        }catch{Stop("Pointer fault");}
        return CallNextHookEx(IntPtr.Zero,code,w,l);
    }
    bool Matches()=>profile.Key!=0?!keys.Armed || Down(profile.Key):keys.Matches(Down(91)||Down(92),Down(16));
    void Run(){
        IntPtr k=IntPtr.Zero,m=IntPtr.Zero;bool registered=false;
        try{
            PeekMessageW(out _,IntPtr.Zero,0,0,0);
            registered=RegisterHotKey(IntPtr.Zero,EscapeId,0x4003,emergency);
            if(!registered){Stop("Shortcut unavailable • disabled ("+Marshal.GetLastWin32Error()+")");return;}
            if(Busy(profile.Key)){Stop(BusyAtStart);return;}
            var module=GetModuleHandleW(IntPtr.Zero);
            k=SetWindowsHookExW(13,keyboard,module,0);
            if(k==IntPtr.Zero){Stop("Keyboard hook unavailable");return;}
            m=SetWindowsHookExW(14,mouse,module,0);
            if(m==IntPtr.Zero){Stop("Mouse hook unavailable");return;}
            safety.Enable(clearAtStart);
            loop=Environment.TickCount64;ready=true;
            long mismatch=0;
            while(Healthy()){
                loop=Environment.TickCount64;
                watch.Request(loop);
                for(int i=0;i<32 && PeekMessageW(out var msg,IntPtr.Zero,0,0,1);i++){
                    if(msg.id==0x312 || msg.id==0x12){Stop("Emergency stop • paused");break;}
                    DispatchMessageW(ref msg);
                }
                if(!Healthy())break;
                ResetInvalidGesture();
                Drain();
                ResetInvalidGesture();
                if(!Healthy())break;
                if(!Matches()){
                    if(mismatch==0)mismatch=loop;
                    else if(loop-mismatch>100)Stop("Activation key lost • paused");
                }else{
                    mismatch=0;
                    if(!Recovering && keys.Armed && (!GetCursorPos(out var pos)||pos.X!=anchor.X||pos.Y!=anchor.Y)){
                        Stop("Cursor moved • freeze failed");break;
                    }
                }
                Thread.Sleep(5);
            }
        }catch{Stop("Trial fault");}
        finally{
            ready=false;
            if(engine.Active){stroke=null;engine.Cancel();}
            safety.Reset();frames.Clear();
            if(epoch!=0)Interlocked.Exchange(ref duration,Elapsed(pressed,Environment.TickCount64));
            epoch=0;
            if(m!=IntPtr.Zero)UnhookWindowsHookEx(m);
            if(k!=IntPtr.Zero)UnhookWindowsHookEx(k);
            if(registered)UnregisterHotKey(IntPtr.Zero,EscapeId);
            safety.Disable();
            done=true;
        }
    }
}




