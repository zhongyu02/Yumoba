using System;
using System.IO;
using System.Linq;
using System.Text;
class SegurancaQA {
 static int n;
 static void Check(bool ok){if(!ok)throw new Exception("Falha "+n); n++;}
 static void MustReject(Action act){try{act();}catch(InvalidDataException){n++;return;}throw new Exception("Aceitou entrada inválida");}
 [STAThread] static int Main(){
 var f=Path.GetFullPath("qa-"+Guid.NewGuid().ToString("N")+".ini");
 try{
  int ignored;
  File.WriteAllText(f,"[Bookmarks]\nqa=#0#0%host.invalid%22%test\n");
  var itens=Importacao.LerIni(f,out ignored);
  Check(itens.Count==1&&itens[0].Host=="host.invalid"&&!itens[0].DesativarMonitor);
  itens[0].DesativarMonitor=true;Check(itens[0].Copia().DesativarMonitor);
  File.WriteAllText(f,"[Bookmarks]\n"+new string('x',16385));
  MustReject(()=>Importacao.LerIni(f,out ignored));
  MustReject(()=>Importacao.Linhas(f,Encoding.UTF8).ToList());
  File.WriteAllText(f,"[Bookmarks]\n"+new string('x',513)+"=#0#0%host.invalid%22%test\n");
  MustReject(()=>Importacao.LerIni(f,out ignored));
  MustReject(()=>Importacao.ConferirEntrada(new Perfil(),5000));
  File.WriteAllText(f,"x\0y");
  MustReject(()=>Importacao.Linhas(f,Encoding.UTF8).ToList());
  Console.WriteLine("OK "+n+" limites e monitoramento");
  return 0;
 }catch(Exception e){Console.WriteLine(e);return 1;}finally{if(File.Exists(f))File.Delete(f);}
 }
}
