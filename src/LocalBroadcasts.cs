using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
namespace RxToolbox {
 internal sealed class LocalBroadcastTemplate {public string Id,Text;}
 internal sealed class LocalBroadcastStore {
  internal static string DefaultPath {get{return Path.Combine(Settings.Folder,"broadcast-custom.json");}}
  readonly string path;List<LocalBroadcastTemplate> items=new List<LocalBroadcastTemplate>();
  internal string Error {get;private set;}
  internal LocalBroadcastTemplate[] Items {get{return items.Select(item=>new LocalBroadcastTemplate{Id=item.Id,Text=item.Text}).ToArray();}}
  internal LocalBroadcastStore(string file){path=file;try{if(File.Exists(path)){if(new FileInfo(path).Length>2*1024*1024)throw new InvalidDataException("本地模板文件过大");items=Json.Read<List<LocalBroadcastTemplate>>(File.ReadAllText(path,new UTF8Encoding(false,true)));if(items==null||items.Count>100||items.Any(item=>item==null||string.IsNullOrWhiteSpace(item.Id))||items.Select(item=>item.Id).Distinct().Count()!=items.Count)throw new InvalidDataException("本地模板文件格式无效");foreach(var item in items)Validate(item.Text);}}catch(Exception ex){Error="本地模板读取失败，请检查 "+path;items=new List<LocalBroadcastTemplate>();Log.Write(ex);}}
  static void Validate(string text){if(string.IsNullOrWhiteSpace(text)||text.Length>4000||text.IndexOf('\0')>=0)throw new InvalidDataException("请输入 1 至 4000 个字符的广播内容。");}
  void Save(List<LocalBroadcastTemplate> next){
   if(Error!=null)throw new IOException(Error+"；为保留原文件，暂不允许覆盖。");
   string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));File.WriteAllText(temporary,Json.Write(next),new UTF8Encoding(false));if(File.Exists(path))File.Replace(temporary,path,path+".bak");else File.Move(temporary,path);items=next;}
   finally{if(File.Exists(temporary))File.Delete(temporary);}
  }
  internal void Add(string text){Validate(text);if(items.Count>=100)throw new InvalidOperationException("最多保存 100 条本地模板。");var next=new List<LocalBroadcastTemplate>(items);next.Insert(0,new LocalBroadcastTemplate{Id=Guid.NewGuid().ToString("N"),Text=text.Trim()});Save(next);}
  internal void Update(string id,string text){Validate(text);if(!items.Any(item=>item.Id==id))throw new InvalidOperationException("这条本地模板已不存在。");Save(items.Select(item=>item.Id==id?new LocalBroadcastTemplate{Id=id,Text=text.Trim()}:item).ToList());}
  internal void Delete(string id){if(!items.Any(item=>item.Id==id))throw new InvalidOperationException("这条本地模板已不存在。");Save(items.Where(item=>item.Id!=id).ToList());}
 }
 internal sealed class BroadcastTemplateEditor : Form {
  internal BroadcastTemplateEditor(string text,string title,Func<string,bool> save){
   Text=title;ClientSize=new Size(620,420);StartPosition=FormStartPosition.CenterParent;MinimumSize=new Size(500,360);BackColor=Ui.Bg;ForeColor=Ui.Text;Font=Ui.Body;
   Ui.Label(this,title,20,16,580,32,Ui.Heading);
   var input=new TextBox{Text=text??"",Bounds=new Rectangle(20,62,580,266),Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,MaxLength=4000,Font=Ui.Body,BackColor=Ui.Card,ForeColor=Ui.Text,Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right,AccessibleName="广播模板内容"};Controls.Add(input);
   var state=Ui.Label(this,"",20,338,580,24,Ui.Small,Ui.Muted);state.Anchor=AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right;
   var cancel=Ui.Button(this,"取消",334,374,120,()=>{DialogResult=DialogResult.Cancel;Close();});cancel.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
   var confirm=Ui.Button(this,"保存到本地",468,374,132,()=>{if(string.IsNullOrWhiteSpace(input.Text)){state.Text="请输入广播内容。";return;}try{if(save(input.Text)){DialogResult=DialogResult.OK;Close();}}catch(Exception ex){Log.Write(ex);state.Text=ex.Message;state.ForeColor=Color.Firebrick;}},true);confirm.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
   input.TextChanged+=delegate{state.Text=input.Text.Length+" / 4000 字 · 更新软件后仍会保留";confirm.Enabled=!string.IsNullOrWhiteSpace(input.Text);};state.Text=input.Text.Length+" / 4000 字 · 更新软件后仍会保留";confirm.Enabled=!string.IsNullOrWhiteSpace(input.Text);CancelButton=cancel;ActiveControl=input;AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
  }
 }
}
