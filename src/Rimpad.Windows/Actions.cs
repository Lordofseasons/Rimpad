using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

sealed partial class SystemControl {
    [DllImport(Library)] static extern int ToggleControl(IntPtr target,Guard valid,out int muted);
    public ActionResult ExecuteBinding(Binding b,Func<bool> current){
        b.Validate();
        if(b.Kind==Command.Chord)return Shortcut.Send(b.Kind,current,b.Target[0]);
        if(b.Kind!=Command.File)return Execute(b.Kind,current);
        if(!current() || !File.Exists(b.Target))return new(Outcome.Unsupported);
        var launch=new ProcessStartInfo(b.Target){UseShellExecute=!b.Target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)};
        if(!current())return new(Outcome.Changed);
        using var app=Process.Start(launch);
        return new(Outcome.Success);
    }
    public ActionResult Execute(Command command,Func<bool> current){
        if(!current())return new(Outcome.Changed);
        if(command is Command.Desktop or Command.TaskView)
            return Shortcut.Send(command,current);
        if(command is Command.Mute or Command.Playback){
            initialized=RoInitialize(1)>=0;
            if(!initialized)return new(Outcome.Failed);
            int code=BeginControl(command==Command.Playback?2:0,out handle,out _);
            if(code!=0)return new((Outcome)code);
            code=ToggleControl(handle,()=>current()?1:0,out int muted);
            if(code==0 && command==Command.Mute)return new(Outcome.Success,0,muted!=0?"Muted":"Sound on");
            return new((Outcome)code);
        }
        if(command is not (Command.Notes or Command.Screenshot))return new(Outcome.Unsupported);
        bool snip=command==Command.Screenshot;
        string target=snip?"ms-screenclip:":Path.Combine(Environment.SystemDirectory,"notepad.exe");
        if(!snip && !File.Exists(target))return new(Outcome.Unsupported);
        if(!current())return new(Outcome.Changed);
        try{
            using var app=Process.Start(new ProcessStartInfo(target){UseShellExecute=snip});
            return new(Outcome.Success);
        }catch(Exception e){return new(Outcome.Failed,0,$"{command} failed  0x{e.HResult:X8}");}
    }
}

// x64 INPUT with the KEYBDINPUT union at offset 8.
static class Shortcut {
    [StructLayout(LayoutKind.Explicit,Size=40)]
    internal struct Key {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public ushort vk;
        [FieldOffset(12)] public uint flags;
        [FieldOffset(24)] public UIntPtr tag;
        public Key(ushort code,bool up){
            type=1;vk=code;flags=(up?2u:0u)|(code==91?1u:0u);tag=0x52494D50;
        }
    }
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,Key[] input,int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetCursorPos(out long p);
    static readonly int[] conflicts={1,2,4,5,6,9,16,17,18,27,68,91,92,TrialKeys.F23,160,161,162,163,164,165};
    static bool Clear(){
        if(GetForegroundWindow()==IntPtr.Zero || !GetCursorPos(out _))return false;
        foreach(int k in conflicts)if(GetAsyncKeyState(k)<0)return false;
        return true;
    }
    internal static ActionResult Send(Command command,Func<bool> valid,ushort letter=0)=>
        Run(command,valid,()=>Clear() && (letter==0 || GetAsyncKeyState(letter)>=0),keys=>SendInput((uint)keys.Length,keys,Marshal.SizeOf<Key>()),()=>Thread.Sleep(12),letter);
    internal static ActionResult Run(Command command,Func<bool> valid,Func<bool> clear,Func<Key[],uint> send,Action wait,ushort letter=0){
        if(command is not (Command.Desktop or Command.TaskView) && !(command==Command.Chord && letter>=65 && letter<=90))return new(Outcome.Unsupported);
        ushort mod=(ushort)(command==Command.Chord?17:91);
        ushort vk=(ushort)(command==Command.Chord?letter:command==Command.Desktop?68:9);
        Key[] batch={new(mod,false),new(vk,false),new(vk,true),new(mod,true)};
        for(int i=0;i<30 && valid();i++){
            bool free=clear();
            wait();
            if(!free || !clear())continue;
            if(!valid())return new(Outcome.Changed);
            uint n=send(batch);
            if(n==4)return new(Outcome.Success);
            if(n>0){
                // Only unwind the prefix actually inserted. Never retry the action.
                send(n==2?new[]{batch[2],batch[3]}:new[]{batch[3]});
                return new(Outcome.IncompleteShortcut);
            }
            return new(Outcome.Failed,0,"Shortcut blocked or incomplete");
        }
        return new(Outcome.Changed,0,"Cancelled • release all keys");
    }
}
