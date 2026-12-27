using System;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Controls;

sealed class ReleaseCheck {
    readonly string folder,marker;
    readonly Func<DateTime> now;
    readonly string run=Guid.NewGuid().ToString("N").Substring(0,12);
    DateTime until;
    string csv;
    Task pending=Task.CompletedTask;
    volatile bool failed;
    long previousCpu,previousTick;
    public bool Active=>until>now() && !failed;
    public string Status=>failed?"Report unavailable. Check folder access.":
        Active?"Recording until "+until.ToLocalTime().ToString("g"):"Off";
    public ReleaseCheck(string folder,Func<DateTime> clock){
        this.folder=folder;now=clock;
        marker=Path.Combine(folder,"preview12.until");
        try{
            if(File.Exists(marker) && new FileInfo(marker).Length<32 && long.TryParse(File.ReadAllText(marker),out var ticks)){
                var end=new DateTime(ticks,DateTimeKind.Utc);
                if(end>now() && end<=now().AddHours(48))SetEnd(end);
            }
        }catch{failed=true;}
    }
    void SetEnd(DateTime end){
        until=end;csv=Path.Combine(folder,"Rimpad-12-"+end.Ticks+".csv");
    }
    public void Start(){
        Directory.CreateDirectory(folder);
        var end=now().AddHours(48);
        SetEnd(end);
        using(var file=new StreamWriter(new FileStream(csv,FileMode.CreateNew,FileAccess.Write,FileShare.Read))){
            file.WriteLine("utc,run,uptime_seconds,event,state,settings_visible,process_cpu_seconds,machine_cpu_pct,private_mib,working_mib,handles,completed_lifts");
        }
        try{File.WriteAllText(marker,end.Ticks.ToString(CultureInfo.InvariantCulture));}
        catch{until=default;throw;}
        failed=false;previousTick=0;
    }
    public void Stop(){File.Delete(marker);until=default;}
    public void Sample(string kind,string state,bool visible,int lifts){
        if(!Active)return;
        try{
            using var p=Process.GetCurrentProcess();
            long tick=Environment.TickCount64,cpu=p.TotalProcessorTime.Ticks;
            string pct=previousTick==0 || tick-previousTick<1000?"":
                (100.0*(cpu-previousCpu)/10000/(tick-previousTick)/Environment.ProcessorCount).ToString("F4",CultureInfo.InvariantCulture);
            if(previousTick==0 || tick-previousTick>=1000){previousTick=tick;previousCpu=cpu;}
            var row=FormattableString.Invariant($"{now():O},{run},{tick/1000},{kind},{state},{visible},{cpu/10000000.0:F4},{pct},{p.PrivateMemorySize64/1048576.0:F2},{p.WorkingSet64/1048576.0:F2},{p.HandleCount},{lifts}");
            var path=csv;
            pending=pending.ContinueWith(_=>{
                try{File.AppendAllText(path,row+Environment.NewLine);}
                catch{failed=true;}
            },TaskScheduler.Default);
        }catch{failed=true;}
    }
    public void Flush()=>pending.Wait(1000);
}

partial class Probe {
    static string CheckFolder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Rimpad","Checks");
    ReleaseCheck checkRun;
    TextBlock checkStatus;
    Button checkButton;
    long nextSample;
    string previousState="";
    void SetupChecks(){
        checkRun=new ReleaseCheck(CheckFolder,()=>DateTime.UtcNow);
        checkStatus=Label("",13,Mint);
        checkButton=ActionButton("",()=>{
            if(checkRun.Active){CheckEvent("stop");checkRun.Stop();}
            else{checkRun.Start();CheckEvent("begin");}
            RefreshCheck();
        });
        var folder=ActionButton("Open reports",()=>{
            Directory.CreateDirectory(CheckFolder);
            Process.Start(new ProcessStartInfo(CheckFolder){UseShellExecute=true});
        });
        toolsPage.Children.Insert(1,Box(Header("48-hour stability check",17),
            Label("Optional local CSV with CPU, memory, handles, completed lift counts and session events. Continues after restart. No keystrokes or touch paths.",13,Quiet),
            Row(checkButton,folder),checkStatus));
        RefreshCheck();
    }
    void RefreshCheck(){
        checkStatus.Text=checkRun.Status;
        checkButton.Content=checkRun.Active?"Stop check":"Start 48 h check";
    }
    string CheckState()=>sessionLocked?"locked":suspended?"suspended":startPending?"checking":
        trial==null?"paused":trial.Ready?(trial.Recovering?"recovering":"enabled"):trial.Stopping?"paused":"starting";
    void CheckEvent(string kind){
        if(checkRun?.Active==true)checkRun.Sample(kind,CheckState(),IsVisible,trial?.CompletedLifts??0);
    }
    void CheckTick(){
        if(checkRun==null)return;
        long now=Environment.TickCount64;
        if(now>=nextSample){
            nextSample=now+60000;RefreshCheck();CheckEvent("sample");
        }
        if(!checkRun.Active)return;
        string state=CheckState();
        if(state!=previousState){previousState=state;CheckEvent("state");}
    }
}
