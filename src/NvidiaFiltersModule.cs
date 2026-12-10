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
  readonly Label gpu,app,game,result,backup;
  readonly FlatButton detect,choose,apply,restore,open,protectSession,restoreOverlay;
  NvidiaOverlayProtection.PatchState patchState;
  NvidiaEnvironment environment;string selected="";bool busy,checkedOnce,disposed;
  public NvidiaFiltersModule(ToolContext c):base(c,showScrollbar:false){
   Header("NVIDIA 游戏滤镜","GMod 实验性兼容配置");
   Ui.Label(Page,"GMod 实验性兼容配置",2,78,900,30,Ui.Body,Ui.Muted);
   var card=new CardPanel{Location=new Point(0,112),Size=new Size(936,168)};Page.Controls.Add(card);
   Ui.Label(card,"使用前检查",24,12,850,30,Ui.Heading);
   Ui.Label(card,"NVIDIA 显卡",24,47,140);gpu=Ui.Label(card,"等待检测",172,47,736,32);
   Ui.Label(card,"NVIDIA App",24,82,140);app=Ui.Label(card,"等待检测",172,82,736,32);
   Ui.Label(card,"游戏程序",24,117,140);game=Ui.Label(card,"等待检测",172,117,736,42,Ui.Small,Ui.Muted);
   detect=Ui.Button(Page,"重新检测",0,292,130,()=>RefreshEnvironment());
   choose=Ui.Button(Page,"选择游戏程序",144,292,156,ChooseGame);
   open=Ui.Button(Page,"打开 NVIDIA App",314,292,180,OpenApp);
   protectSession=Ui.Button(Page,"保护 GMod 会话",508,292,188,()=>Operate("protect-session"));
   restoreOverlay=Ui.Button(Page,"还原 Overlay",710,292,210,()=>Operate("restore-overlay"));
   var explanation=new CardPanel{Location=new Point(0,342),Size=new Size(936,146)};Page.Controls.Add(explanation);
   Ui.Label(explanation,"兼容性说明",24,12,850,28,Ui.Heading);
   Ui.Label(explanation,"尝试为所选 GMod 程序写入 Ansel 白名单许可，自动备份原设置。\r\n保护会话会备份并修改当前支持的 NVIDIA Overlay，减少切屏时重复重开面板。\r\n请先退出 GMod。保护或还原后，在 NVIDIA App 关闭再开启游戏内覆盖。",24,42,884,96,Ui.Body,Ui.Muted);
   apply=Ui.Button(Page,"尝试启用（实验性）",0,502,220,()=>Operate("apply"),true);
   restore=Ui.Button(Page,"还原原配置",234,502,156,()=>Operate("restore"));
   backup=Ui.Label(Page,"",408,504,516,36,Ui.Small,Ui.Muted);
   result=Ui.Label(Page,"首次使用会自动检测环境。修改驱动配置时，Windows 会请求管理员权限。",0,548,930,60,Ui.Body,Ui.Muted);
   UpdateButtons();
  }
  async void RefreshEnvironment(){
   if(busy||disposed)return;busy=true;checkedOnce=true;UpdateButtons();
   try{patchState=NvidiaOverlayProtection.PatchState.Unavailable;environment=await Task.Run(()=>NvidiaFilters.Detect(selected));if(disposed)return;gpu.Text=environment.Gpu;gpu.ForeColor=environment.HasGpu?Ui.Text:Ui.Muted;app.Text=environment.App;game.Text=string.IsNullOrEmpty(environment.Game)?"未找到 GMod，请手动选择游戏程序":environment.Game;
    if(!string.IsNullOrEmpty(environment.Error))result.Text=environment.Error;
    patchState=await Task.Run(()=>NvidiaOverlayProtection.Status());
   }catch(Exception e){if(!disposed)result.Text="检测失败："+e.Message;}finally{busy=false;if(!disposed)UpdateButtons();}
  }
  void UpdateButtons(){
   detect.Enabled=choose.Enabled=!busy;open.Enabled=!busy&&environment!=null&&File.Exists(environment.AppPath);
   bool saved=File.Exists(NvidiaFilters.BackupPath);apply.Enabled=!busy&&!saved&&environment!=null&&environment.Ready;
   restore.Enabled=!busy&&saved&&environment!=null&&environment.HasGpu;
   backup.Text=saved?"已有原配置备份 · 还原后可重新启用":"未修改驱动配置";
   bool upgrade=patchState==NvidiaOverlayProtection.PatchState.UpgradeAvailable;
   protectSession.Text=upgrade?"更新会话保护":"保护 GMod 会话";
   protectSession.Enabled=!busy&&(upgrade||patchState==NvidiaOverlayProtection.PatchState.Supported);
   restoreOverlay.Enabled=!busy&&(upgrade||patchState==NvidiaOverlayProtection.PatchState.Installed);
   if(!busy)backup.Text+=" · "+(upgrade?"有新版会话保护":patchState==NvidiaOverlayProtection.PatchState.Installed?"已保护":patchState==NvidiaOverlayProtection.PatchState.Supported?"可保护会话":"Overlay 版本或状态不匹配");
   if(busy)backup.Text="正在处理，请稍候…";
  }
  void ChooseGame(){using(var dialog=new OpenFileDialog{Title="选择 GMod 游戏程序",Filter="GMod 程序|gmod.exe;gmod_win64.exe;hl2.exe",CheckFileExists=true}){if(dialog.ShowDialog(C.Window)!=DialogResult.OK)return;try{selected=NvidiaFilters.ValidateGame(dialog.FileName);RefreshEnvironment();}catch(Exception e){result.Text=e.Message;}}}
  void OpenApp(){try{if(environment!=null&&File.Exists(environment.AppPath))Process.Start(new ProcessStartInfo(environment.AppPath){UseShellExecute=true});}catch(Exception e){result.Text="无法打开 NVIDIA App："+e.Message;}}
  async void Operate(string operation){
   if(busy||environment==null)return;busy=true;UpdateButtons();string token=Guid.NewGuid().ToString("N"),resultPath=NvidiaFilters.ResultPath(token);
   try{
    string arguments="--nvidia-filters "+operation+" \""+(operation=="apply"?environment.Game:"-")+"\" "+token;
    using(var process=Process.Start(new ProcessStartInfo(Application.ExecutablePath,arguments){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden})){
     if(process==null)throw new InvalidOperationException("无法启动滤镜配置助手。");await Task.Run(()=>process.WaitForExit());
     string message=File.Exists(resultPath)?Json.Read<string>(File.ReadAllText(resultPath)):"未收到配置结果。请重新检测；如有备份，可使用还原按钮。";
     if(!disposed)result.Text=message;
    }
   }catch(Win32Exception e){if(!disposed)result.Text=e.NativeErrorCode==1223?"已取消管理员授权，配置助手未执行。":"无法执行："+e.Message;}
   catch(Exception e){Log.Write(e);if(!disposed)result.Text=e.Message;}
   finally{try{if(File.Exists(resultPath))File.Delete(resultPath);}catch{}busy=false;if(!disposed)RefreshEnvironment();}
  }
  public override void Tick(){if(Page.Visible&&!checkedOnce&&!busy)RefreshEnvironment();}
  public override void Dispose(){disposed=true;base.Dispose();}
 }
}
