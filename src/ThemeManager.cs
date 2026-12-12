using System;using System.Drawing;using System.Linq;using System.Windows.Forms;using Microsoft.Win32;
namespace RxToolbox {
 internal static class ThemeManager {
 internal static bool Dark;
 internal static void Apply(string mode,Control root){
 bool dark=mode=="dark";if(mode=="system")try{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))dark=Convert.ToInt32(key==null?1:key.GetValue("AppsUseLightTheme",1))==0;}catch{}
 Color[] before={Ui.Bg,Ui.Side,Ui.Card,Ui.Border,Ui.Text,Ui.Muted,Ui.Accent,Ui.Selection};
 Color[] after=dark?new[]{Color.FromArgb(20,23,29),Color.FromArgb(25,29,36),Color.FromArgb(32,37,46),Color.FromArgb(61,69,82),Color.FromArgb(231,235,242),Color.FromArgb(159,171,189),Color.FromArgb(102,157,255),Color.FromArgb(42,62,94)}:new[]{Color.FromArgb(245,247,251),Color.FromArgb(237,241,248),Color.White,Color.FromArgb(221,227,237),Color.FromArgb(30,40,57),Color.FromArgb(104,116,136),Color.FromArgb(39,99,235),Color.FromArgb(226,236,255)};
 Ui.Bg=after[0];Ui.Side=after[1];Ui.Card=after[2];Ui.Border=after[3];Ui.Text=after[4];Ui.Muted=after[5];Ui.Accent=after[6];Ui.Selection=after[7];Dark=dark;
 Action<Control> walk=null;walk=c=>{int bg=Array.IndexOf(before,c.BackColor),fg=Array.IndexOf(before,c.ForeColor);if(bg>=0)c.BackColor=after[bg];if(fg>=0)c.ForeColor=after[fg];foreach(Control child in c.Controls)walk(child);var markdown=c as ReleaseMarkdownPanel;if(markdown!=null)markdown.RefreshTheme();c.Invalidate(true);};
 foreach(Form form in Application.OpenForms){walk(form);if(form.IsHandleCreated){int value=dark?1:0;try{Native.DwmSetWindowAttribute(form.Handle,20,ref value,4);}catch{}}}if(root!=null&&!Application.OpenForms.Cast<Form>().Contains(root))walk(root);
 }
 }
}