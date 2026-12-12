using System;using System.IO;using System.Reflection;using System.Threading;using System.Windows.Forms;using System.Runtime.InteropServices;
namespace RxToolbox {static class DiagnosticFaults {
[DllImport("DiagnosticNativeFault.dll",CallingConvention=CallingConvention.Cdecl)]static extern void NativeCrashTest();
[DllImport("kernel32.dll")]static extern uint SetErrorMode(uint flags);
[STAThread]static int Main(string[] args){
if(args[0]=="--diagnostic-dump")return Diagnostics.DumpHelper(args);
SetErrorMode(3);var store=new DiagnosticStore(args[1]);store.Start();typeof(Log).GetField("store",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,store);Diagnostics.Install();Log.Event("FAULT TEST "+args[0]);
if(args[0]=="native"){NativeCrashTest();return 2;}
if(args[0]=="managed"){new Thread(()=>{throw new InvalidOperationException("SIMULATED_BACKGROUND_CRASH");}).Start();Thread.Sleep(60000);return 2;}
using(var f=new Form{ShowInTaskbar=false,Location=new System.Drawing.Point(-30000,-30000),StartPosition=FormStartPosition.Manual}){
Diagnostics.WatchUi();f.Shown+=delegate{f.BeginInvoke((Action)delegate{Thread.Sleep(42000);Log.Event("SIMULATED_HANG_RETURNED");var timer=new System.Windows.Forms.Timer{Interval=6000};timer.Tick+=delegate{timer.Stop();f.Close();};timer.Start();});};Application.Run(f);Diagnostics.Stop();}return 0;
}}}
