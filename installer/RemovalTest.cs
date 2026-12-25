// Compile only into the temporary test executable, never into a release.
using System;
using System.IO;
using System.Reflection;
partial class Setup {
 [STAThread] public static int RemovalTest(){
  verify=true;
  root=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
  if(!Path.GetFileName(root).StartsWith("removal-test-") ||
     !File.Exists(Path.Combine(root,"test-only.marker")))return 2;
  link=Path.Combine(root,"Rimpad.lnk");
  File.WriteAllText(App,"test");
  File.WriteAllText(Path.Combine(root,"runtime.txt"),"test");
  Remove();
  return File.Exists(App) || File.Exists(Uninstaller) || File.Exists(Path.Combine(root,"runtime.txt")) ? 3:0;
 }
}
class RemovalProbe {
 public static int Main(){return Setup.RemovalTest();}
}