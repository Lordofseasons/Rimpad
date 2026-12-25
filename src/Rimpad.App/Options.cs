using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Linq;
using System.IO;
partial class Probe {
    readonly StackPanel padOptions=new(),bindings=new();
    Button capture;
    UIElement Picker(Binding current,Action<Binding> assign){
        var entries=new[]{"Off","Notes","Screenshot","Desktop","Play / pause","Mute","Task View","Open app or file…","Ctrl + letter"};
        var list=new ComboBox{ItemsSource=entries,SelectedIndex=(int)current.Kind,Width=172,Padding=new Thickness(7),Margin=new Thickness(0,3,8,3)};
        var args=new ComboBox{ItemsSource=Enumerable.Range(65,26).Select(x=>((char)x).ToString()).ToArray(),Width=65,Padding=new Thickness(7),SelectedIndex=current.Kind==Command.Chord?current.Target[0]-65:0};
        Button browse=null;
        var detail=Label("",12,Quiet);detail.MaxWidth=155;detail.TextTrimming=TextTrimming.CharacterEllipsis;detail.TextWrapping=TextWrapping.NoWrap;
        browse=ActionButton("Browse",()=>Choose());
        void Refresh(){
            args.Visibility=current.Kind==Command.Chord?Visibility.Visible:Visibility.Collapsed;
            detail.Visibility=browse.Visibility=current.Kind==Command.File?Visibility.Visible:Visibility.Collapsed;
            detail.Text=current.Label();detail.ToolTip=current.Target;
        }
        void Set(Binding b){current=b;assign(b);Refresh();Change();}
        void Choose(){
            var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Local apps and files|*.exe;*.pdf;*.txt;*.docx;*.xlsx;*.pptx;*.jpg;*.png;*.md",CheckFileExists=true};
            try{
                if(dlg.ShowDialog(this)==true){var b=new Binding(Command.File,dlg.FileName);b.Validate();Set(b);}
            }catch(Exception e){message.Text=e.Message;}
            finally{list.SelectedIndex=(int)current.Kind;}
        }
        list.SelectionChanged+=(_,_)=>{
            var k=(Command)list.SelectedIndex;
            if(k==current.Kind)return;
            if(k==Command.File)Choose();else Set(new(k,k==Command.Chord?(string)args.SelectedItem:""));
        };
        args.SelectionChanged+=(_,_)=>Set(new(Command.Chord,(string)args.SelectedItem));
        Refresh();return Row(list,args,browse,detail);
    }
    UIElement Range(string name,double lo,double hi,double step,double initial,Action<double> update,string format){
        var value=Label("",14,Mint);
        var s=new Slider{Minimum=lo,Maximum=hi,TickFrequency=step,IsSnapToTickEnabled=true,Value=initial,Width=180,Margin=new Thickness(14,6,15,0)};
        void ShowValue()=>value.Text=s.Value.ToString(format);
        s.ValueChanged+=(_,_)=>{ShowValue();update(s.Value);Change();};ShowValue();
        return Row(Label(name,14,System.Windows.Media.Brushes.White),s,value);
    }
    StackPanel zoneList=new();
    void PadSettings(){
        if(padPage.Children.Count==0){
            padPage.Children.Add(Header("Your touchpad",28));
            padPage.Children.Add(Label("Left adjusts brightness. Right adjusts volume. Slide along the bottom to seek. Pause before editing.",14,Quiet));
            padPage.Children.Add(surface);surface.Child=plot;padPage.Children.Add(result);
            padPage.Children.Add(padOptions);
            edge.TickFrequency=.01;edge.IsSnapToTickEnabled=true;
            padOptions.Children.Add(Box(Header("Zones",17),Row(edgeLabel,edge),zoneList));
            padOptions.Children.Add(Box(Header("Top row   /   left to right",17),bindings));
            padOptions.Children.Add(Box(Header("Calibration",17),Row(aspect,ratio),calibrationOptions));
        }
        zoneList.Children.Clear();bindings.Children.Clear();calibrationOptions.Children.Clear();
        var zones=new WrapPanel();
        foreach(Zone z in Enum.GetValues<Zone>()){
            int bit=1<<(int)z;
            zones.Children.Add(Check(z.ToString(),(draft.Disabled&bit)==0,on=>{draft.Disabled=on?draft.Disabled&~bit:draft.Disabled|bit;Change();}));
        }
        zoneList.Children.Add(zones);
        calibrationOptions.Children.Add(Check("Use device aspect ratio",draft.Automatic,on=>{draft.Automatic=on;manual=!on;Resize();Change();}));
        calibrationOptions.Children.Add(Range("Volume and brightness sensitivity",.5,2,.05,draft.Sensitivity,x=>draft.Sensitivity=x,"P0"));
        for(int i=0;i<5;i++){
            int slot=i;
            bindings.Children.Add(Row(Label($"  0{i+1}      ",15,Mint),Picker(draft.Buttons[i],b=>draft.Buttons[slot]=b)));
        }
    }
    readonly StackPanel calibrationOptions=new(),keyOptions=new();
    void GeneralSettings(){
        if(generalPage.Children.Count==0){
            generalPage.Children.Add(Header("General",28));generalPage.Children.Add(Guide());
            generalPage.Children.Add(Box(Header("Emergency pause",17),emergency));
            generalPage.Children.Add(keyOptions);
        }
        keyOptions.Children.Clear();
        capture=ActionButton(KeyName(draft.Key)+"  •  Change",()=>{
            if(trial!=null && !trial.Done || practicing)return;
            capturing=true;capture.Content="Press a key…";capture.Focus();
        });
        keyOptions.Children.Add(Box(Header("Activation key",17),Row(capture,ActionButton("Use Copilot",()=>{capturing=false;draft.Key=0;GeneralSettings();Change();})),
            Label("Choose F6–F8, F13–F22 or F24 without modifiers. Esc cancels. The selected key is reserved while enabled.",13,Quiet)));
        keyOptions.Children.Add(Box(Header("Playback and startup",17),Range("Seconds per seek step",1,60,1,draft.Seek,x=>draft.Seek=(int)x,"0"),
            Check("Start with Windows in the tray and enable gestures",draft.Startup,on=>{draft.Startup=on;Change();})));
        keyOptions.Children.Add(ActionButton("Reset to defaults",()=>{
            if(MessageBox.Show(this,"Remove custom gestures and reset all settings on Apply?","Reset Rimpad",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            var keep=saved;saved=new();LoadDraft();saved=keep;Change();
        }));
    }
    void CaptureKey(object sender,KeyEventArgs e){
        if(!capturing || trial!=null && !trial.Done)return;
        e.Handled=true;
        if(e.IsRepeat)return;
        int k=KeyInterop.VirtualKeyFromKey(e.Key);
        if(e.Key!=Key.Escape && (Keyboard.Modifiers!=ModifierKeys.None || k==0 || !Profile.Allowed(k))){
            message.Text="Reserved key. Choose F6–F8, F13–F22 or F24.";return;
        }
        if(e.Key!=Key.Escape){draft.Key=k;Change();}
        capturing=false;capture.Content=KeyName(draft.Key)+"  •  Change";
    }
}