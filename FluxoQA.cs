using System;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Reflection;
class FluxoQA{
 static int total;
 static void Ver(bool valor,string nome){if(!valor)throw new Exception(nome);total++;}
 static Perfil P(string nome){return Shell.DestinoSSH("ssh qa@"+nome,"qa");}
 static void Painel(TabPage t,string host){
  var pai=CamadasSSH.Ativo(t).Parent;
  Ver(((Perfil)t.Tag).Host==host,"tag");
  var id=host+(((Perfil)t.Tag).Porta=="22"?"":":"+((Perfil)t.Tag).Porta);
  Ver(pai.Controls["MonitorSSH"].AccessibleName.EndsWith(id),"monitor "+host);
  Ver(pai.Controls["SftpPanel"].Controls.Cast<Control>().SelectMany(c=>c.Controls.Cast<Control>()).Any(x=>x.Text.EndsWith(id)),"sftp "+host);
  Ver(t.Controls.Cast<Control>().Count(p=>p.Visible)==1,"painel único");
 }
 [STAThread] static int Main(){
 try{
  foreach(var s in new[]{"[root@catalogo ~]#ssh abc","$ ssh -l qa abc","ssh qa@abc -p22","ssh -p 22 qa@abc","$ssh abc","root@catalogo:~# ssh abc"})Ver(Shell.DestinoSSH(s,"qa").Host=="abc",s);
  foreach(var s in new[]{"ssh -A host","ssh a && ssh b","ssh a uname","ssh -i secret host","ssh -p0 host","ssh -p22 -p23 host","vim ssh xyz","ssh -l a b@host"})Ver(Shell.DestinoSSH(s,"qa")==null,s);
  Ver(Shell.PastaOSC("7;file://abc/tmp/x%20y")=="/tmp/x y","pasta");
  foreach(var s in new[]{"7;file://abc","7;file://x/a%0d","7;file://x/../b","7;https://x/y"})Ver(Shell.PastaOSC(s)==null,"osc");
  using(var f=new Form{ClientSize=new Size(1100,650)})using(var abas=new TabControl{Dock=DockStyle.Fill}){
   var t=new TabPage("cat"){Tag=P("192.0.2.40")};abas.TabPages.Add(t);f.Controls.Add(abas);f.Opacity=0;f.Show();Application.DoEvents();
   var camada=new CamadasSSH(t,"",false,()=>{});
   camada.Teste=(term,dest,via,panel)=>{
    if(via!=null)Ver(dest.Via==via.Id&&dest.Segredo==null,"gateway");
    if(dest.Host=="falha")throw new Exception("falha");
   };
   camada.Entrar((Perfil)t.Tag);Painel(t,"192.0.2.40");
   var cat=CamadasSSH.Ativo(t);
   cat.Escrever("qa$ ssh abc");Ver(cat.LinhaSSH().EndsWith("ssh abc"),"leitura");
   cat.Salto(P("abc"));Painel(t,"abc");var abc=CamadasSSH.Ativo(t);
   abc.Salto(P("xyz"));Painel(t,"xyz");CamadasSSH.Ativo(t).FimSSH(null);
   Painel(t,"abc");Ver(abc==CamadasSSH.Ativo(t),"mesmo shell");
   abc.FimSSH(null);Painel(t,"192.0.2.40");Ver(abc.IsDisposed&&cat==CamadasSSH.Ativo(t),"volta");
   try{cat.Salto(P("falha"));}catch(Exception e){Ver(e.Message=="falha","falha");}
   Painel(t,"192.0.2.40");
   var flags=BindingFlags.Instance|BindingFlags.NonPublic;
   typeof(Shell).GetField("conectado",flags).SetValue(cat,true);
   typeof(Shell).GetField("loginSalto",flags).SetValue(cat,"qa");
   Action<Keys> tecla=k=>typeof(Shell).GetMethod("OnKeyDown",flags).Invoke(cat,new object[]{new KeyEventArgs(k)});
   Action<string> digitar=texto=>{foreach(char ch in texto)typeof(Shell).GetMethod("OnKeyPress",flags).Invoke(cat,new object[]{new KeyPressEventArgs(ch)});};
   var login=(Perfil)t.Tag;
   int janelas=0,gravacoes=0,consultas=0,autenticacoes=0;
   string caminho=System.IO.Path.GetFullPath("testeSSH-"+Guid.NewGuid().ToString("N")+".tmp");
   string segredo=Guid.NewGuid().ToString("N");
   bool lembrar=true,cancelar=false,mostrar=false,marcada=true,primeira=false;
   login.PersistirSalto=(dest,hash,valor)=>{gravacoes++;login.Memorizar(dest,hash,valor);};
   login.ConsultarSalto=(dest,hash)=>{consultas++;return Perfil.LerSalto(login,dest,hash);};

   // Associar as funções do cofre ao mesmo perfil usado pela camada do catálogo.
   var nivel=((System.Collections.IList)typeof(CamadasSSH).GetField("pilha",flags).GetValue(camada))[0];
   var raiz=(Perfil)nivel.GetType().GetField("perfil",flags).GetValue(nivel);
   raiz.PersistirSalto=login.PersistirSalto;raiz.ConsultarSalto=login.ConsultarSalto;
   string erro=null;
   camada.Teste=(term,dest,via,pai)=>{
    if(dest.Host!="segundo"&&dest.Host!="198.51.100.82")return;
    if(dest.Host=="198.51.100.82"&&dest.UsuarioImplicito&&autenticacoes==3)dest.Identificar("oracle");
    try{
     bool ok=term.AutenticarSSH(dest,caminho,"SHA256:EXEMPLO",false,valor=>{
      if(dest.Host=="198.51.100.82"&&dest.Usuario!="oracle")erro="Usuário incorreto: "+dest.Usuario;
      autenticacoes++;return valor==segredo?0:-18;
     });
     if(!ok)term.FimSSH(null);
    }catch(Exception exc){erro=exc.Message;}
   };
   using(var tic=new Timer{Interval=40}){
    tic.Tick+=delegate{
     foreach(var dlg in Application.OpenForms.Cast<Form>().Where(x=>x!=f).ToArray()){
      if(dlg.Text!="Autenticação SSH"){erro="Diálogo inesperado "+dlg.Text;dlg.Close();continue;}
      janelas++;var box=dlg.Controls.OfType<CheckBox>().SingleOrDefault(x=>x.Name=="SalvarSenhaSSH");
      if(box==null){erro="Sem opção de salvar";dlg.Close();continue;}
      mostrar=box.Visible&&box.Enabled;marcada=box.Checked;box.Checked=lembrar;
      var chave=dlg.Controls.OfType<CheckBox>().Single(x=>x!=box);
      if(chave.Visible){primeira=true;chave.Checked=true;}
      var usuario=dlg.Controls.OfType<TextBox>().FirstOrDefault(x=>x.Name=="Usuário SSH");
      if(usuario!=null&&usuario.Text!="oracle")erro="Login incorreto na janela";
      var campo=dlg.Controls.OfType<TextBox>().Single(x=>x.UseSystemPasswordChar);
      campo.Text=segredo;
      if(cancelar){dlg.DialogResult=DialogResult.Cancel;return;}
      var ok=dlg.Controls.OfType<Button>().Single(x=>x.Text=="Conectar");
      if(!ok.Enabled){erro="Conectar inativo";dlg.Close();return;}
      ok.PerformClick();
     }
    };
    try{
     tic.Start();
     cat.Escrever("\r\ncatalogo [produção] : ");
     digitar("ssh usuario@segundo");tecla(Keys.Enter);
     Ver(erro==null&&mostrar&&!marcada&&primeira&&janelas==1&&gravacoes==1&&autenticacoes==1,"janela inicial "+erro);
     Painel(t,"segundo");Ver(t.Controls["SessaoSSH"].Controls["SftpPanel"].Visible,"SFTP ativo");
     CamadasSSH.Ativo(t).FimSSH(null);Painel(t,"192.0.2.40");
     cat.Escrever("\r\nqa@catalogo:~$ ssh us");cat.EntradaSSH("ssh usuario@segundo");tecla(Keys.Enter);
     Ver(erro==null&&consultas==1&&janelas==1&&autenticacoes==2&&gravacoes==1,"senha reutilizada");
     Painel(t,"segundo");CamadasSSH.Ativo(t).FimSSH(null);
     lembrar=false;digitar("ssh outro@segundx");tecla(Keys.Back);digitar("o");tecla(Keys.Enter);
     Ver(janelas==2&&gravacoes==1&&autenticacoes==3,"sem salvar");Painel(t,"segundo");CamadasSSH.Ativo(t).FimSSH(null);
     cancelar=true;digitar("ssh outro@segundo");tecla(Keys.Enter);
     Ver(erro==null&&janelas==3&&gravacoes==1&&autenticacoes==3,"cancelamento");Painel(t,"192.0.2.40");
     cancelar=false;lembrar=true;
     cat.LoginAtual("db_home");
     System.IO.File.Delete(caminho);
     cat.Escrever("\r\n[db_home@sb-ora01 ~]$ ");
     tecla(Keys.Up);cat.Escrever("ssh 198.51.100.82");tecla(Keys.Enter);
     Ver(erro==null&&janelas==4&&gravacoes==2&&autenticacoes==4,"histórico do catálogo "+erro);
     Painel(t,"198.51.100.82");
     Ver(((Perfil)t.Tag).Usuario=="oracle","conta do destino");
     Ver(CamadasSSH.Ativo(t).Parent.Controls["SftpPanel"].Visible,"SFTP do destino");
     CamadasSSH.Ativo(t).FimSSH(null);Painel(t,"192.0.2.40");
     cat.Escrever("\r\n[db_home@sb-ora01 ~]$ ");
     digitar("ssh 198.51.100.82");tecla(Keys.Enter);
     Ver(erro==null&&janelas==4&&autenticacoes==5&&gravacoes==2,"mesmo IP sem usuário "+erro);
     Painel(t,"198.51.100.82");CamadasSSH.Ativo(t).FimSSH(null);
     cat.Escrever("\r\n[db_home@sb-ora01 ~]$ ");tecla(Keys.Up);tecla(Keys.Enter);
     cat.Escrever("ssh 198.51.100.82");
     var limite=System.Diagnostics.Stopwatch.StartNew();
     while(CamadasSSH.Ativo(t)==cat&&limite.ElapsedMilliseconds<2200){Application.DoEvents();System.Threading.Thread.Sleep(10);}
     Painel(t,"198.51.100.82");CamadasSSH.Ativo(t).FimSSH(null);
     Ver(erro==null&&janelas==4&&autenticacoes==6,"eco atrasado");
     Ver(Shell.ConsultaLogin("198.51.100.82").Contains("ssh -G"),"resolver conta");
     Ver(Shell.ConsultaLogin("host;echo teste")==null&&Shell.ConsultaLogin("-V")==null,"host inválido");
     var explicito=Shell.DestinoSSH("ssh conta@198.51.100.82","db_home");explicito.Identificar("oracle");
     Ver(explicito.Usuario=="conta","preservar usuário explícito");
     digitar("ssh -p 2222 qa@terceiro");tecla(Keys.Enter);
     Painel(t,"terceiro");CamadasSSH.Ativo(t).FimSSH(null);
     cat.Escrever("\r\n$ ssh -p 2222 qa@terceiro");tecla(Keys.Up);tecla(Keys.Enter);
     Painel(t,"terceiro");CamadasSSH.Ativo(t).FimSSH(null);
     cat.Escrever("\r\n$ ssh remoto.invalid");tecla(Keys.Enter);Painel(t,"192.0.2.40");
    }finally{tic.Stop();if(System.IO.File.Exists(caminho))System.IO.File.Delete(caminho);}
   }
   camada.Teste=(term,dest,via,pai)=>{};
   typeof(Shell).GetField("fileBusy",flags).SetValue(cat,false);
   cat.Escrever("\u001b]7;file://catalogo/var");cat.Escrever("/log\u001b\\");
   Ver((string)typeof(Shell).GetField("ultimaPasta",flags).GetValue(cat)=="/var/log","OSC fragmentado");
   cat.Salto(P("abc"));abc=CamadasSSH.Ativo(t);abc.Salto(P("xyz"));abc.FimSSH(null);CamadasSSH.Ativo(t).FimSSH(null);Painel(t,"192.0.2.40");
  }
  Console.WriteLine("Fluxo OK "+total);return 0;
 }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
