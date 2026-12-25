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
        var v=Label(text,size,Brushes.White);v.FontWeight=FontWeights.SemiBold;v.Margin=new Thickness(0,12,0,8);return v;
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
        var box=new CheckBox{Content=text,IsChecked=on,Foreground=Brushes.White,Margin=new Thickness(0,8,18,8),FontSize=14};
        box.Click+=(_,_)=>set(box.IsChecked==true);return box;
    }
    void Change(){if(loading)return;dirty=true;drawn=null;message.Text="Unsaved changes • Apply to use them";}
    void Switch(int index){
        EndPractice();capturing=false;
        if(capture!=null)capture.Content=KeyName(draft.Key)+"  •  Change";
        page=index;
        body.Content=new[]{padPage,gesturePage,generalPage,toolsPage,aboutPage}[index];
        body.ScrollToTop();
        for(int i=0;i<nav.Children.Count;i++){
            var b=(Button)nav.Children[i];b.Background=i==page?Mint:Card;b.Foreground=i==page?Ink:Brushes.White;
        }
        Resize();
    }
    void BuildStudio(){
        using(var logo=typeof(Probe).Assembly.GetManifestResourceStream("Rimpad.ico")){
            var images=new System.Windows.Media.Imaging.IconBitmapDecoder(logo,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            Icon=images.Frames.OrderByDescending(frame=>frame.PixelWidth).First();
        }
        Title="Rimpad  •  Settings";Width=Math.Min(960,SystemParameters.WorkArea.Width*.96);Height=Math.Min(820,SystemParameters.WorkArea.Height*.94);
        MinWidth=660;MinHeight=490;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Ink;Foreground=Brushes.White;FontFamily=new FontFamily("Segoe UI");UseLayoutRounding=true;
        if(production)try{saved=store.Load();saved.Startup=OwnStartup(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run","Rimpad",null) as string,Environment.GetEnvironmentVariable("RIMPAD_LAUNCHER"));}catch(Exception ex){store.Locked=true;store.Notice="Settings unavailable. "+ex.Message;}
        var root=new DockPanel{Background=Ink};Content=root;
        var side=new StackPanel{Width=176,Margin=new Thickness(14,18,8,0)};
        DockPanel.SetDock(side,Dock.Left);root.Children.Add(side);
        side.Children.Add(Label(" R I M P A D",23,Mint));
        side.Children.Add(Label("  TOUCHPAD    /    08",11,Quiet));
        side.Children.Add(nav);nav.Margin=new Thickness(0,22,0,12);
        foreach(var name in new[]{"Pad","Gestures","General","Diagnostics","About"}){
            int i=nav.Children.Count;var btn=ActionButton(name,()=>Switch(i));btn.HorizontalContentAlignment=HorizontalAlignment.Left;nav.Children.Add(btn);
        }
        side.Children.Add(mode);side.Children.Add(health);
        side.Children.Add(toggle=ActionButton("Enable",Toggle,true));
        side.Children.Add(start=ActionButton("Connect",()=>{if(running)Stop();else Start();}));
        side.Children.Add(ActionButton("Quit",Quit));
        var foot=new DockPanel{Margin=new Thickness(20,6,16,14)};
        DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);
        var actions=Row(revert=ActionButton("Discard",()=>{LoadDraft();message.Text="Changes discarded";}),save=ActionButton("Apply",ApplyDraft,true));
        DockPanel.SetDock(actions,Dock.Right);foot.Children.Add(actions);foot.Children.Add(message);root.Children.Add(body);
        record=ActionButton("Record 10 s",()=>{if(recording)EndRecording();else{Clear();recording=true;began=Environment.TickCount64;record.Content="End recording";}});
        replay=ActionButton("Replay",Replay);clear=ActionButton("Delete sample",Clear);
        foreach(var v in new UIElement[]{Header("Diagnostics",28),Label("Optional raw samples stay in memory. Replay never runs actions.",14,Quiet),Row(record,replay,clear),trialInfo,status,position,stats,info,details})toolsPage.Children.Add(v);
        aboutPage.Children.Add(Header("Rimpad",30));
        aboutPage.Children.Add(Box(Header("Version 0.8.0-preview.2  •  Windows x64",17),Label("Preview build   /   .NET 10 Desktop\nSettings are stored locally in %AppData%\\Rimpad. No telemetry or network access.",14,Quiet)));
        aboutPage.Children.Add(Header("Getting started"));
        aboutPage.Children.Add(Guide());
        edge.ValueChanged+=(_,_)=>{draft.Edge=edge.Value;edgeLabel.Text=$"Edge width   {edge.Value:P0}    ";Change();};
        ratio.ValueChanged+=(_,_)=>{draft.Aspect=ratio.Value;Resize();Change();};
        emergency.SelectionChanged+=(_,_)=>{draft.Emergency=emergency.SelectedIndex==0?122:121;Change();};
        SizeChanged+=(_,_)=>Resize();
        PreviewKeyDown+=CaptureKey;
        LoadDraft();message.Text=store.Notice;
        if(production && !saved.Welcomed && !store.Locked){Switch(2);if(store.Notice=="")message.Text="Welcome • Review the guide, then select Apply";}
        if(production)Loaded+=(_,_)=>{if(tray==null){MakeTray();Start();}};
    }
    UIElement Guide()=>Box(Header("Hold, slide, lift",17),Label("Slide once and lift to check your pad, then choose Enable. Hold the activation key before touching. Lift your finger first, then release the key. For Copilot, leave Windows mapped to Right Control.",14,Brushes.White),
        Label("All mice, clicks and scrolling freeze during a hold. Esc or the emergency shortcut pauses Rimpad. Release the key to restore mouse control. Windows gestures can still trigger.",13,Quiet),
        Label("Close to keep Rimpad in the tray. Use Quit to exit. To start enabled in the tray, slide and lift once, turn on Start with Windows in General, then Apply.",13,Quiet));
    void LoadDraft(){
        loading=true;EndPractice();capturing=false;
        draft=Preferences.Clone(saved);
        edge.Value=draft.Edge;ratio.Value=draft.Aspect;manual=!draft.Automatic;emergency.SelectedIndex=draft.Emergency==122?0:1;
        PadSettings();GestureSettings();GeneralSettings();Switch(page);
        dirty=false;loading=false;drawn=null;
    }
    void StudioTick(bool live){
        toggle.Content=live?"Pause":"Enable";
        toggle.IsEnabled=live || watching && running && eligible && pads.Count==1 && !recording && !practicing && !capturing && !dirty && !store.Locked;
        mode.Text=live?"●  Enabled":"○  Paused";
        health.Text=!running?"Connect your pad":pads.Count!=1?"Requires one compatible pad":!watching?"Session alerts unavailable":live?"Hold "+KeyName(saved.Key)+" • Esc to pause":trial?.Done==true?trial.Status.Split('|')[0].Trim():!eligible?"Slide one finger and lift":"Touchpad ready";
        trialInfo.Text=trial?.Status??"Waiting for activation";
        save.IsEnabled=!live && !practicing && !capturing && !store.Locked && (dirty || !saved.Welcomed);
        revert.IsEnabled=!live && dirty;
        ratio.IsEnabled=!live && manual;edge.IsEnabled=emergency.IsEnabled=!live;
        padOptions.IsEnabled=gesturePage.IsEnabled=generalPage.IsEnabled=!live;
        if(pauseItem!=null){
            pauseItem.Enabled=live || startPending;
            string tip=startPending?"Rimpad - Starting":live?"Rimpad • Enabled":"Rimpad • Paused";
            if(tray.Text!=tip)tray.Text=tip;
        }
        if(practicing && Environment.TickCount64-practiceStart>15000){EndPractice();practiceStatus.Text="Timed out. Start again.";}
    }
    void ApplyDraft(){
        if(trial!=null && !trial.Done || practicing || capturing)return;
        draft.Validate();draft.Welcomed=true;
        bool update=saved.Startup!=draft.Startup;
        if(draft.Startup && (update || string.IsNullOrEmpty(draft.StartupPad))){
            if(!running || !watching || !eligible || pads.Count!=1 || selected==null || selected.Errors!=0){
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
    void Restore(){startPending=false;Show();WindowState=WindowState.Normal;Activate();}
    void Quit(){quitting=true;Close();}

    void MakeTray(){
        try{
            using var stream=typeof(Probe).Assembly.GetManifestResourceStream("Rimpad.ico");
            using var icon=new System.Drawing.Icon(stream,Forms.SystemInformation.SmallIconSize);
            tray=new Forms.NotifyIcon{Text="Rimpad",Icon=(System.Drawing.Icon)icon.Clone(),ContextMenuStrip=new Forms.ContextMenuStrip()};
            tray.ContextMenuStrip.Items.Add("Settings",null,(_,_)=>Restore());
            pauseItem=new Forms.ToolStripMenuItem("Pause",null,(_,_)=>{startPending=false;trial?.Stop("Paused");});
            tray.ContextMenuStrip.Items.Add(pauseItem);
            tray.ContextMenuStrip.Items.Add("Quit",null,(_,_)=>Dispatcher.BeginInvoke(new Action(Quit)));
            tray.DoubleClick+=(_,_)=>Restore();tray.Visible=production;
        }catch(Exception e){DisposeTray();message.Text="Tray unavailable. "+e.Message;}
    }
    void DisposeTray(){if(tray==null)return;tray.Visible=false;tray.ContextMenuStrip?.Dispose();tray.Icon?.Dispose();tray.Dispose();tray=null;pauseItem=null;}
}
