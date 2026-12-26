using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.IO;

class Frames {
    public List<Finger> Current=new();
    public int Total,Active,Multi,Lifts;
    public long Last=-1;
    int expected;
    long start;
    List<Finger> partial=new();
    public void Reset(){expected=0;partial.Clear();Current.Clear();Last=-1;}
    public bool Expire(long t){
        if(expected!=0 && t-start>40){Reset();return true;}
        if(Last>=0 && t-Last>350){Current.Clear();Last=-1;}
        return false;
    }
    public int Begin(int n,long t){
        if(n<0 || n>32 || (n==0 && (expected==0 || t-start>40 || t<start))){
            Reset();throw new InvalidDataException("Invalid count or orphan continuation");
        }
        if(n>0){partial.Clear();expected=n;start=t;}
        return expected-partial.Count;
    }
    public void Add(Finger p,long t){
        if(expected==0 || partial.Any(f=>f.Id==p.Id) || !(p.X>=0 && p.Y>=0 && p.X<=1 && p.Y<=1)){
            Reset();throw new InvalidDataException("Invalid point or repeated contact ID");
        }
        partial.Add(p);
        if(partial.Count!=expected)return;
        Current=partial;partial=new();expected=0;Total++;Last=t;
        int down=Current.Count(f=>f.Tip);
        if(down>0)Active++;
        if(down>1)Multi++;
        Lifts+=Current.Count(f=>!f.Tip);
    }
    public bool Pending=>expected>0;
}

static class Win {
    [StructLayout(LayoutKind.Sequential)] public struct Reg { public ushort Page,Usage; public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)] public struct Entry { public IntPtr Handle;public uint Type; }
    [DllImport("user32.dll",SetLastError=true)] public static extern bool RegisterRawInputDevices(Reg[] r,uint n,uint size);
    [DllImport("user32.dll",SetLastError=true)] public static extern uint GetRawInputDeviceList([Out] Entry[] a,ref uint n,uint size);
    [DllImport("user32.dll",SetLastError=true)] public static extern uint GetRawInputDeviceInfoW(IntPtr h,uint what,[In,Out] byte[] b,ref uint n);
    [DllImport("user32.dll",SetLastError=true)] public static extern uint GetRawInputData(IntPtr h,uint what,[Out] byte[] b,ref uint n,uint header);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    [DllImport("hid.dll")] public static extern int HidP_GetCaps(byte[] d,[Out] byte[] caps);
    [DllImport("hid.dll")] public static extern int HidP_GetValueCaps(int type,[Out] byte[] b,ref ushort count,byte[] d);
    [DllImport("hid.dll")] public static extern int HidP_GetButtonCaps(int type,[Out] byte[] b,ref ushort count,byte[] d);
    [DllImport("hid.dll")] public static extern int HidP_GetUsageValue(int type,ushort page,ushort link,ushort usage,out uint v,byte[] d,byte[] r,uint size);
    [DllImport("hid.dll")] public static extern int HidP_GetUsages(int type,ushort page,ushort link,[Out] ushort[] list,ref uint count,byte[] d,byte[] r,uint size);
    public static ushort U(byte[] b,int i)=>BitConverter.ToUInt16(b,i);
    public static int I(byte[] b,int i)=>BitConverter.ToInt32(b,i);
    public static void Check(int code){if(code!=0x110000) throw new InvalidDataException("HID status 0x"+code.ToString("X8"));}
    public static Exception Error()=>new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    public static bool Register(IntPtr h)=>RegisterRawInputDevices(new[]{new Reg{Page=13,Usage=5,Flags=h==IntPtr.Zero?1u:0x2100u,Target=h}},1,(uint)Marshal.SizeOf<Reg>());
    public static IEnumerable<Entry> Devices(){
        uint n=0,s=(uint)Marshal.SizeOf<Entry>();
        if(GetRawInputDeviceList(null,ref n,s)!=0 || n>8192)throw Error();
        Entry[] a=new Entry[n];
        uint used=GetRawInputDeviceList(a,ref n,s);
        if(used>a.Length)throw Error();
        return a.Take((int)used).Where(e=>e.Type==2);
    }
    public static byte[] Descriptor(IntPtr h,out string name){
        name="";uint n=32;byte[] info=new byte[32];info[0]=32;
        if(GetRawInputDeviceInfoW(h,0x2000000b,info,ref n)==uint.MaxValue)throw Error();
        if(U(info,20)!=13 || U(info,22)!=5)return null;
        name=$"VID {I(info,8):X4}  PID {I(info,12):X4}";
        n=0;if(GetRawInputDeviceInfoW(h,0x20000005,null,ref n)!=0 || n<1 || n>1048576)throw Error();
        var d=new byte[n];if(GetRawInputDeviceInfoW(h,0x20000005,d,ref n)!=d.Length)throw Error();
        return d;
    }
    public static byte[] Packet(IntPtr param){
        uint n=0;
        if(GetRawInputData(param,0x10000003,null,ref n,24)!=0 || n<33 || n>1048576)throw Error();
        byte[] b=new byte[n];
        if(GetRawInputData(param,0x10000003,b,ref n,24)!=b.Length)throw Error();
        return b;
    }
    public static IEnumerable<byte[]> Split(byte[] b){
        if(b.Length<33 || I(b,0)!=2 || I(b,4)!=b.Length)throw new InvalidDataException("Invalid RAWINPUT header");
        int size=I(b,24),count=I(b,28);
        if(size<1 || size>65535 || count<1 || count>512 || (long)size*count>b.Length-32)throw new InvalidDataException("Invalid HID packet length");
        for(int i=0;i<count;i++)yield return b.AsSpan(32+i*size,size).ToArray();
    }
}

record Field(ushort Page,byte Report,ushort Link,ushort First,ushort End,bool Button,int Bits,int Min,int Max,int Units,int Exp,int PhysicalMin,int PhysicalMax){
    public bool Has(int page,int usage)=>Page==page && usage>=First && usage<=End;
    public int Signed(uint v){
        if(Bits<1 || Bits>32)throw new InvalidDataException("Unsupported field width");
        int value=Min<0 ? (int)(v<<(32-Bits))>>(32-Bits) : checked((int)v);
        if(value<Min || value>Max)throw new InvalidDataException("Value outside logical bounds");
        return value;
    }
    public double Scale(int v)=>Max>Min && v>=Min && v<=Max ? (v-(double)Min)/(Max-(double)Min):throw new InvalidDataException("Invalid axis range");
    public double Length(){
        int exp=Exp&15;if(exp>7)exp-=16;
        return (PhysicalMax-(double)PhysicalMin)*Math.Pow(10,exp)*(Units==17?10:Units==19?25.4:0);
    }
}
class Pad {
    public readonly Frames State=new();
    public readonly string Details;
    public readonly byte[] Descriptor;
    public readonly HashSet<byte> Seen=new();
    readonly List<Field> fields=new();
    readonly int size;
    public double Ratio;
    public int Reports,Errors,Filtered;
    public bool WaitingForLift{get;private set;}
    void FilterTouch(){
        Filtered++;WaitingForLift=true;
        State.Reset();
    }
    public string LastError="";
    public Pad(byte[] d,string name){
        Descriptor=d;
        byte[] caps=new byte[64];Win.Check(Win.HidP_GetCaps(d,caps));
        if(Win.U(caps,0)!=5 || Win.U(caps,2)!=13)throw new InvalidDataException("Not a touchpad");
        size=Win.U(caps,4);
        foreach(bool button in new[]{false,true}){
            ushort n=Win.U(caps,button?46:48);
            if(n==0)continue;
            byte[] b=new byte[n*72];
            Win.Check(button?Win.HidP_GetButtonCaps(0,b,ref n,d):Win.HidP_GetValueCaps(0,b,ref n,d));
            for(int i=0;i<n*72;i+=72){
                ushort first=Win.U(b,i+56);
                fields.Add(new(Win.U(b,i),b[i+2],Win.U(b,i+6),first,b[i+12]!=0?Win.U(b,i+58):first,button,Win.U(b,i+18),Win.I(b,i+40),Win.I(b,i+44),Win.I(b,i+36),Win.I(b,i+32),Win.I(b,i+48),Win.I(b,i+52)));
            }
        }
        var x=fields.FirstOrDefault(f=>f.Has(1,48));var y=fields.FirstOrDefault(f=>f.Has(1,49));
        if(x!=null && y!=null && x.Length() is >=30 and <=400 && y.Length() is >=20 and <=300)Ratio=x.Length()/y.Length();
        Details=$"{name}   •   {size} bytes/report   •   {Win.U(caps,44)} collections\n"+
          string.Join("\n",fields.Take(128).Select(f=>$"ID {f.Report}   link {f.Link}   {f.Page:X2}/{f.First:X2}-{f.End:X2}   "+(f.Button?"switch":$"{f.Min}…{f.Max}   {f.Bits} bits")));
    }
    public void Fail(string msg){Errors++;LastError=msg;State.Reset();}
    public void Parse(byte[] r,long time){
        Reports++;
        try{
            if(r.Length!=size)throw new InvalidDataException("Unexpected report size");
            Seen.Add(r[0]);
            var layout=fields.Where(f=>f.Report==r[0]).ToList();
            Field Find(int page,int usage,int link=-1)=>layout.FirstOrDefault(f=>f.Has(page,usage) && (link<0 || f.Link==link));
            int Read(Field f,ushort usage){
                if(f==null)throw new InvalidDataException($"Missing usage {usage:X2}");
                if(f.Button){
                    var list=new ushort[128];uint n=128;
                    Win.Check(Win.HidP_GetUsages(0,f.Page,f.Link,list,ref n,Descriptor,r,(uint)size));
                    return Array.IndexOf(list,usage,0,(int)n)>=0?1:0;
                }
                Win.Check(Win.HidP_GetUsageValue(0,f.Page,f.Link,usage,out uint v,Descriptor,r,(uint)size));
                return f.Signed(v);
            }
            var links=layout.Where(f=>f.Has(13,81)).Select(f=>f.Link).Distinct().OrderBy(l=>l).ToArray();
            if(links.Length==0)throw new InvalidDataException("Report has no contact IDs");
            var count=Find(13,84);
            int n=count!=null?Read(count,84):links.Length==1?1:throw new InvalidDataException("Missing contact count");
            if(n==0 && !State.Pending){State.Reset();return;}
            if(State.Expire(time) || n>0 && State.Pending)Fail("Incomplete frame");
            int remaining=State.Begin(n,time);
            foreach(var link in links.Take(remaining)){
                var x=Find(1,48,link);var y=Find(1,49,link);
                var confidence=Find(13,71,link);
                if(confidence!=null && Read(confidence,71)==0){FilterTouch();return;}
                int id=Read(Find(13,81,link),81);
                bool tip=Read(Find(13,66,link),66)!=0;
                int xv=Read(x,48),yv=Read(y,49);
                State.Add(new(id,x.Scale(xv),y.Scale(yv),tip),time);
                if(!State.Pending && !State.Current.Any(point=>point.Tip))WaitingForLift=false;
            }
        }catch(Exception ex){Fail(ex.Message);}
    }
}
