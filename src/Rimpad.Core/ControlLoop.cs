using System;
using System.Threading;
using System.Linq;

enum Outcome { Success, Unsupported, Changed, Failed, IncompleteShortcut }
record ActionResult(Outcome State,int Value=0,string Detail=null);
interface IAction:IDisposable {
    ActionResult Execute(Command command,Func<bool> current)=>new(Outcome.Unsupported);
    ActionResult ExecuteBinding(Binding b,Func<bool> current)=>Execute(b.Kind,current);
    ActionResult Open(Zone zone);
    ActionResult Apply(int value,Func<bool> current);
}
record Feedback(string Text,int Percent=-1,int Button=-1,Pt[] Drawing=null);
enum Command { None, Notes, Screenshot, Desktop, Playback, Mute, TaskView, File, Chord }
record Commit(Preview View,double Aspect,Func<bool> Released,Action Pause=null,Profile Options=null){
    public Binding Map(out string desc){
        desc=View.Text;
        if(Options==null)return new(Resolve());
        if(!View.Finished)return new(Command.None);
        if(View.Area==Zone.Top && View.Button is >=0 and <5){
            desc="Button disabled";
            return Options.Buttons[View.Button];
        }
        if(View.Area!=Zone.Middle || View.Path==null)return new(Command.None);
        var m=Shapes.Identify(View.Path,Aspect,Options);
        var g=Options.Gestures.FirstOrDefault(x=>x.Name==m.Name);
        desc=g==null?"Unknown gesture":g.Name+" disabled";
        return g?.Enabled==true?g.Action:new(Command.None);
    }
    public Command Resolve(){
        if(!View.Finished)return Command.None;
        if(View.Area==Zone.Top)return View.Button switch{
            0=>Command.Notes,1=>Command.Screenshot,2=>Command.Desktop,
            3=>Command.Playback,4=>Command.Mute,_=>Command.None
        };
        if(View.Area!=Zone.Middle || View.Path==null)return Command.None;
        return Shapes.Identify(View.Path,Aspect).Name switch{
            "Circle"=>Command.TaskView,"Tick"=>Command.Screenshot,_=>Command.None
        };
    }
}
sealed class Stroke {
    public Commit Selection;
    public readonly Zone Area;
    public readonly Func<bool> Allowed;
    public volatile Feedback Status;
    public volatile bool Closed;
    public Stroke(Zone area,Func<bool> allowed){
        Area=area;Allowed=allowed;
        Status=new("Checking "+Name+"…");
    }
    public string Name=>Area switch{ Zone.Right=>"Volume",Zone.Left=>"Brightness",Zone.Bottom=>"Seek",_=>"Action" };
    public string Unsupported=>Area==Zone.Bottom?"Seeking not supported":Name+" not available";
    public Feedback Show(int n)=>Area==Zone.Bottom?new(n==0?"Seek · slide horizontally":(n>0?"Forward   ":"Back   ")+Math.Abs(n)+" s"):new($"{Name}    {n}%",n);
}
record Demand(Stroke Stroke,int Delta,long Time,bool Lift);
// One mailbox per app. Only the worker touches COM, WMI or WinRT.
sealed class ControlLoop {
    readonly Func<IAction> factory;
    volatile Demand latest;
    long busy;
    public bool Stalled(long now){
        long started=Interlocked.Read(ref busy);
        return started!=0 && now-started>1100;
    }
    ActionResult Call(Func<ActionResult> work){
        Interlocked.Exchange(ref busy,Environment.TickCount64);
        try{return work();}finally{Interlocked.Exchange(ref busy,0);}
    }
    readonly AutoResetEvent wake=new(false);
    public ControlLoop(Func<IAction> create){factory=create;}
    public void Start()=>new Thread(Run){IsBackground=true,Name="Rimpad controls"}.Start();
    public void Submit(Stroke s,int delta,bool lift){
        if(s.Closed)return;
        latest=new(s,delta,Environment.TickCount64,lift);wake.Set();
    }
    public static int Target(Zone area,int initial,int delta)=>area==Zone.Bottom?delta:Math.Clamp(initial+delta,0,100);
    public bool Valid(Demand d)=>latest?.Stroke==d.Stroke && d.Stroke.Allowed() && Environment.TickCount64-d.Time<1100;
    void Run(){
        while(true){
            wake.WaitOne();
            var first=latest;
            if(first==null || first.Stroke.Closed)continue;
            var s=first.Stroke;
            try{if(s.Selection!=null)Dispatch(first);else Process(first);}
            catch{if(s.Allowed())s.Status=new(s.Name+" failed");}
            finally{s.Closed=true;var end=latest;if(end?.Stroke==s)Interlocked.CompareExchange(ref latest,null,end);}
        }
    }
    void Dispatch(Demand d){
        var s=d.Stroke;
        var selection=s.Selection;
        bool Current()=>latest?.Stroke==s && s.Allowed();
        if(!d.Lift || !Current())return;
        if(!Valid(d)){s.Status=new("Action expired");return;}
        var binding=selection.Map(out string desc);
        var command=binding.Kind;
        if(command==Command.None){
            s.Status=new(desc);return;
        }
        bool shortcut=command is Command.Desktop or Command.TaskView or Command.Chord;
        string name=command switch{Command.TaskView=>"Circle → Task View",Command.Playback=>"Play / pause",
            Command.Screenshot when s.Area==Zone.Middle=>"Tick → Screenshot",_=>command.ToString()};
        if(selection.Options!=null)name=binding.Label();
        if(shortcut){
            s.Status=new("Release key for "+(command==Command.Desktop?"Desktop":name));
            while(!selection.Released()){
                if(!Current())return;
                if(Environment.TickCount64-d.Time>5000){s.Status=new("Release timed out");return;}
                Thread.Sleep(8);
            }
        }
        long start=shortcut?Environment.TickCount64:d.Time;
        bool ValidNow()=>Current() && Environment.TickCount64-start<1100 && (!shortcut || selection.Released());
        if(!ValidNow())return;
        using var action=new Cleanup(factory(),this);
        s.Status=new(name+"…");
        var r=Call(()=>action.Instance.ExecuteBinding(binding,ValidNow));
        if(r.State==Outcome.IncompleteShortcut){selection.Pause?.Invoke();return;}
        if(Current())s.Status=new(r.Detail ?? (r.State switch{
            Outcome.Success=>name+" requested",Outcome.Unsupported=>name+" unavailable",
            Outcome.Changed=>"Action cancelled",_=>name+" failed"}));
    }
    sealed record Cleanup(IAction Instance,ControlLoop Loop):IDisposable {
        public void Dispose()=>Loop.Call(()=>{Instance.Dispose();return new(Outcome.Success);});
    }
    void Process(Demand first){
        var s=first.Stroke;
        bool Current()=>latest?.Stroke==s && s.Allowed();
        void Report(Outcome state,string detail=null){
            if(Current())s.Status=new(detail ?? state switch{Outcome.Unsupported=>s.Unsupported,Outcome.Changed=>"Target changed · lift to retry",_=>s.Name+" failed or timed out"});
        }
        if(!Valid(first)){Report(Outcome.Failed);return;}
        using var action=new Cleanup(factory(),this);
        var device=action.Instance;
        var start=Call(()=>device.Open(s.Area));
        if(!Valid(first)){Report(Outcome.Failed);return;}
        if(start.State!=Outcome.Success){Report(start.State,start.Detail);return;}
        int previous=start.Value;
        s.Status=s.Show(previous);
        while(Current()){
            var d=latest;
            if(d?.Stroke!=s)return;
            int target=Target(s.Area,start.Value,d.Delta);
            if(target!=previous){
                if(!Valid(d)){Report(Outcome.Failed);return;}
                var r=Call(()=>device.Apply(target,()=>Valid(d)));
                if(!Current())return;
                if(!Valid(d)){Report(Outcome.Failed);return;}
                
                if(r.State!=Outcome.Success){Report(r.State,r.Detail);return;}
                previous=target;
                s.Status=s.Show(r.Value);
                Thread.Sleep(s.Area==Zone.Right?28:105);
            }
            if(d.Lift)return;
            if(latest==d)wake.WaitOne(60);
        }
    }
}



