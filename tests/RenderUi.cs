using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace RxToolbox {
 internal static class RenderUi {
  const uint GetOwner=4;
  [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr window);
  [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr window,uint command);
  static void Capture(Control view,string file){view.CreateControl();using(var b=new Bitmap(view.Width,view.Height)){
   view.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
   // DrawToBitmap does not preserve overlapping child z-order; composite the root overlay last.
   foreach(var toast in view.Controls.OfType<ToastNotification>().Where(t=>t.Visible))using(var layer=new Bitmap(toast.Width,toast.Height))using(var g=Graphics.FromImage(b)){
    toast.DrawToBitmap(layer,new Rectangle(Point.Empty,layer.Size));var origin=view is Form?new Point(view.PointToScreen(Point.Empty).X-view.Left,view.PointToScreen(Point.Empty).Y-view.Top):Point.Empty;
    g.SetClip(new Rectangle(origin,view.ClientSize));g.TranslateTransform(origin.X+toast.Left,origin.Y+toast.Top);if(toast.Region!=null)g.SetClip(toast.Region,System.Drawing.Drawing2D.CombineMode.Intersect);g.DrawImageUnscaled(layer,0,0);
   }
   b.Save(file,ImageFormat.Png);
  }}
  static void Prepare(Form form){form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-30000,-30000);form.Show();}
  static void WaitForPage(MainWindow form){
   var page=All(form).OfType<ScrollViewport>().Single(view=>view.Visible);
   var elapsed=Stopwatch.StartNew();
   while(page.Top!=0&&elapsed.ElapsedMilliseconds<1000){Application.DoEvents();System.Threading.Thread.Sleep(5);}
   if(page.Bounds!=page.Parent.ClientRectangle)throw new InvalidOperationException("Page bounds "+page.Bounds+" do not match the host "+page.Parent.ClientRectangle);
  }
  static IEnumerable<Control> All(Control parent){foreach(Control child in parent.Controls){yield return child;foreach(var nested in All(child))yield return nested;}}
  static void HoverReview(Form form){
   var flags=BindingFlags.NonPublic|BindingFlags.Instance;var check=All(form).OfType<FluentCheck>().Single(c=>c.Text=="核弹红色");
   foreach(var button in All(form).OfType<FlatButton>().Where(b=>b.Text=="保存"||b.Text=="计时颜色")){
    typeof(FlatButton).GetMethod("OnMouseEnter",flags).Invoke(button,new object[]{EventArgs.Empty});button.Refresh();
    typeof(FlatButton).GetMethod("OnMouseLeave",flags).Invoke(button,new object[]{EventArgs.Empty});button.Refresh();
    typeof(Control).GetMethod("OnMouseEnter",flags).Invoke(check,new object[]{EventArgs.Empty});check.Refresh();
    typeof(Control).GetMethod("OnMouseLeave",flags).Invoke(check,new object[]{EventArgs.Empty});check.Refresh();
   }
   Capture(form,"build/ui-review/timer-designer-hover.png");
  }
  static void ToastReview(MainWindow form){
   var flags=BindingFlags.NonPublic|BindingFlags.Instance;
   var toast=(ToastNotification)typeof(MainWindow).GetField("toast",flags).GetValue(form);
   form.ShowToast("✓ 复制成功",Ui.Accent);
   if(toast.Top!=-toast.Height||toast.Parent!=form||form.Controls.GetChildIndex(toast)!=0)throw new InvalidOperationException("Toast must start above the application and float above its pages");
   toast.Advance(60);Capture(form,"build/ui-review/broadcast-toast-enter.png");
   toast.Advance(300);
   if(toast.Top!=(int)(20*form.UiScale)||!toast.Visible||toast.Region.IsVisible(0,0))throw new InvalidOperationException("Toast must settle below the top with rounded corners");
   Capture(form,"build/ui-review/broadcast-toast.png");
   int settled=toast.Top;form.ShowToast("✓ 复制成功",Ui.Accent);
   if(toast.Top!=settled)throw new InvalidOperationException("Repeated copy must keep the visible toast in place");
   typeof(MainWindow).GetMethod("SelectModule",flags).Invoke(form,new object[]{0});
   WaitForPage(form);
   if(!toast.Visible||form.Controls.GetChildIndex(toast)!=0)throw new InvalidOperationException("Toast must remain above the page after navigation");
   Capture(form,"build/ui-review/toast-over-page.png");
   toast.Advance(1990);Capture(form,"build/ui-review/broadcast-toast-exit.png");
   toast.Advance(2200);if(toast.Visible)throw new InvalidOperationException("Toast must disappear after sliding away");
  }
  static void FullscreenReview(){
   using(var dialog=new FullscreenRiskDialog()){
    Prepare(dialog);Capture(dialog,"build/ui-review/fullscreen-risk.png");
    var confirm=All(dialog).OfType<FlatButton>().Single(b=>b.Text=="了解风险并启用");
    var cancel=All(dialog).OfType<FlatButton>().Single(b=>b.Text=="取消");
    if(confirm.Enabled||dialog.AcceptButton!=cancel||dialog.CancelButton!=cancel)throw new Exception("Fullscreen consent must default to cancellation");
    confirm.PerformClick();if(dialog.DialogResult==DialogResult.OK)throw new Exception("Unacknowledged consent cannot enable fullscreen");
    cancel.PerformClick();if(dialog.DialogResult!=DialogResult.Cancel)throw new Exception("Cancel must reject consent");
   }
   using(var dialog=new FullscreenRiskDialog()){
    Prepare(dialog);All(dialog).OfType<FluentCheck>().Single().Checked=true;
    var confirm=All(dialog).OfType<FlatButton>().Single(b=>b.Text=="了解风险并启用");
    if(!confirm.Enabled)throw new Exception("Acknowledgement must enable explicit confirmation");
    confirm.PerformClick();if(dialog.DialogResult!=DialogResult.OK)throw new Exception("Explicit confirmation must succeed");
   }
  }
  static void DuplicateReview(){
   int stopped=0,acquired=0;
   using(var dialog=new DuplicateInstanceDialog(()=>{stopped++;return System.Threading.Tasks.Task.FromResult(0);},()=>{acquired++;return true;})){
    Prepare(dialog);Capture(dialog,"build/ui-review/duplicate-instance.png");
    All(dialog).OfType<FlatButton>().Single(b=>b.Text=="取消").PerformClick();
    if(stopped!=0||acquired!=0||dialog.DialogResult!=DialogResult.Cancel)throw new InvalidOperationException("Cancelling duplicate launch must leave the existing instance alone");
   }
   using(var dialog=new DuplicateInstanceDialog(()=>{stopped++;return System.Threading.Tasks.Task.FromResult(0);},()=>{acquired++;return true;})){
    Prepare(dialog);All(dialog).OfType<FlatButton>().Single(b=>b.Text=="关闭上一个程序").PerformClick();
    if(stopped!=1||acquired!=1||dialog.DialogResult!=DialogResult.OK)throw new InvalidOperationException("Replacement must close the previous instance and acquire ownership before continuing");
   }
   int attempts=0;
   using(var dialog=new DuplicateInstanceDialog(()=>{if(attempts++==0)throw new IOException("权限不足");return System.Threading.Tasks.Task.FromResult(0);},()=>true)){
    Prepare(dialog);var button=All(dialog).OfType<FlatButton>().Single(b=>b.Text=="关闭上一个程序");button.PerformClick();
    if(!button.Enabled||dialog.DialogResult==DialogResult.OK)throw new InvalidOperationException("Failed replacement must allow retry without starting another instance");
    Capture(dialog,"build/ui-review/duplicate-instance-error.png");button.PerformClick();
    if(dialog.DialogResult!=DialogResult.OK)throw new InvalidOperationException("Retry must be able to continue after the previous failure");
   }
  }
  static void SeedDetails(MainWindow form){
   var flags=BindingFlags.Instance|BindingFlags.NonPublic;
   var module=((List<IToolModule>)typeof(MainWindow).GetField("modules",flags).GetValue(form)).OfType<ServerDetailsModule>().Single();
   var service=(ServerDetailsService)typeof(ServerDetailsModule).GetField("service",flags).GetValue(module);var data=service.Snapshot;
   data.Info=new A2sInfo{Name="服务器信息 · 离线渲染样例",Map="rx_site19_cn_gamma_final",Game="CN Gmod:SCP集合社区",Folder="garrysmod",AppId=4000,System="Linux",Version="2026.11.15",Password=false,Vac=true,Bots=0,Players=4,MaxPlayers=70,Latency=38};
   data.Players=new[]{new A2sPlayer{Name="短时在线玩家",DurationSeconds=30},new A2sPlayer{Name="中文玩家 ❤",DurationSeconds=3661},new A2sPlayer{Name="在线超过一天",DurationSeconds=90061},new A2sPlayer{Name="玩家 & 符号",DurationSeconds=3600}};
   data.AttemptedAt=data.InfoAt=data.PlayersAt=DateTime.UtcNow;
   typeof(ServerDetailsModule).GetMethod("Render",flags).Invoke(module,null);
   var list=All(module.View).OfType<ListView>().Single();
   if(list.Items[0].SubItems[1].Text!="在线超过一天"||list.Items[0].SubItems[2].Text!="25:01:01")throw new InvalidOperationException("Server players must be displayed by duration descending");
  }
  static void ListScrollbarReview(MainWindow form,Control page,bool horizontal){
   var list=All(page).OfType<ServerListView>().Single();
   var bar=All(page).OfType<ServerListFrame>().Single().Controls.OfType<SlimScroll>().Single(s=>s.AccessibleName==(horizontal?"列表横向滚动条":"列表纵向滚动条"));
   int originalCount=list.Items.Count;
   var lastColumn=list.Columns[list.Columns.Count-1];
   int originalWidth=lastColumn.Width;
   if(horizontal)lastColumn.Width+=list.Width/3;
   else for(int i=0;i<16;i++)list.Items.Add(new ListViewItem(Enumerable.Repeat("—",list.Columns.Count).ToArray()));
   list.Refresh();
   if(!bar.Visible||bar.Maximum<=0)throw new InvalidOperationException("Overflow must show a custom scrollbar with a usable range");
   Capture(form,horizontal?"build/ui-review/server-info-horizontal.png":"build/ui-review/rounds-vertical.png");
   var flags=BindingFlags.Instance|BindingFlags.NonPublic;
   int grip=bar.DeviceDpi*8/96;
   var start=horizontal?new Point(grip,bar.Height/2):new Point(bar.Width/2,grip);
   var end=horizontal?new Point(bar.Width-1,start.Y):new Point(start.X,bar.Height-1);
   typeof(SlimScroll).GetMethod("OnMouseDown",flags).Invoke(bar,new object[]{new MouseEventArgs(MouseButtons.Left,1,start.X,start.Y,0)});
   typeof(SlimScroll).GetMethod("OnMouseMove",flags).Invoke(bar,new object[]{new MouseEventArgs(MouseButtons.Left,0,end.X,end.Y,0)});
   typeof(SlimScroll).GetMethod("OnMouseUp",flags).Invoke(bar,new object[]{new MouseEventArgs(MouseButtons.Left,1,end.X,end.Y,0)});
   bool moved=horizontal?list.Items[0].Bounds.Left<0:list.TopItem.Index>0;
   if(bar.Value!=bar.Maximum||!moved)throw new InvalidOperationException("Dragging the custom scrollbar must move the native list to its last position");
   typeof(SlimScroll).GetMethod("OnKeyDown",flags).Invoke(bar,new object[]{new KeyEventArgs(Keys.Home)});
   if(bar.Value!=0)throw new InvalidOperationException("The custom scrollbar must respond to keyboard navigation");
   list.ScrollBy(horizontal?list.Width:0,horizontal?0:list.GetItemRect(0).Height*list.Items.Count);
   if(bar.Value!=bar.Maximum)throw new InvalidOperationException("Native list movement must update the custom thumb");
   list.ScrollBy(horizontal?-list.Width:0,horizontal?0:-list.GetItemRect(0).Height*list.Items.Count);
   lastColumn.Width=originalWidth;
   while(list.Items.Count>originalCount)list.Items.RemoveAt(list.Items.Count-1);
   list.Refresh();
   if(horizontal&&bar.Visible)throw new InvalidOperationException("The horizontal scrollbar must disappear when the columns fit");
  }

  static void NvidiaScrollbarReview(MainWindow form,ScrollViewport page){
   var bar=page.Controls.OfType<SlimScroll>().Single();
   var buttons=All(page).OfType<FlatButton>().Where(b=>b.Text=="一键启用"||b.Text=="恢复原有配置"||b.Text=="正在处理…").ToArray();
   if(bar.Visible||buttons.Length!=1||buttons.Any(b=>!page.ClientRectangle.Contains(page.RectangleToClient(b.RectangleToScreen(b.ClientRectangle)))))
    throw new InvalidOperationException("NVIDIA actions must fit at the minimum window size with no page scrollbar");
   var logs=All(page).OfType<TextBox>().Single(t=>t.Multiline);
   if(!page.ClientRectangle.Contains(page.RectangleToClient(logs.RectangleToScreen(logs.ClientRectangle))))throw new InvalidOperationException("NVIDIA logs must fit the small window");
   Capture(form,"build/ui-review/nvidia-small.png");
  }

  static void ServerSelectionReview(List<IToolModule> modules){
   var names=EndpointCatalog.Servers.Select(server=>server.ShortName).ToArray();
   var rounds=All(modules[0].View).OfType<ServerListView>().Single();
   var details=All(modules[1].View).OfType<SelectField>().Single();
   var grid=All(modules[3].View).OfType<TableLayoutPanel>().Single();
   var checks=All(grid).OfType<FluentCheck>().ToArray();
   if(!rounds.Items.Cast<ListViewItem>().Select(item=>item.Text).SequenceEqual(names))
    throw new InvalidOperationException("Round timing must list all built-in servers: "+string.Join(", ",rounds.Items.Cast<ListViewItem>().Select(item=>item.Text)));
   if(!details.Items.Cast<ServerEntry>().Select(server=>server.ShortName).SequenceEqual(names))
    throw new InvalidOperationException("Server details must list all built-in servers");
   var autoJoinNames=checks.OrderBy(check=>grid.GetRow(check.Parent)).ThenBy(check=>grid.GetColumn(check.Parent)).Select(check=>check.Text);
   if(!autoJoinNames.SequenceEqual(names))
    throw new InvalidOperationException("Auto-join must display all built-in servers in row order");
   if(!grid.Parent.ClientRectangle.Contains(grid.Bounds)||
      checks.Any(check=>!grid.ClientRectangle.Contains(check.Parent.Bounds)||
         check.Parent.Controls.Cast<Control>().Any(control=>!check.Parent.ClientRectangle.Contains(control.Bounds))))
    throw new InvalidOperationException("The auto-join grid must keep every server check inside the card after resizing");
   var reminder=All(modules[3].View).OfType<FlatButton>().Single(button=>button.Text=="开启重启提醒"||button.Text=="重启提醒（监听中）");
   var start=All(modules[3].View).OfType<FlatButton>().Single(button=>button.Text=="开始自动进服");
   int textWidth=TextRenderer.MeasureText(reminder.Text,reminder.Font,Size.Empty,TextFormatFlags.NoPadding).Width;
   if(!reminder.Visible||!reminder.Parent.ClientRectangle.Contains(reminder.Bounds)||reminder.Bounds.IntersectsWith(start.Bounds)||
      textWidth>reminder.Width-28*reminder.DeviceDpi/96)
    throw new InvalidOperationException("The restart reminder switch must fit beside the auto-join button");
  }

  static void RestartPopupReview(MainWindow form,ToolContext context){
   var flags=BindingFlags.Instance|BindingFlags.NonPublic;
   var tray=(NotifyIcon)typeof(MainWindow).GetField("tray",flags).GetValue(form);
   tray.Visible=false;
   var poll=typeof(MainWindow).GetMethod("CheckRestartReminders",flags);
   var server=context.Rounds.Servers[0];
   var later=context.Rounds.Servers[2];
   var exchange=context.Rounds.Servers.Single(entry=>entry.ShortName=="兑换服");
   var sample=new RoundSnapshot{Data=new ApiServer{rounds_left=0,round_time_left=60},Stamp=Stopwatch.GetTimestamp()};
   server.Round=exchange.Round=sample;
   try{
    poll.Invoke(form,null);
    if(tray.BalloonTipTitle!="服务器重启提醒"||!tray.BalloonTipText.Contains(server.ShortName)||tray.BalloonTipText.Contains(exchange.ShortName))
     throw new InvalidOperationException("The foreground reminder must also prepare the Windows notification");
    InspectRestartDialog(form,dialog=>{
     if(!All(dialog).OfType<Label>().Any(label=>label.Text==server.ShortName)||context.AutoJoin.Running)
      throw new InvalidOperationException("The modal must list the eligible server without starting auto-join");
     later.Round=sample;
     poll.Invoke(form,null);
     if(!All(dialog).OfType<Label>().Any(label=>label.Text==server.ShortName+"、"+later.ShortName)||!tray.BalloonTipText.Contains(later.ShortName))
      throw new InvalidOperationException("A later reminder must update the open modal and send another Windows notification");
     var shade=form.OwnedForms.Single(window=>window.Opacity<1);
     var area=form.RectangleToScreen(form.ClientRectangle);
     var position=new Point(area.Left+(area.Width-dialog.Width)/2,area.Top+(area.Height-dialog.Height)/2);
     if(!shade.Visible||shade.Bounds!=area||dialog.Location!=position||IsWindowEnabled(form.Handle)||
        GetWindow(shade.Handle,GetOwner)!=form.Handle||GetWindow(dialog.Handle,GetOwner)!=shade.Handle)
      throw new InvalidOperationException("The modal must be centered above a translucent shade that blocks the main window");
     CaptureRestartDialog(form,shade,dialog);
    });
   }finally{server.Round=later.Round=exchange.Round=null;}
  }

  static void CaptureRestartDialog(MainWindow form,Form shade,RestartReminderDialog dialog){
   using(var image=new Bitmap(form.Width,form.Height))
   using(var card=new Bitmap(dialog.Width,dialog.Height)){
    form.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
    dialog.DrawToBitmap(card,new Rectangle(Point.Empty,card.Size));
    using(var graphics=Graphics.FromImage(image))
    using(var tint=new SolidBrush(Color.FromArgb((int)Math.Round(shade.Opacity*255),shade.BackColor))){
     graphics.FillRectangle(tint,new Rectangle(shade.Left-form.Left,shade.Top-form.Top,shade.Width,shade.Height));
     graphics.TranslateTransform(dialog.Left-form.Left,dialog.Top-form.Top);
     graphics.SetClip(dialog.Region,System.Drawing.Drawing2D.CombineMode.Replace);
     graphics.DrawImageUnscaled(card,0,0);
    }
    image.Save("build/ui-review/restart-reminder.png",ImageFormat.Png);
   }
  }

  static void InspectRestartDialog(MainWindow form,Action<RestartReminderDialog> inspect){
   var flags=BindingFlags.Instance|BindingFlags.NonPublic;
   var field=typeof(MainWindow).GetField("restartDialog",flags);
   var elapsed=Stopwatch.StartNew();
   bool handled=false;Exception failure=null;
   using(var timer=new Timer{Interval=20}){
    timer.Tick+=delegate{
     var dialog=(RestartReminderDialog)field.GetValue(form);
     if(dialog==null)return;
     if(!dialog.Visible&&elapsed.ElapsedMilliseconds<2000)return;
     timer.Stop();
     try{
      if(!dialog.Visible)throw new InvalidOperationException("The restart modal never became visible");
      inspect(dialog);
      All(dialog).OfType<FlatButton>().Single(button=>button.Text=="关闭").PerformClick();
      if(dialog.DialogResult!=DialogResult.Cancel)throw new InvalidOperationException("Closing the reminder must only dismiss it");
     }catch(Exception ex){failure=ex;}
     finally{handled=true;if(dialog.Visible)dialog.Close();}
    };
    timer.Start();
    // Exercise the actual modal without relying on the test process owning the foreground.
    form.BeginInvoke((Action)delegate{typeof(MainWindow).GetMethod("PresentPendingRestartDialog",flags).Invoke(form,null);});
    while(!handled&&elapsed.ElapsedMilliseconds<2500){Application.DoEvents();System.Threading.Thread.Sleep(5);}
   }
   if(failure!=null)throw failure;
   if(!handled||field.GetValue(form)!=null||form.OwnedForms.Any(window=>window.Opacity<1)||!IsWindowEnabled(form.Handle))
    throw new InvalidOperationException("The restart modal must dismiss and restore interaction with the main window");
  }

  static void RestartTrayReview(MainWindow form,ToolContext context){
   form.Hide();
   var flags=BindingFlags.Instance|BindingFlags.NonPublic;
   var tray=(NotifyIcon)typeof(MainWindow).GetField("tray",flags).GetValue(form);
   tray.Visible=false;
   var server=context.Rounds.Servers[1];
   server.Round=new RoundSnapshot{Data=new ApiServer{rounds_left=0,round_time_left=59},Stamp=Stopwatch.GetTimestamp()};
   try{
    typeof(MainWindow).GetMethod("CheckRestartReminders",flags).Invoke(form,null);
    if(tray.BalloonTipTitle!="服务器重启提醒"||!tray.BalloonTipText.Contains(server.ShortName)||form.Visible)
     throw new InvalidOperationException("The background reminder must send the eligible server to the notification area");
    form.Show();form.Activate();
    InspectRestartDialog(form,dialog=>{
     if(!All(dialog).OfType<Label>().Any(label=>label.Text==server.ShortName))
      throw new InvalidOperationException("Returning to the app must show the pending reminder");
    });
   }finally{server.Round=null;}
  }

  static void RestartLaunchReview(){
   int launches=0;
   using(var dialog=new RestartReminderDialog(new[]{"测试服务器"},()=>launches++)){
    Prepare(dialog);
    if(launches!=0)throw new InvalidOperationException("Opening the reminder must wait for an explicit game launch");
    All(dialog).OfType<FlatButton>().Single(button=>button.Text=="启动 GMod").PerformClick();
    if(launches!=1||dialog.DialogResult!=DialogResult.OK)throw new InvalidOperationException("The GMod button must launch once and dismiss the reminder");
   }
  }

  [STAThread]static int Main(){try{Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Directory.CreateDirectory("build/ui-review");DuplicateReview();FullscreenReview();RestartLaunchReview();
   using(var form=new MainWindow()){
    form.AutomaticUpdatesEnabled=false;form.AutomaticTemplateUpdatesEnabled=false;form.AutomaticServerQueriesEnabled=false;
    var flags=BindingFlags.Instance|BindingFlags.NonPublic;
    var context=(ToolContext)typeof(MainWindow).GetField("context",flags).GetValue(form);
    context.Settings.ExperimentalFullscreen=false;context.Settings.TimerVisible=false;context.Settings.CrosshairVisible=false;
    context.Settings.RestartReminderEnabled=true;
    typeof(MainWindow).GetField("nextPoll",flags).SetValue(form,DateTime.MaxValue);
    var modules=(List<IToolModule>)typeof(MainWindow).GetField("modules",flags).GetValue(form);
    SeedDetails(form);Prepare(form);
    var select=typeof(MainWindow).GetMethod("SelectModule",flags);
    for(int i=0;i<modules.Count;i++){
     select.Invoke(form,new object[]{i});
     if(i==4){for(int pump=0;pump<20;pump++){Application.DoEvents();System.Threading.Thread.Sleep(25);}}
     WaitForPage(form);
     if(i==3)ServerSelectionReview(modules);
     Capture(form,"build/ui-review/page-"+i+".png");
     if(i==3)RestartPopupReview(form,context);
    }
    foreach(string mode in new[]{"light","dark"}){ThemeManager.Apply(mode,form);foreach(int index in new[]{3,4,6}){select.Invoke(form,new object[]{index});WaitForPage(form);Capture(form,"build/ui-review/refresh-"+mode+"-"+index+".png");}}
    select.Invoke(form,new object[]{0});
    for(int cycle=0;cycle<8;cycle++){form.Size=form.MinimumSize;form.ClientSize=new Size((int)(1200*form.UiScale),(int)(820*form.UiScale));form.Refresh();}
    WaitForPage(form);Capture(form,"build/ui-review/page-after-resize.png");
    ListScrollbarReview(form,modules[0].View,false);
    form.Size=form.MinimumSize;
    select.Invoke(form,new object[]{3});WaitForPage(form);ServerSelectionReview(modules);Capture(form,"build/ui-review/page-small.png");
    select.Invoke(form,new object[]{1});WaitForPage(form);Capture(form,"build/ui-review/server-info-small.png");
    var infoView=modules[1].View;
    var infoScroll=infoView.Controls.OfType<SlimScroll>().Single();infoScroll.Value=infoScroll.Maximum;
    Capture(form,"build/ui-review/server-info-players.png");
    ListScrollbarReview(form,infoView,true);
    select.Invoke(form,new object[]{4});WaitForPage(form);NvidiaScrollbarReview(form,(ScrollViewport)modules[4].View);
    select.Invoke(form,new object[]{5});WaitForPage(form);Capture(form,"build/ui-review/broadcast-small.png");
    var scroll=modules[5].View.Controls.OfType<SlimScroll>().Single();scroll.Value=scroll.Maximum;
    Capture(form,"build/ui-review/broadcast-scrolled.png");
    ToastReview(form);RestartTrayReview(form,context);
   }
   using(var form=new TimerDesigner(new TimerAppearance())){Prepare(form);Capture(form,"build/ui-review/timer-designer.png");HoverReview(form);form.Hide();}
   using(var bitmap=TimerRenderer.Render(new TimerAppearance(),TimerContent.Sample))bitmap.Save("build/ui-review/timer.png",ImageFormat.Png);
   Console.WriteLine("Rendered all pages, broadcast layouts, timer editor and timer overlay");return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
 }
}
