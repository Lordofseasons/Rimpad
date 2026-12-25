using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Forms;

class Launcher {
 [STAThread] static int Main(string[] args) {
  string folder = Path.Combine(Path.GetTempPath(),"Rimpad-"+Guid.NewGuid().ToString("N"));
  try {
   Directory.CreateDirectory(folder);
   foreach(string name in new[]{"System.CodeDom.dll","System.Management.dll","RimpadNative.dll","RimpadProbe.dll","RimpadProbe.runtimeconfig.json"})
    using(Stream input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
    using(Stream output=File.Open(Path.Combine(folder,name),FileMode.CreateNew)) input.CopyTo(output);
   string mode=args.Length==1 && args[0]=="--test" ? " --test" : "";
   string host=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"dotnet\dotnet.exe");
   var launch=new ProcessStartInfo(host,"\""+Path.Combine(folder,"RimpadProbe.dll")+"\""+mode){UseShellExecute=false,CreateNoWindow=true};
   launch.EnvironmentVariables["RIMPAD_LAUNCHER"]=Assembly.GetExecutingAssembly().Location;
   using(Process p=Process.Start(launch)){
    p.WaitForExit();
    if(p.ExitCode!=0 && mode=="") MessageBox.Show("Could not start the probe. Check that .NET 10 Desktop x64 is installed. Exit code "+p.ExitCode,"Rimpad");
    return p.ExitCode;
   }
  } catch(Exception ex){MessageBox.Show(ex.Message,"Rimpad");return 1;}
  finally {try {foreach(string n in new[]{"System.CodeDom.dll","System.Management.dll","RimpadNative.dll","RimpadProbe.dll","RimpadProbe.runtimeconfig.json"}) File.Delete(Path.Combine(folder,n)); Directory.Delete(folder);}catch(IOException){}catch(UnauthorizedAccessException){}}
 }
}

