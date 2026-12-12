using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
namespace RxToolbox {
 internal static class MinimizePaintSmoke {
  static void Paint(Control control,Graphics g){
   foreach(string method in new[]{"OnPaintBackground","OnPaint"})
    control.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(control,new object[]{new PaintEventArgs(g,control.ClientRectangle)});
  }
  [STAThread] static int Main(){try{
   Application.EnableVisualStyles();Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
   using(var bitmap=new Bitmap(1000,900))using(var g=Graphics.FromImage(bitmap)){
    foreach(int width in new[]{0,1,2,3,4,130,936})foreach(int height in new[]{0,1,2,3,38,168}){
     using(var card=new CardPanel()){card.Size=new Size(width,height);Paint(card,g);}
     using(var button=new FlatButton()){button.Size=new Size(width,height);Paint(button,g);}
    }
    using(var path=Ui.Round(new RectangleF(0,0,20,20),0)){if(path.PointCount!=4)throw new Exception("Square fallback failed");}
   }
   using(var form=new MainWindow()){
    form.AutomaticUpdatesEnabled=false;form.AutomaticTemplateUpdatesEnabled=false;form.AutomaticServerQueriesEnabled=false;
    var flags=BindingFlags.Instance|BindingFlags.NonPublic;
    var context=(ToolContext)typeof(MainWindow).GetField("context",flags).GetValue(form);
    context.Settings.TimerVisible=false;context.Settings.CrosshairVisible=false;context.Settings.ExperimentalFullscreen=false;context.Settings.RestartReminderEnabled=false;
    typeof(MainWindow).GetField("nextPoll",flags).SetValue(form,DateTime.MaxValue);
    form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-30000,-30000);form.Show();
    typeof(MainWindow).GetMethod("SelectModule",flags).Invoke(form,new object[]{4});
    for(int j=0;j<25;j++){Application.DoEvents();System.Threading.Thread.Sleep(10);}
    var host=(Panel)typeof(MainWindow).GetField("host",flags).GetValue(form);Size normal=host.Size;
    for(int i=0;i<20;i++){
     form.WindowState=FormWindowState.Minimized;Application.DoEvents();
     host.Size=new Size(0,0);Application.DoEvents();
     form.WindowState=FormWindowState.Normal;host.Size=normal;Application.DoEvents();form.Refresh();
     using(var capture=new Bitmap(form.Width,form.Height)){
      form.DrawToBitmap(capture,new Rectangle(Point.Empty,capture.Size));
      int red=0;for(int x=0;x<capture.Width;x++)for(int y=0;y<capture.Height;y++){var c=capture.GetPixel(x,y);if(c.R>240&&c.G<30&&c.B<30)red++;}
      if(red>100)throw new Exception("Red paint-error placeholders after restore: "+red);
      if(i==19)capture.Save("build/minimize-paint-fixed.png");
     }
    }
   }
   Console.WriteLine("PASS tiny card/button painting and 20 NVIDIA page minimize/restore cycles without red error placeholders");return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
 }
}
