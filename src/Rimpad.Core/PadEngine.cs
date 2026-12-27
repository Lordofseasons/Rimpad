using System;
using System.Collections.Generic;
using System.Linq;

enum Zone { Top, Left, Right, Bottom, Middle }
record Calibration(double Aspect=1.55,double Edge=.12,double Dead=.008,double Hysteresis=.01,int Disabled=0,double Gain=1,int Step=5){
    public void Validate(){
        if(!(Aspect>=.75 && Aspect<=3 && Edge>=.08 && Edge<=.2 && Dead>=0 && Dead<=.04 && Hysteresis>=0 && Hysteresis<=.04) || Disabled<0 || Disabled>31 || !(Gain>=.5 && Gain<=2) || Step is <1 or >60)
            throw new ArgumentOutOfRangeException("Invalid pad calibration");
    }
    public Zone At(Pt p){
        if(!p.Valid)throw new ArgumentOutOfRangeException(nameof(p));
        return p.Y<Edge?Zone.Top:p.X<Edge?Zone.Left:p.X>1-Edge?Zone.Right:p.Y>1-Edge?Zone.Bottom:Zone.Middle;
    }
}
sealed class SeekDistance {
    public double Remainder {get;private set;}
    public int Add(double dx){
        if(!double.IsFinite(dx)||Math.Abs(dx)>1)throw new ArgumentOutOfRangeException(nameof(dx));
        Remainder+=dx;
        int steps=Math.Sign(Remainder)*(int)Math.Floor((Math.Abs(Remainder)+1e-12)/.08);
        Remainder-=steps*.08;
        return steps;
    }
}
record Preview(Zone? Area,string Text,int Button=-1,Pt[] Path=null,bool Finished=false){
    public static readonly Preview Ready=new(null,"Hold Right Ctrl, then touch any zone");
    public static readonly Preview Cancelled=new(null,"Cancelled • no action");
}
sealed class PadEngine {
    public static readonly string[] Buttons={"Notes","Screenshot","Desktop","Play / pause","Mute"};
    readonly Calibration c;
    readonly List<Pt> path=new();
    SeekDistance seek;
    Pt start,last;
    int startTime,button,seekSeconds,paintTime;
    double baseline;
    bool active,invalid,disabled;
    Zone zone;
    volatile Preview view=Preview.Ready;
    public Preview View=>view;
    public PadEngine(Calibration settings){settings.Validate();c=settings;}
    public bool Active=>active;
    public int Offset {get;private set;}
    public bool Live=>!disabled && zone is Zone.Left or Zone.Right or Zone.Bottom;
    public void Begin(Pt p,int stamp,double initial=50){
        if(active)Cancel();
        if(!p.Valid || !(initial>=0 && initial<=100)){view=Preview.Cancelled;return;}
        Offset=0;active=true;invalid=false;zone=c.At(p);disabled=(c.Disabled&(1<<(int)zone))!=0;
        start=last=p;startTime=paintTime=stamp;baseline=initial;
        seek=new();seekSeconds=0;button=Index(p.X);path.Clear();
        Move(p,stamp);
    }
    static int Index(double x)=>Math.Min(4,(int)(x*5));
    public double Level(double y){
        double delta=start.Y-y;
        if(Math.Abs(delta)<c.Dead)delta=0;
        return Math.Clamp(baseline+100*c.Gain*delta/(1-c.Edge),0,100);
    }
    public void Move(Pt p,int stamp,bool lift=false){
        if(!active)return;
        int elapsed=unchecked(stamp-startTime);
        // Bound individual shape recordings only. A long hold never pauses activation.
        if(!p.Valid || elapsed<0 || (zone==Zone.Middle && elapsed>8000)){Cancel();return;}
        if(lift)active=false;
        if(disabled){view=new(zone,"Zone disabled");return;}
        switch(zone){
            case Zone.Top:
                if(p.X<button*.2-c.Hysteresis || p.X>=(button+1)*.2+c.Hysteresis)button=Index(p.X);
                view=p.Y>=c.Edge?new(zone,lift?"Cancelled • outside strip":"Outside strip", -1,null,lift)
                    :new(zone,(lift?"Selected • ":"Button • ")+Buttons[button],button,null,lift);
                break;
            case Zone.Left:
            case Zone.Right:
                Offset=Math.Abs(start.Y-p.Y)<c.Dead?0:(int)Math.Round(100*c.Gain*(start.Y-p.Y)/(1-c.Edge));
                view=new(zone,(zone==Zone.Left?"Brightness":"Volume")+$"   {Level(p.Y):0}%   •   preview from {baseline:0}%",-1,null,lift);
                break;
            case Zone.Bottom:
                if(Math.Abs(p.X-last.X)>=c.Dead || lift){
                    seekSeconds+=seek.Add(p.X-last.X)*c.Step;
                    last=p;
                }
                Offset=seekSeconds;
                view=new(zone,$"Seek   {seekSeconds:+0;-0;0} s   •   preview",-1,null,lift);
                break;
            default:
                if(path.Count==0 || p!=path[^1]){
                    if(path.Count==Shapes.Limit)invalid=true;
                    else path.Add(p);
                }
                if(lift || path.Count==1 || unchecked(stamp-paintTime)>=30){
                    paintTime=stamp;
                    view=new(zone,invalid?"Too many samples":lift?"Stroke complete":"Drawing • lift to match",-1,invalid?null:path.ToArray(),lift);
                }
                break;
        }
    }
    public void Cancel(){active=false;path.Clear();view=Preview.Cancelled;}
    public void Consume(InputSafety safety,ulong before,ContactEvent frame){
        ulong bit=before!=0?before:safety.Primary;
        if(bit==0)return;
        var point=frame.Contacts?.FirstOrDefault(a=>(1UL<<a.Id)==bit);
        if(point==null){Cancel();return;}
        Pt p=new(point.X,point.Y);
        if(before==0)Begin(p,frame.Stamp);
        else Move(p,frame.Stamp,!point.Tip);
    }
    public static string Describe(Preview v,double aspect){
        if(!v.Finished || v.Path==null)return v.Text;
        var match=Shapes.Identify(v.Path,aspect);
        string score=double.IsFinite(match.Score)?$"   •   score {match.Score:F3}":"";
        return (match.Name switch{"Circle"=>"Circle → Task View","Tick"=>"Tick → Screenshot","Z"=>"Z → Notes (disabled)",_=>"Unknown gesture"})+score;
    }
}

