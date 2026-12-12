using System;
using System.Drawing;
using System.Windows.Forms;
namespace RxToolbox {
 internal static class NvidiaVibranceSmoke {
  [STAThread] static void Main(){
   Application.EnableVisualStyles();
   using(var first=new NvidiaVibranceHotkey(()=>true))using(var second=new NvidiaVibranceHotkey(()=>true)){
    Keys key=Keys.Control|Keys.Alt|Keys.Shift|Keys.F24;
    first.Bind(key);first.Bind(key);bool conflict=false;try{second.Bind(key);}catch(InvalidOperationException){conflict=true;}
    if(!conflict)throw new Exception("Hotkey conflict not detected");
    first.Bind(Keys.None);second.Bind(key);second.Bind(Keys.None);
    Console.WriteLine("PASS native hotkey binding, same-key rebinding, conflict detection and release");
   }
   using(var desktop=new NvidiaVibranceHotkey(()=>false))using(var other=new NvidiaVibranceHotkey(()=>true)){
    Keys key=Keys.Control|Keys.Alt|Keys.Shift|Keys.F24;desktop.Bind(key);other.Bind(key);
    Console.WriteLine("PASS desktop binding releases the shortcut so other apps retain keyboard input");
   }
   using(var bridge=new NvidiaVibranceBridge())Console.WriteLine("PASS live NVIDIA bridge; RTX Dynamic Vibrance="+NvidiaVibranceBridge.State(bridge.Call("nvapp_overlay_get_status",new{})));
   using(var module=new NvidiaFiltersModule(new ToolContext{Settings=new Settings()}))using(var form=new Form{ClientSize=new Size(960,780),ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-30000,-30000)}){
    form.Controls.Add(module.View);module.View.Bounds=new Rectangle(12,12,936,756);form.Show();Application.DoEvents();
    using(var bitmap=new Bitmap(form.ClientSize.Width,form.ClientSize.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save("build/nvidia-vibrance-ui.png");}
   }
  }
 }
}
