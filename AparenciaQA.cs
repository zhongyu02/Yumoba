using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;
using System.Reflection;
class AparenciaQA {
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW")]
 static extern IntPtr LerIcone(IntPtr janela,int mensagem,IntPtr tipo,IntPtr parametro);
 static void Test(bool v,string msg){if(!v)throw new Exception(msg);}
 static void ConferirInicio(Painel painel,int id){
  Test(painel.recursoBarra!=null&&painel.recursoBarra.EndsWith("Yumoba-"+id+".ico,0"),"Recurso da barra "+id+" "+painel.recursoBarra);foreach(int tipo in new[]{0,1}){
   var atual=LerIcone(painel.Handle,0x7f,(IntPtr)tipo,IntPtr.Zero);
   var campo=typeof(Painel).GetField(tipo==0?"iconePequeno":"iconeAtual",BindingFlags.NonPublic|BindingFlags.Instance);
   Test(atual!=IntPtr.Zero&&atual==((Icon)campo.GetValue(painel)).Handle,"WM_GETICON "+tipo+" tema "+id);
  }
  var painelLogo=(Panel)typeof(Painel).GetField("marca",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(painel);
  using(var imagem=new Bitmap(painelLogo.Width,painelLogo.Height))
  using(var esperado=Simbolos.Imagem(id,69)){
   painelLogo.DrawToBitmap(imagem,painelLogo.ClientRectangle);
   for(int y=3;y<66;y+=4)for(int x=3;x<66;x+=4){
    var cor=esperado.GetPixel(x,y);
    if(cor.A==255)Test(imagem.GetPixel(174+x,7+y).ToArgb()==cor.ToArgb(),"Ícone inicial "+id);
   }
   if(id==2)using(var recorte=imagem.Clone(new Rectangle(156,0,338,81),imagem.PixelFormat))recorte.Save("InicioOrbitaQA.png");
  }
 }
 [STAThread] static void Main(){try{
 Application.EnableVisualStyles();
 var flags=BindingFlags.NonPublic|BindingFlags.Static;
 typeof(Painel).GetField("dir",flags).SetValue(null,"QA-unused");
 typeof(Painel).GetField("db",flags).SetValue(null,"QA-unused.xml");
 string dir="QA-unused-"+Guid.NewGuid().ToString("N");
 using(var f=new Painel{Opacity=0,ShowInTaskbar=false}){
 f.Show();Application.DoEvents();
 var atualizar=f.MainMenuStrip.Items["AtualizarYumoba"];
 Test(atualizar!=null&&!atualizar.Available,"sem atualização");
 var campoOferta=typeof(Painel).GetField("oferta",BindingFlags.NonPublic|BindingFlags.Instance);
 var mostrar=typeof(Painel).GetMethod("MostrarVersao",BindingFlags.NonPublic|BindingFlags.Instance);
 campoOferta.SetValue(f,new Painel.Oferta{versao=new Version("7.1.2")});
 mostrar.Invoke(f,new object[]{"Atualizar 7.1.3","Baixar"});
 Application.DoEvents();
 Test(atualizar.Available&&atualizar.Image!=null&&atualizar.Enabled,"oferta");
 using(var img=new Bitmap(f.MainMenuStrip.Width,f.MainMenuStrip.Height)){
  f.MainMenuStrip.DrawToBitmap(img,f.MainMenuStrip.ClientRectangle);img.Save("BarraAtualizarQA.png");
 }
 campoOferta.SetValue(f,null);
 mostrar.Invoke(f,new object[]{"Atualizar","Consultar"});
 Test(!atualizar.Available,"ocultar");
 Console.WriteLine("Botão condicional OK");
 var tab=(TabPage)typeof(Painel).GetMethod("Nova",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,new object[]{new Perfil{Tipo="SSH",Nome="QA",Host="test.invalid",Porta="22"}});
 var shell=new Shell();tab.Controls.Add(shell);((TabControl)tab.Parent).SelectedTab=tab;Application.DoEvents();
 shell.Escrever("running\r\n\u001b[31mRED\u001b[0m");
 var ini=Path.Combine(dir,"aparencia.ini");Directory.CreateDirectory(dir);
 File.WriteAllLines(ini,new[]{"1","16","False","pt"});Aparencia.Ler(dir);
 Test(Aparencia.tema==1&&Aparencia.tamanho==16&&!Aparencia.destacar&&Aparencia.icone==0,"legacy");
 Aparencia.Salvar(f,dir,0,12,true,false);
 var toolbar=(Panel)typeof(Painel).GetField("faixa",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(f);
 foreach(int k in new[]{2,1,3,4,5,6,7,0}){
 using(var d=new Preferencias(f,dir){Opacity=0,ShowInTaskbar=false}){
 d.Show(f);Application.DoEvents();
 ((Button)d.Controls["Tema"+k]).PerformClick();
 ((Button)d.Controls["Icone"+k%6]).PerformClick();
 ((ComboBox)d.Controls["Interface"]).SelectedIndex=k%5;
 ((ComboBox)d.Controls["Escala"]).SelectedIndex=k%4;
 ((ComboBox)d.Controls["Espaco"]).SelectedIndex=k%4;
 ((ComboBox)d.Controls["Acento"]).SelectedIndex=k%6;
 ((ComboBox)d.Controls["Fonte"]).SelectedIndex=k%3;
 ((ComboBox)d.Controls["Texto"]).SelectedIndex=k%4;
 d.Controls.OfType<CheckBox>().First(b=>b.Text.StartsWith("Barra compacta")).Checked=k%2==1;
 d.Controls.OfType<NumericUpDown>().Single().Value=24;
 d.Controls.OfType<CheckBox>().First(b=>b.Text.StartsWith("Destacar")).Checked=false;
 if(k==4){d.Controls.OfType<NumericUpDown>().Single().Value=16;d.Controls.OfType<CheckBox>().First(b=>b.Text.StartsWith("Destacar")).Checked=true;using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,d.ClientRectangle);bmp.Save("AparenciaQA.png");}d.Controls.OfType<NumericUpDown>().Single().Value=24;d.Controls.OfType<CheckBox>().First(b=>b.Text.StartsWith("Destacar")).Checked=false;}
 if(k==0)d.Controls.OfType<Button>().Single(b=>b.Text.StartsWith("Restaurar")).PerformClick();
 d.AcceptButton.PerformClick();Application.DoEvents();
 Test(Aparencia.tema==k&&shell.BackColor==Aparencia.Terminal&&shell.Text.Contains("RED"),"apply");
 Test(Aparencia.destacar==(k==0)&&Aparencia.tamanho==(k==0?12:24),"options");
 Aparencia.tema=-1;Aparencia.Ler(dir);Test(Aparencia.tema==k,"load");
 Test(Aparencia.icone==k%6&&Aparencia.fonte==k%3&&Aparencia.tinta==k%4&&Aparencia.compacta==(k%2==1),"persist");
 Test(Aparencia.familia==k%5&&Aparencia.escala==k%4&&Aparencia.espaco==k%4&&Aparencia.acento==k%6,"UI saved");
 var tree=(TreeView)typeof(Painel).GetField("arvore",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(f);
 Test(tree.ItemHeight==Aparencia.Alturas[k%4]&&tree.Font.Size==new[]{13,12,14,15}[k%4],"UI tree");
 if(k%5!=0)Test(tree.Font.Name==Aparencia.Familias[k%5]&&f.Font.Name==tree.Font.Name,"family "+tree.Font.Name);
 Test(toolbar.Controls.OfType<Button>().All(b=>(b.Text=="")==Aparencia.compacta&&b.AccessibleName.Length>0),"compact");
 ConferirInicio(f,k%6);
 Test(f.Icon!=null&&f.MainMenuStrip.Items["YumobaMenuLogo"].Image!=null,"icon");
 if(k%3!=0)Test(shell.Font.Name==Aparencia.Fontes[k%3],"mono "+shell.Font.Name);
 var arquivo=Path.Combine(dir,"icone.ico");Simbolos.Exportar(k%6,arquivo);
 using(var ic=new Icon(arquivo,32,32))Test(ic.Width==32,"ico");File.Delete(arquivo);
 Console.WriteLine(Aparencia.nomes[k]+" OK");
 }}
 using(var d=new Preferencias(f,dir){Opacity=0,ShowInTaskbar=false}){
 d.Show(f);((Button)d.Controls["Tema3"]).PerformClick();d.CancelButton.PerformClick();Aparencia.Ler(dir);Test(Aparencia.tema==0,"cancel");}
  Aparencia.Salvar(f,dir,1,16,true,true,2);Aparencia.Ler(dir);
 using(var en=new Painel{Opacity=0,ShowInTaskbar=false}){
 en.Show();Application.DoEvents();
 Test(en.MainMenuStrip.Items.OfType<ToolStripMenuItem>().Any(m=>m.Text=="&View"&&m.DropDownItems[0].Text=="Customize…"),"translation");
 ConferirInicio(en,2);Console.WriteLine("English + ícone após reabrir OK");
 }
 File.WriteAllText(Path.Combine(dir,"aparencia.ini"),"999\n0\nTrue\nen");
 Aparencia.Ler(dir);Test(Aparencia.tema==1&&Aparencia.tamanho==16,"bad input");
 using(var timer=new System.Windows.Forms.Timer{Interval=250}){
 timer.Tick+=delegate{
 var modal=Application.OpenForms.Cast<Form>().Last();timer.Stop();
 try{
 var combos=modal.Controls.OfType<ComboBox>().OrderBy(b=>b.Top).ToArray();
 combos[0].SelectedIndex=1;combos[1].SelectedIndex=2;
 using(var bmp=new Bitmap(modal.Width,modal.Height)){modal.DrawToBitmap(bmp,modal.ClientRectangle);bmp.Save("IconesQA.png");}
 modal.AcceptButton.PerformClick();
 }finally{modal.Close();}
 };
 timer.Start();var ed=new Iconografia();ed.Editar(null);Test(ed.windows&&ed.itens.Count==1,"editor");
 }
 var suiteQA=new Iconografia{windows=true};suiteQA.itens["SSH"]="BRDP";suiteQA.Salvar(dir);
 var salvo=Iconografia.Ler(dir);Test(salvo.windows&&salvo.itens["SSH"]=="BRDP","override");
 using(var a=(Bitmap)salvo.Imagem("SSH",24))using(var b=(Bitmap)UI.AssetOriginal("RDP",24))
 for(int x=0;x<24;x++)for(int y=0;y<24;y++)Test(a.GetPixel(x,y)==b.GetPixel(x,y),"swap");
 foreach(string id in new[]{"SSH","Terminal","RDP","SFTP","Pasta","Grupos","Nova pasta","Recentes","Local","Início","Remoto","SOCKS5","Túneis","Externo","Código","Nova","Sessão","Conectar","Editar","Renomear","Duplicar","Sessões","Copiar","Tela cheia","Dividir","Localizar","Fechar","Minimizar","Maximizar","Restaurar","Anterior","Próximo","Ajuda","Atualizar","Subir","Pai","Enviar","Baixar","Arquivo","Texto","Imagem","Compactado","Apagar","Configurações","Link"})using(var img=(Bitmap)suiteQA.Imagem(id,24))
 Test(Enumerable.Range(0,576).Any(i=>img.GetPixel(i%24,i/24).A>0),id);
 new Iconografia().Salvar(dir);Test(!Iconografia.Ler(dir).windows&&Iconografia.Ler(dir).itens.Count==0,"reset");
 Console.WriteLine("Icon sets OK");File.Delete(Path.Combine(dir,"icones.ini"));
 File.Delete(Path.Combine(dir,"aparencia.ini"));Directory.Delete(dir);
 }}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}}
}
