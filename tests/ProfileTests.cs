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
        var hidden=new Probe();
        bool shown=false;hidden.IsVisibleChanged+=(_,_)=>shown|=hidden.IsVisible;
        check(hidden.BeginTraySession() && hidden.hwnd!=IntPtr.Zero && hidden.tray!=null && !shown && !hidden.IsVisible,"hidden window has handle and tray without showing");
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
        check(Icon.Width>=128,"settings icon uses high resolution source");
        check(Icon!=null,"window icon from embedded resource");
        MakeTray();
        check(tray!=null && tray.ContextMenuStrip.Items.Count==3 && !tray.Visible,"tray icon and menu constructed offscreen");
        DisposeTray();
        check(tray==null && pauseItem==null,"tray resources disposed");
        DrawMap(380,240,Preview.Ready);
        for(int i=0;i<5;i++){
            Switch(i);UpdateLayout();
            check(body.Content!=null && body.ViewportWidth>0,"settings page "+i);
            if(Environment.GetEnvironmentVariable("RIMPAD_RENDER_TEST")=="1"){
                var bitmap=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
                bitmap.Render((Visual)Content);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                using var f=File.Create(Path.Combine(AppContext.BaseDirectory,"screen"+i+".png"));png.Save(f);
            }
        }
        Switch(0);LoadDraft();LoadDraft();check(!dirty && !practicing,"reset editor and pages");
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
