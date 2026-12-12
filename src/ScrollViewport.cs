using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RxToolbox {
 internal sealed class ScrollViewport : Panel {
  public readonly Panel Content;
  readonly SlimScroll bar=new SlimScroll();
  readonly bool showScrollbar;
  int offset;
  bool laying;

  public ScrollViewport(Panel content,bool showScrollbar=true){
   this.showScrollbar=showScrollbar;
   DoubleBuffered=true;
   SetStyle(ControlStyles.ResizeRedraw,true);
   BackColor=Ui.Bg;
   Content=content;
   Content.AutoScrollMinSize=Size.Empty;
   Content.AutoScroll=false;
   Controls.Add(Content);
   Controls.Add(bar);
   bar.Changed+=delegate{offset=bar.Value;Arrange();};
   MouseWheel+=Wheel;
   Content.MouseWheel+=Wheel;
  }

  void Wheel(object sender,MouseEventArgs e){bar.Value-=e.Delta/SystemInformation.MouseWheelScrollDelta*60;}
  protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);Arrange();}
  protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);Arrange();}

  void Arrange(){
   if(laying||bar==null||Content==null)return;
   laying=true;
   try{
    int height=0;
    foreach(Control child in Content.Controls)height=Math.Max(height,child.Bottom+12);
    int maximum=Math.Max(0,height-ClientSize.Height);
    bar.SetRange(maximum,ClientSize.Height,offset);
    offset=bar.Value;
    bool visible=showScrollbar&&maximum>0;
    bar.Visible=visible;
    Content.Bounds=new Rectangle(0,-offset,Math.Max(1,ClientSize.Width-(visible?18:0)),Math.Max(height,ClientSize.Height));
    bar.Bounds=new Rectangle(ClientSize.Width-14,4,10,Math.Max(1,ClientSize.Height-8));
    bar.BringToFront();
    Content.Invalidate(true);
    Invalidate();
   }finally{laying=false;}
  }
 }

 internal sealed class SlimScroll : Control {
  readonly bool horizontal,showTrack;
  int value,grab;
  bool dragging,hover;
  public event Action Changed;
  public int Maximum {get;private set;}
  public int Viewport {get;private set;}
  public int Step {get;set;}
  public int Value {
   get{return value;}
   set{
    int next=Math.Max(0,Math.Min(Maximum,value));
    if(next==this.value)return;
    this.value=next;
    Invalidate();
    if(Changed!=null)Changed();
   }
  }

  public SlimScroll(Orientation orientation=Orientation.Vertical,bool showTrack=false){
   horizontal=orientation==Orientation.Horizontal;
   this.showTrack=showTrack;
   Step=40;
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);
   BackColor=Ui.Bg;
   Cursor=Cursors.Hand;
   TabStop=true;
   AccessibleRole=AccessibleRole.ScrollBar;
   AccessibleName="页面滚动条";
  }

  internal void SetRange(int maximum,int viewport,int position){
   position=Math.Max(0,Math.Min(maximum,position));
   if(maximum==Maximum&&viewport==Viewport&&position==value)return;
   Maximum=maximum;
   Viewport=viewport;
   value=position;
   Invalidate();
  }

  int TrackInset {get{return showTrack?Math.Max(2,DeviceDpi*6/96):0;}}
  int TrackLength {get{return Math.Max(0,(horizontal?Width:Height)-2*TrackInset);}}
  int ThumbLength {get{return Math.Min(TrackLength,Math.Max(36,TrackLength*Viewport/Math.Max(1,Viewport+Maximum)));}}
  int ThumbStart {get{return TrackInset+(TrackLength-ThumbLength)*Value/Math.Max(1,Maximum);}}
  int Axis(Point point){return horizontal?point.X:point.Y;}

  Rectangle Rail(int start,int length){
   int breadth=horizontal?Height:Width;
   int thickness=showTrack?Math.Min(breadth,Math.Max(4,DeviceDpi*6/96)):Math.Max(0,breadth-2);
   int cross=(breadth-thickness)/2;
   return horizontal?new Rectangle(start,cross,length,thickness):new Rectangle(cross,start,thickness,length);
  }

  protected override void OnPaint(PaintEventArgs e){
   e.Graphics.Clear(BackColor);
   if(Maximum==0||TrackLength<2||Width<2||Height<2)return;
   e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   if(showTrack)
    using(var track=Ui.Round(Rail(TrackInset,TrackLength),4))
    using(var fill=new SolidBrush(ThemeManager.Dark?Color.FromArgb(42,49,61):Color.FromArgb(233,238,245)))e.Graphics.FillPath(fill,track);
   using(var thumb=Ui.Round(Rail(ThumbStart,ThumbLength),4))
   using(var fill=new SolidBrush(dragging?Ui.Accent:ThemeManager.Dark?(hover||Focused?Color.FromArgb(116,131,155):Color.FromArgb(82,96,117)):(hover||Focused?Color.FromArgb(133,153,183):Color.FromArgb(188,200,218))))
    e.Graphics.FillPath(fill,thumb);
  }

  protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}

  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);
   if(e.Button!=MouseButtons.Left||Maximum==0)return;
   Focus();
   int position=Axis(e.Location);
   if(position<ThumbStart||position>=ThumbStart+ThumbLength){
    int pageStep=showTrack?Math.Max(Step,Viewport):Math.Max(60,Viewport-40);
    Value+=(position<ThumbStart?-1:1)*pageStep;
   }else{
    dragging=true;
    grab=position-ThumbStart;
    Capture=true;
   }
   Invalidate();
  }

  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);
   if(dragging)Value=(Axis(e.Location)-grab-TrackInset)*Maximum/Math.Max(1,TrackLength-ThumbLength);
  }

  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(e.Button==MouseButtons.Left)Capture=false;}
  protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture){dragging=false;Invalidate();}}

  bool MovesForward(Keys key){return key==(horizontal?Keys.Right:Keys.Down);}
  bool MovesBackward(Keys key){return key==(horizontal?Keys.Left:Keys.Up);}
  protected override bool IsInputKey(Keys keyData){
   var key=keyData&Keys.KeyCode;
   return MovesForward(key)||MovesBackward(key)||key==Keys.PageUp||key==Keys.PageDown||key==Keys.Home||key==Keys.End||base.IsInputKey(keyData);
  }
  protected override void OnKeyDown(KeyEventArgs e){
   if(MovesForward(e.KeyCode))Value+=Step;
   else if(MovesBackward(e.KeyCode))Value-=Step;
   else if(e.KeyCode==Keys.PageDown)Value+=Viewport;
   else if(e.KeyCode==Keys.PageUp)Value-=Viewport;
   else if(e.KeyCode==Keys.Home)Value=0;
   else if(e.KeyCode==Keys.End)Value=Maximum;
   else{base.OnKeyDown(e);return;}
   e.Handled=true;
  }
 }
}
