using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
partial class Probe {
    bool production,quitting,dirty,loading,capturing;
    Profile saved=new(),draft;
    readonly Preferences store=new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Rimpad"));
    readonly TextBlock message=Label("",13,Mint),health=Label("",13,Quiet),mode=Label("",14,Mint);
    readonly StackPanel padPage=new(),gesturePage=new(),generalPage=new(),aboutPage=new(),toolsPage=new();
    readonly ScrollViewer body=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(20,12,20,24)};
    readonly StackPanel nav=new();
    Button save,revert;
    int page;
    static string KeyName(int k)=>k==0?"Copilot":"F"+(k-111);
    static TextBlock Header(string text,int size=21){
        var v=Label(text,size,TextInk);v.FontWeight=FontWeights.SemiBold;v.Margin=new Thickness(0,12,0,8);return v;
    }
    static WrapPanel Row(params UIElement[] items){
        var row=new WrapPanel{Margin=new Thickness(0,1,0,4)};
        foreach(var item in items)row.Children.Add(item);
        return row;
    }
    static Border Box(params UIElement[] children){
        var panel=new StackPanel();
        foreach(var child in children)panel.Children.Add(child);
        return new Border{Background=Card,CornerRadius=new CornerRadius(12),Padding=new Thickness(16,10,16,12),Margin=new Thickness(0,5,0,8),Child=panel};
    }
    static CheckBox Check(string text,bool on,Action<bool> set){
        var box=new CheckBox{Content=text,IsChecked=on,Foreground=TextInk,Margin=new Thickness(0,8,12,8),FontSize=14};
        box.Click+=(_,_)=>set(box.IsChecked==true);return box;
    }
    void Change(){if(loading)return;dirty=true;drawn=null;message.Text="Unsaved changes • Apply to use them";}
    void Switch(int index){
        ResetTrail();EndPractice();capturing=false;
        if(capture!=null)capture.Content=KeyName(draft.Key)+"  •  Change";
        page=index;if(index==0)SelectZone(picked,slotIndex);
        body.Content=new[]{padPage,gesturePage,generalPage,toolsPage,aboutPage,shortcutsPage,overviewPage}[index];
        body.ScrollToTop();
        SelectNav(index);
        Resize();
    }
    void BuildStudio(){
        using(var logo=typeof(Probe).Assembly.GetManifestResourceStream("Rimpad.ico")){
            var images=new System.Windows.Media.Imaging.IconBitmapDecoder(logo,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            Icon=images.Frames.OrderByDescending(frame=>frame.PixelWidth).First();
        }
        Title="Rimpad";Width=Math.Min(1170,SystemParameters.WorkArea.Width*.96);Height=Math.Min(785,SystemParameters.WorkArea.Height*.94);
        MinWidth=660;MinHeight=490;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Ink;Foreground=TextInk;FontFamily=new FontFamily("Segoe UI");UseLayoutRounding=true;
        if(production)try{saved=store.Load();saved.Startup=OwnStartup(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run","Rimpad",null) as string,Environment.GetEnvironmentVariable("RIMPAD_LAUNCHER"));}catch(Exception ex){store.Locked=true;store.Notice="Settings unavailable. "+ex.Message;}
        BuildShell();
        record=ActionButton("Record 10 s",()=>{if(recording)EndRecording();else{Clear();recording=true;began=Environment.TickCount64;record.Content="End recording";}});
        replay=ActionButton("Replay",Replay);clear=ActionButton("Delete sample",Clear);
        foreach(var v in new UIElement[]{Header("Diagnostics",28),Label("Optional raw samples stay in memory. Replay never runs actions.",14,Quiet),Row(start,record,replay,clear),trialInfo,status,position,stats,info,details})toolsPage.Children.Add(v);
        aboutPage.Children.Add(Header("Rimpad",30));
        aboutPage.Children.Add(Box(Header("Version 0.8.0-preview.7  •  Windows x64",17),Label("Preview build   /   .NET 10 Desktop\nSettings are stored locally in %AppData%\\Rimpad. No telemetry or network access.",14,Quiet)));
        aboutPage.Children.Add(Header("Getting started"));
        aboutPage.Children.Add(Guide());aboutPage.Children.Add(ActionButton("Quit Rimpad",Quit));
        edge.ValueChanged+=(_,_)=>{draft.Edge=edge.Value;edgeLabel.Text=$"Edge width   {edge.Value:P0}    ";Change();};
        ratio.ValueChanged+=(_,_)=>{draft.Aspect=ratio.Value;Resize();Change();};
        emergency.SelectionChanged+=(_,_)=>{draft.Emergency=emergency.SelectedIndex==0?122:121;Change();};
        SizeChanged+=(_,_)=>Resize();
        PreviewKeyDown+=CaptureKey;
        LoadDraft();message.Text=store.Notice;
        if(production && !saved.Welcomed && !store.Locked){Switch(2);if(store.Notice=="")message.Text="Welcome • Review the guide, then select Apply";}
        if(production)Loaded+=(_,_)=>{if(tray==null){MakeTray();Start();}};
    }
    UIElement Guide()=>Box(Header("Hold, slide, lift",17),Label("Slide once and lift to check your pad, then choose Enable. Hold the activation key before touching. Lift your finger first, then release the key. For Copilot, leave Windows mapped to Right Control.",14,TextInk),
        Label("All mice, clicks and scrolling freeze during a hold. Esc pauses until you enable again or sign in next time. The emergency shortcut requires manual re-enabling. Release the key to restore mouse control. Windows gestures can still trigger.",13,Quiet),
        Label("Close to keep Rimpad in the tray. Use Quit to exit. To start enabled in the tray, slide and lift once, turn on Start with Windows in Settings, then Apply.",13,Quiet));
    void LoadDraft(){
        loading=true;EndPractice();capturing=false;
        draft=Preferences.Clone(saved);
        edge.Value=draft.Edge;ratio.Value=draft.Aspect;manual=!draft.Automatic;emergency.SelectedIndex=draft.Emergency==122?0:1;
        PadSettings();GestureSettings();GeneralSettings();Switch(page);
        dirty=false;loading=false;drawn=null;message.Text="";
    }
    bool? switchState;
    void StudioTick(bool live){
        if(switchState!=(live || startPending)){RefreshSwitch(live || startPending);switchState=live || startPending;}keyValue.Text="Activation key     "+KeyName(draft.Key);
        toggle.IsEnabled=startPending || live || watching && running && eligible && pads.Count==1 && !recording && !practicing && !capturing && !dirty && !store.Locked;
        mode.Text=startPending?"Starting":live?(trial.Recovering?"Resetting":trial.Ready?"Enabled":"Starting"):"Paused";
        health.Text=startPending?"Checking touchpad and session. Click Starting to pause.":!running?"Connect your pad":pads.Count!=1?"Requires one compatible pad":!watching?"Session alerts unavailable":live && trial.Recovering?"Release the key, slide once and lift":live?"Hold "+KeyName(saved.Key)+" • Esc to pause":trial?.Done==true?trial.Status.Split('|')[0].Trim():!eligible?"Slide one finger and lift":"Touchpad ready";
        trialInfo.Text=trial?.Status??"Waiting for activation";
        revert.Visibility=dirty?Visibility.Visible:Visibility.Collapsed;
        live|=startPending;
        save.IsEnabled=!live && !practicing && !capturing && !store.Locked && (dirty || !saved.Welcomed);
        revert.IsEnabled=!live && dirty;
        ratio.IsEnabled=!live && manual;edge.IsEnabled=emergency.IsEnabled=!live;
        shortcutsPage.IsEnabled=padOptions.IsEnabled=gesturePage.IsEnabled=generalPage.IsEnabled=!live;
        if(pauseItem!=null){
            pauseItem.Enabled=live || startPending;
            string tip=startPending || live && !trial.Ready?"Rimpad - Starting":live && trial.Recovering?"Rimpad - Release key, slide once and lift":live?"Rimpad - Enabled":"Rimpad - Paused";
            if(tray.Text!=tip)tray.Text=tip;
        }
        if(practicing && Environment.TickCount64-practiceStart>15000){EndPractice();practiceStatus.Text="Timed out. Start again.";}
    }
    void ApplyDraft(){
        if(trial!=null && !trial.Done || practicing || capturing)return;
        draft.Validate();draft.Welcomed=true;
        bool update=saved.Startup!=draft.Startup;
        if(draft.Startup && (update || string.IsNullOrEmpty(draft.StartupPad))){
            if(!running || !watching || !eligible || pads.Count!=1 || selected==null || selected.Errors!=0 || selected.WaitingForLift){
                message.Text="Connect one working touchpad, slide and lift once, then Apply.";return;
            }
            draft.StartupPad=PadIdentity(selected);
            update=true;
        }
        if(!draft.Startup)draft.StartupPad="";
        if(update)Startup(draft.Startup);
        try{store.Save(draft);}catch{if(update)Startup(saved.Startup);throw;}
        saved=Preferences.Clone(draft);LoadDraft();message.Text="Saved • Ready to enable";
    }
    static string StartupCommand(string path)=>"\""+path+"\" --startup";
    static bool OwnStartup(string command,string path)=>!string.IsNullOrEmpty(path) &&
        (string.Equals(command,StartupCommand(path),StringComparison.OrdinalIgnoreCase) ||
         string.Equals(command,"\""+path+"\"",StringComparison.OrdinalIgnoreCase));
    static void Startup(bool on){
        using var run=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");

        var path=Environment.GetEnvironmentVariable("RIMPAD_LAUNCHER");
        if(!on){if(OwnStartup(run.GetValue("Rimpad") as string,path))run.DeleteValue("Rimpad",false);return;}
        if(!File.Exists(path) || StartupCommand(path).Length>=260)throw new IOException("Run the packaged EXE from a permanent local folder.");
        run.SetValue("Rimpad",StartupCommand(path),RegistryValueKind.String);
    }
    Forms.NotifyIcon tray;
    Forms.ToolStripMenuItem pauseItem;
    void Restore(){SyncTheme();Show();WindowState=WindowState.Normal;Activate();}
    void Quit(){quitting=true;Close();}

    void MakeTray(){
        try{
            using var stream=typeof(Probe).Assembly.GetManifestResourceStream("Rimpad.ico");
            using var icon=new System.Drawing.Icon(stream,Forms.SystemInformation.SmallIconSize);
            tray=new Forms.NotifyIcon{Text="Rimpad",Icon=(System.Drawing.Icon)icon.Clone(),ContextMenuStrip=new Forms.ContextMenuStrip()};
            tray.ContextMenuStrip.Items.Add("Settings",null,(_,_)=>Restore());
            pauseItem=new Forms.ToolStripMenuItem("Pause",null,(_,_)=>{resumeOnUnlock=startPending=false;trial?.Stop("Paused");});
            tray.ContextMenuStrip.Items.Add(pauseItem);
            tray.ContextMenuStrip.Items.Add("Quit",null,(_,_)=>Dispatcher.BeginInvoke(new Action(Quit)));
            tray.DoubleClick+=(_,_)=>Restore();tray.Visible=production;
        }catch(Exception e){DisposeTray();message.Text="Tray unavailable. "+e.Message;}
    }
    void DisposeTray(){if(tray==null)return;tray.Visible=false;tray.ContextMenuStrip?.Dispose();tray.Icon?.Dispose();tray.Dispose();tray=null;pauseItem=null;}
}
