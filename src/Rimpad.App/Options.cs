using System;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.IO;
partial class Probe {
    readonly StackPanel padOptions=new(),bindings=new();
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
        return Row(Label(name,14,TextInk),s,value);
    }
    readonly StackPanel calibrationOptions=new(),playbackOptions=new();
    void GeneralSettings(){
        if(generalPage.Children.Count==0){
            generalPage.Children.Add(Header("Settings",28));
            generalPage.Children.Add(Box(Header("Activation",17), Label("Hold Right Ctrl or the dedicated key mapped to Right Control in Windows. Both work automatically. Lift your finger, then release the key to run a shortcut. Use Left Ctrl for normal mouse shortcuts.",14,TextInk)));
            generalPage.Children.Add(playbackOptions);
            generalPage.Children.Add(Box(Header("Emergency pause",17),emergency));
            generalPage.Children.Add(Box(Header("Calibration",17),Row(aspect,ratio),calibrationOptions));
            generalPage.Children.Add(Guide());
        }
        playbackOptions.Children.Clear();
        playbackOptions.Children.Add(Box(Header("Playback and startup",17),Range("Seconds per seek step",1,60,1,draft.Seek,x=>draft.Seek=(int)x,"0"),
            Check("Start with Windows in the tray and enable gestures",draft.Startup,on=>{draft.Startup=on;Change();})));
        playbackOptions.Children.Add(ActionButton("Reset to defaults",()=>{
            if(MessageBox.Show(this,"Remove custom gestures and reset all settings on Apply?","Reset Rimpad",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            var keep=saved;saved=new();LoadDraft();saved=keep;Change();
        }));
    }
}
