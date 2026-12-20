using System;
using System.Windows.Forms;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Linq;
using System.IO;
class SftpQA{
 static int count;
 static void Check(bool val){if(!val)throw new Exception("Falha "+(count+1));count++;}
 [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]
 static extern IntPtr GetProcAddress(IntPtr h,string n);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr GetModuleHandle(string name);
 [STAThread]static int Main(){
 try{
  Application.EnableVisualStyles();
  Check(Shell.ValidRemoteName("arquivo de teste ç.txt"));
  foreach(var v in new[]{"",".","..","a/b","a\\b","a\r","x\u202e","x\0",new string('a',256)})Check(!Shell.ValidRemoteName(v));
  Check(Shell.LocalSuggestion("nul.txt")=="download.dat");
  Check(Shell.LocalSuggestion("file.txt")=="file.txt");
  Check(Shell.LocalSuggestion("x:stream")=="download.dat");
  Check(Shell.FileIconKey("notes.md")=="text");
  Check(Shell.FileIconKey("main.py")=="code");
  Check(Shell.FileIconKey("deploy.sh")=="script");
  Check(Shell.FileIconKey("photo.webp")=="image");
  Check(Shell.FileIconKey("backup.tar.gz")=="archive");
  Check(Shell.FileIconKey("package.deb")=="package");
  Check(Shell.FileIconKey("unknown.dat")=="file");
  using(var open=UI.IconeAberta("SSH",18))Check(open.Width==18&&open.Height==18);
  var attr=typeof(Shell).GetNestedType("SftpInfo",BindingFlags.NonPublic);
  Check(Marshal.SizeOf(attr)==40);
  Shell.Preparar();
  var h=GetModuleHandle("libssh2-1.dll");Check(h!=IntPtr.Zero);
  var api=typeof(Shell).GetMethods(BindingFlags.Static|BindingFlags.NonPublic).Where(x=>x.Name.StartsWith("libssh2_sftp_")).ToList();
  Check(api.Count>=12);
  foreach(var method in api)Check(GetProcAddress(h,method.Name)!=IntPtr.Zero);
  using(var window=new Form{Opacity=0,ShowInTaskbar=false,ClientSize=new Size(940,460)})
  using(var other=new Form{Opacity=0,ShowInTaskbar=false,ClientSize=new Size(900,440)}){
   foreach(var f in new[]{window,other}){
    var t=new Shell();f.Controls.Add(t);
    t.AttachFiles(f,f==window?"linux-a.invalid":"linux-b.invalid");
    if(f==window)t.AttachMonitor(f,"linux-a.invalid");
    f.Show();Application.DoEvents();
    var pane=f.Controls["SftpPanel"];
    Check(pane.Visible&&pane.Right<=t.Left&&t.Width>400);
    var list=pane.Controls.OfType<ListView>().Single();
    Check(list.AllowDrop&&list.Height>100);
    Check(list.SmallImageList!=null&&new[]{"folder","file","text","code","script","image","archive","package","link","parent","refresh","upload","download","newfolder","rename"}.All(list.SmallImageList.Images.ContainsKey));
    list.Items.Add(new ListViewItem(new[]{"▸ projetos","","0755"}));
    list.Items.Add(new ListViewItem(new[]{"notas.txt","2 KiB","0644"}));
    t.Escrever("demo@linux:~$ ");
    if(f==window){
     Check(pane.Bottom<=f.Controls["MonitorSSH"].Top);
     using(var bmp=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){f.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("painel-qa.png");}
    }else Check(f.Controls["MonitorSSH"]==null);
    int w=t.Width;((Button)f.Controls["ToggleSFTP"]).PerformClick();Application.DoEvents();
    Check(!pane.Visible&&t.Width>w);t.ShowFiles();Application.DoEvents();
    Check(pane.Visible&&list.Items.Count==2);
   }
   window.Close();Application.DoEvents();
   Check(other.Controls["SftpPanel"].Visible);
  }
  Console.WriteLine("OK "+count+" verificações SFTP");return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}
