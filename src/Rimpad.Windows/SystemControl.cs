using System;
using System.Management;
using System.Runtime.InteropServices;
sealed partial class SystemControl:IAction {
    const string Library="RimpadNative.dll";
    internal delegate int Guard();
    [DllImport(Library)] internal static extern long SeekTarget(long origin,int seconds,long lo,long hi);
    [DllImport(Library)] static extern int BeginControl(int media,out IntPtr target,out int value);
    [DllImport(Library)] static extern int ApplyControl(IntPtr target,int value,Guard valid,out int actual);
    [DllImport(Library)] static extern void EndControl(IntPtr target);
    [DllImport("combase.dll")] static extern int RoInitialize(int mode);
    [DllImport("combase.dll")] static extern void RoUninitialize();
    bool initialized;
    IntPtr handle;
    string display;
    byte[] levels;
    int last;
    internal static int Nearest(int requested,byte[] choices){
        int value=Math.Clamp(requested,0,100),best=value,distance=int.MaxValue;
        if(choices!=null)foreach(byte n in choices){
            int diff=Math.Abs(n-value);
            if(n<=100 && diff<distance){distance=diff;best=n;}
        }
        return best;
    }
    static ActionResult Error(string stage,uint code)=>new(Outcome.Failed,0,$"Brightness {stage}  0x{code:X8}");
    static ActionResult Error(string stage,Exception e)=>Error(stage,unchecked((uint)(e is ManagementException m?(int)m.ErrorCode:e.HResult)));
    internal static ActionResult Verify(int target,object status,Func<int?> read,Func<bool> valid,Action delay){
        if(status!=null && status!=DBNull.Value){
            uint code=status is int n?unchecked((uint)n):Convert.ToUInt32(status);
            if(code!=0)return Error("set",code);
        }
        int seen=-1;
        for(int i=0;i<4;i++){
            if(i>0)delay();
            if(!valid())return new(Outcome.Changed);
            int? value=read();
            if(!value.HasValue || !valid())return new(Outcome.Changed);
            seen=value.Value;
            if(seen==target)return new(Outcome.Success,seen);
        }
        return new(Outcome.Failed,seen,$"Brightness {seen}% / requested {target}%");
    }
    static ManagementObject Find(string type,string id=null){
        using var query=new ManagementObjectSearcher(@"root\wmi","SELECT * FROM "+type+" WHERE Active=TRUE");
        query.Options.Timeout=TimeSpan.FromMilliseconds(750);
        using var list=query.Get();
        if(list.Count!=1)return null;
        foreach(ManagementObject item in list){
            if(id==null || id==(string)item["InstanceName"])return item;
            item.Dispose();
        }
        return null;
    }
    public ActionResult Open(Zone z){
        if(z is Zone.Right or Zone.Bottom){
            initialized=RoInitialize(1)>=0;
            if(!initialized)return new(Outcome.Failed);
            int code=BeginControl(z==Zone.Bottom?1:0,out handle,out int initial);
            return new((Outcome)code,initial);
        }
        if(z!=Zone.Left)return new(Outcome.Unsupported);
        try{
            using var p=Find("WmiMonitorBrightness");
            if(p==null)return new(Outcome.Unsupported);
            display=(string)p["InstanceName"];
            using var writer=Find("WmiMonitorBrightnessMethods",display);
            if(writer==null || string.IsNullOrEmpty(display))return new(Outcome.Unsupported);
            levels=p["Level"] as byte[];
            last=(byte)p["CurrentBrightness"];
            return new(Outcome.Success,last);
        }catch(ManagementException e) when(e.ErrorCode is ManagementStatus.InvalidClass or ManagementStatus.NotSupported or ManagementStatus.NotFound){return new(Outcome.Unsupported);}
        catch(Exception e){return Error("open",e);}
    }
    public ActionResult Apply(int value,Func<bool> current){
        if(handle!=IntPtr.Zero){
            int code=ApplyControl(handle,value,()=>current()?1:0,out int actual);
            return new((Outcome)code,actual);
        }
        if(display==null)return new(Outcome.Unsupported);
        string stage="bind";
        try{
            int target=Nearest(value,levels);
            if(!current())return new(Outcome.Changed);
            if(target==last)return new(Outcome.Success,last);
            using var m=Find("WmiMonitorBrightnessMethods",display);
            if(m==null)return new(Outcome.Changed);
            using var input=m.GetMethodParameters("WmiSetBrightness");
            input["Timeout"]=1u;input["Brightness"]=(byte)target;
            if(!current())return new(Outcome.Changed);
            stage="set";
            using var output=m.InvokeMethod("WmiSetBrightness",input,new InvokeMethodOptions{Timeout=TimeSpan.FromMilliseconds(750)});
            object status=null;
            if(output!=null)foreach(PropertyData field in output.Properties)
                if(string.Equals(field.Name,"ReturnValue",StringComparison.OrdinalIgnoreCase))status=field.Value;
            stage="read";
            var result=Verify(target,status,()=>{
                using var p=Find("WmiMonitorBrightness",display);
                return p==null?null:(byte)p["CurrentBrightness"];
            },current,()=>System.Threading.Thread.Sleep(50));
            if(result.State==Outcome.Success)last=result.Value;
            return result;
        }catch(Exception e){return Error(stage,e);}
    }
    public void Dispose(){if(handle!=IntPtr.Zero){EndControl(handle);handle=IntPtr.Zero;}if(initialized){RoUninitialize();initialized=false;}}
}

