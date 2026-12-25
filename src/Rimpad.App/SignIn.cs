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
    bool startPending;
    long startupTime;
    Freeze observed;
    bool BeginTraySession(){
        // Create a message target without calling Show or relying on Loaded.
        new WindowInteropHelper(this).EnsureHandle();
        MakeTray();
        if(tray==null)return false;
        Start();
        startPending=production && running && watching && saved.Startup && saved.Welcomed && !store.Locked;
        startupTime=Environment.TickCount64;
        return true;
    }
    void SignInTick(){
        if(!production)return;
        if(trial!=null && trial.Done && observed!=trial){
            observed=trial;
            if(trial.RequiresManual && saved.Startup){
                try{File.WriteAllText(FaultFile,"Open Settings and enable manually.");}
                catch(Exception){message.Text="Could not save the pause state.";}
            }
        }
        if(!startPending)return;
        if(!running || !watching || trial!=null || dirty || capturing || practicing || recording || IsVisible || failures!=0){
            startPending=false;return;
        }
        long elapsed=Environment.TickCount64-startupTime;
        if(elapsed<1500)return;
        if(pads.Count==0 && elapsed<30000)return;
        startPending=false;
        if(!TrustedStartup(saved,store.Locked,watching,pads.Count,selected==null?null:PadIdentity(selected),
            File.Exists(FaultFile) || selected?.Errors!=0)){
            message.Text="Automatic start paused. Check your touchpad and enable manually.";return;
        }
        // A previously validated device may start listening immediately. Keep the
        // live contact guard intact until a real all-fingers-up frame is seen.
        try{StartControls();}
        catch(Exception e){trial?.Stop("Startup fault");message.Text="Automatic start paused. "+e.Message;}
    }
    void StartControls(){
        indicator??=new Indicator();
        indicator.Clear();
        indicator.Configure(saved);
        trial=new Freeze((uint)saved.Emergency,PostCheck,lifted,saved.Config(aspectValue),saved);
        trial.Start();
    }
}