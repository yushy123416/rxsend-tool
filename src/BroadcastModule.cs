using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RxToolbox {
 internal sealed class BroadcastCard : CardPanel {
  public BroadcastCard(){SetStyle(ControlStyles.Selectable,true);TabStop=true;AccessibleRole=AccessibleRole.PushButton;Cursor=Cursors.Hand;}
  protected override void OnMouseDown(MouseEventArgs e){Focus();base.OnMouseDown(e);}
  protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){OnClick(EventArgs.Empty);e.Handled=true;e.SuppressKeyPress=true;}base.OnKeyDown(e);}
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(6,6,Width-12,Height-12),Ui.Accent,Ui.Card);}
 }
 internal sealed class BroadcastModule : ToolModule {
  public override string Title{get{return "广播模板";}}
  public override string Symbol{get{return "◖";}}
  readonly Label feedback;readonly FlatButton add;readonly LocalBroadcastStore local;internal Func<bool> ConfirmDelete;
  readonly List<BroadcastCard> cards=new List<BroadcastCard>();bool arranging,busy,disposed;DateTime nextSync=DateTime.MinValue;string[] current;bool hasCache;

  public BroadcastModule(ToolContext context,LocalBroadcastStore store=null):base(context){
   Header("广播模板","");
   local=store??new LocalBroadcastStore(LocalBroadcastStore.DefaultPath);ConfirmDelete=()=>MessageBox.Show(C.Window,"确定删除这条本地广播模板？","删除模板",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
   add=Ui.Button(Page,"新增模板",752,24,184,()=>EditTemplate(null,null),true);
   feedback=Ui.Label(Page,local.Error??"点击正文复制 · 本地模板可编辑、删除，更新软件后仍会保留。",0,82,936,28,Ui.Small,Ui.Muted);
   current=BroadcastTemplates.Load(BroadcastTemplates.CachePath);hasCache=!object.ReferenceEquals(current,BroadcastTemplates.Defaults);Rebuild();
   Page.SizeChanged+=delegate{ArrangeCards();};ArrangeCards();
  }
  public override void Tick(){
   if(disposed||busy||!Page.Visible||!C.Window.AutomaticTemplateUpdatesEnabled||DateTime.UtcNow<nextSync)return;
   Synchronize();
  }
  async void Synchronize(){
   busy=true;nextSync=DateTime.UtcNow.AddMinutes(5);feedback.Text=local.Error??"正在更新广播模板，当前内容仍可点击复制。";
   try{
    var result=await Task.Run(()=>BroadcastTemplates.Refresh());
    if(disposed)return;
    if(!current.SequenceEqual(result.Templates)){
     current=result.Templates;Rebuild();
    }
    hasCache=result.Cached;
    feedback.Text=result.Cached?"模板已更新并缓存到本地 · 点击广播内容即可复制。":"模板已更新，但本地缓存写入失败 · 点击广播内容即可复制。";
    if(local.Error!=null)feedback.Text=local.Error;else if(current.Length==0&&local.Items.Length==0)feedback.Text="当前没有广播模板，点击右上角新增模板。";
   }catch(Exception ex){
    if(!disposed){feedback.Text=hasCache?"暂时无法更新，正在使用本地模板 · 点击内容即可复制。":"暂时无法更新，正在使用内置模板 · 点击内容即可复制。";if(local.Error!=null)feedback.Text=local.Error;Log.Write(ex);}
   }finally{busy=false;}
  }
  void ArrangeCards(){
   if(arranging)return;arranging=true;
   try{
    float scale=C.Window.UiScale;int width=Page.ClientSize.Width;
    add.SetBounds(Math.Max(0,width-(int)(184*scale)),(int)(24*scale),(int)(184*scale),(int)(38*scale));
    feedback.SetBounds(0,(int)(82*scale),width,(int)(28*scale));
    int gap=(int)(24*scale),cardWidth=Math.Max(1,(width-gap)/2),y=(int)(124*scale);
    for(int i=0;i<cards.Count;i+=2){
     int rowHeight=(int)(156*scale);
     for(int k=i;k<Math.Min(i+2,cards.Count);k++){
      var body=cards[k].Controls[0];
      int textHeight=TextRenderer.MeasureText(body.Text,body.Font,new Size(Math.Max(1,cardWidth-(int)(40*scale)),int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
      rowHeight=Math.Max(rowHeight,textHeight+(int)(102*scale));
     }
     for(int k=i;k<Math.Min(i+2,cards.Count);k++)cards[k].SetBounds(k%2*(cardWidth+gap),y,cardWidth,rowHeight);
     y+=rowHeight+(int)(16*scale);
    }
    View.PerformLayout();
   }finally{arranging=false;}
  }
  void Rebuild(){Page.SuspendLayout();try{foreach(var card in cards)card.Dispose();cards.Clear();foreach(var item in local.Items)AddTemplate(item.Text,item.Id);foreach(string text in current)AddTemplate(text);}finally{Page.ResumeLayout(true);}ArrangeCards();}
  void EditTemplate(string id,string copy){
   var item=id==null?null:local.Items.FirstOrDefault(entry=>entry.Id==id);if(id!=null&&item==null)return;
   using(var editor=new BroadcastTemplateEditor(item==null?copy:item.Text,id==null?"新增本地广播模板":"编辑本地广播模板",text=>{if(id==null)local.Add(text);else local.Update(id,text);Rebuild();feedback.Text="本地模板已保存，更新软件后仍会保留。";return true;})){ThemeManager.Apply(C.Settings.Theme,editor);editor.ShowDialog(C.Window);}
  }
  void DeleteTemplate(string id){if(!ConfirmDelete())return;try{local.Delete(id);Rebuild();feedback.Text="已删除本地模板。";}catch(Exception ex){Log.Write(ex);C.Window.SetStatus("删除失败："+ex.Message);}}
  void AddTemplate(string text,string id=null){
   var card=new BroadcastCard{Size=new Size(456,156),AccessibleName=text,AccessibleDescription="点击复制广播内容"};
   var body=Ui.Label(card,text,20,42,416,60,Ui.Body,Ui.Text);body.TextAlign=ContentAlignment.TopLeft;body.AutoEllipsis=false;body.UseMnemonic=false;body.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;body.Cursor=Cursors.Hand;
   Ui.Label(card,id==null?"在线模板":"本地模板",20,10,416,24,Ui.Small,Ui.Muted);
   if(id!=null){var edit=Ui.Button(card,"编辑",20,114,80,()=>EditTemplate(id,null));edit.Height=30;edit.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;var remove=Ui.Button(card,"删除",112,114,80,()=>DeleteTemplate(id));remove.Height=30;remove.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;}
   card.Click+=delegate{Copy(text);};body.Click+=delegate{card.Focus();Copy(text);};
   if(C.Window.UiScale!=1)card.Scale(new SizeF(C.Window.UiScale,C.Window.UiScale));
   cards.Add(card);Page.Controls.Add(card);
  }
  void Copy(string text){
   try{Clipboard.SetDataObject(text,true,5,100);ShowToast("✓ 复制成功",Ui.Accent);}
   catch(ExternalException){ShowToast("复制失败，请重试",Ui.Muted);}
  }
  void ShowToast(string message,Color color){C.Window.ShowToast(message,color);}
  public override void Dispose(){disposed=true;base.Dispose();}
 }
}
