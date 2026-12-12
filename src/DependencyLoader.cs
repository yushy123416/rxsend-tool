using System;
using System.IO;
using System.Reflection;
namespace RxToolbox {
 internal static class DependencyLoader {
  static bool installed;
  internal static void Install(){if(installed)return;installed=true;AppDomain.CurrentDomain.AssemblyResolve+=delegate(object sender,ResolveEventArgs args){string name=new AssemblyName(args.Name).Name+".dll";using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("RxToolbox.Dependency."+name)){if(stream==null)return null;using(var buffer=new MemoryStream()){stream.CopyTo(buffer);return Assembly.Load(buffer.ToArray());}}};}
 }
}
