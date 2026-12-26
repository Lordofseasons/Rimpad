using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Automation;

partial class Probe {
    static readonly SolidColorBrush Mint=ColorOf("79ECC6"),Ink=ColorOf("0E1013"),Quiet=ColorOf("B4BCC6"),
        Card=ColorOf("191C21"),ButtonFill=ColorOf("30353D"),TextInk=ColorOf("F3F5F7"),Rim=ColorOf("858D96"),Tint=ColorOf("204239");
    static readonly ControlTemplate rounded=(ControlTemplate)XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
          <Border CornerRadius="7" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" Padding="{TemplateBinding Padding}">
            <Grid>
              <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center"/>
              <Border Name="hover" Background="#22888888" Margin="-2" CornerRadius="4" Visibility="Collapsed"/>
            </Grid>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="hover" Property="Visibility" Value="Visible"/></Trigger>
            <Trigger Property="IsPressed" Value="True"><Setter Property="Opacity" Value=".72"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value=".55"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);
    // Leave keyboard-only focus cues to WPF FocusVisualStyle. Mouse clicks also set IsKeyboardFocused.
    static void Round(Button b){b.Template=rounded;b.Cursor=Cursors.Hand;}
    bool? lightTheme;
    void SyncTheme()=>Theme(Indicator.Light());
    void Theme(bool light){
        if(lightTheme==light)return;
        lightTheme=light;
        var colors=light?new[]{"006B56","F7F9FB","505C68","E9EDF2","DAE1E9","131920","838D99","C3F3E5"}
                        :new[]{"79ECC6","0E1013","B4BCC6","191C21","30353D","F3F5F7","858D96","204239"};
        int i=0;
        foreach(var brush in new[]{Mint,Ink,Quiet,Card,ButtonFill,TextInk,Rim,Tint})
            brush.Color=ColorOf(colors[i++]).Color;
        if(indicator!=null){indicator.Close();indicator=new Indicator(light);indicator.Configure(saved);}
        drawn=null;
    }
    readonly StackPanel shortcutsPage=new(),overviewPage=new();
    readonly Border track=new(){CornerRadius=new CornerRadius(12),Height=23,Width=45,Padding=new Thickness(3)};
    readonly Ellipse knob=new(){Width=17,Height=17};
    readonly TextBlock title=Header("Touchpad",28);
    static TextBlock Symbol(string glyph,int size){
        var t=Label(glyph,size,TextInk);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        t.Margin=new Thickness(0);t.VerticalAlignment=VerticalAlignment.Center;t.TextWrapping=TextWrapping.NoWrap;return t;
    }
    void SelectNav(int index){
        foreach(Button b in nav.Children){
            bool current=(int)b.Tag==index;
            b.Background=current?ButtonFill:Brushes.Transparent;
            b.BorderBrush=current?Mint:Brushes.Transparent;
            if(current)title.Text=(string)b.ToolTip;
        }
        title.Visibility=index==0?Visibility.Visible:Visibility.Collapsed;
    }
    void RefreshSwitch(bool live){
        track.Background=live?Mint:Rim;
        knob.Fill=live?Ink:Card;
        knob.HorizontalAlignment=live?HorizontalAlignment.Right:HorizontalAlignment.Left;
        toggle.ToolTip=live?"Pause to edit settings":"Enable touchpad controls";
        AutomationProperties.SetName(toggle,live?"Pause Rimpad":"Enable Rimpad");
    }
    void BuildShell(){
        #pragma warning disable WPF0001
        ThemeMode=System.Windows.ThemeMode.System;
        #pragma warning restore WPF0001
        SyncTheme();
        
        var root=new DockPanel{Background=Ink};Content=root;
        var side=new ScrollViewer{Width=200,Background=Card,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=nav};
        var rail=new Border{Child=side,Background=Card};DockPanel.SetDock(rail,Dock.Left);root.Children.Add(rail);
        nav.Margin=new Thickness(10,24,0,0);
        void Entry(int id,string name,string glyph){
            var b=ActionButton(name,()=>Switch(id));b.Tag=id;b.ToolTip=name;
            AutomationProperties.SetName(b,name);
            var row=new StackPanel{Orientation=Orientation.Horizontal};
            row.Children.Add(Symbol(glyph,18));
            row.Children.Add(Label("    "+name,15,TextInk));
            b.HorizontalAlignment=HorizontalAlignment.Stretch;b.Content=row;b.HorizontalContentAlignment=HorizontalAlignment.Left;
            b.Padding=new Thickness(13,10,0,10);b.BorderThickness=new Thickness(4,0,0,0);
            nav.Children.Add(b);
        }
        Entry(6,"Overview","\uE80F");Entry(0,"Touchpad","\uEFA5");Entry(1,"Gestures","\uE815");
        Entry(5,"Shortcuts","\uE765");Entry(2,"Settings","\uE713");Entry(3,"Diagnostics","\uE9D9");Entry(4,"About","\uE946");
        var head=new DockPanel{Margin=new Thickness(26,12,24,0)};
        DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
        toggle=ActionButton("",Toggle);track.Child=knob;
        var group=new StackPanel{Orientation=Orientation.Horizontal};
        group.Children.Add(track);mode.Margin=new Thickness(10,1,0,1);group.Children.Add(mode);
        toggle.Content=group;toggle.Background=Brushes.Transparent;toggle.Padding=new Thickness(6);
        DockPanel.SetDock(toggle,Dock.Right);head.Children.Add(toggle);head.Children.Add(title);
        var foot=new DockPanel{Margin=new Thickness(24,4,16,14)};
        DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);
        var actions=Row(revert=ActionButton("Discard",()=>{LoadDraft();message.Text="Changes discarded";}),save=ActionButton("Apply",ApplyDraft,true));
        save.Width=112;
        DockPanel.SetDock(actions,Dock.Right);foot.Children.Add(actions);
        var notices=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        notices.Children.Add(health);notices.Children.Add(message);foot.Children.Add(notices);root.Children.Add(body);
        start=ActionButton("Connect",()=>{if(running)Stop();else Start();});
        overviewPage.Children.Add(Header("Overview",28));overviewPage.Children.Add(Guide());
        overviewPage.Children.Add(Row(ActionButton("View touchpad",()=>Switch(0),true),ActionButton("Practice gestures",()=>Switch(1))));
    }
}
