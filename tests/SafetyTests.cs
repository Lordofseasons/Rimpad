using System;

static class SafetyTests {
    public static void Run(Action<bool,string> check){
        Freeze.VerifyReportRecovery(check);
        var s=new InputSafety();
        bool Frame(int stamp,ulong down,ulong up,ulong first=0)=>s.Accept(new(s.Generation,stamp,down,up,first));
        check(s.State==Mode.Disabled && !s.Suppress,"disabled by default");
        s.Arm(0);check(!s.Suppress,"press while disabled");
        s.Enable(true);check(s.State==Mode.Idle,"enable requires fresh press");
        Frame(1,1,0,1);s.Arm(2);
        Frame(3,3,0,1);
        check(s.Waiting && s.Started==0 && s.State==Mode.Armed,"pre-existing contacts ignored");
        Frame(4,0,3);Frame(5,3,0,2);
        check(s.Primary==2 && s.State==Mode.ActiveContact,"first descriptor contact selected");
        Frame(6,3,0,1);
        check(s.Primary==2,"no replacement after contact reorder");
        Frame(7,1,2,1);
        check(s.Waiting && s.Completed==1 && s.State==Mode.Armed,"confirmed lift finishes once");
        Frame(8,1,0,1);check(s.Started==1,"no secondary takeover");
        Frame(9,0,1);Frame(10,4,0,4);s.Release(false);
        check(s.Cancelled==1 && !s.Suppress && s.Completed==1,"key-up cancellation");
        Frame(11,0,4);check(s.Completed==1,"late up cannot commit");
        s.Arm(12);Frame(13,1,0,1);s.Release(true);
        check(s.State==Mode.ShortcutBypass && !s.Suppress && s.Cancelled==2,"shortcut cancels active contact");
        s.Arm(14);check(!s.Suppress,"bypass blocks rearm");
        s.Release(false);Frame(15,0,1);
        int old=s.Generation;
        s.Arm(17);s.Accept(new(old,18,1,0,1));
        check(s.Primary==0 && s.Waiting,"stale generation rejected");
        Frame(19,0,1);Frame(17,2,0,2);
        check(s.Primary==0,"same timestamp treated conservatively");
        Frame(20,0,2);Frame(21,1,0,1);
        check(!Frame(22,2,0,2) && !s.Suppress && s.State==Mode.Resetting,"missing lift fails open");
        s.Disable();s.Enable(true);s.Arm(int.MaxValue-1);
        check(Frame(int.MinValue+5,8,0,8) && s.Primary==8,"timestamp rollover");
        s.Reset();check(!s.Suppress && s.Primary==0,"reset immediately releases input");
        s.Disable();s.Enable(false);s.Arm(0);Frame(1,1,0,1);
        check(s.Waiting && s.Primary==0,"unknown contact at restart");
        Frame(2,0,1);
        check(!Frame(3,1,1,1) && !s.Suppress,"contradictory report");
        s.Disable();s.Enable(true);
        for(int i=0;i<100;i++){
            s.Arm(1);Frame(2,1,0,1);Frame(3,0,1);s.Release(false);
        }
        check(s.Completed==101 && s.State==Mode.Idle && !s.Suppress,"100 full contact sessions");
        var q=new FrameQueue();
        for(int i=0;i<FrameQueue.Limit;i++)if(!q.Push(new(1,i,1,0,1)))throw new Exception("premature overflow");
        check(!q.Push(default),"bounded queue overflow signalled");
        for(int i=0;i<FrameQueue.Limit;i++)if(!q.Pop(out var item)||item.Stamp!=i)throw new Exception("ordering");
        check(!q.Pop(out _),"queue order and exhaustion");
        q.Push(default);q.Clear();check(!q.Pop(out _),"reset clears queued frames");
        var keys=new TrialKeys();
        bool Route(int vk,bool down=true)=>keys.Route(s,vk,down,false,false,10);
        Route(91);Route(160);Route(TrialKeys.F23);Frame(11,1,0,1);
        check(s.State==Mode.ActiveContact && !Route(69) && s.State==Mode.ShortcutBypass,"integrated shortcut cancellation");
        Route(69,false);Route(TrialKeys.F23);
        check(!s.Suppress && !keys.Armed,"repeat during bypass");
        Route(TrialKeys.F23,false);Route(160,false);Route(91,false);
        check(!keys.Bypass && s.State==Mode.Idle,"shortcut release returns to idle");
        Frame(13,0,1);Route(91);Route(160);Route(TrialKeys.F23);
        check(s.State==Mode.Armed && keys.Armed && !s.Waiting,"fresh Copilot press after bypass");
        Frame(14,1,0,1);Route(TrialKeys.F23,false);
        check(!s.Suppress && s.State==Mode.Idle && s.Primary==0,"integrated release during touch");
        Route(160,false);Route(91,false);Frame(15,0,1);
        Route(91);Route(160);Route(TrialKeys.F23);
        Frame(12000,1,0,1);Frame(20001,0,1);
        Frame(60000,1,0,1);Frame(62000,0,1);
        check(keys.Armed && s.Suppress && s.State==Mode.Armed,"multiple lifts during long activation");
        Route(TrialKeys.F23,false);
        check(!s.Suppress && s.State==Mode.Idle,"long activation releases normally");
    }
}
