using System;
using System.Windows.Forms;

class RdpClipboardQA{
 static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
 [STAThread]static int Main(){
  Application.EnableVisualStyles();
  const string login=@"operador[DOMINIO\conta@host.invalid]";
  var lista=new System.Collections.Generic.List<Perfil>();
  Perfil salvo;
  using(var ed=new Editor(lista,null,false,"RDP",()=>null){Opacity=0,ShowInTaskbar=false}){
   ed.Show();Application.DoEvents();
   Check(ed.Controls.Find("LoginCofre",true).Length==0,"Editor antigo");
   ed.host.Text="192.0.2.15";ed.usuario.Text=login;ed.grupo.Text="QA";
   salvo=ed.Montar(true);
   Check(salvo.Host=="192.0.2.15"&&salvo.Usuario==login&&salvo.Porta=="3389"&&salvo.Grupo=="QA","RDP direto");
   ed.usuario.Text=login+"123456";
   bool recusado=false;try{ed.Montar(false);}catch(Exception){recusado=true;}
   Check(recusado,"Código no usuário");
  }
  using(var ed=new Editor(lista,salvo,false,"RDP",()=>null){Opacity=0,ShowInTaskbar=false}){
   ed.Show();Application.DoEvents();
   Check(ed.Montar(false).Usuario==login,"Reabrir");
   using(var bmp=new System.Drawing.Bitmap(ed.Width,ed.Height)){ed.DrawToBitmap(bmp,ed.ClientRectangle);bmp.Save("RdpDiretoQA.png");}
   ed.usuario.Text=@"DOMINIO\usuario";Check(ed.Montar(false).Usuario==ed.usuario.Text,"RDP comum");
  }
  using(var form=new Form{Opacity=0,ShowInTaskbar=false,Font=UI.Fonte()}){
   var tabs=new TabControl{Dock=DockStyle.Fill};form.Controls.Add(tabs);
   var tab=new TabPage();tabs.TabPages.Add(tab);form.Show();
   var rdp=DesktopRdp.Anexar(tab);
   Check(DesktopRdp.NaAba(tab)==rdp,"Controle RDP ausente na aba.");
   Check(salvo.CopiarRdp,"Padrão no editor");
   rdp.Preparar(salvo);
   Check(rdp.ClipboardSolicitado(),"Primeira conexão");
   var xml=new System.Xml.Serialization.XmlSerializer(typeof(Perfil));
   using(var reader=new System.IO.StringReader("<Perfil><Tipo>RDP</Tipo><Host>rdp.invalid</Host><Porta>3389</Porta><CopiarRdp>false</CopiarRdp></Perfil>")){
    var antigo=(Perfil)xml.Deserialize(reader);
    rdp.Preparar(antigo.Copia());Check(rdp.ClipboardSolicitado(),"Perfil antigo");
   }
   rdp.Preparar(salvo);
   Check((string)rdp.Cliente().UserName==login&&(string)rdp.Cliente().Server==salvo.Host,"Servidor e usuário ActiveX");
   var profile=new Perfil{Tipo="RDP",Nome="QA",Host="rdp.invalid",Porta="3389",CopiarRdp=true};
   rdp.Preparar(profile);
   Check(rdp.ClipboardSolicitado(),"A sessão RDP não habilitou o redirecionamento do clipboard.");
   profile.CopiarRdp=false;
   rdp.Preparar(profile);
   Check(!rdp.ClipboardSolicitado(),"A sessão RDP manteve o redirecionamento após desativá-lo.");
   using(var buf=new System.IO.MemoryStream()){
    xml.Serialize(buf,profile);buf.Position=0;
    var relido=(Perfil)xml.Deserialize(buf);rdp.Preparar(relido);
    Check(!rdp.ClipboardSolicitado(),"Desativação persistente");
   }
   rdp.Preparar(salvo);Check(rdp.ClipboardSolicitado(),"Próxima conexão independente");
  }
  Console.WriteLine("OK configuração de clipboard RDP (sessão não conectada)");
  return 0;
 }
}
