using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RxToolbox {
 internal sealed class PendingRestart {
  internal readonly string Key;internal readonly DateTime ExpiresAt;
  internal PendingRestart(ServerEntry server,DateTime now){Key=server.Key;ExpiresAt=now.AddSeconds(server.Round.Remaining(0));}
  internal bool IsValid(IEnumerable<ServerEntry> servers,DateTime now,Func<ServerEntry,bool> enabled){var server=servers.FirstOrDefault(s=>s.Key==Key);return now<ExpiresAt&&server!=null&&enabled(server)&&RestartReminder.IsDue(server);}
 }
 internal sealed class RestartWatchDialog : Form {
  readonly CheckedListBox servers;readonly Label summary;readonly FlatButton confirm;
  internal List<string> SelectedKeys {get{return servers.CheckedItems.Cast<ServerEntry>().Select(server=>server.Key).ToList();}}
  internal RestartWatchDialog(IEnumerable<ServerEntry> entries,IEnumerable<string> selected,bool listening){
   Text="重启提醒 · 选择关注的服务器";ClientSize=new Size(520,520);StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;BackColor=Ui.Bg;ForeColor=Ui.Text;Font=Ui.Body;
   Ui.Label(this,"选择关注的服务器",20,14,360,32,Ui.Heading);
   Ui.Label(this,"确定后开始监听，服务器重启前 1 分钟提醒。",20,52,480,28,Ui.Small,Ui.Muted);
   servers=new CheckedListBox{Bounds=new Rectangle(20,92,480,318),CheckOnClick=true,BorderStyle=BorderStyle.FixedSingle,Font=Ui.Body,BackColor=Ui.Card,ForeColor=Ui.Text,AccessibleName="重启提醒关注的服务器"};Controls.Add(servers);
   var keys=new HashSet<string>(selected??Enumerable.Empty<string>());foreach(var server in entries.Where(server=>server.ShortName.Trim()!="兑换服"))servers.Items.Add(server,keys.Contains(server.Key));
   Ui.Button(this,"全选",400,14,100,()=>{for(int i=0;i<servers.Items.Count;i++)servers.SetItemChecked(i,true);});
   summary=Ui.Label(this,"",20,420,480,28,Ui.Small,Ui.Muted);
   var stop=Ui.Button(this,"停止监听",20,466,120,()=>{DialogResult=DialogResult.Abort;Close();});stop.Enabled=listening;
   var cancel=Ui.Button(this,"取消",154,466,120,()=>{DialogResult=DialogResult.Cancel;Close();});
   confirm=Ui.Button(this,"确定并开始监听",288,466,212,()=>{if(SelectedKeys.Count==0)return;DialogResult=DialogResult.OK;Close();},true);
   Action<int> update=count=>{confirm.Enabled=count>0;summary.Text=count==0?"请至少选择一个服务器。":"已选 "+count+" 个服务器";};update(servers.CheckedItems.Count);
   servers.ItemCheck+=delegate(object sender,ItemCheckEventArgs e){int count=servers.CheckedItems.Count+(e.NewValue==CheckState.Checked?1:0)-(e.CurrentValue==CheckState.Checked?1:0);update(count);};
   AcceptButton=confirm;CancelButton=cancel;AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
  }
 }
 internal static class ReminderPreferences {
  internal static void Edit(ToolContext context){
   var settings=context.Settings;
   IEnumerable<string> selected=settings.RestartReminderFollowedOnly?(settings.RestartReminderServers??new List<string>()):settings.RestartReminderEnabled?context.Rounds.Servers.Select(server=>server.Key):Enumerable.Empty<string>();
   using(var dialog=new RestartWatchDialog(context.Rounds.Servers,selected,settings.RestartReminderEnabled)){
    ThemeManager.Apply(settings.Theme,dialog);
    var result=dialog.ShowDialog(context.Window);if(result==DialogResult.OK){settings.RestartReminderServers=dialog.SelectedKeys;settings.RestartReminderFollowedOnly=true;settings.RestartReminderEnabled=true;context.Save();context.Window.SetStatus("已开始监听 "+settings.RestartReminderServers.Count+" 个服务器，重启前 1 分钟提醒。");}
    else if(result==DialogResult.Abort){settings.RestartReminderEnabled=false;context.Save();context.Window.SetStatus("已停止重启提醒监听。");}
   }
  }
 }
 internal static class Shortcut {
  internal static bool TryParse(string text,out uint modifiers,out uint key){
   modifiers=key=0;try{var keys=(Keys)new KeysConverter().ConvertFromInvariantString(text);key=(uint)(keys&Keys.KeyCode);if((keys&Keys.Control)!=0)modifiers|=2;if((keys&Keys.Alt)!=0)modifiers|=1;if((keys&Keys.Shift)!=0)modifiers|=4;return (modifiers&3)!=0&&key>0&&key<=255&&key!=(uint)Keys.ControlKey&&key!=(uint)Keys.ShiftKey&&key!=(uint)Keys.Menu&&key!=(uint)Keys.LWin&&key!=(uint)Keys.RWin;}catch{return false;}
  }
  internal static TextBox Capture(Control parent,int x,int y,string value,int width=452){
   var input=Ui.Input(parent,value,x,y,width);input.ReadOnly=true;input.AccessibleName="按下 Ctrl 或 Alt 组合快捷键";
   input.KeyDown+=delegate(object sender,KeyEventArgs e){e.SuppressKeyPress=true;e.Handled=true;if(e.KeyCode==Keys.ControlKey||e.KeyCode==Keys.ShiftKey||e.KeyCode==Keys.Menu)return;string text=new KeysConverter().ConvertToInvariantString(e.KeyData);uint modifiers,key;if(TryParse(text,out modifiers,out key))input.Text=text;};return input;
  }
 }
}
