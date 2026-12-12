using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
namespace RxToolbox {
 internal sealed class AutoJoinModule : ToolModule {
  public override string Title {get{return "自动进服";}}public override string Symbol {get{return "→";}}
  readonly CardPanel selection,task;
  readonly FluentCheck noVip;readonly FlatButton reminderButton;
  readonly TableLayoutPanel servers;readonly FlatButton start;readonly Label status,metrics;readonly List<FluentCheck> checks=new List<FluentCheck>();readonly List<Label> counts=new List<Label>();readonly List<string> keys=new List<string>();readonly Timer feedback=new Timer{Interval=200};
  public AutoJoinModule(ToolContext context):base(context){
   Header("自动进服","");
   selection=new CardPanel{Location=new Point(0,124),Size=new Size(936,292)};Page.Controls.Add(selection);
   Ui.Label(selection,"目标服务器",24,16,150,30,Ui.Heading);
   reminderButton=Ui.Button(selection,"开启重启提醒",516,16,220,()=>{ReminderPreferences.Edit(C);Tick();});
   start=Ui.Button(selection,"开始自动进服",744,16,168,Toggle,true);
   noVip=Ui.Check(selection,"无 VIP（至少 8 个空位才进服）",188,20,C.Settings.AutoJoinNoVip,v=>{C.Settings.AutoJoinNoVip=v;C.Save();});noVip.Width=320;
   servers=new TableLayoutPanel{Location=new Point(24,64),Size=new Size(900,200),BackColor=Ui.Card,ColumnCount=2};
   servers.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   servers.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   selection.Controls.Add(servers);
   task=new CardPanel{Location=new Point(0,436),Size=new Size(936,104)};Page.Controls.Add(task);
   Ui.Label(task,"任务状态",24,14,180,30,Ui.Heading);status=Ui.Label(task,"选择服务器后开始监听",212,14,700,30,Ui.Body,Ui.Accent);
   metrics=Ui.Label(task,"",24,50,888,30,Ui.Small,Ui.Muted);
   C.Rounds.Changed+=UpdateServers;UpdateServers();feedback.Tick+=delegate{Tick();};feedback.Start();Tick();
  }
  int Scale(int pixels){return (int)Math.Round(pixels*C.Window.UiScale);}
  void UpdateServers(){
   if(Page.IsDisposed||keys.Count==C.Rounds.Servers.Count)return;
   servers.SuspendLayout();
   try{
    foreach(var server in C.Rounds.Servers){
     string key=server.Key;
     if(keys.Contains(key))continue;
     int index=keys.Count;keys.Add(key);
     if(index%2==0){
      servers.RowCount++;
      servers.RowStyles.Add(new RowStyle(SizeType.Percent,1));
     }
     var tile=new CardPanel{Size=new Size(Scale(438),Scale(36)),Dock=DockStyle.Fill,Margin=new Padding(0,0,Scale(12),Scale(4)),Cursor=Cursors.Hand};
     var check=Ui.Check(tile,server.ShortName,Scale(10),Scale(3),key==C.Settings.SelectedServer,v=>Tick());
     check.Size=new Size(Scale(260),Scale(check.Height));
     check.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
     checks.Add(check);
     var number=Ui.Label(tile,"等待查询",Scale(286),Scale(4),Scale(138),Scale(28),Ui.Small,Ui.Muted);
     number.Anchor=AnchorStyles.Top|AnchorStyles.Right;
     number.TextAlign=ContentAlignment.MiddleRight;counts.Add(number);
     Action toggle=delegate{if(!C.AutoJoin.Running){check.Checked=!check.Checked;Tick();}};
     tile.Click+=delegate{toggle();};number.Click+=delegate{toggle();};
     servers.Controls.Add(tile,index%2,index/2);
    }
    servers.Height=Scale(40*Math.Max(5,servers.RowCount));
    selection.Height=servers.Bottom+Scale(28);
    task.Top=selection.Bottom+Scale(20);
   }finally{servers.ResumeLayout(true);}
   View.PerformLayout();
  }
  void Toggle(){if(C.AutoJoin.Running)C.AutoJoin.Stop();else{var selected=new List<ServerEntry>();for(int i=0;i<checks.Count;i++)if(checks[i].Checked){var entry=C.Rounds.Servers.Find(s=>s.Key==keys[i]);if(entry!=null)selected.Add(entry);}try{C.AutoJoin.Start(selected,noVip.Checked);C.AutoJoin.Tick();}catch(Exception ex){C.Window.SetStatus(ex.Message);}}Tick();}
  public override void Tick(){if(!Page.Visible)return;var join=C.AutoJoin;int selected=0;for(int i=0;i<checks.Count;i++){if(checks[i].Checked)selected++;checks[i].Enabled=!join.Running;var entry=C.Rounds.Servers.Find(s=>s.Key==keys[i]);if(entry==null)continue;counts[i].Text=entry.InfoError!=null?"查询失败":entry.Info==null?"等待查询":entry.Info.Players+" / "+entry.Info.MaxPlayers+" 人";counts[i].ForeColor=entry.InfoError!=null?Ui.Muted:entry.Info!=null&&entry.Info.Players<entry.Info.MaxPlayers?Ui.Accent:Ui.Muted;}
   start.Text=join.Running?"取消自动进服":"开始自动进服";start.Enabled=join.Running||selected>0;
   noVip.Enabled=!join.Running;reminderButton.Text=C.Settings.RestartReminderEnabled?"重启提醒（监听中）":"开启重启提醒";reminderButton.Selected=C.Settings.RestartReminderEnabled;reminderButton.Invalidate();
   status.Text=join.Running?(join.Querying?"● 正在查询人数" : "● 等待下一轮 · "+(join.NextQueryMs/1000f).ToString("0.0")+" 秒"):string.IsNullOrEmpty(join.Status)?"已选 "+selected+" 个服务器":join.Status;
   var elapsed=join.Elapsed;
   metrics.Text="运行时间  "+((int)elapsed.TotalHours).ToString("00")+":"+elapsed.Minutes.ToString("00")+":"+elapsed.Seconds.ToString("00")+(noVip.Checked?"  ·  无 VIP：至少 8 个空位才进服":"");
  }
  public override void Dispose(){feedback.Dispose();C.Rounds.Changed-=UpdateServers;base.Dispose();}
 }
}
