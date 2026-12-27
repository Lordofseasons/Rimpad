using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Runtime.InteropServices;
sealed class Indicator:Window {
    [StructLayout(LayoutKind.Sequential)] struct RectI{public int l,t,r,b;}
    [StructLayout(LayoutKind.Sequential)] struct Monitor{public int cb;public RectI screen,work;public uint flags;}
    [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(long pt,int flags);
    [DllImport("user32.dll")]static extern bool GetMonitorInfoW(IntPtr h,ref Monitor info);
    [DllImport("user32.dll")]static extern int GetWindowLongW(IntPtr h,int index);
    [DllImport("user32.dll")]static extern int SetWindowLongW(IntPtr h,int index,int flags);
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
    [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr h);
    const int RequiredStyles=0x080000A0;
    IntPtr handle,monitor;
    long point,changed;
    int activation;
    Feedback last;
    const double Track=134;
    readonly StackPanel row=new(){Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    readonly System.Windows.Shapes.Polyline line=new(){Width=78,Height=44,StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,HorizontalAlignment=HorizontalAlignment.Center};
    readonly TextBlock title=new(){FontSize=13,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    readonly TextBlock selected=new(){FontSize=12,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Width=84,Margin=new Thickness(10,0,0,0)};
    readonly TextBlock symbol=Glyph();
    readonly Border fill=new(){CornerRadius=new CornerRadius(2),Height=4,HorizontalAlignment=HorizontalAlignment.Left};
    readonly Border knob=new(){Width=16,Height=16,CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),HorizontalAlignment=HorizontalAlignment.Left};
    readonly Grid track=new(){Width=Track+16,Height=18,Margin=new Thickness(9,0,9,0)};
    readonly Brush ink,accent,contrast;
    static TextBlock Glyph()=>new(){FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=16,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    static Brush Paint(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));
    internal static bool Light(){
        try{return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",0) is int n && n!=0;}
        catch{return false;}
    }
    public Indicator(bool? lightMode=null){
        bool light=lightMode??Light();
        bool hc=SystemParameters.HighContrast;
        ink=hc?SystemColors.WindowTextBrush:Paint(light?"202020":"F5F5F5");
        accent=hc?SystemColors.HighlightBrush:Paint(light?"0067C0":"60CDFF");
        contrast=hc?SystemColors.HighlightTextBrush:Paint(light?"FFFFFF":"092235");
        var panelColor=hc?SystemColors.WindowBrush:Paint(light?"FAF7F7F7":"FA292929");
        var edge=hc?ink:Paint(light?"29000000":"24FFFFFF");
        Width=300;Height=56;WindowStyle=WindowStyle.None;AllowsTransparency=true;
        Background=Brushes.Transparent;ShowActivated=false;Topmost=true;Focusable=false;ShowInTaskbar=false;IsHitTestVisible=false;
        FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");
        UseLayoutRounding=true;
        title.Foreground=symbol.Foreground=selected.Foreground=ink;
        symbol.FontSize=18;
        fill.Background=accent;
        var rail=new Border{Width=Track,Height=4,CornerRadius=new CornerRadius(2),Background=hc?ink:Paint(light?"8A8A8A":"999999"),Child=fill};
        knob.Background=hc?SystemColors.WindowBrush:Paint(light?"FFFFFF":"454545");knob.BorderBrush=edge;
        knob.Child=new Border{Width=10,Height=10,CornerRadius=new CornerRadius(5),Background=accent};
        track.Children.Add(rail);track.Children.Add(knob);
        var panel=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        panel.Children.Add(symbol);panel.Children.Add(track);panel.Children.Add(title);
        for(int i=0;i<5;i++)row.Children.Add(new Border{Width=32,Height=32,Margin=new Thickness(1,0,1,0),CornerRadius=new CornerRadius(5),Child=Glyph()});
        row.Children.Add(new Border{Width=1,Height=20,Background=edge,Margin=new Thickness(7,0,0,0)});
        row.Children.Add(selected);
        Configure(new Profile());
        panel.Children.Add(row);panel.Children.Add(line);
        Content=new Border{Child=panel,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,CornerRadius=new CornerRadius(9),Background=panelColor,BorderBrush=edge,BorderThickness=new Thickness(1)};
        handle=new WindowInteropHelper(this).EnsureHandle();
        SetWindowLongW(handle,-20,GetWindowLongW(handle,-20)|RequiredStyles);
    }
    internal void Configure(Profile p){
        for(int i=0;i<5;i++){
            var label=(TextBlock)((Border)row.Children[i]).Child;
            label.Text=p.Buttons[i].Kind switch{
                Command.Notes=>"\uE70F",Command.Screenshot=>"\uE8C6",Command.Desktop=>"\uE7F4",
                Command.Playback=>"\uE768",Command.Mute=>"\uE74F",Command.TaskView=>"\uE7C4",
                Command.Chord=>"\uE765",Command.File=>"\uE8A5",_=>"\uE738"};
        }
    }
    static string StatusGlyph(string s){
        if(s.StartsWith("Forward"))return "\uEB9D";
        if(s.StartsWith("Back"))return "\uEB9E";
        if(s.Contains("unavailable")||s.Contains("failed")||s.Contains("not supported")||s.Contains("0x"))return "\uE7BA";
        if(s.Contains("Screenshot"))return "\uE8C6";
        if(s.Contains("Notes"))return "\uE70F";
        if(s.Contains("Desktop"))return "\uE7F4";
        if(s.Contains("Task View"))return "\uE7C4";
        if(s=="Muted")return "\uE74F";
        if(s=="Sound on")return "\uE767";
        if(s.StartsWith("Play / pause"))return "\uE768";
        if(s.StartsWith("Release"))return "\uE765";
        return "\uE946";
    }
    internal double PopupWidth=>((Border)Content).Width;
    internal double PopupHeight=>((Border)Content).Height;
    internal void Present(Feedback value){
        // Keep the native transparent window fixed. Only the inner card changes size.
        var card=(Border)Content;
        card.Height=value.Drawing!=null?56:value.Button>=0 || value.Percent>=0?48:42;
        bool buttons=value.Button>=0, drawing=value.Drawing!=null, meter=value.Percent>=0;
        title.Visibility=symbol.Visibility=buttons||drawing?Visibility.Collapsed:Visibility.Visible;
        track.Visibility=meter?Visibility.Visible:Visibility.Collapsed;
        row.Visibility=buttons?Visibility.Visible:Visibility.Collapsed;
        line.Visibility=drawing?Visibility.Visible:Visibility.Collapsed;
        if(buttons){
            card.Width=292;selected.Text=value.Text;
            for(int i=0;i<5;i++){
                var cell=(Border)row.Children[i];
                cell.Background=value.Button==i?accent:Brushes.Transparent;
                ((TextBlock)cell.Child).Foreground=value.Button==i?contrast:ink;
            }
        }else if(drawing){
            card.Width=106;line.Stroke=accent;
            var points=new PointCollection(value.Drawing.Length);
            foreach(var pt in value.Drawing)points.Add(new Point(2+74*pt.X,2+40*pt.Y));
            line.Points=points;
        }else if(meter){
            card.Width=232;
            int n=Math.Clamp(value.Percent,0,100);
            symbol.Text=value.Text.StartsWith("Brightness")?"\uE706":n==0?"\uE74F":n<34?"\uE993":n<67?"\uE994":"\uE995";
            title.Width=28;title.Margin=new Thickness(0);title.TextAlignment=TextAlignment.Center;
            title.Text=n.ToString();title.FontSize=14;
            fill.Width=Track*n/100;
            knob.Margin=new Thickness(fill.Width,0,0,0);
        }else{
            
            symbol.Text=StatusGlyph(value.Text);
            title.Margin=new Thickness(10,0,0,0);title.Width=double.NaN;title.MaxWidth=248;
            title.FontSize=13;title.TextAlignment=TextAlignment.Left;
            title.Text=string.Join(" ",value.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries));
            title.Measure(new Size(double.PositiveInfinity,42));
            card.Width=Math.Clamp(Math.Ceiling(title.DesiredSize.Width)+50,100,300);
        }
    }

    internal bool Safe=>(GetWindowLongW(handle,-20)&RequiredStyles)==RequiredStyles;
    public void Clear(){if(IsVisible)Hide();activation=0;last=null;}
    internal static (int X,int Y,int W,int H) Place(int left,int top,int right,int bottom,double width,double height,double scale){
        int w=Math.Min(right-left,(int)(width*scale)),h=Math.Min(bottom-top,(int)(height*scale));
        return (left+(right-left-w)/2,Math.Max(top,bottom-h-(int)(36*scale)),w,h);
    }
    public void Refresh(int token,(int X,int Y) cursor,Feedback value,long now){
        if(token!=0 && activation!=token){
            Clear();activation=token;
            point=((long)cursor.Y<<32)|(uint)cursor.X;
            monitor=MonitorFromPoint(point,2);
        }
        if(value==null){if(IsVisible)Hide();last=null;return;}
        if(value!=last && activation!=0){
            changed=now;last=value;Present(value);
            if(!IsVisible && Safe){Opacity=0;Show();}
        }
        if(!IsVisible)return;
        long age=token!=0 && (value.Drawing!=null || value.Button>=0)?0:now-changed;
        if(age>=1200 || !Safe){Hide();return;}
        var m=new Monitor{cb=Marshal.SizeOf<Monitor>()};
        if(!GetMonitorInfoW(monitor,ref m)){
            monitor=MonitorFromPoint(point,2);
            if(!GetMonitorInfoW(monitor,ref m)){Hide();return;}
        }
        var r=m.work;double scale=GetDpiForWindow(handle)/96.0;
        var box=Place(r.l,r.t,r.r,r.b,Width,Height,scale);
        SetWindowPos(handle,new IntPtr(-1),box.X,box.Y,box.W,box.H,0x10);
        Opacity=Math.Clamp((1200-age)/200.0,0,1);
    }
}
