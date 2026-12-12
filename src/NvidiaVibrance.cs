using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RxToolbox {
 internal sealed class NvidiaRateLimitException : InvalidOperationException {
  internal readonly int RetryAfter;
  internal NvidiaRateLimitException(int seconds):base("NVIDIA 调用频率限制，请等待 "+seconds+" 秒后再按快捷键。"){RetryAfter=seconds;}
 }
 internal sealed class NvidiaVibranceCooldown {
  internal DateTime Until=DateTime.MinValue;
  internal int Remaining(DateTime now){return Math.Max(0,(int)Math.Ceiling((Until-now).TotalSeconds));}
  internal void Pause(DateTime now,int seconds){var until=now.AddSeconds(seconds);if(until>Until)Until=until;}
 }
 internal sealed class NvidiaVibranceBridge : IDisposable {
  readonly Process process;int sequence;
  internal NvidiaVibranceBridge(){
   string root=Environment.GetEnvironmentVariable("ProgramW6432")??Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
   string path=Path.Combine(root,@"NVIDIA Corporation\NVIDIA App\McpServer\NvAppMcpServer.exe");
   if(!File.Exists(path))throw new InvalidOperationException("请安装支持滤镜控制接口的新版 NVIDIA App。");
   process=new Process{StartInfo=new ProcessStartInfo(path){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true}};
   try{process.Start();process.ErrorDataReceived+=delegate{};process.BeginErrorReadLine();
    Request("initialize",new{protocolVersion="2025-11-25",capabilities=new{},clientInfo=new{name="RXSendTool",version=AppVersion.Display}});
    process.StandardInput.WriteLine(Json.Write(new{jsonrpc="2.0",method="notifications/initialized"}));process.StandardInput.Flush();
   }catch{Dispose();throw;}
  }
  Dictionary<string,object> Request(string method,object args){
   int id=++sequence;process.StandardInput.WriteLine(Json.Write(new{jsonrpc="2.0",id=id,method=method,@params=args}));process.StandardInput.Flush();
   var deadline=Stopwatch.StartNew();
   while(deadline.ElapsedMilliseconds<10000){
    var read=process.StandardOutput.ReadLineAsync();if(!read.Wait(Math.Max(1,10000-(int)deadline.ElapsedMilliseconds)))throw new InvalidOperationException("NVIDIA 接口响应超时，请检查游戏内覆盖是否运行。");
    if(read.Result==null)throw new InvalidOperationException("NVIDIA 接口已断开，请检查 NVIDIA App 的 MCP 服务是否开启。");
    var reply=Json.Read<Dictionary<string,object>>(read.Result);object value;
    if(!reply.TryGetValue("id",out value)||Convert.ToString(value)!=id.ToString())continue;
    if(reply.ContainsKey("error"))throw Error(reply["error"]);
    if(!reply.TryGetValue("result",out value)||!(value is Dictionary<string,object>))throw new InvalidOperationException("NVIDIA 接口返回无效结果。");
    var result=(Dictionary<string,object>)value;
    if(result.TryGetValue("isError",out value)&&value is bool&&(bool)value)throw new InvalidOperationException(Message(result));
    return result;
   }
   throw new InvalidOperationException("NVIDIA 接口响应超时。");
  }
  internal static Exception Error(object error){
   var data=error as Dictionary<string,object>;object code,value,details;
   if(data!=null&&data.TryGetValue("code",out code)&&Convert.ToString(code)=="-32029"){
    int seconds=5;var extra=data.TryGetValue("data",out details)?details as Dictionary<string,object>:null;
    int parsed;if(extra!=null&&extra.TryGetValue("retryAfter",out value)&&int.TryParse(Convert.ToString(value),out parsed)&&parsed>0)seconds=Math.Min(3600,parsed);
    return new NvidiaRateLimitException(seconds);
   }
   return new InvalidOperationException("NVIDIA 接口拒绝请求："+Json.Write(error));
  }
  internal Dictionary<string,object> Call(string name,object args){return Request("tools/call",new{name=name,arguments=args});}
  internal static string Message(Dictionary<string,object> result){
   object value;var messages=new List<string>();
   if(result.TryGetValue("content",out value)&&value is System.Collections.IEnumerable)foreach(var item in (System.Collections.IEnumerable)value){var block=item as Dictionary<string,object>;object text;if(block!=null&&block.TryGetValue("text",out text)&&text is string)messages.Add((string)text);}
   return messages.Count==0?"NVIDIA 未返回操作结果，无法确认是否生效。":string.Join("\n",messages.ToArray());
  }
  internal static bool State(Dictionary<string,object> result){
   object data,value;var state=result.TryGetValue("structuredContent",out data)?data as Dictionary<string,object>:null;
   if(state==null||!state.TryGetValue("rtxDvc",out value)||!(value is bool))throw new InvalidOperationException("NVIDIA 未返回 RTX 动态亮丽状态，已取消切换。");
   return (bool)value;
  }
  internal static string Toggle(Func<string,object,Dictionary<string,object>> call,Func<bool> inGame,Action<bool> switched=null){
   if(!inGame())throw new InvalidOperationException("请在 GMod 游戏内按快捷键。");
   bool enabled=State(call("nvapp_overlay_get_status",new{}));
   if(!inGame())throw new InvalidOperationException("已切出 GMod，取消滤镜切换。");
   string message=Message(call("nvapp_overlay_configure_filters",new{filter="rtx_dvc",enable=!enabled}));if(switched!=null)switched(!enabled);return message;
  }
  public void Dispose(){if(process==null)return;try{if(!process.HasExited){process.StandardInput.Close();if(!process.WaitForExit(500))process.Kill();}}catch{}process.Dispose();}
 }
 internal static class FilterToggleSound {
  static readonly System.Media.SoundPlayer on=Create(true),off=Create(false);
  static System.Media.SoundPlayer Create(bool enabled){
   string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Media",enabled?"Speech On.wav":"Speech Off.wav");
   if(File.Exists(file))try{var player=new System.Media.SoundPlayer(file);player.Load();return player;}catch{}
   // Self-contained soft two-tone fallback for Windows installations without speech sounds.
   return new System.Media.SoundPlayer(new MemoryStream(Wave(enabled)));
  }
  internal static byte[] Wave(bool enabled){using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream)){
   const int rate=22050,samples=4410;writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+samples*2);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(samples*2);
   for(int i=0;i<samples;i++){double t=i/(double)rate;int half=samples/2;double local=(i%half)/(double)half;double envelope=Math.Pow(Math.Sin(Math.PI*local),2);double frequency=(i<half)==enabled?620:830;writer.Write((short)(Math.Sin(2*Math.PI*frequency*t)*envelope*3800));}return stream.ToArray();
  }}
  internal static void Play(bool enabled){(enabled?on:off).Play();}
 }
 internal sealed class NvidiaVibranceHotkey : NativeWindow,IDisposable {
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
  internal event Action<string> Result;
  int activeId;Keys bound;bool busy,disposed,wasInGame;readonly Timer focusTimer=new Timer{Interval=100};readonly Func<bool> foreground;
  readonly object bridgeLock=new object();NvidiaVibranceBridge bridge;
  DateTime nextRegister=DateTime.MinValue;readonly NvidiaVibranceCooldown cooldown=new NvidiaVibranceCooldown();int shownRemaining;
  internal static void Trace(string text){Log.Vibrance(text);}
  internal NvidiaVibranceHotkey():this(InGame){}
  internal NvidiaVibranceHotkey(Func<bool> foreground){this.foreground=foreground;CreateHandle(new CreateParams());focusTimer.Tick+=delegate{UpdateFocus();UpdateCooldown();};focusTimer.Start();}
  void UpdateCooldown(){if(shownRemaining==0)return;int remaining=cooldown.Remaining(DateTime.UtcNow);if(remaining==shownRemaining)return;shownRemaining=remaining;if(Result!=null)Result(remaining>0?"NVIDIA 调用冷却中，请等待 "+remaining+" 秒；期间按键不会重复请求。":"冷却结束，可以再次按快捷键切换 RTX 动态亮丽。");}
  void UpdateFocus(){
   bool game=foreground();if(game==wasInGame&&(!game||activeId!=0||bound==Keys.None||DateTime.UtcNow<nextRegister))return;wasInGame=game;
   if(!game){if(activeId!=0)Native.UnregisterHotKey(Handle,activeId);activeId=0;return;}
   if(bound==Keys.None)return;
   nextRegister=DateTime.UtcNow.AddSeconds(2);
   try{Register(bound);Trace("快捷键已注册");}catch(Exception e){Log.Limited("动态亮丽快捷键注册",e);Trace("快捷键注册失败："+e.Message);if(Result!=null)Result("快捷键暂时不可用，正在重试："+e.Message);}
  }
  internal static bool InGame(){try{uint pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);using(var p=Process.GetProcessById((int)pid)){string name=p.ProcessName;return name.Equals("gmod",StringComparison.OrdinalIgnoreCase)||name.Equals("gmod_win64",StringComparison.OrdinalIgnoreCase)||(name.Equals("hl2",StringComparison.OrdinalIgnoreCase)&&NvidiaFilters.ValidateGame(p.MainModule.FileName)!=null);}}catch{return false;}}
  internal static bool Valid(Keys keys){Keys key=keys&Keys.KeyCode;return ((keys&~(Keys.KeyCode|Keys.Modifiers))==0)&&((keys&Keys.Modifiers)==(keys&(Keys.Control|Keys.Alt|Keys.Shift)))&&((key>=Keys.A&&key<=Keys.Z)||(key>=Keys.D0&&key<=Keys.D9)||(key>=Keys.F1&&key<=Keys.F24)||(key>=Keys.NumPad0&&key<=Keys.Divide)||key==Keys.Space||key==Keys.Insert||key==Keys.Delete||key==Keys.Home||key==Keys.End||key==Keys.PageUp||key==Keys.PageDown||key==Keys.Up||key==Keys.Down||key==Keys.Left||key==Keys.Right);}
  internal static string Display(Keys keys){return keys==Keys.None?"未绑定":new KeysConverter().ConvertToString(keys);}
  internal void Bind(Keys keys){
   if(keys==bound&&(keys==Keys.None||activeId!=0||!foreground()))return;
   if(keys==Keys.None){if(activeId!=0)Native.UnregisterHotKey(Handle,activeId);activeId=0;bound=keys;return;}
   if(keys==(Keys.Control|Keys.Alt|Keys.F8)||keys==(Keys.Control|Keys.Alt|Keys.F9))throw new InvalidOperationException("该快捷键已用于准星或计时，请换一组按键。");
   if(!Valid(keys))throw new InvalidOperationException("请使用字母、数字、功能键或导航键，可组合 Ctrl / Alt / Shift。");
   Register(keys);bound=keys;wasInGame=foreground();
   if(!wasInGame){Native.UnregisterHotKey(Handle,activeId);activeId=0;}
  }
  void Register(Keys keys){
   uint mods=0x4000;if((keys&Keys.Control)!=0)mods|=2;if((keys&Keys.Alt)!=0)mods|=1;if((keys&Keys.Shift)!=0)mods|=4;
   int next=activeId==1?2:1;
   if(!Native.RegisterHotKey(Handle,next,mods,(uint)(keys&Keys.KeyCode)))throw new InvalidOperationException("快捷键被占用或不可用，请换一组按键。");
   if(activeId!=0)Native.UnregisterHotKey(Handle,activeId);activeId=next;
  }
  protected override void WndProc(ref Message message){if(message.Msg==0x312&&message.WParam.ToInt32()==activeId&&!busy&&InGame()){int remaining=cooldown.Remaining(DateTime.UtcNow);if(remaining==0)Toggle();else{shownRemaining=remaining;if(Result!=null)Result("NVIDIA 调用冷却中，请等待 "+remaining+" 秒；期间按键不会重复请求。");}}base.WndProc(ref message);}
  async void Toggle(){busy=true;Trace("收到快捷键，开始切换");try{bool enabled=false;string text=await Task.Run(()=>{lock(bridgeLock){if(disposed)return "已退出";try{if(bridge==null)bridge=new NvidiaVibranceBridge();return NvidiaVibranceBridge.Toggle(bridge.Call,InGame,value=>enabled=value);}catch(NvidiaRateLimitException){throw;}catch{if(bridge!=null)bridge.Dispose();bridge=null;throw;}}});Trace(text);if(!disposed){try{FilterToggleSound.Play(enabled);}catch(Exception soundError){Log.Limited("动态亮丽提示音",soundError);}if(Result!=null)Result(text);}}catch(NvidiaRateLimitException e){cooldown.Pause(DateTime.UtcNow,e.RetryAfter+1);shownRemaining=cooldown.Remaining(DateTime.UtcNow);Trace(e.Message);if(!disposed&&Result!=null)Result("NVIDIA 调用限流，等待 "+shownRemaining+" 秒后再按快捷键；本次未完成切换。");}catch(Exception e){Log.Write("动态亮丽切换",e);Trace("切换失败："+e.Message);if(!disposed&&Result!=null)Result("RTX 动态亮丽切换未完成："+e.Message);}finally{cooldown.Pause(DateTime.UtcNow,2);busy=false;}}
  public void Dispose(){disposed=true;focusTimer.Stop();focusTimer.Dispose();if(activeId!=0)Native.UnregisterHotKey(Handle,activeId);DestroyHandle();Task.Run(()=>{lock(bridgeLock){if(bridge!=null)bridge.Dispose();bridge=null;}});}
 }
}
