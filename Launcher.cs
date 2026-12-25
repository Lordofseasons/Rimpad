using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Forms;

[assembly: AssemblyVersion("0.8.0.2")]
[assembly: AssemblyTitle("Rimpad")]
[assembly: AssemblyDescription("Rimpad touchpad controls")]
[assembly: AssemblyProduct("Rimpad")]
class Launcher {
 [STAThread] static int Main(string[] args) {
  string folder = Path.Combine(Path.GetTempPath(),"Rimpad-"+Guid.NewGuid().ToString("N"));
  try {
   Directory.CreateDirectory(folder);
   foreach(string name in new[]{"System.CodeDom.dll","System.Management.dll","RimpadNative.dll","RimpadProbe.dll","RimpadProbe.runtimeconfig.json"})
    using(Stream input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
    using(Stream output=File.Open(Path.Combine(folder,name),FileMode.CreateNew)) input.CopyTo(output);
   string mode=args.Length==1 && args[0]=="--test" ? " --test" : args.Length==1 && args[0]=="--startup" ? " --startup" : "";
   string host=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"runtime\dotnet.exe");
   var launch=new ProcessStartInfo(host,"\""+Path.Combine(folder,"RimpadProbe.dll")+"\""+mode){UseShellExecute=false,CreateNoWindow=true};
   launch.EnvironmentVariables["RIMPAD_LAUNCHER"]=Assembly.GetExecutingAssembly().Location;
   using(Process p=Process.Start(launch)){
    p.WaitForExit();
    if(p.ExitCode!=0 && mode=="") MessageBox.Show("Could not start Rimpad. Reinstall the application. Exit code "+p.ExitCode,"Rimpad");
    return p.ExitCode;
   }
  } catch(Exception ex){if(args.Length==0)MessageBox.Show(ex.Message,"Rimpad");return 1;}
  finally {try {foreach(string n in new[]{"System.CodeDom.dll","System.Management.dll","RimpadNative.dll","RimpadProbe.dll","RimpadProbe.runtimeconfig.json"}) File.Delete(Path.Combine(folder,n)); Directory.Delete(folder);}catch(IOException){}catch(UnauthorizedAccessException){}}
 }
}

