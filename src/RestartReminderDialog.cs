using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RxToolbox {
 internal sealed class RestartReminderDialog : Form {
  readonly List<string> servers=new List<string>();
  readonly Label serverNames,launchError;

  internal RestartReminderDialog(IEnumerable<string> due,Action launchGame){
   SuspendLayout();
   Text="服务器重启提醒";ClientSize=new Size(560,312);StartPosition=FormStartPosition.Manual;
   FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;BackColor=Ui.Card;
   DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);
   Ui.Label(this,Text,28,20,504,50,Ui.Title);
   Ui.Label(this,"以下服务器已进入重启倒计时，请准备进服。",28,76,504,28);
   var namesPanel=new Panel{Bounds=new Rectangle(28,116,504,112),BackColor=Ui.Bg};
   Controls.Add(namesPanel);
   serverNames=Ui.Label(namesPanel,"",16,8,472,96,Ui.Heading,Ui.Accent);
   serverNames.UseMnemonic=false;
   launchError=Ui.Label(this,"",28,232,504,26,Ui.Small,Color.Firebrick);
   var close=Ui.Button(this,"关闭",292,258,108,()=>{DialogResult=DialogResult.Cancel;Close();});
   Ui.Button(this,"启动 GMod",412,258,120,()=>{
    try{launchGame();}
    catch(Exception ex){Log.Write(ex);launchError.Text="无法启动 GMod，请检查 Steam 是否可用。";return;}
    DialogResult=DialogResult.OK;Close();
   },true);
   AcceptButton=close;CancelButton=close;ActiveControl=close;
   AddServers(due);
   AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
   ResumeLayout(true);
  }

  internal void AddServers(IEnumerable<string> due){
   servers.AddRange(due.Distinct(StringComparer.Ordinal).Where(name=>!servers.Contains(name)));
   serverNames.Text=string.Join("、",servers);
  }

  internal void ShowAbove(Form owner){
   using(var shade=new Shade()){
    EventHandler fit=delegate{
     Rectangle area=owner.RectangleToScreen(owner.ClientRectangle);
     shade.Bounds=area;
     Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
    };
    owner.LocationChanged+=fit;owner.ClientSizeChanged+=fit;SizeChanged+=fit;
    try{
     fit(owner,EventArgs.Empty);
     shade.Show(owner);
     ShowDialog(shade);
    }finally{
     SizeChanged-=fit;owner.LocationChanged-=fit;owner.ClientSizeChanged-=fit;
    }
   }
  }

  protected override void OnSizeChanged(EventArgs e){
   base.OnSizeChanged(e);
   if(Width<2||Height<2)return;
   using(var path=Ui.Round(new RectangleF(0,0,Width,Height),12*DeviceDpi/96f)){
    var previous=Region;Region=new Region(path);if(previous!=null)previous.Dispose();
   }
  }

  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);
   e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   using(var border=Ui.Round(new RectangleF(.5f,.5f,Width-1,Height-1),12*DeviceDpi/96f))
   using(var pen=new Pen(Ui.Border))e.Graphics.DrawPath(pen,border);
  }

  sealed class Shade : Form {
   internal Shade(){
    FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
    AutoScaleMode=AutoScaleMode.None;BackColor=Color.FromArgb(30,38,50);Opacity=.48;
   }
   protected override bool ShowWithoutActivation {get{return true;}}
  }
 }
}
