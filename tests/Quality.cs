using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using System.Globalization;

partial class Probe {
    public static int QualityRun(bool realtime){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var window=new Probe{ShowActivated=false,ShowInTaskbar=false,Opacity=0};
        window.Show();window.Start();window.Hide();
        using var proc=Process.GetCurrentProcess();
        Console.WriteLine($"OS {Environment.OSVersion.Version} runtime {Environment.Version} processors {Environment.ProcessorCount} connected {window.running} pads {window.pads.Count}");
        if(!window.running || window.pads.Count!=1)return 2;
        Pump(5000);
        proc.Refresh();var initial=proc.TotalProcessorTime;var sw=Stopwatch.StartNew();
        Pump(60050);
        proc.Refresh();double cpu=(proc.TotalProcessorTime-initial).TotalSeconds;
        double elapsed=sw.Elapsed.TotalSeconds,load=100*cpu/elapsed/Environment.ProcessorCount;
        Console.WriteLine($"Idle seconds={elapsed:F3} CPU_seconds={cpu:F4} machine_percent={load:F4} target_under_1={load<1}");
        window.Stop();
        var hud=new Indicator(false);
        var panel=(FrameworkElement)hud.Content;
        var engine=new PadEngine(new Calibration());
        var queue=new FrameQueue();
        var state=new InputSafety();state.Enable(true);
        var keys=new TrialKeys();
        int total=0,cycles=0,recognized=0;
        void Cycle(int index){
            int stamp=index*1000;
            void Key(int k,bool down)=>keys.Route(state,k,down,false,false,stamp);
            Key(91,true);Key(160,true);Key(TrialKeys.F23,true);
            if(!state.Suppress)throw new Exception("Arm failed");
            int kind=index%6;
            for(int j=0;j<=60;j++){
                double u=j/60d;
                Pt pt=kind switch{
                    0=>new(.97,.78-u*.56),1=>new(.03,.3+.5*u),2=>new(.2+.55*u,.96),
                    3=>new(.1+.8*u,.04),4=>new(.5+.17*Math.Sin(u*2*Math.PI),.5-.26*Math.Cos(u*2*Math.PI)),
                    _=>u<.33?new(.21+.18*u/.33,.5+.25*u/.33):new(.39+.34*(u-.33)/.67,.75-.54*(u-.33)/.67)};
                if(!ContactEvent.From(state.Generation,stamp+1+j*10,new(){new Finger(0,pt.X,pt.Y,j<60)},out var frame) ||
                    !queue.Push(frame) || !queue.Pop(out var f))throw new Exception("Queue fault");
                var prior=state.Primary;
                if(!state.Accept(f))throw new Exception("Contact failure");
                engine.Consume(state,prior,f);total++;
            }
            if(!engine.View.Finished || state.Primary!=0)throw new Exception("Missing lift");
            if(kind>=4){
                var match=Shapes.Identify(engine.View.Path,1.55);
                if(match.Name!=(kind==4?"Circle":"Tick"))throw new Exception("Unexpected recognition");
                recognized++;
            }
            Key(TrialKeys.F23,false);Key(160,false);Key(91,false);
            if(state.Suppress || state.State!=Mode.Idle || keys.Armed)throw new Exception("Release failed");
            cycles++;
        }
        void Layout(Feedback v){
            hud.Present(v);var area=new Size(hud.Width,hud.Height);
            panel.Measure(area);panel.Arrange(new Rect(area));panel.UpdateLayout();
        }
        long baseline=0,peakGrowth=0;
        void Sample(int minute){
            long live=GC.GetTotalMemory(true);
            proc.Refresh();
            if(minute==5)baseline=proc.PrivateMemorySize64;
            if(minute>=5)peakGrowth=Math.Max(peakGrowth,proc.PrivateMemorySize64-baseline);
            Console.WriteLine($"minute={minute} cycles={cycles} frames={total} matches={recognized} managed_bytes={live} private_bytes={proc.PrivateMemorySize64} handles={proc.HandleCount}");
        }
        Console.WriteLine(realtime?"Real-time synthetic run":"Accelerated synthetic replay");
        var clock=Stopwatch.StartNew();
        for(int minute=0;minute<=60;minute++){
            if(minute>0)for(int j=0;j<60;j++){
                Cycle(cycles);
                Layout(((cycles-1)%6) switch {
                    0=>new Feedback("Volume",72),1=>new Feedback("Brightness",42),
                    2=>new Feedback("Forward 15 s"),3=>new Feedback("Mute",-1,4),
                    _=>new Feedback("Drawing",-1,-1,engine.View.Path)});
                if(realtime)Pump(Math.Max(1,(int)(cycles*1000-clock.ElapsedMilliseconds)));
            }
            if(minute%5==0){Pump(20);Sample(minute);}
        }
        Console.WriteLine($"Replay elapsed_seconds={clock.Elapsed.TotalSeconds:F2} completed={state.Completed}");
        var times=new List<double>();
        var frameLoop=new DispatcherFrame();
        var tick=new DispatcherTimer(DispatcherPriority.Render){Interval=window.timer.Interval};
        long sent=0;
        var post=new DispatcherTimer(DispatcherPriority.Input);
        int token=0;
        post.Tick+=(_,_)=>{
            post.Stop();sent=Stopwatch.GetTimestamp();
            engine.Begin(new Pt((token%5+.5)/5,.06),10);
        };
        tick.Tick+=(_,_)=>{
            if(sent==0)return;
            var v=engine.View;Layout(new Feedback(v.Text,-1,v.Button));
            times.Add(Stopwatch.GetElapsedTime(sent).TotalMilliseconds);
            sent=0;token++;engine.Cancel();
            if(token==240){frameLoop.Continue=false;return;}
            post.Interval=TimeSpan.FromMilliseconds(1+token*17%40);post.Start();
        };
        post.Interval=TimeSpan.FromMilliseconds(5);post.Start();tick.Start();
        Dispatcher.PushFrame(frameLoop);tick.Stop();post.Stop();
        times.Sort();double p95=times[227];
        Console.WriteLine($"Synthetic UI samples={times.Count} p50_ms={times[119]:F2} p95_ms={p95:F2} max_ms={times[^1]:F2}");
        hud.Close();window.Close();app.Shutdown();
        Console.WriteLine($"Peak private growth from minute 5 in bytes={peakGrowth}");
        return peakGrowth<64L*1024*1024 && elapsed>=60 && load<1 && state.Completed==3600 && p95<=50?0:3;
    }
    static void Pump(int ms){
        var frame=new DispatcherFrame();
        var t=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(ms)};
        t.Tick+=(_,_)=>{t.Stop();frame.Continue=false;};t.Start();Dispatcher.PushFrame(frame);
    }
}