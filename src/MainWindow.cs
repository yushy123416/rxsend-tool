using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RxToolbox {
 internal sealed class MainWindow : Form {
  readonly List<IToolModule> modules=new List<IToolModule>();readonly List<FlatButton> nav=new List<FlatButton>();
  const int TransitionDuration=140;
  readonly Panel host=new BufferedPanel();readonly Label status;readonly NotifyIcon tray;readonly Timer clock=new Timer();readonly Timer transition=new Timer{Interval=15};
  readonly Stopwatch transitionTime=new Stopwatch();int activeModule=-1,slideOffset;ToolContext context;bool exit,resourcesDisposed;DateTime nextPoll=DateTime.MinValue;
  readonly ToastNotification toast=new ToastNotification();
  readonly RestartReminder restartReminder;
  readonly List<PendingRestart> pendingRestartServers=new List<PendingRestart>();
  RestartReminderDialog restartDialog;
  bool restartDialogQueued;
  internal string CrosshairHotkeyStatus="尚未注册",TimerHotkeyStatus="尚未注册";
  readonly UpdateBadge updateBadge=new UpdateBadge{Bounds=new Rectangle(110,78,86,28),Visible=false};
  internal float UiScale=1;internal bool AutomaticUpdatesEnabled=true,AutomaticTemplateUpdatesEnabled=true,AutomaticServerQueriesEnabled=true;
  public MainWindow() {
   SuspendLayout();
   Text="RXSend Tool";ClientSize=new Size(1200,820);MinimumSize=new Size(1036,739);StartPosition=FormStartPosition.CenterScreen;BackColor=Ui.Bg;ForeColor=Ui.Text;Font=Ui.Body;AutoScaleMode=AutoScaleMode.None;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application;DoubleBuffered=true;
   var side=new Panel{BackColor=Ui.Side,Dock=DockStyle.Left,Size=new Size(208,820)};Controls.Add(side);
   Ui.Label(side,"RXSend Tool",26,36,170,36,Ui.Heading);
   Ui.Label(side,"v"+AppVersion.Display,26,80,84,24,Ui.Small,Ui.Muted);
   side.Controls.Add(updateBadge);updateBadge.Click+=async delegate{foreach(var module in modules){var settings=module as SettingsModule;if(settings!=null)await settings.ShowUpdateAnnouncement();}};
   host.Location=new Point(236,24);host.Size=new Size(936,746);host.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;Controls.Add(host);
   status=Ui.Label(this,"",236,786,936,24,Ui.Small,Ui.Muted);status.Anchor=AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right;
   Controls.Add(toast);toast.BringToFront();host.SizeChanged+=delegate{toast.Position(host.Bounds,UiScale);};host.LocationChanged+=delegate{toast.Position(host.Bounds,UiScale);};
   context=new ToolContext{Settings=Settings.Load(),Window=this};ThemeManager.Apply(context.Settings.Theme,this);context.Rounds=new RoundService(context.Settings);context.AutoJoin=new AutoJoinService();context.Crosshair=new CrosshairOverlay();context.Timer=new TimerOverlay(context.Settings,context.Rounds);context.Timer.Moved+=context.Save;context.Timer.SelectionChanged+=context.Save;context.Timer.ConfigureRequested+=EditTimer;context.Fullscreen=new FullscreenOverlay(context);
   restartReminder=new RestartReminder(context.Rounds.Servers);
   modules.Add(new RoundsModule(context));modules.Add(new ServerDetailsModule(context));modules.Add(new CrosshairModule(context));modules.Add(new AutoJoinModule(context));modules.Add(new NvidiaFiltersModule(context));modules.Add(new BroadcastModule(context));modules.Add(new SettingsModule(context));
   string[] glyphs={"\uE916","\uE946","\uE81D","\uE768","\uE790","\uE789","\uE713"};
   for(int i=0;i<modules.Count;i++){int index=i;bool bottom=i==modules.Count-1;var b=Ui.Button(side,modules[i].Title,12,bottom?760:188+i*52,184,()=>SelectModule(index));b.Height=44;b.Navigation=true;b.Glyph=glyphs[i];b.BackColor=Ui.Side;if(bottom)b.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;nav.Add(b);modules[i].View.Bounds=host.ClientRectangle;modules[i].View.Visible=false;host.Controls.Add(modules[i].View);}
   SelectModule(0);
   transition.Tick+=Animate;
   var menu=new ContextMenuStrip();menu.Items.Add("打开工具箱",null,delegate{Restore();});menu.Items.Add("显示 / 隐藏准星",null,delegate{ToggleCrosshair();});menu.Items.Add("显示 / 隐藏计时",null,delegate{ToggleTimer();});menu.Items.Add("取消自动进服",null,delegate{context.AutoJoin.Stop();});menu.Items.Add(new ToolStripSeparator());menu.Items.Add("退出",null,delegate{exit=true;Close();});
   tray=new NotifyIcon{Text="RXSend Tool",Icon=Icon,Visible=true,ContextMenuStrip=menu};tray.DoubleClick+=delegate{Restore();};context.AutoJoin.Changed+=delegate{if(!context.AutoJoin.Running&&!string.IsNullOrEmpty(context.AutoJoin.Status)&&!context.AutoJoin.Status.StartsWith("已取消")){tray.ShowBalloonTip(4000,"自动进服",context.AutoJoin.Status,ToolTipIcon.Info);}foreach(var module in modules)if(module is AutoJoinModule)module.Tick();};
   clock.Interval=1000;clock.Tick+=delegate{Tick();};clock.Start();
   Activated+=delegate{QueueRestartDialog();};
   Shown+=delegate{int dark=ThemeManager.Dark?1:0;try{Native.DwmSetWindowAttribute(Handle,20,ref dark,4);}catch{}RegisterShortcuts();context.UpdateCrosshair();context.Timer.Update(context.Rounds.TimerSelected,context.Rounds.Error);if(context.Settings.TimerVisible&&!context.Fullscreen.Covering)context.Timer.Show();Tick();if(AutomaticUpdatesEnabled)foreach(var module in modules){var settings=module as SettingsModule;if(settings!=null)settings.StartAutoUpdate();}};
   Resize+=delegate{Log.Event("窗口状态="+WindowState+" 客户区="+ClientSize);};
   Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplayChanged;ResizeEnd+=delegate{host.Invalidate(true);};
   ThemeManager.Apply(context.Settings.Theme,this);Microsoft.Win32.SystemEvents.UserPreferenceChanged+=ThemeChanged;
   ResumeLayout(false); using(var dpi=CreateGraphics()) { UiScale=dpi.DpiX/96f; if(UiScale!=1) Scale(new SizeF(UiScale,UiScale)); } ScalePageControls(this,UiScale);foreach(var module in modules)if(!(module is BroadcastModule))FitPage(module.View);
   modules[activeModule].View.Bounds=host.ClientRectangle;
   host.SizeChanged+=delegate{modules[activeModule].View.Size=host.ClientSize;};
   var work=Screen.FromControl(this).WorkingArea;MinimumSize=new Size(Math.Min(MinimumSize.Width,work.Width),Math.Min(MinimumSize.Height,work.Height));Size=new Size(Math.Min(Width,work.Width),Math.Min(Height,work.Height));
   FormClosing+=delegate(object sender,FormClosingEventArgs e){if(!exit&&e.CloseReason==CloseReason.UserClosing&&context.Settings.CloseToTray){e.Cancel=true;Hide();if(!context.Settings.TrayHintShown){context.Settings.TrayHintShown=true;context.Save();tray.ShowBalloonTip(7000,"RXSend Tool 仍在运行","点击托盘图标可打开窗口；右键菜单可退出。关闭行为可在设置中修改。",ToolTipIcon.Info);}}else{exit=true;context.Save();}};
  }
  void FitPage(Control page){
   var viewport=page as ScrollViewport;
   if(viewport!=null)page=viewport.Content;
   var sizes=new Dictionary<Control,Rectangle>();
   Action<Control> collect=null;
   collect=parent=>{
    foreach(Control child in parent.Controls){
     sizes[child]=child.Bounds;
     if(!(child is ServerListFrame)&&!(child is TableLayoutPanel))collect(child);
    }
   };
   collect(page);
   Action fit=delegate{
    // Preserve the last useful layout during the minimized zero-size transition.
    if(WindowState==FormWindowState.Minimized||page.ClientSize.Width<=1)return;
    page.SuspendLayout();
    try{
     float ratio=Math.Min(1,page.ClientSize.Width/(936f*UiScale));
     foreach(var pair in sizes){
      var control=pair.Key;
      if(control.IsDisposed)continue;
      var original=pair.Value;
      control.SetBounds((int)(original.X*ratio),control.Top,Math.Max(1,(int)(original.Width*ratio)),control.Height,BoundsSpecified.X|BoundsSpecified.Width);
     }
    }finally{page.ResumeLayout(true);page.Invalidate(true);}
   };
   page.SizeChanged+=delegate{fit();};fit();
  }
  static void ScalePageControls(Control c,float factor){var list=c as ListView;if(list!=null&&list.SmallImageList!=null)list.SmallImageList.ImageSize=new Size(1,Math.Max(16,(int)(36*factor)));var page=c as Panel;if(page!=null&&page.AutoScroll)page.AutoScrollMinSize=new Size(0,(int)(710*factor));foreach(Control child in c.Controls)ScalePageControls(child,factor);}
  void ThemeChanged(object sender,Microsoft.Win32.UserPreferenceChangedEventArgs e){if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)delegate{ThemeManager.Apply(context.Settings.Theme,this);});}
  void DisplayChanged(object s,EventArgs e){if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)delegate{context.UpdateCrosshair();});}
  public void SetStatus(string s){status.Text=Privacy.Redact(s);}
  internal void ShowToast(string message,Color color){toast.ShowMessage(message,color,host.Bounds,UiScale);}
  internal void SetUpdateAvailable(bool available){updateBadge.Visible=available;}
  void SelectModule(int index){
   if(index==activeModule)return;Log.Page=modules[index].Title;Log.Event("切换页面");
   transition.Stop();
   var page=modules[index].View;
   slideOffset=Visible?(int)Math.Round(12*UiScale)*Math.Sign(index-activeModule):0;
   status.Text="";
   host.SuspendLayout();
   try{
    if(activeModule>=0){
     modules[activeModule].View.Hide();
     nav[activeModule].Selected=false;
     nav[activeModule].Invalidate();
    }
    activeModule=index;
    nav[index].Selected=true;
    nav[index].Invalidate();
    page.Bounds=new Rectangle(0,slideOffset,host.ClientSize.Width,host.ClientSize.Height);
    page.Show();
   }finally{host.ResumeLayout(true);}
   modules[index].Tick();
   if(slideOffset!=0){transitionTime.Restart();transition.Start();}
  }
  void Animate(object sender,EventArgs e){
   double remaining=Math.Max(0,1-transitionTime.Elapsed.TotalMilliseconds/TransitionDuration);
   int offset=(int)Math.Round(slideOffset*remaining*remaining);
   modules[activeModule].View.Top=offset;
   if(offset==0)transition.Stop();
  }
  void Tick(){
   context.AutoJoin.Tick();
   foreach(var module in modules)module.Tick();
   if(context.Settings.TimerVisible)context.Timer.Update(context.Rounds.TimerSelected,context.Rounds.Error);
   context.Fullscreen.Tick();
   CheckRestartReminders();
   var now=DateTime.UtcNow;
   if(now<nextPoll)return;
   nextPoll=now.AddSeconds(Visible||context.Settings.TimerVisible?10:30);
   context.Rounds.Refresh(false);
  }
  void CheckRestartReminders(){
   var due=context.Rounds.Servers
    .Where(server=>restartReminder.ShouldNotify(server,ReminderEnabledFor(server)))
    .ToArray();
   if(due.Length>0){
    tray.BalloonTipTitle="服务器重启提醒";
    tray.BalloonTipText="即将重启，请准备进服 · "+string.Join("、",due.Select(s=>s.ShortName));
    tray.BalloonTipIcon=ToolTipIcon.Info;
    tray.ShowBalloonTip(10000);
    if(restartDialog!=null)restartDialog.AddServers(due.Select(s=>s.ShortName));
    else pendingRestartServers.AddRange(due.Where(s=>!pendingRestartServers.Any(p=>p.Key==s.Key)).Select(s=>new PendingRestart(s,DateTime.UtcNow)));
   }
   QueueRestartDialog();
  }
  bool CanShowRestartDialog(){
   return !exit&&!resourcesDisposed&&context.Settings.RestartReminderEnabled&&IsHandleCreated&&Visible&&WindowState!=FormWindowState.Minimized&&ActiveForm==this;
  }
  bool ReminderEnabledFor(ServerEntry server){return context.Settings.RestartReminderEnabled&&(!context.Settings.RestartReminderFollowedOnly||(context.Settings.RestartReminderServers??new List<string>()).Contains(server.Key));}
  void PruneRestartQueue(){pendingRestartServers.RemoveAll(p=>!p.IsValid(context.Rounds.Servers,DateTime.UtcNow,ReminderEnabledFor));}
  void QueueRestartDialog(){
   PruneRestartQueue();
   if(!context.Settings.RestartReminderEnabled)pendingRestartServers.Clear();
   if(restartDialogQueued||restartDialog!=null||pendingRestartServers.Count==0||!CanShowRestartDialog())return;
   restartDialogQueued=true;
   BeginInvoke((Action)ShowRestartDialog);
  }
  void ShowRestartDialog(){
   restartDialogQueued=false;PruneRestartQueue();
   if(CanShowRestartDialog())PresentPendingRestartDialog();
  }
  void PresentPendingRestartDialog(){
   PruneRestartQueue();
   if(restartDialog!=null||pendingRestartServers.Count==0)return;
   using(var dialog=new RestartReminderDialog(pendingRestartServers.Select(p=>context.Rounds.Servers.Find(s=>s.Key==p.Key).ShortName),SteamConnect.OpenGame)){
    pendingRestartServers.Clear();
    restartDialog=dialog;
    try{dialog.ShowAbove(this);}
    finally{restartDialog=null;}
   }
  }
  public void ToggleCrosshair(){context.Settings.CrosshairVisible=!context.Settings.CrosshairVisible;context.UpdateCrosshair();context.Save();foreach(var m in modules)m.Tick();}
  public void ToggleTimer(){context.Settings.TimerVisible=!context.Settings.TimerVisible;context.Timer.Update(context.Rounds.TimerSelected,context.Rounds.Error);if(context.Settings.TimerVisible&&!context.Fullscreen.Covering)context.Timer.Show();else context.Timer.Hide();context.Save();foreach(var m in modules)m.Tick();}
  internal void RegisterShortcuts(){
   if(!IsHandleCreated)return;Native.UnregisterHotKey(Handle,1);Native.UnregisterHotKey(Handle,2);
   CrosshairHotkeyStatus=RegisterShortcut(1,context.Settings.CrosshairHotkey);TimerHotkeyStatus=RegisterShortcut(2,context.Settings.TimerHotkey);
  }
  string RegisterShortcut(int id,string text){uint modifiers,key;if(!Shortcut.TryParse(text,out modifiers,out key))return "格式无效，请重新设置";return Native.RegisterHotKey(Handle,id,modifiers|0x4000,key)?"已注册":"注册失败：快捷键被占用，请修改后重试";}
  public void Restore(){Log.Event("恢复窗口");Show();WindowState=FormWindowState.Normal;Activate();}
  public void ExitForUpdate(){exit=true;Close();}
  public void EditTimer(){using(var editor=new TimerDesigner(context.Settings.TimerAppearance)){if(editor.ShowDialog(this)!=DialogResult.OK)return;context.Settings.TimerAppearance=editor.Appearance;context.Save();context.Timer.Update(context.Rounds.TimerSelected,context.Rounds.Error);}}
  protected override void WndProc(ref Message m){if(SingleInstance.ExitMessage!=0&&m.Msg==SingleInstance.ExitMessage){exit=true;Close();return;}if(m.Msg==0x312){if(m.WParam.ToInt32()==1)ToggleCrosshair();if(m.WParam.ToInt32()==2)ToggleTimer();}base.WndProc(ref m);}
  protected override void Dispose(bool disposing){
   if(disposing&&!resourcesDisposed){
    resourcesDisposed=true;Microsoft.Win32.SystemEvents.UserPreferenceChanged-=ThemeChanged;Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;clock.Stop();clock.Dispose();transition.Dispose();
    if(tray!=null){var menu=tray.ContextMenuStrip;tray.ContextMenuStrip=null;tray.Visible=false;if(menu!=null)menu.Dispose();tray.Dispose();}
    if(context!=null){if(IsHandleCreated){Native.UnregisterHotKey(Handle,1);Native.UnregisterHotKey(Handle,2);}foreach(var module in modules)module.Dispose();context.Fullscreen.Dispose();context.AutoJoin.Dispose();context.Rounds.Dispose();context.Crosshair.Dispose();context.Timer.Dispose();}
   }
   base.Dispose(disposing);
  }
 }
 internal abstract class ToolModule : IToolModule {
  protected readonly ToolContext C;protected readonly Panel Page=new BufferedPanel{BackColor=Ui.Bg,AutoScroll=false};
  public abstract string Title{get;}public abstract string Symbol{get;}readonly ScrollViewport viewport;public Control View{get{return viewport;}}
  protected ToolModule(ToolContext c,bool showScrollbar=true){C=c;viewport=new ScrollViewport(Page,showScrollbar);}
  protected void Header(string title,string subtitle){Ui.Label(Page,title,0,12,700,58,Ui.Title);}
  public virtual void Tick(){}public virtual void Dispose(){viewport.Dispose();}
 }
 internal sealed class RoundsModule : ToolModule {
  public override string Title{get{return "回合计时";}}public override string Symbol{get{return "◷";}}
  readonly ServerListView list;readonly ImageList rowHeight;readonly Label time,name,phase,mode,rounds,details,syncStatus;readonly FlatButton overlay,refresh;readonly FluentCheck timerLock;
  public RoundsModule(ToolContext c):base(c){
   Header("回合计时","服务器状态，一眼掌握。");
   var card=new CardPanel{Location=new Point(0,124),Size=new Size(936,160)};Page.Controls.Add(card);
   Ui.Label(card,"当前服务器",24,12,206,24,Ui.Small,Ui.Muted);name=Ui.Label(card,"娘娘测试服",24,38,208,36,Ui.Heading);
   mode=Ui.Label(card,"对局：未知",24,78,208,26,Ui.Small,Ui.Muted);
   phase=Ui.Label(card,"等待同步",24,105,184,26,Ui.Body,Ui.Accent);
   Ui.Line(card,244,29,1,100);time=Ui.Label(card,"--:--",266,28,242,88,Ui.Number,Ui.Accent);Ui.Label(card,"当前阶段剩余时间",277,118,225,22,Ui.Small,Ui.Muted);
   Ui.Line(card,530,29,1,100);rounds=Ui.Label(card,"剩余回合  —",557,33,350,34,Ui.Heading);details=Ui.Label(card,"",557,81,350,50,Ui.Body,Ui.Muted);
   syncStatus=Ui.Label(card,"",557,134,350,20,Ui.Small,Ui.Muted);
   overlay=Ui.Button(Page,"开启悬浮计时",0,304,182,()=>C.Window.ToggleTimer(),true);
   refresh=Ui.Button(Page,"刷新",196,304,100,()=>C.Rounds.Refresh(true));Ui.Label(Page,"时间补偿",322,309,80);Ui.Numeric(Page,407,305,C.Settings.OffsetSeconds,-300,300,v=>{C.Settings.OffsetSeconds=(int)v;C.Save();Tick();});Ui.Label(Page,"秒",530,309,32,28,Ui.Body,Ui.Muted);
   Ui.Button(Page,"悬浮窗样式",792,304,144,()=>C.Window.EditTimer());
   timerLock=Ui.Check(Page,"锁定位置／穿透",580,309,C.Settings.TimerLocked,v=>{C.Timer.SetLocked(v);C.Save();});timerLock.Width=205;
   Ui.Label(Page,"服务器列表",0,362,250,30,Ui.Heading);
   var table=new CardPanel{Location=new Point(0,404),Size=new Size(936,264)};Page.Controls.Add(table);
   list=new ServerListView{Location=new Point(1,5),Size=new Size(934,254),View=System.Windows.Forms.View.Details,FullRowSelect=true,HideSelection=false,MultiSelect=false,BorderStyle=BorderStyle.None,BackColor=Ui.Card,ForeColor=Ui.Text,Font=Ui.Body,HeaderStyle=ColumnHeaderStyle.Nonclickable,OwnerDraw=true,AccessibleName="服务器状态列表"};
   rowHeight=new ImageList{ImageSize=new Size(1,36),ColorDepth=ColorDepth.Depth32Bit};list.SmallImageList=rowHeight;
   list.Columns.Add("服务器",152);list.Columns.Add("对局类型",126);list.Columns.Add("阶段",112);list.Columns.Add("剩余回合",92);list.Columns.Add("倒计时",96);list.Columns.Add("人数",80);list.Columns.Add("延迟",86);list.Columns.Add("地图",166);
   list.DrawColumnHeader+=delegate(object sender,DrawListViewColumnHeaderEventArgs e){using(var b=new SolidBrush(Ui.Card))e.Graphics.FillRectangle(b,e.Bounds);TextRenderer.DrawText(e.Graphics,e.Header.Text,Ui.Small,new Rectangle(e.Bounds.X+14,e.Bounds.Y,e.Bounds.Width-18,e.Bounds.Height),Ui.Muted,TextFormatFlags.VerticalCenter|Ui.PaintFlags);using(var pen=new Pen(Ui.Border))e.Graphics.DrawLine(pen,e.Bounds.Left,e.Bounds.Bottom-1,e.Bounds.Right,e.Bounds.Bottom-1);};
   list.DrawItem+=delegate(object sender,DrawListViewItemEventArgs e){};
   list.DrawSubItem+=delegate(object sender,DrawListViewSubItemEventArgs e){
    var bounds=e.Bounds;using(var b=new SolidBrush(e.Item.Selected?Ui.Selection:Ui.Card))e.Graphics.FillRectangle(b,bounds);
    using(var pen=new Pen(Color.FromArgb(237,240,246)))e.Graphics.DrawLine(pen,bounds.Left,bounds.Bottom-1,bounds.Right,bounds.Bottom-1);
    if(e.ColumnIndex==0&&e.Item.Selected)using(var b=new SolidBrush(Ui.Accent))e.Graphics.FillRectangle(b,bounds.Left,bounds.Top+7,3,bounds.Height-14);
    Color color=e.ColumnIndex==4?Ui.Accent:e.ColumnIndex==2?Ui.PhaseColor(e.SubItem.Text):Ui.Text;
    TextRenderer.DrawText(e.Graphics,e.SubItem.Text,Ui.Body,new Rectangle(bounds.X+14,bounds.Y,bounds.Width-20,bounds.Height),color,TextFormatFlags.VerticalCenter|Ui.PaintFlags|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
   };
   list.SelectedIndexChanged+=delegate{
    if(list.SelectedItems.Count==0)return;
    string key=(string)list.SelectedItems[0].Tag;
    if(key==C.Settings.SelectedServer)return;
    C.Settings.SelectedServer=key;C.Save();Tick();
   };
   table.Controls.Add(new ServerListFrame(list));
   C.Rounds.Changed+=Changed;Changed();
  }
  void Changed(){if(Page.IsDisposed)return;while(list.Items.Count<C.Rounds.Servers.Count){var s=C.Rounds.Servers[list.Items.Count];var item=new ListViewItem(new[]{s.ShortName,"未知","等待同步","—","--:--","—","—","—"}){Tag=s.Key};list.Items.Add(item);if(s.Key==C.Settings.SelectedServer)item.Selected=true;}Tick();}
  public override void Tick(){
   if(!Page.Visible)return;
   timerLock.Checked=C.Settings.TimerLocked;overlay.Text=C.Settings.TimerVisible?"关闭悬浮计时":"开启悬浮计时";refresh.Enabled=!C.Rounds.Busy;
   var s=C.Rounds.Selected;var r=s==null?null:s.Round;name.Text=s==null?"选择服务器":s.ShortName;time.Text=Ui.Time(r==null?-1:r.Remaining(C.Settings.OffsetSeconds));
   mode.Text="对局："+(r==null?"未知":r.ModeName);
   phase.Text=r==null?"等待同步":r.Stale?"数据过期":Privacy.Redact(r.Data.round_phase);time.ForeColor=Ui.PhaseColor(phase.Text);rounds.Text="剩余回合  "+(r==null||r.Stale||r.Data.rounds_left<0?"—":r.Data.rounds_left.ToString());
   details.Text=s==null||s.Info==null?"":Privacy.Redact(s.Info.Map)+"\n"+s.Info.Players+" / "+s.Info.MaxPlayers+" 人";
   syncStatus.Text=s!=null&&s.Info!=null?DataFreshness.Describe(s.InfoAt,s.InfoError!=null):(s==null?"":s.InfoError??"");syncStatus.ForeColor=s!=null&&DataFreshness.IsOld(s.InfoAt,s.InfoError!=null)?Color.Firebrick:Ui.Muted;
   list.BeginUpdate();try{for(int i=0;i<list.Items.Count;i++){var e=C.Rounds.Servers[i];var q=e.Round;bool fresh=q!=null&&!q.Stale;string[] values={e.ShortName,q==null?"未知":q.ModeName,q==null?"等待同步":q.Stale?"数据过期":Privacy.Redact(q.Data.round_phase),fresh&&q.Data.rounds_left>=0?q.Data.rounds_left.ToString():"—",Ui.Time(q==null?-1:q.Remaining(C.Settings.OffsetSeconds)),e.Info==null?"—":(DataFreshness.IsOld(e.InfoAt,e.InfoError!=null)?"旧 ":"")+e.Info.Players+"/"+e.Info.MaxPlayers,e.InfoError!=null?"—":e.Info==null?"—":e.Info.Latency+" ms",e.Info==null?"—":Privacy.Redact(e.Info.Map)+(DataFreshness.IsOld(e.InfoAt,e.InfoError!=null)?" · 上次成功数据":"")};for(int k=0;k<values.Length;k++)if(list.Items[i].SubItems[k].Text!=values[k])list.Items[i].SubItems[k].Text=values[k];}}finally{list.EndUpdate();}
  }
  public override void Dispose(){C.Rounds.Changed-=Changed;base.Dispose();rowHeight.Dispose();}
 }
 internal sealed class CrosshairModule : ToolModule {
  public override string Title{get{return "屏幕准星";}}public override string Symbol{get{return "⊕";}}
  readonly Preview preview;readonly FlatButton toggle;readonly TextBox code;readonly Label source;readonly Panel editor;readonly SelectField presets;NumberField scaleField,xField,yField;bool editing;Action undoAction;DateTime undoUntil;readonly FlatButton undo;
  public CrosshairModule(ToolContext c):base(c){
   Header("屏幕准星","你的准星，你的手感。");
   preview=new Preview{Location=new Point(0,124),Size=new Size(320,288),Profile=C.Settings.Crosshair,PreviewScale=C.Settings.CrosshairScale};Page.Controls.Add(preview);
   toggle=Ui.Button(Page,"开启准星",0,428,152,()=>C.Window.ToggleCrosshair(),true);Ui.Button(Page,"选择颜色",168,428,152,ChooseColor);
   source=Ui.Label(Page,"",0,471,320,24,Ui.Small,Ui.Muted);
   var display=new CardPanel{Location=new Point(0,508),Size=new Size(320,194)};Page.Controls.Add(display);
   Ui.Label(display,"显示器",20,20,80);var screen=Ui.Combo(display,106,22,192);foreach(var d in Screen.AllScreens)screen.Items.Add(d.DeviceName+(d.Primary?" · 主显示器":""));int selected=Array.FindIndex(Screen.AllScreens,s=>s.DeviceName==C.Settings.ScreenDevice);screen.SelectedIndex=selected<0?0:selected;screen.SelectedIndexChanged+=delegate{var screens=Screen.AllScreens;if(screen.SelectedIndex>=0&&screen.SelectedIndex<screens.Length){C.Settings.ScreenDevice=screens[screen.SelectedIndex].DeviceName;Apply();}};
   Ui.Label(display,"缩放",20,66,75);scaleField=Ui.Numeric(display,106,68,(decimal)C.Settings.CrosshairScale,.25m,4,v=>{if(editing)return;C.Settings.CrosshairScale=(float)v;Apply();},.05m);
   Ui.Label(display,"偏移 X / Y",20,111,84);xField=Ui.Numeric(display,106,114,C.Settings.CrosshairX,-2000,2000,v=>{if(editing)return;C.Settings.CrosshairX=(int)v;Apply();});xField.Width=88;yField=Ui.Numeric(display,210,114,C.Settings.CrosshairY,-2000,2000,v=>{if(editing)return;C.Settings.CrosshairY=(int)v;Apply();});yField.Width=88;
   Ui.Label(display,"相对于显示器中心 · 单位：像素",20,153,280,24,Ui.Small,Ui.Muted);
   var card=new CardPanel{Location=new Point(344,124),Size=new Size(592,152)};Page.Controls.Add(card);Ui.Label(card,"导入准星",20,14,300,28,Ui.Heading);
   code=Ui.Input(card,"",20,56,552);code.AccessibleName="准星码";InputField.SetPlaceholder(code,"支持 CS2、CS:GO、无畏契约准星码");Ui.Button(card,"导入",452,99,120,Import,true);
   editor=new CardPanel{Location=new Point(344,292),Size=new Size(592,236)};Page.Controls.Add(editor);BuildEditor();
   var saved=new CardPanel{Location=new Point(344,544),Size=new Size(592,158)};Page.Controls.Add(saved);
   Ui.Label(saved,"我的预设",20,13,360,28,Ui.Heading);presets=Ui.Combo(saved,20,58,348);Ui.Button(saved,"保存当前预设",384,54,188,SavePreset);
   Ui.Button(saved,"应用",20,106,104,LoadPreset);Ui.Button(saved,"删除",138,106,104,DeletePreset);Ui.Button(saved,"重置准星",452,106,120,ResetCrosshair);
   undo=Ui.Button(saved,"撤销",256,106,182,Undo);undo.Visible=false;
   FillPresets();Tick();
  }
  void BuildEditor(){editing=true;foreach(Control control in editor.Controls.Cast<Control>().ToArray())control.Dispose();var p=C.Settings.Crosshair;
   Ui.Label(editor,"形状",20,20,75);var shape=Ui.Combo(editor,98,22,154);shape.Items.AddRange(new object[]{"十字","圆环","方框","四点"});shape.SelectedIndex=p.Shape=="circle"?1:p.Shape=="square"?2:p.Shape=="quad"?3:0;shape.SelectedIndexChanged+=delegate{p.Shape=new[]{"cross","circle","square","quad"}[shape.SelectedIndex];Apply();};
   Ui.Label(editor,"长度",20,66,75);Ui.Numeric(editor,98,68,(decimal)p.Length,0,255,v=>{p.Length=(float)v;p.VerticalLength=(float)v;Apply();},.5m);
   Ui.Label(editor,"粗细",332,66,80);Ui.Numeric(editor,448,68,(decimal)p.Thickness,0,32,v=>{p.Thickness=(float)v;Apply();},.5m);
   Ui.Label(editor,"间距",20,110,75);Ui.Numeric(editor,98,112,(decimal)p.Gap,-3840,3840,v=>{p.Gap=(float)v;Apply();},.5m);
   Ui.Label(editor,"描边",332,110,80);Ui.Numeric(editor,448,112,(decimal)p.Outline,0,8,v=>{p.Outline=(float)v;Apply();},.5m);
   Ui.Check(editor,"中心点",20,157,p.Dot,v=>{p.Dot=v;Apply();}).Width=110;Ui.Check(editor,"T 形",176,157,p.TStyle,v=>{p.TStyle=v;Apply();}).Width=100;Ui.Check(editor,"外线",332,157,p.Outer,v=>{p.Outer=v;Apply();}).Width=100;
   Ui.Label(editor,"透明度",332,193,100);Ui.Numeric(editor,448,195,p.Alpha,0,255,v=>{p.Alpha=(int)v;Apply();});if(C.Window.UiScale!=1)foreach(Control child in editor.Controls)child.Scale(new SizeF(C.Window.UiScale,C.Window.UiScale));editing=false;
  }
  void Apply(){if(editing)return;C.Settings.Crosshair.Validate();preview.Profile=C.Settings.Crosshair;preview.PreviewScale=C.Settings.CrosshairScale;preview.Invalidate();C.UpdateCrosshair();C.Save();Tick();}
  void Import(){try{var p=CrosshairImport.Parse(code.Text);RememberCrosshair("导入准星");C.Settings.Crosshair=p;C.Settings.CrosshairScale=2;C.Settings.CrosshairX=0;C.Settings.CrosshairY=0;RefreshSettings();C.Window.SetStatus("已导入 "+p.Source+" 静态准星");}catch(Exception ex){C.Window.SetStatus(ex.Message);}}
  void ChooseColor(){var p=C.Settings.Crosshair;using(var d=new ColorDialog{Color=Color.FromArgb(p.Red,p.Green,p.Blue),FullOpen=true})if(d.ShowDialog(C.Window)==DialogResult.OK){p.Red=d.Color.R;p.Green=d.Color.G;p.Blue=d.Color.B;Apply();}}
  void FillPresets(){presets.Items.Clear();foreach(var p in C.Settings.Presets)presets.Items.Add(p);if(presets.Items.Count>0)presets.SelectedIndex=presets.Items.Count-1;}
  void SavePreset(){if(C.Settings.Presets.Count>=100){C.Window.SetStatus("最多保存 100 个预设");return;}string name=Prompt.Ask(C.Window,"保存准星",C.Settings.Crosshair.Name);if(string.IsNullOrWhiteSpace(name))return;C.Settings.Presets.Add(new CrosshairPreset{Name=name.Trim(),Profile=C.Settings.Crosshair.Clone(),Scale=C.Settings.CrosshairScale,X=C.Settings.CrosshairX,Y=C.Settings.CrosshairY});C.Save();FillPresets();}
  void LoadPreset(){var p=presets.SelectedItem as CrosshairPreset;if(p==null||p.Profile==null)return;RememberCrosshair("应用预设");C.Settings.Crosshair=p.Profile.Clone();if(p.Scale.HasValue)C.Settings.CrosshairScale=Math.Max(.25f,Math.Min(4,p.Scale.Value));if(p.X.HasValue)C.Settings.CrosshairX=Math.Max(-2000,Math.Min(2000,p.X.Value));if(p.Y.HasValue)C.Settings.CrosshairY=Math.Max(-2000,Math.Min(2000,p.Y.Value));RefreshSettings();}
  void DeletePreset(){var p=presets.SelectedItem as CrosshairPreset;if(p==null)return;int index=C.Settings.Presets.IndexOf(p);SetUndo("删除预设",()=>{C.Settings.Presets.Insert(Math.Min(index,C.Settings.Presets.Count),p);FillPresets();C.Save();});C.Settings.Presets.Remove(p);FillPresets();C.Save();}
  void RefreshSettings(){editing=true;try{scaleField.Value=(decimal)C.Settings.CrosshairScale;xField.Value=C.Settings.CrosshairX;yField.Value=C.Settings.CrosshairY;}finally{editing=false;}BuildEditor();Apply();}
  void SetUndo(string action,Action restore){undoAction=restore;undoUntil=DateTime.UtcNow.AddSeconds(15);undo.Text="撤销（15 秒）";undo.AccessibleName="撤销"+action;undo.Visible=true;}
  void RememberCrosshair(string action){var profile=C.Settings.Crosshair.Clone();float scale=C.Settings.CrosshairScale;int x=C.Settings.CrosshairX,y=C.Settings.CrosshairY;SetUndo(action,()=>{C.Settings.Crosshair=profile;C.Settings.CrosshairScale=scale;C.Settings.CrosshairX=x;C.Settings.CrosshairY=y;RefreshSettings();});}
  void ResetCrosshair(){RememberCrosshair("重置准星");C.Settings.Crosshair=new CrosshairProfile();C.Settings.CrosshairScale=2;C.Settings.CrosshairX=C.Settings.CrosshairY=0;RefreshSettings();}
  void Undo(){if(undoAction==null||DateTime.UtcNow>undoUntil){undo.Visible=false;undoAction=null;return;}var restore=undoAction;undoAction=null;undo.Visible=false;restore();}
  public override void Tick(){if(undo!=null&&undoAction!=null&&DateTime.UtcNow>undoUntil){undoAction=null;undo.Visible=false;}toggle.Text=C.Settings.CrosshairVisible?"关闭准星":"开启准星";source.Text=C.Settings.Crosshair.Source;}
 }
 internal static class Prompt {
  public static string Ask(Form owner,string title,string value){using(var f=new Form{Text=title,ClientSize=new Size(400,130),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,BackColor=Ui.Bg}){var t=Ui.Input(f,value,20,22,360);t.MaxLength=60;var b=Ui.Button(f,"保存",260,75,120,()=>{f.DialogResult=DialogResult.OK;},true);f.AcceptButton=b;return f.ShowDialog(owner)==DialogResult.OK?t.Text:null;}}
 }
}
