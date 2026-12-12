using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
namespace RxToolbox {
 static class DiagnosticsSmoke {
 [STAThread] static int Main(string[] args){
 if(args.Length>0&&args[0]=="--diagnostic-dump")return Diagnostics.DumpHelper(args);
 try{
 string root=Path.Combine(Settings.Folder,"diagnostics","test-"+Guid.NewGuid().ToString("N"));
 var store=new DiagnosticStore(root);
 for(int i=0;i<8;i++){store.Start();store.Append("session.log","startup "+i+" https://private.example/x");}
 if(store.Sessions().Length!=5)throw new Exception("Retention failed");
 File.WriteAllText(Path.Combine(store.Session,"settings.json"),"SECRET");
 string zip=Path.Combine(root,"export.zip");store.Export(zip,false);
 using(var archive=new ZipArchive(File.OpenRead(zip),ZipArchiveMode.Read)){
 if(archive.Entries.Count!=6)throw new Exception("Unexpected export entries");
 foreach(var entry in archive.Entries)using(var reader=new StreamReader(entry.Open()))if(reader.ReadToEnd().Contains("private.example"))throw new Exception("Redaction failed");
 }
 typeof(Log).GetField("store",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,store);
 Diagnostics.Capture("smoke",IntPtr.Zero,0);
 var dump=Directory.GetFiles(store.Session,"*.dmp").Single();
 using(var reader=new BinaryReader(File.OpenRead(dump)))if(reader.ReadUInt32()!=0x504d444d)throw new Exception("Invalid dump");
 store.Export(zip,true);
 using(var archive=new ZipArchive(File.OpenRead(zip),ZipArchiveMode.Read))if(!archive.Entries.Any(e=>e.Name.EndsWith(".dmp")))throw new Exception("Dump export missing");
 Console.WriteLine("PASS 8 starts retain 5; ZIP allowlist and redaction; external dump MDMP signature; optional dump export");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
 }
}
