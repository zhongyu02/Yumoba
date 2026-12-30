using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Diagnostics;
[assembly:AssemblyVersion("7.1.2.0")]
class Instalador : Form {
 const string Nome="Yumoba", Versao="7.1.2", Marcador="yumoba.manifest";
 static string Base=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 static string Raiz=Path.Combine(Base,"Programs",Nome,"App");
 static string App {get{return Path.Combine(Raiz,"yumoba.exe");}}
 static string Remover {get{return Path.Combine(Raiz,"Desinstalar.exe");}}
 static string Lista {get{return Path.Combine(Raiz,Marcador);}}
 static string Atalho(bool desktop){return Path.Combine(Environment.GetFolderPath(desktop?Environment.SpecialFolder.DesktopDirectory:Environment.SpecialFolder.Programs),Nome+".lnk");}
 const string Reg=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Yumoba", Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
 static string Env="Environment";
 static string Prefixo="";
 static string[] links={Atalho(false),Atalho(true)};
 static string Aspas(string s){return "\""+s+"\"";}
#if QA
 class Simulado:IDisposable{
  public Dictionary<string,string> valores=new Dictionary<string,string>();
  public void SetValue(string n,object v,RegistryValueKind tipo=RegistryValueKind.String){valores[n]=v.ToString();}
  public RegistryValueKind GetValueKind(string n){return RegistryValueKind.ExpandString;}
  public void DeleteValue(string n,bool b){valores.Remove(n);}
  public void Dispose(){}
 }
 static Dictionary<string,Simulado> dados=new Dictionary<string,Simulado>();
 static Simulado Abrir(string k){if(!dados.ContainsKey(k))dados[k]=new Simulado();return dados[k];}
 static string Ler(string k,string n){string v;Abrir(k).valores.TryGetValue(n,out v);return v;}
 static void Excluir(){dados.Remove(Reg);}
#else
 static void Excluir(){Registry.CurrentUser.DeleteSubKey(Prefixo+Reg,false);}
 static RegistryKey Abrir(string k){return Registry.CurrentUser.CreateSubKey(Prefixo+k);}
 static string Ler(string k,string n){
  using(var r=Registry.CurrentUser.OpenSubKey(Prefixo+k))return r==null?null:r.GetValue(n,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
 }
#endif
 static bool Igual(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static bool Diretorio(string s){return Igual(s.Trim().Trim('"').TrimEnd('\\'),Raiz);}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,string l,uint flags,uint timeout,out IntPtr result);
 static void AlterarPath(bool ativar,bool nosso){
  string original=Ler(Env,"Path")??"";
  var itens=original.Split(';');
  bool existe=itens.Any(Diretorio);
  if(ativar==existe||(!ativar&&!nosso))return;
  string novo=ativar?original+(original.Length==0||original.EndsWith(";")?"":";")+Raiz:string.Join(";",itens.Where(x=>!Diretorio(x)));
  using(var r=Abrir(Env)){
   if(novo.Length==0)r.DeleteValue("Path",false);
   else r.SetValue("Path",novo,Ler(Env,"Path")==null?RegistryValueKind.ExpandString:r.GetValueKind("Path"));
  }
  if(Prefixo==""){IntPtr result;SendMessageTimeout(new IntPtr(65535),26,IntPtr.Zero,"Environment",2,500,out result);}
 }
 static void Link(string caminho,bool criar){
  if(!criar&&!File.Exists(caminho))return;
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  try{
   dynamic l=shell.CreateShortcut(caminho);
   try{
    if(File.Exists(caminho)&&!Igual((string)l.TargetPath,App)){
     if(criar)throw new IOException("Já existe outro atalho em "+caminho);
     return;
    }
    if(criar){l.TargetPath=App;l.WorkingDirectory=Raiz;l.IconLocation=App+",0";l.Description=Nome;l.Save();}
    else File.Delete(caminho);
   }finally{Marshal.FinalReleaseComObject(l);}
  }finally{Marshal.FinalReleaseComObject(shell);}
 }
 static void Integrar(bool[] op){
  string comando=Aspas(App);
  string antes=Ler(Run,Nome);
  if(antes!=null&&!Igual(antes,comando)&&op[3])throw new IOException("Já existe uma inicialização com esse nome.");
  for(int i=0;i<2;i++)Link(links[i],op[i]);
  if(op[3]||Igual(antes,comando))using(var r=Abrir(Run)){
   if(op[3])r.SetValue(Nome,comando);else r.DeleteValue(Nome,false);
  }
  bool nosso=Ler(Reg,"PathYumoba")=="1";
  bool adicionar=op[2]&&!(Ler(Env,"Path")??"").Split(';').Any(Diretorio);
  AlterarPath(op[2],nosso);
  if(File.Exists(Lista))using(var r=Abrir(Reg))r.SetValue("PathYumoba",op[2]&&(nosso||adicionar)?"1":"0");
 }
 static void Livre(){
  if(!Directory.Exists(Raiz))return;
  if(!File.Exists(Lista))throw new IOException("Pasta sem registro do instalador. Preserve os arquivos e confira "+Raiz);
  foreach(var d in new[]{Raiz,Path.Combine(Raiz,"Assets")})
   if(Directory.Exists(d)&&(File.GetAttributes(d)&FileAttributes.ReparsePoint)!=0)throw new IOException("Pasta redirecionada: "+d);
  if(File.Exists(App))using(var f=File.Open(App,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
 }
 static string Validar(string item){
  item=item.Replace('/','\\');
  if(item.Length==0||item.Contains("..")||item.Contains(":")||Path.IsPathRooted(item)||
   (item.Contains("\\")&&Path.GetDirectoryName(item)!="Assets"))throw new IOException("Caminho inválido no pacote.");
  return Path.Combine(Raiz,item);
 }
 static void Desinstalar(){
  Livre();
  var arquivos=File.ReadAllLines(Lista).Select(Validar).ToArray();
  Integrar(new bool[4]);
  foreach(var arq in arquivos)if(!Igual(arq,Remover))File.Delete(arq);
  var assets=Path.Combine(Raiz,"Assets");
  if(Directory.Exists(assets)&&!Directory.EnumerateFileSystemEntries(assets).Any())Directory.Delete(assets);
  if(Igual(Application.ExecutablePath,Remover)){
   string tmp=Path.Combine(Path.GetTempPath(),"Yumoba-"+Guid.NewGuid().ToString("N")+".tmp");
   File.Move(Remover,tmp);
   try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}
  }else File.Delete(Remover);
  File.Delete(Lista);
  Excluir();
  if(!Directory.EnumerateFileSystemEntries(Raiz).Any())Directory.Delete(Raiz);
 }
#if !REMOVE
 static void Instalar(bool[] op){
  Livre();
  var antigos=new HashSet<string>(File.Exists(Lista)?File.ReadAllLines(Lista):new string[0],StringComparer.OrdinalIgnoreCase);
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("pacote"))
  using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
   var nomes=zip.Entries.Select(e=>e.FullName.Replace('/','\\')).ToArray();
   foreach(var n in nomes)if(File.Exists(Validar(n))&&!antigos.Contains(n))throw new IOException("Arquivo existente: "+n);
   // Prepare todos os arquivos antes de tocar na instalação vigente.
   string trabalho=Raiz+"-"+Guid.NewGuid().ToString("N");
   string novos=Path.Combine(trabalho,"novos"),backup=Path.Combine(trabalho,"anteriores");
   Directory.CreateDirectory(Path.Combine(novos,"Assets"));
   Directory.CreateDirectory(Path.Combine(backup,"Assets"));
   var trocados=new List<string>();
   bool preservar=false;
   try{
    foreach(var e in zip.Entries){
     using(var entrada=e.Open())using(var saida=File.Create(Path.Combine(novos,e.FullName)))entrada.CopyTo(saida);
    }
    File.WriteAllLines(Path.Combine(novos,Marcador),antigos.Union(nomes));
    bool havia=Directory.Exists(Raiz);
    try{
     Directory.CreateDirectory(Path.Combine(Raiz,"Assets"));
     foreach(var n in nomes.Concat(new[]{Marcador})){
      string alvo=Validar(n);
      if(File.Exists(alvo))File.Move(alvo,Path.Combine(backup,n));
      trocados.Add(n);
      File.Move(Path.Combine(novos,n),alvo);
     }
    }catch{
     preservar=true;
     trocados.Reverse();
     foreach(var n in trocados){
      string alvo=Validar(n),anterior=Path.Combine(backup,n);
      if(File.Exists(alvo))File.Delete(alvo);
      if(File.Exists(anterior))File.Move(anterior,alvo);
     }
     if(!havia){
      string assets=Path.Combine(Raiz,"Assets");
      if(Directory.Exists(assets)&&!Directory.EnumerateFileSystemEntries(assets).Any())Directory.Delete(assets);
      if(Directory.Exists(Raiz)&&!Directory.EnumerateFileSystemEntries(Raiz).Any())Directory.Delete(Raiz);
     }
     preservar=false;throw;
    }
   }finally{if(!preservar)Directory.Delete(trabalho,true);}
  }
  using(var r=Abrir(Reg)){
   r.SetValue("DisplayName",Nome);r.SetValue("DisplayVersion",Versao);r.SetValue("Publisher","Yumoba");
   r.SetValue("DisplayIcon",Aspas(App)+",0");r.SetValue("InstallLocation",Raiz);
   r.SetValue("UninstallString",Aspas(Remover));r.SetValue("NoModify",1);r.SetValue("NoRepair",1);
  }
  if(op!=null)Integrar(op);
 }
 CheckBox[] caixas=new CheckBox[4];
 Button acao;
 Label status;
 Instalador(){
  Text="Instalação • "+Nome;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
  Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
  ClientSize=new Size(562,494);BackColor=Color.FromArgb(20,29,44);ForeColor=Color.White;
  var logo=new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(28,23,46,46)};
  Controls.Add(logo);
  Texto(Nome,90,16,420,36,17);Texto("Windows x64   •   "+Versao+"   •   Somente sua conta",92,52,446,26,10);
  Texto("Pasta de instalação",28,96,500,24,11);
  Texto(Raiz,30,124,508,42,9).ForeColor=Color.LightSteelBlue;
  string[] titulos={"Adicionar ao Menu Iniciar","Criar atalho na área de trabalho","Adicionar ao PATH para executar yumoba em novos terminais","Iniciar automaticamente ao entrar no Windows"};
  bool instalado=File.Exists(Lista);
  bool[] ativo={!instalado||File.Exists(links[0]),File.Exists(links[1]),Ler(Reg,"PathYumoba")=="1",Igual(Ler(Run,Nome),Aspas(App))};
  for(int i=0;i<4;i++){
   caixas[i]=new CheckBox{Text=titulos[i],Checked=ativo[i],Bounds=new Rectangle(30,165+i*38,510,34)};
   Controls.Add(caixas[i]);
  }
  var opcaoX=new CheckBox{Text="Instalar VcXsrv via WinGet (X11)",Bounds=new Rectangle(30,315,342,32)};
  Controls.Add(opcaoX);
  var linkX=new LinkLabel{Text="Site oficial ↗",Bounds=new Rectangle(383,320,151,26),LinkColor=Color.Turquoise};
  linkX.LinkClicked+=delegate{try{Process.Start(new ProcessStartInfo("https://github.com/marchaesen/vcxsrv/releases/latest"){UseShellExecute=true});}catch(Exception ex){Erro(ex);}};
  Controls.Add(linkX);
  status=Texto("Para remover, use Aplicativos instalados no Windows. Seus perfis e a versão portátil serão preservados.",30,352,500,72,10);
  status.ForeColor=Color.LightSteelBlue;
  var sair=new Button{Text="Fechar",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(234,428,126,40),FlatStyle=FlatStyle.Flat};
  Controls.Add(sair);CancelButton=sair;Shown+=delegate{acao.Focus();};
  acao=new Button{Text=instalado?"Atualizar":"Instalar",Bounds=new Rectangle(374,428,158,40),BackColor=Color.Turquoise,ForeColor=BackColor,FlatStyle=FlatStyle.Flat};
  Controls.Add(acao);AcceptButton=acao;
  bool feito=false;
  acao.Click+=async delegate{
   try{
    if(feito){Process.Start(new ProcessStartInfo(App){WorkingDirectory=Raiz});Close();return;}
    acao.Enabled=false;UseWaitCursor=true;
    Instalar(caixas.Select(x=>x.Checked).ToArray());
    foreach(var c in caixas)c.Enabled=false;opcaoX.Enabled=false;
    feito=true;acao.Text="Abrir Yumoba";AcceptButton=sair;
    status.Text="Instalação concluída. Para fixar o Yumoba na barra de tarefas, abra o aplicativo e clique com o botão direito no ícone dele.";
    if(opcaoX.Checked){
     try{
      var winget=Path.Combine(Base,"Microsoft","WindowsApps","winget.exe");
      if(!File.Exists(winget))throw new FileNotFoundException();
      using(var processo=Process.Start(new ProcessStartInfo(winget,"install --exact --id marha.VcXsrv --source winget --interactive"){UseShellExecute=false})){
       status.Text="Yumoba instalado. Conclua a instalação opcional do VcXsrv na janela do WinGet.";
       acao.Enabled=false;
       await System.Threading.Tasks.Task.Run(()=>processo.WaitForExit());
       if(IsDisposed)return;
       if(processo.ExitCode!=0)throw new IOException();
       status.Text="Yumoba e VcXsrv instalados. Em Ferramentas, abra a Central X11 e teste a escuta local.";
      }
     }catch(Exception){if(!IsDisposed)status.Text="Yumoba instalado. O WinGet não concluiu a instalação do VcXsrv. Use o site oficial para obtê-lo.";}
    }
   }catch(Exception e){Erro(e);}finally{if(!IsDisposed){UseWaitCursor=false;acao.Enabled=true;}}
  };
 }
 Label Texto(string s,int x,int y,int w,int h,int tam){
  var l=new Label{Text=s,Bounds=new Rectangle(x,y,w,h),Font=new Font("Segoe UI",tam,tam>10?FontStyle.Bold:FontStyle.Regular)};
  Controls.Add(l);return l;
 }
#endif
 static void Erro(Exception e){MessageBox.Show("Feche o Yumoba antes de tentar novamente.\n\n"+e.Message,Nome,MessageBoxButtons.OK,MessageBoxIcon.Error);}
#if !REMOVE
 static void AtualizarInstalado(){
  if(!File.Exists(Lista)||!File.Exists(App)||!Igual(Ler(Reg,"InstallLocation"),Raiz))
   throw new IOException("Instalação não encontrada. Use o instalador completo.");
  var anterior=new Version(FileVersionInfo.GetVersionInfo(App).FileVersion);
  if(anterior>=new Version(Versao+".0"))return;
  Instalar(null);
 }
 static void AguardarSaida(string pid){
  int id;
  if(!int.TryParse(pid,out id)||id<=0||id==Process.GetCurrentProcess().Id)throw new ArgumentException();
  Process cliente;
  try{cliente=Process.GetProcessById(id);}catch(ArgumentException){return;}
  using(cliente){
   if(cliente.HasExited)return;
   try{if(!Igual(cliente.MainModule.FileName,App))throw new InvalidOperationException("Origem inválida.");}
   catch(InvalidOperationException){if(cliente.HasExited)return;throw;}
   if(!cliente.WaitForExit(60000))throw new IOException("O aplicativo ainda está aberto.");
  }
 }
#endif

 [STAThread] static void Main(){
  Application.EnableVisualStyles();
  try{
#if QA
   string id="YumobaQA"+Guid.NewGuid().ToString("N");
   Prefixo=@"Software\"+id+@"\";
   Raiz=Path.Combine(Environment.CurrentDirectory,id);
   links=new[]{Raiz+"-menu.lnk",Raiz+"-desktop.lnk"};
   try{
    using(var r=Abrir(Env))r.SetValue("Path",@"%SystemRoot%;C:\Teste",RegistryValueKind.ExpandString);
    Instalar(new[]{true,true,true,true});
    if(!links.All(File.Exists)||!File.Exists(App)||!File.Exists(Remover)||Ler(Run,Nome)!=Aspas(App)||Ler(Reg,"UninstallString")!=Aspas(Remover)||!Ler(Env,"Path").EndsWith(Raiz))throw new Exception("instalação");
    Console.WriteLine("Instalado, atalhos, PATH, registro e inicialização OK");
    var original=File.ReadAllBytes(App);
    File.WriteAllText(App,"versão anterior");
    bool bloqueado=false;
    using(var trava=File.OpenRead(Remover)){
     try{Instalar(new[]{true,false,true,false});}catch(IOException){bloqueado=true;}
    }
    if(!bloqueado||File.ReadAllText(App)!="versão anterior")throw new Exception("rollback");
    Console.WriteLine("Recuperação após arquivo bloqueado OK");
    Instalar(null);
    if(!links.All(File.Exists)||Ler(Run,Nome)!=Aspas(App)||!Ler(Env,"Path").EndsWith(Raiz)||!File.ReadAllBytes(App).SequenceEqual(original))throw new Exception("preferências");
    AtualizarInstalado();
    Console.WriteLine("Atualização sem alterar preferências OK");
    Instalar(new[]{true,false,true,false});
    if(!File.ReadAllBytes(App).SequenceEqual(original))throw new Exception("binário");
    using(var janela=new Instalador()){
     janela.Opacity=0;janela.ShowInTaskbar=false;janela.Show();
     using(var bmp=new Bitmap(janela.Width,janela.Height)){janela.DrawToBitmap(bmp,janela.ClientRectangle);bmp.Save("InstaladorQA.png");}
    }
    if(File.Exists(links[1])||Ler(Run,Nome)!=null||Ler(Env,"Path").Split(';').Length!=3)throw new Exception("atualização");
    string extra=Path.Combine(Raiz,"extra.txt");File.WriteAllText(extra,"teste");
    Desinstalar();
    if(!File.Exists(extra)||File.Exists(App)||links.Any(File.Exists)||Ler(Reg,"DisplayName")!=null||Ler(Env,"Path")!=@"%SystemRoot%;C:\Teste")throw new Exception("remoção");
    File.Delete(extra);Directory.Delete(Raiz);
    Console.WriteLine("Atualização, remoção e preservação OK");
   }finally{dados.Clear();}
#elif REMOVE
   if(!Igual(Application.ExecutablePath,Remover))throw new IOException("Local de instalação incorreto.");
   if(MessageBox.Show("Remover o Yumoba e seus atalhos? Seus perfis serão mantidos.",Nome,MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){
    Desinstalar();MessageBox.Show("Yumoba removido.",Nome);
   }
#else
   using(var mutex=new System.Threading.Mutex(false,@"Local\YumobaSetup")){
    if(!mutex.WaitOne(0))return;
    try{
     var args=Environment.GetCommandLineArgs();
     if(args.Length==2&&args[1]=="--atualizar")AtualizarInstalado();else if(args.Length==3&&args[1]=="--atualizar"){AguardarSaida(args[2]);AtualizarInstalado();}
     else Application.Run(new Instalador());
    }finally{mutex.ReleaseMutex();}
   }
#endif
  }catch(Exception e){
#if QA
   Console.WriteLine(e);
#else
   Erro(e);
#endif
   Environment.ExitCode=1;
  }
 }
}
