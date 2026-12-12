using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RxToolbox {
 internal sealed class DiagnosticStore {
  readonly string root;
  internal string Session {get;private set;}
  internal DiagnosticStore(string folder){root=folder;}
  internal static string Clean(string value){
   string text=Privacy.Redact(value??"");
   string user=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
   return string.IsNullOrEmpty(user)?text:text.Replace(user,"%USERPROFILE%");
  }
  internal string[] Sessions(){
   if(!Directory.Exists(root))return new string[0];
   return Directory.GetDirectories(root,"session-*").Where(p=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(p),@"^session-\d{19}-[a-f0-9]{32}$")).OrderByDescending(p=>p,StringComparer.Ordinal).ToArray();
  }
  internal void Start(){
   Directory.CreateDirectory(root);
   Session=Path.Combine(root,"session-"+DateTime.UtcNow.Ticks.ToString("D19")+"-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(Session);
   string marker=Path.Combine(root,"active.txt"),temp=marker+".tmp";
   File.WriteAllText(temp,Path.GetFileName(Session));
   if(File.Exists(marker))File.Replace(temp,marker,null);else File.Move(temp,marker);
   // Delete only our flat diagnostic files; never recursively traverse user content.
   foreach(string old in Sessions().Skip(5)){
    if((File.GetAttributes(old)&FileAttributes.ReparsePoint)!=0)continue;
    foreach(string file in Files(old))File.Delete(file);
    if(!Directory.EnumerateFileSystemEntries(old).Any())Directory.Delete(old);
   }
  }
  internal void Attach(){
   string marker=Path.Combine(root,"active.txt");
   if(!File.Exists(marker))return;
   string name=File.ReadAllText(marker).Trim();
   Session=Sessions().FirstOrDefault(p=>Path.GetFileName(p)==name);
  }
  internal static IEnumerable<string> Files(string folder){
   if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)return new string[0];
   return Directory.GetFiles(folder).Where(p=>
    (File.GetAttributes(p)&FileAttributes.ReparsePoint)==0 &&
    (Path.GetExtension(p)==".log"||Path.GetExtension(p)==".dmp"));
  }
  internal void Append(string file,string message){
   if(Session==null)Attach();
   if(Session==null)return;
   File.AppendAllText(Path.Combine(Session,file),DateTime.UtcNow.ToString("o")+" [pid="+Process.GetCurrentProcess().Id+" thread="+Thread.CurrentThread.ManagedThreadId+"] "+Clean(message)+Environment.NewLine,new UTF8Encoding(false));
  }
  internal void Export(string destination,bool dumps){
   string full=Path.GetFullPath(destination);
   string temp=full+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    using(var zip=new ZipArchive(output,ZipArchiveMode.Create)){
     var readme=zip.CreateEntry("README.txt");
     using(var writer=new StreamWriter(readme.Open(),new UTF8Encoding(false)))writer.Write("RXSend Tool "+AppVersion.Display+"\r\n最近 5 次启动（含当前启动）。时间使用 UTC。\r\n仅包含诊断日志及选择包含的转储，不包含配置或备份。\r\n文本已隐藏网络地址及当前用户目录。DMP 可能含内存中的个人信息，无法文本脱敏。\r\n");
     foreach(string folder in Sessions().Take(5))foreach(string file in Files(folder)){
      bool dump=Path.GetExtension(file)==".dmp";if(dump&&!dumps)continue;
      var entry=zip.CreateEntry(Path.GetFileName(folder)+"/"+Path.GetFileName(file),CompressionLevel.Optimal);
      using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
      using(var target=entry.Open()){
       if(dump)input.CopyTo(target);
       else using(var reader=new StreamReader(input))using(var writer=new StreamWriter(target,new UTF8Encoding(false)))writer.Write(Clean(reader.ReadToEnd()));
      }
     }
    }
    if(File.Exists(full))File.Replace(temp,full,null);else File.Move(temp,full);
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
 }

 internal static class Log {
  static readonly DiagnosticStore store=new DiagnosticStore(Path.Combine(Settings.Folder,"diagnostics"));
  static readonly Mutex gate=new Mutex(false,@"Local\RXSendTool.Diagnostics."+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value);
  static readonly Dictionary<string,DateTime> last=new Dictionary<string,DateTime>();
  internal static string Page="startup";
  static bool Enter(){try{return gate.WaitOne(2000);}catch(AbandonedMutexException){return true;}}
  internal static void Start(){
   bool held=false;try{held=Enter();if(!held)return;store.Start();
    // Keep the pre-upgrade logs in the first session, without touching settings/backups.
    foreach(string name in new[]{"errors.log","nvidia-vibrance.log"}){
     string old=Path.Combine(Settings.Folder,name);
     if(File.Exists(old)){File.Copy(old,Path.Combine(store.Session,"legacy-"+name));File.Delete(old);}
    }
    store.Append("session.log","START version="+AppVersion.Display+" OS="+Environment.OSVersion+" CLR="+Environment.Version+" bitness="+(IntPtr.Size*8));
   }catch(Exception e){Debug.WriteLine(e);}finally{if(held)gate.ReleaseMutex();}
  }
  internal static void Event(string text){Append("session.log","["+Page+"] "+text);}
  internal static void Vibrance(string text){Append("nvidia-vibrance.log",text);}
  internal static void Append(string name,string text){bool held=false;try{held=Enter();if(held)store.Append(name,text);}catch(Exception e){Debug.WriteLine(e);}finally{if(held)gate.ReleaseMutex();}}
  public static void Write(Exception e){Write("exception",e);}
  internal static void Write(string context,Exception e){Append("errors.log","["+Page+"] "+context+" "+e);}
  internal static void Limited(string key,Exception e){
   lock(last){DateTime time;if(last.TryGetValue(key,out time)&&(DateTime.UtcNow-time).TotalSeconds<60)return;last[key]=DateTime.UtcNow;}
   Write(key+" (同类错误最多每分钟记录一次)",e);
  }
  internal static string Session {get{if(store.Session==null)store.Attach();return store.Session;}}
  internal static void Export(string path,bool dumps){bool held=Enter();if(!held)throw new IOException("日志正在写入，请稍后重试。");try{store.Export(path,dumps);}finally{gate.ReleaseMutex();}}
 }

 internal sealed class UiHeartbeat {
  internal long Last=Stopwatch.GetTimestamp();bool reported;
  internal void Beat(){Interlocked.Exchange(ref Last,Stopwatch.GetTimestamp());}
  internal bool Check(double seconds){
   double delay=(Stopwatch.GetTimestamp()-Interlocked.Read(ref Last))/(double)Stopwatch.Frequency;
   if(delay<seconds){if(reported)Log.Event("界面响应恢复");reported=false;return false;}
   if(reported)return false;reported=true;return true;
  }
 }

 internal static class Diagnostics {
  delegate int ExceptionFilter(IntPtr pointers);
  static readonly ExceptionFilter nativeFilter=NativeCrash;
  [DllImport("kernel32.dll")]static extern IntPtr SetUnhandledExceptionFilter(ExceptionFilter filter);
  [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
  [DllImport("dbghelp.dll",SetLastError=true)]static extern bool MiniDumpWriteDump(IntPtr process,uint pid,Microsoft.Win32.SafeHandles.SafeFileHandle file,uint type,IntPtr exception,IntPtr user,IntPtr callback);
  [StructLayout(LayoutKind.Sequential,Pack=4)]struct ExceptionInfo {public uint Thread;public IntPtr Pointers;[MarshalAs(UnmanagedType.Bool)]public bool Client;}
  static int dumping,installed;
  static System.Windows.Forms.Timer uiTimer;
  static System.Threading.Timer watchdog;
  static readonly UiHeartbeat heartbeat=new UiHeartbeat();
  internal static void Install(){
   if(Interlocked.Exchange(ref installed,1)!=0)return;
   Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
   Application.ThreadException+=delegate(object sender,System.Threading.ThreadExceptionEventArgs e){Log.Write("UI 未处理异常",e.Exception);MessageBox.Show(DiagnosticStore.Clean(e.Exception.Message)+"\r\n已记录诊断日志，可在设置中导出。","操作未完成");};
   AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs e){Log.Append("errors.log","致命未处理异常 terminating="+e.IsTerminating+" "+e.ExceptionObject);Capture("managed-crash",IntPtr.Zero,0);};
   TaskScheduler.UnobservedTaskException+=delegate(object sender,UnobservedTaskExceptionEventArgs e){Log.Write("未观察的后台任务异常",e.Exception);};
   SetUnhandledExceptionFilter(nativeFilter);
  }
  internal static void WatchUi(){
   heartbeat.Beat();uiTimer=new System.Windows.Forms.Timer{Interval=1000};uiTimer.Tick+=delegate{heartbeat.Beat();};uiTimer.Start();
   watchdog=new System.Threading.Timer(delegate{try{if(heartbeat.Check(30)){Log.Event("界面消息循环超过 30 秒未响应，采集卡死转储");Capture("ui-hang",IntPtr.Zero,0);}}catch(Exception e){Log.Write("卡死检测",e);}},null,5000,5000);
  }
  internal static void Stop(){if(uiTimer!=null){uiTimer.Stop();uiTimer.Dispose();uiTimer=null;}if(watchdog!=null){watchdog.Dispose();watchdog=null;}Log.Event("正常退出");}
  static int NativeCrash(IntPtr pointers){try{Log.Event("原生未处理异常");Capture("native-crash",pointers,GetCurrentThreadId());}catch{}return 0;}
  internal static void Capture(string reason,IntPtr pointers,uint thread){
   if(Interlocked.Exchange(ref dumping,1)!=0)return;
   try{
    string session=Log.Session;if(session==null)return;
    // Bound disk usage during repeated failures, while retaining each startup separately.
    if(Directory.GetFiles(session,"*.dmp").Length>=3){Log.Event("本次启动已保留 3 份转储，跳过重复采集");return;}
    string file=Path.Combine(session,reason+"-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+".dmp");
    string arguments="--diagnostic-dump "+Process.GetCurrentProcess().Id+" \""+file+"\" "+pointers.ToInt64()+" "+thread;
    using(var helper=Process.Start(new ProcessStartInfo(Application.ExecutablePath,arguments){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})){
     if(helper==null)throw new IOException("转储助手无法启动");
     if(!helper.WaitForExit(15000)){try{helper.Kill();}catch{}throw new TimeoutException("转储采集超时");}
     if(helper.ExitCode!=0)throw new IOException("转储助手退出码 "+helper.ExitCode);
    }
    Log.Event("已生成转储 "+Path.GetFileName(file));
   }catch(Exception e){Log.Write("转储失败",e);}finally{Interlocked.Exchange(ref dumping,0);}
  }
  internal static int DumpHelper(string[] args){
   IntPtr info=IntPtr.Zero;string partial=null;
   try{
    if(args.Length!=5)throw new ArgumentException("转储参数无效");
    int pid=int.Parse(args[1]);string file=Path.GetFullPath(args[2]);
    // Only the application's own diagnostic directory and executable may be targeted.
    string root=Path.GetFullPath(Path.Combine(Settings.Folder,"diagnostics"))+Path.DirectorySeparatorChar;
    if(!file.StartsWith(root,StringComparison.OrdinalIgnoreCase)||Path.GetExtension(file)!=".dmp")throw new ArgumentException("转储路径无效");
    using(var target=Process.GetProcessById(pid)){
     if(!string.Equals(target.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("转储目标不匹配");
     long pointer=long.Parse(args[3]);uint thread=uint.Parse(args[4]);
     if(pointer!=0){info=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(ExceptionInfo)));Marshal.StructureToPtr(new ExceptionInfo{Thread=thread,Pointers=new IntPtr(pointer),Client=true},info,false);}
     partial=file+".tmp";
     using(var stream=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      if(!MiniDumpWriteDump(target.Handle,(uint)pid,stream.SafeFileHandle,0x1000,info,IntPtr.Zero,IntPtr.Zero))throw new Win32Exception(Marshal.GetLastWin32Error());
     }
     File.Move(partial,file);partial=null;
    }
    return 0;
   }catch(Exception e){Log.Write("转储助手",e);return 1;}finally{if(info!=IntPtr.Zero)Marshal.FreeHGlobal(info);if(partial!=null)try{File.Delete(partial);}catch{}}
  }
 }
}
