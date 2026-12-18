using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RxToolbox {
 internal sealed class NvidiaFiltersModule : ToolModule {
  public override string Title{get{return "NVIDIA 滤镜";}}public override string Symbol{get{return "◈";}}
  readonly Label gpu,app,game;readonly TextBox result;
  readonly FlatButton detect,choose,apply,open,repair;
  NvidiaOverlayProtection.PatchState patchState;
  readonly NvidiaVibranceHotkey vibrance=new NvidiaVibranceHotkey();
  readonly TextBox shortcut;
  NvidiaEnvironment environment;string selected="";bool busy,checkedOnce,disposed;
  public NvidiaFiltersModule(ToolContext c):base(c,showScrollbar:false){
   Header("NVIDIA 游戏滤镜","");
   gpu=Ui.Label(Page,"显卡：检测中",0,92,250,38,Ui.Small,Ui.Muted);
   app=Ui.Label(Page,"NVIDIA App：检测中",250,92,186,38,Ui.Small,Ui.Muted);
   game=Ui.Label(Page,"游戏程序：检测中",436,92,218,38,Ui.Small,Ui.Muted);
   detect=Ui.Button(Page,"重新检测",662,92,116,()=>RefreshEnvironment());
   choose=Ui.Button(Page,"选择游戏程序",790,92,146,ChooseGame);
   Ui.Line(Page,0,154,936);
   var activation=new BufferedPanel{Bounds=new Rectangle(0,166,936,66),BackColor=Ui.Bg};Page.Controls.Add(activation);
   Ui.Label(activation,"GMod 滤镜设置",16,9,250,48,Ui.Heading);
   open=Ui.Button(activation,"打开 NVIDIA App",520,15,192,OpenApp,true);
   repair=Ui.Button(activation,"重新应用保护",320,15,180,()=>Operate("protect-session"));repair.Visible=false;
   apply=Ui.Button(activation,"一键启用",730,15,182,()=>Operate(HasChanges()?"restore-all":"enable-all"));
   Ui.Line(Page,0,244,936);
   Ui.Label(Page,"RTX 动态亮丽",16,254,250,36,Ui.Heading);
   Ui.Label(Page,"快捷键用于快速开关动态亮丽滤镜",16,294,340,28,Ui.Small,Ui.Muted);
   Ui.Line(Page,280,277,1,24);
   Ui.Label(Page,"快捷键",360,265,80,48,Ui.Body,Ui.Muted);
   shortcut=Ui.Input(Page,NvidiaVibranceHotkey.Display((Keys)C.Settings.NvidiaVibranceShortcut),444,271,230);shortcut.ReadOnly=true;shortcut.ShortcutsEnabled=false;
   Ui.Button(Page,"清除绑定",790,271,146,()=>SaveShortcut(Keys.None));
   Ui.Line(Page,0,334,936);
   Ui.Label(Page,"操作日志",0,372,400,30,Ui.Heading);
   result=new TextBox{Bounds=new Rectangle(0,414,936,180),Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.None,BorderStyle=BorderStyle.None,BackColor=Ui.Bg,ForeColor=Ui.Text,Font=Ui.Small};Page.Controls.Add(result);
   shortcut.KeyDown+=delegate(object sender,KeyEventArgs e){e.SuppressKeyPress=true;e.Handled=true;if(e.KeyCode==Keys.Escape){Page.Focus();return;}if(e.KeyCode==Keys.ControlKey||e.KeyCode==Keys.ShiftKey||e.KeyCode==Keys.Menu)return;SaveShortcut(e.KeyData);};
   vibrance.Result+=delegate(string message){if(disposed)return;AddLog(message);C.Window.SetStatus(message);};
   try{vibrance.Bind((Keys)C.Settings.NvidiaVibranceShortcut);}catch(Exception e){Log.Write("NVIDIA 快捷键绑定",e);AddLog("快捷键未启用："+e.Message);}
   View.SizeChanged+=delegate{FitLogs();};UpdateButtons();
  }
  void SaveShortcut(Keys keys){
   int previous=C.Settings.NvidiaVibranceShortcut;
   try{vibrance.Bind(keys);C.Settings.NvidiaVibranceShortcut=(int)keys;try{C.Settings.Save();}catch{C.Settings.NvidiaVibranceShortcut=previous;vibrance.Bind((Keys)previous);throw;}shortcut.Text=NvidiaVibranceHotkey.Display(keys);AddLog(keys==Keys.None?"已清除绑定":"已保存快捷键："+NvidiaVibranceHotkey.Display(keys));}
   catch(Exception e){Log.Write("NVIDIA 快捷键绑定",e);AddLog("绑定未完成："+e.Message);}
  }
  async void RefreshEnvironment(){
   if(busy||disposed)return;Log.Event("NVIDIA 环境检测开始");busy=true;checkedOnce=true;UpdateButtons();
   try{patchState=NvidiaOverlayProtection.PatchState.Unavailable;environment=await Task.Run(()=>NvidiaFilters.Detect(selected));if(disposed)return;gpu.Text="显卡："+environment.Gpu.Replace("NVIDIA GeForce ","");gpu.ForeColor=environment.HasGpu?Ui.Text:Ui.Muted;app.Text=environment.App;game.Text="游戏程序："+(string.IsNullOrEmpty(environment.Game)?"未选择":Path.GetFileName(environment.Game));
    if(!string.IsNullOrEmpty(environment.Error))AddLog(environment.Error);
    patchState=await Task.Run(()=>NvidiaOverlayProtection.Status());if(disposed)return;AddLog("检测完成 · "+environment.Gpu+" · "+(patchState==NvidiaOverlayProtection.PatchState.Supported?"支持会话保护":patchState==NvidiaOverlayProtection.PatchState.Installed?"已启用会话保护":patchState==NvidiaOverlayProtection.PatchState.UpgradeAvailable?"会话保护可更新":"Overlay 主脚本缺失、签名无效或补丁不匹配"));Log.Event("NVIDIA 检测结束 GPU="+environment.Gpu+" App="+environment.App+" Ready="+environment.Ready+" Overlay="+patchState);
   }catch(Exception e){Log.Write("NVIDIA 环境检测",e);if(!disposed)AddLog("检测失败："+e.Message);}finally{busy=false;if(!disposed)UpdateButtons();}
  }
  bool HasChanges(){return File.Exists(NvidiaFilters.BackupPath)||patchState==NvidiaOverlayProtection.PatchState.Installed||patchState==NvidiaOverlayProtection.PatchState.UpgradeAvailable;}
  void AddLog(string message){if(disposed)return;result.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+Privacy.Redact(message)+Environment.NewLine);result.SelectionStart=result.TextLength;result.ScrollToCaret();}
  void UpdateButtons(){
   detect.Enabled=choose.Enabled=!busy;open.Enabled=!busy&&environment!=null&&File.Exists(environment.AppPath);
   repair.Visible=File.Exists(NvidiaFilters.BackupPath)&&patchState==NvidiaOverlayProtection.PatchState.Supported;
   repair.Enabled=!busy;
   bool saved=HasChanges();apply.Text=saved?"恢复原有配置":"一键启用";
   apply.Enabled=!busy&&(saved||(environment!=null&&environment.Ready&&patchState==NvidiaOverlayProtection.PatchState.Supported));
   if(busy)apply.Text="正在处理…";
  }
  void ChooseGame(){using(var dialog=new OpenFileDialog{Title="选择 GMod 游戏程序",Filter="GMod 程序|gmod.exe;gmod_win64.exe;hl2.exe",CheckFileExists=true}){if(dialog.ShowDialog(C.Window)!=DialogResult.OK)return;try{selected=NvidiaFilters.ValidateGame(dialog.FileName);RefreshEnvironment();}catch(Exception e){Log.Write("选择游戏程序",e);AddLog(e.Message);}}}
  void OpenApp(){try{if(environment!=null&&File.Exists(environment.AppPath))Process.Start(new ProcessStartInfo(environment.AppPath){UseShellExecute=true});}catch(Exception e){Log.Write("打开 NVIDIA App",e);AddLog("无法打开 NVIDIA App："+e.Message);}}
  async void Operate(string operation){
   if(busy||(environment==null&&operation!="restore-all"))return;Log.Event("NVIDIA 配置操作开始："+operation);busy=true;UpdateButtons();string token=Guid.NewGuid().ToString("N"),resultPath=NvidiaFilters.ResultPath(token);
   try{
    string arguments="--nvidia-filters "+operation+" \""+((operation=="apply"||operation=="enable-all")?environment.Game:"-")+"\" "+token;
    using(var process=Process.Start(new ProcessStartInfo(Application.ExecutablePath,arguments){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden})){
     if(process==null)throw new InvalidOperationException("无法启动滤镜配置助手。");await Task.Run(()=>process.WaitForExit());
     string message=File.Exists(resultPath)?Json.Read<string>(File.ReadAllText(resultPath)):"未收到配置结果。请重新检测；如有备份，可使用还原按钮。";
     Log.Event("NVIDIA 配置操作结束："+operation+" exit="+process.ExitCode+" "+message);if(!disposed)AddLog(message);
    }
   }catch(Win32Exception e){Log.Write("NVIDIA 配置助手",e);if(!disposed)AddLog(e.NativeErrorCode==1223?"已取消管理员授权，配置助手未执行。":"无法执行："+e.Message);}
   catch(Exception e){Log.Write(e);if(!disposed)AddLog(e.Message);}
   finally{try{if(File.Exists(resultPath))File.Delete(resultPath);}catch{}busy=false;if(!disposed)RefreshEnvironment();}
  }
  void FitLogs(){if(result==null)return;result.Height=Math.Max((int)(64*C.Window.UiScale),View.ClientSize.Height-result.Top-(int)(16*C.Window.UiScale));}
  public override void Tick(){FitLogs();if(Page.Visible&&!checkedOnce&&!busy)RefreshEnvironment();}
  public override void Dispose(){disposed=true;vibrance.Dispose();base.Dispose();}
 }
}
