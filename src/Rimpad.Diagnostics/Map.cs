using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
partial class Probe {
    readonly TextBlock result=Label("Connect your pad to preview touch zones",18,Mint);
    readonly Slider edge=new(){Minimum=.08,Maximum=.20,Value=.12,Width=110,VerticalAlignment=VerticalAlignment.Center};
    readonly TextBlock edgeLabel=Label("    Edge 12%  ",13,Quiet);
    Preview drawn;
    double aspectValue=1.55;
    internal int CheckMap(){
        plot.Children.Clear();
        DrawMap(410,265,new Preview(Zone.Middle,"",-1,new[]{new Pt(.4,.4),new Pt(.6,.6)}));
        plot.UpdateLayout();
        return plot.Children.Count;
    }
    void DrawMap(double w,double h,Preview v){
        double x=w*edge.Value,y=h*edge.Value;
        void Tile(Zone z,double left,double top,double width,double height,string text,int button=-1){
            bool off=(draft.Disabled&(1<<(int)z))!=0;
            bool on=!off && v.Area==z && (button<0 || v.Button==button);
            var border=new Border{Width=width,Height=height,Background=on?ColorOf("206453"):z==Zone.Middle?Card:ColorOf("253547"),
                BorderBrush=ColorOf("425269"),BorderThickness=new Thickness(.5),CornerRadius=new CornerRadius(4)};
            if(off)border.Opacity=.42;
            var label=Label(text,(int)Math.Clamp(w/42,9,12),on?Brushes.White:Quiet);
            label.HorizontalAlignment=HorizontalAlignment.Center;label.VerticalAlignment=VerticalAlignment.Center;
            label.TextWrapping=TextWrapping.NoWrap;label.Margin=new Thickness(0);
            if(z==Zone.Left||z==Zone.Right)label.LayoutTransform=new RotateTransform(-90);
            border.Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=label,Margin=new Thickness(3)};
            Canvas.SetLeft(border,left);Canvas.SetTop(border,top);plot.Children.Add(border);
        }
        for(int i=0;i<5;i++)Tile(Zone.Top,w*i/5,0,w/5,y,draft.Buttons[i].Label(),i);
        Tile(Zone.Left,0,y,x,h-y,"Brightness");
        Tile(Zone.Right,w-x,y,x,h-y,"Volume");
        Tile(Zone.Bottom,x,h-y,w-2*x,y,"←    Seek    →");
        Tile(Zone.Middle,x,y,w-2*x,h-2*y,v.Path==null?"Draw a gesture here":"");
        if(v.Path!=null){
            var line=new Polyline{Stroke=Mint,StrokeThickness=3,StrokeLineJoin=PenLineJoin.Round};
            foreach(var p in v.Path)line.Points.Add(new Point(p.X*w,p.Y*h));
            plot.Children.Add(line);
        }
    }
}



