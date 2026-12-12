using System;
using System.Drawing;
using System.Net;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Markdig;
namespace RxToolbox {
 internal sealed class ReleaseMarkdownPanel : Panel {
  internal readonly WebBrowser Browser;
  readonly string markdown;
  internal ReleaseMarkdownPanel(string text){
   DependencyLoader.Install();markdown=text??"";BackColor=Ui.Card;
   Browser=new WebBrowser{Dock=DockStyle.Fill,AllowWebBrowserDrop=false,IsWebBrowserContextMenuEnabled=false,WebBrowserShortcutsEnabled=true,ScriptErrorsSuppressed=true};Controls.Add(Browser);
   Browser.Navigating+=delegate(object sender,WebBrowserNavigatingEventArgs e){if(e.Url.AbsoluteUri=="about:blank")return;if(e.Url.AbsoluteUri.StartsWith("about:blank#",StringComparison.Ordinal))return;e.Cancel=true;if(e.Url.Scheme=="https"||e.Url.Scheme=="http")try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Url.AbsoluteUri){UseShellExecute=true});}catch(Exception error){Log.Write(error);}};
   Browser.NewWindow+=delegate(object sender,System.ComponentModel.CancelEventArgs e){e.Cancel=true;};
   Browser.DocumentCompleted+=delegate{if(Browser.Document==null)return;foreach(HtmlElement element in Browser.Document.GetElementsByTagName("div")){if(element.GetAttribute("className")=="summary"){var summary=element;Action toggle=delegate{var content=summary.NextSibling;if(content!=null)content.Style=content.Style!=null&&content.Style.IndexOf("none",StringComparison.OrdinalIgnoreCase)>=0?"display:block":"display:none";};summary.Click+=delegate{toggle();};summary.KeyDown+=delegate(object sender,HtmlElementEventArgs e){if(e.KeyPressedCode==13||e.KeyPressedCode==32){toggle();e.ReturnValue=false;}};}}};
   RefreshTheme();
  }
  internal void RefreshTheme(){Browser.DocumentText=Document(markdown);}
  internal static string Plain(string value){return WebUtility.HtmlDecode(Regex.Replace(value,@"<[^>]*>","")).Replace("**","").Replace("`","").Trim();}
  internal static string Render(string markdown){
   var pipeline=new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();
   var document=new HtmlAgilityPack.HtmlDocument();document.LoadHtml(Markdown.ToHtml(markdown??"",pipeline));
   Sanitize(document.DocumentNode);return document.DocumentNode.InnerHtml;
  }
  static void Sanitize(HtmlAgilityPack.HtmlNode parent){
   foreach(var node in new System.Collections.Generic.List<HtmlAgilityPack.HtmlNode>(parent.ChildNodes)){
    if(node.NodeType==HtmlAgilityPack.HtmlNodeType.Comment){node.Remove();continue;}
    if(node.NodeType!=HtmlAgilityPack.HtmlNodeType.Element)continue;
    string tag=node.Name.ToLowerInvariant();
    if(!Regex.IsMatch(tag,@"^(p|div|span|h[1-6]|a|img|ul|ol|li|blockquote|pre|code|strong|b|em|i|del|s|strike|hr|br|table|thead|tbody|tfoot|tr|td|th|input|dl|dt|dd|sup|sub|abbr|details|summary|kbd|mark)$")){node.Remove();continue;}
    foreach(var attr in new System.Collections.Generic.List<HtmlAgilityPack.HtmlAttribute>(node.Attributes)){
     string key=attr.Name.ToLowerInvariant(),value=HtmlAgilityPack.HtmlEntity.DeEntitize(attr.Value);bool keep;
     if(key=="href"||key=="src"){Uri url;keep=(key=="href"&&value.StartsWith("#"))||(Uri.TryCreate(value,UriKind.Absolute,out url)&&(url.Scheme=="https"||url.Scheme=="http"));}
     else keep=Regex.IsMatch(key,@"^(id|class|title|alt|colspan|rowspan|align|start|checked|disabled|open)$")||(key=="type"&&value=="checkbox");
     if(!keep)node.Attributes.Remove(attr);
    }
    if(tag=="input"){node.SetAttributeValue("type","checkbox");node.SetAttributeValue("disabled","disabled");}
    Sanitize(node);
    if(tag=="details"){
     node.Name="div";node.SetAttributeValue("class","details");var content=parent.OwnerDocument.CreateElement("div");content.SetAttributeValue("class","detailbody");
     content.SetAttributeValue("style",node.Attributes["open"]!=null?"display:block":"display:none");
     foreach(var child in new System.Collections.Generic.List<HtmlAgilityPack.HtmlNode>(node.ChildNodes)){if(child.Name=="summary"){child.Name="div";child.SetAttributeValue("class","summary");child.SetAttributeValue("tabindex","0");}else {child.Remove();content.AppendChild(child);}}
     node.AppendChild(content);
    }
   }
  }

  internal static string Document(string markdown){
   string bg=ColorTranslator.ToHtml(Ui.Card),fg=ColorTranslator.ToHtml(Ui.Text),border=ColorTranslator.ToHtml(Ui.Border),accent=ColorTranslator.ToHtml(Ui.Accent),subtle=ColorTranslator.ToHtml(Ui.Bg);
   return "<!doctype html><html><head><meta http-equiv='X-UA-Compatible' content='IE=edge'><meta charset='utf-8'><style>"+
    "html,body{margin:0;padding:0;background:"+bg+";color:"+fg+";font:14px/1.7 'Microsoft YaHei UI','Segoe UI',sans-serif;}body{padding:4px 18px 20px 0;word-wrap:break-word;}p{margin:8px 0 14px;}h1,h2,h3,h4,h5,h6{line-height:1.4;margin:18px 0 10px;}h1{font-size:26px;}h2{font-size:22px;border-bottom:1px solid "+border+";}h3{font-size:18px;}a{color:"+accent+";}pre,code{background:"+subtle+";font-family:Consolas,monospace;}code{padding:2px 4px;}pre{padding:14px;overflow:auto;white-space:pre;}pre code{padding:0;}blockquote{margin:12px 0;padding:2px 16px;border-left:3px solid "+accent+";background:"+subtle+";}table{border-collapse:collapse;max-width:100%;margin:14px 0;}td,th{border:1px solid "+border+";padding:8px 12px;}th{background:"+subtle+";}img{max-width:100%;height:auto;}hr{border:0;border-top:1px solid "+border+";}li{margin:4px 0;}input{vertical-align:middle;}.summary{cursor:pointer;font-weight:bold;padding:10px 0;color:"+accent+";}.summary:before{content:'▾ ';}.detailbody{padding-left:14px;}.details{border-bottom:1px solid "+border+";}</style></head><body>"+Render(markdown)+"</body></html>";
  }
 }
}
