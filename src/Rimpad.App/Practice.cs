using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
partial class Probe {
    bool practicing;
    long practiceStart;
    InputSafety practiceSafety;
    PadEngine practiceEngine;
    Pattern training;
    double practiceAspect;
    readonly TextBlock practiceStatus=Label("Practice without running actions. Start your stroke in the middle.",14,Mint);
    readonly TextBox gestureName=new(){Width=175,Padding=new Thickness(7),Margin=new Thickness(0,6,8,6),MaxLength=24,VerticalContentAlignment=VerticalAlignment.Center};
    readonly Polyline trace=new(){Width=178,Height=94,Stroke=Mint,StrokeThickness=2,HorizontalAlignment=HorizontalAlignment.Center};
    static UIElement Mini(Pt[] example){
        var line=new Polyline{Width=60,Height=56,Stroke=Mint,StrokeThickness=2,Stretch=Stretch.Uniform,Margin=new Thickness(0,6,18,6)};
        foreach(var p in example)line.Points.Add(new Point(p.X,p.Y));
        return line;
    }
    readonly StackPanel gestures=new();
    void GestureSettings(){
        if(gesturePage.Children.Count==0){
            gesturePage.Children.Add(Header("Gestures",28));
            gesturePage.Children.Add(Box(Header("Practice",17),practiceStatus,trace,
                Row(ActionButton("Try them",()=>BeginPractice(null),true),ActionButton("Cancel",()=>{EndPractice();practiceStatus.Text="Practice stopped";}))));
            gesturePage.Children.Add(Box(Header("New gesture",17),Label("Enter a unique name. Record at least 3 examples before applying. Aim for 5–10.",13,Quiet),
                Row(gestureName,ActionButton("New gesture",()=>{
                    string name=gestureName.Text.Trim();
                    if(name=="" || name.Equals("Unknown",StringComparison.OrdinalIgnoreCase) || draft.Gestures.Any(g=>name.Equals(g.Name,StringComparison.OrdinalIgnoreCase)) || draft.Gestures.Count>=15){
                        message.Text="Use a unique name. Limit 12 custom gestures.";return;
                    }
                    EndPractice();gestureName.Clear();draft.Gestures.Add(new(name,true,new(Command.None),new()));
                    GestureSettings();Change();Dispatcher.BeginInvoke(new Action(()=>body.ScrollToBottom()));
                }))));
            gesturePage.Children.Add(gestures);
        }
        gestures.Children.Clear();
        for(int n=0;n<draft.Gestures.Count;n++){
            int index=n;
            var g=draft.Gestures[index];
            bool custom=index>=3;
            var path=custom?g.Examples.FirstOrDefault():Shapes.Example(g.Name);
            var card=new StackPanel();
            var title=Header(g.Name,17);title.MaxWidth=190;
            card.Children.Add(Row(path==null?new Border{Width=70}:Mini(path),title,Label($"    {(custom?g.Examples.Count:3)} examples     ",13,Quiet),
                Check("Enabled",g.Enabled,on=>{draft.Gestures[index]=draft.Gestures[index] with{Enabled=on};Change();})));
            card.Children.Add(Picker(g.Action,b=>draft.Gestures[index]=draft.Gestures[index] with{Action=b}));
            if(custom)card.Children.Add(Row(ActionButton("Record example",()=>BeginPractice(draft.Gestures[index])),
                ActionButton("Undo",()=>{EndPractice();if(g.Examples.Count>0){g.Examples.RemoveAt(g.Examples.Count-1);GestureSettings();Change();}}),
                ActionButton("Remove",()=>{EndPractice();draft.Gestures.RemoveAt(index);GestureSettings();Change();})));
            gestures.Children.Add(Box(card));
        }
    }
    void BeginPractice(Pattern target){
        if(!running || pads.Count!=1 || recording || trial!=null && !trial.Done){message.Text="Connect one pad and pause live actions first.";return;}
        if(target?.Examples.Count>=10){message.Text="Ten examples recorded.";return;}
        practiceStart=Environment.TickCount64;practiceAspect=aspectValue;
        practiceSafety=new();practiceEngine=new(new Calibration(practiceAspect,draft.Edge));
        training=target;practicing=true;trace.Points.Clear();
        practiceStatus.Text=(target==null?"Try a gesture":"Recording "+target.Name)+" • Draw once in the middle without holding a key. Lift to finish.";
        body.ScrollToTop();
    }
    void EndPractice(){practicing=false;training=null;practiceSafety=null;practiceEngine=null;}
    void PracticeFrame(List<Finger> contacts,int stamp){
        var s=practiceSafety;
        if(s.State==Mode.Disabled){s.Enable(true);s.Arm(unchecked(stamp-1));}
        var before=s.Primary;
        if(contacts.Count!=1 || !ContactEvent.From(s.Generation,stamp,contacts,out var f) || !s.Accept(f)){
            EndPractice();practiceStatus.Text="Use one finger and try again.";return;
        }
        var engine=practiceEngine;
        engine.Consume(s,before,f);
        if(before==0 && s.Primary==0)return;
        var v=engine.View;
        if(v.Path!=null && v.Path.Length!=trace.Points.Count){
            var points=new PointCollection();
            foreach(var p in v.Path)points.Add(new Point(3+p.X*172,3+p.Y*88));
            trace.Points=points;
        }
        if(s.Primary!=0)return;
        var entry=training;EndPractice();
        var norm=Shapes.Normalize(v.Path,practiceAspect);
        if(!v.Finished || norm==null){practiceStatus.Text="Stroke rejected. Draw a larger shape starting in the middle.";return;}
        if(entry!=null){
            entry.Examples.Add(norm);
            practiceStatus.Text=$"{entry.Name} • {entry.Examples.Count} recorded. "+(entry.Examples.Count<3?"Record another example.":"Choose an action and Apply.");
            GestureSettings();Change();
        }else{
            var m=Shapes.Identify(v.Path,practiceAspect,draft);
            practiceStatus.Text=$"{m.Name}   •   score {m.Score:F3}   •   no action run";
        }
    }
}