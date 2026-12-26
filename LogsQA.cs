using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
class LogsQA {
 static void Check(bool v,string label){if(!v)throw new Exception(label);Console.WriteLine(label);}
 [STAThread]static int Main(){
 var root=Path.Combine(Environment.CurrentDirectory,"logsqa-"+Guid.NewGuid().ToString("N"));
 try{
 Application.EnableVisualStyles();RegistroLocal.Configurar(root);
 var d=RegistroLocal.Pasta;
 RegistroLocal.Gravar("SSH","Debug","Teste");
 Check(Directory.GetFiles(d).Length==0,"Debug off");
 RegistroLocal.Gravar("SSH","Info","Conectado","host.invalid");
 var p=Directory.GetFiles(d).Single();
 long len=new FileInfo(p).Length;
 using(var fs=File.OpenWrite(p))fs.SetLength(RegistroLocal.Limite-len);
 RegistroLocal.Gravar("SSH","Info","Conectado","host.invalid");
 Check(new FileInfo(p).Length==31457280,"30 MiB");
 RegistroLocal.Gravar("SSH","Erro","Desconectado","host.invalid");
 Check(Directory.GetFiles(d).Length==2&&Directory.GetFiles(d).All(x=>new FileInfo(x).Length<=RegistroLocal.Limite),"rotation");
 File.SetLastWriteTimeUtc(p,DateTime.UtcNow.AddDays(-31));
 var unrelated=Path.Combine(d,"custom.log");File.WriteAllText(unrelated,"x");File.SetLastWriteTimeUtc(unrelated,DateTime.UtcNow.AddDays(-31));
 RegistroLocal.Limpar();Check(!File.Exists(p)&&File.Exists(unrelated),"retention");
 RegistroLocal.DebugAtivo=true;RegistroLocal.Gravar("SFTP","Debug","Listagem","user:password@host");
 var rows=RegistroLocal.Ler(DateTime.Today,"SSH","Erro","HOST",()=>false);
 Check(rows.Count==1,"filters");
 var path=Path.Combine(root,"export.txt");CentralLogs.Salvar(path,rows);
 Check(!File.ReadAllText(path).Contains("host.invalid")&&File.ReadAllText(path).Contains("Servidor 1"),"export");
 Check(RegistroLocal.Ler(DateTime.Today,"SFTP","Debug","",()=>false).Single()[3]=="-","redaction");
 Check(RegistroLocal.Ler(DateTime.Today.AddDays(-1),"","","",()=>false).Count==0,"date");
 RegistroLocal.Gravar("Desempenho","Info","CPU 1.0% RAM 30 MiB");
 using(var f=new CentralLogs{Opacity=0,ShowInTaskbar=false}){
 f.Show();var grid=f.Controls.OfType<ListView>().Single();
 for(int i=0;i<80&&grid.Items.Count<3;i++){Application.DoEvents();System.Threading.Thread.Sleep(25);}
 Check(grid.Items.Count==3,"viewer");
 RegistroLocal.Gravar("RDP","Info","Conectado","host.invalid");
 for(int i=0;i<120&&grid.Items.Count<4;i++){Application.DoEvents();System.Threading.Thread.Sleep(25);}
 Check(grid.Items.Count==4,"live");
 using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,f.ClientRectangle);bmp.Save("CentralLogsQA.png");}
 }
 return 0;
 }catch(Exception e){Console.WriteLine(e);return 1;}
 finally{foreach(var file in Directory.GetFiles(RegistroLocal.Pasta))File.Delete(file);Directory.Delete(RegistroLocal.Pasta);foreach(var file in Directory.GetFiles(root))File.Delete(file);Directory.Delete(root);}
 }}
