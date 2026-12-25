using System.Collections.Generic;

// Replay has no keyboard stream. Treat the recording as one continuous hold.
sealed class PadReplay {
    readonly InputSafety safety=new();
    readonly PadEngine engine;
    readonly double aspect;
    readonly Queue<string> recent=new();
    bool started,fault;
    public PadReplay(Calibration cfg){engine=new(cfg);aspect=cfg.Aspect;}
    public void Abort(){fault=true;safety.Disable();engine.Cancel();}
    public void Feed(List<Finger> points,int stamp){
        if(fault)return;
        if(!started){safety.Enable(true);safety.Arm(unchecked(stamp-1));started=true;}
        ulong before=safety.Primary;
        if(!ContactEvent.From(safety.Generation,stamp,points,out var f) || !safety.Accept(f)){Abort();return;}
        engine.Consume(safety,before,f);
        if(before!=0 && safety.Primary==0){
            if(recent.Count==6)recent.Dequeue();
            recent.Enqueue(PadEngine.Describe(engine.View,aspect));
        }
    }
    public string Summary=>string.Join("\n",recent)+(fault?"\nStopped at invalid frame":engine.Active?"\nIncomplete stroke ignored":recent.Count==0?"No completed contacts":"");
}
