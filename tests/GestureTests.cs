using System;
using System.Linq;
using System.Collections.Generic;
static class GestureTests {
    public static void Run(Action<bool,string> check){
        var c=new Calibration(1.5);
        check(c.At(new(0,0))==Zone.Top && c.At(new(1,.119))==Zone.Top,"top wins both corners");
        check(c.At(new(0,1))==Zone.Left && c.At(new(1,1))==Zone.Right,"side wins bottom corner");
        check(c.At(new(.12,.12))==Zone.Middle && c.At(new(.88,.88))==Zone.Middle,"strict edge boundaries");
        check(c.At(new(.12,.881))==Zone.Bottom,"bottom edge");
        check(new Calibration(1.5,.2).At(new(.19,.25))==Zone.Left,"edge calibration");
        bool bad=false;
        try{new PadEngine(new(double.NaN));}catch(ArgumentOutOfRangeException){bad=true;}
        check(bad,"invalid calibration rejected");
        var e=new PadEngine(c);
        e.Begin(new(.98,.6),0);
        check(e.Level(.605)==50 && e.Level(.16)==100 && e.Level(1)>4,"dead zone and upward mapping");
        e.Move(new(.01,.4),1);
        check(e.View.Area==Zone.Right,"zone pinned across pad");
        e.Cancel();check(e.View==Preview.Cancelled && !e.Active,"cancel clears preview");
        e.Begin(new(.02,.2),0,20);check(e.Level(.9)==0,"brightness lower clamp");
        e.Begin(new(.1,.05),0);e.Move(new(.205,.06),1);
        check(e.View.Button==0,"button hysteresis");
        e.Move(new(.22,.04),2);check(e.View.Button==1,"button switch");
        e.Move(new(.2,.12),3,true);check(e.View.Button<0,"outside top cancels");
        e.Begin(new(1,0),0);e.Move(new(1,0),2,true);
        check(e.View.Button==4 && e.View.Finished,"tap and right boundary");
        e.Begin(new(.4,.4),0);e.Move(new(.2,.2),8001,true);
        check(e.View==Preview.Cancelled,"individual shape recording remains bounded");
        foreach(var p in new[]{new Pt(.05,.5),new Pt(.95,.5),new Pt(.5,.96),new Pt(.1,.04)}){
            e.Begin(p,0);e.Move(p,8001);
            check(e.Active,"continued hold after eight seconds "+e.View.Area);
            e.Move(p,60000,true);
            check(e.View.Finished,"confirmed lift after one minute "+e.View.Area);
        }
        var off=new PadEngine(c with{Disabled=1});
        off.Begin(new(0,0),0);off.Move(new(0,.5),20,true);
        check(off.View.Text=="Zone disabled","disabled zone inert");
        var seek=new SeekDistance();
        check(seek.Add(.19)==2 && Math.Abs(seek.Remainder-.03)<1e-8,"seek retains remainder");
        check(seek.Add(0)==0 && seek.Add(-.11)==-1 && seek.Add(.08)==1,"seek direction and exact threshold");
        e.Begin(new(.3,.95),0);e.Move(new(.54,.95),20,true);
        check(e.View.Text.Contains("+15"),"seek steps");
        Pt[] circle=Enumerable.Range(0,80).Select(i=>new Pt(.49+.16*Math.Cos(i*2*Math.PI/79),.5+.24*Math.Sin(i*2*Math.PI/79))).ToArray();
        var norm=Shapes.Normalize(circle,1.5);
        check(norm.Length==64 && Math.Abs(norm.Average(p=>p.X))<1e-8 && Math.Abs(norm.Average(p=>p.Y))<1e-8,"64 points centered");
        check(Shapes.Identify(circle,1.5).Name=="Circle","clockwise shifted start");
        check(!Shapes.Identify(circle.Reverse().ToArray(),1.5).Known,"counterclockwise rejected");
        check(!Shapes.Identify(circle.Take(51).ToArray(),1.5).Known,"incomplete circle rejected");
        Pt[] tick={new(.21,.5),new(.4,.77),new(.72,.21)};
        check(Shapes.Identify(tick,1.5).Name=="Tick","tick match");
        check(!Shapes.Identify(tick.Reverse().ToArray(),1.5).Known,"reversed tick");
        Pt[] z={new(.26,.2),new(.75,.2),new(.25,.79),new(.76,.79)};
        check(Shapes.Identify(z,1.5).Name=="Z","Z identified");
        check(PadEngine.Describe(new(Zone.Middle,"",-1,z,true),1.5).Contains("disabled"),"Z disabled by default");
        check(!Shapes.Accept(.1,.12) && !Shapes.Accept(.201,.5) && Shapes.Accept(.20,.23),"ambiguity and threshold");
        check(!Shapes.Identify(new Pt[]{new(.1,.1),new(.101,.101)},1).Known,"tiny tap");
        check(!Shapes.Identify(Enumerable.Repeat(new Pt(.3,.4),50).ToArray(),1).Known,"duplicates");
        check(!Shapes.Identify(new Pt[]{new(.1,.1),new(double.NaN,.2)},1).Known,"invalid coordinates");
        var random=new Random(91);int falsePos=0;
        for(int i=0;i<100;i++){
            var p=i<50?new Pt[]{new(.3,.3),new(random.NextDouble(),random.NextDouble())}:
                Enumerable.Range(0,14).Select(_=>new Pt(.2+.6*random.NextDouble(),.2+.6*random.NextDouble())).ToArray();
            if(Shapes.Identify(p,1.5).Known)falsePos++;
        }
        check(falsePos<5,$"synthetic negatives: {falsePos}/100 accepted");
        var sample=new PadReplay(c);
        sample.Feed(new(){new(0,.9,.03,true)},1);
        check(sample.Summary.Contains("Incomplete"),"partial replay ignored");
        sample.Feed(new(){new(0,.9,.03,false)},2);
        check(sample.Summary.Contains("Mute"),"button replay");
        sample.Feed(new(){new(0,.1,.1,true),new(0,.2,.1,true)},3);
        check(sample.Summary.Contains("invalid"),"duplicate contact replay abort");
        sample=new PadReplay(c);
        sample.Feed(new(){new(0,double.NaN,.1,true)},1);
        check(sample.Summary.Contains("invalid"),"nonfinite replay abort");
        string Replay(bool cancel){
            var s=new InputSafety();s.Enable(true);s.Arm(10);
            var engine=new PadEngine(c);
            int stamp=10;
            foreach(var p in tick.Append(tick[^1])){
                bool up=++stamp==14;
                if(cancel && up){s.Release(false);engine.Cancel();}
                var f=new ContactEvent(s.Generation,stamp,up?0UL:1UL,up?1UL:0UL,up?0UL:1UL,new[]{new Finger(0,p.X,p.Y,!up)});
                var before=s.Primary;
                if(!s.Accept(f))throw new Exception("Replay failed");
                engine.Consume(s,before,f);
            }
            return PadEngine.Describe(engine.View,1.5);
        }
        check(Replay(false).StartsWith("Tick") && Replay(false)==Replay(false),"deterministic contact replay");
        check(Replay(true)==Preview.Cancelled.Text,"release cancels replay");
    }
}

