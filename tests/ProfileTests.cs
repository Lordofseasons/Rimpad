using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
partial class Probe {
    internal void VerifyStudio(Action<bool,string> check){
        if(production)throw new InvalidOperationException();
        check(StartupCommand(@"C:\My Apps\Rimpad.exe")=="\"C:\\My Apps\\Rimpad.exe\" --startup","startup quotes paths with spaces");
        check(OwnStartup("\"C:\\Apps\\Rimpad.exe\" --startup",@"C:\Apps\Rimpad.exe"),"tray startup command recognized");
        check(!OwnStartup("\"C:\\Apps\\Rimpad.exe\" --test",@"C:\Apps\Rimpad.exe"),"other launch flags not owned");
        check(!ShouldRestore(new[]{"--startup"}) && ShouldRestore(Array.Empty<string>()),"duplicate login stays hidden, manual launch restores");
        var login=new Profile{Welcomed=true,Startup=true,StartupPad="pad"};
        check(TrustedStartup(login,false,true,1,"pad",false),"verified login can enable");
        check(!TrustedStartup(login,false,true,1,"other",false),"changed touchpad stays paused");
        check(!TrustedStartup(login,false,true,1,"pad",true),"unresolved fault prevents automatic enable");
        check(!TrustedStartup(login,false,true,2,"pad",false) && !TrustedStartup(login,false,true,0,"pad",false),"requires one touchpad");
        check(!TrustedStartup(login,true,true,1,"pad",false) && !TrustedStartup(login,false,false,1,"pad",false),"locked settings or missing session guard stay paused");
        login.Startup=false;
        check(!TrustedStartup(login,false,true,1,"pad",false),"sign-in needs explicit startup consent");
        login.Startup=true;login.Welcomed=false;
        check(!TrustedStartup(login,false,true,1,"pad",false),"no auto-enable before onboarding");
        check(WaitAtLogin(2500,2500,true,true),"held modifier delays startup");
        check(WaitAtLogin(5000,100,true,false),"wait for stable pad");
        check(WaitAtLogin(10000,10000,false,false),"wait for late session services");
        check(!WaitAtLogin(30000,1000,false,true),"login retry bounded");
        check(!WaitAtLogin(2000,2000,true,false),"ready login proceeds automatically");
        string pausePath=Path.Combine(Path.GetTempPath(),"Rimpad-pause-"+Guid.NewGuid().ToString("N"));
        try{
            RecordStop(pausePath,Freeze.EscapePause);
            RecordStop(pausePath,"Paused");
            RecordStop(pausePath,Freeze.BusyAtStart);
            check(!File.Exists(pausePath),"ordinary pauses do not block next login");
            File.WriteAllText(pausePath,"Open Settings and enable manually.");
            check(!ClearAfterReady(pausePath,true,false) && File.Exists(pausePath),"keep legacy marker until ready");
            check(ClearAfterReady(pausePath,true,true) && !File.Exists(pausePath),"successful enable restores future logins");
            RecordStop(pausePath,"Emergency stop - paused");
            RecordStop(pausePath,Freeze.EscapePause);
            check(!ClearAfterReady(pausePath,false,true) && File.ReadAllText(pausePath).StartsWith("Emergency"),"emergency stop survives login");
            RecordStop(pausePath,"Keyboard fault");
            check(File.ReadAllText(pausePath)=="Keyboard fault","input fault preserves its reason");
        }finally{File.Delete(pausePath);}
        startPending=true;
        StudioTick(false);
        check(IsVisible && startPending && mode.Text=="Starting" && !padOptions.IsEnabled,"visible settings show startup progress");
        Toggle();StudioTick(false);
        check(!startPending && mode.Text=="Paused" && padOptions.IsEnabled,"explicit pause cancels pending startup");
        var hidden=new Probe();
        bool shown=false;hidden.IsVisibleChanged+=(_,_)=>shown|=hidden.IsVisible;
        check(hidden.BeginTraySession() && hidden.hwnd!=IntPtr.Zero && hidden.tray!=null && !shown && !hidden.IsVisible,"hidden window has handle and tray without showing");
        foreach(int code in new[]{1,5,8,15}){
            hidden.startPending=true;
            hidden.SessionNotice(code);
            check(hidden.startPending && hidden.running,"startup survives "+SessionName(code));
        }
        hidden.saved.Startup=hidden.saved.Welcomed=true;
        hidden.SessionNotice(7);
        check(!hidden.running && !hidden.startPending && hidden.resumeOnUnlock,"lock releases input during login");
        hidden.SessionNotice(15);
        check(!hidden.startPending,"desktop readiness alone cannot unlock");
        hidden.SessionNotice(8);
        check(hidden.startPending && !hidden.running && !hidden.resumeOnUnlock,"unlock schedules a fresh device and safety check");
        hidden.startPending=false;
        hidden.SessionNotice(8);
        check(!hidden.startPending,"duplicate unlock cannot override pause");
        foreach(int code in new[]{2,3,4,6,9,99}){
            hidden.startPending=true;hidden.SessionNotice(code);hidden.SessionNotice(8);
            check(!hidden.startPending && !hidden.resumeOnUnlock,"no restart after session interruption "+code);
        }
        check(CanResumeLogin(false,true,false,true,null),"unused auto-start can recover from login lock");
        check(!CanResumeLogin(false,true,true,true,null),"used session stays stopped after lock");
        check(!CanResumeLogin(false,false,false,true,null),"manual session stays stopped after lock");
        foreach(string why in new[]{"Paused",Freeze.EscapePause,"Emergency stop","Invalid report","Keyboard fault"})
            check(!CanResumeLogin(false,true,false,true,why),"unlock respects "+why);
        var simulated=new Freeze(122,PostCheck,false,new Calibration());
        hidden.automaticTrial=hidden.trial=simulated;
        foreach(int code in new[]{5,15,8,1})hidden.SessionNotice(code);
        check(!simulated.Stopping,"late sign-in events do not stop prepared controls");
        hidden.SessionNotice(7);hidden.SessionNotice(8);
        check(simulated.StopReason==LockStop && hidden.startPending,"lock stops old controls before retry");
        hidden.trial=null;hidden.startPending=false;
        hidden.Quit();
        check(!shown && hidden.tray==null,"hidden quit disposes tray without flashing");
        check(OwnStartup("\"C:\\Apps\\Rimpad.exe\"",@"c:\apps\rimpad.exe"),"installed startup detected");
        check(!OwnStartup("\"C:\\Old\\Rimpad.exe\"",@"C:\Apps\Rimpad.exe") && !OwnStartup(null,null),"foreign startup preserved");
        foreach(bool light in new[]{true,false}){
            var hud=new Indicator(light);
            var samples=new Feedback[]{new("Volume",62),new("Brightness",100),new("Screenshot",-1,1),
                new("Forward   15 s"),new("Back   5 s"),new("Muted"),new("Brightness set  0x80041003"),
                new("Drawing",-1,-1,new[]{new Pt(.2,.5),new Pt(.42,.8),new Pt(.8,.12)}),new("Volume",0)};
            int i=0;
            foreach(var sample in samples){
                hud.Refresh(1,(20,20),sample,i*10);
                hud.UpdateLayout();
                check(hud.Safe && !hud.IsActive && hud.Width==300 && hud.Height==56 && hud.PopupWidth<=300 && hud.PopupHeight<=56 && (sample.Percent<0 || hud.PopupWidth==232),"compact overlay "+light+" / "+i);
                if(Environment.GetEnvironmentVariable("RIMPAD_RENDER_TEST")=="1"){
                    var bitmap=new RenderTargetBitmap((int)hud.PopupWidth*2,(int)hud.PopupHeight*2,192,192,PixelFormats.Pbgra32);
                    bitmap.Render((Visual)hud.Content);
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                    using var f=File.Create(Path.Combine(AppContext.BaseDirectory,"hud"+light+i+".png"));png.Save(f);
                }
                i++;
            }
            hud.Close();
        }
        foreach(var button in new[]{(System.Windows.Controls.Button)nav.Children[2],save}){
            button.ApplyTemplate();
            check(!button.Template.Triggers.OfType<Trigger>().Any(t=>t.Property==UIElement.IsKeyboardFocusedProperty || t.Property==UIElement.IsFocusedProperty),"no persistent click outline on "+button.Content);
            check(button.Focusable && button.IsTabStop && button.FocusVisualStyle!=null,"keyboard focus cues preserved");
        }
        check(Icon.Width>=128,"settings icon uses high resolution source");
        check(Icon!=null,"window icon from embedded resource");
        MakeTray();
        check(tray!=null && tray.ContextMenuStrip.Items.Count==3 && !tray.Visible,"tray icon and menu constructed offscreen");
        DisposeTray();
        check(tray==null && pauseItem==null,"tray resources disposed");
        DrawMap(380,240,Preview.Ready);
        for(int i=0;i<7;i++){
            Switch(i);UpdateLayout();
            if(i==0){PaintPad(Preview.Ready,null,100);UpdateLayout();}
            check(body.Content!=null && body.ViewportWidth>0,"settings page "+i);
            if(Environment.GetEnvironmentVariable("RIMPAD_RENDER_TEST")=="1"){
                var bitmap=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
                bitmap.Render((Visual)Content);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                using var f=File.Create(Path.Combine(AppContext.BaseDirectory,"screen"+i+".png"));png.Save(f);
            }
        }
        Switch(0);UpdateLayout();PaintPad(Preview.Ready,null,101);UpdateLayout();
        check(tiles.Count==9 && mapWidth==plot.ActualWidth && mapHeight==plot.ActualHeight,"map covers actual surface");
        foreach(var tile in tiles.ToArray()){
            tile.button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            check(picked==tile.zone && slotIndex==tile.slot && !dirty,"inspect without executing "+tile.zone+" "+tile.slot);
        }
        SelectZone(Zone.Top,0);
        var picker=(System.Windows.Controls.WrapPanel)inspector.Children[2];
        ((System.Windows.Controls.ComboBox)picker.Children[0]).SelectedIndex=(int)Command.Mute;
        check(dirty && draft.Buttons[0].Kind==Command.Mute && saved.Buttons[0].Kind==Command.Notes,"map edits isolated");
        LoadDraft();SelectZone(null);
        Width=700;UpdateLayout();PaintPad(Preview.Ready,null,100);UpdateLayout();
        check(workbench.Orientation==System.Windows.Controls.Orientation.Vertical && surface.ActualWidth<body.ViewportWidth,"narrow window stacks controls");
        Width=Math.Min(1170,SystemParameters.WorkArea.Width*.96);UpdateLayout();
        Track(new Pt(.35,.4),101);Track(new Pt(.45,.68),130);Track(new Pt(.63,.34),170);
        PaintPad(Preview.Ready,null,180);
        check(stroke.Points.Count==3 && stroke.Points[1].Y==mapHeight*.68,"live trail follows pad");
        foreach(bool light in new[]{true,false}){
            Theme(light);PaintPad(Preview.Ready,null,190);UpdateLayout();
            check((Ink.Color.R>150)==light && (TextInk.Color.R<150)==light && !dirty,"dynamic theme "+light);
            if(Environment.GetEnvironmentVariable("RIMPAD_RENDER_TEST")=="1"){
                var bitmap=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
                bitmap.Render((Visual)Content);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                using var f=File.Create(Path.Combine(AppContext.BaseDirectory,"pad"+light+".png"));png.Save(f);
            }
        }
        for(int i=0;i<750;i++)Track(new Pt(.3+i*.0002,.5),200+i);
        check(trail.Count<=512,"live trail stays bounded");
        PaintPad(Preview.Ready,null,2000);check(stroke.Points.Count==0 && !penDown,"idle erases trail");
        Track(new Pt(.5,.5),2001);Switch(1);check(trail.Count==0,"navigation clears preview");
        SyncTheme();Switch(0);LoadDraft();LoadDraft();check(!dirty && !practicing,"reset editor and pages");
        draft.Edge=.2;Change();StudioTick(false);check(!toggle.IsEnabled && saved.Edge==.12,"unsaved settings isolated");LoadDraft();
        var custom=new Pattern("Angle",true,new(Command.Mute),new());
        practiceStart=Environment.TickCount64;practiceAspect=1.55;
        practiceSafety=new();practiceEngine=new(new Calibration(practiceAspect));training=custom;practicing=true;
        PracticeFrame(new(){new(1,.3,.4,true)},100);
        PracticeFrame(new(){new(1,.3,.7,true)},110);
        PracticeFrame(new(){new(1,.72,.7,false)},120);
        check(custom.Examples.Count==1 && !practicing && trial==null,"practice records one normalized example without live actions");
        LoadDraft();
    }
}
static class ProfileTests {
    public static void Run(Action<bool,string> check){
        foreach(double scale in new[]{1d,1.25,1.5,2}){
            var left=Indicator.Place(-1920,-240,0,800,292,48,scale);
            var right=Indicator.Place(1920,0,4480,1400,232,48,scale);
            check(Math.Abs(2*left.X+left.W+1920)<=1 && left.Y+left.H==800-36*scale
                && Math.Abs(2*right.X+right.W-6400)<=1 && right.Y+right.H==1400-36*scale,"two monitor placement arithmetic "+scale);
        }
        check(Indicator.Place(-600,0,0,150,480,76,2)==(-600,0,600,150),"small monitor work area");
        var dir=Directory.CreateTempSubdirectory("Rimpad-tests-");
        try{
            var store=new Preferences(dir.FullName);
            var file=Path.Combine(dir.FullName,"settings.json");
            var p=store.Load();p.Validate();
            check(p.Emergency==122 && p.Key==0 && !p.Startup && !p.Gestures[2].Enabled,"safe defaults");
            store.Save(p);
            var previous=File.ReadAllText(file);
            p.Edge=.18;p.Sensitivity=1.4;p.Seek=8;p.Key=117;
            p.Buttons[2]=new(Command.Chord,"C");
            Pt[] path={new(.28,.25),new(.28,.73),new(.65,.73)};
            var a=Shapes.Normalize(path,1.55);
            var g=new Pattern("Angle",true,new(Command.Mute),new(){a,a,a});
            p.Gestures.Add(g);store.Save(p);
            check(File.ReadAllText(file+".bak")==previous,"last known good backup");
            File.WriteAllText(file+".partial.tmp","{");
            var loaded=new Preferences(dir.FullName).Load();
            check(loaded.Edge==.18 && loaded.Seek==8 && loaded.Key==117 && loaded.Buttons[2].Target=="C","restart ignores interrupted temp save");
            var m=new Commit(new(Zone.Middle,"",-1,path,true),1.55,()=>true,null,loaded);
            check(m.Map(out _).Kind==Command.Mute,"custom shape after restart");
            loaded.Gestures[3]=g with{Enabled=false};
            check(m.Map(out _).Kind==Command.None,"disabled shape inert");
            var top=new Commit(new(Zone.Top,"",2,null,true),1.55,()=>true,null,loaded);
            check(top.Map(out _).Kind==Command.Chord,"top remap");
            var old=File.ReadAllText(file);
            void Reject(Action<Profile> change,string label){
                var bad=Preferences.Clone(p);change(bad);bool rejected=false;
                try{store.Save(bad);}catch(Exception e) when(e is InvalidDataException or ArgumentException){rejected=true;}
                check(rejected && File.ReadAllText(file)==old,label);
            }
            Reject(b=>b.Gestures[3].Examples.RemoveAt(0),"three examples required");
            Reject(b=>b.Gestures[3]=g with{Name="Circle"},"duplicate gesture");
            Reject(b=>b.Key=123,"F12 reserved");
            Reject(b=>b.Emergency=0,"invalid emergency");
            Reject(b=>b.Sensitivity=5,"invalid sensitivity");
            Reject(b=>b.Seek=0,"invalid seek");
            Reject(b=>b.Buttons[1]=new(Command.File,@"..\app.exe"),"relative path");
            Reject(b=>b.Buttons[1]=new(Command.File,@"C:\demo.cmd"),"shell script");
            Reject(b=>b.Buttons[1]=new(Command.Chord,"CTRL"),"invalid shortcut");
            Reject(b=>b.Buttons[1]=new((Command)99),"invalid action");
            File.WriteAllText(file,"{broken");
            bool conflict=false;try{store.Save(p);}catch(IOException){conflict=true;}
            check(conflict && File.ReadAllText(file)=="{broken","external edit preserved on conflict");
            var clean=store.Load();
            check(clean.Seek==5 && dir.GetFiles("*.corrupt-*").Length==1 && store.Load().Edge==.12,"corrupt settings preserved and reset");
            File.WriteAllText(file,"{\"version\":2,\"future\":true}");store.Load();
            bool blocked=false;try{store.Save(p);}catch(InvalidOperationException){blocked=true;}
            check(blocked && File.ReadAllText(file).Contains("future"),"future schema retained");
            var e=new PadEngine(p.Config(1.55));e.Begin(new(.5,.95),1);e.Move(new(.58,.95),2,true);
            check(e.Offset==8,"configured seek step");
            e.Begin(new(.96,.6),4);e.Move(new(.96,.5),5,true);check(e.Offset==17,"configured gain");
            var keys=new TrialKeys(117);
            check(!keys.Input(117,true,true,false) && !keys.Armed,"injected alternate key ignored");
            check(keys.Input(117,true,false,false) && keys.Input(117,true,false,false) && keys.Epoch==1,"alternate activation no repeat");
            check(!keys.Input(67,true,false,false) && keys.Bypass && !keys.Armed && keys.Input(117,false,false,false),"alternate shortcut bypass");
            check(!keys.Input(117,true,false,true) && !keys.Armed,"alternate modifier conflict");
            Shortcut.Key[] sent=null;
            var r=Shortcut.Run(Command.Chord,()=>true,()=>true,k=>{sent=k;return 4;},()=>{},67);
            check(r.State==Outcome.Success && sent.Select(k=>(int)k.vk).SequenceEqual(new[]{17,67,67,17}),"custom shortcut balanced");
        }finally{foreach(var file in dir.GetFiles())file.Delete();dir.Delete();}
    }
}
