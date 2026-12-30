using System;
using System.IO;
using System.Text;
class AtualizadorQA {
 static void Check(bool ok){if(!ok)throw new Exception("Falha no atualizador");}
 static void Main(){
  Check(Painel.MotivoGithub(new Exception(),404).Contains("404"));
  Check(Painel.MotivoGithub(new Exception(),403).Contains("403"));
  Check(Painel.MotivoGithub(new System.Net.WebException("",System.Net.WebExceptionStatus.SecureChannelFailure)).Contains("TLS"));
  string json=@"{""draft"":false,""prerelease"":false,""tag_name"":""v7.1.1"",""assets"":[{""name"":""Yumoba-Setup-7.1.1-x64.exe"",""size"":3,""digest"":""sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad""}]}";
  var v=new Version("7.1.0.0");var o=Painel.Interpretar(json,v,false);
  Check(o!=null&&o.versao.ToString()=="7.1.1");
  Check(Painel.Interpretar(json,v,true)==null);
  Check(Painel.Interpretar(json.Replace("Setup-","Setup-Testes-"),v,true)!=null);
  Check(Painel.Interpretar(json,new Version("7.1.1.0"),false)==null);
  Check(Painel.Interpretar(json,new Version("8.0.0.0"),false)==null);
  Check(Painel.Interpretar(json.Replace("false","true"),v,false)==null);
  Check(Painel.Interpretar(json.Replace("v7.1.1","v7.1.1-beta"),v,false)==null);
  bool falha=false;try{Painel.Interpretar(json.Replace("sha256","bad"),v,false);}catch(InvalidDataException){falha=true;}Check(falha);
  Painel.ConferirPacote(new MemoryStream(Encoding.ASCII.GetBytes("abc")),o);
  foreach(string s in new[]{"ab","abd","abcd"}){
   falha=false;try{Painel.ConferirPacote(new MemoryStream(Encoding.ASCII.GetBytes(s)),o);}catch(InvalidDataException){falha=true;}Check(falha);
  }
  Console.WriteLine("Versoes, canais, integridade e tamanho OK");
 }
}
