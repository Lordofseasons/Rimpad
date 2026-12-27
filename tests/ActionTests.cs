using System;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
static class ActionTests {
    sealed class Fake:IAction {
        public int Count;
        public ActionResult Open(Zone z)=>throw new Exception();
        public ActionResult Apply(int v,Func<bool> f)=>throw new Exception();
        public ActionResult Execute(Command c,Func<bool> valid){
            if(!valid())return new(Outcome.Changed);
            Interlocked.Increment(ref Count);return new(Outcome.Success);
        }
        public void Dispose(){}
    }
    public static void Run(Action<bool,string> check){
        var native=System.Runtime.InteropServices.NativeLibrary.Load(System.IO.Path.Combine(AppContext.BaseDirectory,"RimpadNative.dll"));
        try{check(System.Runtime.InteropServices.NativeLibrary.TryGetExport(native,"ToggleControl",out _),"native toggle available");}
        finally{System.Runtime.InteropServices.NativeLibrary.Free(native);}
        var hud=new Indicator();
        hud.Refresh(1,(50,80),new("Mute",-1,4),10);
        check(hud.IsVisible && hud.PopupWidth==292 && hud.PopupHeight==48 && !hud.IsActive,"top row nonactivating");
        var drawing=new Feedback("Drawing",-1,-1,new[]{new Pt(.31,.46),new Pt(.6,.55)});
        hud.Refresh(1,(50,80),drawing,100);
        hud.Refresh(1,(50,80),drawing,2000);
        check(hud.IsVisible,"drawing remains visible");
        hud.Refresh(0,(50,80),new("Task View"),2100);
        hud.Refresh(0,(50,80),null,2101);
        check(!hud.IsVisible,"cancel overlay");hud.Close();
        var expected=new[]{Command.Notes,Command.Screenshot,Command.Desktop,Command.Playback,Command.Mute};
        for(int i=0;i<5;i++){
            var e=new PadEngine(new());var p=new Pt(.1+i*.2,.06);
            e.Begin(p,0);
            check(new Commit(e.View,1.55,()=>false).Resolve()==Command.None,"no action before lift "+i);
            e.Move(p,10,true);
            check(new Commit(e.View,1.55,()=>false).Resolve()==expected[i],"button "+expected[i]);
        }
        check(new Commit(new(Zone.Top,"",-1,null,true),1,()=>true).Resolve()==Command.None,"outside cancels");
        var rnd=new Random(33554);
        double J()=>.006*(rnd.NextDouble()-.5);
        int[,] matrix=new int[3,3];
        void Score(int row,Pt[] path){
            var cmd=new Commit(new(Zone.Middle,"",-1,path,true),1.55,()=>true).Resolve();
            matrix[row,cmd==Command.TaskView?0:cmd==Command.Screenshot?1:2]++;
        }
        for(int n=0;n<20;n++){
            double angle=2*Math.PI*rnd.NextDouble(),radius=.12+.08*rnd.NextDouble();
            var circle=Enumerable.Range(0,73).Select(i=>{
                double a=angle+i*Math.PI/36;
                return new Pt(.49+radius*Math.Cos(a)+J(),.5+1.5*radius*Math.Sin(a)+J());
            }).ToArray();
            Score(0,circle);Score(2,circle.Reverse().ToArray());Score(2,circle.Take(39).ToArray());
            var b=new Pt(.36+rnd.NextDouble()*.06,.7+rnd.NextDouble()*.1);
            var tick=Enumerable.Range(0,41).Select(i=>{
                double t=i<=14?i/14d:(i-14)/26d;
                Pt p=i<=14?new(.21,.49):b,q=i<=14?b:new(.77,.19);
                return new Pt(p.X+t*(q.X-p.X)+J(),p.Y+t*(q.Y-p.Y)+J());
            }).ToArray();
            Score(1,tick);Score(2,tick.Reverse().ToArray());
            Score(2,new[]{b,new Pt(.7,.23)});
            Score(2,Enumerable.Range(0,18).Select(i=>new Pt(.2+.6*rnd.NextDouble(),.2+.6*rnd.NextDouble())).ToArray());
        }
        for(int n=0;n<3;n++)Console.WriteLine($"Synthetic row {n} [circle, tick, rejected] {matrix[n,0]} {matrix[n,1]} {matrix[n,2]}");
        check(matrix[0,0]>=18 && matrix[1,1]>=18 && matrix[2,2]>95,"synthetic holdout");
        Pt[] z={new(.26,.2),new(.75,.2),new(.25,.79),new(.76,.79)};
        check(new Commit(new(Zone.Middle,"",-1,z,true),1.55,()=>true).Resolve()==Command.None,"Z inert");
        var calls=new List<Shortcut.Key[]>();
        uint Send(Shortcut.Key[] keys){calls.Add(keys);return (uint)keys.Length;}
        Shortcut.Run(Command.Desktop,()=>true,()=>false,Send,()=>{});
        check(calls.Count==0,"modifier down blocks injection");
        bool allowed=true;
        Shortcut.Run(Command.TaskView,()=>allowed,()=>true,Send,()=>allowed=false);
        check(calls.Count==0,"cancel during release settling");
        foreach(var cmd in new[]{Command.Desktop,Command.TaskView}){
            calls.Clear();Shortcut.Run(cmd,()=>true,()=>true,Send,()=>{});
            var seq=calls.Single();
            check(seq.Select(k=>(int)k.vk).SequenceEqual(new[]{91,cmd==Command.Desktop?68:9,cmd==Command.Desktop?68:9,91})
                && seq.All(k=>k.tag==0x52494D50) && seq.Select(k=>k.flags).SequenceEqual(new uint[]{1,0,2,3}),"tagged balanced "+cmd);
        }
        for(uint n=0;n<4;n++){
            calls.Clear();
            var r=Shortcut.Run(Command.Desktop,()=>true,()=>true,k=>{calls.Add(k);return n;},()=>{});
            check(n==0?r.State==Outcome.Failed && calls.Count==1:r.State==Outcome.IncompleteShortcut && calls.Count==2 && calls[1].Length==(n==2?2:1) && calls[1].All(k=>(k.flags&2)!=0),"partial send "+n);
        }
        var fake=new Fake();var loop=new ControlLoop(()=>fake);loop.Start();
        int released=0,version=1;
        Stroke Create()=>new Stroke(Zone.Top,()=>Volatile.Read(ref version)==1){
            Selection=new Commit(new(Zone.Top,"",2,null,true),1.55,()=>Volatile.Read(ref released)==1)};
        var s=Create();loop.Submit(s,0,true);
        check(SpinWait.SpinUntil(()=>s.Status.Text.StartsWith("Release"),1500) && fake.Count==0,"wait for Right Ctrl release");
        Interlocked.Exchange(ref version,2);
        check(SpinWait.SpinUntil(()=>s.Closed,1500) && fake.Count==0,"superseded action cancelled");
        version=1;s=Create();loop.Submit(s,0,true);loop.Submit(s,0,true);
        Interlocked.Exchange(ref released,1);
        check(SpinWait.SpinUntil(()=>s.Closed,1500) && fake.Count==1,"one action per lift");
        {
            const int mod=Profile.RightCtrl;
            released=0;int before=fake.Count;
            var held=new Stroke(Zone.Top,()=>true){
                Selection=new Commit(new(Zone.Top,"",0,null,true),1.55,()=>Volatile.Read(ref released)==1,null,new Profile())};
            loop.Submit(held,0,true);
            check(SpinWait.SpinUntil(()=>held.Status.Text.StartsWith("Release"),1500) && fake.Count==before,"defer Notes while modifier held "+mod);
            Interlocked.Exchange(ref released,1);
            check(SpinWait.SpinUntil(()=>held.Closed,1500) && fake.Count==before+1,"dispatch once on release "+mod);
        }
        {
            var keys=new TrialKeys();
            var safety=new InputSafety();safety.Enable(true);
            void Key(int vk,bool down){
                if(keys.InterruptsSelection(vk,down))Interlocked.Increment(ref version);
                keys.Route(safety,vk,down,false,false,1);
                Volatile.Write(ref released,keys.Released?1:0);
            }
            Key(91,true);Key(160,true);Key(134,true);
            version=1;int prior=fake.Count;
            s=Create();loop.Submit(s,0,true);Key(134,false);
            check(SpinWait.SpinUntil(()=>s.Status.Text.StartsWith("Release"),1500) && fake.Count==prior,"shortcut waits for remaining modifiers");
            Key(160,false);Key(91,false);
            check(SpinWait.SpinUntil(()=>s.Closed,1500) && fake.Count==prior+1,"one shortcut after dedicated key release");
            Key(Profile.RightCtrl,true);
            version=1;
            int count=fake.Count;
            s=Create();loop.Submit(s,0,true);
            for(int i=0;i<20;i++)Key(Profile.RightCtrl,true);
            check(version==1 && keys.Armed && fake.Count==count,"repeating Right Ctrl preserves pending Desktop");
            Key(Profile.RightCtrl,false);
            check(SpinWait.SpinUntil(()=>s.Closed,1500) && fake.Count==count+1,"Desktop once after release");
            Key(Profile.RightCtrl,true);
            version=1;s=Create();loop.Submit(s,0,true);
            Key(69,true);
            check(SpinWait.SpinUntil(()=>s.Closed,1500) && fake.Count==count+1 && keys.Bypass,"real shortcut cancels pending Desktop");
        }
    }
}
