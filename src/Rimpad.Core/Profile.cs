using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

record Binding(Command Kind,string Target=""){
    public string Label()=>Kind switch{
        Command.Playback=>"Play / pause",Command.TaskView=>"Task View",
        Command.File=>Path.GetFileNameWithoutExtension(Target),Command.Chord=>"Ctrl + "+Target,
        Command.None=>"Off",_=>Kind.ToString()};
    public void Validate(){
        if(!Enum.IsDefined(Kind) || Target==null)throw new InvalidDataException("Unknown action");
        if(Kind==Command.File){
            if(Target.Length is <4 or >500 || !Path.IsPathFullyQualified(Target) || !char.IsAsciiLetter(Target[0]) ||
                Target[1]!=':' || Target[2]!='\\' || Target.IndexOf(':',2)>=0 || Target.IndexOfAny(Path.GetInvalidPathChars())>=0 ||
                Path.GetFullPath(Target)!=Target || !new[]{".exe",".pdf",".txt",".docx",".xlsx",".pptx",".png",".jpg",".md"}.Contains(Path.GetExtension(Target),StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException("Choose a local application or supported document");
        }else if(Kind==Command.Chord){
            if(Target.Length!=1 || Target[0]<'A' || Target[0]>'Z')throw new InvalidDataException("Choose A through Z");
        }else if(Target!="")throw new InvalidDataException("Unexpected action argument");
    }
}
record Pattern(string Name,bool Enabled,Binding Action,List<Pt[]> Examples);
sealed class Profile {
    public int Version{get;set;}=1;
    public double Edge{get;set;}=.12;
    public double Aspect{get;set;}=1.55;
    public bool Automatic{get;set;}=true;
    public int Disabled{get;set;}
    public double Sensitivity{get;set;}=1;
    public int Seek{get;set;}=5;
    // Old profiles included a key preference. Accept it on read, omit it on save.
    [System.Text.Json.Serialization.JsonPropertyName("key")]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? LegacyKey{get=>null;set{}}
    public int Emergency{get;set;}=122;
    public bool Startup{get;set;}
    public string StartupPad{get;set;}="";
    public bool Welcomed{get;set;}
    public Binding[] Buttons{get;set;}=new Binding[]{new(Command.Notes),new(Command.Screenshot),new(Command.Desktop),new(Command.Playback),new(Command.Mute)};
    public List<Pattern> Gestures{get;set;}=new(){
        new("Circle",true,new(Command.TaskView),new()),new("Tick",true,new(Command.Screenshot),new()),new("Z",false,new(Command.Notes),new())};
    public const int RightCtrl=0xA3;
    public Calibration Config(double aspect)=>new(aspect,Edge,Disabled:Disabled,Gain:Sensitivity,Step:Seek);
    public void Validate(){
        Config(Aspect).Validate();
        if(Version!=1 || Emergency is not (121 or 122) || Buttons?.Length!=5 || Gestures==null || Gestures.Count is <3 or >15)
            throw new InvalidDataException("Invalid setting or shortcut");
        foreach(var b in Buttons)(b??throw new InvalidDataException()).Validate();
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"Unknown"};
        for(int i=0;i<Gestures.Count;i++){
            var g=Gestures[i];
            if(g==null || string.IsNullOrWhiteSpace(g.Name) || g.Name.Length>24 || g.Name.Any(char.IsControl) || !names.Add(g.Name) ||
                g.Action==null || g.Examples==null || (i<3?(g.Name!=new[]{"Circle","Tick","Z"}[i] || g.Examples.Count!=0):g.Examples.Count is <3 or >10))
                throw new InvalidDataException("Check gesture names and examples");
            g.Action.Validate();
            foreach(var path in g.Examples)if(path?.Length!=64 || path.Any(p=>!double.IsFinite(p.X)||!double.IsFinite(p.Y)||Math.Abs(p.X)>1.01||Math.Abs(p.Y)>1.01)
                || path.Max(p=>Math.Max(Math.Abs(p.X),Math.Abs(p.Y)))<.45)throw new InvalidDataException("Invalid gesture");
        }
    }
}
sealed class Preferences {
    static readonly JsonSerializerOptions options=new(){
        PropertyNamingPolicy=JsonNamingPolicy.CamelCase,WriteIndented=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        Converters={new JsonStringEnumConverter(null,false)}};
    readonly string path;
    string snapshot;
    public string Notice="";
    public bool Locked;
    public Preferences(string folder){path=Path.Combine(folder,"settings.json");}
    public static Profile Clone(Profile p)=>JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(p,options),options);
    public Profile Load(){
        snapshot=null;
        if(!File.Exists(path))return new();
        try{
            if(new FileInfo(path).Length>2000000){Locked=true;Notice="Settings too large. Original file retained.";return new();}
            string raw=File.ReadAllText(path);
            using var doc=JsonDocument.Parse(raw);
            if(doc.RootElement.ValueKind!=JsonValueKind.Object || !doc.RootElement.TryGetProperty("version",out var v) || !v.TryGetInt32(out int version))throw new InvalidDataException();
            if(version>1){Locked=true;Notice="Newer settings found. Saving disabled.";return new();}
            if(version!=1)throw new InvalidDataException();
            var p=JsonSerializer.Deserialize<Profile>(raw,options);
            p.Validate();snapshot=raw;return p;
        }catch(Exception e) when(e is JsonException or InvalidDataException or ArgumentException or InvalidOperationException){
            File.Move(path,path+".corrupt-"+Guid.NewGuid().ToString("N"));
            var p=new Profile();Save(p);Notice="Damaged settings backed up. Defaults restored.";return p;
        }
    }
    public void Save(Profile p){
        if(Locked)throw new InvalidOperationException("Settings are read-only.");
        p.Validate();
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        var json=JsonSerializer.Serialize(p,options);
        try{
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                f.Write(System.Text.Encoding.UTF8.GetBytes(json));f.Flush(true);
            }
            if(snapshot!=null){
                if(!File.Exists(path) || new FileInfo(path).Length>2000000 || File.ReadAllText(path)!=snapshot)
                    throw new IOException("Settings changed in another session. Restart before saving.");
                File.Replace(tmp,path,path+".bak");
            }else File.Move(tmp,path);
            snapshot=json;
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
