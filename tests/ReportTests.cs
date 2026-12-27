using System;
sealed partial class Freeze {
    internal static void VerifyReportRecovery(Action<bool,string> check){
        // Use the real queue and gesture engine without installing hooks or executing actions.
        var f=new Freeze(122,_=>{},true,new Calibration());
        var s=f.safety;
        s.Enable(true);
        int t=10;
        void Key(int key,bool down=true){
            f.keys.Route(s,key,down,false,false,++t);
            f.epoch=f.keys.Armed?f.keys.Epoch:0;
        }
        void Touch(bool down)=>f.Frame(new(){new Finger(0,.5,.5,down)},++t);
        Key(91);Key(160);Key(TrialKeys.F23);Touch(true);f.Drain();
        check(s.Suppress && f.engine.Active,"active stroke before rejected contact");
        int prior=f.reports.Stream;
        Touch(false); // still queued; must not complete even if drained later
        for(int i=0;i<80;i++)f.RejectReport();
        check(f.Activation==0 && f.Recovering && !f.reports.Valid(prior),"filter immediately revokes pending actions");
        f.ResetInvalidGesture();f.Drain();
        check(!s.Suppress && !f.engine.Active && s.Cancelled==1 && s.Completed==0 && f.Recovering,"old queued lift discarded, pointer released");
        Touch(true);f.Drain();
        check(f.Recovering && !s.Suppress,"down does not restore interception");
        Touch(false);f.Drain();
        check(!f.Recovering && !f.Stopping && !f.reports.Valid(prior),"clean lift restores idle without stale work");
        Key(TrialKeys.F23);
        check(!f.keys.Armed && !s.Suppress,"repeat during rejected hold cannot rearm");
        Key(TrialKeys.F23,false);Key(160,false);Key(91,false);
        Key(91);Key(160);Key(TrialKeys.F23);Touch(true);f.Drain();
        check(f.keys.Armed && f.engine.Active && s.Started==2,"new press after palm rejection works");
        f.RejectReport();f.ResetInvalidGesture();Touch(false);f.RejectReport();f.Drain();
        check(f.Recovering && !s.Suppress,"second rejection invalidates first recovery lift");
        f.Stop("Emergency stop");Touch(false);f.Drain();
        check(f.Stopping && f.Recovering && !s.Suppress,"recovery cannot override emergency stop");
        var g=new Freeze(122,_=>{},true,new Calibration());
        g.safety.Enable(true);g.RejectReport();g.ResetInvalidGesture();
        g.Frame(new(){new Finger(2,.4,.5,true),new Finger(1,.6,.3,false)},5);g.Drain();
        check(g.Recovering && !g.safety.Suppress,"partial lift cannot clear recovery");
        g.Frame(new(){new Finger(2,.5,.5,false)},6);g.Drain();
        check(!g.Recovering && g.safety.State==Mode.Idle,"idle filter recovers without explicit Enable");
    }
}