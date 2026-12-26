using System;
using System.Threading;

enum Mode { Disabled, Idle, Armed, ActiveContact, ShortcutBypass, Resetting }

// Raw Input revokes access immediately. Only the hook thread resets gesture state.
sealed class ReportGuard {
    int published,applied,confirmed;
    public int Stream=>Volatile.Read(ref published);
    public bool Waiting=>Volatile.Read(ref confirmed)!=Stream;
    public void Reject()=>Interlocked.Increment(ref published);
    public bool Valid(int stream)=>stream==Stream && !Waiting;
    public bool ResetNeeded(){
        int current=Stream;
        if(applied==current)return false;
        applied=current;return true;
    }
    public bool ConsumeRecovery(ContactEvent frame){
        if(frame.Stream!=applied || frame.Stream!=Stream)return true;
        if(!Waiting)return false;
        // A complete, explicit all-up frame restores idle only. Never synthesize a lift.
        if(frame.Down==0 && frame.Up!=0)Volatile.Write(ref confirmed,applied);
        return true;
    }
}

// One producer (raw input dispatcher), one consumer (hook thread).
record Finger(int Id,double X,double Y,bool Tip);
readonly record struct ContactEvent(int Generation, int Stamp, ulong Down, ulong Up, ulong First,Finger[] Contacts=null,int Stream=0){
    public static bool From(int generation,int stamp,System.Collections.Generic.List<Finger> contacts,out ContactEvent item){
        item=default;
        if(contacts.Count is 0 or >32)return false;
        ulong down=0,up=0,first=0;
        foreach(var p in contacts){
            if((uint)p.Id>=64 || !new Pt(p.X,p.Y).Valid)return false;
            ulong bit=1UL<<p.Id;
            if(((down|up)&bit)!=0)return false;
            if(p.Tip){down|=bit;if(first==0)first=bit;}
            else up|=bit;
        }
        item=new(generation,stamp,down,up,first,contacts.ToArray());return true;
    }
}
sealed class FrameQueue {
    public const int Limit=128;
    readonly ContactEvent[] data=new ContactEvent[Limit];
    int write,read;
    public bool Push(ContactEvent item){
        if(unchecked(write-Volatile.Read(ref read))>=Limit)return false;
        data[write&(Limit-1)]=item;
        Volatile.Write(ref write,unchecked(write+1));
        return true;
    }
    public bool Pop(out ContactEvent item){
        if(Volatile.Read(ref write)==read){item=default;return false;}
        item=data[read&(Limit-1)];
        data[read&(Limit-1)]=default;
        Volatile.Write(ref read,unchecked(read+1));
        return true;
    }
    public void Clear()=>Volatile.Write(ref read,Volatile.Read(ref write));
}

// Only the hook thread mutates the session. Never infer an up from elapsed time.
sealed class InputSafety {
    public volatile Mode State=Mode.Disabled;
    public int Started,Completed,Cancelled,Ignored;
    public ulong Primary {get;private set;}
    public bool Waiting {get;private set;}
    int generation,pressTime;
    ulong previous;
    public int Generation=>Volatile.Read(ref generation);
    public bool Suppress=>State==Mode.Armed || State==Mode.ActiveContact;
    public void Enable(bool clear){
        if(State!=Mode.Disabled)return;
        Waiting=!clear;
        State=Mode.Idle;
    }
    public void Arm(int stamp){
        if(State!=Mode.Idle)return;
        pressTime=stamp;
        Waiting|=previous!=0;
        Interlocked.Increment(ref generation);
        State=Mode.Armed;
    }
    public void Release(bool bypass){
        if(State==Mode.Disabled || State==Mode.Resetting)return;
        Cancel();
        State=bypass?Mode.ShortcutBypass:Mode.Idle;
    }
    void Cancel(){
        if(Primary!=0)Cancelled++;
        Primary=0;Waiting|=previous!=0;
        Interlocked.Increment(ref generation);
    }
    public void Reset(){
        State=Mode.Resetting;
        Cancel();previous=0;Waiting=true;
    }
    public void Disable(){Reset();State=Mode.Disabled;}
    public bool Accept(ContactEvent f){
        if(State==Mode.Resetting || State==Mode.Disabled)return false;
        if((f.Down&f.Up)!=0 || (previous & ~(f.Down|f.Up))!=0 ||
           (f.Down!=0 && (f.First==0 || (f.Down&f.First)==0 || (f.First&(f.First-1))!=0))){
            Reset();return false;
        }
        previous=f.Down;
        if(!Suppress || f.Generation!=Generation || unchecked(f.Stamp-pressTime)<=0){
            if(Primary!=0){Reset();return false;}
            Waiting=f.Down!=0;
            if(Suppress && Waiting)Ignored++;
            return true;
        }
        if(Waiting){
            if(f.Down==0)Waiting=false;
            else Ignored++;
            return true;
        }
        if(Primary==0){
            if(f.Down!=0){Primary=f.First;Started++;State=Mode.ActiveContact;}
        }else if((f.Up&Primary)!=0){
            Primary=0;Completed++;Waiting=f.Down!=0;
            State=Mode.Armed;
        }
        return true;
    }
}
