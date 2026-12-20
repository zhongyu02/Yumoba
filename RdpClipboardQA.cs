using System;
using System.Windows.Forms;

class RdpClipboardQA{
 static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
 [STAThread]static int Main(){
  Application.EnableVisualStyles();
  using(var form=new Form{Opacity=0,ShowInTaskbar=false})
  using(var rdp=new DesktopRdp()){
   form.Controls.Add(rdp);form.Show();rdp.CreateControl();
   var profile=new Perfil{Tipo="RDP",Nome="QA",Host="rdp.invalid",Porta="3389",CopiarRdp=true};
   rdp.Preparar(profile);
   Check(rdp.ClipboardSolicitado(),"A sessão RDP não habilitou o redirecionamento do clipboard.");
   profile.CopiarRdp=false;
   rdp.Preparar(profile);
   Check(!rdp.ClipboardSolicitado(),"A sessão RDP manteve o redirecionamento após desativá-lo.");
  }
  Console.WriteLine("OK configuração de clipboard RDP (sessão não conectada)");
  return 0;
 }
}
