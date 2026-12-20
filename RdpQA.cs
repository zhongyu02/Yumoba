using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Windows.Forms;
class RdpQA{
 static int n;
 static void Ok(bool b){if(!b)throw new Exception("QA "+n);n++;}
 [STAThread]static void Main(string[] a){
 string dir=Path.GetFullPath("rdp-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
 var db=Path.Combine(dir,"perfis.xml");
 var lista=Enumerable.Range(0,13).Select(i=>new Perfil{Tipo="RDP",Nome="QA"+i,Host="rdp.invalid",Usuario="adm@target.invalid]",Porta="3389"}).ToList();
 lista[0].Guardar("test-only");lista.Add(new Perfil{Tipo="SSH",Nome="Shell",Host="test.invalid",Porta="22"});
 var novos=Painel.ConfigurarRdp(lista,true);
 Ok(novos.Count(p=>p.CopiarRdp)==13&&lista.All(p=>!p.CopiarRdp));
 Ok(novos[0].Id==lista[0].Id&&novos[0].Senha()=="test-only"&&novos[13]==lista[13]);
 Repositorio.Gravar(db,novos);
 var salvos=Repositorio.LerArquivo(db);
 Ok(salvos.Count(p=>p.CopiarRdp)==13&&salvos[0].Usuario==lista[0].Usuario);
 using(var f=new Form())using(var r=new DesktopRdp()){
 f.Controls.Add(r);f.Opacity=0;f.ShowInTaskbar=false;f.Show();r.CreateControl();
 r.Preparar(salvos[1]);Ok(r.ClipboardSolicitado()&&r.Cliente().AdvancedSettings7.RedirectClipboard);
 var off=Painel.ConfigurarRdp(salvos,false);
 r.Preparar(off[1]);Ok(!r.ClipboardSolicitado());
 }
 Version v=Painel.LerVersao(a[0]);string name=Path.GetFileName(a[0]),old=Path.Combine(dir,name);File.Copy(a[1],old);
 var exe=File.ReadAllBytes(a[0]);byte[] bytes;
 using(var ms=new MemoryStream()){
 using(var zip=new ZipArchive(ms,ZipArchiveMode.Create,true)){
 using(var f=zip.CreateEntry(name).Open())f.Write(exe,0,exe.Length);}
 bytes=ms.ToArray();}
 var digest="sha256:"+Painel.Hash(bytes);
 string json="{\"tag_name\":\"v"+v.ToString(3)+"\",\"assets\":[{\"name\":\"Yumoba-"+v.ToString(3)+"-Windows-x64.zip\",\"digest\":\""+digest+"\"}]}";
 Version proxima;
 Ok(Painel.Identificar(json,Painel.LerVersao(old),out proxima).digest==digest&&v==proxima);
 Ok(Painel.Identificar(json,v,out proxima)==null);
 Ok(Painel.Identificar(json.Replace("\"assets\"","\"prerelease\":true,\"assets\""),Painel.LerVersao(old),out proxima)==null);
 var app=Painel.ExtrairVersao(bytes,digest,v.Major);Ok(exe.SequenceEqual(app));
 bytes[25]^=1;try{Painel.ExtrairVersao(bytes,digest,v.Major);Ok(false);}catch(InvalidDataException){Ok(true);}
 try{Painel.TrocarVersao(old,File.ReadAllBytes(old),v);Ok(false);}catch(InvalidDataException){Ok(true);}
 Ok(File.ReadAllBytes(old).SequenceEqual(File.ReadAllBytes(a[1])));
 try{Painel.TrocarVersao(old,app,v,true);Ok(false);}catch(InvalidDataException){Ok(true);}
 Ok(File.ReadAllBytes(old).SequenceEqual(File.ReadAllBytes(a[1])));
 Painel.TrocarVersao(old,app,v);
 Ok(Painel.LerVersao(old)==v&&Directory.GetFiles(dir,"*.bak").Any(x=>File.ReadAllBytes(x).SequenceEqual(File.ReadAllBytes(a[1]))));
 try{Painel.TrocarVersao(old,app,v);Ok(false);}catch(InvalidOperationException){Ok(true);}
 Console.WriteLine("OK "+n+" RDP e atualizacao interna");
 }
}
