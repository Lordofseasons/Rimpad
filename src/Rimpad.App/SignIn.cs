using System;
using System.IO;
using System.Windows.Interop;
using System.Windows.Threading;

partial class Probe {
    static bool StartupRequest(string[] args)=>args.Length==1 && args[0]=="--startup";
    static bool ShouldRestore(string[] args)=>!StartupRequest(args);
    static string PadIdentity(Pad p)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(p.Details)));
    static bool TrustedStartup(Profile profile,bool locked,bool watching,int count,string device,bool fault,string resumePad=null)=>
        !locked && !fault && (profile.Startup || resumePad!=null) && profile.Welcomed && watching && count==1 &&
        !string.IsNullOrEmpty(device) && (resumePad??profile.StartupPad)==device;
    static string FaultFile=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Rimpad","startup-paused");
    const string LockStop="Session changed - Windows locked";
    const string SleepStop="Session changed - suspended";
    bool resumeOnUnlock,sessionLocked,suspended;
    // Memory only. A manual enable never grants permission for a future sign-in.
    string resumePad,activePad;
    string sessionEvent="No session notification yet";
    static string SessionName(long code)=>code switch{
        1=>"Console connected",2=>"Console disconnected",3=>"Remote connected",4=>"Remote disconnected",
        5=>"Signed in",6=>"Signed out",7=>"Windows locked",8=>"Windows unlocked",9=>"Remote control changed",
        15=>"Desktop ready",_=>"Windows session event "+code
    };
    static bool SignInNotice(long code)=>code is 1 or 5 or 8 or 15;
    static bool SessionStop(string why)=>why==LockStop || why==SleepStop;
    void SuspendControls(string reason){
        // Overlapping lock and suspend notifications must preserve the original decision.
        string expected=resumeOnUnlock || startPending ? resumePad??saved.StartupPad :
            trial?.Ready==true && !trial.Recovering ? activePad : null;
        bool allow=!string.IsNullOrEmpty(expected) && !dirty && !practicing && !recording &&
            !store.Locked && saved.Welcomed && (trial==null || trial.StopReason==null || SessionStop(trial.StopReason));
        StopSession(reason);
        if(allow && (trial==null || SessionStop(trial.StopReason))){
            resumePad=expected;resumeOnUnlock=true;
        }
    }
    void RequestResume(){
        if(!resumeOnUnlock || sessionLocked || suspended)return;
        resumeOnUnlock=false;
        if(dirty || recording || practicing || store.Locked || !saved.Welcomed ||
           string.IsNullOrEmpty(resumePad) || trial!=null && !SessionStop(trial.StopReason))return;
        startPending=true;
        startupTime=lastPadChange=Environment.TickCount64;
        nextCheck=nextScan=0;
    }
    void SessionNotice(long code){
        sessionEvent=SessionName(code);CheckEvent("session-"+code);
        if(code==7){sessionLocked=true;SuspendControls(LockStop);return;}
        if(code==8){sessionLocked=false;suspended=false;RequestResume();return;}
        if(SignInNotice(code))return;
        StopSession("Session changed - "+sessionEvent);
    }
    void PowerNotice(long code){
        sessionEvent="Power event "+code;CheckEvent("power-"+code);
        if(code==4){suspended=true;SuspendControls(SleepStop);return;}
        if(code==18)return; // Background wake is not permission for interactive input.
        if(code==6 || code==7){suspended=false;RequestResume();}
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
        CheckEvent(trial.StopReason==Freeze.EscapePause?"esc":trial.StopReason?.StartsWith("Emergency stop")==true?"emergency":
            Freeze.PersistStop(trial.StopReason)?"fault":"stopped");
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
        if(trial!=null && SessionStop(trial.StopReason)){
            if(!trial.Done){
                if(Environment.TickCount64-startupTime>30000)startPending=false;
                return;
            }
            trial=null;
        }
        if(sessionLocked || suspended || trial!=null || dirty || practicing || recording){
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
        bool held=Freeze.Busy();
        bool connected=running && watching && pads.Count==1 && failures==0 && selected?.WaitingForLift==false;
        if(WaitAtLogin(elapsed,now-lastPadChange,connected,held))return;
        startPending=false;
        if(!connected || held || now-lastPadChange<1500 ||
           !TrustedStartup(saved,store.Locked,watching,pads.Count,selected==null?null:PadIdentity(selected),
             File.Exists(FaultFile) || selected?.Errors!=0,resumePad)){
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
        activePad=PadIdentity(selected);resumePad=null;resumeOnUnlock=false;
        manualAttempt=manual?trial:null;
        trial.Start();
    }
}