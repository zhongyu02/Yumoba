using System;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
class TelaQA {
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 static void Check(bool ok,string label){Console.WriteLine(label+" "+ok);if(!ok)Environment.ExitCode=1;}
 [STAThread] static void Main(){try{
 Application.EnableVisualStyles();
 var type=typeof(Painel);var flags=BindingFlags.NonPublic|BindingFlags.Static;
 type.GetField("dir",flags).SetValue(null,"QA-unused");
 type.GetField("db",flags).SetValue(null,"QA-unused.xml");
 flags=BindingFlags.NonPublic|BindingFlags.Instance;
 using(var f=new Painel{Opacity=0,ShowInTaskbar=false}){
 f.Show();Application.DoEvents();
 var toggle=type.GetMethod("Ampliar",flags);
 var shell=new Shell();
 foreach(bool ssh in new[]{false,true}){
 if(ssh){
 var tab=(TabPage)type.GetMethod("Nova",flags).Invoke(f,new object[]{new Perfil{Tipo="SSH",Nome="QA",Host="test.invalid",Porta="22"}});
 tab.Controls.Add(shell);((TabControl)tab.Parent).SelectedTab=tab;Application.DoEvents();}
 foreach(var state in new[]{FormWindowState.Normal,FormWindowState.Maximized}){
 f.WindowState=state;Application.DoEvents();var rect=f.Bounds;var screen=Screen.FromControl(f).Bounds;
 toggle.Invoke(f,null);Application.DoEvents();
 var client=f.RectangleToScreen(f.ClientRectangle);
 Check(client==screen&&(!ssh||shell.Visible),"full "+state+" "+client+" target "+screen);
 toggle.Invoke(f,null);Application.DoEvents();
 Check(f.WindowState==state&&f.Bounds==rect&&f.MainMenuStrip.Visible,"restore "+f.Bounds+" expected "+rect);
 }}
 shell.Escrever("\u001b[?25l"+new string('a',10)+String.Join("",System.Linq.Enumerable.Repeat("\r\nsaida",1700)));
 Application.DoEvents();
 Check(shell.GetPositionFromCharIndex(shell.TextLength-1).Y>=0&&shell.GetPositionFromCharIndex(shell.TextLength-1).Y<shell.ClientSize.Height,"tail");
 SendMessage(shell.Handle,277,(IntPtr)6,IntPtr.Zero);
 shell.Escrever("\r\npaused");Check((int)SendMessage(shell.Handle,206,IntPtr.Zero,IntPtr.Zero)==0,"pause");
 SendMessage(shell.Handle,277,(IntPtr)7,IntPtr.Zero);
 typeof(Shell).GetMethod("OnMouseWheel",flags).Invoke(shell,new object[]{new MouseEventArgs(MouseButtons.None,0,0,0,-120)});
 shell.Escrever(String.Join("",System.Linq.Enumerable.Repeat("\r\nmore",100)));
  for(int i=0;i<8;i++){
 shell.Escrever("\r\nprogress "+i+"\r\n");
 Application.DoEvents();
 var y=shell.GetPositionFromCharIndex(shell.TextLength-2).Y;
 Check(y>=0&&y<shell.ClientSize.Height,"output "+i);
 }
 Check((bool)typeof(Shell).GetField("follow",flags).GetValue(shell),"follow");
 }}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}}
}
