using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Xml.Serialization;
using System.Text.RegularExpressions;

using System.Text;
using System.Security.Cryptography;
using System.Runtime.InteropServices;

[assembly: System.Reflection.AssemblyTitle("Yumoba v5.8")]
[assembly: System.Reflection.AssemblyProduct("Yumoba")]
[assembly: System.Reflection.AssemblyDescription("Cliente de sessões para Windows • versão de testes")]
[assembly: System.Reflection.AssemblyVersion("5.8.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("5.8.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("5.8.0")]

class DesktopRdp:AxHost {
 public DesktopRdp():base("A0C63C30-F08D-4AB4-907C-34905D770C7D"){Font=new Font("Segoe UI",9,GraphicsUnit.Point);}
 public dynamic Cliente(){return GetOcx();}
 public void Preparar(Perfil p){
 dynamic r=Cliente();
 r.Server=p.Ponte>0?"127.0.0.1":p.Host;
 if(!String.IsNullOrEmpty(p.Usuario)){
 var u=p.Usuario;
 int barra=u.IndexOf('\\');
 if(barra>0&&barra==u.LastIndexOf('\\')&&u.IndexOfAny(new[]{'[',']'})<0){
 r.Domain=u.Substring(0,barra);r.UserName=u.Substring(barra+1);
 }else r.UserName=u;
 }
 dynamic a=r.AdvancedSettings7;
 a.RDPPort=p.Ponte>0?p.Ponte:int.Parse(p.Porta);a.EnableCredSspSupport=true;a.AuthenticationLevel=2;a.SmartSizing=!p.TamanhoFixo;a.EnableAutoReconnect=p.Reconectar;
 a.RedirectClipboard=p.CopiarRdp;a.RedirectPrinters=p.ImprimirRdp;
 var monitor=Screen.FromControl(this).Bounds;
 int[] larg={Math.Max(800,monitor.Width),1024,1280,1366,1600,1920,2560};int[] alt={Math.Max(600,monitor.Height),768,720,768,900,1080,1440};
 int pos=Math.Min(larg.Length-1,Math.Max(0,p.Resolucao));r.DesktopWidth=larg[pos];r.DesktopHeight=alt[pos];
 if(!String.IsNullOrEmpty(p.Segredo))a.ClearTextPassword=p.Senha();
 }
}

class Shell:RichTextBox {
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern int libssh2_init(int flags);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern IntPtr libssh2_version(int v);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern IntPtr libssh2_session_init_ex(IntPtr a,IntPtr b,IntPtr c,IntPtr d);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern void libssh2_session_set_timeout(IntPtr s,int ms);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern void libssh2_session_set_blocking(IntPtr s,int mode);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern int libssh2_session_handshake(IntPtr s,IntPtr socket);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern IntPtr libssh2_hostkey_hash(IntPtr s,int type);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern int libssh2_userauth_password_ex(IntPtr s,byte[] u,int n,byte[] p,int m,IntPtr cb);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern int libssh2_userauth_publickey_fromfile_ex(IntPtr s,byte[] u,int n,IntPtr pub,byte[] file,byte[] pass);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern IntPtr libssh2_channel_open_ex(IntPtr s,string t,int n,uint w,uint z,IntPtr m,int l);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern int libssh2_channel_request_pty_ex(IntPtr c,string term,int n,IntPtr modes,int len,int w,int h,int a,int b);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern int libssh2_channel_process_startup(IntPtr c,string r,int n,IntPtr m,int len);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern long libssh2_channel_read_ex(IntPtr c,int stream,byte[] b,long len);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern long libssh2_channel_write_ex(IntPtr c,int stream,byte[] b,long len);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern int libssh2_channel_eof(IntPtr c);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern int libssh2_channel_free(IntPtr c);
[DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)] public static extern int libssh2_session_free(IntPtr s);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr LoadLibraryEx(string name,IntPtr r,int flags);
 static bool pronto;
 static IntPtr Z=IntPtr.Zero;
 public static void Preparar(){
 if(pronto)return;
 string dll=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\Git\ucrt64\bin\libssh2-1.dll");
 if(LoadLibraryEx(dll,Z,0x900)==Z)throw new Exception("Biblioteca do Git para Windows não encontrada. Código "+Marshal.GetLastWin32Error());
 if(libssh2_init(0)!=0)throw new Exception("Erro ao iniciar SSH.");pronto=true;
 }
 readonly System.Collections.Concurrent.ConcurrentQueue<byte[]> fila=new System.Collections.Concurrent.ConcurrentQueue<byte[]>();
 volatile bool fim;volatile bool conectado;
 [DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)]
 static extern int libssh2_channel_request_pty_size_ex(IntPtr canal,int largura,int altura,int px,int py);
 volatile int geometria=(90<<16)|24;
 volatile int mudou;
 void Medir(){
 if(ClientSize.Width<70||ClientSize.Height<35||!Visible)return;
 int celula=Math.Max(1,TextRenderer.MeasureText("MMMMMMMMMM",Font,new Size(2048,128),TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width/10);
 int col=Math.Min(1024,Math.Max(8,(ClientSize.Width-SystemInformation.VerticalScrollBarWidth-6)/celula));
 int lin=Math.Min(512,Math.Max(2,(ClientSize.Height-4)/Math.Max(Font.Height,1)));
 int valor=(col<<16)|lin;if(valor!=geometria){mudou=Environment.TickCount;geometria=valor;}
 }
 internal static string PrepararColagem(string texto,Func<int,bool> aceitar){
 if(string.IsNullOrEmpty(texto))return "";
 if(Encoding.UTF8.GetByteCount(texto)>65536)throw new ArgumentException("Cole até 64 KiB por vez.");
 texto=texto.Replace("\r\n","\n").Replace('\r','\n').TrimEnd('\n');
 if(texto.Any(c=>Char.IsControl(c)&&c!='\n'&&c!='\t'))throw new ArgumentException("A colagem contém caracteres de controle.");
 int linhas=1+texto.Count(c=>c=='\n');
 if((linhas>1||texto.Contains("\t"))&&!aceitar(linhas))return "";
 return texto.Replace('\n','\r');
 }
 internal void CopiarTexto(){
 if(SelectionLength>0)Clipboard.SetText(SelectedText,TextDataFormat.UnicodeText);
 }
 internal void ColarTexto(){
 if(!conectado)throw new InvalidOperationException("Aguarde a conexão SSH.");
 string t=PrepararColagem(Clipboard.GetText(TextDataFormat.UnicodeText),n=>MessageBox.Show(this,
 "Colar "+n+" linha(s) no terminal? Quebras internas podem executar comandos. Tabulações podem acionar o preenchimento automático.",
 "Confirmar colagem",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes);
 if(t.Length!=0&&conectado)fila.Enqueue(Encoding.UTF8.GetBytes(t));
 Focus();
 }
 bool Atalho(Keys k){
 if(k==(Keys.Control|Keys.Shift|Keys.C)||k==(Keys.Control|Keys.Insert)||(k==(Keys.Control|Keys.C)&&SelectionLength>0)){
 UI.Tentar(CopiarTexto);return true;
 }
 if(k==(Keys.Control|Keys.V)||k==(Keys.Control|Keys.Shift|Keys.V)||k==(Keys.Shift|Keys.Insert)){
 UI.Tentar(ColarTexto);return true;
 }
 return false;
 }
 protected override bool ProcessCmdKey(ref Message msg, Keys keyData){
 if(Atalho(keyData))return true;
 if(conectado&&(keyData&Keys.Modifiers)==Keys.Control){
 var code=keyData&Keys.KeyCode;
 if(code>=Keys.A&&code<=Keys.Z&&code!=Keys.V){fila.Enqueue(new byte[]{(byte)(1+(int)code-(int)Keys.A)});return true;}
 }
 return base.ProcessCmdKey(ref msg,keyData);
 }

 public Shell(){
 Dock=DockStyle.Fill;ReadOnly=true;DetectUrls=false;WordWrap=false;BorderStyle=BorderStyle.None;BackColor=Color.FromArgb(19,30,44);ForeColor=Color.WhiteSmoke;Font=new Font("Consolas",11);
 Resize+=delegate{Medir();};VisibleChanged+=delegate{Medir();};FontChanged+=delegate{Medir();};
 HideSelection=false;ShortcutsEnabled=false;
 var menuTexto=new ContextMenuStrip();
 var copia=menuTexto.Items.Add("Copiar seleção    Ctrl+Shift+C",null,delegate{UI.Tentar(CopiarTexto);});
 var cola=menuTexto.Items.Add("Colar no terminal    Ctrl+Shift+V",null,delegate{UI.Tentar(ColarTexto);});
 menuTexto.Items.Add("Selecionar tudo",null,delegate{SelectAll();});
 menuTexto.Opening+=delegate{copia.Enabled=SelectionLength>0;cola.Enabled=conectado;};
 ContextMenuStrip=menuTexto;
 Disposed+=delegate{fim=true;menuTexto.Dispose();};
 }
 protected override bool IsInputKey(Keys k){return true;}
 protected override void OnKeyDown(KeyEventArgs e){
 if(Atalho(e.KeyData)){e.SuppressKeyPress=true;return;}
 if(!conectado)return;
 string t=null;
 switch(e.KeyCode){case Keys.Up:t="\x1b[A";break;case Keys.Down:t="\x1b[B";break;case Keys.Left:t="\x1b[D";break;case Keys.Right:t="\x1b[C";break;case Keys.Delete:t="\x1b[3~";break;case Keys.Home:t="\x1b[H";break;case Keys.End:t="\x1b[F";break;case Keys.Back:t=CtrlH?"\b":"\x7f";break;case Keys.Tab:t="\t";break;case Keys.Enter:t="\r";break;case Keys.Escape:t="\x1b";break;case Keys.C:if(e.Control)t="\x03";break;}
 if(t!=null){if(t.Length>0)fila.Enqueue(Encoding.UTF8.GetBytes(t));e.SuppressKeyPress=true;}
 }
 protected override void OnKeyPress(KeyPressEventArgs e){if(conectado)fila.Enqueue(Encoding.UTF8.GetBytes(new[]{e.KeyChar}));e.Handled=true;}

 public bool CtrlH;
 int esc,pos,baseLinha;
 string seq="";
 StringBuilder linha=new StringBuilder();
 void Csi(char op){
 int n;if(!int.TryParse(seq.Split(';')[0],out n))n=0;n=Math.Min(4096,Math.Max(0,n));int qtd=Math.Max(1,n);
 switch(op){
 case 'K':if(n==2){linha.Clear();pos=0;}else if(n==1){for(int i=0;i<=pos&&i<linha.Length;i++)linha[i]=' ';}else if(pos<linha.Length)linha.Length=pos;break;
 case 'D':pos=Math.Max(0,pos-qtd);break;
 case 'C':pos=Math.Min(4096,pos+qtd);break;
 case 'G':pos=qtd-1;break;
 case 'P':if(pos<linha.Length)linha.Remove(pos,Math.Min(qtd,linha.Length-pos));break;
 case '@':if(pos<=linha.Length)linha.Insert(pos,new string(' ',qtd));break;
 case 'J':if(n==2||n==3){Clear();baseLinha=pos=0;linha.Clear();}break;
 }
 }
 public void Escrever(string str){
 var prontas=new StringBuilder();
 foreach(char ch in str){
 if(esc==1){esc=ch=='['?2:ch==']'?3:0;seq="";continue;}
 if(esc==2){if(ch>='@'&&ch<='~'){Csi(ch);esc=0;}else if(seq.Length<40)seq+=ch;continue;}
 if(esc==3){if(ch=='\a')esc=0;else if(ch=='\x1b')esc=1;continue;}
 if(ch=='\x1b'){esc=1;continue;}
 if(ch=='\r'){pos=0;continue;}
 if(ch=='\b'){pos=Math.Max(0,pos-1);continue;}
 if(ch=='\n'||linha.Length>24000){prontas.Append(linha).Append('\n');linha.Clear();pos=0;if(ch=='\n')continue;}
 if(ch=='\t'){pos=(pos/8+1)*8;continue;}
 if(ch<' ')continue;
 while(linha.Length<pos)linha.Append(' ');
 if(pos==linha.Length)linha.Append(ch);else linha[pos]=ch;pos++;
 }
 int inicioSelecao=SelectionStart,tamanhoSelecao=SelectionLength;
 baseLinha=Math.Min(baseLinha,TextLength);ReadOnly=false;try{Select(baseLinha,TextLength-baseLinha);SelectedText=prontas.ToString()+linha.ToString();
 if(TextLength>180000){Select(0,50000);SelectedText="";inicioSelecao-=50000;}
 baseLinha=Math.Max(0,TextLength-linha.Length);}finally{ReadOnly=true;}
 if(tamanhoSelecao>0&&inicioSelecao>=0&&inicioSelecao+tamanhoSelecao<=TextLength){Select(inicioSelecao,tamanhoSelecao);return;}
 Select(Math.Min(TextLength,baseLinha+pos),0);ScrollToCaret();
 }

 [DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)]static extern IntPtr libssh2_channel_direct_tcpip_ex(IntPtr s,string host,int port,string src,int srcPort);
 public static int Ponte(TabPage tab,Perfil via,string host,int port,int entrada,string dir){
 Preparar();
 var control=new Shell{Visible=false};tab.Controls.Add(control);var handle=control.Handle;
 var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,entrada);
 listener.ExclusiveAddressUse=true;listener.Start();
 int local=((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
 control.Disposed+=delegate{listener.Stop();};
 System.Threading.Tasks.Task.Run(delegate{
 while(!control.fim){
 try{
 var client=listener.AcceptTcpClient();
 System.Threading.Tasks.Task.Run(delegate{
 using(client){control.Rodar(via,dir,false,client,host,port);}
 });
 }catch(Exception){break;}
 }
 });
 return local;
 }
 void Repassar(IntPtr s,IntPtr c,System.Net.Sockets.TcpClient origem){
 libssh2_session_set_blocking(s,0);
 var socket=origem.Client;socket.SendTimeout=8000;socket.NoDelay=true;
 var buf=new byte[32768];byte[] pend=null;
 while(!fim&&libssh2_channel_eof(c)==0){
 bool ativo=false;
 if(pend==null&&socket.Poll(0,System.Net.Sockets.SelectMode.SelectRead)){
 int l=socket.Receive(buf);if(l==0)break;pend=buf.Take(l).ToArray();
 }
 if(pend!=null){
 long k=libssh2_channel_write_ex(c,0,pend,pend.Length);
 if(k>0){pend=k==pend.Length?null:pend.Skip((int)k).ToArray();ativo=true;}
 else if(k<0&&k!=-37)throw new IOException("Erro de escrita no túnel.");
 }
 long n=libssh2_channel_read_ex(c,0,buf,buf.Length);
 if(n>0){origem.GetStream().Write(buf,0,(int)n);ativo=true;}
 else if(n<0&&n!=-37)throw new IOException("Erro de leitura no túnel.");
 if(!ativo)System.Threading.Thread.Sleep(5);
 }
 }













 void Log(string t){if(fim||IsDisposed||!IsHandleCreated)return;try{BeginInvoke((Action)delegate{if(!fim)Escrever(t);});}catch(InvalidOperationException){}}
 static void Ok(int code,string msg){if(code!=0)throw new Exception(msg+" ("+code+")");}
 public void Abrir(Perfil p,string dir,bool debug){
 CtrlH=p.CtrlH; Preparar();Medir();Focus();Escrever("Conectando a "+p.Host+"…\n");
 System.Threading.Tasks.Task.Run(()=>Rodar(p,dir,debug));
 }
 void Rodar(Perfil p,string dir,bool debug,System.Net.Sockets.TcpClient origem=null,string alvo=null,int porta=0){
 IntPtr s=Z,c=Z;
 using(var tcp=new System.Net.Sockets.TcpClient()){
 try{
 var ar=tcp.BeginConnect(p.Ponte>0?"127.0.0.1":p.Host,p.Ponte>0?p.Ponte:int.Parse(p.Porta),null,null);if(!ar.AsyncWaitHandle.WaitOne(12000))throw new Exception("Tempo de conexão esgotado.");tcp.EndConnect(ar);
 s=libssh2_session_init_ex(Z,Z,Z,Z);if(s==Z)throw new Exception("Sessão indisponível.");
 libssh2_session_set_timeout(s,15000);Ok(libssh2_session_handshake(s,tcp.Client.Handle),"Falha na negociação SSH");
 var ptr=libssh2_hostkey_hash(s,3);if(ptr==Z)throw new Exception("Chave do servidor ausente.");
 var b=new byte[32];Marshal.Copy(ptr,b,0,32);var hash="SHA256:"+Convert.ToBase64String(b).TrimEnd('=');
 var addr=p.Host.ToLowerInvariant()+":"+p.Porta;
 Directory.CreateDirectory(dir);
 var path=Path.Combine(dir,BitConverter.ToString(SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(addr)))+".hostkey");
 if(File.Exists(path)){if(File.ReadAllText(path)!=hash)throw new Exception("Chave do servidor alterada. Conexão bloqueada. Confirme com o administrador.");}
 else{
 if(fim||!(bool)Invoke((Func<bool>)(()=>MessageBox.Show(this,"Confirme com o administrador a chave de "+addr+"\n"+hash+"\nConfiar nesta chave?","Primeiro acesso SSH",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)))return;
 using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.Write(hash);
 }
 if(fim)return;
 if(debug)Log("Servidor verificado. "+hash+"\n");
 string segredo=String.IsNullOrEmpty(p.Segredo)?null:p.Senha();
 if(segredo==null&&String.IsNullOrEmpty(p.Arquivo))segredo=(string)Invoke((Func<string>)(()=>Perguntar(p)));
 if(segredo==null&&String.IsNullOrEmpty(p.Arquivo))return;
 var u=Encoding.UTF8.GetBytes(p.Usuario);var pw=Encoding.UTF8.GetBytes((segredo??"")+"\0");
 try{
 if(String.IsNullOrEmpty(p.Arquivo))Ok(libssh2_userauth_password_ex(s,u,u.Length,pw,pw.Length-1,Z),"Senha recusada ou método indisponível");
 else Ok(libssh2_userauth_publickey_fromfile_ex(s,u,u.Length,Z,Encoding.UTF8.GetBytes(p.Arquivo+"\0"),pw),"Falha na autenticação por chave");
 }finally{Array.Clear(pw,0,pw.Length);}
 if(origem!=null){c=libssh2_channel_direct_tcpip_ex(s,alvo,porta,"127.0.0.1",((System.Net.IPEndPoint)origem.Client.RemoteEndPoint).Port);if(c==Z)throw new Exception("O gateway recusou o encaminhamento.");Repassar(s,c,origem);return;}
 c=libssh2_channel_open_ex(s,"session",7,2097152,32768,Z,0);if(c==Z)throw new Exception("Servidor não abriu o canal.");
 int aplicado=geometria,pendente=0;Ok(libssh2_channel_request_pty_ex(c,"xterm",5,Z,0,aplicado>>16,aplicado&65535,0,0),"Terminal indisponível");
 Ok(libssh2_channel_process_startup(c,"shell",5,Z,0),"Shell indisponível");
 libssh2_session_set_blocking(s,0);conectado=true;
 var buf=new byte[8192];var chars=new char[8194];var dec=Encoding.UTF8.GetDecoder();byte[] pend=null;
 while(!fim&&libssh2_channel_eof(c)==0){
 if(pendente==0&&aplicado!=geometria&&unchecked(Environment.TickCount-mudou)>=140)pendente=geometria;
 if(pendente!=0){
 int rc=libssh2_channel_request_pty_size_ex(c,pendente>>16,pendente&65535,0,0);
 if(rc!=-37){aplicado=pendente;pendente=0;if(rc!=0&&debug)Log("\\nO servidor não confirmou a nova dimensão ("+rc+").\\n");}
 }
 if(pendente==0&&(pend!=null||fila.TryDequeue(out pend))){
 long k=libssh2_channel_write_ex(c,0,pend,pend.Length);if(k>0)pend=k==pend.Length?null:pend.Skip((int)k).ToArray();else if(k<0&&k!=-37)throw new Exception("Falha de escrita.");
 }
 long n=libssh2_channel_read_ex(c,0,buf,buf.Length);
 if(n>0)Log(new string(chars,0,dec.GetChars(buf,0,(int)n,chars,0)));else if(n<0&&n!=-37)throw new Exception("Conexão interrompida.");
 else System.Threading.Thread.Sleep(15);
 }
 }catch(Exception ex){if(!fim){if(origem==null)Log("\n"+ex.Message+"\n");else try{BeginInvoke((Action)delegate{if(!fim)MessageBox.Show("Túnel SSH • "+ex.Message);});}catch(InvalidOperationException){}}}
 finally{conectado=false;tcp.Close();if(s!=Z){if(c!=Z)libssh2_channel_free(c);libssh2_session_free(s);}if(!fim)Log("\nSessão encerrada.\n");}
 }}
 string Perguntar(Perfil p){
 using(var f=new Form{Text="Senha de "+p.Usuario+"@"+p.Host,ClientSize=new Size(390,110),StartPosition=FormStartPosition.CenterParent}){
 var t=new TextBox{Left=15,Top=15,Width=355,UseSystemPasswordChar=true};f.Controls.Add(t);
 var b=new Button{Text="Conectar",Left=250,Top=55,Width=120,DialogResult=DialogResult.OK};f.Controls.Add(b);f.AcceptButton=b;
 Noite.Aplicar(f); return f.ShowDialog(this)==DialogResult.OK?t.Text:null;}
 }
}

static class Noite{
 public static Color fundo=Color.FromArgb(26,29,36),painel=Color.FromArgb(37,42,52),texto=Color.FromArgb(223,229,239);
 public static void Aplicar(Control raiz){
 raiz.BackColor=fundo;raiz.ForeColor=texto;
 foreach(Control c in raiz.Controls){
 if(c is Button){var b=(Button)c;b.BackColor=b.Text.Contains("Conectar")||b.Text.Contains("Novo")||b.Text.Contains("conectar")?Color.FromArgb(0,113,112):Color.FromArgb(57,65,81);b.ForeColor=Color.White;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(25,102,145);}
 else if(c is TextBox||c is ComboBox||c is ListView||c is TreeView){c.BackColor=painel;c.ForeColor=texto;if(c is ComboBox)((ComboBox)c).FlatStyle=FlatStyle.Flat;}
 else Aplicar(c);
 }
 }
}
public class Perfil {
 public string Id=Guid.NewGuid().ToString("N"),Via,Escuta,Alvo,PortaAlvo;
 public bool Local,CtrlH;
 public bool TamanhoFixo,Reconectar,CopiarRdp,ImprimirRdp;
 public int Resolucao;
 [XmlIgnore]public bool Temporaria;
 public List<Regra> Outras=new List<Regra>();
 public IEnumerable<Regra> ListaRegras(){
 if(Local)yield return new Regra(Escuta,Alvo,PortaAlvo);
 if(Outras!=null)foreach(var regra in Outras)yield return regra;
 }
 [XmlIgnore]public int Ponte;
 public Perfil Copia(){var c=(Perfil)MemberwiseClone();c.Outras=Outras==null?new List<Regra>():Outras.Select(r=>new Regra(r.Escuta,r.Alvo,r.Porta)).ToList();return c;}
 public void Conferir(){
 var usadas=new HashSet<string>();
 foreach(var r in ListaRegras()){
 if(!usadas.Add(Port(r.Escuta)))throw new Exception("Uma porta local está repetida.");
 Server(r.Alvo);Port(r.Porta);
 }
 }
 public string Segredo;
 public string Destinatario(){return (Tipo=="RDP"?"rdp":"ssh")+"\n"+Host+"\n"+Porta+"\n"+Usuario;}
 byte[] Entropia(){return Encoding.UTF8.GetBytes(Destinatario());}
 public void Guardar(string valor){
 var b=Encoding.UTF8.GetBytes(valor);
 try{Segredo=Convert.ToBase64String(ProtectedData.Protect(b,Entropia(),DataProtectionScope.CurrentUser));}finally{Array.Clear(b,0,b.Length);}
 }
 public string Senha(){
 var b=ProtectedData.Unprotect(Convert.FromBase64String(Segredo),Entropia(),DataProtectionScope.CurrentUser);
 try{return Encoding.UTF8.GetString(b);}finally{Array.Clear(b,0,b.Length);}
 }
 public string Tipo,Nome,Grupo,Host,Porta,Usuario,Entrada,Destino,Saida,Arquivo;
 static string Port(string s){ushort n;if(!ushort.TryParse(s,out n)||n==0)throw new Exception("Informe portas entre 1 e 65535.");return n.ToString();}
 static string Server(string s){
 if(String.IsNullOrEmpty(s)||s.StartsWith("-")||!Regex.IsMatch(s,@"\A[a-zA-Z0-9_.:-]+\z")||Uri.CheckHostName(s)==UriHostNameType.Unknown)throw new Exception("Confira o endereço de servidor ou destino.");
 return s.Contains(":")?"["+s+"]":s;
 }
 static bool ArquivoLocal(string nome){
 if(String.IsNullOrEmpty(nome)||!System.Text.RegularExpressions.Regex.IsMatch(nome,@"^[A-Za-z]:[\\/]")||nome.IndexOf(':',2)>=0)return false;
 return new DriveInfo(nome.Substring(0,1)).DriveType!=DriveType.Network&&File.Exists(nome);
 }
 public void Validar(){
 if(String.IsNullOrWhiteSpace(Nome))throw new Exception("Informe um nome.");
 if(Tipo=="Externo"){
 if(!ArquivoLocal(Arquivo))throw new Exception("Selecione um arquivo de perfil ou atalho existente.");
 return;
 }
 if(Tipo!="RDP"){
 var m=Regex.Match(Host??"", @"^(?:ssh://)?(?:(?<user>[^@\s]+)@)?(?<host>\[[a-fA-F0-9:]+\]|[^:@/\s]+)(?::(?<port>\d+))?/?$");
 if(m.Success){
 if(m.Groups["user"].Success)Usuario=m.Groups["user"].Value;
 Host=m.Groups["host"].Value.Trim('[',']');
 if(m.Groups["port"].Success)Porta=m.Groups["port"].Value;
 }}
 Server(Host);Port(Porta);
 if(Tipo=="RDP")return;
 if(!String.IsNullOrEmpty(Usuario)&&!Regex.IsMatch(Usuario,@"\A[a-zA-Z0-9_.][a-zA-Z0-9_.-]*\z"))throw new Exception("Confira o usuário SSH.");
 if(!String.IsNullOrWhiteSpace(Arquivo)){
 if(Arquivo.Contains("\"")||!ArquivoLocal(Arquivo))throw new Exception("Selecione uma chave OpenSSH existente.");
 }
 if(Tipo=="SSH"||Tipo=="SFTP")return;
 if(Tipo!="Local"&&Tipo!="Remoto"&&Tipo!="SOCKS5")throw new Exception("Tipo desconhecido.");
 Port(Entrada);
 if(Tipo!="SOCKS5"){Server(Destino);Port(Saida);}
 }
 public ProcessStartInfo Comando(){
 Validar();
 if(Tipo=="SSH"||Tipo=="RDP")throw new InvalidOperationException("Sessão integrada sem processo externo.");
 if(Tipo=="Externo")return new ProcessStartInfo(Arquivo){UseShellExecute=true};
 string h=Server(Host),p=Port(Porta),sys=Environment.SystemDirectory;
 bool ftp=Tipo=="SFTP";
 string args=(ftp?"-P ":"-p ")+p+" ";
 args+="-o ConnectTimeout=15 -o ServerAliveInterval=30 ";
 if(!String.IsNullOrWhiteSpace(Arquivo)){
 args+="-o IdentitiesOnly=yes -i \""+Arquivo+"\" ";
 }
 if(!ftp){
 string f=Tipo=="Local"?"-L":Tipo=="Remoto"?"-R":"-D";
 args+="-N -o ExitOnForwardFailure=yes "+f+" 127.0.0.1:"+Port(Entrada)+(f=="-D"?"":":"+Server(Destino)+":"+Port(Saida))+" ";
 }
 args+=(String.IsNullOrEmpty(Usuario)?"":Usuario+"@")+(ftp?h:Host);
 return new ProcessStartInfo(Path.Combine(sys,ftp?@"OpenSSH\sftp.exe":@"OpenSSH\ssh.exe"),args){UseShellExecute=true,WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)};
 }
}

public static class Importacao {
 public static string Local {get{return Path.Combine(Path.GetTempPath(),"Yumoba-privado","migracao-v5.dpapi");}}
 static readonly byte[] finalidade=Encoding.UTF8.GetBytes("Yumoba/Importacao/1");
 static string GitBash(){
 foreach(string raiz in new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs"),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}){
 string caminho=Path.Combine(raiz,"Git","git-bash.exe");if(File.Exists(caminho))return caminho;
 }
 return null;
 }
 public static List<Perfil> LerIni(string arquivo,out int ignoradas){
 var itens=new List<Perfil>();ignoradas=0;bool ativo=false;string pasta="MobaXterm";
 if(new FileInfo(arquivo).Length>32*1024*1024)throw new IOException("Arquivo INI acima de 32 MB.");
 using(var reader=new StreamReader(arquivo,Encoding.UTF8,true)){
 string linha;while((linha=reader.ReadLine())!=null){
 if(linha.StartsWith("[")){ativo=Regex.IsMatch(linha,@"^\[Bookmarks\d*\]$",RegexOptions.IgnoreCase);pasta="MobaXterm";continue;}
 if(!ativo)continue;
 if(linha.StartsWith("SubRep=",StringComparison.OrdinalIgnoreCase)){
 var sub=linha.Substring(7).Trim().Trim('\\','/');pasta=sub==""?"MobaXterm":"MobaXterm / "+sub.Replace("\\"," / ");continue;}
 int i=linha.IndexOf("=#",StringComparison.Ordinal);if(i<1)continue;
 int ini=linha.IndexOf('#',i+2);if(ini<0){ignoradas++;continue;}
 int fim=linha.IndexOf('#',ini+1);if(fim<0)fim=linha.Length;
 var campos=linha.Substring(ini+1,fim-ini-1).Split('%');
 var p=new Perfil{Nome=linha.Substring(0,i).Trim(),Grupo=pasta};
 if(campos.Length>=4&&(campos[0]=="4"||campos[0]=="0")){
 p.Tipo=campos[0]=="4"?"RDP":"SSH";p.Host=campos[1].Trim();p.Porta=campos[2].Trim();p.Usuario=campos[3].Trim();
 if(p.Porta=="")p.Porta=p.Tipo=="SSH"?"22":"3389";
 if(Regex.IsMatch(p.Usuario,@"\]\S+")||p.Host.Contains("@")||p.Usuario.Any(char.IsControl)){ignoradas++;continue;}
 }else if(campos.Length>=2&&campos[0]=="10"&&campos[1].EndsWith("Bash",StringComparison.OrdinalIgnoreCase)){
 p.Tipo="Externo";p.Arquivo=GitBash();if(p.Arquivo==null){ignoradas++;continue;}
 }else{ignoradas++;continue;}
 try{p.Validar();itens.Add(p);}catch(Exception){ignoradas++;}
 }}
 return itens;
 }
 public static List<Perfil> Mesclar(List<Perfil> atuais,List<Perfil> novos){
 var resposta=new List<Perfil>(atuais);
 foreach(var p in novos){
 if(resposta.Any(q=>q.Tipo==p.Tipo&&String.Equals(q.Nome,p.Nome,StringComparison.OrdinalIgnoreCase)&&
 String.Equals(q.Host??"",p.Host??"",StringComparison.OrdinalIgnoreCase)&&(q.Usuario??"")==(p.Usuario??"")&&
 (q.Porta??"")==(p.Porta??"")&&(p.Tipo!="Externo"||String.Equals(q.Arquivo,p.Arquivo,StringComparison.OrdinalIgnoreCase))))continue;
 resposta.Add(p);
 }
 return resposta;
 }
 public static void Preparar(string caminho,List<Perfil> novos){
 Directory.CreateDirectory(Path.GetDirectoryName(caminho));
 using(var mem=new MemoryStream()){
 new XmlSerializer(typeof(List<Perfil>)).Serialize(mem,novos);
 var bytes=mem.ToArray();
 try{
 var cifra=ProtectedData.Protect(bytes,finalidade,DataProtectionScope.CurrentUser);
 using(var f=new FileStream(caminho,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(cifra,0,cifra.Length);f.Flush(true);}
 }finally{Array.Clear(bytes,0,bytes.Length);}
 }}
 public static List<Perfil> Pendentes(string caminho){
 if(new FileInfo(caminho).Length>32*1024*1024)throw new IOException("Lote de importação inválido.");
 var abertos=ProtectedData.Unprotect(File.ReadAllBytes(caminho),finalidade,DataProtectionScope.CurrentUser);
 try{
 using(var ms=new MemoryStream(abertos)){
 var lista=Repositorio.Ler(ms);
 foreach(var p in lista){
 if(!string.IsNullOrEmpty(p.Segredo)||!String.IsNullOrEmpty(p.Via)||p.Local||p.ListaRegras().Any()||
 (p.Tipo=="Externo"?!String.Equals(p.Arquivo,GitBash(),StringComparison.OrdinalIgnoreCase):((p.Tipo!="SSH"&&p.Tipo!="RDP")||!String.IsNullOrEmpty(p.Arquivo))))throw new InvalidDataException("Lote de importação inválido.");
 p.Validar();
 }return lista;
 }}finally{Array.Clear(abertos,0,abertos.Length);}
 }
}
public static class Repositorio {
 static readonly XmlSerializer xml=new XmlSerializer(typeof(List<Perfil>));
 public static List<Perfil> Ler(Stream f){
 var opt=new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=64L*1024*1024};
 using(var reader=System.Xml.XmlReader.Create(f,opt))return (List<Perfil>)xml.Deserialize(reader);
 }
 // Formato YMB1: modo, salt de 16 bytes e conteúdo DPAPI autenticado.
 static readonly byte[] marca=Encoding.ASCII.GetBytes("YMB1");
 static byte[] sal=new byte[16], chave;
 static bool Cofre(byte[] b){return b.Length>21&&marca.SequenceEqual(b.Take(4));}
 static byte[] Bytes(string path){
 if(new FileInfo(path).Length>128L*1024*1024)throw new IOException("Base excede 128 MB.");
 return File.ReadAllBytes(path);
 }
 [DllImport("bcrypt.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int BCryptOpenAlgorithmProvider(out IntPtr alg,string id,string provider,int flags);
 [DllImport("bcrypt.dll",ExactSpelling=true)]
 static extern int BCryptDeriveKeyPBKDF2(IntPtr alg,byte[] pwd,int n,byte[] salt,int size,ulong rounds,[Out] byte[] output,int length,int flags);
 [DllImport("bcrypt.dll",ExactSpelling=true)]
 static extern int BCryptCloseAlgorithmProvider(IntPtr alg,int flags);
 static byte[] Derivar(string senha,byte[] salt){
 if(senha==null)return null;
 IntPtr alg;
 if(BCryptOpenAlgorithmProvider(out alg,"SHA256",null,8)!=0)throw new CryptographicException("PBKDF2 indisponível.");
 byte[] bytes=Encoding.UTF8.GetBytes(senha),key=new byte[32];
 try{
 if(BCryptDeriveKeyPBKDF2(alg,bytes,bytes.Length,salt,salt.Length,600000,key,key.Length,0)!=0)throw new CryptographicException("Falha ao derivar a chave.");
 return key;
 }finally{Array.Clear(bytes,0,bytes.Length);BCryptCloseAlgorithmProvider(alg,0);}
 }

 static byte[] Proteger(byte[] dados,byte[] key,byte[] salt){
 var cab=marca.Concat(new byte[]{(byte)(key==null?0:1)}).Concat(salt).ToArray();
 return cab.Concat(ProtectedData.Protect(dados,cab.Concat(key??new byte[0]).ToArray(),DataProtectionScope.CurrentUser)).ToArray();
 }
 static byte[] Abrir(byte[] b,byte[] key){
 if(!Cofre(b)||b[4]!=(key==null?0:1))throw new CryptographicException("Formato ou senha inválidos.");
 return ProtectedData.Unprotect(b.Skip(21).ToArray(),b.Take(21).Concat(key??new byte[0]).ToArray(),DataProtectionScope.CurrentUser);
 }
 internal static List<Perfil> Legado(string origem){var b=Bytes(origem);try{return Validar(b);}finally{Array.Clear(b,0,b.Length);}}
 static List<Perfil> Validar(byte[] dados){
 using(var f=new MemoryStream(dados))return Ler(f);
 }
 public static List<Perfil> LerArquivo(string path){
 var plano=Abrir(Bytes(path),chave);
 try{return Validar(plano);}finally{Array.Clear(plano,0,plano.Length);}
 }
 static void Trocar(string path,byte[] b){
 Directory.CreateDirectory(Path.GetDirectoryName(path));
 var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
 try{
 using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(b,0,b.Length);f.Flush(true);}
 if(!Bytes(tmp).SequenceEqual(b))throw new IOException("Falha ao conferir a gravação.");
 if(!MoveFileEx(tmp,path,9))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
 }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static byte[] Empacotar(byte[] plano,byte[] key,byte[] salt){
 var b=Proteger(plano,key,salt);var teste=Abrir(b,key);
 try{if(!teste.SequenceEqual(plano))throw new IOException("Dados divergentes.");Validar(teste);}
 finally{Array.Clear(teste,0,teste.Length);}
 return b;
 }
 public static void Gravar(string path,List<Perfil> novos){
 byte[] plano;
 using(var ms=new MemoryStream()){xml.Serialize(ms,novos);plano=ms.ToArray();Array.Clear(ms.GetBuffer(),0,(int)ms.Length);}
 try{
 var b=Empacotar(plano,chave,sal);
 if(File.Exists(path)){
 var anterior=Bytes(path);var dados=Abrir(anterior,chave);
 try{Validar(dados);}finally{Array.Clear(dados,0,dados.Length);}
 Trocar(path+".bak",anterior);
 }else if(!File.Exists(path+".bak"))Trocar(path+".bak",b);
 Trocar(path,b);
 }finally{Array.Clear(plano,0,plano.Length);}
 }
 internal static List<Perfil> Inicializar(string path,Func<string> pedir,bool converter){
 if(!File.Exists(path)){
 if(File.Exists(path+".bak"))throw new IOException("Base ausente. Preserve o backup e restaure uma cópia antes de continuar.");
 return new List<Perfil>();
 }
 var b=Bytes(path);bool protegido=Cofre(b);
 var salt=protegido?b.Skip(5).Take(16).ToArray():new byte[16];
 byte[] key=null,plano=null;
 try{
 if(protegido&&b[4]==1){var senha=pedir();if(senha==null)throw new OperationCanceledException();key=Derivar(senha,salt);}
 plano=protegido?Abrir(b,key):b;
 var lista=Validar(plano);
 if(converter){
 if(File.Exists(path+".bak")){
 var antigo=Bytes(path+".bak");
 if(!Cofre(antigo))try{Trocar(path+".bak",Empacotar(antigo,key,salt));}finally{Array.Clear(antigo,0,antigo.Length);}
 }else if(!protegido)Trocar(path+".bak",Empacotar(plano,key,salt));
 if(!protegido)Trocar(path,Empacotar(plano,key,salt));
 }
 Limpar();chave=key;key=null;sal=salt;
 return lista;
 }finally{if(key!=null)Array.Clear(key,0,key.Length);if(plano!=null)Array.Clear(plano,0,plano.Length);}
 }
 internal static void Limpar(){if(chave!=null)Array.Clear(chave,0,chave.Length);chave=null;}
 internal static void Alterar(string path,string atual,string nova){
 if(chave!=null){
 var prova=Derivar(atual,sal);
 if(prova==null)throw new CryptographicException();
 int diff=0;for(int i=0;i<32;i++)diff|=prova[i]^chave[i];Array.Clear(prova,0,prova.Length);
 if(diff!=0)throw new CryptographicException("Senha atual incorreta.");
 }
 if(nova!=null&&(nova.Trim().Length<12||nova.Length>256))throw new ArgumentException("Use de 12 a 256 caracteres.");
 var salt=new byte[16];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(salt);
 byte[] key=Derivar(nova,salt),plano=null,backup=null;
 try{
 plano=Abrir(Bytes(path),chave);
 var b=Empacotar(plano,key,salt);
 if(File.Exists(path+".bak")){
 backup=Abrir(Bytes(path+".bak"),chave);
 Trocar(path+".bak",Empacotar(backup,key,salt));
 }else Trocar(path+".bak",b);
 Trocar(path,b);Limpar();chave=key;key=null;sal=salt;
 }finally{foreach(var v in new[]{key,plano,backup})if(v!=null)Array.Clear(v,0,v.Length);}
 }
 internal static bool ConfirmarAcesso(){
 if(chave==null)return true;
 string frase=Pedir("Confirme sua senha mestra",false);
 if(frase==null)return false;
 byte[] teste=Derivar(frase,sal);
 try{int diff=0;for(int i=0;i<teste.Length;i++)diff|=chave[i]^teste[i];
 if(diff!=0)throw new CryptographicException("Senha mestra incorreta.");return true;}
 finally{Array.Clear(teste,0,teste.Length);}
 }
 internal static byte[] Transferir(byte[] entrada,string senha,bool proteger){
 if(string.IsNullOrEmpty(senha)||senha.Trim().Length<12)throw new ArgumentException("Use pelo menos 12 caracteres.");
 var marcaArquivo=Encoding.ASCII.GetBytes("YTX1");
 if(entrada.Length>67108864)throw new InvalidDataException("Limite de 64 MiB.");
 if(!proteger&&(entrada.Length<84||!entrada.Take(4).SequenceEqual(marcaArquivo)))throw new InvalidDataException("Arquivo de transferência inválido.");
 var salt=new byte[16];var iv=new byte[16];
 if(proteger){using(var rng=RandomNumberGenerator.Create()){rng.GetBytes(salt);rng.GetBytes(iv);}}
 else{Buffer.BlockCopy(entrada,4,salt,0,16);Buffer.BlockCopy(entrada,20,iv,0,16);}
 var raiz=Derivar(senha,salt);
 byte[] enc=null,mac=null;
 try{
 using(var expandir=new HMACSHA256(raiz)){enc=expandir.ComputeHash(Encoding.ASCII.GetBytes("YTX1/encryption"));mac=expandir.ComputeHash(Encoding.ASCII.GetBytes("YTX1/authentication"));}
 using(var aes=Aes.Create())using(var h=new HMACSHA256(mac)){
 aes.Mode=CipherMode.CBC;aes.Padding=PaddingMode.PKCS7;aes.Key=enc;aes.IV=iv;
 if(proteger){
 using(var c=aes.CreateEncryptor()){
 var corpo=marcaArquivo.Concat(salt).Concat(iv).Concat(c.TransformFinalBlock(entrada,0,entrada.Length)).ToArray();
 if(corpo.Length+32>67108864)throw new InvalidDataException("Limite de 64 MiB.");
 return corpo.Concat(h.ComputeHash(corpo)).ToArray();
 }}
 int n=entrada.Length-32;
 var tag=h.ComputeHash(entrada,0,n);int diff=0;for(int j=0;j<32;j++)diff|=tag[j]^entrada[n+j];
 if(diff!=0)throw new CryptographicException("Senha incorreta ou arquivo alterado.");
 using(var dec=aes.CreateDecryptor())return dec.TransformFinalBlock(entrada,36,n-36);
 }
 }finally{foreach(var x in new[]{raiz,enc,mac})if(x!=null)Array.Clear(x,0,x.Length);}
 }
 internal static byte[] ExportarPerfis(List<Perfil> itens,string frase){
 var lista=itens.Where(x=>x.Tipo!="Externo").Select(x=>x.Copia()).ToList();
 if(lista.Count==0)throw new InvalidOperationException("Não há perfis exportáveis.");
 foreach(var p in lista){p.Segredo=null;p.Arquivo=null;p.CopiarRdp=false;p.ImprimirRdp=false;}
 using(var ms=new MemoryStream()){
 try{xml.Serialize(ms,lista);var b=ms.ToArray();try{return Transferir(b,frase,true);}finally{Array.Clear(b,0,b.Length);}}
 finally{Array.Clear(ms.GetBuffer(),0,(int)ms.Length);}
 }}
 internal static List<Perfil> ImportarPerfis(byte[] arquivo,string frase,List<Perfil> atuais){
 var plano=Transferir(arquivo,frase,false);
 try{
 var lista=Validar(plano);
 var mapa=new Dictionary<string,string>();
 foreach(var p in lista){
 if(p==null||String.IsNullOrEmpty(p.Id)||mapa.ContainsKey(p.Id)||p.Tipo=="Externo"||!string.IsNullOrEmpty(p.Arquivo)||!string.IsNullOrEmpty(p.Segredo))throw new InvalidDataException("Perfil não permitido.");
 p.CopiarRdp=false;p.ImprimirRdp=false;p.Validar();p.Conferir();
 mapa.Add(p.Id,Guid.NewGuid().ToString("N"));
 }
 var novos=Importacao.Mesclar(atuais,lista);
 foreach(var p in lista){
 if(novos.Contains(p))continue;
 var existente=novos.First(q=>Importacao.Mesclar(new List<Perfil>{q},new List<Perfil>{p}).Count==1);
 mapa[p.Id]=mapa.ContainsKey(existente.Id)&&lista.Contains(existente)?mapa[existente.Id]:existente.Id;
 }
 foreach(var p in lista.Where(novos.Contains)){
 p.Id=mapa[p.Id];
 if(!String.IsNullOrEmpty(p.Via)){
 if(!mapa.ContainsKey(p.Via))throw new InvalidDataException("Gateway ausente.");
 p.Via=mapa[p.Via];
 }}
 foreach(var p in novos.Skip(atuais.Count))if(!String.IsNullOrEmpty(p.Via)&&!novos.Any(q=>q.Id==p.Via&&q.Tipo=="SSH"&&String.IsNullOrEmpty(q.Via)))throw new InvalidDataException("Gateway inválido.");
 return novos;
 }finally{Array.Clear(plano,0,plano.Length);}
 }

 internal static string Pedir(string titulo,bool confirmar){
 using(var f=new Form{Text=titulo,ClientSize=new Size(480,confirmar?225:154),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
 var t=new TextBox{Left=18,Top=57,Width=440,UseSystemPasswordChar=true,MaxLength=256};
 var u=new TextBox{Left=18,Top=115,Width=440,UseSystemPasswordChar=true,MaxLength=256};
 f.Controls.Add(new Label{Left=18,Top=12,Width=450,Height=42,Text=confirmar?"Use ao menos 12 caracteres. Guarde a senha com segurança. Não há recuperação sem ela.":"Digite a senha mestra para continuar."});f.Controls.Add(t);
 if(confirmar){f.Controls.Add(new Label{Left=18,Top=93,Width=440,Text="Confirme a nova senha"});f.Controls.Add(u);}
 var ok=new Button{Text="Continuar",Left=246,Top=f.ClientSize.Height-47,Width=100,Height=32};
 var sair=new Button{Text="Cancelar",Left=355,Top=ok.Top,Width=100,Height=32,DialogResult=DialogResult.Cancel};
 ok.Click+=delegate{if(confirmar&&(t.Text!=u.Text||t.Text.Trim().Length<12)){MessageBox.Show(f,"Confira o tamanho e a confirmação da senha.");return;}f.DialogResult=DialogResult.OK;};
 f.Controls.AddRange(new Control[]{ok,sair});f.AcceptButton=ok;f.CancelButton=sair;Noite.Aplicar(f);
 return f.ShowDialog()==DialogResult.OK?t.Text:null;
 }}
 internal static void Configurar(string path,List<Perfil> dados){
 string atual=null,nova=null;bool remover=false;
 if(chave!=null){
 var r=MessageBox.Show("Alterar a senha mestra?\nSim = alterar. Não = remover. Cancelar = manter.","Senha mestra",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button3);
 if(r==DialogResult.Cancel)return;remover=r==DialogResult.No;
 atual=Pedir("Senha mestra atual",false);if(atual==null)return;
 }
 if(!remover){nova=Pedir("Nova senha mestra",true);if(nova==null)return;}
 if(!File.Exists(path))Gravar(path,dados);
 Alterar(path,atual,nova);
 MessageBox.Show(remover?"Senha mestra removida. Proteção da conta Windows mantida.":"Senha mestra configurada para esta versão. Guarde-a em local seguro.");
 }

 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool MoveFileEx(string origem,string destino,int flags);
}


class Painel:Form{
 static string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Yumoba","v5");
 static string db=Path.Combine(dir,"perfis.xml");

 static List<Perfil> Ler(){return Repositorio.LerArquivo(db);}
 List<Perfil> dados=new List<Perfil>();
 void Salvar(List<Perfil> novos){Repositorio.Gravar(db,novos);dados=novos;Mostrar();}
 void ImportarManual(){
 using(var abrir=new OpenFileDialog{Title="Importar sessões sem senhas",Filter="Configuração do MobaXterm|*.ini",FileName="MobaXterm.ini"}){
 if(abrir.ShowDialog(this)!=DialogResult.OK)return;
 int ignoradas;var perfis=Importacao.LerIni(abrir.FileName,out ignoradas);
 var mescla=Importacao.Mesclar(dados,perfis);int total=mescla.Count-dados.Count;
 if(MessageBox.Show(this,"Novos perfis   "+total+"\nJá existentes   "+(perfis.Count-total)+"\nIgnorados   "+ignoradas+"\n\nSomente destinos, nomes, usuários e portas. Bash usa Git Bash. Revise a rota e a autenticação antes de conectar. Importar?","Yumoba • Importação",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes||total==0)return;
 Salvar(mescla);MostrarBarra();
 }}
 internal int Incorporar(string arquivo){
 var lote=Importacao.Pendentes(arquivo);
 var mescla=Importacao.Mesclar(dados,lote);
 int total=mescla.Count-dados.Count;
 if(total!=0)Salvar(mescla);
 var gravados=Ler();
 if(!gravados.Select(p=>p.Id).SequenceEqual(mescla.Select(p=>p.Id)))throw new IOException("Falha na confirmação da importação.");
 File.Delete(arquivo);return total;
 }
 void VerificarLote(){
 var caminho=Importacao.Local;if(!File.Exists(caminho))return;
 try{
 int n=Incorporar(caminho);
 status.Text="  Importação verificada   •   "+n+" novos perfis   •   "+dados.Count+" no total";
 }catch(Exception ex){MessageBox.Show(this,"Não foi possível concluir a importação privada. O lote será mantido para nova tentativa.\n"+ex.Message,"Yumoba");}
 }


 TreeView arvore=new TreeView();
 TextBox pesquisa=new TextBox(),rapida;
 Panel lateral,home,atalhos,faixa,barraAbas,corpo,marca;
 SplitContainer divisao;
 MenuStrip menu;
 Label status,contagem,tituloRecentes;
 ImageList imagens=new ImageList();
 Dictionary<string,TreeNode> indice=new Dictionary<string,TreeNode>();
 TabControl abas=new AbasEscuras();
 TabPage inicio=new TabPage("Início");
 bool telaCheia,atualizando;
 FormWindowState janela;
 Rectangle posicao;
 int primeiro;
 List<string> recentes=new List<string>();
 string favoritos{get{return Path.Combine(dir,"recentes.txt");}}
 void Historico(Perfil p){
 if(!dados.Any(a=>a.Id==p.Id))return;
 recentes.Remove(p.Id);recentes.Insert(0,p.Id);recentes=recentes.Take(9).ToList();
 try{Directory.CreateDirectory(dir);File.WriteAllLines(favoritos,recentes);}catch(IOException){}catch(UnauthorizedAccessException){}
 AtualizarHome();
 }
 Perfil Atual(){return arvore.SelectedNode==null?null:arvore.SelectedNode.Tag as Perfil;}
 void Mostrar(){
 if(atualizando)return;
 atualizando=true;var anterior=Atual();var pesquisaAtual=pesquisa.Text.Trim();int total=0;
 arvore.BeginUpdate();
 try{
 indice.Clear();arvore.Nodes.Clear();
 var root=arvore.Nodes.Add("root",modo=="Sessões"?"Minhas sessões":modo,"Pasta","Pasta");
 var grupos=new Dictionary<string,TreeNode>(StringComparer.CurrentCultureIgnoreCase);
 foreach(var p in dados.OrderBy(q=>q.Grupo).ThenBy(q=>q.Nome)){
 if(!Compativel(p))continue;
 if(string.Join(" ",new[]{p.Nome,p.Tipo,p.Grupo,p.Host,p.Usuario,p.Porta}).IndexOf(pesquisaAtual,StringComparison.CurrentCultureIgnoreCase)<0)continue;
 var pai=root;
 if(!String.IsNullOrWhiteSpace(p.Grupo)){
 if(!grupos.TryGetValue(p.Grupo,out pai)){pai=root.Nodes.Add(p.Grupo,p.Grupo,"Pasta","Pasta");grupos[p.Grupo]=pai;}
 }
 var no=pai.Nodes.Add(p.Id,p.Nome,p.Tipo,p.Tipo);no.Tag=p;
 no.ToolTipText=p.Tipo+"    "+(p.Tipo=="Externo"?p.Arquivo:p.Host+"  ·  "+p.Porta);
 indice[p.Id]=no;total++;
 }
 root.Expand();if(total<150||pesquisaAtual!="")root.ExpandAll();
 if(anterior!=null&&indice.ContainsKey(anterior.Id))arvore.SelectedNode=indice[anterior.Id];
 else if(pesquisaAtual!=""&&total>0)arvore.SelectedNode=indice.Values.First();
 if(total==0)root.Nodes.Add("vazio",pesquisaAtual==""?"Nova sessão…":"Nenhum resultado","Nova","Nova");
 contagem.Text=total+" de "+dados.Count+" sessões";
 }finally{arvore.EndUpdate();atualizando=false;}
 AtualizarHome();Estado();
 }
 void Estado(){
 var p=Contexto();status.Text="  "+(p==null?"Yumoba  •  v5.8":p.Tipo+"     "+p.Nome+"     "+p.Host+(String.IsNullOrEmpty(p.Porta)?"":"  ·  "+p.Porta)+(String.IsNullOrEmpty(p.Via)?"":"     via gateway SSH"))+"      |      "+Math.Max(0,abas.TabPages.Count-1+(fixada==null?0:1))+" abas abertas";
 }
 void AtualizarHome(){
 if(atalhos==null)return;
 UI.Limpar(atalhos);
 var perfis=recentes.Select(id=>dados.FirstOrDefault(q=>q.Id==id)).Where(q=>q!=null).ToList();
 tituloRecentes.Text=perfis.Count==0?"Sessões salvas":"Sessões recentes";
 if(perfis.Count==0)perfis=dados.OrderBy(q=>q.Nome).Take(9).ToList();
 if(!perfis.Any()){
 tituloRecentes.Text="Criar uma sessão";
 int j=0;foreach(string id in new[]{"SSH","RDP","SFTP","Local","Remoto","SOCKS5"}){
 var tipo=id;var btn=UI.Btn(atalhos,"   "+tipo,(j%3)*200,j/3*39,193,34,()=>Editar(null,false,tipo));IconeEsquerda(btn,tipo);j++;
 }
 }else{
 int i=0;foreach(var item in perfis){
 var p=item;var bt=UI.Btn(atalhos,"   "+p.Nome.Replace("&","&&"),i%3*200,i/3*39,193,34,()=>AbrirPerfil(p));IconeEsquerda(bt,p.Tipo);i++;
 }
 }
 }
 void IconeEsquerda(Button b,string tipo){
 b.TextAlign=ContentAlignment.MiddleLeft;b.ImageAlign=ContentAlignment.MiddleLeft;b.TextImageRelation=TextImageRelation.ImageBeforeText;b.Image=imagens.Images[tipo];b.AutoEllipsis=true;b.Padding=new Padding(6,0,4,0);b.BackColor=UI.Area;
 }
 void AbrirPerfil(Perfil p){
 if(p==null){Editar(null,false);return;}
 if(p.Tipo=="Externo"&&MessageBox.Show("Abrir o arquivo "+p.Arquivo+"?","Yumoba",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
 Iniciar(p,false);
 }
 void EditarSelecionada(bool copia){
 var cur=Contexto();
 if(cur==null){Editar(null,false);return;}
 var alvo=dados.FirstOrDefault(x=>x.Id==cur.Id);
 if(alvo==null){Editar(cur,true);return;}
 Editar(alvo,copia);
 }
 void Apagar(){
 var p=Atual();
 if(Visivel()!=inicio||p==null)throw new Exception("Selecione a sessão na árvore lateral para excluí-la.");
 if(dados.Any(x=>x.Via==p.Id))throw new Exception("Este gateway é usado por outras sessões.");
 if(MessageBox.Show(this,"Excluir o perfil "+p.Nome+"?","Yumoba",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)Salvar(dados.Where(x=>x.Id!=p.Id).ToList());
 }
 Perfil NovoGateway(){
 using(var ed=new Editor(dados,null,false,"SSH",null)){
 ed.Text="Novo gateway SSH  •  Yumoba";
 ed.abrir.Visible=false;
 ed.Persistir=p=>{var conjunto=dados.ToList();conjunto.Add(p);Salvar(conjunto);};
 ed.ShowDialog(this);
 return ed.Resultado;
 }
 }
 void Editar(Perfil antigo,bool copia,string tipo="SSH",bool portas=false){
 using(var ed=new Editor(dados,antigo,copia,tipo,NovoGateway)){
 if(portas)ed.Exibir("Túneis");
 ed.Persistir=p=>{
 var atual=dados.ToList();
 if(antigo==null||copia)atual.Add(p);
 else{int index=atual.FindIndex(x=>x.Id==antigo.Id);if(index<0)throw new Exception("O perfil não existe mais.");atual[index]=p;}
 Salvar(atual);
 };
 if(ed.ShowDialog(this)!=DialogResult.OK||ed.Resultado==null)return;
 Modo("Sessões");abas.SelectedTab=inicio;
 if(indice.ContainsKey(ed.Resultado.Id)){arvore.SelectedNode=indice[ed.Resultado.Id];arvore.SelectedNode.EnsureVisible();}
 if(ed.Conectar)Iniciar(ed.Execucao,false);
 }
 }
 void Rapida(string tipo){
 var texto=rapida.Text.Trim();
 if(texto==""){Editar(null,false,tipo);return;}
 var p=new Perfil{Tipo=tipo,Nome=texto,Host=texto,Porta=tipo=="RDP"?"3389":"22"};
 if(tipo=="RDP"){
 if(Regex.IsMatch(texto,@"\]\d+@"))throw new Exception("Informe o token somente no prompt do cofre.");
 var m=Regex.Match(texto,@"^(?:(?<u>[^\s]+)@)?(?<h>\[[\da-fA-F:]+\]|[^:@\s]+)(?::(?<p>\d+))?$");
 if(!m.Success&&texto.Contains("@"))throw new Exception("Use o formato usuário@servidor ou abra Sessão → RDP → Senhasegura.");
 if(m.Success){p.Host=m.Groups["h"].Value.Trim('[',']');p.Usuario=m.Groups["u"].Value;if(m.Groups["p"].Success)p.Porta=m.Groups["p"].Value;}}
 Iniciar(p,false);
 }
 void PaginaInicial(){
 inicio.BackColor=UI.Fundo;inicio.Padding=Padding.Empty;inicio.UseVisualStyleBackColor=false;
 home=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=UI.Fundo};inicio.Controls.Add(home);
 marca=UI.Por(home,new Panel{BackColor=UI.Fundo},0,0,596,355);
 marca.Paint+=delegate(object s,PaintEventArgs e){UI.Marca(e.Graphics,174,7,1.08f);};
 var logo=UI.TextoEm(marca,"Yumoba",248,0,265,69,true);logo.Font=UI.Fonte(44,true);
 var nova=UI.Btn(marca,"   Nova sessão",72,85,218,40,()=>Editar(null,false),true);IconeEsquerda(nova,"Nova");nova.BackColor=UI.Ativo;
 var ger=UI.Btn(marca,"   Minhas sessões",303,85,220,40,MostrarBarra);IconeEsquerda(ger,"Pasta");ger.BackColor=UI.Barra;
 UI.TextoEm(marca,"Conexão rápida",0,141,290,26,true).ForeColor=UI.Fraco;
 rapida=UI.CampoEm(marca,"Conexão rápida",0,172,428);rapida.AccessibleDescription="usuário@host:porta";
 var hint=UI.TextoEm(marca,"usuário@servidor:porta",5,174,312,23);hint.BackColor=UI.Campo;hint.ForeColor=UI.Fraco;
 hint.BringToFront();hint.Click+=delegate{rapida.Focus();};
 EventHandler exibirDica=delegate{hint.Visible=rapida.TextLength==0&&!rapida.Focused;};rapida.Enter+=exibirDica;rapida.Leave+=exibirDica;rapida.TextChanged+=exibirDica;
 UI.Btn(marca,"SSH",437,171,73,29,()=>Rapida("SSH"),true);UI.Btn(marca,"RDP",518,171,75,29,()=>Rapida("RDP"));
 rapida.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;UI.Tentar(()=>Rapida("SSH"));}};
 tituloRecentes=UI.TextoEm(marca,"",0,211,446,24,true);tituloRecentes.ForeColor=UI.Fraco;
 atalhos=UI.Por(marca,new Panel(),0,240,596,115);
 home.Resize+=delegate{Centralizar();};Centralizar();
 }
 void Centralizar(){
 if(marca==null)return;
 if(home.Width>=605&&home.Height>=365){home.AutoScroll=false;}else home.AutoScroll=true;
 marca.Left=Math.Max(8,(home.ClientSize.Width-marca.Width)/2);marca.Top=Math.Max(8,(home.ClientSize.Height-marca.Height)/2-15);
 }
 void MostrarBarra(){Marcar(false);divisao.Panel1Collapsed=false;Modo("Sessões");abas.SelectedTab=inicio;pesquisa.Focus();pesquisa.SelectAll();}
 readonly System.ComponentModel.Container menusDinamicos=new System.ComponentModel.Container();
 ContextMenuStrip menuTuneis,menuAba;
 ContextMenuStrip MenuPersistente(){
 return new ContextMenuStrip(menusDinamicos){Renderer=new Escuro(),ShowImageMargin=false};
 }
 ContextMenuStrip ObterMenuTuneis(){
 if(menuTuneis!=null)return menuTuneis;
 var m=menuTuneis=MenuPersistente();
 foreach(var id in new[]{"Local","Remoto","SOCKS5"}){var t=id;Comando(m.Items,"Novo túnel "+t,()=>Editar(null,false,t));}
 Comando(m.Items,"Portas da sessão SSH…",delegate{
 var p=Contexto();
 if(p==null||p.Tipo!="SSH"){Editar(null,false,"SSH",true);return;}
 var salvo=dados.FirstOrDefault(q=>q.Id==p.Id);Editar(salvo??p,salvo==null,"SSH",true);
 });
 return m;
 }
 void FiltroTuneis(){ObterMenuTuneis().Show(Cursor.Position);}
 ContextMenuStrip ObterMenuAba(TabPage alvo){
 if(menuAba==null){
 var m=menuAba=MenuPersistente();
 Comando(m.Items,"Duplicar conexão",Abrir);Comando(m.Items,"Editar perfil…",()=>EditarSelecionada(false));
 Comando(m.Items,"Fechar",()=>{var t=m.Tag as TabPage;if(t!=null&&!t.IsDisposed)Fechar(t);});
 }
 menuAba.Tag=alvo;return menuAba;
 }

 bool lateralOculta,painel1Oculto,painel2Oculto;
 bool tamanhoOriginal,nativo,restaurando;
 DesktopRdp rdpCheio;
 TabPage abaCheia;
 Timer vigia;
 Button sairCheia;
 void PrepararTela(){
 sairCheia=UI.Btn(this,"Sair da tela cheia   F11",0,0,182,32,Ampliar);
 sairCheia.Visible=false;sairCheia.BringToFront();
 vigia=new Timer{Interval=180};
 vigia.Tick+=delegate{
 if(!telaCheia||restaurando)return;
 if(abaCheia!=null&&(abaCheia.IsDisposed||!abaCheia.Visible)){Ampliar();return;}
 if(rdpCheio!=null&&nativo){
 try{dynamic c=rdpCheio.Cliente();if(c.Connected==0||!(bool)c.FullScreen){Ampliar();return;}}catch(COMException){Ampliar();return;}
 }
 var ponto=PointToClient(Cursor.Position);
 bool centro=Math.Abs(ponto.X-ClientSize.Width/2)<104;
 sairCheia.Visible=centro&&ponto.Y>=0&&ponto.Y<(sairCheia.Visible?39:6);
 if(sairCheia.Visible)sairCheia.BringToFront();
 };
 Disposed+=delegate{vigia.Dispose();};
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
 if(key==Keys.F11||(telaCheia&&key==(Keys.Control|Keys.Alt|Keys.Pause))){UI.Tentar(Ampliar);return true;}
 return base.ProcessCmdKey(ref msg,key);
 }
 void Ampliar(){
 if(restaurando)return;
 if(telaCheia){RestaurarTela();return;}
 var t=Visivel();bool direita=t!=null&&t==fixada;
 bool sessao=t!=null&&t!=inicio;
 var monitor=Screen.FromControl(this).Bounds;
 janela=WindowState;posicao=janela==FormWindowState.Normal?Bounds:RestoreBounds;
 lateralOculta=divisao.Panel1Collapsed;painel1Oculto=duas.Panel1Collapsed;painel2Oculto=duas.Panel2Collapsed;

 telaCheia=true;abaCheia=sessao?t:null;
 try{
 SuspendLayout();
 try{
 WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;
 if(sessao){
 menu.Hide();faixa.Hide();status.Parent.Hide();barraAbas.Hide();topoSec.Hide();divisao.Panel1Collapsed=true;
 if(direita)duas.Panel1Collapsed=true;else duas.Panel2Collapsed=true;
 }
 Bounds=monitor;
 }finally{ResumeLayout(true);}
 sairCheia.Left=Math.Max(0,(ClientSize.Width-sairCheia.Width)/2);
 if(sessao){
 t.PerformLayout();
 rdpCheio=t.Controls.OfType<DesktopRdp>().FirstOrDefault();
 if(rdpCheio!=null){
 dynamic c=rdpCheio.Cliente();
 tamanhoOriginal=(bool)c.AdvancedSettings7.SmartSizing;
 try{c.AdvancedSettings7.SmartSizing=true;}catch(COMException){}
 if(c.Connected==1){
 try{c.FullScreen=true;nativo=(bool)c.FullScreen;}catch(COMException){nativo=false;}
 }
 rdpCheio.Focus();
 }else{
 var terminal=t.Controls.OfType<Shell>().FirstOrDefault(q=>q.Visible);
 if(terminal!=null)terminal.Focus();
 }
 }
 vigia.Start();
 }catch{RestaurarTela();throw;}
 }
 void RestaurarTela(){
 if(!telaCheia||restaurando)return;
 restaurando=true;
 try{
 vigia.Stop();sairCheia.Hide();
 if(rdpCheio!=null&&!rdpCheio.IsDisposed){
 try{dynamic cliente=rdpCheio.Cliente();if(nativo&&cliente.FullScreen)cliente.FullScreen=false;}catch(COMException){}
 try{rdpCheio.Cliente().AdvancedSettings7.SmartSizing=tamanhoOriginal;}catch(COMException){}
 }
 }finally{
 telaCheia=false;nativo=false;rdpCheio=null;abaCheia=null;
 SuspendLayout();
 try{
 duas.Panel1Collapsed=painel1Oculto;duas.Panel2Collapsed=painel2Oculto;
 divisao.Panel1Collapsed=lateralOculta;topoSec.Visible=true;
 barraAbas.Show();status.Parent.Show();faixa.Show();menu.Show();
 FormBorderStyle=FormBorderStyle.Sizable;Bounds=posicao;WindowState=janela;
 }finally{ResumeLayout(true);restaurando=false;}
 }
 }


 void Diagnostico(){var p=Contexto();if(p==null||p.Tipo!="SSH")throw new Exception("Selecione uma sessão SSH.");Iniciar(p,true);}
 void Ajuda(){
 MessageBox.Show(this,"Yumoba v5.8"+Environment.NewLine+Environment.NewLine+"Ctrl+Shift+C / V    Copiar e colar em SSH\nRDP    Ative Copiar na barra e use Ctrl+C / V\nCtrl+N    Nova sessão\nCtrl+E    Editar sessão\nCtrl+W    Fechar aba fora do terminal\nCtrl+Shift+D    Dividir ou reunir SSH\nCtrl+Tab    Próxima aba\nCtrl+F    Buscar sessões\nF11    Tela cheia da sessão ativa ou voltar\nCtrl+Alt+Pause    Alternar tela cheia nativa RDP\n\nSSH e RDP abrem em abas. SFTP e os túneis independentes usam o OpenSSH externo. Os perfis da v6 continuam separados.","Sobre o Yumoba");
 }
 ToolStripMenuItem Comando(ToolStripItemCollection itens,string nome,Action acao,Keys atalho=Keys.None){
 var item=new ToolStripMenuItem(nome){ForeColor=UI.Texto,BackColor=UI.Area,ShortcutKeys=atalho};
 itens.Add(item);item.Click+=delegate{UI.Tentar(acao);};return item;
 }
 ToolStripItemCollection GrupoMenu(string titulo){
 var g=new ToolStripMenuItem(titulo){ForeColor=UI.Texto};g.DropDown.Renderer=new Escuro();g.DropDown.BackColor=UI.Area;
 menu.Items.Add(g);return g.DropDownItems;
 }


 SplitContainer duas;
 AbasEscuras secundaria;
 Panel topoSec;
 Label nomeSec;
 TabPage fixada;
 bool focoSec;
 TabPage Visivel(){return focoSec&&fixada!=null?fixada:abas.SelectedTab;}
 void Marcar(bool direita){
 focoSec=direita&&fixada!=null;
 if(topoSec!=null)topoSec.BackColor=focoSec?UI.Ativo:UI.Barra;
 PintarAbas();
 }
 void SegundaArea(){
 duas=new SplitContainer{Dock=DockStyle.Fill,Orientation=Orientation.Vertical,SplitterWidth=5,BackColor=UI.Linha,Size=ClientSize,Panel2Collapsed=true};
 corpo.Controls.Add(duas);
 secundaria=new AbasEscuras{Dock=DockStyle.Fill};
 topoSec=new Panel{BackColor=UI.Barra,Dock=DockStyle.Top,Height=34};
 nomeSec=UI.TextoEm(topoSec,"",8,1,topoSec.Width-88,32,true);nomeSec.AutoEllipsis=true;nomeSec.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right;
 var voltar=UI.Btn(topoSec,"↩",topoSec.Width-64,3,28,28,()=>Reunir(true));voltar.Anchor=AnchorStyles.Top|AnchorStyles.Right;
 var fechar=UI.Btn(topoSec,"×",topoSec.Width-33,3,28,28,()=>Fechar(fixada));fechar.Anchor=voltar.Anchor;
 nomeSec.Click+=delegate{Marcar(true);};
 duas.Panel2.Controls.Add(secundaria);duas.Panel2.Controls.Add(topoSec);
 duas.Panel1.Controls.Add(abas);duas.Panel1.Controls.Add(barraAbas);
 abas.Enter+=delegate{Marcar(false);};secundaria.Enter+=delegate{Marcar(true);};
 }
 void Dividir(){
 if(telaCheia)RestaurarTela();
 if(fixada!=null){Reunir(true);return;}
 var sel=abas.SelectedTab;var p=sel==null?null:sel.Tag as Perfil;
 if(p==null||p.Tipo!="SSH")throw new Exception("Abra uma aba SSH e selecione Dividir. O terminal ficará à direita. Selecione outra sessão à esquerda.");
 double largura=duas.Width;duas.Panel2Collapsed=false;duas.SplitterDistance=(int)(largura/2);
 fixada=sel;abas.TabPages.Remove(sel);secundaria.TabPages.Add(sel);secundaria.SelectedTab=sel;
 nomeSec.Text=sel.Text;Marcar(false);
 if(abas.TabCount>1)abas.SelectedIndex=abas.TabCount-1;
 }
 void Reunir(bool selecionar){
 if(fixada==null)return;
 var t=fixada;fixada=null;focoSec=false;secundaria.TabPages.Remove(t);duas.Panel2Collapsed=true;abas.TabPages.Add(t);if(selecionar)abas.SelectedTab=t;
 PintarAbas();
 }


 void Gerenciar(){
 if(!Repositorio.ConfirmarAcesso())return;
 using(var f=new Form{Text="Yumoba • Credenciais",ClientSize=new Size(690,405),StartPosition=FormStartPosition.CenterParent,BackColor=UI.Fundo,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
 UI.TextoEm(f,"CREDENCIAIS   /   SSH e RDP",18,12,630,30,true).ForeColor=UI.Azul;
 var lista=UI.Por(f,new ListBox{BackColor=UI.Area,ForeColor=UI.Texto,HorizontalScrollbar=true,Font=UI.Fonte(14)},18,49,654,224);
 var perfis=dados.Where(p=>p.Tipo=="RDP"||p.Tipo=="SSH").OrderBy(p=>p.Nome).ToList();
 foreach(var p in perfis)lista.Items.Add((String.IsNullOrEmpty(p.Segredo)?"Sem senha":"Salva")+"    •    "+p.Tipo+"    "+p.Nome+"     "+p.Usuario+"    "+p.Host);
 if(perfis.Count>0)lista.SelectedIndex=0;
 UI.TextoEm(f,"As alterações valem na próxima conexão. A cópia de segurança anterior pode reter a senha protegida.",18,274,650,53);
 UI.Btn(f,"Editar autenticação",18,339,196,42,()=>{if(lista.SelectedIndex>=0)f.DialogResult=DialogResult.OK;},true);
 UI.Btn(f,"Esquecer senha",226,339,184,42,()=>{
 if(lista.SelectedIndex<0)return;var alvo=perfis[lista.SelectedIndex];if(String.IsNullOrEmpty(alvo.Segredo))return;
 if(MessageBox.Show(f,"Remover a senha salva de "+alvo.Nome+"?","Credenciais",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
 var limpo=alvo.Copia();limpo.Segredo=null;Salvar(dados.Select(q=>q==alvo?limpo:q).ToList());
 foreach(var t in abas.TabPages.Cast<TabPage>().Concat(secundaria.TabPages.Cast<TabPage>())){var snap=t.Tag as Perfil;if(snap!=null&&snap.Id==limpo.Id)snap.Segredo=null;}
 f.Close();
 });
 UI.Btn(f,"Fechar",548,339,124,42,()=>f.Close());
 if(f.ShowDialog(this)==DialogResult.OK)Editar(perfis[lista.SelectedIndex],false);
 }}
 void ExportarArquivo(){
 if(!Repositorio.ConfirmarAcesso())return;
 using(var dlg=new SaveFileDialog{Filter="Yumoba criptografado|*.ytx",FileName="Perfis.ytx",DefaultExt="ytx",Title="Exportar perfis sem senhas e chaves"}){
 if(dlg.ShowDialog(this)!=DialogResult.OK)return;
 var frase=Repositorio.Pedir("Senha do arquivo • guarde para importar",true);if(frase==null)return;
 var b=Repositorio.ExportarPerfis(dados,frase);
 using(var stream=new FileStream(dlg.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(b,0,b.Length);stream.Flush(true);}
 MessageBox.Show(this,"Perfis exportados sem senhas, chaves privadas ou aplicativos externos. Confira os campos livres antes de compartilhar.");
 }}
 void ImportarArquivo(){
 using(var dlg=new OpenFileDialog{Filter="Yumoba criptografado|*.ytx",Title="Importar de outro computador"}){
 if(dlg.ShowDialog(this)!=DialogResult.OK)return;
 if(new FileInfo(dlg.FileName).Length>67108864)throw new IOException("Arquivo grande demais.");
 var frase=Repositorio.Pedir("Senha do arquivo de transferência",false);if(frase==null)return;
 var novos=Repositorio.ImportarPerfis(File.ReadAllBytes(dlg.FileName),frase,dados);
 if(novos.Count==dados.Count){MessageBox.Show(this,"Nenhum perfil novo.");return;}
 if(MessageBox.Show(this,"Adicionar "+(novos.Count-dados.Count)+" perfis sem substituir os atuais? Confira endereços e túneis antes de conectar.","Importar",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)Salvar(novos);
 }}
 [StructLayout(LayoutKind.Sequential)]struct UltimaEntrada{public uint tamanho,tempo;}
 [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref UltimaEntrada dado);
 [DllImport("user32.dll")]static extern bool LockWorkStation();
 readonly System.Windows.Forms.Timer ocioso=new System.Windows.Forms.Timer{Interval=15000};
 ToolStripMenuItem trava;
 bool bloqueado;
 string Preferencia(string nome){return Path.Combine(dir,nome);}
 void Vigiar(){
 trava.Checked=File.Exists(Preferencia("bloqueio10.opt"));
 ocioso.Tick+=delegate{
 var entrada=new UltimaEntrada{tamanho=8};
 if(!GetLastInputInfo(ref entrada))return;
 if(unchecked((uint)Environment.TickCount-entrada.tempo)<600000){bloqueado=false;return;}
 if(!bloqueado){bloqueado=LockWorkStation();if(!bloqueado){ocioso.Stop();status.Text="O Windows recusou o bloqueio.";}}
 };
 ocioso.Enabled=trava.Checked;Disposed+=delegate{ocioso.Dispose();};
 }
 void AlternarBloqueio(){
 var arquivo=Preferencia("bloqueio10.opt");
 if(!trava.Checked){
 if(MessageBox.Show(this,"Bloquear toda a sessão do Windows após 10 minutos sem teclado ou mouse enquanto o Yumoba estiver aberto? A preferência fica salva.","Bloqueio automático",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
 Directory.CreateDirectory(dir);File.WriteAllText(arquivo,"10");
 }else File.Delete(arquivo);
 trava.Checked=File.Exists(arquivo);ocioso.Enabled=trava.Checked;
 }
 static bool RepoValido(string nome){
 return nome!=null&&Regex.IsMatch(nome,@"\A[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9][a-zA-Z0-9._-]{0,99}\z");
 }
 void DefinirAtualizacao(){
 using(var f=new Form{Text="Yumoba • Atualizações",ClientSize=new Size(510,214),BackColor=UI.Fundo,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false}){
 string path=Preferencia("releases.txt");
 UI.TextoEm(f,"GitHub público   /   proprietário/repositório",15,12,472,25,true);
 var nome=UI.CampoEm(f,"GitHub",15,47,475,File.Exists(path)?File.ReadAllText(path):"");
 UI.TextoEm(f,"Confira o proprietário antes de ativar. O Yumoba consultará novas versões ao abrir. Deixe vazio para desativar.",15,82,473,56);
 UI.Btn(f,"Salvar",315,149,173,40,()=>{
 var n=nome.Text.Trim();if(n.Length==0){File.Delete(path);f.Close();return;}
 if(!RepoValido(n))throw new ArgumentException("Use proprietário/repositório, sem URL nem token.");
 Directory.CreateDirectory(dir);File.WriteAllText(path,n);f.Close();ConsultarVersao(true);
 },true);
 f.ShowDialog(this);
 }}
 async void ConsultarVersao(bool manual){
 try{
 var path=Preferencia("releases.txt");if(!File.Exists(path))return;
 var repo=File.ReadAllText(path).Trim();if(!RepoValido(repo))return;
 var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create("https://api.github.com/repos/"+repo+"/releases/latest");
 req.UserAgent="Yumoba";req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;req.ReadWriteTimeout=10000;
 string json;
 using(var timer=new System.Threading.Timer(_=>req.Abort(),null,15000,System.Threading.Timeout.Infinite))
 using(var resp=await req.GetResponseAsync())
 using(var reader=new StreamReader(resp.GetResponseStream())){
 var buffer=new char[131072];int tam=await reader.ReadBlockAsync(buffer,0,buffer.Length);json=new string(buffer,0,tam);
 }
 if(IsDisposed||!File.Exists(path)||File.ReadAllText(path).Trim()!=repo)return;
 var m=Regex.Match(json,"\"tag_name\"\\s*:\\s*\"v?([0-9]+\\.[0-9]+\\.[0-9]+)\"");
 Version nova;var atual=typeof(Painel).Assembly.GetName().Version;
 if(!m.Success||!Version.TryParse(m.Groups[1].Value,out nova))throw new InvalidDataException();
 if(nova.Major==atual.Major&&nova>atual){
 if(MessageBox.Show(this,"Versão "+nova+" encontrada em "+repo+". Abrir a página para revisar e baixar?","Atualizações",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
 Process.Start(new ProcessStartInfo("https://github.com/"+repo+"/releases/latest"){UseShellExecute=true});
 }else if(manual)MessageBox.Show(this,"Nenhuma atualização encontrada para esta linha.");
 }catch(Exception){if(!IsDisposed)status.Text="  Não foi possível verificar as versões no GitHub.";}
 }

 void Transferencia(){
 var tab=Visivel();var p=Contexto();
 if(p==null)throw new InvalidOperationException("Selecione uma conexão RDP ou abra um terminal SSH.");
 if(p.Tipo=="SSH"){
 var term=tab.Controls.OfType<Shell>().FirstOrDefault();
 if(term==null)throw new InvalidOperationException("Abra a conexão SSH para usar a área de transferência.");
 term.Focus();term.ContextMenuStrip.Show(term,new Point(12,12));return;
 }
 if(p.Tipo!="RDP")throw new InvalidOperationException("Disponível em sessões SSH e RDP.");
 var salvo=dados.FirstOrDefault(x=>x.Id==p.Id&&x.Tipo=="RDP");
 bool ativo=tab!=inicio&&tab.Tag==p;
 if(!ativo&&salvo==null)throw new InvalidOperationException("Selecione uma sessão RDP.");
 bool ligado=p.CopiarRdp;
 string pergunta=(ligado?"Desativar":"Ativar")+" copiar e colar nos dois sentidos para "+p.Nome+"?";
 if(!ligado)pergunta+="\nO computador remoto poderá ler a área de transferência local. Use apenas com hosts confiáveis.";
 if(salvo!=null)pergunta+="\nA preferência será salva neste perfil.";
 if(ativo)pergunta+="\nPara aplicar agora, a sessão será desconectada e reaberta. Salve seu trabalho primeiro.";
 if(MessageBox.Show(this,pergunta,"Área de transferência RDP",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
 var novo=p.Copia();novo.CopiarRdp=!ligado;
 if(salvo!=null){
 var alterado=salvo.Copia();alterado.CopiarRdp=novo.CopiarRdp;
 Salvar(dados.Select(x=>x==salvo?alterado:x).ToList());
 }
 if(ativo){Fechar(tab);Iniciar(novo,false);}
 else status.Text=novo.CopiarRdp?"  Copiar e colar ativado na próxima conexão RDP.":"  Compartilhamento RDP desativado.";
 }

 void Menus(){
 menu=new MenuStrip{BackColor=UI.Area,ForeColor=UI.Texto,Renderer=new Escuro(),Dock=DockStyle.Top,Font=UI.Fonte(),AutoSize=false,Height=27};
 MainMenuStrip=menu;
 var s=GrupoMenu("&Sessões");
 Comando(s,"Importar sessões do MobaXterm…",ImportarManual);
 Comando(s,"Exportar perfis criptografados…",ExportarArquivo);
 Comando(s,"Importar perfis criptografados…",ImportarArquivo);
 Comando(s,"Nova sessão…",()=>Editar(null,false),Keys.Control|Keys.N);
 Comando(s,"Conectar",Abrir);Comando(s,"Editar…",()=>EditarSelecionada(false),Keys.Control|Keys.E);
 Comando(s,"Duplicar perfil…",()=>EditarSelecionada(true));Comando(s,"Excluir perfil…",Apagar);
 Comando(s,"Fechar aba",()=>Fechar(Visivel()),Keys.Control|Keys.W);Comando(s,"Sair",Close);
 s=GrupoMenu("&Exibir");
 Comando(s,"Início",()=>abas.SelectedTab=inicio);
 Comando(s,"Barra lateral",()=>divisao.Panel1Collapsed=!divisao.Panel1Collapsed,Keys.Control|Keys.B);
 Comando(s,"Localizar sessão",MostrarBarra,Keys.Control|Keys.F);
 Comando(s,"Dividir ou reunir SSH",Dividir,Keys.Control|Keys.Shift|Keys.D);Comando(s,"Tela cheia",Ampliar,Keys.F11);
 s=GrupoMenu("&Ferramentas");Comando(s,"Gerenciar credenciais…",Gerenciar);
 trava=Comando(s,"Bloquear Windows após 10 min sem atividade",AlternarBloqueio);
 Comando(s,"Verificar atualizações ao abrir…",DefinirAtualizacao);Comando(s,"Senha mestra…",()=>Repositorio.Configurar(db,dados));Comando(s,"Abrir SFTP",AbrirSftp);Comando(s,"Diagnóstico SSH",Diagnostico);
 foreach(var nome in new[]{"Local","Remoto","SOCKS5"}){var t=nome;Comando(s,"Túnel "+nome+"…",()=>Editar(null,false,t));}
 s=GrupoMenu("&Terminal");Comando(s,"Copiar e colar • SSH e RDP…",Transferencia);Comando(s,"Nova sessão SSH…",()=>Editar(null,false,"SSH"));Comando(s,"Nova área de trabalho…",()=>Editar(null,false,"RDP"));
 Comando(s,"Duplicar conexão",Abrir);
 s=GrupoMenu("A&bas");Comando(s,"Próxima aba",()=>Mudar(1));Comando(s,"Aba anterior",()=>Mudar(-1));Comando(s,"Fechar aba",()=>Fechar(Visivel()));
 s=GrupoMenu("A&juda");Comando(s,"Sobre e atalhos",Ajuda,Keys.F1);
 faixa=new Panel{BackColor=UI.Barra,Dock=DockStyle.Top,Height=64,AutoScroll=true};
 int x=3;
 Action<string,Action> f=(nome,acao)=>{int w=nome=="Diagnóstico"?80:nome=="Tela cheia"?72:65;UI.Ferramenta(faixa,nome,x,1,w,60,acao);x+=w;};
 f("Sessão",()=>Editar(null,false));f("Conectar",Abrir);f("Editar",()=>EditarSelecionada(false));f("Duplicar",()=>EditarSelecionada(true));
 x+=9;f("Sessões",MostrarBarra);
 f("Copiar",Transferencia);f("Cofre",Gerenciar);f("Túneis",FiltroTuneis);f("SFTP",AbrirSftp);f("Dividir",Dividir);f("Tela cheia",Ampliar);f("Diagnóstico",Diagnostico);
 x+=9;f("Início",()=>abas.SelectedTab=inicio);f("Fechar",()=>Fechar(Visivel()));f("Ajuda",Ajuda);
 }
 void Mudar(int delta){abas.SelectedIndex=(abas.SelectedIndex+abas.TabCount+delta)%abas.TabCount;}
 void PintarAbas(){
 if(barraAbas==null||barraAbas.IsDisposed||abas.SelectedTab==null)return;
 barraAbas.Invalidate();Estado();
 }
 int Visiveis(){return Math.Max(1,(barraAbas.Width-180)/168);}
 void DesenharAbas(object sender,PaintEventArgs e){
 var g=e.Graphics;int max=Visiveis();int idx=abas.SelectedIndex;
 if(idx>0){if(idx<primeiro)primeiro=idx;if(idx>=primeiro+max)primeiro=idx-max+1;}
 primeiro=Math.Max(1,Math.Min(primeiro,Math.Max(1,abas.TabCount-max)));
 for(int j=-1;j<max;j++){
 int i=j<0?0:primeiro+j;if(i>=abas.TabCount)break;
 var t=abas.TabPages[i];var p=t.Tag as Perfil;
 int x=j<0?0:99+j*168,w=j<0?98:167;
 using(var b=new SolidBrush(i==idx?UI.Fundo:UI.Barra))g.FillRectangle(b,x,1,w,33);
 if(i==idx)using(var b=new SolidBrush(UI.Azul))g.FillRectangle(b,x,0,w,2);
 var ic=imagens.Images[p==null?"Início":p.Tipo];if(ic!=null)g.DrawImage(ic,x+8,9,17,17);
 TextRenderer.DrawText(g,p==null?"Início":p.Nome,Font,new Rectangle(x+30,2,w-52,30),i==idx?UI.Texto:UI.Fraco,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
 if(j>=0)TextRenderer.DrawText(g,"×",Font,new Rectangle(x+w-23,0,22,33),UI.Fraco,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
 }
 }
 void AbasMouse(object sender,MouseEventArgs e){
 Marcar(false);if(e.X<99){abas.SelectedTab=inicio;return;}
 int j=(e.X-99)/168;int i=primeiro+j;if(j>=Visiveis()||i>=abas.TabCount)return;
 var t=abas.TabPages[i];
 if(e.Button==MouseButtons.Middle||(e.Button==MouseButtons.Left&&(e.X-99)%168>=142)){Fechar(t);PintarAbas();return;}
 abas.SelectedTab=t;
 if(e.Button==MouseButtons.Right){
 ObterMenuAba(t).Show(Cursor.Position);
 }
 }

 string modo="Sessões";
 Label tituloLateral;
 readonly Dictionary<string,Button> filtros=new Dictionary<string,Button>();
 readonly ToolTip dicas=new ToolTip();
 bool Compativel(Perfil p){
 switch(modo){
 case "Túneis":return p.Local||p.Tipo=="Local"||p.Tipo=="Remoto"||p.Tipo=="SOCKS5"||!String.IsNullOrEmpty(p.Via);
 case "Recentes":return recentes.Contains(p.Id);
 case "SSH":case "RDP":return p.Tipo==modo;
 default:return true;
 }
 }
 void Modo(string tipo){
 modo=tipo;
 foreach(var kv in filtros){kv.Value.BackColor=kv.Key==modo?UI.Ativo:UI.Fundo;}
 tituloLateral.Text=modo;
 if(pesquisa.Text.Length>0)pesquisa.Clear();else Mostrar();
 }
 void NovaNaBarra(){
 if(modo=="Túneis")FiltroTuneis();
 else Editar(null,false,modo=="RDP"?"RDP":"SSH");
 }
 void Trilho(){
 var rail=new Panel{Dock=DockStyle.Left,Width=37,BackColor=UI.Fundo};
 int y=2;
 foreach(var key in new[]{"Sessões","SSH","RDP","Túneis","Recentes"}){
 var k=key;
 var bot=UI.Btn(rail,"",1,y,35,42,()=>Modo(k));
 bot.Image=UI.Icone(k,23);bot.BackColor=k==modo?UI.Ativo:UI.Fundo;
 bot.AccessibleName=k;bot.Name="Filtro"+k;
 bot.Disposed+=delegate{bot.Image.Dispose();};dicas.SetToolTip(bot,k);filtros.Add(k,bot);y+=44;
 }
 lateral.Controls.Add(rail);
 }


 void Lateral(){
 lateral=divisao.Panel1;lateral.BackColor=UI.Area;
 var topo=new Panel{Height=81,Dock=DockStyle.Top,BackColor=UI.Area};
 var rodape=new Panel{Height=32,Dock=DockStyle.Bottom,BackColor=UI.Barra};
 tituloLateral=UI.TextoEm(topo,"Sessões",12,3,115,31,true);tituloLateral.Font=UI.Fonte(15,true);
 var ad=UI.Btn(topo,"+",topo.Width-74,4,30,28,NovaNaBarra);ad.Anchor=AnchorStyles.Right|AnchorStyles.Top;
 var ocultar=UI.Btn(topo,"‹",topo.Width-39,4,30,28,()=>divisao.Panel1Collapsed=true);ocultar.Anchor=ad.Anchor;
 dicas.SetToolTip(ad,"Criar sessão");dicas.SetToolTip(ocultar,"Ocultar painel  •  Ctrl+B");
 var lupa=UI.TextoEm(topo,"",9,42,22,25);lupa.Image=UI.Icone("Localizar",18);lupa.Click+=delegate{pesquisa.Focus();};
 pesquisa=UI.CampoEm(topo,"Filtrar sessões",34,41,topo.Width-71);
 var limpar=UI.Btn(topo,"×",topo.Width-34,41,26,29,()=>{pesquisa.Clear();pesquisa.Focus();});
 limpar.Anchor=AnchorStyles.Top|AnchorStyles.Right;dicas.SetToolTip(limpar,"Limpar filtro");dicas.SetToolTip(pesquisa,"Filtrar por nome, pasta, servidor ou usuário");
 pesquisa.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
 pesquisa.TextChanged+=delegate{Mostrar();};
 pesquisa.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;if(Atual()!=null)UI.Tentar(()=>AbrirPerfil(Atual()));}else if(e.KeyCode==Keys.Escape)pesquisa.Clear();};
 contagem=UI.TextoEm(rodape,"",10,2,180,27);
 arvore.Dock=DockStyle.Fill;arvore.Font=UI.Fonte();arvore.BackColor=UI.Area;arvore.ForeColor=UI.Texto;arvore.ImageList=imagens;arvore.BorderStyle=BorderStyle.None;
 arvore.HideSelection=false;arvore.ShowLines=false;arvore.ShowNodeToolTips=true;arvore.ItemHeight=26;arvore.Indent=16;arvore.FullRowSelect=true;
 arvore.NodeMouseClick+=delegate(object s,TreeNodeMouseClickEventArgs e){Marcar(false);arvore.SelectedNode=e.Node;if(e.Node.Tag is Perfil)abas.SelectedTab=inicio;Estado();};
 arvore.AfterSelect+=delegate{if(!atualizando)Estado();};
 arvore.NodeMouseDoubleClick+=delegate(object s,TreeNodeMouseClickEventArgs e){if(e.Node.Tag is Perfil)UI.Tentar(()=>AbrirPerfil(e.Node.Tag as Perfil));else if(e.Node.Name=="vazio"&&pesquisa.Text=="")UI.Tentar(NovaNaBarra);};
 arvore.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter&&Atual()!=null){e.SuppressKeyPress=true;UI.Tentar(()=>AbrirPerfil(Atual()));}if(e.KeyCode==Keys.Delete)UI.Tentar(Apagar);};
 var pop=MenuPersistente();
 Comando(pop.Items,"Nova sessão…",()=>Editar(null,false));Comando(pop.Items,"Conectar",Abrir);
 Comando(pop.Items,"Editar…",()=>EditarSelecionada(false));Comando(pop.Items,"Duplicar…",()=>EditarSelecionada(true));Comando(pop.Items,"Excluir…",Apagar);
 arvore.ContextMenuStrip=pop;
 lateral.Controls.Add(arvore);lateral.Controls.Add(topo);lateral.Controls.Add(rodape);Trilho();
 }
 void Construir(){
 Icon=Icon.ExtractAssociatedIcon(typeof(Painel).Assembly.Location);
 Text="Yumoba v5.8";Font=new Font("Segoe UI",9.75f,GraphicsUnit.Point);AutoScaleMode=AutoScaleMode.None;ForeColor=UI.Texto;BackColor=UI.Fundo;StartPosition=FormStartPosition.CenterScreen;
 MinimumSize=new Size(795,480);var work=Screen.FromPoint(Cursor.Position).WorkingArea;ClientSize=new Size(Math.Min(1230,work.Width-60),Math.Min(765,work.Height-90));
 imagens.ImageSize=new Size(18,18);imagens.ColorDepth=ColorDepth.Depth32Bit;
 foreach(var k in UI.tipos.Concat(new[]{"Pasta","Início","Nova"}))imagens.Images.Add(k,UI.Icone(k,18));
 var inf=new Panel{Dock=DockStyle.Bottom,Height=26,BackColor=UI.Barra};
 status=UI.TextoEm(inf,"",0,1,inf.Width,24);status.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;status.ForeColor=UI.Fraco;status.AutoEllipsis=true;
 divisao=new SplitContainer{Dock=DockStyle.Fill,BackColor=UI.Linha,SplitterWidth=4,FixedPanel=FixedPanel.Panel1,Size=ClientSize,Panel1MinSize=222,Panel2MinSize=365,SplitterDistance=269};
 corpo=divisao.Panel2;corpo.BackColor=UI.Fundo;
 Lateral();Menus();
 abas.Dock=DockStyle.Fill;abas.TabPages.Add(inicio);
 barraAbas=new Panel{BackColor=UI.Campo,Dock=DockStyle.Top,Height=34};
 barraAbas.Paint+=DesenharAbas;barraAbas.MouseDown+=AbasMouse;barraAbas.SizeChanged+=delegate{barraAbas.Invalidate();};
 int i=0;foreach(var rot in new[]{"＋","‹","›"}){
 int k=i;var b=UI.Btn(barraAbas,rot,barraAbas.Width-78+i*26,3,25,27,delegate{if(k==0)Editar(null,false);else Mudar(k==1?-1:1);});
 b.Anchor=AnchorStyles.Top|AnchorStyles.Right;i++;}
 abas.SelectedIndexChanged+=delegate{Marcar(false);};abas.ControlRemoved+=delegate{PintarAbas();};
 SegundaArea();
 Controls.Add(divisao);Controls.Add(inf);Controls.Add(faixa);Controls.Add(menu);faixa.Resize+=delegate{faixa.Height=faixa.Width<890?81:64;};
 Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);PrepararTela();PaginaInicial();
 FormClosing+=delegate(object sender,FormClosingEventArgs e){
 if((fixada!=null||abas.TabCount>1)&&MessageBox.Show("Encerrar todas as sessões abertas?","Yumoba",MessageBoxButtons.YesNo)!=DialogResult.Yes){e.Cancel=true;return;}
 if(telaCheia)RestaurarTela();Reunir(false);while(abas.TabCount>1)Fechar(abas.TabPages[1]);};
 if(File.Exists(db))dados=Ler();
 if(File.Exists(favoritos))recentes=File.ReadLines(favoritos).Take(9).ToList();
 Mostrar();
 }
 public Painel(){Disposed+=delegate{menusDinamicos.Dispose();};Construir();}


 void Fechar(TabPage tab){
 if(tab==null||tab==inicio)return;if(telaCheia&&abaCheia==tab)RestaurarTela();if(tab==fixada)Reunir(false);
 if(menuAba!=null&&menuAba.Tag==tab)menuAba.Tag=null;
 var r=tab.Controls.OfType<DesktopRdp>().FirstOrDefault();
 if(r!=null){try{dynamic c=r.Cliente();if(c.Connected!=0)c.Disconnect();}catch{}}
 abas.TabPages.Remove(tab);tab.Dispose();
 }
 TabPage Nova(Perfil p){
 var t=new TabPage(p.Tipo+" · "+p.Nome.Replace("&","&&")){Padding=new Padding(0),BackColor=Color.Black};
 var snap=p.Copia();if(snap.Temporaria){snap.Segredo=null;snap.Temporaria=false;}t.Tag=snap;
 abas.TabPages.Add(t);abas.SelectedTab=t;return t;
 }
 void Rede(TabPage t,Perfil p){
 p.Conferir();
 if(!String.IsNullOrEmpty(p.Via)){
 var via=dados.FirstOrDefault(q=>q.Id==p.Via&&q.Tipo=="SSH");
 if(via==null||!String.IsNullOrEmpty(via.Via))throw new Exception("Edite o perfil e confira o gateway SSH.");
 via=via.Copia();via.Validar();if(String.IsNullOrEmpty(via.Usuario))via.Usuario=Environment.UserName;
 p.Ponte=Shell.Ponte(t,via,p.Host,int.Parse(p.Porta),0,dir);
 t.Text+="  ↗ "+via.Nome;
 }
 foreach(var regra in p.ListaRegras()){
 Shell.Ponte(t,p,regra.Alvo,int.Parse(regra.Porta),int.Parse(regra.Escuta),dir);t.Text+="  •  :"+regra.Escuta;
 }
 }
 void Iniciar(Perfil p,bool debug){ if(telaCheia)RestaurarTela();p=p.Copia();
 var cmd=(p.Tipo=="SSH"||p.Tipo=="RDP")?null:p.Comando();
 if(cmd==null)p.Validar();
 Historico(p);
 if(p.Tipo=="Externo"){Process.Start(cmd);return;}
 if(p.Tipo=="RDP"){
 var tab=Nova(p);
 try{Rede(tab,p);var r=new DesktopRdp{Dock=DockStyle.Fill};tab.Controls.Add(r);r.CreateControl();r.Preparar(p);r.Cliente().Connect();}catch{Fechar(tab);throw;}return;
 }
 if(p.Tipo!="SSH"){Process.Start(cmd);return;}
 if(string.IsNullOrEmpty(p.Usuario))p.Usuario=Environment.UserName;
 var t=Nova(p);try{Rede(t,p);var term=new Shell();t.Controls.Add(term);term.Abrir(p,dir,debug);}catch{Fechar(t);throw;}
 }
 internal static Perfil SelecionarContexto(bool naLista,Perfil selecionado,Perfil ativo){
 return naLista?selecionado:ativo;
 }
 Perfil Contexto(){
 var aba=Visivel();
 return SelecionarContexto(aba==inicio,Atual(),aba==null?null:aba.Tag as Perfil);
 }
 internal static Perfil DestinoSftp(Perfil p){
 if(p==null||p.Tipo!="SSH")throw new InvalidOperationException("Selecione um perfil ou aba SSH.");
 if(!String.IsNullOrWhiteSpace(p.Via)||p.Ponte!=0)
 throw new InvalidOperationException("Esta sessão usa um gateway. O SFTP externo não consegue reutilizar essa rota. Nenhuma conexão direta foi iniciada.");
 return new Perfil{Nome=p.Nome,Tipo="SFTP",Host=p.Host,Porta=p.Porta,Usuario=p.Usuario,Arquivo=p.Arquivo};
 }
 void AbrirSftp(){
 var arquivo=DestinoSftp(Contexto());
 arquivo.Validar();
 var alvo=(String.IsNullOrEmpty(arquivo.Usuario)?"":arquivo.Usuario+"@")+arquivo.Host+" • porta "+arquivo.Porta;
 if(MessageBox.Show(this,"Abrir uma nova conexão SFTP externa para "+alvo+"?"+Environment.NewLine+"O OpenSSH pode solicitar autenticação própria. A senha salva não será enviada ao processo externo.","Yumoba v5 • SFTP",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
 Iniciar(arquivo,false);
 }
 void Abrir(){
 var p=Contexto();if(p==null){Editar(null,false);return;}
 if(p.Tipo=="Externo"&&MessageBox.Show("Abra apenas arquivos confiáveis. Abrir "+p.Arquivo+"?","Perfil externo",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
 Iniciar(p,false);
 }
 internal static bool MigrarV5(string raiz,string destino){
 string alvo=Path.Combine(destino,"perfis.xml");
 if(File.Exists(alvo)||File.Exists(alvo+".bak"))return false;
 var lista=new List<Perfil>();
 var chaves=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 foreach(var pasta in new[]{Path.Combine(raiz,"Yumoba","v6-testes"),Path.Combine(raiz,"ConexoesLivres")}){
 var origem=Path.Combine(pasta,"perfis.xml");
 if(!File.Exists(origem))continue;
 var perfis=pasta.EndsWith("v6-testes")?Repositorio.Inicializar(origem,()=>Repositorio.Pedir("Importar da v6 • senha mestra",false),false):Repositorio.Legado(origem);
 lista=lista.Count==0?perfis:Importacao.Mesclar(lista,perfis);
 foreach(var f in Directory.GetFiles(pasta,"*.hostkey")){
 string nome=Path.GetFileName(f);
 if(!Regex.IsMatch(nome,@"\A[A-F0-9]{64}\.hostkey\z"))continue;
 string valor=File.ReadAllText(f);
 if(chaves.ContainsKey(nome)&&chaves[nome]!=valor)throw new InvalidDataException("Conflito de chaves SSH entre as bases. Confira a identidade do servidor.");
 chaves[nome]=valor;
 }
 }
 if(lista.Count==0)return false;
 Directory.CreateDirectory(destino);
 foreach(var item in chaves){
 string f=Path.Combine(destino,item.Key);
 if(File.Exists(f)){if(File.ReadAllText(f)!=item.Value)throw new InvalidDataException("Chave SSH diferente na pasta da v5.");}
 else File.WriteAllText(f,item.Value);
 }
 if(File.Exists(alvo))throw new IOException("A base foi alterada durante a migração.");Repositorio.Gravar(alvo,lista);return true;
 }
 [STAThread] static void Main(string[] args){
 Application.EnableVisualStyles();
 using(var m=new System.Threading.Mutex(false,@"Local\YumobaV5")){
 bool livre=true;try{livre=m.WaitOne(0);}catch(System.Threading.AbandonedMutexException){}if(!livre){MessageBox.Show("Yumoba v5.8 já está aberto.");return;}
 try{if(!MigrarV5(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),dir))Repositorio.Inicializar(db,()=>Repositorio.Pedir("Desbloquear Yumoba v5",false),true);using(var w=new Painel()){w.Shown+=delegate{w.Vigiar();w.VerificarLote();w.ConsultarVersao(false);};Application.Run(w);}}catch(OperationCanceledException){}catch(CryptographicException){MessageBox.Show("Não foi possível abrir o cofre. Confira a senha mestra, a conta Windows e a integridade dos arquivos.");}catch(Exception e){MessageBox.Show(e.Message);}finally{Repositorio.Limpar();m.ReleaseMutex();}
 }
 }
}





public class Regra {
 public string Escuta,Alvo,Porta;
 public Regra(){}
 public Regra(string a,string b,string c){Escuta=a;Alvo=b;Porta=c;}
}
static class UI {
 public static Color Fundo=Color.FromArgb(22,29,39),Barra=Color.FromArgb(36,48,64),Area=Color.FromArgb(28,39,54),Campo=Color.FromArgb(24,26,30),Linha=Color.FromArgb(66,70,76),Texto=Color.FromArgb(238,240,243),Fraco=Color.FromArgb(172,181,193),Azul=Color.FromArgb(78,218,198),Verde=Color.FromArgb(122,216,153),Ouro=Color.FromArgb(249,191,94),Ativo=Color.FromArgb(25,90,95);
 public static Font Fonte(float size=13,bool bold=false){return new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 public static void Tentar(Action a){try{a();}catch(Exception e){MessageBox.Show(e.Message,"Yumoba v5",MessageBoxButtons.OK,MessageBoxIcon.Information);}}
 public static T Por<T>(Control p,T c,int x,int y,int w,int h) where T:Control{
 c.SetBounds(x,y,w,h);p.Controls.Add(c);return c;}
 public static Label TextoEm(Control p,string s,int x,int y,int w,int h,bool bold=false){
 return Por(p,new Label{Text=s,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,BackColor=Color.Transparent,ForeColor=Texto,Font=Fonte(13,bold)},x,y,w,h);}
 public static Button Btn(Control p,string s,int x,int y,int w,int h,Action a,bool destaque=false){
 var b=Por(p,new Button{Text=s,ForeColor=Texto,BackColor=destaque?Color.FromArgb(10,109,105):Color.FromArgb(42,60,79),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,Font=Fonte(13,destaque),UseVisualStyleBackColor=false},x,y,w,h);
 b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Ativo;b.Click+=delegate{Tentar(a);};return b;}
 public static TextBox CampoEm(Control p,string id,int x,int y,int w,string val=""){
 var box=Por(p,new TextBox{BorderStyle=BorderStyle.FixedSingle,BackColor=Campo,ForeColor=Texto,Font=Fonte(16),Text=val??"",Name=id,AccessibleName=id},x,y,w,29);return box;}
 public static CheckBox Check(Control p,string s,int x,int y,int w,bool value){
 return Por(p,new CheckBox{ForeColor=Texto,Text=s,Checked=value,FlatStyle=FlatStyle.Standard,BackColor=Color.Transparent},x,y,w,25);}
 public static readonly string[] tipos={"SSH","RDP","SFTP","Local","Remoto","SOCKS5","Externo"};

 public static bool Desenhar(Graphics g,string id,float tam){
 g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;g.ScaleTransform(tam/32,tam/32);
 using(var borda=new Pen(Color.FromArgb(211,224,236),1.4f))
 using(var preto=new SolidBrush(Color.FromArgb(15,24,33)))
 using(var claro=new SolidBrush(Color.FromArgb(171,196,216)))
 using(var verde=new SolidBrush(Verde))
 using(var azul=new SolidBrush(Azul))
 using(var amarelo=new SolidBrush(Ouro))
 using(var laranja=new SolidBrush(Color.FromArgb(200,128,43))){
 if(id=="Pasta"||id=="SFTP"||id=="Sessões"){
 g.FillRectangle(laranja,2,6,12,7);g.FillRectangle(laranja,2,9,27,17);g.FillRectangle(claro,4,11,23,8);
 g.FillPolygon(amarelo,new[]{new Point(2,13),new Point(31,13),new Point(28,27),new Point(2,27)});
 if(id=="SFTP"){using(var p=new Pen(UI.Fundo,2)){g.DrawLine(p,10,18,22,18);g.DrawLines(p,new[]{new Point(19,15),new Point(22,18),new Point(19,21)});g.DrawLine(p,9,23,20,23);g.DrawLine(p,9,23,12,20);}}
 return true;}
 if(id=="SSH"||id=="RDP"||id=="Sessão"){
 g.FillRectangle(claro,2,4,28,20);g.FillRectangle(preto,4,6,24,16);
 g.FillRectangle(claro,13,24,6,3);g.FillRectangle(claro,9,27,14,2);
 if(id=="SSH"){
 using(var p=new Pen(Verde,2.2f)){g.DrawLines(p,new[]{new Point(8,10),new Point(12,14),new Point(8,18)});g.DrawLine(p,15,18,22,18);}}
 else{
 g.FillRectangle(azul,4,6,24,16);
 if(id=="RDP"){g.FillRectangle(Brushes.White,15,10,4,4);g.FillRectangle(Brushes.White,20,10,4,4);g.FillRectangle(Brushes.White,15,15,4,4);g.FillRectangle(Brushes.White,20,15,4,4);}
 else{g.FillEllipse(preto,15,12,18,18);g.FillEllipse(verde,16,13,16,16);using(var p=new Pen(UI.Fundo,2.3f)){g.DrawLine(p,24,16,24,26);g.DrawLine(p,19,21,29,21);}}
 }
 return true;}
 if(id=="Túneis"){
 g.FillRectangle(claro,2,5,28,22);g.FillRectangle(preto,5,8,22,16);
 using(var p=new Pen(Azul,2.5f)){g.DrawLine(p,1,13,24,13);g.DrawLines(p,new[]{new Point(20,9),new Point(24,13),new Point(20,17)});}
 using(var p=new Pen(Verde,2.5f)){g.DrawLine(p,8,20,31,20);g.DrawLines(p,new[]{new Point(12,16),new Point(8,20),new Point(12,24)});}
 return true;}
 if(id=="Dividir"){g.FillRectangle(claro,2,4,28,24);g.FillRectangle(preto,4,6,11,20);g.FillRectangle(azul,17,6,11,9);g.FillRectangle(verde,17,17,11,9);return true;}
 if(id=="Conectar"){g.FillPolygon(verde,new[]{new Point(8,3),new Point(28,16),new Point(8,29)});return true;}
 if(id=="Início"){g.FillRectangle(claro,7,14,18,14);g.FillRectangle(preto,14,19,5,9);g.FillPolygon(azul,new[]{new Point(1,15),new Point(16,2),new Point(31,15)});return true;}
 }
 g.ResetTransform();return false;
 }


 public static Image Icone(string id,int tam){
 string gl;Color cor=Azul;
 switch(id){
 case "SSH":gl="\uE756";cor=Verde;break;
 case "Recentes":gl="\uE823";cor=Color.LightSteelBlue;break;
 case "RDP":gl="\uE7F4";break;
 case "SFTP":case "Pasta":gl="\uE8B7";cor=Ouro;break;
 case "Local":gl="\uE896";cor=Verde;break;
 case "Remoto":gl="\uE898";cor=Color.Coral;break;
 case "SOCKS5":case "Túneis":gl="\uE774";cor=Color.Plum;break;
 case "Externo":gl="\uE8A7";break;
 case "Nova":case "Sessão":gl="\uE710";cor=Verde;break;
 case "Conectar":gl="\uE768";cor=Verde;break;
 case "Editar":gl="\uE70F";cor=Ouro;break;
 case "Duplicar":gl="\uE8C8";cor=Color.Plum;break;
 case "Sessões":gl="\uE8F1";break;
 case "Cofre":gl="\uE72E";cor=Color.Gold;break;
 case "Copiar":gl="\uE8C8";cor=Color.Turquoise;break;
 case "Tela cheia":gl="\uE740";cor=Color.LightSteelBlue;break;
 case "Início":gl="\uE80F";cor=Color.LightSkyBlue;break;
 case "Localizar":gl="\uE721";cor=Ouro;break;
 case "Fechar":gl="\uE8BB";cor=Color.Salmon;break;
 case "Ajuda":gl="\uE897";cor=Color.LightSkyBlue;break;
 case "Diagnóstico":gl="\uE9D9";cor=Color.LightSalmon;break;
 default:gl="\uE713";break;}
 var img=new Bitmap(tam,tam);
 using(var g=Graphics.FromImage(img))using(var f=new Font("Segoe MDL2 Assets",tam*.81f,GraphicsUnit.Pixel))using(var b=new SolidBrush(cor))using(var sf=new StringFormat{LineAlignment=StringAlignment.Center,Alignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoClip|StringFormatFlags.NoWrap}){
 if(Desenhar(g,id,tam))return img;
 g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;g.DrawString(gl,f,b,new RectangleF(0,0,tam,tam),sf);
 if(id=="SSH"){using(var pen=new Pen(cor,Math.Max(1,tam/17f))){g.DrawLines(pen,new[]{new PointF(tam*.26f,tam*.36f),new PointF(tam*.39f,tam*.49f),new PointF(tam*.26f,tam*.61f)});g.DrawLine(pen,tam*.46f,tam*.63f,tam*.68f,tam*.63f);}}
 }return img;
 }
 public static Button Ferramenta(Control p,string nome,int x,int y,int w,int h,Action a){
 var b=Btn(p,nome,x,y,w,h,a);b.BackColor=Barra;b.Image=Icone(nome,30);b.TextImageRelation=TextImageRelation.ImageAboveText;b.Font=Fonte(12);b.Margin=Padding.Empty;
 b.Disposed+=delegate{b.Image.Dispose();};return b;}
 public static void Limpar(Control p){while(p.Controls.Count>0)p.Controls[0].Dispose();}
 public static void Marca(Graphics g,int x,int y,float escala){
 var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(escala,escala);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
 using(var a=new SolidBrush(Azul))using(var b=new SolidBrush(Verde)){
 g.FillPolygon(a,new[]{new Point(2,3),new Point(15,3),new Point(32,23),new Point(24,33)});
 g.FillPolygon(b,new[]{new Point(46,3),new Point(60,3),new Point(37,33),new Point(37,54),new Point(24,54),new Point(24,31)});
 g.FillRectangle(a,43,48,16,6);}
 g.Restore(st);}
}
class Escuro:ToolStripProfessionalRenderer {
 public Escuro(){RoundedEdges=false;}
 protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(UI.Area);}
 protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
 using(var b=new SolidBrush(e.Item.Selected||e.Item.Pressed?UI.Ativo:UI.Area))e.Graphics.FillRectangle(b,new Rectangle(Point.Empty,e.Item.Size));}
 protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=UI.Texto;base.OnRenderItemText(e);}
 protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
 protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){}
}
class AbasEscuras:TabControl {
 public AbasEscuras(){Appearance=TabAppearance.FlatButtons;SizeMode=TabSizeMode.Fixed;ItemSize=new Size(1,1);TabStop=false;}
 public override Rectangle DisplayRectangle{get{return ClientRectangle;}}
 protected override void WndProc(ref Message m){if(m.Msg==0x1328&&!DesignMode){m.Result=IntPtr.Zero;return;}base.WndProc(ref m);}
}



class Editor:Form {
 internal Perfil Resultado;
 internal bool Conectar;
 readonly Perfil original;
 readonly bool duplicar;
 readonly List<Perfil> perfis;
 readonly Func<Perfil> novoGateway;
 readonly Panel bloco=new Panel(), opcoes=new Panel(), abas=new Panel();
 readonly List<Button> protocolos=new List<Button>(),botoes=new List<Button>();
 readonly Dictionary<string,Panel> paginas=new Dictionary<string,Panel>();
 readonly List<Perfil> gates=new List<Perfil>();
 internal string Tipo;
 internal TextBox nome,grupo,host,porta,usuario,senha,chave,arquivo;
 internal ComboBox via;
 internal CheckBox lembrar,ctrl,ajustar,reconectar,copiar,imprimir;
 internal ComboBox resolucao;
 internal DataGridView regras;
 internal TextBox entrada,destino,saida;
 internal Button salvar,abrir;
 internal Panel rolagem;
 Label aviso,caption,nota,dicaSenha;
 Dictionary<string,string> portas=new Dictionary<string,string>();
 string perfilOriginal="";
 bool preservada,editando;
 public Editor(List<Perfil> dados,Perfil atual,bool copia,string padrao,Func<Perfil> novo){
 Icon=Icon.ExtractAssociatedIcon(typeof(Painel).Assembly.Location);original=atual;duplicar=copia;perfis=dados;novoGateway=novo;
 var p=atual??new Perfil{Tipo=padrao};
 perfilOriginal=p.Tipo;
 preservada=!copia&&!String.IsNullOrEmpty(p.Segredo);
 Text=(atual==null?"Nova sessão":copia?"Duplicar sessão":"Editar sessão")+"   •   Yumoba v5.8";
 BackColor=UI.Fundo;ForeColor=UI.Texto;Font=UI.Fonte();AutoScaleMode=AutoScaleMode.None;
 StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;MinimizeBox=false;MinimumSize=new Size(580,390);
 var wa=Screen.FromPoint(Cursor.Position).WorkingArea;
 ClientSize=new Size(Math.Min(824,wa.Width-42),Math.Min(590,wa.Height-68));
 rolagem=new Panel{Dock=DockStyle.Fill,AutoScroll=true,AutoScrollMinSize=new Size(799,522)};
 var rodape=new Panel{Dock=DockStyle.Bottom,Height=58,BackColor=UI.Area};
 Controls.Add(rolagem);Controls.Add(rodape);
 var layout=UI.Por(rolagem,new Panel{BackColor=UI.Fundo},0,0,799,522);
 var bar=UI.Por(layout,new Panel{BackColor=UI.Barra},0,0,799,73);
 for(int i=0;i<UI.tipos.Length;i++){
 string id=UI.tipos[i];var b=UI.Ferramenta(bar,id,8+112*i,4,108,64,delegate{Selecionar(id);});b.Name="Tipo"+id;protocolos.Add(b);}
 caption=UI.TextoEm(layout,"",16,79,760,22,true);caption.ForeColor=UI.Azul;
 UI.Por(layout,bloco,16,104,768,122);bloco.BackColor=UI.Area;
 nome=TextoComRotulo(bloco,"Nome da sessão","Nome",14,7,353,p.Nome+(copia?" (cópia)":""));
 grupo=TextoComRotulo(bloco,"Pasta","Grupo",381,7,370,p.Grupo);
 grupo.AutoCompleteMode=AutoCompleteMode.SuggestAppend;grupo.AutoCompleteSource=AutoCompleteSource.CustomSource;
 grupo.AutoCompleteCustomSource.AddRange(dados.Select(q=>q.Grupo).Where(q=>!string.IsNullOrWhiteSpace(q)).Distinct().ToArray());
 host=TextoComRotulo(bloco,"Servidor ou endereço IP","Host",14,63,351,p.Host);
 usuario=TextoComRotulo(bloco,"Usuário","Usuario",380,63,256,p.Usuario);
 porta=TextoComRotulo(bloco,"Porta","Porta",651,63,100,p.Porta);
 arquivo=TextoComRotulo(bloco,"Arquivo de perfil ou atalho","Arquivo",14,63,628,p.Tipo=="Externo"?p.Arquivo:"");
 var escolher=UI.Btn(bloco,"Procurar…",650,85,101,27,()=>Escolher(arquivo));escolher.Tag="arquivo";
 UI.Por(layout,abas,16,238,768,34);
 UI.Por(layout,opcoes,16,272,768,244);opcoes.BackColor=UI.Area;
 var auth=Pagina("Autenticação");
 senha=TextoComRotulo(auth,"Senha ou frase secreta da chave","Senha",16,11,438,"");senha.UseSystemPasswordChar=true;
 lembrar=UI.Check(auth,"Salvar senha neste Windows",474,34,275,preservada);
 dicaSenha=UI.TextoEm(auth,"",16,67,729,38);dicaSenha.ForeColor=UI.Fraco;
 chave=TextoComRotulo(auth,"Arquivo de chave privada SSH  (opcional)","Chave",16,115,620,p.Tipo=="Externo"?"":p.Arquivo);
 var pick=UI.Btn(auth,"Procurar…",649,137,102,27,()=>Escolher(chave));pick.Tag="chave";
 nota=UI.TextoEm(auth,"",16,178,728,50);nota.ForeColor=UI.Fraco;
 var red=Pagina("Rede e gateway");
 UI.TextoEm(red,"Gateway SSH para chegar ao servidor",16,14,610,24,true);
 via=UI.Por(red,new ComboBox{Name="Gateway",DropDownStyle=ComboBoxStyle.DropDown,FlatStyle=FlatStyle.Flat,BackColor=UI.Campo,ForeColor=UI.Texto,Font=UI.Fonte(15),AutoCompleteSource=AutoCompleteSource.ListItems,AutoCompleteMode=AutoCompleteMode.SuggestAppend},16,46,546,31);
 if(novo!=null)UI.Btn(red,"+ Novo gateway",575,45,175,31,CriarGateway);
 UI.TextoEm(red,"Escolha uma sessão SSH salva ou digite o nome dela. Deixe em branco para usar conexão direta.",16,86,723,44).ForeColor=UI.Fraco;
 UI.Btn(red,"Conexão direta",16,143,152,32,delegate{via.SelectedIndex=0;});
 UI.TextoEm(red,"O gateway pode ser usado junto com as portas locais da aba Túneis.",16,190,729,35).ForeColor=UI.Fraco;
 CarregarGateways(p.Via);
 var rede=Pagina("Túneis");
 UI.TextoEm(rede,"Encaminhamentos locais via SSH",15,6,435,27,true);
 UI.Btn(rede,"+ Porta",517,5,100,29,NovaRegra);
 UI.Btn(rede,"Remover",628,5,119,29,RemoverRegra);
 regras=UI.Por(rede,new DataGridView{Name="Regras",AllowUserToAddRows=false,AllowUserToDeleteRows=true,AllowUserToResizeRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=UI.Campo,BorderStyle=BorderStyle.None,GridColor=UI.Linha,EnableHeadersVisualStyles=false,EditMode=DataGridViewEditMode.EditOnEnter,MultiSelect=false,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing,ColumnHeadersHeight=28},16,41,732,144);
 regras.DefaultCellStyle.BackColor=UI.Campo;regras.DefaultCellStyle.ForeColor=UI.Texto;regras.DefaultCellStyle.SelectionBackColor=UI.Ativo;regras.DefaultCellStyle.SelectionForeColor=Color.White;
 regras.ColumnHeadersDefaultCellStyle.BackColor=UI.Barra;regras.ColumnHeadersDefaultCellStyle.ForeColor=UI.Texto;regras.RowTemplate.Height=27;
 regras.Columns.Add("Entrada","Porta local");regras.Columns.Add("Destino","Servidor de destino");regras.Columns.Add("Saida","Porta de destino");
 regras.Columns[1].FillWeight=215;foreach(DataGridViewColumn col in regras.Columns)col.SortMode=DataGridViewColumnSortMode.NotSortable;
 foreach(var rule in p.ListaRegras())regras.Rows.Add(rule.Escuta,rule.Alvo,rule.Porta);
 if(regras.Rows.Count==0)regras.Rows.Add();
 UI.TextoEm(rede,"Digite direto na tabela. Exemplo   15432  →  db.interno  →  5432.  Linhas vazias são ignoradas.",16,191,734,40).ForeColor=UI.Fraco;

 manterCofre=UI.Check(auth,"Manter a senha do mesmo cofre ao trocar somente a máquina de destino",16,174,732,false);
 manterCofre.Visible=false;
 var ss=Pagina("Senhasegura");
 UI.TextoEm(ss,"Mantenha o endereço do cofre no campo Servidor acima. Para trocar de máquina, edite apenas o destino.",15,4,739,37).ForeColor=UI.Fraco;
 loginCofre=TextoComRotulo(ss,"Usuário do cofre","LoginCofre",16,46,346,"");
 dominioFinal=TextoComRotulo(ss,"Domínio do destino (opcional)","DominioFinal",374,46,374,"");
 contaFinal=TextoComRotulo(ss,"Conta no destino","ContaFinal",16,103,346,"");
 maquinaFinal=TextoComRotulo(ss,"IP ou nome do destino","MaquinaFinal",374,103,374,"");
 resumoSS=UI.TextoEm(ss,"",16,162,732,40,true);resumoSS.ForeColor=UI.Azul;
 UI.Btn(ss,"Usar modelo do MobaXterm…",16,205,245,30,ModelosRdp);
 UI.Btn(ss,"Voltar ao RDP simples",274,205,210,30,LimparModelo);
 usuario.TextChanged+=delegate{LerExpressao();RevisarCofre();};
 host.TextChanged+=delegate{RevisarCofre();};porta.TextChanged+=delegate{RevisarCofre();};
 lembrar.CheckedChanged+=delegate{RevisarCofre();};senha.TextChanged+=delegate{RevisarCofre();};
 foreach(var campo in new[]{loginCofre,dominioFinal,contaFinal,maquinaFinal})campo.TextChanged+=delegate{ComporExpressao();};
 var desk=Pagina("Tela e dispositivos");
 ajustar=UI.Check(desk,"Ajustar a imagem à janela",16,11,344,!p.TamanhoFixo);
 reconectar=UI.Check(desk,"Reconectar automaticamente",376,11,359,p.Reconectar);
 UI.TextoEm(desk,"Resolução da área de trabalho",16,47,372,21,true);
 resolucao=UI.Por(desk,new ComboBox{Name="Resolucao",FlatStyle=FlatStyle.Flat,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=UI.Campo,ForeColor=UI.Texto,Font=UI.Fonte(14)},16,77,290,27);
 resolucao.Items.AddRange(new[]{"Tamanho inicial da aba","1024 × 768","1280 × 720","1366 × 768","1600 × 900","1920 × 1080","2560 × 1440"});
 resolucao.SelectedIndex=Math.Min(resolucao.Items.Count-1,Math.Max(0,p.Resolucao));
 copiar=UI.Check(desk,"Copiar e colar nos dois sentidos",16,126,348,p.CopiarRdp);
 imprimir=UI.Check(desk,"Redirecionar impressoras",376,126,344,p.ImprimirRdp);
 UI.TextoEm(desk,"Ctrl+C e Ctrl+V entre este computador e o remoto. Reconecte para aplicar. A política do servidor pode bloquear o recurso.",16,171,723,40).ForeColor=UI.Fraco;

 var term=Pagina("Terminal");
 ctrl=UI.Check(term,"Backspace envia Ctrl+H em vez de DEL",16,16,600,p.CtrlH);
 UI.TextoEm(term,"Use Ctrl+H se o sistema remoto não reconhecer a tecla Backspace. Delete apaga à direita em shells compatíveis.",16,55,721,57).ForeColor=UI.Fraco;
 UI.TextoEm(term,"Ctrl+Shift+C copia. Ctrl+V ou Ctrl+Shift+V cola. Sem seleção, Ctrl+C interrompe.",16,139,712,40,true);
 var tun=Pagina("Encaminhamento");
 entrada=TextoComRotulo(tun,"Porta de escuta","Entrada",16,15,177,p.Entrada);
 destino=TextoComRotulo(tun,"Servidor de destino","Destino",207,15,326,p.Destino);
 saida=TextoComRotulo(tun,"Porta de destino","Saida",550,15,191,p.Saida);
 var help=UI.TextoEm(tun,"",16,92,719,70);help.Name="Dica";help.ForeColor=UI.Fraco;
 var ext=Pagina("Aplicativo externo");
 UI.TextoEm(ext,"O arquivo será aberto pelo aplicativo associado no Windows. Selecione apenas um arquivo de confiança e não coloque senhas no caminho.",16,22,715,68);
 var cancelar=UI.Btn(rodape,"Cancelar",0,12,93,34,()=>{DialogResult=DialogResult.Cancel;Close();});
 salvar=UI.Btn(rodape,"Salvar",0,12,90,34,()=>Finalizar(false));
 abrir=UI.Btn(rodape,"Salvar e conectar",0,12,150,34,()=>Finalizar(true),true);
 aviso=UI.TextoEm(rodape,"",14,2,350,54);aviso.ForeColor=Color.FromArgb(255,188,134);
 Action pos=()=>{abrir.Left=rodape.Width-166;salvar.Left=abrir.Left-99;cancelar.Left=salvar.Left-102;aviso.Width=Math.Max(80,cancelar.Left-21);};
 rodape.Resize+=delegate{pos();};pos();CancelButton=cancelar;AcceptButton=salvar;
 if(!String.IsNullOrEmpty(p.Porta))portas[p.Tipo]=p.Porta;
 Selecionar(p.Tipo);
 host.Leave+=delegate{Normalizar();};
 lembrar.CheckedChanged+=delegate{AtualizarSenha();};
 senha.TextChanged+=delegate{AtualizarSenha();};
 Shown+=delegate{if(string.IsNullOrEmpty(nome.Text))nome.Focus();else if(Tipo=="Externo")arquivo.Focus();else host.Focus();};
 }

 TextBox TextoComRotulo(Control p,string rot,string id,int x,int y,int w,string valor){
 var label=UI.TextoEm(p,rot,x,y,w,21);label.Tag=id;
 var box=UI.CampoEm(p,id,x,y+22,w,valor);box.Tag=id;label.Click+=delegate{box.Focus();};return box;
 }
 Panel Pagina(string s){var p=new Panel{Name=s,Dock=DockStyle.Fill,Visible=false,BackColor=UI.Area};opcoes.Controls.Add(p);paginas[s]=p;return p;}
 void Escolher(TextBox box){using(var dlg=new OpenFileDialog{DereferenceLinks=false,CheckFileExists=true})if(dlg.ShowDialog(this)==DialogResult.OK)box.Text=dlg.FileName;}
 void CarregarGateways(string id){
 gates.Clear();via.Items.Clear();via.Items.Add("Conexão direta");via.SelectedIndex=0;
 foreach(var g in perfis.Where(q=>q.Tipo=="SSH"&&(duplicar||original==null||q.Id!=original.Id)&&String.IsNullOrEmpty(q.Via))){
 gates.Add(g);via.Items.Add(g.Nome+"   ·   "+g.Usuario+"@"+g.Host+"   ·   "+g.Porta);
 if(g.Id==id)via.SelectedIndex=gates.Count;}
 if(!String.IsNullOrEmpty(id)&&via.SelectedIndex==0)via.Text="Gateway não encontrado";
 }
 void CriarGateway(){
 var novo=novoGateway();if(novo!=null){if(!perfis.Any(v=>v.Id==novo.Id))perfis.Add(novo);CarregarGateways(novo.Id);}
 }
 string Gateway(){
 if(string.IsNullOrWhiteSpace(via.Text)||via.Text=="Conexão direta")return null;
 if(via.SelectedIndex>0)return gates[via.SelectedIndex-1].Id;
 var candidatos=gates.Where(g=>string.Equals(g.Nome,via.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();
 if(candidatos.Count==1)return candidatos[0].Id;
 Exibir("Rede e gateway");via.Focus();throw new Exception("Escolha um gateway da lista ou cadastre uma sessão SSH.");
 }
 void NovaRegra(){
 regras.EndEdit();int i=regras.Rows.Add();regras.CurrentCell=regras.Rows[i].Cells[0];regras.Focus();regras.BeginEdit(true);
 }
 void RemoverRegra(){
 regras.EndEdit();if(regras.CurrentCell!=null)regras.Rows.RemoveAt(regras.CurrentCell.RowIndex);
 if(regras.Rows.Count==0)regras.Rows.Add();
 }
 internal void Exibir(string id){
 foreach(var p in paginas)p.Value.Visible=p.Key==id;
 foreach(var b in botoes){b.BackColor=b.Text==id?UI.Ativo:UI.Barra;b.ForeColor=b.Text==id?Color.White:UI.Fraco;}
 }
 void AtualizarSenha(){
 if(Tipo!="SSH"&&Tipo!="RDP"){dicaSenha.Text="";return;}
 if(lembrar.Checked)dicaSenha.Text=preservada&&senha.TextLength==0?"Uma senha já está salva. Digite outra para substituí-la.":"A senha será protegida pela conta atual do Windows.";
 else dicaSenha.Text=preservada?"Ao salvar, a senha anterior será removida deste perfil.":"Para guardar a senha, marque Salvar senha. Sem a marcação, use Salvar e conectar para utilizá-la uma vez.";
 }
 static void Visivel(Control pai,string id,bool mostrar){foreach(Control c in pai.Controls)if((string)c.Tag==id)c.Visible=mostrar;}
 internal void Selecionar(string id){
 if(id==Tipo)return;
 if(Tipo!=null&&Tipo!="Externo")portas[Tipo]=porta.Text;
 if((Tipo=="SSH"||Tipo=="RDP")&&id!=Tipo&&senha.TextLength>0)senha.Clear();
 Tipo=id;
 if(!UI.tipos.Contains(id))throw new Exception("Tipo de sessão não reconhecido.");
 bool ssh=id=="SSH",rdp=id=="RDP",ext=id=="Externo",tun=id=="Local"||id=="Remoto"||id=="SOCKS5";
 if(novoGateway==null&&id!="SSH")throw new Exception("Um gateway deve ser uma sessão SSH.");
 caption.Text=ext?"Arquivo ou atalho":tun?"Servidor SSH para o túnel "+id:"Configurações básicas de "+id;
 foreach(var b in protocolos){b.BackColor=b.Text==id?UI.Ativo:UI.Barra;b.Visible=novoGateway!=null||b.Text=="SSH";}
 foreach(var key in new[]{"Host","Porta","Usuario"})Visivel(bloco,key,!ext);
 Visivel(bloco,"Arquivo",ext);Visivel(bloco,"arquivo",ext);
 porta.Text=portas.ContainsKey(id)?portas[id]:rdp?"3389":"22";
 var auth=paginas["Autenticação"];foreach(var lab in auth.Controls.OfType<Label>())if((string)lab.Tag=="Senha")lab.Text=rdp?"Senha":"Senha ou frase secreta da chave";
 Visivel(auth,"Senha",rdp||ssh);lembrar.Visible=rdp||ssh;
 Visivel(auth,"Chave",!rdp);Visivel(auth,"chave",!rdp);
 foreach(Control c in auth.Controls)if((string)c.Tag=="Chave"||(string)c.Tag=="chave")c.Top=(ssh||rdp?115:14)+(c is Label?0:22);
 nota.Top=rdp?114:ssh?178:84;
 nota.Text=rdp?@"Para o cofre use a aba Senhasegura ou cole a expressão completa em Usuário. RDP comum também aceita DOMÍNIO\usuário.":ssh?"Para usar uma chave, escolha o arquivo acima. Nesse caso a senha é a frase secreta da chave.":"Este cliente usa o OpenSSH do Windows. Se precisar de senha, ele vai solicitá-la ao abrir a conexão.";
 var ep=paginas["Encaminhamento"];
 Visivel(ep,"Destino",id!="SOCKS5");Visivel(ep,"Saida",id!="SOCKS5");
 ep.Controls["Dica"].Text=id=="SOCKS5"?"Configure o aplicativo para usar o proxy SOCKS5 em 127.0.0.1 na porta escolhida.":id=="Remoto"?"A porta no servidor SSH encaminha para o destino visto por este computador.":"A porta neste computador encaminha para o destino visto pelo servidor SSH.";
 UI.Limpar(abas);botoes.Clear();
 var nomes=new List<string>();
 if(tun)nomes.Add("Encaminhamento");
 nomes.Add(ext?"Aplicativo externo":"Autenticação");
 if((ssh||rdp)&&novoGateway!=null)nomes.Add("Rede e gateway");
 if(ssh&&novoGateway!=null)nomes.Add("Túneis");
 if(ssh)nomes.Add("Terminal");if(rdp){nomes.Insert(1,"Senhasegura");nomes.Insert(2,"Tela e dispositivos");LerExpressao();}
 int xx=0;foreach(var s in nomes){var titulo=s;int w=s.Length>13?166:139;
 var b=UI.Btn(abas,s,xx,0,w,34,()=>Exibir(titulo));xx+=w+2;botoes.Add(b);}
 Exibir(nomes[0]);AtualizarSenha();RevisarCofre();if(aviso!=null)aviso.Text="";
 }

 internal CheckBox manterCofre;
 internal TextBox loginCofre,dominioFinal,contaFinal,maquinaFinal;
 Label resumoSS;
 bool sincronizando,modeloCompleto=true;
 static readonly Regex expressao=new Regex(@"^(?<u>[^\[\]\r\n]+)\[(?:(?<dom>[^\\\[\]\r\n]+)\\)?(?<conta>[^\\\[\]\r\n]+)@(?<host>[^@\[\]\\\s]+)\]$");
 bool MesmoCofre(){
 if(!preservada||Tipo!="RDP"||original.Tipo!="RDP"||!lembrar.Checked||senha.TextLength!=0)return false;
 if(original.Host!=host.Text.Trim()||original.Porta!=porta.Text.Trim())return false;
 var antes=expressao.Match(original.Usuario??"");var depois=expressao.Match(usuario.Text.Trim());
 return antes.Success&&depois.Success&&antes.Groups["host"].Value!=depois.Groups["host"].Value&&
 new[]{"u","dom","conta"}.All(k=>antes.Groups[k].Value==depois.Groups[k].Value);
 }
 void RevisarCofre(){
 bool valido=MesmoCofre();manterCofre.Visible=valido;
 if(!valido)manterCofre.Checked=false;
 }
 void LerExpressao(){
 if(sincronizando||Tipo!="RDP")return;
 sincronizando=true;
 try{
 var m=expressao.Match(usuario.Text.Trim());
 loginCofre.Text=m.Groups["u"].Value;dominioFinal.Text=m.Groups["dom"].Value;
 contaFinal.Text=m.Groups["conta"].Value;maquinaFinal.Text=m.Groups["host"].Value;
 modeloCompleto=m.Success||!usuario.Text.Contains("[");
 resumoSS.Text=m.Success?m.Value:"Formato do usuário   login[domínio\\conta@destino]";
 }finally{sincronizando=false;}
 }
 void ComporExpressao(){
 if(sincronizando||Tipo!="RDP")return;
 sincronizando=true;
 try{
 var u=loginCofre.Text.Trim();var dom=dominioFinal.Text.Trim();var c=contaFinal.Text.Trim();var h=maquinaFinal.Text.Trim();
 if(u+dom+c+h==""){modeloCompleto=true;usuario.Clear();resumoSS.Text="RDP simples. Preencha o usuário no campo superior.";return;}
 string linha=u+"["+(dom.Length>0?dom+"\\":"")+c+"@"+h+"]";
 modeloCompleto=expressao.IsMatch(linha)&&c!=""&&u!=""&&h!="";
 usuario.Text=linha;
 resumoSS.Text=modeloCompleto?linha:"Preencha o usuário do cofre, a conta e o destino.";
 }finally{sincronizando=false;}
 }
 void LimparModelo(){
 if(!usuario.Text.Contains("[")&&modeloCompleto)return;
 usuario.Text=loginCofre.Text;LerExpressao();usuario.Focus();
 }
 internal static List<Perfil> LerModelosRdp(string path){
 var saida=new List<Perfil>();bool sessao=false;
 foreach(string linha in File.ReadLines(path,Encoding.Default)){
 if(linha.StartsWith("[")){sessao=Regex.IsMatch(linha,@"^\[Bookmarks\d*\]$");continue;}
 if(!sessao)continue;
 var m=Regex.Match(linha,@"^([^=]+)=#[^#]*#4%([^%#]+)%(\d+)%([^%#]*)(?:%|#|$)");
 if(!m.Success||!expressao.IsMatch(m.Groups[4].Value))continue;
 saida.Add(new Perfil{Tipo="RDP",Nome=m.Groups[1].Value,Host=m.Groups[2].Value,Porta=m.Groups[3].Value,Usuario=m.Groups[4].Value});
 }
 return saida;
 }
 void ModelosRdp(){
 using(var buscar=new OpenFileDialog{FileName="MobaXterm.ini",Filter="Configuração MobaXterm (*.ini)|*.ini",Title="Escolha o arquivo de sessões do MobaXterm",CheckFileExists=true}){
 if(buscar.ShowDialog(this)!=DialogResult.OK)return;
 var itens=LerModelosRdp(buscar.FileName);
 if(itens.Count==0)throw new Exception("Nenhum perfil RDP do Senhasegura encontrado neste arquivo.");
 using(var d=new Form{Text="Escolher modelo RDP",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(555,190),BackColor=UI.Fundo,ForeColor=UI.Texto,Font=UI.Fonte(),MinimizeBox=false,MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog}){
 UI.TextoEm(d,"Escolha a sessão que deseja usar como modelo.",16,8,520,29,true);
 var cb=UI.Por(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=UI.Campo,ForeColor=UI.Texto},16,43,518,32);
 foreach(var p in itens)cb.Items.Add(p.Nome+"   •   "+expressao.Match(p.Usuario).Groups["host"].Value);
 cb.SelectedIndex=0;
 UI.TextoEm(d,"O servidor, a porta e o usuário serão preenchidos. Nenhuma senha será importada. A conexão não será iniciada.",16,77,520,54);
 d.CancelButton=UI.Btn(d,"Cancelar",280,140,110,34,()=>d.DialogResult=DialogResult.Cancel);
 d.AcceptButton=UI.Btn(d,"Usar modelo",400,140,134,34,()=>d.DialogResult=DialogResult.OK,true);
 if(d.ShowDialog(this)!=DialogResult.OK)return;
 var q=itens[cb.SelectedIndex];
 if(nome.TextLength==0)nome.Text=q.Nome;
 host.Text=q.Host;porta.Text=q.Porta;usuario.Text=q.Usuario;
 via.SelectedIndex=0;senha.Clear();lembrar.Checked=false;
 LerExpressao();maquinaFinal.Focus();maquinaFinal.SelectAll();
 }
 }
 }

 void Normalizar(){
 if(Tipo=="RDP"||Tipo=="Externo")return;
 var m=Regex.Match(host.Text.Trim(),@"^(?:ssh://)?(?:(?<user>[^@\s]+)@)?(?<host>\[[a-fA-F0-9:]+\]|[^:@/\s]+)(?::(?<port>\d+))?/?$");
 if(!m.Success)return;
 if(m.Groups["user"].Success)usuario.Text=m.Groups["user"].Value;
 if(m.Groups["port"].Success)porta.Text=m.Groups["port"].Value;
 host.Text=m.Groups["host"].Value.Trim('[',']');
 }
 internal Perfil Montar(bool conectar){
 Normalizar();regras.EndEdit();
 if(Tipo=="RDP"&&(!modeloCompleto||Regex.IsMatch(usuario.Text,@"\]\d+\s*$"))){
 Exibir("Senhasegura");throw new Exception("Complete os campos do cofre. Informe o token somente no prompt de autenticação.");
 }
 var p=new Perfil{Tipo=Tipo,Nome=nome.Text.Trim(),Grupo=grupo.Text.Trim()};
 if(original!=null&&!duplicar)p.Id=original.Id;
 if(Tipo=="Externo"){p.Arquivo=arquivo.Text.Trim();if(p.Nome=="")p.Nome=Path.GetFileNameWithoutExtension(p.Arquivo);}
 else{
 p.Host=host.Text.Trim();p.Porta=porta.Text.Trim();p.Usuario=usuario.Text.Trim();
 if(p.Nome=="")p.Nome=p.Host;
 if(Tipo!="RDP")p.Arquivo=chave.Text.Trim();
 if(Tipo=="RDP"||Tipo=="SSH")p.Via=Gateway();
 if(Tipo=="RDP"){p.Resolucao=resolucao.SelectedIndex;p.TamanhoFixo=!ajustar.Checked;p.Reconectar=reconectar.Checked;p.CopiarRdp=copiar.Checked;p.ImprimirRdp=imprimir.Checked;}
 if(Tipo=="SSH"){
 p.CtrlH=ctrl.Checked;
 foreach(DataGridViewRow r in regras.Rows){
 string[] v=r.Cells.Cast<DataGridViewCell>().Select(c=>Convert.ToString(c.Value).Trim()).ToArray();
 if(v.All(string.IsNullOrEmpty))continue;
 if(v.Any(string.IsNullOrEmpty)){Exibir("Túneis");throw new Exception("Complete as três colunas da porta ou remova a linha.");}
 if(!p.Local){p.Local=true;p.Escuta=v[0];p.Alvo=v[1];p.PortaAlvo=v[2];}
 else p.Outras.Add(new Regra(v[0],v[1],v[2]));
 }
 try{p.Conferir();}catch{Exibir("Túneis");throw;}
 }
 if(Tipo=="Local"||Tipo=="Remoto"||Tipo=="SOCKS5"){
 p.Entrada=entrada.Text.Trim();if(Tipo!="SOCKS5"){p.Destino=destino.Text.Trim();p.Saida=saida.Text.Trim();}
 }
 }
 if(original!=null&&!duplicar&&perfis.Any(g=>g.Via==original.Id)&&(p.Tipo!="SSH"||!String.IsNullOrEmpty(p.Via)))throw new Exception("Este perfil atende outras sessões. Mantenha-o como SSH direto.");
 p.Validar();
 if(Tipo=="SSH"||Tipo=="RDP"){
 if(lembrar.Checked){
 if(String.IsNullOrEmpty(p.Usuario))throw new Exception("Preencha o usuário para guardar a senha.");
 if(senha.TextLength>0)p.Guardar(senha.Text);
 else if(preservada&&original.Destinatario()==p.Destinatario()&&string.Equals(original.Arquivo??"",p.Arquivo??"",StringComparison.OrdinalIgnoreCase))p.Segredo=original.Segredo;
 else if(MesmoCofre()&&manterCofre.Checked&&original.Via==p.Via)p.Guardar(original.Senha());
 else{Exibir("Autenticação");senha.Focus();throw new Exception(MesmoCofre()&&original.Via==p.Via?"Confirme se deseja manter a senha do cofre ou digite outra.":"Digite a senha ou desmarque Salvar senha.");}
 }else if(!conectar&&senha.TextLength>0){Exibir("Autenticação");throw new Exception("Marque Salvar senha ou escolha Salvar e conectar para usar uma vez.");}
 }
 return p;
 }
 internal Perfil Execucao;
 internal Action<Perfil> Persistir;
 void Finalizar(bool conectar){
 if(editando)return;editando=true;
 try{
 var p=Montar(conectar);
 if(conectar&&p.Tipo=="Externo"&&MessageBox.Show(this,"Abrir o arquivo selecionado?","Yumoba",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
 var exec=p.Copia();
 if(conectar&&(Tipo=="SSH"||Tipo=="RDP")&&!lembrar.Checked&&senha.TextLength>0){
 if(String.IsNullOrEmpty(exec.Usuario))exec.Usuario=Environment.UserName;
 exec.Guardar(senha.Text);exec.Temporaria=true;}
 if(Persistir!=null)Persistir(p);
 Resultado=p;Execucao=exec;Conectar=conectar;senha.Clear();DialogResult=DialogResult.OK;Close();
 }catch(Exception ex){aviso.Text=ex.Message;}finally{editando=false;}
 }
}
