using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Threading;
using System.Text;

partial class Probe:Window {
    static SolidColorBrush ColorOf(string c)=>new((Color)ColorConverter.ConvertFromString("#"+c));
    static readonly Brush Mint=ColorOf("75E5C2"),Ink=ColorOf("10161E"),Quiet=ColorOf("A9B9CF"),Card=ColorOf("1C2634");
    static TextBlock Label(string s,int size,Brush color)=>new(){Text=s,FontSize=size,Foreground=color,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,5)};
    readonly Canvas plot=new(){Background=Card,ClipToBounds=true};
    readonly Border surface=new(){Background=Card,BorderBrush=ColorOf("394859"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),Padding=new Thickness(8),Margin=new Thickness(0,12,0,10)};
    readonly TextBlock status=Label("Ready to test",19,Mint),stats=Label("",15,Brushes.White),info=Label("",13,Quiet),position=Label("",14,Mint);
    readonly TextBox details=new(){IsReadOnly=true,Background=Ink,Foreground=Quiet,BorderThickness=new Thickness(0),FontFamily=new FontFamily("Consolas"),FontSize=13,Height=145,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,TextWrapping=TextWrapping.Wrap};
    readonly Slider ratio=new(){Minimum=0.75,Maximum=3,Value=1.6,Width=150,VerticalAlignment=VerticalAlignment.Center};
    readonly TextBlock aspect=Label("",13,Quiet);
    readonly DispatcherTimer timer=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(40)};
    readonly Dictionary<IntPtr,Pad> pads=new();
    readonly List<(Pad pad,byte[] report,long time)> sample=new();
    Button start,record,replay,clear;
    Freeze trial;
    Indicator indicator;
    Feedback displayed;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetMessageTime();
    Button toggle;
    readonly ComboBox emergency=new(){ItemsSource=new[]{"Ctrl + Alt + F11","Ctrl + Alt + F10"},SelectedIndex=0,VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(7)};
    readonly TextBlock trialInfo=Label("Start test, slide one finger, then lift to unlock the freeze trial.",14,Mint);
    bool lifted,eligible,watching;
    [System.Runtime.InteropServices.DllImport("wtsapi32.dll")] static extern bool WTSRegisterSessionNotification(IntPtr h,uint flags);
    [System.Runtime.InteropServices.DllImport("wtsapi32.dll")] static extern bool WTSUnRegisterSessionNotification(IntPtr h);
    internal void PostCheck(Action check)=>Dispatcher.BeginInvoke(DispatcherPriority.Normal,check);
    void Toggle(){
        if(trial!=null && !trial.Done){trial.Stop();return;}
        if(!running || !eligible || pads.Count!=1 || !watching)return;
        if(practicing || capturing || dirty || store.Locked || recording)return;
        startPending=false;
        if(production && System.IO.File.Exists(FaultFile))System.IO.File.Delete(FaultFile);
        StartControls();
    }
    bool running,recording,manual;
    int bytes,failures;
    long began,last;
    string error="",summary="";
    IntPtr hwnd;
    Pad selected;
    (Pad,int,int,int,int,double,double) rendered;
    static Button ActionButton(string name,Action action,bool accent=false){
        var b=new Button{Content=name,Padding=new Thickness(16,9,16,9),Margin=new Thickness(0,6,9,6),Background=accent?Mint:ColorOf("D6E0ED"),Foreground=Ink,FontWeight=FontWeights.SemiBold,BorderThickness=new Thickness(0),FontSize=14};
        b.Click+=(_,_)=>{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"Rimpad");}};
        return b;
    }
    public Probe(bool desktop=false){
        production=desktop;
        BuildStudio();
        SourceInitialized+=(_,_)=>{hwnd=new WindowInteropHelper(this).Handle;HwndSource.FromHwnd(hwnd).AddHook(Message);watching=WTSRegisterSessionNotification(hwnd,0);};
        Closing+=(_,e)=>{if(tray!=null && !quitting){e.Cancel=true;EndPractice();EndRecording();capturing=false;capture.Content=KeyName(draft.Key)+"  •  Change";Hide();return;}timer.Stop();DisposeTray();Stop();indicator?.Close();Clear();if(watching)WTSUnRegisterSessionNotification(hwnd);};
        timer.Tick+=(_,_)=>Tick();timer.Start();Tick();
    }
    void Resize(){
        double a=!manual && selected?.Ratio is >=0.75 and <=3?selected.Ratio:ratio.Value;
        aspectValue=a;drawn=null;
        aspect.Text=$"Pad width / height   {a:F2}   "+(!manual && selected?.Ratio is >=0.75 and <=3?"(device)    ":"(manual)    ");
        double w=Math.Min(Math.Max(230,ActualWidth-335),a*240);
        surface.Width=w+18;surface.Height=w/a+18;
    }
    public void Start(){
        pads.Clear();selected=null;failures=0;error="";last=0;
        if(!Win.Register(hwnd)){status.Text="Registration failed";info.Text=Win.Error().Message;return;}
        running=true;start.Content="Disconnect";Scan();Tick();
    }
    void Scan(){
        trial?.Stop("Devices changed");lifted=eligible=false;
        EndRecording();pads.Clear();selected=null;last=0;
        var report=new StringBuilder($"Windows {Environment.OSVersion.Version}   |   Raw Input 0D/05 registered\n");
        try{
            var entries=Win.Devices().ToList();report.AppendLine($"{entries.Count} HID collections enumerated");
            foreach(var e in entries){
                try{
                    var d=Win.Descriptor(e.Handle,out string name);
                    if(d==null)continue;
                    var p=new Pad(d,name);pads[e.Handle]=p;selected??=p;report.AppendLine(p.Details);
                }catch(Exception ex){report.AppendLine(ex.Message);failures++;error=ex.Message;}
            }
        }catch(Exception ex){report.AppendLine(ex.Message);failures++;error=ex.Message;}
        summary=report.ToString();Resize();
    }
    public void Stop(){
        startPending=false;EndPractice();trial?.Close();indicator?.Clear();lifted=false;
        if(running && !Win.Register(IntPtr.Zero)){error=Win.Error().Message;info.Text="Could not unregister. Close the app. "+error;}
        EndRecording();running=false;start.Content="Connect";status.Text="Test stopped";plot.Children.Clear();position.Text="";rendered=default;
    }
    void EndRecording(){recording=false;record.Content="Record 10 s";}
    void Clear(){EndRecording();sample.Clear();bytes=0;}
    void Replay(){
        var lines=new List<string>{"Simulation with Copilot held throughout • last six results per device"};
        foreach(var group in sample.GroupBy(a=>a.pad)){
            var copy=new Pad(group.Key.Descriptor,"Replay");
            var simulation=new PadReplay(new Calibration(aspectValue,edge.Value));
            foreach(var item in group){
                int previous=copy.State.Total;
                copy.Parse(item.report,item.time);
                if(copy.Errors!=0)simulation.Abort();
                else if(copy.State.Total!=previous)simulation.Feed(copy.State.Current,unchecked((int)item.time));
            }
            lines.Add($"{copy.Reports} reports, {copy.State.Total} frames, {copy.Errors} errors. {copy.LastError}");
            lines.Add(simulation.Summary);
        }
        MessageBox.Show(this,string.Join("\n",lines),"Rimpad • Replay results");
    }
    IntPtr Message(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
        try{
            if(msg==0x218 && w.ToInt64() is 4 or 6 or 7 or 18 || msg==0x2b1){
                trial?.Stop("Session changed • restart test");lifted=eligible=false;
                if(running)Stop();
            }
            if(msg==0x11){startPending=false;trial?.Stop("Session ending");}
            if(running && msg==0xfe){EndPractice();Scan();}
            if(running && msg==0xff){
                int stamp=GetMessageTime();
                var b=Win.Packet(l);
                if(!pads.TryGetValue(new IntPtr(BitConverter.ToInt64(b,8)),out var p))return IntPtr.Zero;
                long now=Environment.TickCount64;
                foreach(var r in Win.Split(b)){
                    if(recording){
                        if(now-began>=10000 || bytes+r.Length>2097152 || sample.Count>=5000)EndRecording();
                        else{sample.Add((p,r,now));bytes+=r.Length;}
                    }
                    if(selected!=p){selected=p;Resize();}
                    int previous=p.State.Total,errors=p.Errors;
                    p.Parse(r,now);last=now;
                    if(p.Errors!=errors){EndPractice();lifted=eligible=false;trial?.Stop("Invalid report • paused");}
                    else if(previous!=p.State.Total){
                        bool down=p.State.Current.Any(f=>f.Tip);
                        if(practicing)PracticeFrame(p.State.Current,stamp);else if(trial!=null && !trial.Done)trial.Frame(p.State.Current,stamp);
                        lifted=!down && p.State.Active>0;
                        if(lifted)eligible=true;
                    }
                }
            }
        }catch(Exception ex){trial?.Stop("Input fault");lifted=eligible=false;failures++;error=ex.Message;foreach(var p in pads.Values)p.State.Reset();}
        return IntPtr.Zero;
    }
    public string Evidence=>summary+"\n"+status.Text+"\n"+stats.Text+"\n"+info.Text+"\nSession notifications: "+watching;
    void Tick(){
        
        SignInTick();
        bool testing=trial!=null && !trial.Done;
        StudioTick(testing);
        long t=Environment.TickCount64;
        if(hwnd!=IntPtr.Zero && !watching)trialInfo.Text="Session notifications unavailable • freeze disabled";
        if(recording && t-began>=10000)EndRecording();
        record.IsEnabled=running && pads.Count>0;replay.IsEnabled=!recording && sample.Count>0;clear.IsEnabled=sample.Count>0;
        if(testing){record.IsEnabled=false;replay.IsEnabled=false;}
        if(!running)return;
        foreach(var d in pads.Values)if(d.State.Expire(t)){EndPractice();d.Fail("Incomplete frame timed out");trial?.Stop("Frame timeout");lifted=eligible=false;}
        var p=selected;var state=p?.State;
        status.Text=p==null?"Registered  ·  No accessible touchpad found":state.Active>0?"Contact data received":p.Reports>0?"Reports received  ·  Waiting for valid touch":"Registered  ·  Waiting for reports";
        stats.Text=$"Pads   {pads.Count}      Reports   {p?.Reports??0}      Frames   {state?.Total??0}      With touch   {state?.Active??0}      Multi   {state?.Multi??0}      Tip up   {state?.Lifts??0}";
        info.Text=$"Errors   {failures+(p?.Errors??0)}   {(!string.IsNullOrEmpty(p?.LastError)?p.LastError:error)}     Sample   {sample.Count} reports"+(recording?$"   •   Recording {(t-began)/1000.0:F1} s":"");
        string text=summary+(p==null?"":"\nReceived IDs   "+string.Join(", ",p.Seen));
        if(details.Text!=text)details.Text=text;
        double width=plot.ActualWidth,height=plot.ActualHeight;
        var signature=(p,p?.Reports??0,state?.Current.Count??0,p?.Errors??0,failures,width,height);
        var v=testing?trial.View:Preview.Ready;
        var feedback=testing?trial.Feedback:null;
        if(testing && !trial.Stopping)indicator?.Refresh(trial.Activation,trial.Cursor,feedback,t);
        else indicator?.Clear();
        if(page==3 && state!=null)position.Text=state.Current.Count==0?"No current contacts":string.Join("   ",state.Current.Take(4).Select(f=>$"#{f.Id}   x {f.X:F3}   y {f.Y:F3}   {(f.Tip?"down":"up")}"));
        if(width<20 || height<20 || !IsVisible || page!=0)return;
        if(signature==rendered && drawn==v && displayed==feedback)return;
        if(drawn!=v || displayed!=feedback)result.Text=feedback?.Text??(v.Area==null?"Hold "+KeyName(saved.Key)+" and touch the pad":v.Area==Zone.Top && v.Button>=0?saved.Buttons[v.Button].Label():v.Text);
        displayed=feedback;
        drawn=v;
        rendered=signature;
        plot.Children.Clear();
        DrawMap(width,height,v);
        position.Text=last==0?"No touch reports yet":$"Last report   +{last-sessionStart} ms";
        if(state==null || state.Current.Count==0)return;
        position.Text=string.Join("       ",state.Current.Take(4).Select(f=>$"#{f.Id}   x {f.X:F3}   y {f.Y:F3}   {(f.Tip?"down":"up")}"));
        foreach(var f in state.Current){
            var dot=new Ellipse{Width=20,Height=20,Stroke=Mint,StrokeThickness=2,Fill=f.Tip?Mint:Ink};
            Canvas.SetLeft(dot,width*f.X-10);Canvas.SetTop(dot,height*f.Y-10);plot.Children.Add(dot);
        }
    }
    readonly long sessionStart=Environment.TickCount64;
    [STAThread] public static int Main(string[] args){
        Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        if(args.Contains("--qa"))return QualityRun(args.Contains("--realtime"));
        if(args.Contains("--test"))return Tests.Run();
        using var mutex=new Mutex(true,@"Local\Rimpad.GesturePreview",out bool first);
        using var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Rimpad.GesturePreviewShow");
        bool background=StartupRequest(args);
        if(!first){if(ShouldRestore(args))signal.Set();return 0;}
        var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};var win=new Probe(true);
        var watch=ThreadPool.RegisterWaitForSingleObject(signal,(_,_)=>win.Dispatcher.InvokeAsync(()=>{win.Restore();}),null,-1,false);
        app.MainWindow=win;
        if(background){
            if(!win.BeginTraySession()){watch.Unregister(null);win.Quit();return 2;}
        }else win.Show();
        int result=app.Run();watch.Unregister(null);return result;
    }
}








