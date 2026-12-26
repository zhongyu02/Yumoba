using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;
using System.Reflection;
class AparenciaQA {
 static void Test(bool v,string msg){if(!v)throw new Exception(msg);}
 [STAThread] static void Main(){try{
 Application.EnableVisualStyles();
 var flags=BindingFlags.NonPublic|BindingFlags.Static;
 typeof(Painel).GetField("dir",flags).SetValue(null,"QA-unused");
 typeof(Painel).GetField("db",flags).SetValue(null,"QA-unused.xml");
 string dir="QA-unused-"+Guid.NewGuid().ToString("N");
 using(var f=new Painel{Opacity=0,ShowInTaskbar=false}){
 f.Show();Application.DoEvents();
 var tab=(TabPage)typeof(Painel).GetMethod("Nova",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,new object[]{new Perfil{Tipo="SSH",Nome="QA",Host="test.invalid",Porta="22"}});
 var shell=new Shell();tab.Controls.Add(shell);((TabControl)tab.Parent).SelectedTab=tab;Application.DoEvents();
 shell.Escrever("running\r\n\u001b[31mRED\u001b[0m");
 foreach(int k in new[]{2,1,3,0}){
 using(var d=new Preferencias(f,dir){Opacity=0,ShowInTaskbar=false}){
 d.Show(f);Application.DoEvents();
 ((Button)d.Controls["Tema"+k]).PerformClick();
 d.Controls.OfType<NumericUpDown>().Single().Value=24;
 d.Controls.OfType<CheckBox>().First(b=>b.Text.StartsWith("Destacar")).Checked=false;
 if(k==2)using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,d.ClientRectangle);bmp.Save("AparenciaQA.png");}
 if(k==0)d.Controls.OfType<Button>().Single(b=>b.Text.StartsWith("Restaurar")).PerformClick();
 d.AcceptButton.PerformClick();Application.DoEvents();
 Test(Aparencia.tema==k&&shell.BackColor==Aparencia.Terminal&&shell.Text.Contains("RED"),"apply");
 Test(Aparencia.destacar==(k==0)&&Aparencia.tamanho==(k==0?12:24),"options");
 Aparencia.tema=-1;Aparencia.Ler(dir);Test(Aparencia.tema==k,"load");
 Console.WriteLine(Aparencia.nomes[k]+" OK");
 }}
 using(var d=new Preferencias(f,dir){Opacity=0,ShowInTaskbar=false}){
 d.Show(f);((Button)d.Controls["Tema3"]).PerformClick();d.CancelButton.PerformClick();Aparencia.Ler(dir);Test(Aparencia.tema==0,"cancel");}
  Aparencia.Salvar(f,dir,1,16,true,true);Aparencia.Ler(dir);
 using(var en=new Painel{Opacity=0,ShowInTaskbar=false}){
 en.Show();Application.DoEvents();
 Test(en.MainMenuStrip.Items.OfType<ToolStripMenuItem>().Any(m=>m.Text=="&View"&&m.DropDownItems[0].Text=="Customize…"),"translation");
 Console.WriteLine("English OK");
 }
 File.WriteAllText(Path.Combine(dir,"aparencia.ini"),"999\n0\nTrue\nen");
 Aparencia.Ler(dir);Test(Aparencia.tema==1&&Aparencia.tamanho==16,"bad input");
 File.Delete(Path.Combine(dir,"aparencia.ini"));Directory.Delete(dir);
 }}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}}
}
