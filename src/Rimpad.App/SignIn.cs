using System;
using System.IO;
using System.Windows.Interop;
using System.Windows.Threading;

partial class Probe {
    static bool StartupRequest(string[] args)=>args.Length==1 && args[0]=="--startup";
    static bool ShouldRestore(string[] args)=>!StartupRequest(args);
    static string PadIdentity(Pad p)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(p.Details)));
    static bool TrustedStartup(Profile profile,bool locked,bool watching,int count,string device,bool fault)=>
        !locked && !fault && profile.Startup && profile.Welcomed && watching && count==1 &&
        !string.IsNullOrEmpty(device) && profile.StartupPad==device;
    static string FaultFile=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Rimpad","startup-paused");
    // A sign-in may finish after the hook thread is already running.
    // Only a matching local unlock may resume a suspended, unused automatic start.
    const string LockStop="Session changed - Windows locked";
    bool resumeOnUnlock;
    Freeze automaticTrial;
    string sessionEvent="No session notification yet";
    static string SessionName(long code)=>code switch{
        1=>"Console connected",2=>"Console disconnected",3=>"Remote connected",4=>"Remote disconnected",
        5=>"Signed in",6=>"Signed out",7=>"Windows locked",8=>"Windows unlocked",9=>"Remote control changed",
        15=>"Desktop ready",_=>"Windows session event "+code
    };
    static bool SignInNotice(long code)=>code is 1 or 5 or 8 or 15;
    static bool CanResumeLogin(bool pending,bool automatic,bool used,bool hidden,string stop)=>
        hidden && (pending || automatic && !used) && stop==null;
    void SessionNotice(long code){
        sessionEvent=SessionName(code);
        if(SignInNotice(code)){
            if(code==8 && resumeOnUnlock){
                resumeOnUnlock=false;
                if(!IsVisible && !dirty && !recording && !practicing && !capturing &&
                   saved.Startup && saved.Welcomed && !store.Locked &&
                   (trial==null || trial.StopReason==LockStop)){
                    startPending=true;
                    startupTime=lastPadChange=Environment.TickCount64;
                    nextCheck=nextScan=0;
                }
            }
            return;
        }
        bool resume=code==7 && CanResumeLogin(startPending,trial!=null && trial==automaticTrial,
            trial?.HasActivated==true,!IsVisible,trial?.StopReason);
        StopSession("Session changed - "+sessionEvent);
        resumeOnUnlock=resume && (trial==null || trial.StopReason==LockStop && !trial.HasActivated);
    }
    void StopSession(string reason){
        resumeOnUnlock=startPending=false;
        trial?.Stop(reason);
        lifted=eligible=false;
        if(running)Stop();
    }
    bool startPending;
    long startupTime,lastPadChange,nextCheck,nextScan;
    Freeze observed,manualAttempt;
    bool BeginTraySession(){
        new WindowInteropHelper(this).EnsureHandle();
        MakeTray();
        if(tray==null)return false;
        Start();
        startPending=production && saved.Startup && saved.Welcomed && !store.Locked;
        startupTime=lastPadChange=Environment.TickCount64;
        return true;
    }
    static void RecordStop(string path,string why){
        if(Freeze.PersistStop(why))File.WriteAllText(path,why);
    }
    static bool ClearAfterReady(string path,bool manual,bool ready){
        if(!manual || !ready)return false;
        if(File.Exists(path))File.Delete(path);
        return true;
    }
    void ObserveStop(){
        if(!production || trial==null || !trial.Done || observed==trial)return;
        observed=trial;
        if(!dirty)message.Text="Paused. "+trial.StopReason;
        if(saved.Startup){
            try{RecordStop(FaultFile,trial.StopReason);}
            catch(Exception){message.Text="Could not save the pause state.";}
        }
    }
    static bool WaitAtLogin(long elapsed,long stable,bool connected,bool held)=>
        elapsed<30000 && (!connected || held || stable<1500);
    void SignInTick(){
        if(!production)return;
        ObserveStop();
        if(manualAttempt!=null && trial==manualAttempt && trial.Ready){
            manualAttempt=null;
            try{
                ClearAfterReady(FaultFile,true,trial.Ready);
                message.Text=saved.Startup?"Enabled. Automatic sign-in is on.":"Enabled";
            }catch(Exception){message.Text="Enabled now. Could not clear the pause for next sign-in.";}
        }
        if(!startPending)return;
        if(trial!=null && trial.StopReason==LockStop){
            if(!trial.Done){
                if(Environment.TickCount64-startupTime>30000)startPending=false;
                return;
            }
            trial=null;automaticTrial=null;
        }
        if(trial!=null || dirty || capturing || practicing || recording){
            startPending=false;return;
        }
        long now=Environment.TickCount64;
        if(now<nextCheck)return;
        nextCheck=now+250;
        if(File.Exists(FaultFile)){
            startPending=false;
            string why="Previous safety stop";
            try{
                var text=File.ReadAllText(FaultFile).Trim();
                if(text.Length>0 && text.Length<100 && text!="Open Settings and enable manually.")why=text;
            }catch(IOException){}catch(UnauthorizedAccessException){}
            message.Text=why+". Slide and lift, then choose Enable to restore automatic sign-in.";
            return;
        }
        long elapsed=now-startupTime;
        if(elapsed<30000){
            if(!watching)watching=WTSRegisterSessionNotification(hwnd,0);
            if(!running){Start();return;}
            if((pads.Count==0 || failures!=0) && now>=nextScan){nextScan=now+2000;Scan();}
        }
        bool held=Freeze.Busy(saved.Key);
        bool connected=running && watching && pads.Count==1 && failures==0 && selected?.WaitingForLift==false;
        if(WaitAtLogin(elapsed,now-lastPadChange,connected,held))return;
        startPending=false;
        if(!connected || held || now-lastPadChange<1500 ||
           !TrustedStartup(saved,store.Locked,watching,pads.Count,selected==null?null:PadIdentity(selected),
             File.Exists(FaultFile) || selected?.Errors!=0)){
            message.Text=held?Freeze.BusyAtStart:"Check the connected pad and session, then enable manually.";return;
        }
        try{StartControls(false);message.Text="";}
        catch(Exception e){trial?.Stop("Startup fault");message.Text="Automatic start paused. "+e.Message;}
    }
    void StartControls(bool manual){
        indicator??=new Indicator();
        indicator.Clear();
        indicator.Configure(saved);
        trial=new Freeze((uint)saved.Emergency,PostCheck,lifted,saved.Config(aspectValue),saved);
        automaticTrial=manual?null:trial;resumeOnUnlock=false;
        manualAttempt=manual?trial:null;
        trial.Start();
    }
}