using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RxToolbox {
 internal sealed class ServerListView : ListView {
  const int ScrollMessage=0x1014;
  internal event Action ScrollChanged;

  public ServerListView(){
   DoubleBuffered=true;
   SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
  }

  protected override void OnHandleCreated(EventArgs e){
   base.OnHandleCreated(e);
   Native.SendMessage(Handle,0x1036,(IntPtr)0x10000,(IntPtr)0x10000);
  }

  protected override void WndProc(ref Message message){
   base.WndProc(ref message);
   switch(message.Msg){
    case 0x000F: // WM_PAINT
    case 0x0085: // WM_NCPAINT
    case 0x0114: // WM_HSCROLL
    case 0x0115: // WM_VSCROLL
    case 0x020A: // WM_MOUSEWHEEL
    case ScrollMessage:
     if(ScrollChanged!=null)ScrollChanged();
     break;
   }
  }

  internal void ScrollBy(int pixelsX,int pixelsY){
   Native.SendMessage(Handle,ScrollMessage,(IntPtr)pixelsX,(IntPtr)pixelsY);
  }
 }

 internal sealed class ServerListFrame : Panel {
  const int HorizontalBar=0,VerticalBar=1;
  readonly ServerListView list;
  readonly Panel viewport=new Panel{BackColor=Ui.Card};
  readonly SlimScroll horizontal=new SlimScroll(Orientation.Horizontal,true){BackColor=Ui.Card,AccessibleName="列表横向滚动条",Step=32,Visible=false};
  readonly SlimScroll vertical=new SlimScroll(Orientation.Vertical,true){BackColor=Ui.Card,AccessibleName="列表纵向滚动条",Step=1,Visible=false};
  readonly int[] columnWeights;
  readonly int totalColumnWeight;
  bool syncing,layingOut;

  internal ServerListFrame(ServerListView list){
   this.list=list;
   columnWeights=list.Columns.Cast<ColumnHeader>().Select(column=>column.Width).ToArray();
   totalColumnWeight=columnWeights.Sum();
   Bounds=list.Bounds;
   BackColor=Ui.Card;
   viewport.Controls.Add(list);
   list.Bounds=ClientRectangle;
   viewport.Size=ClientSize;
   Controls.Add(viewport);
   Controls.Add(horizontal);
   Controls.Add(vertical);
   list.HandleCreated+=delegate{FitColumns();SyncScrollbars();};
   list.SizeChanged+=delegate{FitColumns();SyncScrollbars();};
   list.ScrollChanged+=SyncScrollbars;
   horizontal.Changed+=delegate{ScrollFromBar(horizontal,HorizontalBar);};
   vertical.Changed+=delegate{ScrollFromBar(vertical,VerticalBar);};
   horizontal.MouseWheel+=delegate(object sender,MouseEventArgs e){ScrollWithWheel(horizontal,e);};
   vertical.MouseWheel+=delegate(object sender,MouseEventArgs e){ScrollWithWheel(vertical,e);};
  }

  protected override bool ScaleChildren {get{return false;}}
  protected override void OnLayout(LayoutEventArgs e){
   base.OnLayout(e);
   if(list==null||syncing||layingOut)return;
   layingOut=true;
   try{
    list.Bounds=ClientRectangle;
    SyncScrollbars();
   }finally{layingOut=false;}
  }

  void FitColumns(){
   int reserved=Math.Max(SystemInformation.VerticalScrollBarWidth,(int)Math.Ceiling(17*list.DeviceDpi/96.0))+4;
   int available=Math.Max(columnWeights.Length,list.Width-reserved);
   for(int i=0;i<columnWeights.Length;i++){
    int width=Math.Max(1,available*columnWeights[i]/totalColumnWeight);
    if(list.Columns[i].Width!=width)list.Columns[i].Width=width;
   }
  }

  void SyncScrollbars(){
   if(syncing||!list.IsHandleCreated||IsDisposed)return;
   NativeRect client;
   if(!GetClientRect(list.Handle,out client))return;
   syncing=true;
   try{
    // Clip the native scrollbars while the list keeps handling wheel and keyboard scrolling.
    viewport.Size=new Size(client.Right,client.Bottom);
    PlaceScrollbar(horizontal,HorizontalBar,new Rectangle(0,client.Bottom,Width,Height-client.Bottom));
    PlaceScrollbar(vertical,VerticalBar,new Rectangle(client.Right,0,Width-client.Right,client.Bottom));
   }finally{syncing=false;}
  }

  void PlaceScrollbar(SlimScroll bar,int axis,Rectangle bounds){
   bool show=bounds.Width>0&&bounds.Height>0;
   if(show){
    var info=ReadScrollInfo(axis);
    bar.Bounds=bounds;
    bar.SetRange(info.Limit,(int)info.Page,info.Position-info.Minimum);
    bar.TabStop=info.Limit>0;
   }
   bar.Visible=show;
  }

  void ScrollFromBar(SlimScroll bar,int axis){
   if(!list.IsHandleCreated)return;
   var info=ReadScrollInfo(axis);
   int delta=bar.Value-(info.Position-info.Minimum);
   if(delta==0)return;
   if(axis==HorizontalBar)list.ScrollBy(delta,0);
   else if(list.Items.Count>0)list.ScrollBy(0,delta*list.GetItemRect(0).Height);
   SyncScrollbars();
  }

  static void ScrollWithWheel(SlimScroll bar,MouseEventArgs e){
   int lines=SystemInformation.MouseWheelScrollLines;
   int amount=lines<0?bar.Viewport:bar.Step*lines;
   bar.Value-=e.Delta*amount/SystemInformation.MouseWheelScrollDelta;
   var handled=e as HandledMouseEventArgs;
   if(handled!=null)handled.Handled=true;
  }

  ScrollInfo ReadScrollInfo(int axis){
   var info=new ScrollInfo{Size=(uint)Marshal.SizeOf(typeof(ScrollInfo)),Mask=7}; // SIF_RANGE | SIF_PAGE | SIF_POS
   GetScrollInfo(list.Handle,axis,ref info);
   return info;
  }

  [StructLayout(LayoutKind.Sequential)]
  struct NativeRect {public int Left,Top,Right,Bottom;}

  [StructLayout(LayoutKind.Sequential)]
  struct ScrollInfo {
   public uint Size,Mask;
   public int Minimum,Maximum;
   public uint Page;
   public int Position,TrackPosition;
   internal int Limit {get{return Math.Max(0,Maximum-Minimum-Math.Max(0,(int)Page-1));}}
  }

  [DllImport("user32.dll")]
  static extern bool GetClientRect(IntPtr window,out NativeRect rect);
  [DllImport("user32.dll")]
  static extern bool GetScrollInfo(IntPtr window,int axis,ref ScrollInfo info);
 }
}
