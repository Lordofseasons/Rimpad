using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
partial class Probe {
    readonly TextBlock result=Label("",14,Mint);
    readonly Slider edge=new(){Minimum=.08,Maximum=.20,Value=.12,Width=125,TickFrequency=.01,IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center};
    readonly TextBlock edgeLabel=Label("Edge width   12%    ",13,Quiet);
    readonly StackPanel workbench=new(),inspector=new();
    readonly TextBlock keyValue=Label("",14,TextInk);
    readonly List<Pt> trail=new();
    readonly List<(Button button,Zone zone,int slot)> tiles=new();
    readonly Polyline stroke=new(){Stroke=Mint,StrokeThickness=3.5,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,IsHitTestVisible=false};
    bool penDown,traceDirty;
    long penTime;
    Zone? picked;
    int slotIndex=-1;
    Preview drawn;
    double aspectValue=1.55,mapWidth,mapHeight;
    void ResetTrail(){stroke.Points=new PointCollection();trail.Clear();penDown=false;traceDirty=true;}
    void Track(Pt point,long now){
        if(!point.Valid){ResetTrail();return;}
        if(!penDown || now-penTime>350)trail.Clear();
        penTime=now;penDown=true;
        if(trail.Count==0 || trail[^1]!=point){
            if(trail.Count==512)trail.RemoveRange(0,64);
            trail.Add(point);traceDirty=true;
        }
    }
    void PadSettings(){
        if(padPage.Children.Count==0){
            surface.BorderThickness=new Thickness(2);
            surface.Padding=new Thickness(7);
            surface.Child=plot;surface.Background=Card;surface.CornerRadius=new CornerRadius(22);
            surface.VerticalAlignment=VerticalAlignment.Top;
            workbench.Children.Add(surface);workbench.Children.Add(padOptions);
            padOptions.Width=285;padOptions.Margin=new Thickness(23,4,0,0);
            padPage.Children.Add(workbench);padPage.Children.Add(result);
            padPage.Children.Add(Label("Select a zone to inspect it. Pause to edit. Slide one finger to preview.",13,Quiet));
            padOptions.Children.Add(inspector);
            padOptions.Children.Add(Row(edgeLabel,edge));
            padOptions.Children.Add(keyValue);
            padOptions.Children.Add(ActionButton("Change activation key",()=>Switch(2)));
            padOptions.Children.Add(bindings);
        }
        calibrationOptions.Children.Clear();
        calibrationOptions.Children.Add(Check("Use device aspect ratio",draft.Automatic,on=>{draft.Automatic=on;manual=!on;Resize();Change();}));
        bindings.Children.Clear();
        bindings.Children.Add(Range("Volume and brightness sensitivity",.5,2,.05,draft.Sensitivity,x=>draft.Sensitivity=x,"P0"));
        shortcutsPage.Children.Clear();shortcutsPage.Children.Add(Header("Shortcuts",28));
        shortcutsPage.Children.Add(Label("Top row, from left to right. Pause before editing.",14,Quiet));
        for(int i=0;i<5;i++){
            int slot=i;
            shortcutsPage.Children.Add(Box(Row(Label($"  0{i+1}      ",15,Mint),Picker(draft.Buttons[i],b=>draft.Buttons[slot]=b))));
        }
        SelectZone(picked,slotIndex);
    }
    void SelectZone(Zone? zone,int slot=-1){
        picked=zone;slotIndex=slot;drawn=null;
        inspector.Children.Clear();
        void EnableZone(Zone z,string name){
            int bit=1<<(int)z;
            inspector.Children.Add(Check(name,(draft.Disabled&bit)==0,on=>{
                draft.Disabled=on?draft.Disabled&~bit:draft.Disabled|bit;Change();
            }));
        }
        if(zone==null){
            inspector.Children.Add(Header("Edge controls",17));
            EnableZone(Zone.Left,"Left edge     ·    Brightness");
            EnableZone(Zone.Right,"Right edge   ·    Volume");
            EnableZone(Zone.Bottom,"Bottom        ·    Seek");
        }else{
            var z=zone.Value;
            inspector.Children.Add(Header(z switch{Zone.Top=>"Shortcut "+(slot+1),Zone.Middle=>"Gesture area",_=>z+" edge"},18));
            EnableZone(z,z switch{Zone.Top=>"Enable top row",Zone.Middle=>"Enable gestures",Zone.Left=>"Adjust brightness",Zone.Right=>"Adjust volume",_=>"Seek through media"});
            if(z==Zone.Top)inspector.Children.Add(Picker(draft.Buttons[slot],b=>{
                draft.Buttons[slot]=b;
                var box=(Border)shortcutsPage.Children[slot+2];
                box.Child=Row(Label($"  0{slot+1}      ",15,Mint),Picker(b,a=>draft.Buttons[slot]=a));
            }));
            if(z==Zone.Middle)inspector.Children.Add(ActionButton("Manage gestures",()=>Switch(1)));
            if(z==Zone.Bottom)inspector.Children.Add(ActionButton("Change seek step",()=>Switch(2)));
            inspector.Children.Add(ActionButton("All edges",()=>SelectZone(null)));
        }
    }
    internal int CheckMap(){
        DrawMap(410,265,new Preview(Zone.Middle,"",-1,new[]{new Pt(.4,.4),new Pt(.6,.6)}));
        plot.UpdateLayout();
        return plot.Children.Count;
    }
    void DrawMap(double w,double h,Preview v){
        plot.Children.Clear();tiles.Clear();mapWidth=w;mapHeight=h;
        double x=w*edge.Value,y=h*edge.Value;
        void Tile(Zone z,double left,double top,double width,double height,string name,string glyph,int slot=-1){
            var b=ActionButton(name,()=>SelectZone(z,slot));
            b.ToolTip=name;AutomationProperties.SetName(b,name);
            b.Margin=new Thickness(0);b.Padding=new Thickness(2);
            b.Width=width;b.Height=height;b.Background=Brushes.Transparent;
            var icon=Symbol(glyph,23);UIElement graphic=icon;
            if(z==Zone.Middle){
                graphic=new Ellipse{Width=148,Height=148,Stroke=Mint,StrokeThickness=4,StrokeDashArray=new DoubleCollection{.15,3.2},StrokeDashCap=PenLineCap.Round};
            }else if(z==Zone.Left || z==Zone.Right){
                var p=new StackPanel();p.Children.Add(icon);var arrow=Label("↕",32,Quiet);arrow.HorizontalAlignment=HorizontalAlignment.Center;p.Children.Add(arrow);graphic=p;
            }else if(z==Zone.Bottom)graphic=Label("◀◀      Seek      ▶▶",16,TextInk);
            b.Content=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=graphic};
            Canvas.SetLeft(b,left);Canvas.SetTop(b,top);plot.Children.Add(b);tiles.Add((b,z,slot));
        }
        string[] icons={"\uE711","\uE70B","\uE722","\uE7F4","\uE768","\uE74F","\uE7C4","\uE8E5","\uE765"};
        for(int i=0;i<5;i++)Tile(Zone.Top,w*i/5,0,w/5,y,draft.Buttons[i].Label(),icons[(int)draft.Buttons[i].Kind],i);
        Tile(Zone.Left,0,y,x,h-y,"Brightness","\uE706");
        Tile(Zone.Right,w-x,y,x,h-y,"Volume","\uE767");
        Tile(Zone.Bottom,x,h-y,w-2*x,y,"Seek","");
        Tile(Zone.Middle,x,y,w-2*x,h-2*y,"Gestures","");
        plot.Children.Add(stroke);
        PaintStroke(v.Path);Highlight(v);
    }
    void PaintStroke(IList<Pt> path){
        var points=new PointCollection();
        if(path!=null)foreach(var p in path)points.Add(new Point(p.X*mapWidth,p.Y*mapHeight));
        if(points.Count==1)points.Add(new Point(points[0].X+.1,points[0].Y));
        stroke.Points=points;
    }
    void Highlight(Preview v){
        foreach(var (b,z,slot) in tiles){
            bool active=v.Area==z && (slot<0 || v.Button==slot);
            bool chosen=picked==z && slotIndex==slot;
            b.Background=active||chosen?Tint:Brushes.Transparent;
            b.BorderBrush=active||chosen?Mint:ButtonFill;
            b.BorderThickness=active||chosen?new Thickness(2):z switch{
                Zone.Top=>new Thickness(0,0,slot==4?0:1,1),
                Zone.Left=>new Thickness(0,0,1,0),
                Zone.Right=>new Thickness(1,0,0,0),
                Zone.Bottom=>new Thickness(0,1,0,0),
                _=>new Thickness(0)
            };
            b.Opacity=(draft.Disabled&(1<<(int)z))!=0?.52:1;
            if(z==Zone.Middle)((Viewbox)b.Content).Opacity=stroke.Points.Count>0?.12:1;
        }
    }
    void PaintPad(Preview v,Feedback feedback,long now){
        if(page!=0 || !IsVisible || WindowState==WindowState.Minimized)return;
        double w=plot.ActualWidth,h=plot.ActualHeight;
        if(w<20 || h<20)return;
        if(trail.Count>0 && now-penTime>850)ResetTrail();
        if(drawn!=null && w==mapWidth && h==mapHeight && !traceDirty && drawn==v && displayed==feedback)return;
        if(drawn==null || w!=mapWidth || h!=mapHeight)DrawMap(w,h,v);
        PaintStroke(trail);
        Highlight(v);
        result.Text=feedback?.Text??(v.Area==Zone.Top && v.Button>=0?draft.Buttons[v.Button].Label():v.Area!=null?v.Text:
            trail.Count>0?"Live preview":running?"Hold "+KeyName(saved.Key)+" to use controls":"Disconnected");
        traceDirty=false;displayed=feedback;drawn=v;
    }
}
