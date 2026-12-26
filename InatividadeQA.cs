using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Linq;
class InatividadeQA{
 static int n;
 static void Ver(bool ok,string why){if(!ok)throw new Exception(why);n++;}
 static Perfil PerfilQA(string host){return new Perfil{Nome=host,Usuario="teste",Porta="22",Tipo="SSH",Host=host};}
 [STAThread] static int Main(){
 string path=Path.GetFullPath(Guid.NewGuid()+".txt");
 try{
  Application.EnableVisualStyles();
  Ver(!Shell.AtingiuLimite(1799999,false),"cedo");
  Ver(Shell.AtingiuLimite(1800000,false),"limite");
  Ver(!Shell.AtingiuLimite(1900000,true),"atividade");
  using(var f=new Form{ClientSize=new Size(900,420),Opacity=0,ShowInTaskbar=false})
  using(var abas=new TabControl{Dock=DockStyle.Fill}){
   var p=PerfilQA("servidor.invalid");p.Temporaria=true;p.Segredo="QA";
   var tab=new TabPage("SSH"){Tag=p};abas.TabPages.Add(tab);f.Controls.Add(abas);f.Show();
   var camada=new CamadasSSH(tab,"",false,()=>{});
   int aberturas=0,fechou=0,rede=0;
   camada.FecharAba=t=>{fechou++;t.Dispose();};
   camada.PrepararRede=(t,pr)=>{rede++;Ver(pr.Ponte==0,"ponte");};
   camada.Teste=(term,perfil,via,painel)=>{if(aberturas++>0)Ver(perfil.Segredo==null,"senha de uso unico");};
   camada.Entrar(p);var a=CamadasSSH.Ativo(tab);
   Ver(!a.TeclaEncerrada(Keys.Q)&&!a.TeclaEncerrada(Keys.R)&&!a.TeclaEncerrada(Keys.S)&&!a.TeclaEncerrada(Keys.Enter),"antes");
   a.Escrever("teste@servidor $ echo conexão\r\nconexão\r\n");
   a.Salto(PerfilQA("secundario.invalid"));var b=CamadasSSH.Ativo(tab);
   Ver(a.EmSalto,"pai");
   b.Inativa=true;b.FimSSH(null);Ver(b.TeclaEncerrada(Keys.Enter),"voltar");
   Ver(CamadasSSH.Ativo(tab)==a&&!a.EmSalto&&!tab.IsDisposed,"retorno");
   a.Salto(PerfilQA("outro.invalid"));var remoto=CamadasSSH.Ativo(tab);
   remoto.Escrever("timed out waiting for input: auto-");remoto.Escrever("logout\r\n");
   remoto.FimSSH(null);Application.DoEvents();
   Ver(remoto.InatividadeRemota()&&CamadasSSH.Ativo(tab)==remoto,"timeout remoto");
   Ver(!remoto.TeclaEncerrada(Keys.Control|Keys.Q),"ctrl q");
   Ver(remoto.TeclaEncerrada(Keys.R),"reconectar salto");
   var retomado=CamadasSSH.Ativo(tab);
   Ver(retomado!=remoto&&remoto.IsDisposed&&((Perfil)tab.Tag).Host=="outro.invalid","mesmo host");
   retomado.SessaoAberta=true;retomado.FimSSH(null);
   Ver(retomado.TeclaEncerrada(Keys.Q)&&CamadasSSH.Ativo(tab)==a,"Q volta");
   a.Inativa=true;a.FimSSH(null);Application.DoEvents();
   var panel=a.Parent.Controls["FimTerminal"];
   Ver(panel!=null&&panel.Visible&&panel.Controls.OfType<Label>().Single().Text.Contains("30 minutos"),"mensagem");
   Ver(panel.Controls.OfType<Button>().All(x=>panel.ClientRectangle.Contains(x.Bounds)),"botoes");
   using(var bmp=new Bitmap(panel.Width,panel.Height)){panel.DrawToBitmap(bmp,panel.ClientRectangle);bmp.Save("FimTerminalQA.png");}
   a.SalvarEncerrada=()=>a.SalvarSaida(path);
   Ver(a.TeclaEncerrada(Keys.S)&&File.ReadAllText(path).Contains("conexão")&&!File.ReadAllText(path).Contains("Reconectar"),"salvar");
   Ver(!a.TeclaEncerrada(Keys.Control|Keys.R),"modificador");
   Ver(a.TeclaEncerrada(Keys.R),"reinicio");var novo=CamadasSSH.Ativo(tab);
   Ver(a.IsDisposed&&novo!=a&&abas.TabCount==1&&rede==1&&aberturas==5,"mesma aba");
   novo.FimSSH(null);Ver(!novo.Parent.Controls["FimTerminal"].Controls.OfType<Label>().Single().Text.Contains("30 minutos"),"fim remoto");
   Ver(novo.TeclaEncerrada(Keys.Q)&&fechou==1&&tab.IsDisposed,"fechar");
  }
  Console.WriteLine("OK "+n+" testes de inatividade");return 0;
 }catch(Exception e){Console.WriteLine(e);return 1;}finally{if(File.Exists(path))File.Delete(path);}
 }
}
