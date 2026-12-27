using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
class Tests {
    [DllImport("hid.dll")] static extern int HidP_InitializeReportForID(int type,byte id,byte[] d,[Out] byte[] r,uint size);
    [DllImport("hid.dll")] static extern int HidP_SetUsageValue(int type,ushort page,ushort link,ushort usage,uint v,byte[] d,[In,Out] byte[] r,uint size);
    [DllImport("hid.dll")] static extern int HidP_SetUsages(int type,ushort page,ushort link,ushort[] list,ref uint count,byte[] d,[In,Out] byte[] r,uint size);
    static void Fixtures(){
        foreach(var e in Win.Devices()){
            var d=Win.Descriptor(e.Handle,out string name);
            if(d==null || name!="VID 093A  PID 3807")continue;
            var pad=new Pad(d,name);
            if(!pad.Details.Contains("30 bytes/report") || !pad.Details.Contains("2904"))continue;
            byte[] Make(bool tip,bool confidence){
                var r=new byte[30];
                Win.Check(HidP_InitializeReportForID(0,1,d,r,30));
                Win.Check(HidP_SetUsageValue(0,13,0,84,2,d,r,30));
                for(ushort i=1;i<=2;i++){
                    Win.Check(HidP_SetUsageValue(0,13,i,81,(uint)(i+3),d,r,30));
                    Win.Check(HidP_SetUsageValue(0,1,i,48,(uint)(1452*i),d,r,30));
                    Win.Check(HidP_SetUsageValue(0,1,i,49,1879,d,r,30));
                    ushort[] list=tip && confidence?new ushort[]{66,71}:new ushort[]{(ushort)(tip?66:71)};
                    uint count=(uint)list.Length;
                    Win.Check(HidP_SetUsages(0,13,i,list,ref count,d,r,30));
                }
                return r;
            }
            pad.Parse(Make(true,true),10);
            Check(pad.State.Multi==1 && pad.State.Current[0]==new Finger(4,.5,1,true) && pad.State.Current[1]==new Finger(5,1,1,true),"synthetic dual touch using local descriptor "+pad.LastError);
            pad.Parse(Make(false,true),20);Check(pad.State.Lifts==2,"synthetic lift");
            for(int j=0;j<80;j++)pad.Parse(Make(true,false),30+j);
            Check(pad.Errors==0 && pad.Filtered==80 && pad.WaitingForLift && pad.State.Current.Count==0,"80 low-confidence reports filtered without a fault");
            pad.Parse(Make(true,true),120);
            Check(pad.WaitingForLift && pad.State.Total==3,"valid down alone does not clear palm rejection");
            pad.Parse(Make(false,true),130);
            Check(!pad.WaitingForLift && pad.State.Lifts==4 && pad.Errors==0,"confirmed clean lift clears palm rejection");
            pad.Parse(new byte[29],140);Check(pad.Errors==1,"wrong report size");
            return;
        }
        Console.WriteLine("SKIP device-specific synthetic fixtures");
    }
    static int passed;
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;Console.WriteLine("PASS "+name);}
    static void Reject(Action a,string name){try{a();}catch(InvalidDataException){Check(true,name);return;}throw new Exception(name);}
    public static int Run(){
        try{
            SafetyTests.Run(Check);GestureTests.Run(Check);
            var keys=new TrialKeys();
            bool Key(int k,bool down=true,bool inject=false,bool conflict=false)=>keys.Input(k,down,inject,conflict);
            const int copilot=TrialKeys.F23;
            Check(!Key(91) && !keys.Armed && !Key(91,false),"plain Win passes");
            Check(!Key(copilot) && !keys.Armed && !Key(copilot,false),"plain F23 passes");
            Key(91);Key(160);
            Check(!keys.Armed && !Key(copilot,true,true) && !keys.Armed,"injected F23 ignored");
            Check(Key(copilot) && keys.Armed,"Copilot chord");
            Check(Key(copilot) && keys.Epoch==1,"repeat filtered");
            Check(keys.Matches(true,true) && !keys.Matches(false,true) && !keys.Matches(true,false),"missing modifier detection");
            Check(Key(copilot,false) && !keys.Armed,"F23 up ends hold");
            Key(160,false);Key(91,false);
            Key(161);Key(92);
            Check(Key(copilot) && keys.Armed,"reverse modifier order");
            Check(!Key(92,false) && !keys.Armed && Key(copilot,false),"modifier first release");
            Key(161,false);
            Key(91);Key(160);Key(copilot);
            Check(!Key(69) && keys.Bypass && !keys.Armed,"unrelated shortcut bypass");
            Check(Key(copilot) && !keys.Armed,"repeat cannot rearm");
            Key(copilot,false);Key(160,false);Key(91,false);
            Key(91);Key(160);Check(!Key(copilot,true,false,true) && !keys.Armed,"conflict");
            Key(copilot,false);Key(160,false);Key(91,false);
            Key(91);Check(!Key(68) && !keys.Armed,"Win+D");Key(91,false);
            Key(91);Check(!Key(69) && !keys.Armed,"Win+E");Key(91,false);
            int token=keys.Epoch;
            for(int i=0;i<100;i++){Key(91);Key(160);Key(copilot);Key(copilot,false);Key(160,false);Key(91,false);}
            Check(!keys.Armed && keys.Epoch==token+100,"100 simulated cycles");
            Check(IntPtr.Size==8 && Marshal.SizeOf<Win.Reg>()==16 && Marshal.SizeOf<Win.Entry>()==16,"x64 ABI");
            var f=new Field(1,1,2,48,48,false,12,-2048,2047,17,15,0,140);
            Check(f.Signed(4095)==-1 && f.Signed(2048)==-2048,"12 bit signed");
            Check(f.Scale(-2048)==0 && f.Scale(2047)==1,"normalization");
            Check(f.Length()==140,"physical conversion");
            Reject(()=>f.Scale(2048),"outside range");
            Reject(()=>(f with{Max=-2048}).Scale(-2048),"zero extent");
            var b=new byte[36];b[0]=2;b[4]=36;b[24]=2;b[28]=2;b[32]=4;b[34]=7;
            Check(Win.Split(b).Select(r=>r[0]).SequenceEqual(new byte[]{4,7}),"multiple reports");
            b[28]=3;Reject(()=>Win.Split(b).ToArray(),"truncation");
            var a=new Frames();var p=new Finger(4,0.2,0.9,true);
            a.Begin(2,1);a.Add(p,1);Check(a.Total==0 && a.Pending,"pending");
            Check(a.Begin(0,2)==1,"hybrid continuation");a.Add(p with{Id=8},2);
            Check(a.Total==1 && a.Multi==1,"complete frame");
            a.Expire(600);Check(a.Current.Count==0 && a.Lifts==0,"no inferred lift");
            a.Begin(2,610);a.Add(p,610);Reject(()=>a.Add(p,610),"duplicate");
            a.Begin(2,620);a.Add(p,620);Check(a.Expire(670) && a.Total==1,"timeout");
            Reject(()=>a.Begin(0,680),"orphan");Reject(()=>a.Begin(33,680),"oversize");
            a.Begin(1,700);Reject(()=>a.Add(p with{X=double.NaN},700),"NaN");
            a.Begin(1,710);a.Add(p with{Tip=false},710);Check(a.Lifts==1,"explicit tip up");
            var app=new Application();var win=new Probe{ShowInTaskbar=false,Opacity=0,ShowActivated=false};
            win.Show();win.UpdateLayout();Check(new WindowInteropHelper(win).Handle!=IntPtr.Zero,"WPF window");
            ProfileTests.Run(Check);win.VerifyStudio(Check);EdgeTests.Run(Check); ActionTests.Run(Check);
            win.Start();Console.WriteLine(win.Evidence);Fixtures();
            Check(win.CheckMap()==10,"WPF pad map and stroke");
            Check(TrialWatch.Fault(500,500)==null,"500 ms boundary");
            Check(TrialWatch.Fault(501,10)=="Window delayed","window stall");
            Check(TrialWatch.Fault(10,501)=="Hook loop delayed","hook stall");
            Check(TrialWatch.Fault(601,550)=="Both loops delayed","combined stall");
            Check(Freeze.Elapsed(123,845)==722,"interrupted hold duration");
            int queued=0;
            var pending=new TrialWatch(_=>queued++);
            pending.Respond(100);
            for(int t=100;t<=700;t++)pending.Request(t);
            Check(queued==1 && pending.Last==100,"blocked window does not self-acknowledge");
            pending.Respond(701);pending.Request(702);
            Check(queued==2 && pending.Last==701,"check resumes after reply");
            var monitor=new TrialWatch(win.PostCheck);
            monitor.Respond(-1);
            var frame=new DispatcherFrame();
            bool background=false,ack=false;
            win.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>background=true));
            win.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
                ack=monitor.Last>=0 && !background;
                frame.Continue=false;
            }));
            var worker=new System.Threading.Thread(()=>monitor.Request(Environment.TickCount64));
            worker.Start();worker.Join();
            Dispatcher.PushFrame(frame);
            Check(ack,"real WPF heartbeat precedes queued input and background refresh");
            var load=new DispatcherFrame();
            var live=new TrialWatch(win.PostCheck);
            long worst=0;int replies=0;
            var pump=new System.Threading.Thread(()=>{
                long begin=Environment.TickCount64,seen=begin;
                live.Respond(begin);
                while(Environment.TickCount64-begin<1000){
                    long now=Environment.TickCount64;
                    live.Request(now);
                    long stamp=live.Last;
                    if(stamp!=seen){replies++;seen=stamp;}
                    worst=Math.Max(worst,now-stamp);
                    System.Threading.Thread.Sleep(5);
                }
                win.PostCheck(()=>load.Continue=false);
            });
            int events=0;
            Action busy=null;
            busy=()=>{
                if(!load.Continue)return;
                events++;
                System.Threading.Thread.Sleep(1);
                win.Dispatcher.BeginInvoke(DispatcherPriority.Input,busy);
            };
            win.Dispatcher.BeginInvoke(DispatcherPriority.Input,busy);
            pump.Start();Dispatcher.PushFrame(load);pump.Join();
            Check(worst<=500 && replies>3 && events>0,$"simulated WPF input backlog: {events} jobs, {replies} replies, peak {worst} ms");
            win.Stop();win.Close();
            foreach(uint key in new uint[]{122,121,120})Console.WriteLine("Ctrl+Alt+F"+(key-111)+" registration and release: "+Freeze.CheckShortcut(key));
            Console.WriteLine($"{passed} checks passed");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}





