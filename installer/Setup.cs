using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Linq;
using System.Windows.Forms;
using System.Threading;
using System.Diagnostics;
using Microsoft.Win32;
[assembly:AssemblyVersion("0.8.0.12")]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyProduct("Rimpad")]
[assembly:AssemblyCompany("Lordofseasons")]
partial class Setup {
 const string Name="Rimpad", Version="0.8.0-preview.12";
 const string Reg=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Rimpad";
 const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
 static string root,link;
 static bool verify=false;
 static string App {get{return Path.Combine(root,"Rimpad.exe");}}
 static string Uninstaller {get{return Path.Combine(root,"Uninstall.exe");}}
 static string Quote(string s){return "\""+s+"\"";}
 static bool Same(string x,string y){return String.Equals(x,y,StringComparison.OrdinalIgnoreCase);}
 static Stream Data(string s){return Assembly.GetExecutingAssembly().GetManifestResourceStream(s);}
 static void Check(bool ok,string why){if(!ok)throw new IOException(why);}
 static string[] Files(){
  using(var r=new StreamReader(Data("files")))return r.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
 }
 static void Guard(string dir){
  for(var d=new DirectoryInfo(dir);d!=null && d.Exists;d=d.Parent){
   Check((d.Attributes & FileAttributes.ReparsePoint)==0,"Linked application folders are unsupported.");
   if(Same(d.FullName,root))break;
  }
 }
 static void Clean(string folder){
  if(!Directory.Exists(folder))return;
  var dirs=new System.Collections.Generic.HashSet<string>();
  var paths=Files().Select(f=>Path.Combine(folder,f)).ToArray();
  foreach(var p in paths){
   var dir=Path.GetDirectoryName(p);
   while(!Same(dir,folder)){if(Directory.Exists(dir))Guard(dir);dirs.Add(dir);dir=Path.GetDirectoryName(dir);}
  }
  Guard(folder);
  foreach(var p in paths)if(File.Exists(p))File.Delete(p);
  foreach(var d in dirs.OrderByDescending(s=>s.Length))
   if(Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any())Directory.Delete(d);
  var u=Path.Combine(folder,"Uninstall.exe");
  if(File.Exists(u)){
   if(Same(u,Assembly.GetExecutingAssembly().Location)){
    string tmp=Path.Combine(Path.GetTempPath(),"Rimpad-"+Guid.NewGuid().ToString("N")+".tmp");
    File.Move(u,tmp);
    try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}
   }else File.Delete(u);
  }
  if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
 }
 static dynamic Shortcut(){
  dynamic w=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  return w.CreateShortcut(link);
 }
 static bool Own(string cmd){return Same(cmd,Quote(App)) || Same(cmd,Quote(App)+" --startup");}
 static void Remove(){
  Guard(root);
  if(!verify){
   using(var k=Registry.CurrentUser.OpenSubKey(Run,true)){
    if(k!=null && Own(k.GetValue(Name) as string))k.DeleteValue(Name,false);
   }
  }
  if(File.Exists(link) && Same((string)Shortcut().TargetPath,App))File.Delete(link);
  Clean(root);
  if(!verify)Registry.CurrentUser.DeleteSubKey(Reg,false);
 }
#if !REMOVE
 static void Install(){
  Check(!Directory.Exists(root) && !File.Exists(root),"Uninstall the previous installed version first. If you kept extra files, move them out of "+root+" before reinstalling.");
  Check(!File.Exists(link),"A Rimpad Start menu shortcut already exists. Move it before installing.");
  if(!verify)using(var old=Registry.CurrentUser.OpenSubKey(Reg))Check(old==null,"Remove the installed copy in Windows Settings first.");
  var stage=Path.Combine(Path.GetDirectoryName(root),Path.GetRandomFileName());
  Directory.CreateDirectory(stage);
  bool moved=false,registered=false,shortcut=false;
  try{
   using(var zip=new ZipArchive(Data("payload"),ZipArchiveMode.Read)){
    foreach(var e in zip.Entries){
     var path=Path.GetFullPath(Path.Combine(stage,e.FullName));
     Check(path.StartsWith(stage+"\\",StringComparison.OrdinalIgnoreCase),"Invalid package entry.");
     Directory.CreateDirectory(Path.GetDirectoryName(path));
     using(var f=File.Open(path,FileMode.CreateNew))using(var input=e.Open())input.CopyTo(f);
    }
   }
   foreach(var item in Files())Check(File.Exists(Path.Combine(stage,item)),"Incomplete installation.");
   Directory.Move(stage,root);moved=true;
   Directory.CreateDirectory(Path.GetDirectoryName(link));
   dynamic sc=Shortcut();sc.TargetPath=App;sc.WorkingDirectory=root;sc.IconLocation=App+",0";sc.Save();shortcut=true;
   Check(File.Exists(link) && Same((string)Shortcut().TargetPath,App),"Could not create Start menu shortcut.");
   if(!verify)using(var k=Registry.CurrentUser.CreateSubKey(Reg)){
    registered=true;
    k.SetValue("UninstallString",Quote(Uninstaller));
    k.SetValue("DisplayName",Name);k.SetValue("DisplayVersion",Version);
    k.SetValue("Publisher","Lordofseasons");k.SetValue("DisplayIcon",App);
    k.SetValue("InstallLocation",root);k.SetValue("NoModify",1);k.SetValue("NoRepair",1);
   }
  }catch{
   if(registered)Registry.CurrentUser.DeleteSubKey(Reg,false);
   if(shortcut && File.Exists(link))File.Delete(link);
   Clean(moved?root:stage);throw;
  }
 }
 static void Verify(){
  var dir=Path.Combine(Path.GetTempPath(),"R "+Path.GetRandomFileName());
  root=Path.Combine(dir,Name);link=Path.Combine(dir,"Rimpad.lnk");
  Install();
  try{
   bool refused=false;try{Install();}catch(IOException){refused=true;}
   Check(refused && Own(Quote(App)+" --startup") && !Own(Quote(App)+" --test") && Own(Quote(App)) && !Own(Quote("elsewhere.exe")),"Ownership check failed.");
   var s=new ProcessStartInfo(App,"--test"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=root};
   s.EnvironmentVariables["DOTNET_ROOT"]=Path.Combine(dir,"absent");
   s.EnvironmentVariables["PATH"]=Environment.SystemDirectory;
   using(var p=Process.Start(s)){Check(p.WaitForExit(90000) && p.ExitCode==0,"Installed self-test failed.");}
   File.WriteAllText(Path.Combine(root,"keep.txt"),"test");
  }finally{Remove();}
  var keep=Path.Combine(root,"keep.txt");
  Check(File.Exists(keep) && !File.Exists(link) && !File.Exists(App) && !File.Exists(Uninstaller),"Removal failed.");
  File.Delete(keep);Directory.Delete(root);Directory.Delete(dir);
 }
#endif
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();
  try{
#if !REMOVE
   if(args.Length==1 && args[0]=="--verify"){verify=true;Verify();return 0;}
#endif
   bool first;using(var gate=new Mutex(true,@"Local\Rimpad.Setup",out first)){
    Check(first,"Setup is already running.");
    Mutex m;if(Mutex.TryOpenExisting(@"Local\Rimpad.GesturePreview",out m)){m.Dispose();throw new IOException("Quit Rimpad from the tray before continuing.");}
    var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    var programs=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
    Check(local.Length>0 && programs.Length>0,"Could not find your Windows profile folders.");
    root=Path.Combine(local,"Programs",Name);
    link=Path.Combine(programs,"Rimpad.lnk");
#if REMOVE
    Check(Same(Assembly.GetExecutingAssembly().Location,Uninstaller),"Use Installed apps to remove Rimpad.");
    if(MessageBox.Show("Remove Rimpad and its startup entry? Your saved settings and gestures will be kept.",Name,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return 0;
    Remove();MessageBox.Show("Rimpad was removed.",Name);
#else
    if(MessageBox.Show("Install Rimpad "+Version+" for your Windows account?\n\n"+root+"\n\nIncludes .NET 10 Desktop and a Start menu shortcut. Enable silent sign-in under Settings. No administrator privileges required.","Rimpad Setup",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return 0;
    Install();
    if(MessageBox.Show("Installation complete. Open Rimpad now?",Name,MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)Process.Start(App);
#endif
    return 0;
   }
  }catch(Exception e){
   if(verify)Console.Error.WriteLine(e);
   else MessageBox.Show(e.Message,"Rimpad Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);
   return 1;
  }
 }
}
