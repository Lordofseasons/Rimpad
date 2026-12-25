using System;
using System.Threading;
using System.Threading.Tasks;

static class EdgeTests {
    sealed class Sim:IAction {
        public int writes,opens;
        public readonly ManualResetEventSlim inside=new(),resume=new();
        public Outcome capability=Outcome.Success,writeResult=Outcome.Success;
        public ActionResult Open(Zone area){
            opens++;inside.Set();resume.Wait(2000);
            return new(capability,40);
        }
        public ActionResult Apply(int n,Func<bool> valid){
            if(!valid())return new(Outcome.Changed);
            writes++;return new(writeResult,n);
        }
        public void Dispose(){}
    }
    public static void Run(Action<bool,string> check){
        check(SystemControl.Nearest(43,new byte[]{0,20,40,60,100})==40,"panel level step");
        check(SystemControl.Nearest(0,new byte[]{5,50,100})==5,"panel minimum");
        check(SystemControl.Nearest(105,null)==100,"missing levels clamp");
        int reads=0;
        var verified=SystemControl.Verify(60,0,()=>++reads<3?50:60,()=>true,()=>{});
        check(verified.State==Outcome.Success && reads==3,"delayed brightness confirmation and signed zero");
        check(SystemControl.Verify(60,null,()=>60,()=>true,()=>{}).Value==60,"missing status with confirmed level");
        reads=0;
        var rejected=SystemControl.Verify(60,0x80041003u,()=>++reads,()=>true,()=>{});
        check(rejected.State==Outcome.Failed && rejected.Detail.Contains("80041003") && reads==0,"WMI rejection code");
        var unchanged=SystemControl.Verify(60,0u,()=>{reads++;return 45;},()=>true,()=>{});
        check(unchanged.State==Outcome.Failed && unchanged.Detail.Contains("45%") && reads==4,"unchanged panel does not report success");
        check(SystemControl.Verify(60,null,()=>null,()=>true,()=>{}).State==Outcome.Changed,"panel gone during readback");
        check(SystemControl.Verify(60,0,()=>++reads,()=>false,()=>{}).State==Outcome.Changed && reads==4,"release stops verification");
        var hud=new Indicator();
        hud.Refresh(1,(40,60),new("Volume",55),100);
        check(hud.Safe && hud.IsVisible && !hud.ShowActivated && !hud.IsActive,"overlay flags and visibility");
        hud.Refresh(1,(40,60),new("Volume",55),1350);
        check(!hud.IsVisible,"overlay fade");
        hud.Close();
        check(typeof(System.Management.ManagementObject).Assembly.GetName().Version.Major==10,"Management assembly loaded");
        check(typeof(System.CodeDom.CodeObject).Assembly.GetName().Version.Major==10,"CodeDom assembly loaded");
        const long sec=10000000;
        check(SystemControl.SeekTarget(10*sec,-20,sec,60*sec)==sec,"native seek lower bound");
        check(SystemControl.SeekTarget(10*sec,100,sec,60*sec)==60*sec,"native seek upper bound");
        check(SystemControl.SeekTarget(10*sec,5,sec,60*sec)==15*sec,"native seek ticks");
        check(ControlLoop.Target(Zone.Right,99,9)==100 && ControlLoop.Target(Zone.Left,22,-50)==0,"level clamps");
        check(ControlLoop.Target(Zone.Bottom,0,-5)==-5,"negative seek");
        var engine=new PadEngine(new());
        engine.Begin(new(.99,.9),0);engine.Move(new(.99,.02),10);
        check(engine.Live && engine.Offset==100,"live displacement independent of simulated baseline");
        engine.Begin(new(.5,.5),15);check(!engine.Live,"shape isolated from live controls");
        Sim fake=new();
        var loop=new ControlLoop(()=>fake);loop.Start();
        var s=new Stroke(Zone.Left,()=>true);
        loop.Submit(s,0,false);
        check(fake.inside.Wait(1500),"worker starts asynchronously");
        check(loop.Stalled(Environment.TickCount64+1200),"stall watchdog independent of blocked worker");
        for(int i=1;i<=30;i++)loop.Submit(s,i,i==30);
        fake.resume.Set();
        check(SpinWait.SpinUntil(()=>s.Closed,2000) && fake.opens==1 && fake.writes==1 && s.Status.Percent==70,"burst coalesced from initial brightness");
        fake=new();int allowed=1;
        s=new(Zone.Right,()=>Volatile.Read(ref allowed)!=0);
        loop.Submit(s,5,false);check(fake.inside.Wait(1500),"blocked adapter entered");
        Interlocked.Exchange(ref allowed,0);fake.resume.Set();
        check(SpinWait.SpinUntil(()=>s.Closed,2000) && fake.writes==0,"cancel while opening prevents write");
        fake=new(){capability=Outcome.Unsupported};fake.resume.Set();
        s=new(Zone.Bottom,()=>true);loop.Submit(s,5,true);
        check(SpinWait.SpinUntil(()=>s.Closed,2000) && s.Status.Text=="Seeking not supported" && fake.writes==0,"missing seek capability");
        fake=new(){writeResult=Outcome.Changed};fake.resume.Set();
        s=new(Zone.Right,()=>true);loop.Submit(s,5,true);
        check(SpinWait.SpinUntil(()=>s.Closed,2000) && s.Status.Text.StartsWith("Target changed"),"endpoint change cancels");
        foreach(var z in new[]{Zone.Right,Zone.Left,Zone.Bottom}){
            var read=Task.Run(()=>{using var a=new SystemControl();return a.Open(z);});
            Console.WriteLine("Read-only "+z+" capability: "+(read.Wait(2400)?read.Result.State.ToString():"timeout"));
        }
    }
}

