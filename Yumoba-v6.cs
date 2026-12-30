using System;
using System.IO;
#if ENTRA
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Broker;
#endif
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Xml.Serialization;
using System.Text.RegularExpressions;

using System.Text;
using System.Security.Cryptography;
using System.Runtime.InteropServices;

[assembly: System.Reflection.AssemblyTitle("Yumoba v7.1.2")]
[assembly: System.Reflection.AssemblyProduct("Yumoba")]
[assembly: System.Reflection.AssemblyDescription("Cliente de sessões para Windows")]
[assembly: System.Reflection.AssemblyVersion("7.1.2.0")]
[assembly: System.Reflection.AssemblyFileVersion("7.1.2.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("7.1.2")]

class DesktopRdp:AxHost {
 public DesktopRdp():base("A0C63C30-F08D-4AB4-907C-34905D770C7D"){}
 // QuickActivate usa a fonte do ContainerControl mais próximo.
 sealed class RdpHost:UserControl {
  internal readonly DesktopRdp Cliente=new DesktopRdp{Dock=DockStyle.Fill};
  internal RdpHost(){AutoScaleMode=AutoScaleMode.None;Font=SystemFonts.MessageBoxFont;Dock=DockStyle.Fill;}
 }
 public static DesktopRdp Anexar(TabPage tab){
  var host=new RdpHost();tab.Controls.Add(host);
  host.Controls.Add(host.Cliente);host.Cliente.CreateControl();return host.Cliente;
 }
 public static DesktopRdp NaAba(TabPage tab){
  var host=tab.Controls.OfType<RdpHost>().FirstOrDefault();
  return host==null?null:host.Cliente;
 }
 internal void Monitorar(string host,Action aoConectar){
  int ultimo=-1;var relogio=new Timer{Interval=1000};
  relogio.Tick+=delegate{
   try{
    int estado=(int)Cliente().Connected;
    if(estado==ultimo)return;
    RegistroLocal.Gravar("RDP",estado==0&&ultimo!=1?"Aviso":"Info",estado==1?"Conectado":estado==0?"Desconectado":"Conectando",host);
    ultimo=estado; if(estado==1)aoConectar();
   }catch(Exception e){relogio.Stop();RegistroLocal.Gravar("RDP","Erro","Falha de estado "+e.GetType().Name,host);}
  };
  Disposed+=delegate{relogio.Dispose();if(ultimo!=0)RegistroLocal.Gravar("RDP","Info","Aba encerrada",host);};
  relogio.Start();
 }
 public dynamic Cliente(){return GetOcx();}
 public bool ClipboardSolicitado(){return (bool)Cliente().AdvancedSettings7.RedirectClipboard;}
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
 if(ClipboardSolicitado()!=p.CopiarRdp)throw new InvalidOperationException("O cliente RDP recusou a configuração da área de transferência.");
 var monitor=Screen.FromControl(this).Bounds;
 int[] larg={Math.Max(800,monitor.Width),1024,1280,1366,1600,1920,2560};int[] alt={Math.Max(600,monitor.Height),768,720,768,900,1080,1440};
 int pos=Math.Min(larg.Length-1,Math.Max(0,p.Resolucao));r.DesktopWidth=larg[pos];r.DesktopHeight=alt[pos];
 if(!String.IsNullOrEmpty(p.Segredo))a.ClearTextPassword=p.Senha();
 }
}

class Shell:RichTextBox {
 // One SFTP client per SSH tab. All libssh2 calls run in Rodar's I/O loop.
 [StructLayout(LayoutKind.Sequential)]
 struct SftpInfo {public uint flags;public ulong size;public uint uid,gid,mode,atime,mtime;}
 const string SftpDll="libssh2-1.dll";
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr libssh2_sftp_init(IntPtr session);
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern int libssh2_sftp_shutdown(IntPtr s);
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern uint libssh2_sftp_last_error(IntPtr s);
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern int libssh2_sftp_symlink_ex(IntPtr s,byte[] path,int len,byte[] dest,int max,int kind);
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr libssh2_sftp_open_ex(IntPtr s,byte[] path,int len,uint flags,int mode,int kind);
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern int libssh2_sftp_readdir_ex(IntPtr h,byte[] name,UIntPtr limit,IntPtr longname,UIntPtr max,out SftpInfo info);
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern int libssh2_sftp_close_handle(IntPtr h);
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern int libssh2_sftp_stat_ex(IntPtr s,byte[] path,int len,int kind,out SftpInfo info);
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern int libssh2_sftp_mkdir_ex(IntPtr s,byte[] path,int len,int mode);
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern int libssh2_sftp_rename_ex(IntPtr s,byte[] old,int oldlen,byte[] target,int targetlen,int flags);
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern int libssh2_sftp_unlink_ex(IntPtr s,byte[] path,int len);
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern long libssh2_sftp_read(IntPtr h,byte[] data,UIntPtr len);
 [DllImport(SftpDll,CallingConvention=CallingConvention.Cdecl)] static extern long libssh2_sftp_write(IntPtr h,byte[] data,UIntPtr len);
 sealed class RemoteRow {
  public string Name;
  public uint Mode;
  public ulong? Size;
  public bool Folder{get{return (Mode&61440)==16384;}}
  public bool Regular{get{return (Mode&61440)==32768;}}
 }
 sealed class FileJob {public string Kind,Path,Other,Folder;}
 readonly System.Collections.Concurrent.ConcurrentQueue<FileJob> jobs=new System.Collections.Concurrent.ConcurrentQueue<FileJob>();
 static readonly Encoding pathUtf=new UTF8Encoding(false,true);
 Panel files;
 ImageList fileIcons;
 ToolTip fileTips;
 Label fileStatus;
 Button cancelFile;
 TextBox address;
 ListView listing;
 ProgressBar meter;
 string folder,serverTitle;
 volatile bool fileBusy;
 volatile bool cancelled;
 IntPtr fs,handle;
 IEnumerator<int> steps;
 byte[] toRemove;
 string problem;
 bool closingFiles;
 int stepTime,progressTime;
 static string JoinFile(string dir,string name){return dir.TrimEnd('/')+"/"+name;}
 static string ParentFile(string path){int i=path.LastIndexOf('/');return i<=0?"/":path.Substring(0,i);}
 internal static bool ValidRemoteName(string name){
  return !String.IsNullOrEmpty(name)&&name!="."&&name!=".."&&name.IndexOfAny(new[]{'/','\\'})<0&&
   !name.Any(x=>char.IsControl(x)||(x>=0x202a&&x<=0x202e))&&Encoding.UTF8.GetByteCount(name)<=255;
 }
 internal static string LocalSuggestion(string name){
  if(!ValidRemoteName(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name!=name.TrimEnd('.',' ')||
   Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)",RegexOptions.IgnoreCase))return "download.dat";
  return name;
 }
 static string SizeLabel(ulong n){
  double v=n;var units=new[]{"B","KiB","MiB","GiB","TiB"};int i=0;
  while(v>=1024&&i<4){v/=1024;i++;}return v.ToString("0.#")+" "+units[i];
 }
 internal static string FileIconKey(string name){
  string ext=Path.GetExtension(name??"").ToLowerInvariant();
  if(new[]{".txt",".md",".log",".csv",".json",".yaml",".yml",".ini",".conf",".cfg",".xml",".toml"}.Contains(ext))return "text";
  if(new[]{".py",".js",".ts",".cs",".java",".go",".rs",".c",".h",".cpp",".sql",".html",".css"}.Contains(ext))return "code";
  if(new[]{".sh",".bash",".zsh",".ps1",".bat"}.Contains(ext))return "script";
  if(new[]{".png",".jpg",".jpeg",".gif",".svg",".webp",".bmp",".ico"}.Contains(ext))return "image";
  if(new[]{".zip",".tar",".gz",".tgz",".bz2",".xz",".7z",".rar"}.Contains(ext))return "archive";
  if(new[]{".deb",".rpm",".apk",".jar",".whl"}.Contains(ext))return "package";
  return "file";
 }
 static Bitmap SftpIcon(string name){
  string asset;
  switch(name){
   case "folder":asset="folder-fill";break;case "file":asset="file-earmark";break;
   case "text":asset="file-earmark-text";break;case "code":asset="file-earmark-code";break;
   case "script":asset="filetype-py";break;case "image":asset="filetype-png";break;
   case "archive":asset="file-earmark-zip";break;case "package":asset="file-zip";break;
   case "link":asset="link-45deg";break;case "parent":asset="arrow-up";break;
   case "refresh":asset="arrow-clockwise";break;case "upload":asset="upload";break;
   case "download":asset="download";break;case "newfolder":asset="folder-plus";break;
   case "rename":asset="pencil";break;case "collapse":asset="arrow-bar-left";break;
   case "expand":asset="arrow-bar-right";break;default:asset="file-earmark";break;
  }
  string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Assets","Icon-"+asset+".png");
  if(File.Exists(path))using(var source=Image.FromFile(path))return new Bitmap(source,15,15);
  return new Bitmap(15,15);
 }
 Button FileButton(Control owner,string label,int x,int w,Action click){
  var b=new Button{Text=label,Left=x,Top=2,Width=w,Height=28,FlatStyle=FlatStyle.Flat,
   BackColor=Color.FromArgb(33,63,82),ForeColor=Color.White,Cursor=Cursors.Hand,TabStop=false};
  string kind=label=="↑"?"parent":label=="↻"?"refresh":label=="Enviar"?"upload":label=="Baixar"?"download":label=="Nova pasta"?"newfolder":label=="Renomear"?"rename":null;
  if(kind!=null){b.Image=fileIcons.Images[kind];b.ImageAlign=ContentAlignment.MiddleLeft;b.TextImageRelation=TextImageRelation.ImageBeforeText;
   b.AccessibleName=label=="↑"?"Subir para a pasta pai":label=="↻"?"Atualizar arquivos":label=="Nova pasta"?"Criar nova pasta":label;
   if(label=="↑"||label=="↻"){b.ImageAlign=ContentAlignment.MiddleCenter;b.TextImageRelation=TextImageRelation.Overlay;b.Text="";fileTips.SetToolTip(b,b.AccessibleName);}}
  b.FlatAppearance.BorderSize=0;b.Click+=delegate{if(!fileBusy||b==cancelFile)UI.Tentar(click);};
  owner.Controls.Add(b);return b;
 }
 internal void AttachFiles(Control tab,string host){
  serverTitle=host;
  var dark=Color.FromArgb(16,30,45);
  var fg=Color.FromArgb(119,229,237);
  fileTips=new ToolTip{ShowAlways=true,InitialDelay=350};
  fileIcons=new ImageList{ColorDepth=ColorDepth.Depth32Bit,ImageSize=new Size(15,15)};
  foreach(var name in new[]{"folder","file","text","code","script","image","archive","package","link","parent","refresh","upload","download","newfolder","rename"})fileIcons.Images.Add(name,SftpIcon(name));
  files=new Panel{Name="SftpPanel",Dock=DockStyle.Left,Width=298,BackColor=dark,Font=UI.Fonte(12)};
  var top=new Panel{Dock=DockStyle.Top,Height=34,BackColor=Color.FromArgb(16,53,68)};
  top.Controls.Add(new Label{Text="  SFTP   •   "+host,AutoEllipsis=true,UseMnemonic=false,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=fg});
  var nav=new Panel{Height=34,Dock=DockStyle.Top};
  FileButton(nav,"↑",3,32,()=>StartFile("list",ParentFile(folder??"/"),null));
  FileButton(nav,"↻",38,32,()=>StartFile("list",folder??".",null));
  address=new TextBox{Text=".",Left=75,Top=5,Width=217,BackColor=Color.FromArgb(30,51,72),ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle};
  nav.Controls.Add(address);
  address.KeyDown+=delegate(object sender,KeyEventArgs e){
   if(e.KeyCode!=Keys.Enter)return;e.SuppressKeyPress=true;
   var path=address.Text;
   if(path.Length>0&&path.Length<4096&&!path.Any(char.IsControl))
    StartFile("list",path.StartsWith("/")?path:JoinFile(folder??".",path),null);
  };
  var actions=new TableLayoutPanel{Name="AcoesSftp",Dock=DockStyle.Top,ColumnCount=2,RowCount=2,
   Padding=new Padding(2),Height=Math.Max(74,files.Font.Height*2+40)};
  for(int i=0;i<2;i++){
   actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   actions.RowStyles.Add(new RowStyle(SizeType.Percent,50));
  }
  Action<string,Action> acao=(texto,clique)=>{
   var b=FileButton(actions,texto,0,100,clique);b.Dock=DockStyle.Fill;b.Margin=new Padding(2);
   b.TextAlign=ContentAlignment.MiddleCenter;b.ImageAlign=ContentAlignment.MiddleCenter;
   b.TextImageRelation=TextImageRelation.ImageBeforeText;b.Text=" "+texto;b.AccessibleName=texto;
   b.Resize+=delegate{b.Text=b.Width<TextRenderer.MeasureText(texto,b.Font).Width+34?"":" "+texto;};
   fileTips.SetToolTip(b,texto);
  };
  acao("Enviar",()=>UploadFile(null));acao("Baixar",DownloadFile);
  acao("Nova pasta",()=>ChangeName(true));acao("Renomear",()=>ChangeName(false));
  listing=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,HideSelection=false,
    MultiSelect=false,BackColor=dark,ForeColor=Color.WhiteSmoke,BorderStyle=BorderStyle.None,AllowDrop=true,ShowItemToolTips=true,SmallImageList=fileIcons};
  listing.OwnerDraw=true;
  listing.DrawColumnHeader+=delegate(object sender,DrawListViewColumnHeaderEventArgs e){
   using(var brush=new SolidBrush(Color.FromArgb(26,45,63)))e.Graphics.FillRectangle(brush,e.Bounds);
   TextRenderer.DrawText(e.Graphics,e.Header.Text,listing.Font,e.Bounds,Color.FromArgb(158,190,209),TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
  };
  listing.DrawItem+=delegate(object sender,DrawListViewItemEventArgs e){e.DrawDefault=true;};
  listing.DrawSubItem+=delegate(object sender,DrawListViewSubItemEventArgs e){e.DrawDefault=true;};
  listing.Columns.Add("Nome",151);listing.Columns.Add("Tamanho",77);listing.Columns.Add("Modo",53);
  listing.ItemActivate+=delegate{var row=SelectedFile();if(row==null||fileBusy)return;
    if(row.Folder)StartFile("list",JoinFile(folder,row.Name),null);else UI.Tentar(DownloadFile);};
  listing.DragEnter+=delegate(object sender,DragEventArgs e){if(!fileBusy&&folder!=null&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  listing.DragDrop+=delegate(object sender,DragEventArgs e){
    var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
    if(paths!=null&&paths.Length==1)UI.Tentar(()=>UploadFile(paths[0]));else fileStatus.Text="Envie um arquivo de cada vez.";
  };
  var foot=new Panel{Dock=DockStyle.Bottom,Height=46};
  cancelFile=FileButton(foot,"Cancelar",211,83,()=>{cancelled=true;fileStatus.Text="Cancelando…";});
  cancelFile.Enabled=false;
  fileStatus=new Label{Left=5,Top=1,Width=204,Height=35,AutoEllipsis=true,UseMnemonic=false,Text="Aguardando SSH…",ForeColor=fg};
  meter=new ProgressBar{Left=4,Top=38,Width=288,Height=5};
  foot.Controls.Add(fileStatus);foot.Controls.Add(meter);
  files.Controls.Add(listing);files.Controls.Add(foot);files.Controls.Add(actions);files.Controls.Add(nav);files.Controls.Add(top);
  var toggle=new Button{Name="ToggleSFTP",Dock=DockStyle.Left,Width=20,Text="‹",AccessibleName="Mostrar ou recolher arquivos SFTP",BackColor=Color.FromArgb(28,57,76),ForeColor=fg,FlatStyle=FlatStyle.Flat,TabStop=false};
  toggle.FlatAppearance.BorderSize=0;
  toggle.Click+=delegate{files.Visible=!files.Visible;toggle.Text=files.Visible?"‹":"›";Focus();};
  Action ajustar=delegate{
   int largura=files.ClientSize.Width;
   address.Width=Math.Max(48,largura-address.Left-5);address.Top=Math.Max(1,(nav.Height-address.Height)/2);
   cancelFile.Width=Math.Max(86,TextRenderer.MeasureText("Cancelar",cancelFile.Font).Width+14);
   cancelFile.Left=largura-cancelFile.Width-5;fileStatus.Width=Math.Max(20,cancelFile.Left-9);
   meter.Width=Math.Max(10,largura-8);
   listing.Columns[0].Width=Math.Max(66,listing.ClientSize.Width-listing.Columns[1].Width-listing.Columns[2].Width);
  };
  files.Resize+=delegate{ajustar();};listing.Resize+=delegate{ajustar();};
  tab.Controls.Add(toggle);tab.Controls.Add(files);ajustar();
  if(tab.ClientSize.Width>0&&tab.ClientSize.Width<560){files.Visible=false;toggle.Text="›";}
 }
 RemoteRow SelectedFile(){return listing.SelectedItems.Count==0?null:(RemoteRow)listing.SelectedItems[0].Tag;}
 string NewName(string initial){
  using(var form=new YumobaWindow{Text="SFTP • "+serverTitle,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(400,122),
    MaximizeBox=false,MinimizeBox=false}){
   var field=new TextBox{Text=initial,Left=14,Top=35,Width=370};
   var ok=new Button{Text="Confirmar",DialogResult=DialogResult.OK,Left=266,Top=76,Width=118,Height=32};
   form.Controls.Add(new Label{Text="Nome em "+folder,AutoEllipsis=true,UseMnemonic=false,Left=14,Top=9,Width=370});
   form.Controls.Add(field);form.Controls.Add(ok);form.AcceptButton=ok;Noite.Aplicar(form);
   if(form.ShowDialog(this)!=DialogResult.OK)return null;
   if(!ValidRemoteName(field.Text)||listing.Items.Cast<ListViewItem>().Any(x=>((RemoteRow)x.Tag).Name==field.Text))
    throw new Exception("Escolha um nome válido e livre.");
   return JoinFile(folder,field.Text);
  }
 }
 void ChangeName(bool create){
  if(folder==null)return;var row=SelectedFile();
  if(!create&&row==null){fileStatus.Text="Selecione um item.";return;}
  var target=NewName(create?"":row.Name);
  if(target!=null)StartFile(create?"mkdir":"rename",create?target:JoinFile(folder,row.Name),target);
 }
 void UploadFile(string path){
  if(folder==null||fileBusy)return;
  if(path==null)using(var f=new OpenFileDialog{Title="Enviar para "+serverTitle,Multiselect=false}){
   if(f.ShowDialog(this)!=DialogResult.OK)return;path=f.FileName;
  }
  if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new Exception("Selecione um arquivo local comum.");
  string target=NewName(Path.GetFileName(path));
  if(target!=null)StartFile("put",target,path);
 }
 void DownloadFile(){
  var row=SelectedFile();
  if(row==null||!row.Regular){fileStatus.Text="Selecione um arquivo comum.";return;}
  using(var f=new SaveFileDialog{Title="Baixar de "+serverTitle+" • escolha um nome livre",FileName=LocalSuggestion(row.Name),OverwritePrompt=false}){
   if(f.ShowDialog(this)!=DialogResult.OK)return;
   if(File.Exists(f.FileName))throw new IOException("Esse arquivo já existe. Escolha um nome livre.");
   StartFile("get",JoinFile(folder,row.Name),f.FileName);
  }
 }
 internal void ShowFiles(){

  if(files==null)throw new InvalidOperationException("Ative o navegador SFTP em Terminal no perfil SSH e reconecte.");
  if(files.IsDisposed)return;
  files.Visible=true;
  var toggle=files.Parent.Controls["ToggleSFTP"];
  if(toggle!=null)toggle.Text="‹";
  if(!fileBusy&&conectado)StartFile("list",folder??".",null);
  listing.Focus();
 }
 internal void ReativarAba(){
  if(fim||IsDisposed)return;
  if(Visible){Medir();PaintGrid();}
  if(files!=null&&!files.IsDisposed&&!fileBusy&&conectado)StartFile("list",folder??".",null);
 }
 void StartFile(string kind,string path,string other){
  if(fileBusy||!conectado||fim)return;
  fileBusy=true;cancelled=false;cancelFile.Enabled=true;
  fileStatus.Text="Processando…";meter.Value=0;
  jobs.Enqueue(new FileJob{Kind=kind,Path=path,Other=other,Folder=folder});
 }
 void FileUI(Action action){
  if(fim||IsDisposed||!IsHandleCreated)return;
  try{BeginInvoke((Action)delegate{if(!fim&&!IsDisposed&&files!=null&&!files.IsDisposed)action();});}catch(InvalidOperationException){}
 }
 void FileDone(string text){
  fileBusy=false;meter.Value=0;cancelFile.Enabled=false;address.Text=folder??".";fileStatus.Text=text;SeguirPasta();
 }
 void RenderFiles(string path,List<RemoteRow> rows,string message){
  listing.BeginUpdate();
  try{
   listing.Items.Clear();folder=path;
   foreach(var r in rows.OrderByDescending(x=>x.Folder).ThenBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase)){
    string icon=r.Folder?"folder":((r.Mode&61440)==40960?"link":FileIconKey(r.Name));
    var item=new ListViewItem(new[]{r.Name,
      !r.Folder&&r.Size.HasValue?SizeLabel(r.Size.Value):"",r.Mode==0?"—":Convert.ToString((int)r.Mode&4095,8).PadLeft(4,'0')}){ImageKey=icon};
    item.Tag=r;item.ToolTipText=r.Name;
    if(r.Folder)item.ForeColor=Color.FromArgb(110,228,239);
    listing.Items.Add(item);
   }
  }finally{listing.EndUpdate();}
  FileDone(message??(rows.Count+" itens"));
 }
 void SftpCheck(long rc){
  if(rc>=0)return;
  uint code=fs==Z?0:libssh2_sftp_last_error(fs);
  throw new IOException(code==2?"Caminho inexistente.":code==3?"Permissão negada.":code==4?"Operação recusada. Confira o nome.":"SFTP indisponível. Use ↻ para tentar novamente.");
 }
 void ReportFile(long n,ulong? size){
  if(unchecked(Environment.TickCount-progressTime)<140)return;progressTime=Environment.TickCount;
  FileUI(delegate{
   meter.Value=size.GetValueOrDefault()==0?0:(int)Math.Min(100,100.0*n/size.Value);
   fileStatus.Text=SizeLabel((ulong)n)+(size.HasValue?" / "+SizeLabel(size.Value):"");
  });
 }
 IEnumerable<int> RunFiles(IntPtr session,FileJob job){
  if(fs==Z){
   while((fs=libssh2_sftp_init(session))==Z){
    if(libssh2_session_last_errno(session)!=-37)throw new IOException("SFTP não autorizado ou indisponível.");
    yield return 0;
   }
  }
  int rc;string msg=null;
  byte[] path=pathUtf.GetBytes(job.Path);
  if(job.Kind=="mkdir"||job.Kind=="rename"){
   if(cancelled)throw new OperationCanceledException();
   byte[] target=pathUtf.GetBytes(job.Other);
   while((rc=job.Kind=="mkdir"?libssh2_sftp_mkdir_ex(fs,path,path.Length,488):
     libssh2_sftp_rename_ex(fs,path,path.Length,target,target.Length,0))==-37)yield return 0;
   SftpCheck(rc);msg="Alteração concluída.";
  }
  if(job.Kind=="get"||job.Kind=="put"){
   bool upload=job.Kind=="put";ulong? size=null;
   if(!upload){
    SftpInfo attr;
    while((rc=libssh2_sftp_stat_ex(fs,path,path.Length,1,out attr))==-37)yield return 0;
    SftpCheck(rc);
    if((attr.mode&61440)!=32768)throw new IOException("Selecione um arquivo comum.");
    if((attr.flags&1)!=0)size=attr.size;
   }
   var tmp=".yumoba-"+Guid.NewGuid().ToString("N")+".part";
   var remote=upload?pathUtf.GetBytes(JoinFile(job.Folder,tmp)):path;
   string local=upload?job.Other:Path.Combine(Path.GetDirectoryName(job.Other),tmp);
   bool created=false;
   try{
    using(var stream=new FileStream(local,upload?FileMode.Open:FileMode.CreateNew,upload?FileAccess.Read:FileAccess.Write,upload?FileShare.Read:FileShare.None)){
     created=!upload;
     if(upload)size=(ulong)stream.Length;
     while((handle=libssh2_sftp_open_ex(fs,remote,remote.Length,upload?42u:1u,384,0))==Z){
      if(libssh2_session_last_errno(session)!=-37)SftpCheck(-1);
      yield return 0;
     }
     if(upload)toRemove=remote;
     long offset=0;byte[] buf=new byte[32768];
     while(true){
      if(cancelled)throw new OperationCanceledException();
      if(upload){
       int left=stream.Read(buf,0,buf.Length);if(left==0)break;
       while(left>0){
        long n;
        while((n=libssh2_sftp_write(handle,buf,(UIntPtr)(uint)left))==-37||n==0)yield return 0;
        SftpCheck(n);left-=(int)n;offset+=n;if(left>0)Buffer.BlockCopy(buf,(int)n,buf,0,left);
       }
      }else{
       long n;
       while((n=libssh2_sftp_read(handle,buf,(UIntPtr)(uint)buf.Length))==-37)yield return 0;
       SftpCheck(n);if(n==0)break;
       stream.Write(buf,0,(int)n);offset+=n;
      }
      ReportFile(offset,size);yield return 1;
     }
     if(size.HasValue&&(ulong)offset!=size.Value)throw new IOException("Tamanho alterado durante a transferência.");
    }
    while((rc=libssh2_sftp_close_handle(handle))==-37)yield return 0;
    handle=Z;SftpCheck(rc);
    if(cancelled)throw new OperationCanceledException();
    if(upload){
     while((rc=libssh2_sftp_rename_ex(fs,remote,remote.Length,path,path.Length,0))==-37)yield return 0;
     SftpCheck(rc);toRemove=null;msg="Envio concluído.";
    }else{
     File.Move(local,job.Other);created=false;
     FileUI(()=>FileDone("Download concluído."));yield break;
    }
   }finally{if(created)try{File.Delete(local);}catch(IOException){}}
  }
  path=pathUtf.GetBytes(job.Kind=="list"?job.Path:job.Folder);
  var bufName=new byte[8192];
  while((rc=libssh2_sftp_symlink_ex(fs,path,path.Length,bufName,bufName.Length,2))==-37)yield return 0;
  SftpCheck(rc);string canonical=pathUtf.GetString(bufName,0,rc);
  if(!canonical.StartsWith("/")||canonical.Any(char.IsControl))throw new IOException("Caminho inválido.");
  path=pathUtf.GetBytes(canonical);
  while((handle=libssh2_sftp_open_ex(fs,path,path.Length,0,0,1))==Z){
   if(libssh2_session_last_errno(session)!=-37)SftpCheck(-1);
   yield return 0;
  }
  var result=new List<RemoteRow>();
  while(true){
   if(cancelled)throw new OperationCanceledException();
   SftpInfo info;
   while((rc=libssh2_sftp_readdir_ex(handle,bufName,(UIntPtr)(uint)bufName.Length,Z,UIntPtr.Zero,out info))==-37)yield return 0;
   SftpCheck(rc);if(rc==0)break;
   string name;
   try{name=pathUtf.GetString(bufName,0,rc);}catch(DecoderFallbackException){continue;}
   if(!ValidRemoteName(name))continue;
   if(result.Count>=10000)throw new IOException("Limite de 10.000 itens. Abra uma subpasta.");
   result.Add(new RemoteRow{Name=name,Mode=info.mode,Size=(info.flags&1)==0?(ulong?)null:info.size});
   if(result.Count%64==0)yield return 1;
  }
  while((rc=libssh2_sftp_close_handle(handle))==-37)yield return 0;
  handle=Z;SftpCheck(rc);FileUI(()=>RenderFiles(canonical,result,msg));
 }
 string operacaoLog;
 void PumpFiles(IntPtr session){
  if(files==null)return;
  try{
   if(closingFiles){
    if(handle!=Z){if(libssh2_sftp_close_handle(handle)==-37)return;handle=Z;}
    if(toRemove!=null){if(libssh2_sftp_unlink_ex(fs,toRemove,toRemove.Length)==-37)return;toRemove=null;}
    closingFiles=false;var reason=problem;FileUI(()=>FileDone(reason));return;
   }
   if(steps==null){
    FileJob job;if(!jobs.TryDequeue(out job))return;
    operacaoLog=job.Kind=="get"?"Download":job.Kind=="put"?"Upload":job.Kind=="mkdir"?"Criar pasta":job.Kind=="rename"?"Renomear":"Listagem";
    RegistroLocal.Gravar("SFTP",operacaoLog=="Listagem"?"Debug":"Info",operacaoLog+" iniciado",origemSalto);
    steps=RunFiles(session,job).GetEnumerator();stepTime=Environment.TickCount;
   }
   for(int i=0;i<4;i++){
    if(!steps.MoveNext()){RegistroLocal.Gravar("SFTP",operacaoLog=="Listagem"?"Debug":"Info",operacaoLog+" concluído",origemSalto);operacaoLog=null;steps.Dispose();steps=null;return;}
    if(steps.Current==0){
     if(unchecked(Environment.TickCount-stepTime)>30000){stepTime=Environment.TickCount;FileUI(()=>fileStatus.Text="Aguardando o servidor SFTP…");}
     return;
    }
    stepTime=Environment.TickCount;
   }
  }catch(Exception ex){
   if(steps!=null)try{steps.Dispose();}catch(IOException){}steps=null;
   RegistroLocal.Gravar("SFTP",ex is OperationCanceledException?"Aviso":"Erro",operacaoLog+" "+ex.GetType().Name,origemSalto);operacaoLog=null;
   problem=ex is OperationCanceledException?"Operação cancelada.":ex is IOException?ex.Message:"SFTP indisponível. Confira o servidor.";
   closingFiles=true;
  }
 }
 void EndFiles(){
  if(operacaoLog!=null)RegistroLocal.Gravar("SFTP","Aviso",operacaoLog+" interrompido",origemSalto);
  try{if(steps!=null)steps.Dispose();}catch(Exception){}
  if(fs!=Z)try{libssh2_sftp_shutdown(fs);}catch(Exception){}
  FileUI(()=>FileDone("Sessão encerrada."));
 }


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
 int col=Math.Min(1024,Math.Max(8,(ClientSize.Width-6)/celula));
 int lin=Math.Min(512,Math.Max(2,(ClientSize.Height-4)/Math.Max(Font.Height+1,1)));
 int valor=(col<<16)|lin;if(valor!=geometria){mudou=Environment.TickCount;geometria=valor;ResizeGrid(col,lin);PaintGrid();}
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
 string t=PrepararColagem(Clipboard.GetText(TextDataFormat.UnicodeText),n=>YumobaMessage.Show(this,
 "Colar "+n+" linha(s) no terminal? Quebras internas podem executar comandos. Tabulações podem acionar o preenchimento automático.",
 "Confirmar colagem",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes);
 if(t.Length!=0){
  if(t.Contains("\r")&&t.Split('\r').Any(PareceSSH))throw new InvalidOperationException("Cole um único comando SSH por vez para conectar o SFTP e o monitor ao destino.");
  EntradaSSH(t);ResumeInput();
 }if(t.Length!=0&&conectado)fila.Enqueue(Encoding.UTF8.GetBytes(t));
 Focus();
 }
  // Encaminhamento X11 opcional. Todos os acessos à libssh2 usam a thread da sessão.
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
 internal delegate void EntradaX(IntPtr s,IntPtr canal,IntPtr host,int porta,IntPtr contexto);
 [DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)]
 internal static extern IntPtr libssh2_session_callback_set2(IntPtr s,int tipo,EntradaX callback);
 [DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)]
 static extern int libssh2_channel_x11_req_ex(IntPtr c,int unico,string protocolo,string cookie,int tela);
 internal sealed class TelaX : IDisposable {
  internal const string Protocolo="MIT-MAGIC-COOKIE-1";
  static readonly object travaServidor=new object();

  static readonly List<Servidor> ativos=new List<Servidor>();
  static volatile string resumo="X11 • parado";
  internal static string Estado {get{return resumo;}}
  static TelaX(){AppDomain.CurrentDomain.ProcessExit+=delegate{lock(travaServidor)foreach(var item in ativos.ToArray())item.Dispose();};}
  Servidor servidor;
  readonly byte[] remoto=new byte[16];
  byte[] local;
  readonly int porta;
  readonly EntradaX callback;
  readonly List<Janela> janelas=new List<Janela>();
  internal static int Numero(string display){
   var m=Regex.Match(display??"",@"^(?:localhost|127\.0\.0\.1)?:(\d{1,3})(?:\.0)?\z");
   if(!m.Success)throw new IOException("X11 precisa de DISPLAY local, por exemplo 127.0.0.1:0.");
   return int.Parse(m.Groups[1].Value);
  }
  static bool TryNumero(string display,out int numero){try{numero=Numero(display);return true;}catch{numero=0;return false;}}
  static int U16(BinaryReader f){return (f.ReadByte()<<8)|f.ReadByte();}
  static byte[] Campo(BinaryReader f){int n=U16(f);var b=f.ReadBytes(n);if(b.Length!=n)throw new EndOfStreamException();return b;}
  internal static byte[] Autorizacao(Stream stream,int display){
   using(var f=new BinaryReader(stream)){
    while(stream.Position<stream.Length){
     int familia=U16(f);byte[] endereco=Campo(f);
     string nome=Encoding.ASCII.GetString(endereco);
     bool ok=(familia==0&&endereco.SequenceEqual(new byte[]{127,0,0,1}))||
      (familia==256&&(nome.Length==0||String.Equals(nome,Environment.MachineName,StringComparison.OrdinalIgnoreCase)||nome=="localhost"));
     var numero=Encoding.ASCII.GetString(Campo(f));var protocolo=Encoding.ASCII.GetString(Campo(f));var chave=Campo(f);
     if(ok&&numero==display.ToString()&&protocolo==Protocolo&&chave.Length==16)return chave;
     Array.Clear(chave,0,chave.Length);
    }
   }
   throw new IOException("Não há autorização MIT-MAGIC-COOKIE-1 para o display local.");
  }
  static void U16(BinaryWriter w,int n){w.Write((byte)(n>>8));w.Write((byte)n);}
  static void Campo(BinaryWriter w,byte[] b){U16(w,b.Length);w.Write(b);}
  internal static void GravarAutorizacao(string path,int display,byte[] cookie){
   using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read))
   using(var w=new BinaryWriter(f)){
    U16(w,0);Campo(w,new byte[]{127,0,0,1});Campo(w,Encoding.ASCII.GetBytes(display.ToString()));
    Campo(w,Encoding.ASCII.GetBytes(Protocolo));Campo(w,cookie);
   }
  }
  static string EncontrarServidor(){
   var candidatos=new List<string>();
   foreach(var raiz in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs")})
    if(!String.IsNullOrWhiteSpace(raiz))candidatos.Add(Path.Combine(raiz,"VcXsrv","vcxsrv.exe"));
   return candidatos.FirstOrDefault(File.Exists);
  }
  internal static bool Instalado {get{return EncontrarServidor()!=null;}}
  internal const string Download="https://github.com/marchaesen/vcxsrv/releases/latest";
  static System.Net.IPEndPoint[] Portas(){return System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();}
  internal static bool SomenteLocal(System.Net.IPEndPoint[] lista,int portaX){
   var itens=lista.Where(e=>e.Port==portaX);
   return itens.Any(e=>e.Address.Equals(System.Net.IPAddress.Loopback))&&itens.All(e=>System.Net.IPAddress.IsLoopback(e.Address));
  }
  [DllImport("iphlpapi.dll")]
  static extern uint GetExtendedTcpTable(IntPtr buffer,ref int length,bool sort,int family,int table,int reserved);
  static bool Dono(int port,int pid){
   int length=0;GetExtendedTcpTable(IntPtr.Zero,ref length,false,2,3,0);
   if(length<4)return false;
   var ptr=Marshal.AllocHGlobal(length);
   try{
    if(GetExtendedTcpTable(ptr,ref length,false,2,3,0)!=0)return false;
    int count=Marshal.ReadInt32(ptr);
    for(int i=0;i<count&&i<(length-4)/24;i++){
     int row=4+i*24;
     if(Marshal.ReadInt32(ptr,row+4)==0x0100007f&&Marshal.ReadByte(ptr,row+8)*256+Marshal.ReadByte(ptr,row+9)==port)
      return Marshal.ReadInt32(ptr,row+20)==pid;
    }
    return false;
   }finally{Marshal.FreeHGlobal(ptr);}
  }
  internal static void TestarProtocolo(int port,byte[] cookie){
   using(var tcp=new System.Net.Sockets.TcpClient()){
    tcp.ReceiveTimeout=2000;tcp.SendTimeout=2000;
    var ar=tcp.BeginConnect(System.Net.IPAddress.Loopback,port,null,null);
    using(var ev=ar.AsyncWaitHandle){if(!ev.WaitOne(1800))throw new IOException("Tempo esgotado ao conectar ao display.");tcp.EndConnect(ar);}
    var dados=new byte[48];dados[0]=108;dados[2]=11;dados[6]=18;dados[8]=16;
    Encoding.ASCII.GetBytes(Protocolo).CopyTo(dados,12);cookie.CopyTo(dados,32);
    using(var stream=tcp.GetStream()){
     try{stream.Write(dados,0,48);}finally{Array.Clear(dados,0,48);}
     var br=new BinaryReader(stream);
     if(br.ReadByte()!=1)throw new IOException("O servidor X recusou a autenticação.");
     br.ReadByte();
     if(br.ReadUInt16()!=11||br.ReadUInt16()!=0||br.ReadUInt16()<8||br.ReadBytes(32).Length!=32)
      throw new IOException("Resposta X11 inválida.");
    }
   }
  }
  static void Atualizar(){
   if(ativos.Any(x=>x.Ocupado&&!x.Vivo)){resumo="X11 • falha";return;}
   int n=ativos.Count(x=>x.Ocupado);
   resumo=ativos.Count==0?"X11 • parado":n==0?"X11 • pronto":"X11 • "+n+" ativo"+(n==1?"":"s");
  }
  sealed class Servidor:IDisposable{
   internal int NumeroX;
   internal int Porta{get{return 6000+NumeroX;}}
   internal bool Ocupado;
   internal byte[] Chave=new byte[16];
   internal System.Diagnostics.Process Processo;
   string arquivo;
   internal bool Vivo{get{return Processo!=null&&!Processo.HasExited;}}
   internal void Verificar(){
    if(!Vivo||!SomenteLocal(Portas(),Porta)||!Dono(Porta,Processo.Id))throw new IOException("Display X11 indisponível ou sem escuta exclusiva em 127.0.0.1.");
   }
   internal void Abrir(){
    var exe=EncontrarServidor();
    if(exe==null)throw new IOException("VcXsrv ausente. Use Obter VcXsrv na central X11 e instale uma versão compatível com escuta local.");
    var portas=Portas();
    for(NumeroX=0;NumeroX<64;NumeroX++)if(!portas.Any(e=>e.Port==Porta)&&!ativos.Any(a=>a.NumeroX==NumeroX))break;
    if(NumeroX==64)throw new IOException("Não há display X11 livre.");
    var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Yumoba","v6","x11");
    Directory.CreateDirectory(dir);
    arquivo=Path.Combine(dir,Guid.NewGuid().ToString("N")+".Xauthority");
    using(var rng=RandomNumberGenerator.Create())rng.GetBytes(Chave);
    GravarAutorizacao(arquivo,NumeroX,Chave);
    Processo=System.Diagnostics.Process.Start(new ProcessStartInfo{FileName=exe,Arguments=":"+NumeroX+" -multiwindow -auth \""+arquivo+"\" -listen tcp -nolisten inet6 -noclipboard",UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe)});
    var limite=Stopwatch.StartNew();
    while(limite.ElapsedMilliseconds<5500){
     if(!Vivo)throw new IOException("VcXsrv encerrou durante a inicialização.");
     if(Portas().Any(e=>e.Port==Porta)){Verificar();TestarProtocolo(Porta,Chave);return;}
     System.Threading.Thread.Sleep(100);
    }
    throw new IOException("O servidor X não abriu o display no prazo.");
   }
   public void Dispose(){
    lock(travaServidor){
     if(Processo!=null){
      try{if(Vivo){Processo.Kill();Processo.WaitForExit(2000);}}catch(Exception e){RegistroLocal.Gravar("Sistema","Aviso","X11 ao encerrar "+e.GetType().Name,"");}
      Processo.Dispose();Processo=null;
     }
     if(arquivo!=null)try{File.Delete(arquivo);}catch(IOException){}catch(UnauthorizedAccessException){}
     Array.Clear(Chave,0,Chave.Length);ativos.Remove(this);Atualizar();
    }
   }
  }
  static Servidor Obter(bool ocupar){
   lock(travaServidor){
    foreach(var morto in ativos.Where(x=>!x.Vivo&&!x.Ocupado).ToArray())morto.Dispose();
    var item=ativos.FirstOrDefault(x=>!x.Ocupado);
    if(item==null){
     item=new Servidor();
     try{item.Abrir();ativos.Add(item);}catch{item.Dispose();throw;}
    }else{try{item.Verificar();}catch{item.Dispose();throw;}}
    item.Ocupado=ocupar;Atualizar();return item;
   }
  }
  internal static string Gerenciar(int acao){
   lock(travaServidor){
    if(acao==2){
     foreach(var a in ativos.Where(x=>!x.Ocupado).ToArray())a.Dispose();
     return ativos.Count==0?"Servidor parado.":"Há sessões X11 em uso. Encerre as respectivas abas SSH para liberar os displays.";
    }
    if(acao==1){
     bool temporario=ativos.Count==0;
     var alvo=temporario?Obter(false):ativos.First();
     try{alvo.Verificar();TestarProtocolo(alvo.Porta,alvo.Chave);
      return "Teste local aprovado no display :"+alvo.NumeroX+". Protocolo X11 e autenticação confirmados."+(temporario?" O servidor de teste foi encerrado.":"");
     }finally{if(temporario)alvo.Dispose();}
    }
    var pronto=Obter(false);return "Display :"+pronto.NumeroX+" pronto para a próxima sessão SSH com X11.";
   }
  }
  internal static void Limpar(){
   if(!System.Threading.Monitor.TryEnter(travaServidor))return;
   try{foreach(var a in ativos.Where(x=>!x.Vivo&&!x.Ocupado).ToArray())a.Dispose();Atualizar();}finally{System.Threading.Monitor.Exit(travaServidor);}
  }
  internal TelaX(){
   using(var rng=RandomNumberGenerator.Create())rng.GetBytes(remoto);
   callback=Receber;
   servidor=Obter(true);porta=servidor.Porta;local=servidor.Chave;
  }
  internal void Iniciar(IntPtr sessao,IntPtr canal){
   Ok(libssh2_channel_x11_req_ex(canal,0,Protocolo,BitConverter.ToString(remoto).Replace("-",""),0),"Servidor recusou X11. Confira X11Forwarding e xauth");
   libssh2_session_callback_set2(sessao,4,callback);
  }
  void Receber(IntPtr s,IntPtr canal,IntPtr host,int port,IntPtr contexto){
   if(canal!=Z)janelas.Add(new Janela{canal=canal,fechar=janelas.Count>=8});
  }
  // Verificar a autorização temporária antes de conectar ao display ou copiar seu segredo.
  internal static bool Autorizar(byte[] dados,byte[] esperado,byte[] substituto){
   if(dados.Length<48||esperado.Length!=16||substituto.Length!=16)return false;
   bool le=dados[0]==108;
   if(!le&&dados[0]!=66)return false;
   Func<int,int> n=i=>le?dados[i]+256*dados[i+1]:256*dados[i]+dados[i+1];
   if(n(2)!=11||n(4)!=0||n(6)!=18||n(8)!=16||Encoding.ASCII.GetString(dados,12,18)!=Protocolo)return false;
   int diff=0;for(int i=0;i<16;i++)diff|=dados[32+i]^esperado[i];
   if(diff!=0)return false;
   Buffer.BlockCopy(substituto,0,dados,32,16);return true;
  }
  sealed class Janela : IDisposable {
   internal IntPtr canal;
   internal bool fechar;
   System.Net.Sockets.Socket socket;
   readonly byte[] entrada=new byte[32768];
   byte[] saida;
   int inicio,tamanho;
   readonly Stopwatch prazo=Stopwatch.StartNew();
   internal void Passo(TelaX x){
    if(libssh2_channel_eof(canal)!=0){fechar=true;return;}
    if(socket==null&&prazo.ElapsedMilliseconds>10000){fechar=true;return;}
    if(inicio==tamanho||socket==null){
     if(inicio==tamanho)inicio=tamanho=0;
     byte[] buf=socket==null?new byte[48-tamanho]:entrada;
     long l=libssh2_channel_read_ex(canal,0,buf,buf.Length);
     if(l<0&&l!=-37){fechar=true;return;}
     if(l>0){
      if(socket==null)Buffer.BlockCopy(buf,0,entrada,tamanho,(int)l);
      tamanho+=(int)l;
     }
    }
    if(socket==null){
     if(tamanho<48)return;
     if(!Autorizar(entrada,x.remoto,x.local)){fechar=true;return;}
     socket=new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork,System.Net.Sockets.SocketType.Stream,System.Net.Sockets.ProtocolType.Tcp);
     x.servidor.Verificar();
     socket.Connect(System.Net.IPAddress.Loopback,x.porta);socket.Blocking=false;socket.NoDelay=true;
    }
    if(tamanho>inicio&&socket.Poll(0,System.Net.Sockets.SelectMode.SelectWrite)){
     inicio+=socket.Send(entrada,inicio,tamanho-inicio,System.Net.Sockets.SocketFlags.None);
     if(inicio==tamanho)Array.Clear(entrada,0,tamanho);
    }
    if(saida==null&&socket.Poll(0,System.Net.Sockets.SelectMode.SelectRead)){
     byte[] b=new byte[32768];int l=socket.Receive(b);
     if(l==0){fechar=true;return;}saida=b.Take(l).ToArray();
    }
    if(saida!=null){
     long k=libssh2_channel_write_ex(canal,0,saida,saida.Length);
     if(k>0)saida=k==saida.Length?null:saida.Skip((int)k).ToArray();else if(k<0&&k!=-37)fechar=true;
    }
   }
   public void Dispose(){if(socket!=null)socket.Dispose();Array.Clear(entrada,0,entrada.Length);}
  }
  internal void Bombear(){
   for(int i=janelas.Count-1;i>=0;i--){
    var j=janelas[i];
    if(!j.fechar)try{j.Passo(this);}catch(System.Net.Sockets.SocketException){j.fechar=true;}catch(IOException){j.fechar=true;}
    if(j.fechar&&libssh2_channel_free(j.canal)!=-37){j.Dispose();janelas.RemoveAt(i);}
   }
  }
  public void Dispose(){
   foreach(var j in janelas)j.Dispose();
   janelas.Clear();servidor.Dispose();Array.Clear(remoto,0,remoto.Length);GC.KeepAlive(callback);
  }
 }


 internal Action<string> FimSSH;
 internal volatile bool EmSalto;
 internal Action AoConectar;
 internal bool Inativa, SessaoAberta;
 long saidaManualAte;
 internal bool InatividadeRemota(){
  string final=Text;
  return Regex.IsMatch(final.Substring(Math.Max(0,final.Length-768)),@"timed\s+out\s+waiting\s+for\s+input|auto[- ]?logout|idle timeout|inactivity timeout|tempo limite de inatividade",RegexOptions.IgnoreCase);
 }
 internal bool OferecerRetomada(){
  return Inativa||InatividadeRemota()||(SessaoAberta&&Stopwatch.GetTimestamp()>saidaManualAte);
 }
 internal static bool AtingiuLimite(long ms,bool atividade){return !atividade&&ms>=30L*60*1000;}
 internal Action FecharEncerrada,ReiniciarEncerrada,SalvarEncerrada;
 internal string SaidaEncerrada;
 internal bool TeclaEncerrada(Keys tecla){
  if(SaidaEncerrada==null)return false;
  if(tecla==(Keys.Shift|Keys.R)||tecla==(Keys.Shift|Keys.Q))tecla&=Keys.KeyCode;
  Action acao=(tecla==Keys.Q||tecla==Keys.Enter)?FecharEncerrada:tecla==Keys.R?ReiniciarEncerrada:tecla==Keys.S?SalvarEncerrada:null;
  if(acao==null)return false;
  UI.Tentar(acao);return true;
 }
 internal void SalvarSaida(string caminho){
  File.WriteAllText(caminho,SaidaEncerrada,new UTF8Encoding(false));
 }
 void EscolherSaida(){
  using(var dlg=new SaveFileDialog{Title="Salvar saída do terminal • confira se há dados sensíveis",Filter="Texto UTF-8 (*.txt)|*.txt",DefaultExt="txt",AddExtension=true,OverwritePrompt=true,FileName="terminal-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt"}){
   if(dlg.ShowDialog(this)==DialogResult.OK)SalvarSaida(dlg.FileName);
  }
  if(!IsDisposed)Focus();
 }
 internal void MostrarFim(Action fechar,Action reiniciar,bool salto){
  if(IsDisposed||Parent==null||SaidaEncerrada!=null)return;
  SaidaEncerrada=Text;
  FecharEncerrada=fechar;ReiniciarEncerrada=reiniciar;SalvarEncerrada=EscolherSaida;
  if(files!=null)files.Enabled=false;
  var faixa=new Panel{Name="FimTerminal",Dock=DockStyle.Bottom,Height=81,BackColor=UI.Area};
  var mensagem=UI.TextoEm(faixa,Inativa?"Sessão encerrada após 30 minutos de inatividade":InatividadeRemota()?"O servidor encerrou a sessão por inatividade":"Sessão SSH encerrada",12,4,490,26,true);
  mensagem.TextAlign=ContentAlignment.MiddleLeft;mensagem.ForeColor=UI.Ouro;
  var voltar=UI.Btn(faixa,salto?"Q · Voltar":"Q · Fechar aba",12,36,153,33,fechar);
  var abrir=UI.Btn(faixa,"R · Reconectar",173,36,145,33,reiniciar,true);
  var salvar=UI.Btn(faixa,"S · Salvar saída",326,36,145,33,EscolherSaida);
  foreach(var botao in new[]{voltar,abrir,salvar})botao.TabStop=false;
  faixa.Resize+=delegate{
   int w=Math.Max(1,(faixa.Width-40)/3);
   mensagem.Width=Math.Max(1,faixa.Width-24);
   mensagem.Height=faixa.Width<400?44:26;
   int topo=mensagem.Bottom+6;
   bool estreita=faixa.Width<420;
   int i=0;
   foreach(var b in new[]{voltar,abrir,salvar}){
    b.SetBounds(estreita?12:12+i*(w+8),estreita?topo+i*35:topo,estreita?Math.Max(1,faixa.Width-24):w,31);i++;
   }
   faixa.Height=salvar.Bottom+10;
  };
  Parent.Controls.Add(faixa);faixa.SendToBack();
  if(Visible&&FindForm()==Form.ActiveForm&&Parent.ContainsFocus)Focus();
 }
 internal Action<Perfil> Salto;
 // O terminal mantém somente um possível comando SSH iniciado nesta linha.
 // Qualquer outra entrada é descartada pelo reconhecedor até o próximo Enter.
 string comandoLocal="";
 int colunaLocal;
 bool navegou,esperandoEco;
 int pedidoHistorico;

 internal void ReiniciarLinha(){
  comandoLocal="";colunaLocal=0;navegou=false;
 }
 internal void EntradaSSH(string parte){
  if(!conectado||Salto==null||comandoLocal==null)return;
  if(parte.Length>1024||parte.Any(Char.IsControl)){comandoLocal=null;return;}
  var v=comandoLocal.Insert(colunaLocal,parte);
  string inicio=v.TrimStart();
  if(v.Length<=1024&&("ssh ".StartsWith(inicio,StringComparison.Ordinal)||inicio.StartsWith("ssh ",StringComparison.Ordinal))){
   comandoLocal=v;colunaLocal+=parte.Length;
  }else comandoLocal=null;
 }
 void EdicaoSSH(Keys k){
  if(k==Keys.Up||k==Keys.Down||k==Keys.Tab){
   navegou=true;pedidoHistorico=Environment.TickCount;comandoLocal=null;return;
  }
  if(comandoLocal==null)return;
  switch(k){
   case Keys.Left:colunaLocal=Math.Max(0,colunaLocal-1);break;
   case Keys.Right:colunaLocal=Math.Min(comandoLocal.Length,colunaLocal+1);break;
   case Keys.Home:colunaLocal=0;break;
   case Keys.End:colunaLocal=comandoLocal.Length;break;
   case Keys.Back:if(colunaLocal>0)comandoLocal=comandoLocal.Remove(--colunaLocal,1);break;
   case Keys.Delete:if(colunaLocal<comandoLocal.Length)comandoLocal=comandoLocal.Remove(colunaLocal,1);break;
   case Keys.Escape:comandoLocal=null;break;
  }
 }
 string ultimaPasta,pendentePasta;
 bool coletandoOsc;
 readonly StringBuilder oscPasta=new StringBuilder();
 internal static Perfil DestinoSSH(string linha,string usuario){
  if(String.IsNullOrEmpty(linha)||linha.Length>4096)return null;
  var m=Regex.Match(linha,@"(?:^|[#$>%❯➜])\s*ssh\s+(?<args>[^;&|<>]+)\z");
  if(!m.Success)return null;
  string host=null,user=null,porta=null;
  var args=Regex.Split(m.Groups["args"].Value.Trim(),@"\s+");
  for(int i=0;i<args.Length;i++){
   var arg=args[i];
   if(arg.StartsWith("-p")||arg.StartsWith("-l")){
    string val=arg.Length>2?arg.Substring(2):++i<args.Length?args[i]:"";
    if(val.Length==0)return null;
    if(arg[1]=='p'){if(porta!=null||!Regex.IsMatch(val,@"^[0-9]{1,5}$"))return null;porta=val;}
    else{if(user!=null)return null;user=val;}
   }else{
    if(host!=null||arg.StartsWith("-"))return null;
    var h=Regex.Match(arg,@"^(?:(?<u>[\w.-]+)@)?(?<h>[\w.-]+|\[[a-fA-F0-9:]+\]|[a-fA-F0-9]*:[a-fA-F0-9:]+)$");
    if(!h.Success)return null;
    if(h.Groups["u"].Success){if(user!=null)return null;user=h.Groups["u"].Value;}
    host=h.Groups["h"].Value.Trim('[',']');
   }
  }
  if(String.IsNullOrEmpty(host))return null;
  bool implicito=user==null;
  user=user??usuario;
  var p=new Perfil{Tipo="SSH",Nome=user+"@"+host,Host=host,Usuario=user,Porta=porta??"22",UsuarioImplicito=implicito};
  try{p.Validar();return p;}catch(Exception){return null;}
 }
 internal string LinhaSSH(){
  if(screen.y<0||screen.y>=screen.rows.Count)return "";
  var r=screen.rows[screen.y];
  var texto=new string(r.Select(c=>c.ch=='\0'?' ':c.ch).ToArray()).TrimEnd();
  return normal!=null&&!Regex.IsMatch(texto,@"\[[^\]]+@[^\]]+\][#$]\s+ssh\s")?"":texto;
 }
 internal static bool PareceSSH(string s){return Regex.IsMatch(s,@"(?:^|[#$>%❯➜])\s*ssh(?:\s|$)");}
 internal static string ComandoVisivel(string linha){
  if(linha==null||linha.Length>4096)return null;
  var m=Regex.Match(linha,@"(?:^|[#$>%❯➜])\s*(ssh\s+[^;&|<>\r\n]+)\s*\z");
  if(!m.Success)return null;
  var cmd=m.Groups[1].Value.Trim();
  return DestinoSSH(cmd,"user")!=null?cmd:null;
 }
 void EnterSSH(){
  if(esperandoEco)return;
  if(navegou&&Salto!=null&&normal==null&&unchecked(Environment.TickCount-pedidoHistorico)<1600&&ComandoVisivel(LinhaSSH())==null){
   // Esperar o eco da navegação, sem disparar a conexão externa antes de conhecer o destino.
   esperandoEco=true;
   var tempo=Stopwatch.StartNew();
   var espera=new System.Windows.Forms.Timer{Interval=35};
   espera.Tick+=delegate{
    string texto=LinhaSSH();
    if(!fim&&conectado&&tempo.ElapsedMilliseconds<1100&&ComandoVisivel(texto)==null&&
       (tempo.ElapsedMilliseconds<170||String.IsNullOrWhiteSpace(texto)||Regex.IsMatch(texto,@"[#$>%❯➜]\s*$")))return;
    espera.Dispose();esperandoEco=false;
    if(!fim&&conectado)ExecutarLinhaSSH();
   };
   espera.Start();return;
  }
  ExecutarLinhaSSH();
 }
 void ExecutarLinhaSSH(){
  saidaManualAte=Regex.IsMatch(LinhaSSH(),@"(?:^|[#$>%❯➜])\s*(?:exit|logout)(?:\s+\d+)?\s*$")?Stopwatch.GetTimestamp()+5L*Stopwatch.Frequency:0;
  string local=(comandoLocal??"").Trim();
  // Uma seleção explícita no histórico pode vir de outra sessão do Bash.
  // Aceitar só a linha interativa atual, jamais executar texto recebido espontaneamente.
  if(Salto!=null&&navegou&&(normal==null||Regex.IsMatch(LinhaSSH(),@"\[[^\]]+@[^\]]+\][#$]\s+ssh\s"))){
   string escolhido=ComandoVisivel(LinhaSSH());
   if(escolhido!=null)local=escolhido;
  }
  ReiniciarLinha();
  if(Salto!=null&&(normal==null||Regex.IsMatch(LinhaSSH(),@"\[[^\]]+@[^\]]+\][#$]\s+ssh\s"))&&local.StartsWith("ssh ",StringComparison.Ordinal)){
   var alvo=DestinoSSH(local,loginSalto);
   if(alvo!=null){
    // Não enviar Enter ao catálogo. Limpar só a linha digitada e usar o túnel gerenciado.
    fila.Enqueue(new byte[]{3});

    UI.Tentar(()=>Salto(alvo));return;
   }
   if(!local.Contains(";")&&!local.Contains("|")&&!local.Contains("&")){
    fila.Enqueue(new byte[]{3});
    Escrever("\r\nUse ssh [-p porta] [-l usuário] [usuário@]host para abrir o destino com SFTP e diagnóstico.\r\n");
     return;
   }
  }
  fila.Enqueue(new byte[]{13});
 }
 internal static string PastaOSC(string valor){
  if(valor==null||!valor.StartsWith("7;file://",StringComparison.Ordinal)||valor.Length>4096)return null;
  int barra=valor.IndexOf('/',9);
  if(barra<0)return null;
  string caminho=Uri.UnescapeDataString(valor.Substring(barra));
  if(caminho.Any(Char.IsControl)||caminho.Contains("\\")||caminho.Split('/').Contains(".."))return null;
  return caminho;
 }
 void PastaRecebida(string valor){
  var path=PastaOSC(valor);
  if(path==null||path==ultimaPasta||files==null||!conectado)return;
  ultimaPasta=path;pendentePasta=path;SeguirPasta();
 }
 void SeguirPasta(){
  if(pendentePasta==null||fileBusy||fim||!conectado)return;
  var path=pendentePasta;pendentePasta=null;
  if(folder!=path)StartFile("list",path,null);
 }
 internal const string IntegracaoBash=@"if [[ -n $BASH_VERSION && $PROMPT_COMMAND != *yumoba_pwd* ]]; then yumoba_pwd(){ printf '\033]7;file://%s%s\007' ""$HOSTNAME"" ""$PWD""; }; PROMPT_COMMAND+=(yumoba_pwd); fi";
 void SugerirPasta(){
  if(!conectado||files==null||normal!=null)return;
  if(YumobaMessage.Show(this,"No prompt vazio do Bash, inserir o comando abaixo? Confira e pressione Enter para ativar até sair. Não modifica arquivos.\n\n"+IntegracaoBash,"Seguir pasta no SFTP",MessageBoxButtons.YesNo)==DialogResult.Yes){
   fila.Enqueue(Encoding.UTF8.GetBytes(IntegracaoBash));Focus();
  }
 }


 string loginSalto,origemSalto;
 internal void LoginAtual(string usuario){loginSalto=usuario;}
 bool AbrirSalto(){
 if(!conectado||Salto==null)return false;
 var destino=DestinoSSH(LinhaSSH(),loginSalto);
 using(var f=new YumobaWindow{Text="SSH via "+origemSalto,ClientSize=new Size(480,204),StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false}){
 var label=new Label{Left=14,Top=12,Width=450,Height=40,Text="Conectar nesta aba com diagnóstico e SFTP do destino via "+origemSalto+"? Confira o usuário e o host antes de conectar."};
 var campo=new TextBox{Left=14,Top=56,Width=450,Text=destino==null?"ssh ":"ssh "+(destino.Porta=="22"?"":"-p "+destino.Porta+" ")+destino.Usuario+"@"+(destino.Host.Contains(":")?"["+destino.Host+"]":destino.Host)};
 var dica=new Label{Left=14,Top=85,Width=450,Height=32,Text="Exemplo: ssh -p 22 usuario@servidor. O monitor e o SFTP acompanham o destino."};
 var cx=new CheckBox{Left=14,Top=121,Width=450,Text="Encaminhar X11 para o servidor X local (experimental)"};f.Controls.Add(cx);
 var abrir=new Button{Left=14,Top=160,Width=138,Text="Conectar aqui",DialogResult=DialogResult.Yes};
 var cancelar=new Button{Left=324,Top=160,Width=140,Text="Cancelar",DialogResult=DialogResult.Cancel};
 f.Controls.AddRange(new Control[]{label,campo,dica,abrir,cancelar});f.CancelButton=cancelar;f.AcceptButton=abrir;
 f.Shown+=delegate{campo.Focus();campo.Select(campo.TextLength,0);};
 var escolha=f.ShowDialog(this);

 if(escolha!=DialogResult.Yes)return true;
 destino=DestinoSSH(campo.Text.Trim(),loginSalto);
 if(destino==null||!campo.Text.Trim().StartsWith("ssh ")){YumobaMessage.Show(this,"Use ssh [-p porta] usuario@host.");return true;}
 ReiniciarLinha();
 destino.X11=cx.Checked;UI.Tentar(()=>Salto(destino));return true;
 }
 }
 bool Atalho(Keys k){
 if(k==(Keys.Control|Keys.Shift|Keys.J)&&AbrirSalto())return true;
 if(k==(Keys.Control|Keys.Shift|Keys.C)||k==(Keys.Control|Keys.Insert)||(k==(Keys.Control|Keys.C)&&SelectionLength>0)){
 UI.Tentar(CopiarTexto);return true;
 }
 if(k==(Keys.Control|Keys.V)||k==(Keys.Control|Keys.Shift|Keys.V)||k==(Keys.Shift|Keys.Insert)){
 UI.Tentar(ColarTexto);return true;
 }
 return false;
 }
 protected override bool ProcessCmdKey(ref Message msg, Keys keyData){
 if(TeclaEncerrada(keyData)||Atalho(keyData))return true;
 if(conectado&&(keyData&Keys.Modifiers)==Keys.Control){
 var code=keyData&Keys.KeyCode;
 if(code==Keys.M){EnterSSH();return true;}
 if(code>=Keys.A&&code<=Keys.Z&&code!=Keys.V){if(code==Keys.D)saidaManualAte=Stopwatch.GetTimestamp()+5L*Stopwatch.Frequency;if(code==Keys.C||code==Keys.U)ReiniciarLinha();else {comandoLocal=null;if(code==Keys.R||code==Keys.P||code==Keys.N){navegou=true;pedidoHistorico=Environment.TickCount;}}fila.Enqueue(new byte[]{(byte)(1+(int)code-(int)Keys.A)});return true;}
 }
 return base.ProcessCmdKey(ref msg,keyData);
 }

 public Shell(){
 Dock=DockStyle.Fill;ReadOnly=true;DetectUrls=false;WordWrap=false;ScrollBars=RichTextBoxScrollBars.ForcedVertical;BorderStyle=BorderStyle.None;BackColor=Aparencia.Terminal;ForeColor=Color.WhiteSmoke;Font=Aparencia.Mono(Aparencia.fonte,Aparencia.tamanho);
 Resize+=delegate{Medir();};VisibleChanged+=delegate{Medir();};FontChanged+=delegate{Medir();};
 HideSelection=false;ShortcutsEnabled=false;
 var menuTexto=new ContextMenuStrip();
 var copia=menuTexto.Items.Add("Copiar seleção    Ctrl+Shift+C",null,delegate{UI.Tentar(CopiarTexto);});
 var cola=menuTexto.Items.Add("Colar no terminal    Ctrl+Shift+V",null,delegate{UI.Tentar(ColarTexto);});
 menuTexto.Items.Add("Selecionar tudo",null,delegate{SelectAll();});
 var saltoItem=menuTexto.Items.Add("SSH via este servidor    Ctrl+Shift+J",null,delegate{AbrirSalto();});
 var seguir=menuTexto.Items.Add("Seguir pasta do Bash no SFTP",null,delegate{SugerirPasta();});
 menuTexto.Opening+=delegate{seguir.Enabled=conectado&&files!=null;saltoItem.Enabled=conectado&&Salto!=null;copia.Enabled=SelectionLength>0;cola.Enabled=conectado;};
 ContextMenuStrip=menuTexto;
  Disposed+=delegate{fim=true;menuTexto.Dispose();if(fileTips!=null)fileTips.Dispose();if(fileIcons!=null)fileIcons.Dispose();};
 }
 protected override bool IsInputKey(Keys k){return true;}
 protected override void OnKeyDown(KeyEventArgs e){
 if(TeclaEncerrada(e.KeyData)){e.SuppressKeyPress=true;return;}
 if(esperandoEco){e.SuppressKeyPress=true;return;}
 if(conectado&&e.KeyCode==Keys.Enter){ResumeInput();EnterSSH();e.SuppressKeyPress=true;return;}
 if(e.Control&&(e.KeyCode==Keys.C||e.KeyCode==Keys.U))ReiniciarLinha();
 else EdicaoSSH(e.KeyCode);
 if(Atalho(e.KeyData)){e.SuppressKeyPress=true;return;}
 if(!conectado)return;
 string t=null;
 switch(e.KeyCode){case Keys.Up:t="\x1b[A";break;case Keys.Down:t="\x1b[B";break;case Keys.Left:t="\x1b[D";break;case Keys.Right:t="\x1b[C";break;case Keys.Delete:t="\x1b[3~";break;case Keys.Home:t="\x1b[H";break;case Keys.End:t="\x1b[F";break;case Keys.Back:t=CtrlH?"\b":"\x7f";break;case Keys.Tab:t="\t";break;case Keys.Enter:t="\r";break;case Keys.Escape:t="\x1b";break;case Keys.C:if(e.Control)t="\x03";break;}
 if(t!=null){if(applicationKeys&&t.Length==3&&t[1]=='[')t="\x1bO"+t[2];ResumeInput();if(t.Length>0)fila.Enqueue(Encoding.UTF8.GetBytes(t));e.SuppressKeyPress=true;}
 }
 protected override void OnKeyPress(KeyPressEventArgs e){if(conectado&&!esperandoEco){if(e.KeyChar==13){EnterSSH();e.Handled=true;return;}EntradaSSH(e.KeyChar.ToString());ResumeInput();fila.Enqueue(Encoding.UTF8.GetBytes(new[]{e.KeyChar}));}e.Handled=true;}

 public bool CtrlH;
 struct Cell {
  public char ch; public int style;
  public Cell(char c,int s){ch=c;style=s;}
 }
 class ScreenBuffer {
  public List<Cell[]> rows=new List<Cell[]>();
  public int x,y,sx,sy,top,bottom;
 }
 ScreenBuffer screen=new ScreenBuffer(),normal;
 Cell[] historyTail;
 Queue<Cell[]> history=new Queue<Cell[]>();
 int cols,lines,style,state;
 bool follow=true,showCursor=true,applicationKeys,wrap=true,origin;
 string sequence="";
 int Clamp(int n,int max){return Math.Max(0,Math.Min(max,n));}
 Cell[] Blank(){return new Cell[cols];}
 void ResizeGrid(int width,int height){
  cols=width;lines=height;
  foreach(var b in new[]{screen,normal}){
   if(b==null)continue;
   while(b.y>=lines){
    if(b==normal||normal==null)Remember(b.rows[0]);
    b.rows.RemoveAt(0);b.y--;
   }
   while(b.rows.Count>lines)b.rows.RemoveAt(lines);
   for(int i=0;i<b.rows.Count;i++){var r=b.rows[i];Array.Resize(ref r,cols);b.rows[i]=r;}
   while(b.rows.Count<lines)b.rows.Add(Blank());
   b.x=Clamp(b.x,cols-1);b.top=0;b.bottom=lines-1;
  }
 }
 void Remember(Cell[] r){
  history.Enqueue(r);historyTail=r;
  while(history.Count>Math.Min(1500,180000/cols))history.Dequeue();
 }
 void Shift(int start,bool up){
  var b=screen;
  if(start>b.bottom)return;
  if(up&&start==0&&b.bottom==lines-1&&normal==null)Remember(b.rows[0]);
  b.rows.RemoveAt(up?start:b.bottom);
  b.rows.Insert(up?b.bottom:start,Blank());
 }
 void IndexLine(){
  if(screen.y==screen.bottom)Shift(screen.top,true);
  else screen.y=Math.Min(lines-1,screen.y+1);
 }
 void Erase(int row,int start,int end){
  var r=screen.rows[row];
  for(int i=start;i<Math.Min(cols,end);i++)r[i]=new Cell(' ',style&0x3fe00);
 }
 void Sgr(int[] args){
  for(int i=0;i<args.Length;i++){
   int n=args[i];
   if(n==0)style=0;
   if(n==1)style|=1<<18;
   if(n==22)style&=~(1<<18);
   if(n==7)style|=1<<19;
   if(n==27)style&=~(1<<19);
   if(n==4)style|=1<<20;
   if(n==24)style&=~(1<<20);
   int c=-1;
   bool bg=n==48||n>=40&&n<=47||n==49||n>=100;
   if(n==39||n==49)c=0;
   if(n>=30&&n<=37||n>=40&&n<=47)c=n%10+1;
   if(n>=90&&n<=97||n>=100&&n<=107)c=n%10+9;
   if((n==38||n==48)&&i+2<args.Length){
    if(args[i+1]==5){c=Clamp(args[i+2],255)+1;i+=2;}
    else if(args[i+1]==2&&i+4<args.Length){
     c=17+36*Clamp(args[i+2]/43,5)+6*Clamp(args[i+3]/43,5)+Clamp(args[i+4]/43,5);i+=4;
    }
   }
   if(c>=0)style=bg?(style&~0x3fe00)|(c<<9):(style&~511)|c;
  }
 }
 void Csi(char op){
  var b=screen;
  int[] a=sequence.TrimStart('?').Split(';').Select(s=>{int v;return int.TryParse(s,out v)?Clamp(v,4096):0;}).ToArray();
  int n=a[0],k=Math.Max(1,n),x=Math.Min(cols-1,b.x),y=b.y;
  int lo=origin?b.top:0,hi=origin?b.bottom:lines-1;
  var row=b.rows[y];
  switch(op){
   case 'm':Sgr(a);return;
   case 'h':case 'l':
    if(!sequence.StartsWith("?"))return;
    bool on=op=='h';
    foreach(int mode in a){
     if(mode==1)applicationKeys=on;
     if(mode==25)showCursor=on;
     if(mode==7)wrap=on;
     if(mode==6){origin=on;b.x=0;b.y=on?b.top:0;}
     if(mode==1049||mode==47||mode==1047){
      if(on&&normal==null){ReiniciarLinha();normal=screen;screen=new ScreenBuffer();ResizeGrid(cols,lines);}
      else if(!on&&normal!=null){ReiniciarLinha();screen=normal;normal=null;}
      follow=true;
     }
    }return;
   case 'A':case 'F':y-=k;if(op=='F')x=0;break;
   case 'B':case 'E':case 'e':y+=k;if(op=='E')x=0;break;
   case 'D':x-=k;break;
   case 'C':case 'a':x+=k;break;
   case 'G':case '\u0060':x=k-1;break;
   case 'd':y=lo+k-1;break;
   case 'H':case 'f':y=lo+k-1;x=a.Length>1?a[1]-1:0;break;
   case 's':b.sx=x;b.sy=y;return;
   case 'u':x=b.sx;y=b.sy;break;
   case 'r':
    int last=a.Length>1&&a[1]>0?a[1]:lines;
    if(k<last&&last<=lines){b.top=k-1;b.bottom=last-1;b.x=0;b.y=origin?b.top:0;}return;
   case 'K':Erase(y,n==0?x:0,n==1?x+1:cols);break;
   case 'J':
    if(n==3){history.Clear();historyTail=null;return;}
    if(n<=2)for(int i=0;i<lines;i++){
     if(n==0&&i<y||n==1&&i>y)continue;
     Erase(i,n==0&&i==y?x:0,n==1&&i==y?x+1:cols);
    }break;
   case 'X':Erase(y,x,x+k);break;
   case 'P':case '@':
    k=Math.Min(cols-x,k);
    if(op=='P'){Array.Copy(row,x+k,row,x,cols-x-k);Erase(y,cols-k,cols);}
    else{Array.Copy(row,x,row,x+k,cols-x-k);Erase(y,x,x+k);}break;
   case 'L':case 'M':case 'S':case 'T':
    for(int i=0;i<Math.Min(lines,k);i++)Shift(op=='L'||op=='M'?y:b.top,op=='M'||op=='S');break;
   default:return;
  }
  b.x=Clamp(x,cols-1);b.y=Math.Max(lo,Clamp(y,hi));
 }
 void Feed(char ch){
  var b=screen;
  if(state==3||state==4){
   if(ch=='\a'||state==4&&ch=='\\'){
    state=0;if(coletandoOsc)PastaRecebida(oscPasta.ToString());oscPasta.Clear();coletandoOsc=false;
   }else if(ch==27)state=4;
   else{state=3;if(coletandoOsc&&oscPasta.Length<4096)oscPasta.Append(ch);else coletandoOsc=false;}
   return;
  }
if(ch==27){state=1;sequence="";return;}
  if(state==5){state=0;return;}
  if(state==1){
   state=0;
   switch(ch){
    case '[':state=2;break;
    case ']':case 'P':case '_':case '^':coletandoOsc=ch==']';oscPasta.Clear();state=3;break;
    case '(':case ')':case '%':state=5;break;
    case '7':Csi('s');break;
    case '8':Csi('u');break;
    case 'M':if(b.y==b.top)Shift(b.top,false);else b.y=Math.Max(0,b.y-1);break;
    case 'D':IndexLine();break;
    case 'E':b.x=0;IndexLine();break;
   }return;
  }
  if(state==2){
   if(ch>='@'&&ch<='~'){Csi(ch);state=0;}
   else if(sequence.Length<128)sequence+=ch;return;
  }
  if(ch=='\r'){b.x=0;return;}
  if(ch=='\n'){b.x=0;IndexLine();return;}
  if(ch=='\b'){b.x=Math.Max(0,b.x-1);return;}
  if(ch=='\t'){b.x=Math.Min(cols-1,(b.x/8+1)*8);return;}
  if(ch<' '||ch==127)return;
  if(b.x>=cols){if(wrap){b.x=0;IndexLine();}else b.x=cols-1;}
  b.rows[b.y][b.x++]=new Cell(ch,style);
 }
 static string Palette(){
  var p=new StringBuilder(@"{\colortbl ;");
  int[] baseColors={0x142033,0xf97583,0x56d69a,0xffd166,0x65adff,0xc69aff,0x35d9ef,0xd4dfeb,
   0x798ca5,0xff8994,0x85efbb,0xffdf83,0x86c5ff,0xdcb9ff,0x82f4ff,0xffffff};
  int[] levels={0,95,135,175,215,255};
  for(int i=0;i<258;i++){
   int j=i-16;
   int rgb=i<16?baseColors[i]:i<232?(levels[j/36]<<16)+(levels[j/6%6]<<8)+levels[j%6]:
    i<256?(8+(i-232)*10)*65793:i==256?Aparencia.Texto[Aparencia.tinta]:(Aparencia.Terminal.ToArgb()&0xffffff);
   p.AppendFormat(@"\red{0}\green{1}\blue{2};",rgb>>16,(rgb>>8)&255,rgb&255);
  }
  return p.Append("}").ToString();
 }
  string palette=Palette();
 internal void AplicarAparencia(){
  previousOffset=-1;previousTail=null;palette=Palette();
  BackColor=Aparencia.Terminal;
  if(Font.Size!=Aparencia.tamanho||Font.Name!=Aparencia.Fontes[Aparencia.fonte])Font=Aparencia.Mono(Aparencia.fonte,Aparencia.tamanho);
  if(Visible&&cols>0){Medir();PaintGrid();}
 }
 static readonly Regex highlights=new Regex(@"(?<user>[\w.-]+@[\w.-]+)|(?<ip>\b(?:\d{1,3}\.){3}\d{1,3}\b)|(?<error>\b(?:error|failed|fatal|failure|denied)\b)|(?<warn>\b(?:warn|warning)\b)|(?<ok>\b(?:success|active|ok|running)\b)|(?<path>(?:~|/)[\w./~-]*)",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 int LengthOf(Cell[] r){
  int n=r.Length;
  while(n>0&&r[n-1].ch<=' '&&(r[n-1].style&0xbfe00)==0)n--;
  return n;
 }
 void RenderRow(StringBuilder output,Cell[] r,int len){
  char[] chars=new char[len];int[] styles=new int[len];
  for(int i=0;i<len;i++){chars[i]=r[i].ch==0?' ':r[i].ch;styles[i]=r[i].style;}
  if(normal==null&&Aparencia.destacar&&len>0)foreach(Match m in highlights.Matches(new string(chars))){
   int color=m.Groups["user"].Success?7:m.Groups["ip"].Success?6:m.Groups["error"].Success?2:m.Groups["warn"].Success?4:m.Groups["ok"].Success?3:5;
   for(int i=m.Index;i<m.Index+m.Length;i++)if(styles[i]==0)styles[i]=color;
  }
  int old=-1;
  for(int i=0;i<len;i++){
   int s=styles[i];
   if(old!=s){
    int fg=s&511,bg=(s>>9)&511;
    if(fg==0)fg=257;if(bg==0)bg=258;
    if((s&(1<<19))!=0){int t=fg;fg=bg;bg=t;}
    output.Append(@"\cf").Append(fg).Append(@"\highlight").Append(bg)
     .Append((s&(1<<18))!=0?@"\b":@"\b0").Append((s&(1<<20))!=0?@"\ul ":@"\ul0 ");
    old=s;
   }
   char c=chars[i];
   if(c>126)output.Append(@"\u").Append((short)c).Append('?');
   else{if(c=='\\'||c=='{'||c=='}')output.Append('\\');output.Append(c);}
  }
 }
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 int FirstLine(){return (int)SendMessage(Handle,206,IntPtr.Zero,IntPtr.Zero);}
 void ScrollLines(int delta){SendMessage(Handle,182,IntPtr.Zero,(IntPtr)delta);}
 bool AtBottom(){
  if(TextLength==0)return true;
  var p=GetPositionFromCharIndex(TextLength-1);
  return p.Y>=0&&p.Y+Font.Height<=ClientSize.Height+2;
 }
 protected override void OnMouseWheel(MouseEventArgs e){
  base.OnMouseWheel(e);
  follow=AtBottom();
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x007B&&conectado){UI.Tentar(ColarTexto);m.Result=IntPtr.Zero;return;}
  base.WndProc(ref m);
  if(m.Msg==277&&!painting&&IsHandleCreated)follow=AtBottom();
 }
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(e.Button==MouseButtons.Left&&SelectionLength>0)UI.Tentar(CopiarTexto);}
 int previousOffset=-1;
 Cell[] previousTail;
 void ResumeInput(){
  if(follow&&SelectionLength==0)return;
  follow=true;
  if(SelectionLength!=0)Select(SelectionStart,0);
  if(cols>0)PaintGrid();
 }
 bool painting;
 void PaintGrid(){
  if(painting||IsDisposed||cols==0)return;
  painting=true;
  try{
   int first=FirstLine(),start=SelectionStart,count=SelectionLength,offset=0,caret=0;
   var o=new StringBuilder(@"{\rtf1\ansi\deff0{\fonttbl{\f0\fmodern "+Aparencia.Fontes[Aparencia.fonte]+@";}}");
   o.Append(palette).Append(@"\f0\fs").Append((int)Math.Round(Font.SizeInPoints*2)).Append(@"\cf257\highlight258 ");
   Cell[] tail=normal==null&&history.Count>0?historyTail:null;
   bool reuse=tail!=null&&tail==previousTail&&previousOffset>0&&previousOffset<=TextLength;
   if(reuse)offset=previousOffset;
   else if(normal==null)foreach(var r in history){
    int len=LengthOf(r);RenderRow(o,r,len);offset+=len+1;o.Append(@"\highlight258\par ");
   }
   int boundary=offset;
   int last=lines-1;
   while(last>screen.y&&LengthOf(screen.rows[last])==0)last--;
   for(int i=0;i<=last;i++){
    var r=screen.rows[i];int len=LengthOf(r);
    if(i==screen.y){caret=offset+screen.x;len=Math.Max(len,screen.x);}
    RenderRow(o,r,len);offset+=len+1;
    if(i<last)o.Append(@"\highlight258\par ");
   }
   SendMessage(Handle,11,IntPtr.Zero,IntPtr.Zero);
   try{
    string rendered=o.Append("}").ToString();
    if(reuse){Select(boundary,TextLength-boundary);SelectedRtf=rendered;}
    else Rtf=rendered;
    previousTail=tail;previousOffset=boundary;
    if(count>0||!follow){
     start=Math.Min(start,TextLength);Select(start,Math.Min(count,TextLength-start));ScrollLines(first-FirstLine());
    }else{
     Select(Math.Min(caret,TextLength),0);
     ScrollLines((normal==null?history.Count:0)-FirstLine());
     if(normal==null&&screen.y==last)SendMessage(Handle,277,(IntPtr)7,IntPtr.Zero);else if(showCursor)ScrollToCaret();
     if(Visible&&ClientSize.Height>Font.Height){
      int overflow=GetPositionFromCharIndex(SelectionStart).Y+Font.Height+2-ClientSize.Height;
      if(overflow>0)ScrollLines(1+overflow/Font.Height);
     }
    }
   }finally{SendMessage(Handle,11,(IntPtr)1,IntPtr.Zero);Invalidate();}
  }finally{painting=false;}
 }
 public void Escrever(string str){

  if(cols==0)ResizeGrid(geometria>>16,geometria&65535);
  foreach(char c in str)Feed(c);
  PaintGrid();
 }
 [DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)]static extern IntPtr libssh2_channel_direct_tcpip_ex(IntPtr s,string host,int port,string src,int srcPort);
 internal static bool LoginValido(string login){
  return !string.IsNullOrEmpty(login)&&Regex.IsMatch(login,@"\A[A-Za-z0-9_.][A-Za-z0-9_.-]{0,127}\z");
 }
 internal static string ConsultaLogin(string host){
  if(string.IsNullOrEmpty(host)||!Regex.IsMatch(host,@"\A[A-Za-z0-9_:][A-Za-z0-9_.:-]{0,252}\z"))return null;
  // O OpenSSH avalia Host/Match no próprio gateway e sai sem autenticar no destino.
  return "LC_ALL=C ssh -G '"+host+"' 2>/dev/null | awk '$1==\"user\" && NF==2 {print $2;exit}'";
 }
 static string UsuarioDoGateway(IntPtr sessao,string host){
  string cmd=ConsultaLogin(host);
  if(cmd==null)return null;
  IntPtr canal=Z,ptr=Z;
  try{
   libssh2_session_set_timeout(sessao,3500);
   canal=libssh2_channel_open_ex(sessao,"session",7,32768,4096,Z,0);
   if(canal==Z)return null;
   ptr=Marshal.StringToHGlobalAnsi(cmd);
   if(libssh2_channel_process_startup(canal,"exec",4,ptr,cmd.Length)!=0)return null;
   var buf=new byte[256];var texto=new StringBuilder();
   while(texto.Length<160){
    long n=libssh2_channel_read_ex(canal,0,buf,buf.Length);
    if(n<=0)break;
    texto.Append(Encoding.ASCII.GetString(buf,0,(int)n));
    if(texto.ToString().Contains("\n"))break;
   }
   string user=texto.ToString().Trim();
   return LoginValido(user)?user:null;
  }finally{
   if(ptr!=Z)Marshal.FreeHGlobal(ptr);
   if(canal!=Z)libssh2_channel_free(canal);
   libssh2_session_set_timeout(sessao,15000);
  }
 }
 public static int Ponte(Control tab,Perfil via,string host,int port,int entrada,string dir,Perfil destino=null){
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
 using(client){control.Rodar(via,dir,false,client,host,port,destino);}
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













 // Remote Linux counters use a separate channel on the authenticated SSH session.
 [DllImport("libssh2-1.dll",CallingConvention=CallingConvention.Cdecl)]
 static extern int libssh2_session_last_errno(IntPtr session);
 internal static readonly string SampleCommand=@"LC_ALL=C; export LC_ALL
test -r /proc/stat && test -r /proc/net/dev || exit 1
login=$(id -un 2>/dev/null || printf '?')
parent=$PPID
while :; do
 host=$(hostname 2>/dev/null || uname -n)
 who=$(ps -eo pid=,ppid=,tty=,pgid=,tpgid=,euser:64=,comm= 2>/dev/null | awk -v pp=""$parent"" -v self=""$$"" '
 {par[$1]=$2;tty[$1]=$3;user[$1]=$6;fg[$1]=($4==$5);cmd[$1]=$7}
 END{
  for(i in par)if(par[i]==pp && i!=self && tty[i]!=""?""){base=i;count++}
  if(count!=1)exit
  best=-1
  for(i in par){
   if(!fg[i] || tty[i]==""?"" || cmd[i]!~/^(ba|da|z|k|tc|c|fi|a)?sh$|^(sudo|su|login|fish)$/)continue
   j=i;d=0;while(j!=base && j in par && d<48){j=par[j];d++}
   if(j==base && d>best){best=d;name=user[i]}
  }
  if(name!="""")print name;else print user[base]
 }')
 mem=$(free -k 2>/dev/null | awk '$1==""Mem:"" {m=$2;u=$3} $1==""Swap:"" {s=$2;v=$3} END{if(m>0 && u!="""")printf ""%.0f %.0f %.0f %.0f"",m,u,s,v;else print ""-1 -1 -1 -1""}')
 disks=$(df -Pk / /u01 /u02 2>/dev/null | awk 'NF>=6 && $(NF-1) ~ /^[0-9]+%$/ {v[$NF]=$(NF-1)+0} END{print (""/"" in v?v[""/""]:-1),(""/u01"" in v?v[""/u01""]:-1),(""/u02"" in v?v[""/u02""]:-1)}')
 awk -v mem=""$mem"" -v disks=""$disks"" -v usr=""${who:-$login}"" -v host=""$host"" '
 BEGIN{split(mem,m);split(disks,d)}
 FILENAME==""/proc/uptime"" {up=$1}
 $1==""cpu"" {for(i=2;i<=9;i++)total+=$i;idle=$5+$6}
 FILENAME==""/proc/net/dev"" && $1 ~ /:$/ && $1!=""lo:"" {rx+=$2;tx+=$10}
 FILENAME==""/proc/loadavg"" {load=$1;split($4,tasks,""/"")}
 END{if(total>0 && up>0)printf ""YM2 %.0f %.0f %.0f %s %s %s %.0f %.0f %s %s %.0f %.0f %.0f %s %s %s %s\n"",up*100,total,idle,m[1],m[2],d[1],rx,tx,m[3],m[4],load*100,tasks[1],tasks[2],d[2],d[3],usr,host}
 ' /proc/uptime /proc/stat /proc/net/dev /proc/loadavg || exit
 sleep 3 || exit
done".Replace("\r","");
 sealed class ServerBar : Control {
  readonly ToolTip hint=new ToolTip{AutoPopDelay=20000,InitialDelay=220,ReshowDelay=90};
  readonly string endereco;
  internal string server;
  readonly Image[] metricIcons=new[]{"cpu-fill","memory","device-hdd-fill","cloud-arrow-down-fill","cloud-arrow-up-fill","arrow-left-right","activity","list-task","clock-history","stopwatch-fill","folder-fill","folder-fill"}.Select(UI.CarregarIconeArquivo).ToArray();
  readonly Image anterior=UI.CarregarAsset("Anterior",16),proxima=UI.CarregarAsset("Próximo",16);
  readonly string[] names={"CPU","RAM","Disco /","Entrada","Saída","Swap","Carga 1m","Tarefas","Ligado","Sessão","/u01","/u02"};
  readonly string[] info={"CPU ocupada no intervalo","RAM usada / total de free, em GB (base 1024)","Ocupação da partição raiz","Recebido por segundo, exceto loopback","Enviado por segundo, exceto loopback","Swap usada / total em GB (base 1024)","Carga média do último minuto","Tarefas executáveis / total de tarefas","Tempo desde a inicialização do Linux","Tempo desta conexão SSH","Ocupação do volume /u01","Ocupação do volume /u02"};
  internal string[] values;
  internal int page;
  int pages=1;
  readonly List<Rectangle> areas=new List<Rectangle>();
  readonly List<string> tips=new List<string>();
  public ServerBar(string id){
   endereco=server=id;Name="MonitorSSH";Dock=DockStyle.Bottom;DoubleBuffered=true;ResizeRedraw=true;
   Font=UI.Fonte(12);Height=Math.Max(32,Font.Height+12);
   BackColor=Color.FromArgb(15,35,48);ForeColor=Color.FromArgb(224,239,247);
   Text="Conectando…";AccessibleName="Monitor SSH • "+id;
  }
  protected override void Dispose(bool disposing){if(disposing){hint.Dispose();foreach(var img in metricIcons)if(img!=null)img.Dispose();if(anterior!=null)anterior.Dispose();if(proxima!=null)proxima.Dispose();}base.Dispose(disposing);}
  protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);Invalidate();}
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);string tip=server+" • "+endereco;
   for(int i=0;i<areas.Count;i++)if(areas[i].Contains(e.Location))tip=tips[i];
   if(hint.GetToolTip(this)!=tip)hint.SetToolTip(this,tip);
   Cursor=pages>1&&e.X>=Width-52?Cursors.Hand:Cursors.Default;
  }
  internal void Next(int step){page=(page+pages+step)%pages;hint.Hide(this);Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){
   if(pages>1&&e.X>=Width-52&&e.Button==MouseButtons.Left)Next(e.X<Width-26?-1:1);
   base.OnMouseDown(e);
  }
  void Draw(Graphics g,string title,Font font,Rectangle rect,Color color){
   if(rect.Width>0)TextRenderer.DrawText(g,title,font,rect,color,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;areas.Clear();tips.Clear();
   var cyan=Color.FromArgb(74,219,239);
   int head=Math.Min(Math.Max(64,Width/3),Math.Min(350,TextRenderer.MeasureText(g,server,Font).Width+40));
   g.DrawLine(Pens.DarkSlateGray,0,0,Width,0);
   using(var brush=new SolidBrush(values==null?Color.Goldenrod:Color.MediumSpringGreen))g.FillEllipse(brush,8,Height/2-4,8,8);
   Draw(g,server,Font,new Rectangle(23,0,head-29,Height),cyan);
   if(values==null){pages=1;page=0;Draw(g,Text,Font,new Rectangle(head,0,Width-head,Height),ForeColor);return;}
   int[] sizes=new int[names.Length];
   for(int i=0;i<sizes.Length;i++)sizes[i]=TextRenderer.MeasureText(g,names[i]+" "+values[i],Font).Width+36;
   int available=Math.Max(1,Width-head-(sizes.Sum()>Width-head?52:0));
   var starts=new List<int>{0};int used=0;
   int[] ordem={0,1,5,2,10,11,3,4,6,7,8,9};
   for(int i=0;i<sizes.Length;i++){
    if(used>0&&used+sizes[ordem[i]]>available){starts.Add(i);used=0;}
    used+=sizes[ordem[i]];
   }
   pages=starts.Count;page=Math.Min(page,pages-1);starts.Add(sizes.Length);
   int x=head;
   for(int pos=starts[page];pos<starts[page+1];pos++){
    int i=ordem[pos];
    int w=Math.Min(available,sizes[i]);int percent;
    Color tint=i==3?Color.MediumSpringGreen:i==4?Color.LightSkyBlue:cyan;
    if(values[i].EndsWith("%")&&int.TryParse(values[i].TrimEnd('%'),out percent))
     tint=percent>=90?Color.Salmon:percent>=75?Color.Gold:cyan;
    g.DrawLine(Pens.DarkSlateGray,x,7,x,Height-7);
    if(metricIcons[i]!=null)g.DrawImage(metricIcons[i],x+8,(Height-14)/2,14,14);
    Draw(g,names[i]+" "+values[i],Font,new Rectangle(x+29,0,w-30,Height),ForeColor);
    areas.Add(new Rectangle(x,0,w,Height));tips.Add(server+" • "+info[i]+"  "+values[i]);x+=w;
   }
   if(pages>1){
    if(anterior!=null)g.DrawImage(anterior,Width-47,(Height-16)/2,16,16);
    if(proxima!=null)g.DrawImage(proxima,Width-21,(Height-16)/2,16,16);
    areas.Add(new Rectangle(Width-52,0,52,Height));tips.Add("Indicadores "+(page+1)+" de "+pages+" • anterior / próximo");
   }
  }
 }
 ServerBar strip;
 readonly Stopwatch duration=new Stopwatch();
 long[] previous;
 int received;
 internal void AttachMonitor(Control tab,string id){
  strip=new ServerBar(id);
  tab.Controls.Add(strip);
  var timer=new System.Windows.Forms.Timer{Interval=1000};
  timer.Tick+=delegate{RefreshMonitor();};
  Disposed+=delegate{timer.Dispose();};
  timer.Start();
 }
 void RefreshMonitor(){
  if(strip==null||strip.IsDisposed)return;
  if(!conectado){
   if(duration.IsRunning){strip.values=null;strip.Text="Sessão encerrada";strip.Invalidate();}return;
  }
  if(!duration.IsRunning){duration.Start();received=Environment.TickCount;strip.Text="Aguardando dados do servidor…";}
  if(unchecked(Environment.TickCount-received)>12000){
   if(strip.Text!="Métricas remotas indisponíveis")RegistroLocal.Anotar(RegistroLocal.Evento.MonitorIndisponivel,origemSalto);
   strip.server=origemSalto;strip.values=null;strip.Text="Métricas remotas indisponíveis";strip.Invalidate();return;
  }
  if(strip.values!=null){strip.values[9]=duration.Elapsed.ToString(@"hh\:mm\:ss");strip.Invalidate();}
 }
 static string Rate(double value){
  return value>=1024?(value/1024).ToString("0.#")+" MiB/s":value.ToString("0.#")+" KiB/s";
 }
 internal static string RamGB(long total,long usado){
  if(total<=0||usado<0||usado>total)return "—";
  var br=System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
  Func<long,string> gb=k=>k>0&&k<5243?"<0,01":(k/1048576.0).ToString("0.##",br);
  return gb(usado)+" / "+gb(total)+" GB";
 }
 internal static string Identidade(string line){
  var f=line.Split(' ');
  if(f.Length!=18||f[0]!="YM2"||!Regex.IsMatch(f[16],@"\A[A-Za-z0-9_.\\@$-]{1,128}\z")||
     !Regex.IsMatch(f[17],@"\A[A-Za-z0-9_.-]{1,255}\z"))return null;
  return f[16]+"@"+f[17];
 }
 internal string[] Sample(string line){
  string[] fields=line.Split(' ');
  if(fields.Length!=18||fields[0]!="YM2")return null;
  long[] a=new long[15];
  for(int i=0;i<a.Length;i++)if(!long.TryParse(fields[i+1],out a[i])||a[i]<((i==3||i==4||i==5||i==8||i==9||i>=13)?-1:0))return null;
  if(a[3]==0||a[4]>a[3]||a[2]>a[1]||a[5]>100||a[9]>a[8]||a[11]>a[12]||a[13]>100||a[14]>100)return null;
  var p=previous;previous=a;
  string cpu="…",down="…",up="…";
  if(p!=null&&a[0]>p[0]&&a[1]>p[1]){
   cpu=Math.Min(100,Math.Max(0,100-100.0*(a[2]-p[2])/(a[1]-p[1]))).ToString("0")+"%";
   double dt=(a[0]-p[0])*10.24;
   down=Rate(Math.Max(0,a[6]-p[6])/dt);up=Rate(Math.Max(0,a[7]-p[7])/dt);
  }
  return new[]{cpu,a[4]<0?"—":RamGB(a[3],a[4]),a[5]<0?"—":a[5]+"%",down,up,
   a[8]==0?"0 / 0 GB":RamGB(a[8],a[9]),(a[10]/100.0).ToString("0.00"),
   a[11]+"/"+a[12],a[0]/8640000+"d "+a[0]/360000%24+"h "+a[0]/6000%60+"m","00:00:00",a[13]<0?"—":a[13]+"%",a[14]<0?"—":a[14]+"%"};
 }

 int stage;
 IntPtr monitorChannel,commandPtr;
 byte[] metricsBuffer=new byte[1024];
 StringBuilder metricsLine=new StringBuilder();
 void PollMonitor(IntPtr session){
  if(stage<0)return;
  if(stage==0){
   monitorChannel=libssh2_channel_open_ex(session,"session",7,32768,4096,Z,0);
   if(monitorChannel==Z){if(libssh2_session_last_errno(session)!=-37)stage=-1;return;}
   commandPtr=Marshal.StringToHGlobalAnsi(SampleCommand);stage=1;
  }
  if(stage==1){
   int rc=libssh2_channel_process_startup(monitorChannel,"exec",4,commandPtr,SampleCommand.Length);
   if(rc==-37)return;
   Marshal.FreeHGlobal(commandPtr);commandPtr=Z;
   if(rc!=0){stage=-1;return;}stage=2;
  }
  long n=libssh2_channel_read_ex(monitorChannel,0,metricsBuffer,metricsBuffer.Length);
  if(n==-37)return;
  if(n<=0){stage=-1;return;}
  for(int i=0;i<n;i++){
   char ch=(char)metricsBuffer[i];
   if(ch=='\n'){
    var linha=metricsLine.ToString();var result=Sample(linha);var identidade=Identidade(linha);metricsLine.Clear();
    if(result!=null&&!fim&&IsHandleCreated)BeginInvoke((Action)delegate{if(fim||strip==null||strip.IsDisposed)return;received=Environment.TickCount;strip.server=identidade??origemSalto;strip.AccessibleName="Monitor SSH • "+strip.server;strip.values=result;strip.Invalidate();RefreshMonitor();});
   }else if(metricsLine.Length<768&&ch!='\r')metricsLine.Append(ch);
  }
 }

 readonly object logLock=new object();
 StringBuilder pendingLog;
 void Log(string t){
  if(fim||IsDisposed||!IsHandleCreated)return;
  lock(logLock){
   if(pendingLog!=null&&pendingLog.Length+t.Length<=32768){pendingLog.Append(t);return;}
   var batch=pendingLog=new StringBuilder(t);
   try{
    BeginInvoke((Action)delegate{
     lock(logLock){if(pendingLog==batch)pendingLog=null;}
     if(fim||IsDisposed)return;
     Escrever(batch.ToString());
     if(!conectado&&strip!=null)strip.Text="  SSH   •   Desconectado";
    });
   }catch(InvalidOperationException){pendingLog=null;}
  }
 }
 static void Ok(int code,string msg){if(code!=0)throw new Exception(msg+" ("+code+")");}
 public void Abrir(Perfil p,string dir,bool debug){
 RegistroLocal.Gravar("SSH","Info","Conectando",p.Host);
 loginSalto=p.Usuario;origemSalto=p.Host;CtrlH=p.CtrlH; try{Preparar();}catch{RegistroLocal.Gravar("SSH","Erro","Falha ao iniciar biblioteca SSH",p.Host);throw;}Medir();Focus();Escrever("Conectando a "+p.Host+"…\n");
 System.Threading.Tasks.Task.Run(()=>Rodar(p,dir,debug));
 }
 void Rodar(Perfil p,string dir,bool debug,System.Net.Sockets.TcpClient origem=null,string alvo=null,int porta=0,Perfil destino=null){
 TelaX x11=null;string erroSSH=null;IntPtr s=Z,c=Z;
 using(var tcp=new System.Net.Sockets.TcpClient()){
 try{
 var ar=tcp.BeginConnect(p.Ponte>0?"127.0.0.1":p.Host,p.Ponte>0?p.Ponte:int.Parse(p.Porta),null,null);if(!ar.AsyncWaitHandle.WaitOne(12000))throw new TimeoutException("Tempo de conexão esgotado.");tcp.EndConnect(ar);
 s=libssh2_session_init_ex(Z,Z,Z,Z);if(s==Z)throw new Exception("Sessão indisponível.");
 libssh2_session_set_timeout(s,15000);Ok(libssh2_session_handshake(s,tcp.Client.Handle),"Falha na negociação SSH");
 var ptr=libssh2_hostkey_hash(s,3);if(ptr==Z)throw new Exception("Chave do servidor ausente.");
 var b=new byte[32];Marshal.Copy(ptr,b,0,32);var hash="SHA256:"+Convert.ToBase64String(b).TrimEnd('=');
 var addr=p.Host.ToLowerInvariant()+":"+p.Porta;
 Directory.CreateDirectory(dir);
 var path=Path.Combine(dir,BitConverter.ToString(SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(addr)))+".hostkey");
 if(!AutenticarSSH(p,path,hash,debug,segredo=>{
  var u=Encoding.UTF8.GetBytes(p.Usuario);
  var pw=Encoding.UTF8.GetBytes((segredo??"")+"\0");
  int rc;
  try{
   rc=!String.IsNullOrEmpty(p.Arquivo)?libssh2_userauth_publickey_fromfile_ex(s,u,u.Length,Z,Encoding.UTF8.GetBytes(p.Arquivo+"\0"),pw)
    :libssh2_userauth_password_ex(s,u,u.Length,pw,pw.Length-1,Z);
  }finally{Array.Clear(pw,0,pw.Length);}
  return rc;
 }))return;
 if(origem!=null){
 if(destino!=null&&destino.UsuarioImplicito)destino.Identificar(UsuarioDoGateway(s,alvo));
 c=libssh2_channel_direct_tcpip_ex(s,alvo,porta,"127.0.0.1",((System.Net.IPEndPoint)origem.Client.RemoteEndPoint).Port);if(c==Z)throw new Exception("O gateway recusou o encaminhamento.");Repassar(s,c,origem);return;}
 c=libssh2_channel_open_ex(s,"session",7,2097152,32768,Z,0);if(c==Z)throw new Exception("Servidor não abriu o canal.");
 int aplicado=geometria,pendente=0;Ok(libssh2_channel_request_pty_ex(c,"xterm-256color",14,Z,0,aplicado>>16,aplicado&65535,0,0),"Terminal indisponível");
 if(p.X11){
  try{x11=new TelaX();x11.Iniciar(s,c);Log("\nX11 • encaminhamento autenticado solicitado.\n");}
  catch(Exception errX){
   if(x11!=null){x11.Dispose();x11=null;}
   Log("\nX11 indisponível • "+errX.Message+"\nA sessão SSH continuará sem encaminhamento gráfico.\n");
  }
 }
 Ok(libssh2_channel_process_startup(c,"shell",5,Z,0),"Shell indisponível");
 libssh2_session_set_blocking(s,0);conectado=true;SessaoAberta=true;
 if(AoConectar!=null&&!fim&&IsHandleCreated){
  try{BeginInvoke((Action)delegate{if(!fim&&conectado&&!IsDisposed)AoConectar();});}catch(InvalidOperationException){}
 }RegistroLocal.Gravar("SSH","Info","Conectado",p.Host);
 var ocioso=Stopwatch.StartNew();
 FileUI(()=>StartFile("list",".",null));
 var buf=new byte[8192];var chars=new char[8194];var dec=Encoding.UTF8.GetDecoder();byte[] pend=null;
 while(!fim&&libssh2_channel_eof(c)==0){
 bool atividade=fileBusy||EmSalto;
 if(x11!=null)x11.Bombear();
 if(!p.DesativarMonitor&&stage>=0)try{PollMonitor(s);}catch(Exception){stage=-1;}
 if(p.DesativarMonitor||stage<0||stage>=2)PumpFiles(s);
 if(pendente==0&&aplicado!=geometria&&unchecked(Environment.TickCount-mudou)>=140)pendente=geometria;
 if(pendente!=0){
 int rc=libssh2_channel_request_pty_size_ex(c,pendente>>16,pendente&65535,0,0);
 if(rc!=-37){aplicado=pendente;pendente=0;if(rc!=0&&debug)Log("\\nO servidor não confirmou a nova dimensão ("+rc+").\\n");}
 }
 if(pendente==0&&(pend!=null||fila.TryDequeue(out pend))){
 long k=libssh2_channel_write_ex(c,0,pend,pend.Length);if(k>0){atividade=true;pend=k==pend.Length?null:pend.Skip((int)k).ToArray();}else if(k<0&&k!=-37)throw new Exception("Falha de escrita.");
 }
 long n=libssh2_channel_read_ex(c,0,buf,buf.Length);
 if(n>0)Log(new string(chars,0,dec.GetChars(buf,0,(int)n,chars,0)));else if(n<0&&n!=-37)throw new Exception("Conexão interrompida.");
 atividade=atividade||n>0||fileBusy||EmSalto||!fila.IsEmpty;
 if(AtingiuLimite(ocioso.ElapsedMilliseconds,atividade)){Inativa=true;break;}
 if(atividade)ocioso.Restart();
 if(n<=0)System.Threading.Thread.Sleep(steps!=null?3:15);
 }
 }catch(Exception ex){if(!fim){if(origem==null){RegistroLocal.Gravar("SSH","Erro","Falha "+ex.GetType().Name,p.Host);erroSSH=ex.Message;Log("\n"+ex.Message+"\n");}else try{BeginInvoke((Action)delegate{if(!fim)YumobaMessage.Show("Túnel SSH • "+ex.Message);});}catch(InvalidOperationException){}}}
 finally{if(origem==null)RegistroLocal.Gravar("SSH","Info","Desconectado",p.Host);conectado=false;if(commandPtr!=Z)Marshal.FreeHGlobal(commandPtr);tcp.Close();EndFiles();if(monitorChannel!=Z)libssh2_channel_free(monitorChannel);if(s!=Z){if(c!=Z)libssh2_channel_free(c);libssh2_session_free(s);}if(x11!=null)x11.Dispose();if(!fim){if(origem==null&&IsHandleCreated)try{BeginInvoke((Action)delegate{if(!fim&&FimSSH!=null)FimSSH(erroSSH);});}catch(InvalidOperationException){}}}
 }}
 internal bool AutenticarSSH(Perfil p,string path,string hash,bool debug,Func<string,int> autenticar){
 var addr=p.Host+":"+p.Porta;
 bool nova=!File.Exists(path);
 if(!nova&&File.ReadAllText(path)!=hash){
  RegistroLocal.Anotar(RegistroLocal.Evento.ChaveDivergente,p.Host);
  throw new Exception("Chave do servidor alterada. Conexão bloqueada. Confirme com o administrador.");
 }
 if(fim)return false;
 bool porChave=!String.IsNullOrEmpty(p.Arquivo);
 bool guardar=false;
 string segredo=String.IsNullOrEmpty(p.Segredo)?null:p.Senha();
 if(!nova&&!porChave&&segredo==null&&p.RaizSSH!=null&&p.ConsultarSalto!=null)
  segredo=(string)Invoke((Func<string>)(()=>p.ConsultarSalto(p,hash)));
 bool automatica=segredo!=null;
 if(!porChave&&segredo==null){
  var resposta=(RespostaSSH)Invoke((Func<RespostaSSH>)(()=>Perguntar(p,nova?hash:null,false)));
  if(resposta==null||fim)return false;
  guardar=resposta.Salvar;segredo=resposta.Valor;
 }else if(nova){
  if(!(bool)Invoke((Func<bool>)(()=>YumobaMessage.Show(this,"Confira a chave de "+addr+" com o administrador.\n"+hash+"\nConfiar nesta chave?","Primeiro acesso SSH",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)))return false;
 }
 if(nova){
  using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.Write(hash);
 }
 if(fim)return false;
 if(debug)Log("Servidor verificado. "+hash+"\n");
 for(;;){
  int rc=autenticar(segredo);
  if(rc==0)RegistroLocal.Gravar("Segurança","Debug","Autenticação SSH aceita",p.Host);
  if(rc!=0)RegistroLocal.Gravar("Segurança","Aviso","Falha de autenticação SSH "+rc,p.Host);
  if(rc==0)break;
  if(!automatica||porChave||rc!=-18)Ok(rc,porChave?"Falha na autenticação por chave":"Senha recusada ou método indisponível");
  automatica=false;
  var outra=(RespostaSSH)Invoke((Func<RespostaSSH>)(()=>Perguntar(p,null,true)));
  if(outra==null||fim)return false;
  guardar=outra.Salvar;segredo=outra.Valor;
 }
 if(!porChave&&!fim){
  // A cópia em memória é exclusiva da conexão, para reutilização pelo túnel.
  p.Guardar(segredo);
  if(p.AoIdentificar!=null&&!fim)Invoke((Action)delegate{p.AoIdentificar(p.Usuario);});
  if(guardar&&p.PersistirSalto!=null)try{
   Invoke((Action)delegate{p.PersistirSalto(p,hash,segredo);});
  }catch(Exception){Log("\nConexão autenticada. Não foi possível salvar a senha no cofre.\n");}
 }
 segredo=null;
 return true;
 }
 sealed class RespostaSSH{internal string Valor;internal bool Salvar;}
 RespostaSSH Perguntar(Perfil p,string fingerprint,bool recusada){
  bool primeira=fingerprint!=null;
  using(var f=new YumobaWindow{Text="Autenticação SSH",ClientSize=new Size(540,primeira?306:210),
    StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false}){
   var label=UI.TextoEm(f,(p.UsuarioImplicito?"":p.Usuario+"@")+p.Host+"  ·  "+p.Porta,16,10,508,27,true);label.AutoEllipsis=true;
   TextBox login=null;
   if(p.UsuarioImplicito){
    label.Width=234;
    UI.TextoEm(f,"Usuário",254,10,65,26);
    login=UI.CampoEm(f,"Usuário SSH",321,9,203,p.Usuario);login.MaxLength=128;
   }
   UI.TextoEm(f,recusada?"Senha recusada. Informe a nova senha.":"Senha",16,42,508,22);
   var campo=UI.CampoEm(f,"Senha SSH",16,66,508);campo.UseSystemPasswordChar=true;
   var salvar=UI.Check(f,"Salvar senha no cofre para esta conexão SSH",16,103,510,false);salvar.Name="SalvarSenhaSSH";
   salvar.Enabled=p.PersistirSalto!=null;
   if(!salvar.Enabled)salvar.Visible=false;
   var confiar=UI.Check(f,"Conferi a chave do servidor e confio neste destino",16,199,510,false);
   confiar.Visible=primeira;
   if(primeira){
    UI.TextoEm(f,"Primeira conexão. Confira a impressão digital com o administrador.",16,136,510,24);
    var fp=UI.CampoEm(f,"Chave do servidor",16,164,508,fingerprint);fp.ReadOnly=true;fp.Font=UI.Fonte(13);
   }
   int y=f.ClientSize.Height-53;
   var cancelar=UI.Btn(f,"Cancelar",263,y,120,34,()=>f.DialogResult=DialogResult.Cancel);
   var ok=UI.Btn(f,"Conectar",395,y,129,34,()=>f.DialogResult=DialogResult.OK,true);
   Action habilitar=()=>ok.Enabled=campo.TextLength>0&&(login==null||LoginValido(login.Text.Trim()))&&(!primeira||confiar.Checked);
   if(login!=null)login.TextChanged+=delegate{habilitar();};
   campo.TextChanged+=delegate{habilitar();};confiar.CheckedChanged+=delegate{habilitar();};habilitar();
   f.AcceptButton=ok;f.CancelButton=cancelar;Noite.Aplicar(f);f.Shown+=delegate{campo.Focus();};
   if(f.ShowDialog(this)!=DialogResult.OK)return null;
   if(login!=null)p.Identificar(login.Text.Trim());
   return new RespostaSSH{Valor=campo.Text,Salvar=salvar.Enabled&&salvar.Checked};
  }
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
public sealed class SenhaSalto{
 public string Rota,Servidor,Segredo,Padrao,Login;
}
public class Perfil {
 public List<SenhaSalto> Saltos=new List<SenhaSalto>();
 [XmlIgnore] public string RotaSSH,RaizSSH;
 [XmlIgnore] public bool UsuarioImplicito;
 [XmlIgnore] internal Action<string> AoIdentificar;
 internal void Identificar(string usuario){
  if(!UsuarioImplicito||!Shell.LoginValido(usuario))return;
  Usuario=usuario;Nome=usuario+"@"+Host;
 }

 [XmlIgnore] internal Perfil EntradaRota;
 [XmlIgnore] internal Func<Perfil,string,string> ConsultarSalto;
 [XmlIgnore] internal Action<Perfil,string,string> PersistirSalto;
 internal string ChaveRota(){return (RotaSSH??"")+"\n"+Usuario+"@"+Host.ToLowerInvariant()+":"+Porta;}
 internal string DestinoImplicito(){return (RotaSSH??"")+"\n"+Host.ToLowerInvariant()+":"+Porta;}
 internal static string LerSalto(Perfil raiz,Perfil alvo,string hash){
  if(alvo.UsuarioImplicito){
   var salvo=raiz.Saltos.FirstOrDefault(x=>x.Padrao==alvo.DestinoImplicito()&&x.Servidor==hash);
   if(salvo!=null)alvo.Identificar(salvo.Login);
  }
  var rota=alvo.ChaveRota();
  var item=raiz.Saltos.FirstOrDefault(x=>x.Rota==rota&&x.Servidor==hash);
  if(item==null)return null;
  var dados=ProtectedData.Unprotect(Convert.FromBase64String(item.Segredo),Encoding.UTF8.GetBytes(rota+"\n"+hash),DataProtectionScope.CurrentUser);
  try{return Encoding.UTF8.GetString(dados);}finally{Array.Clear(dados,0,dados.Length);}
 }
 internal void Memorizar(Perfil alvo,string hash,string valor){
  var rota=alvo.ChaveRota();var dados=Encoding.UTF8.GetBytes(valor);
  try{
   var segredo=ProtectedData.Protect(dados,Encoding.UTF8.GetBytes(rota+"\n"+hash),DataProtectionScope.CurrentUser);
   Saltos.RemoveAll(x=>x.Rota==rota);
   var padrao=alvo.UsuarioImplicito?alvo.DestinoImplicito():null;
   if(padrao!=null)foreach(var item in Saltos.Where(x=>x.Padrao==padrao)){item.Padrao=null;item.Login=null;}
   Saltos.Add(new SenhaSalto{Rota=rota,Servidor=hash,Segredo=Convert.ToBase64String(segredo),Padrao=padrao,Login=padrao==null?null:alvo.Usuario});
  }finally{Array.Clear(dados,0,dados.Length);}
 }

 public string Id=Guid.NewGuid().ToString("N"),Via,Escuta,Alvo,PortaAlvo;
 public bool Local,CtrlH,DesativarMonitor,DesativarArquivos,X11;
 public bool TamanhoFixo,Reconectar,ImprimirRdp;
 // A opção antiga era falsa por padrão. Somente uma desativação nova bloqueia a próxima conexão.
 public bool DesativarClipboardRdp;
 [XmlIgnore]public bool CopiarRdp{get{return !DesativarClipboardRdp;}set{DesativarClipboardRdp=!value;}}
 public int Resolucao;
 [XmlIgnore]public bool Temporaria;
 public List<Regra> Outras=new List<Regra>();
 public IEnumerable<Regra> ListaRegras(){
 if(Local)yield return new Regra(Escuta,Alvo,PortaAlvo);
 if(Outras!=null)foreach(var regra in Outras)yield return regra;
 }
 [XmlIgnore]public int Ponte;
 public Perfil Copia(){var c=(Perfil)MemberwiseClone();c.Saltos=Saltos.ToList();c.Outras=Outras==null?new List<Regra>():Outras.Select(r=>new Regra(r.Escuta,r.Alvo,r.Porta)).ToList();return c;}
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
 args+="-o StrictHostKeyChecking=ask -o ConnectTimeout=15 -o ServerAliveInterval=30 ";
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

internal static class RegistroLocal {
 internal enum Evento { ChaveDivergente, PerfisGravados, MonitorIndisponivel, AtualizacaoRejeitada, AtualizacaoAplicada }
 internal const long Limite=30L*1024*1024;
 internal static readonly string[] Categorias={"Sistema","SSH","RDP","SFTP","Desempenho","Segurança","Aplicação"};
 internal static readonly string[] Niveis={"Info","Aviso","Erro","Debug"};
 static readonly object trava=new object();
 static readonly Encoding utf=new UTF8Encoding(false);
 static readonly Regex arquivo=new Regex(@"^(Sistema|SSH|RDP|SFTP|Desempenho|Segurança|Aplicação)-(\d{8})-(\d{4,})\.log$");
 static readonly Regex servidor=new Regex(@"\A[a-zA-Z0-9_.:\[\]-]{1,253}\z");
 internal static string Pasta;
 internal static volatile bool DebugAtivo;
 internal static volatile string Falha="";
 internal static int Revisao;
 static System.Threading.Timer vigia;
 static System.Windows.Forms.Timer pulso;
 static long ultimo;
 static DateTime limpeza;
 static readonly Dictionary<string,int> partes=new Dictionary<string,int>();
 internal static void Configurar(string raiz){
  lock(trava){
   Pasta=Path.Combine(raiz,"logs");partes.Clear();limpeza=DateTime.MinValue;
   try{Directory.CreateDirectory(Pasta);Limpar();}catch(Exception e){Falha=e.GetType().Name;}
  }
 }
 static bool Normal(string p){return (File.GetAttributes(p)&FileAttributes.ReparsePoint)==0;}
 internal static void Limpar(){
  lock(trava){
   if(!Normal(Pasta))return;
   foreach(var p in Directory.EnumerateFiles(Pasta,"*.log"))
    if(arquivo.IsMatch(Path.GetFileName(p))&&Normal(p)&&File.GetLastWriteTimeUtc(p)<DateTime.UtcNow.AddDays(-30))File.Delete(p);
   limpeza=DateTime.UtcNow.Date;
  }
 }
 internal static void Anotar(Evento e,string host=null){
  Gravar(e==Evento.ChaveDivergente?"Segurança":e==Evento.MonitorIndisponivel?"SSH":"Sistema",e==Evento.ChaveDivergente?"Erro":e==Evento.MonitorIndisponivel?"Aviso":"Info",e.ToString(),host);
 }
 internal static void Gravar(string tipo,string nivel,string codigo,string host=null){
  if(Pasta==null||nivel=="Debug"&&!DebugAtivo)return;
  try{
   if(!Categorias.Contains(tipo)||!Niveis.Contains(nivel)||!Regex.IsMatch(codigo,@"\A[\p{L}0-9 ._%,()+-]{1,160}\z"))return;
   string id=host!=null&&servidor.IsMatch(host)?host:"-";
   lock(trava){
    var agora=DateTime.UtcNow;Directory.CreateDirectory(Pasta);
    if(!Normal(Pasta))throw new IOException();
    if(limpeza!=agora.Date){try{Limpar();}catch(IOException){}catch(UnauthorizedAccessException){}}
    string prefix=tipo+"-"+agora.ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture)+"-";
    byte[] linha=utf.GetBytes(agora.ToString("o")+"\t"+tipo+"\t"+nivel+"\t"+id+"\t"+codigo+"\r\n");
    int parte;if(!partes.TryGetValue(prefix,out parte)){
     parte=1;
     foreach(string f in Directory.EnumerateFiles(Pasta,prefix+"*.log")){
      var m=arquivo.Match(Path.GetFileName(f));int n;
      if(m.Success&&int.TryParse(m.Groups[3].Value,out n)&&n<1000000)parte=Math.Max(parte,n);
     }
    }
    for(;;parte++){
     var p=Path.Combine(Pasta,prefix+parte.ToString("D4")+".log");
     if(File.Exists(p)&&!Normal(p))throw new IOException();
     using(var file=new FileStream(p,FileMode.Append,FileAccess.Write,FileShare.Read)){
      if(file.Length+linha.Length>Limite)continue;
      file.Write(linha,0,linha.Length);
     }
     partes[prefix]=parte;Falha="";System.Threading.Interlocked.Increment(ref Revisao);break;
    }
   }
  }catch(Exception e){Falha=e.GetType().Name;}
 }
 internal static void Erro(Exception e){Gravar("Aplicação","Erro","Exceção "+e.GetType().Name);}
 internal static void Iniciar(string raiz){
  Configurar(raiz);Gravar("Sistema","Info","Iniciado "+typeof(Painel).Assembly.GetName().Version);
  AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs e){
   Gravar("Aplicação","Erro","Falha não tratada");var ex=e.ExceptionObject as Exception;if(ex!=null)Erro(ex);
  };
 }
 internal static void Medir(){
  ultimo=Stopwatch.GetTimestamp();
  pulso=new System.Windows.Forms.Timer{Interval=1000};
  pulso.Tick+=delegate{System.Threading.Interlocked.Exchange(ref ultimo,Stopwatch.GetTimestamp());};pulso.Start();
  var clock=Stopwatch.StartNew();double cpu=0,tempo=0;int ocupado=0;bool lento=false;
  using(var p=Process.GetCurrentProcess())cpu=p.TotalProcessorTime.TotalMilliseconds;
  vigia=new System.Threading.Timer(delegate{
   if(System.Threading.Interlocked.Exchange(ref ocupado,1)!=0)return;
   try{
    double atraso=(Stopwatch.GetTimestamp()-System.Threading.Interlocked.Read(ref ultimo))/(double)Stopwatch.Frequency;
    if(atraso>=5&&!lento)Gravar("Desempenho","Aviso","Interface sem resposta por 5 s ou mais");
    if(atraso<5&&lento)Gravar("Desempenho","Info","Interface retomada");
    lento=atraso>=5;
    double ms=clock.Elapsed.TotalMilliseconds;
    if(ms-tempo>=(DebugAtivo?4900:59000))using(var p=Process.GetCurrentProcess()){
     double total=p.TotalProcessorTime.TotalMilliseconds;
     double uso=Math.Max(0,100*(total-cpu)/(ms-tempo)/Environment.ProcessorCount);
     Gravar("Desempenho",uso>=80?"Aviso":"Info",String.Format(System.Globalization.CultureInfo.InvariantCulture,"CPU {0:F1}%   RAM {1} MiB",uso,p.WorkingSet64/1048576));
     cpu=total;tempo=ms;
    }
   }catch(Exception e){Erro(e);}finally{System.Threading.Interlocked.Exchange(ref ocupado,0);}
  },null,5000,5000);
 }
 internal static void Parar(){if(vigia!=null)vigia.Dispose();if(pulso!=null)pulso.Dispose();Gravar("Sistema","Info","Encerrado");}
 internal static List<string[]> Ler(DateTime dia,string categoria,string nivel,string busca,Func<bool> cancelar){
  var filas=new List<string[]>();
  if(!Directory.Exists(Pasta)||!Normal(Pasta))return filas;
  foreach(string p in Directory.EnumerateFiles(Pasta,"*.log").OrderByDescending(File.GetLastWriteTimeUtc)){
   var m=arquivo.Match(Path.GetFileName(p));if(!m.Success||!Normal(p)||categoria!=""&&categoria!=m.Groups[1].Value)continue;
   DateTime utc;if(!DateTime.TryParseExact(m.Groups[2].Value,"yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out utc)||Math.Abs((utc-dia.Date).TotalDays)>1)continue;
   using(var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
   using(var r=new StreamReader(f,utf)){
    if(f.Length>Limite)continue;
    string line;int count=0;
    while((line=r.ReadLine())!=null){
     if(++count%256==0&&cancelar())return new List<string[]>();
     if(line.Length>512)continue;
     var a=line.Split('\t');DateTime data;
     if(a.Length!=5||a[1]!=m.Groups[1].Value||!DateTime.TryParseExact(a[0],"o",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind,out data))continue;
     data=data.ToLocalTime();
     if(data.Date!=dia.Date||nivel!=""&&a[2]!=nivel||a[3].IndexOf(busca,StringComparison.OrdinalIgnoreCase)<0)continue;
     a[0]=data.ToString("yyyy-MM-dd HH:mm:ss.fff");filas.Add(a);
     if(filas.Count==4000)filas=filas.OrderByDescending(x=>x[0]).Take(2000).ToList();
    }
   }
  }
  return filas.OrderByDescending(x=>x[0]).Take(2000).ToList();
 }
}
sealed class CentralLogs:YumobaWindow {
 readonly DateTimePicker data=new DateTimePicker{Format=DateTimePickerFormat.Short,MaxDate=DateTime.Today.AddDays(1)};
 readonly ComboBox cat=new ComboBox(),nivel=new ComboBox();
 readonly TextBox host;
 readonly ListView lista=new ListView{View=View.Details,FullRowSelect=true,HideSelection=false,BorderStyle=BorderStyle.None,BackColor=UI.Campo,ForeColor=UI.Texto};
 readonly Label resumo;
 readonly Timer timer=new Timer{Interval=1200};
 List<string[]> linhas=new List<string[]>();
 volatile bool fechada;
 volatile int filtro;
 int versao=-1;bool lendo;
 ComboBox Opcoes(ComboBox c,int x,int w,string titulo,string[] itens){
  c.DropDownStyle=ComboBoxStyle.DropDownList;c.Items.Add(titulo);c.Items.AddRange(itens);c.SelectedIndex=0;
  c.BackColor=UI.Campo;c.ForeColor=UI.Texto;c.AccessibleName=titulo;return UI.Por(this,c,x,43,w,28);
 }
 public CentralLogs(){
  Text="Central de logs";ClientSize=new Size(882,505);StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
  UI.TextoEm(this,"Data local",18,10,116,26,true).TextAlign=ContentAlignment.MiddleLeft;
  UI.TextoEm(this,"Categoria",159,10,140,26,true).TextAlign=ContentAlignment.MiddleLeft;
  UI.TextoEm(this,"Gravidade",318,10,125,26,true).TextAlign=ContentAlignment.MiddleLeft;
  UI.TextoEm(this,"Servidor",456,10,180,26,true).TextAlign=ContentAlignment.MiddleLeft;
  UI.Por(this,data,18,43,130,26);Opcoes(cat,159,148,"Todas",RegistroLocal.Categorias);Opcoes(nivel,318,126,"Todas",RegistroLocal.Niveis);
  host=UI.CampoEm(this,"Servidor",456,42,220);
  var debug=UI.Check(this,"Debug nesta execução",690,42,180,RegistroLocal.DebugAtivo);
  debug.CheckedChanged+=delegate{RegistroLocal.DebugAtivo=debug.Checked;RegistroLocal.Gravar("Sistema","Info",debug.Checked?"Debug ativado":"Debug desativado");};
  UI.Por(this,lista,18,85,846,335);lista.Columns.Add("Horário",122);lista.Columns.Add("Categoria",115);lista.Columns.Add("Nível",78);lista.Columns.Add("Servidor",170);lista.Columns.Add("Evento",338);
  resumo=UI.TextoEm(this,"Carregando…",18,425,846,25);resumo.TextAlign=ContentAlignment.MiddleLeft;
  UI.Btn(this,"Abrir pasta",18,458,130,32,()=>Process.Start(new ProcessStartInfo(RegistroLocal.Pasta){UseShellExecute=true}));
  UI.Btn(this,"Atualizar",158,458,110,32,Atualizar);
  UI.Btn(this,"Exportar sem endereços",480,458,235,32,Exportar,true);
  CancelButton=UI.Btn(this,"Fechar",728,458,136,32,Close);
  data.ValueChanged+=delegate{Atualizar();};cat.SelectedIndexChanged+=delegate{Atualizar();};nivel.SelectedIndexChanged+=delegate{Atualizar();};
  host.TextChanged+=delegate{filtro++;versao=-1;};
  Shown+=delegate{timer.Start();Atualizar();};
  timer.Tick+=delegate{if(versao!=RegistroLocal.Revisao)Carregar();else if(RegistroLocal.Falha!="")resumo.Text="Falha ao gravar logs. "+RegistroLocal.Falha;};
  FormClosing+=delegate{fechada=true;timer.Stop();};Disposed+=delegate{fechada=true;timer.Dispose();};
 }
 void Atualizar(){filtro++;versao=-1;Carregar();}
 async void Carregar(){
  if(lendo||fechada)return;
  lendo=true;int atual=filtro,rev=RegistroLocal.Revisao;
  var dia=data.Value.Date;var c=cat.SelectedIndex==0?"":cat.Text;var n=nivel.SelectedIndex==0?"":nivel.Text;var h=host.Text.Trim();
  try{
   var itens=await System.Threading.Tasks.Task.Run(()=>RegistroLocal.Ler(dia,c,n,h,()=>fechada||atual!=filtro));
   if(fechada||atual!=filtro)return;
   versao=rev;linhas=itens;lista.BeginUpdate();
   try{
    lista.Items.Clear();
    foreach(var row in linhas){
     var item=new ListViewItem(row[0].Substring(11));item.SubItems.AddRange(row.Skip(1).ToArray());
     item.ForeColor=row[2]=="Erro"?Color.Salmon:row[2]=="Aviso"?UI.Ouro:row[2]=="Debug"?UI.Fraco:UI.Texto;
     lista.Items.Add(item);
    }
   }finally{lista.EndUpdate();}
   resumo.Text=linhas.Count+" eventos exibidos (até 2.000 mais recentes)   •   Tempo real   •   30 dias   •   30 MiB por arquivo"+(RegistroLocal.Falha==""?"":"   •   Falha de gravação");
  }catch(Exception e){if(!fechada)resumo.Text="Falha na leitura. "+e.GetType().Name;}
  finally{lendo=false;}
 }
 internal static void Salvar(string path,IEnumerable<string[]> rows){
  var labels=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  using(var w=new StreamWriter(path,false,new UTF8Encoding(true))){
   w.WriteLine("Data local\tCategoria\tNível\tServidor\tEvento");
   foreach(var r in rows){
    if(r[3]!="-"&&!labels.ContainsKey(r[3]))labels[r[3]]="Servidor "+(labels.Count+1);
    w.WriteLine(String.Join("\t",r[0],r[1],r[2],r[3]=="-"?"-":labels[r[3]],r[4]));
   }
  }
 }
 void Exportar(){
  if(lendo||versao<0||linhas.Count==0){YumobaMessage.Show("Aguarde a consulta ou ajuste os filtros para exibir registros.");return;}
  var snapshot=linhas;
  using(var dlg=new SaveFileDialog{FileName="Yumoba-"+data.Value.ToString("yyyy-MM-dd")+".txt",Filter="Texto UTF-8|*.txt",OverwritePrompt=true})
   if(dlg.ShowDialog(this)==DialogResult.OK)Salvar(dlg.FileName,snapshot);
 }
}
public static class Importacao {
 internal static IEnumerable<string> Linhas(string path,Encoding enc){
  using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
   if(input.Length>32L*1024*1024)throw new InvalidDataException("Arquivo INI acima de 32 MiB.");
   using(var reader=new StreamReader(input,enc,true)){
    var sb=new StringBuilder();
    int ch;
    while((ch=reader.Read())>=0){
     if(ch=='\n'||ch=='\r'){
      if(sb.Length>0){yield return sb.ToString();sb.Clear();}
     }else{
      if(ch==0||sb.Length>=16384)throw new InvalidDataException("Linha INI inválida ou maior que 16.384 caracteres.");
      sb.Append((char)ch);
     }
    }
    if(sb.Length>0)yield return sb.ToString();
   }
  }
 }
 internal static void ConferirEntrada(Perfil p,int qtd){
  if(qtd>=5000)throw new InvalidDataException("O limite é de 5.000 sessões por arquivo.");
  foreach(var campo in new[]{p.Nome,p.Host,p.Usuario,p.Grupo,p.Porta})
   if(campo!=null&&(campo.Length>512||campo.Any(char.IsControl)))throw new InvalidDataException("Campo inválido ou longo demais no arquivo de sessões.");
 }

 public static string Local {get{return Path.Combine(Path.GetTempPath(),"Yumoba-privado","migracao-v6.dpapi");}}
 static readonly byte[] finalidade=Encoding.UTF8.GetBytes("Yumoba/Importacao/1");
 static string GitBash(){
 foreach(string raiz in new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs"),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}){
 string caminho=Path.Combine(raiz,"Git","git-bash.exe");if(File.Exists(caminho))return caminho;
 }
 return null;
 }
 public static List<Perfil> LerIni(string arquivo,out int ignoradas){
 var itens=new List<Perfil>();ignoradas=0;bool ativo=false;string pasta="MobaXterm";
 foreach(var linha in Linhas(arquivo,Encoding.UTF8)){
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
 ConferirEntrada(p,itens.Count);
 try{p.Validar();itens.Add(p);}catch(Exception){ignoradas++;}
 }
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
 if(p.Saltos.Count!=0||!string.IsNullOrEmpty(p.Segredo)||!String.IsNullOrEmpty(p.Via)||p.Local||p.ListaRegras().Any()||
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
 internal static void Trocar(string path,byte[] b){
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
 static void PreservarHistorico(string path){
 var bak=path+".bak";if(!File.Exists(bak))return;
 var b=Bytes(bak);byte[] dados=null;
 try{dados=Abrir(b,chave);Validar(dados);
 var destino=path+".history."+DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff",System.Globalization.CultureInfo.InvariantCulture)+".bak";
 Trocar(destino,b);
 var historicos=Directory.GetFiles(Path.GetDirectoryName(path),Path.GetFileName(path)+".history.*.bak").OrderByDescending(File.GetLastWriteTimeUtc).ToList();
 foreach(var antigo in historicos.Skip(10))File.Delete(antigo);
 }finally{Array.Clear(b,0,b.Length);if(dados!=null)Array.Clear(dados,0,dados.Length);}
 }
 public static void Gravar(string path,List<Perfil> novos){
 byte[] plano;
 using(var ms=new MemoryStream()){xml.Serialize(ms,novos);plano=ms.ToArray();Array.Clear(ms.GetBuffer(),0,(int)ms.Length);}
 try{
 var b=Empacotar(plano,chave,sal);
 if(File.Exists(path)){
 PreservarHistorico(path);
 var anterior=Bytes(path);var dados=Abrir(anterior,chave);
 try{Validar(dados);}finally{Array.Clear(dados,0,dados.Length);}
 Trocar(path+".bak",anterior);
 }else if(!File.Exists(path+".bak"))Trocar(path+".bak",b);
 Trocar(path,b);
 }finally{Array.Clear(plano,0,plano.Length);}
 }
 internal static List<Perfil> Inicializar(string path,Func<string> pedir,bool converter){
 if(!File.Exists(path)){
 if(File.Exists(path+".bak")||(Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(path)))&&Directory.GetFiles(Path.GetDirectoryName(Path.GetFullPath(path)),Path.GetFileName(path)+".history.*.bak").Length>0))throw new IOException("Base ausente. Preserve o backup e restaure uma cópia antes de continuar.");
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
 foreach(var p in lista){p.Segredo=null;p.Saltos.Clear();p.Arquivo=null;p.ImprimirRdp=false;}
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
 if(p==null||p.Saltos.Count!=0||String.IsNullOrEmpty(p.Id)||mapa.ContainsKey(p.Id)||p.Tipo=="Externo"||!string.IsNullOrEmpty(p.Arquivo)||!string.IsNullOrEmpty(p.Segredo))throw new InvalidDataException("Perfil não permitido.");
 p.ImprimirRdp=false;p.Validar();p.Conferir();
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
 using(var f=new YumobaWindow{Text=titulo,ClientSize=new Size(480,confirmar?225:154),StartPosition=FormStartPosition.CenterScreen,MaximizeBox=false,MinimizeBox=false}){
 var t=new TextBox{Left=18,Top=57,Width=440,UseSystemPasswordChar=true,MaxLength=256};
 var u=new TextBox{Left=18,Top=115,Width=440,UseSystemPasswordChar=true,MaxLength=256};
 f.Controls.Add(new Label{Left=18,Top=12,Width=450,Height=42,Text=confirmar?"Use ao menos 12 caracteres. Guarde a senha com segurança. Não há recuperação sem ela.":"Digite a senha mestra para continuar."});f.Controls.Add(t);
 if(confirmar){f.Controls.Add(new Label{Left=18,Top=93,Width=440,Text="Confirme a nova senha"});f.Controls.Add(u);}
 var ok=new Button{Text="Continuar",Left=246,Top=f.ClientSize.Height-47,Width=100,Height=32};
 var sair=new Button{Text="Cancelar",Left=355,Top=ok.Top,Width=100,Height=32,DialogResult=DialogResult.Cancel};
 ok.Click+=delegate{if(confirmar&&(t.Text!=u.Text||t.Text.Trim().Length<12)){YumobaMessage.Show(f,"Confira o tamanho e a confirmação da senha.");return;}f.DialogResult=DialogResult.OK;};
 f.Controls.AddRange(new Control[]{ok,sair});f.AcceptButton=ok;f.CancelButton=sair;Noite.Aplicar(f);
 return f.ShowDialog()==DialogResult.OK?t.Text:null;
 }}
 internal static void Configurar(string path,List<Perfil> dados){
 string atual=null,nova=null;bool remover=false;
 if(chave!=null){
 var r=YumobaMessage.Show("Alterar a senha mestra?\nSim = alterar. Não = remover. Cancelar = manter.","Senha mestra",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button3);
 if(r==DialogResult.Cancel)return;remover=r==DialogResult.No;
 atual=Pedir("Senha mestra atual",false);if(atual==null)return;
 }
 if(!remover){nova=Pedir("Nova senha mestra",true);if(nova==null)return;}
 if(!File.Exists(path))Gravar(path,dados);
 Alterar(path,atual,nova);
 YumobaMessage.Show(remover?"Senha mestra removida. Proteção da conta Windows mantida.":"Senha mestra configurada para esta versão. Guarde-a em local seguro.");
 }

 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool MoveFileEx(string origem,string destino,int flags);
}


// Uma camada tem seu próprio shell, monitor, navegador e encaminhamento.
internal sealed class CamadasSSH {
 readonly TabPage tab;
 readonly Action estado;
 readonly string dir;
 readonly bool debug;
 readonly List<Nivel> pilha=new List<Nivel>();
 sealed class Nivel {
  internal Panel painel;
  internal Shell terminal;
  internal Perfil perfil;
  internal string titulo;
  internal object contexto;
  internal bool encerrou;
 }
 internal CamadasSSH(TabPage pagina,string pasta,bool log,Action atualizar){
  tab=pagina;dir=pasta;debug=log;estado=atualizar;
 }
 internal static Shell Ativo(TabPage t){
  if(t==null||t.IsDisposed)return null;
  var painel=t.Controls["SessaoSSH"] as Panel;
  return painel==null?null:painel.Controls["TerminalSSH"] as Shell;
 }
 internal Action<Shell,Perfil,Perfil,Panel> Teste {get;set;}
 internal Action<TabPage> FecharAba, AoConectar;
 internal Action<TabPage,Perfil> PrepararRede;
 void PararPontes(Control pai){
  foreach(var ponte in pai.Controls.OfType<Shell>().Where(x=>x.Name!="TerminalSSH").ToArray())ponte.Dispose();
 }
 void Reconectar(Nivel n){
  if(tab.IsDisposed||pilha.LastOrDefault()!=n||!n.encerrou)return;
  var perfil=n.perfil.Copia();RegistroLocal.Gravar("SSH","Info","Reconectando",perfil.Host);
  if(perfil.Temporaria)perfil.Segredo=null;
  perfil.Ponte=0;
  bool raiz=pilha.Count==1;
  pilha.RemoveAt(pilha.Count-1);
  n.painel.Name="Encerrada";
  try{
   if(raiz&&PrepararRede!=null){
    tab.Text="SSH · "+perfil.Nome.Replace("&","&&");
    PrepararRede(tab,perfil);
   }
   Entrar(perfil);
   n.painel.Dispose();
  }catch{
   if(raiz)PararPontes(tab);
   while(pilha.Count>0&&pilha.Last().encerrou&&pilha.Last().painel.IsDisposed)pilha.RemoveAt(pilha.Count-1);
   if(pilha.Count>0){pilha.Last().painel.Hide();pilha.Last().painel.Name="EmEspera";pilha.Last().terminal.EmSalto=true;}
   pilha.Add(n);n.painel.Name="SessaoSSH";n.painel.Show();n.painel.BringToFront();
   tab.Text=n.titulo;tab.Tag=n.contexto;throw;
  }
 }
 internal void Entrar(Perfil p){
  if(tab.IsDisposed)return;
  var anterior=pilha.LastOrDefault();
  if(p.X11&&YumobaMessage.Show(tab,"Permitir que aplicativos de "+p.Host+" usem o servidor X local? Um servidor remoto não confiável pode acessar janelas e entradas desse display. Use um display isolado.","X11 • confirmar destino",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)throw new InvalidOperationException("Conexão com X11 cancelada.");
  if(pilha.Count>=8)throw new InvalidOperationException("Limite de oito níveis de SSH por aba.");
  p=p.Copia();
  p.Validar();
  if(anterior!=null){
   p.Via=anterior.perfil.Id;
   p.RaizSSH=anterior.perfil.RaizSSH??anterior.perfil.Id;
   p.RotaSSH=anterior.perfil.ChaveRota();
   p.ConsultarSalto=anterior.perfil.ConsultarSalto;
   p.PersistirSalto=anterior.perfil.PersistirSalto;
   p.CtrlH=anterior.perfil.CtrlH;
   p.DesativarMonitor=anterior.perfil.DesativarMonitor;
   p.DesativarArquivos=anterior.perfil.DesativarArquivos;
  }
  if(anterior!=null)p.EntradaRota=pilha[0].perfil;
  var n=new Nivel{perfil=p,painel=new Panel{Dock=DockStyle.Fill},terminal=new Shell{Name="TerminalSSH"}};
  string id=p.Host+(p.Porta=="22"?"":":"+p.Porta);
  n.titulo=anterior==null?tab.Text:"SSH · "+id+" via "+anterior.perfil.Host;
  n.contexto=anterior==null?tab.Tag:new Perfil{Tipo="SSH",Nome=p.Nome,Host=p.Host,Usuario=p.Usuario,Porta=p.Porta,Via=p.Via,Temporaria=true};
  n.terminal.AoConectar=()=>{if(AoConectar!=null&&pilha.LastOrDefault()==n&&!n.encerrou)AoConectar(tab);};
  n.terminal.Salto=dest=>{if(pilha.LastOrDefault()==n&&!n.encerrou)Entrar(dest);};
  n.terminal.FimSSH=erro=>{
   if(tab.IsDisposed||!pilha.Contains(n))return;
   n.encerrou=true;
   if(n.terminal.Inativa||n.terminal.InatividadeRemota())RegistroLocal.Gravar("SSH","Aviso",n.terminal.Inativa?"Tempo limite local":"Inatividade remota",n.perfil.Host);
   bool salto=pilha.IndexOf(n)>0;
   if(salto)PararPontes(n.painel);else PararPontes(tab);
   if(!salto||n.terminal.OferecerRetomada()){
    n.terminal.MostrarFim(delegate{
     if(tab.IsDisposed||pilha.LastOrDefault()!=n)return;
     if(salto)Voltar();else if(FecharAba!=null)FecharAba(tab);else tab.Dispose();
    },()=>Reconectar(n),salto);
   }else if(n==pilha.Last()&&pilha.Count>1){
    Voltar();
    if(erro!=null&&!tab.IsDisposed)YumobaMessage.Show(tab,"Não foi possível manter a conexão com "+id+".\n"+erro,"SSH • retorno à conexão anterior");
   }
  };
  pilha.Add(n);
  try{
   if(anterior!=null){anterior.terminal.EmSalto=true;anterior.painel.Name="EmEspera";anterior.painel.Visible=false;}
   n.painel.Name="SessaoSSH";tab.Controls.Add(n.painel);n.painel.BringToFront();
   n.painel.Controls.Add(n.terminal);
   if(!p.DesativarArquivos)n.terminal.AttachFiles(n.painel,id);
   if(!p.DesativarMonitor)n.terminal.AttachMonitor(n.painel,id);
   if(anterior!=null){
    var voltar=new Button{Text="‹  Voltar a "+anterior.perfil.Host+"      |      "+p.Usuario+"@"+id,
     Dock=DockStyle.Top,Height=28,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(16,53,68),ForeColor=Color.White,TextAlign=ContentAlignment.MiddleLeft};
    voltar.Click+=delegate{if(pilha.LastOrDefault()==n&&YumobaMessage.Show(tab,"Encerrar a conexão com "+id+" e voltar ao servidor anterior?","SSH",MessageBoxButtons.YesNo)==DialogResult.Yes&&pilha.LastOrDefault()==n)Voltar();};
    n.painel.Controls.Add(voltar);
    p.AoIdentificar=usuario=>{
     if(tab.IsDisposed||n.painel.IsDisposed)return;
     ((Perfil)n.contexto).Usuario=usuario;((Perfil)n.contexto).Nome=usuario+"@"+p.Host;
     n.terminal.LoginAtual(usuario);
     voltar.Text="‹  Voltar a "+anterior.perfil.Host+"      |      "+usuario+"@"+id;
     estado();
    };
   }
   tab.Text=n.titulo;tab.Tag=n.contexto;estado();
   if(Teste!=null)Teste(n.terminal,p,anterior==null?null:anterior.perfil,n.painel);
   else{
    if(anterior!=null)p.Ponte=Shell.Ponte(n.painel,anterior.perfil.Copia(),p.Host,int.Parse(p.Porta),0,dir,p);
    n.terminal.Abrir(p,dir,debug);
   }
  }catch{
   if(pilha.LastOrDefault()==n){
    pilha.RemoveAt(pilha.Count-1);n.painel.Dispose();
    if(anterior!=null){anterior.terminal.EmSalto=false;anterior.painel.Name="SessaoSSH";anterior.painel.Show();tab.Tag=anterior.contexto;tab.Text=anterior.titulo;}
   }
   throw;
  }
 }
 void Voltar(){
  if(tab.IsDisposed||pilha.Count<2)return;
  Nivel n;
  do{
   var antigo=pilha.Last();pilha.RemoveAt(pilha.Count-1);
   antigo.terminal.FimSSH=null;antigo.painel.Dispose();
   n=pilha.Last();
  }while(n.encerrou&&pilha.Count>1);
  n.terminal.EmSalto=false;n.painel.Name="SessaoSSH";n.painel.Visible=true;n.painel.BringToFront();
  tab.Text=n.titulo;tab.Tag=n.contexto;
  n.terminal.ReativarAba();if(tab.Visible)n.terminal.Focus();estado();
 }
}

internal static class Grupos{
 internal static string Limpar(string nome){
  string v=(nome??"").Trim();
  return String.Equals(v,"Windows",StringComparison.OrdinalIgnoreCase)?"Windows":v;
 }
 internal static string[] Nomes(IEnumerable<Perfil> perfis){
  return perfis.Select(q=>Limpar(q.Grupo)).Where(x=>x!="").Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase).ToArray();
 }
 internal static string Nome(string valor,IEnumerable<Perfil> perfis){
  var v=Limpar(valor);return Nomes(perfis).FirstOrDefault(x=>String.Equals(v,x,StringComparison.OrdinalIgnoreCase))??v;
 }
 internal static void Normalizar(List<Perfil> perfis){
  var mapa=Nomes(perfis).ToDictionary(x=>x,x=>x,StringComparer.OrdinalIgnoreCase);
  foreach(var p in perfis){var chave=Limpar(p.Grupo);p.Grupo=chave==""?"":mapa[chave];}
 }
 internal static List<Perfil> Organizar(List<Perfil> originais,string anterior,string novo,HashSet<string> ids){
  var lista=originais.Select(x=>x.Copia()).ToList();novo=Limpar(novo);
  foreach(var p in lista){
   if(ids.Contains(p.Id))p.Grupo=novo;
   else if(anterior!=""&&String.Equals(Limpar(p.Grupo),anterior,StringComparison.OrdinalIgnoreCase))p.Grupo="";
  }
  Normalizar(lista);return lista;
 }
}
class YumobaWindow:Form{
 const int Altura=34;
 Panel barra;
 Label legenda;
 bool ampliado;
 [DllImport("user32.dll")]static extern bool ReleaseCapture();
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 public YumobaWindow(){
  FormBorderStyle=FormBorderStyle.None;BackColor=UI.Fundo;ForeColor=UI.Texto;Font=UI.Fonte();AutoScaleMode=AutoScaleMode.None;
  barra=new Panel{Dock=DockStyle.Top,Height=Altura,BackColor=Color.FromArgb(10,13,18)};
  var logo=new PictureBox{Image=Simbolos.Imagem(Aparencia.icone,24),SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(9,5,24,24)};
  logo.Disposed+=delegate{logo.Image.Dispose();};
  legenda=new Label{Text="YUMOBA",Left=42,Top=0,Width=Width-84,Height=Altura,ForeColor=Color.FromArgb(231,241,248),BackColor=Color.Transparent,Font=UI.Fonte(13,true),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
  var fechar=UI.Btn(barra,"",Width-42,2,40,30,delegate{if(DialogResult==DialogResult.None)DialogResult=DialogResult.Cancel;Close();});
  fechar.Anchor=AnchorStyles.Top|AnchorStyles.Right;fechar.Image=UI.Icone("Fechar",16);fechar.AccessibleName="Fechar janela";
  fechar.FlatAppearance.MouseOverBackColor=Color.FromArgb(176,49,58);
  barra.Resize+=delegate{fechar.Left=barra.Width-42;legenda.Width=Math.Max(80,barra.Width-90);};
  barra.Controls.Add(logo);barra.Controls.Add(legenda);Controls.Add(barra);barra.BringToFront();
  foreach(Control c in new Control[]{barra,logo,legenda})c.MouseDown+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}};
 }
 protected override void OnControlAdded(ControlEventArgs e){
  base.OnControlAdded(e);if(barra==null||e.Control==barra||e.Control==legenda)return;
  if(e.Control.Dock==DockStyle.None)e.Control.Top+=Altura;
  barra.BringToFront();legenda.BringToFront();
 }
 protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);if(legenda!=null)legenda.Text="YUMOBA   /   "+Text.ToUpperInvariant();}
 protected override void OnShown(EventArgs e){base.OnShown(e);if(!ampliado){ClientSize=new Size(ClientSize.Width,ClientSize.Height+Altura);ampliado=true;}}
}
sealed class CentralAutenticacao:YumobaWindow {
 internal static bool IdValido(string id){
  Guid valor;return Guid.TryParseExact(id,"D",out valor)&&valor!=Guid.Empty;
 }
 static string Conta,Nome,Email,origemConta;
 static DateTimeOffset expira;
 readonly Label estado,identidade;
 readonly CheckBox manter;
 static bool restaurando;
 static int revisao;
 int revisaoVista;
 string memoria{get{return arquivo+".conta";}}
 byte[] ContextoConta(){return Encoding.UTF8.GetBytes("Yumoba/Entra/"+tenant+"/"+cliente);}
 internal void Lembrar(string identificador){
  if(String.IsNullOrWhiteSpace(identificador))throw new ArgumentException("Identificador ausente.");
  var bytes=Encoding.UTF8.GetBytes(identificador);
  try{Repositorio.Trocar(memoria,ProtectedData.Protect(bytes,ContextoConta(),DataProtectionScope.CurrentUser));}
  finally{Array.Clear(bytes,0,bytes.Length);}
 }
 internal string Lembrada(){
  if(!IdValido(tenant)||!IdValido(cliente)||!File.Exists(memoria))return null;
  try{
   if(new FileInfo(memoria).Length>16384)return null;
   var bytes=ProtectedData.Unprotect(File.ReadAllBytes(memoria),ContextoConta(),DataProtectionScope.CurrentUser);
   try{return Encoding.UTF8.GetString(bytes);}finally{Array.Clear(bytes,0,bytes.Length);}
  }catch(CryptographicException){return null;}catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
 }
 void Esquecer(){
  if(File.Exists(memoria))File.Delete(memoria);
  Desconectar();revisao++;Atualizar();
 }
 internal static bool MesmaConta(string esperado,string recebido){
  return !String.IsNullOrWhiteSpace(esperado)&&String.Equals(esperado,recebido,StringComparison.OrdinalIgnoreCase);
 }
 internal static async void AoAbrir(Form janela){
#if ENTRA
  try{
   if(!File.Exists(CaminhoPadrao()+".conta"))return;
   using(var tela=new CentralAutenticacao()){
    await tela.Restaurar(janela);
   }
  }catch(Exception){/* A conta Microsoft é opcional. O acesso local permanece disponível. */}
#else
  await System.Threading.Tasks.Task.CompletedTask;
#endif
 }
 readonly Button entrar,sair,configurar;
 readonly bool gerenciado;
 readonly string arquivo;
 string tenant,cliente;
 static void Desconectar(){Conta=Nome=Email=origemConta=null;expira=DateTimeOffset.MinValue;}
 static string Campo(System.Security.Claims.ClaimsPrincipal principal,string chave){
  var valor=principal==null?null:principal.FindFirst(chave);
  return valor==null?"":valor.Value.Replace("\r"," ").Replace("\n"," ").Trim();
 }
 internal void Identificar(System.Security.Claims.ClaimsPrincipal principal,string usuario,DateTimeOffset validade){
  Nome=Campo(principal,"name");Email=Campo(principal,"email");
  Conta=String.IsNullOrWhiteSpace(usuario)?Campo(principal,"preferred_username"):usuario;
  origemConta=tenant+"/"+cliente;expira=validade;
 }
 internal void Configurar(string t,string c){
  if(gerenciado||pendente!=null||Conta!=null)throw new InvalidOperationException("Configuração bloqueada.");
  if(!IdValido(t)||!IdValido(c)||String.Equals(t,c,StringComparison.OrdinalIgnoreCase))
   throw new ArgumentException("Informe dois identificadores públicos distintos no formato GUID.");
  if(tenant!=t||cliente!=c)Esquecer();
  Repositorio.Trocar(arquivo,Encoding.UTF8.GetBytes(t+"\r\n"+c+"\r\n"));
  tenant=t;cliente=c;Atualizar();
 }
 void EditarRegistro(){
  using(var f=new YumobaWindow{Text="Registro Microsoft Entra",ClientSize=new Size(566,306),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false}){
   UI.TextoEm(f,"Use apenas o registro do Yumoba aprovado pela TI. Não informe senhas, códigos do Authenticator ou segredos.",18,12,530,46);
   UI.TextoEm(f,"ID do diretório (Tenant ID)",18,65,530,22,true).TextAlign=ContentAlignment.MiddleLeft;
   var t=UI.CampoEm(f,"Tenant ID",18,90,530,tenant??"");
   UI.TextoEm(f,"ID do aplicativo (Client ID)",18,130,530,22,true).TextAlign=ContentAlignment.MiddleLeft;
   var c=UI.CampoEm(f,"Client ID",18,155,530,cliente??"");
   UI.TextoEm(f,"Os IDs públicos ficam neste perfil do Windows. A conta é opcional.",18,195,530,40);
   f.CancelButton=UI.Btn(f,"Cancelar",304,250,110,34,f.Close);
   f.AcceptButton=UI.Btn(f,"Salvar IDs",424,250,124,34,delegate{Configurar(t.Text.Trim(),c.Text.Trim());f.Close();},true);
   f.ShowDialog(this);
  }
 }
 System.Threading.CancellationTokenSource pendente;
 internal static void Abrir(Form dono){
  using(var tela=new CentralAutenticacao())tela.ShowDialog(dono);
 }
 Label Texto(Panel p,string valor,int y,int altura,bool titulo=false){
  var l=UI.TextoEm(p,valor,18,y,p.Width-36,altura,titulo);
  l.TextAlign=ContentAlignment.MiddleLeft;
  if(titulo){l.Font=UI.Fonte(15,true);l.ForeColor=UI.Azul;}
  return l;
 }
 static string CaminhoPadrao(){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Yumoba","v6","entra.ids");}
 internal CentralAutenticacao():this(CaminhoPadrao()){}
 internal CentralAutenticacao(string caminho){
  arquivo=caminho;
  tenant=Environment.GetEnvironmentVariable("YUMOBA_ENTRA_TENANT_ID");
  cliente=Environment.GetEnvironmentVariable("YUMOBA_ENTRA_CLIENT_ID");
  gerenciado=!String.IsNullOrWhiteSpace(tenant)||!String.IsNullOrWhiteSpace(cliente);
  if(!gerenciado&&File.Exists(arquivo)){
   try{
    var ids=File.ReadLines(arquivo).Take(3).ToArray();
    if(ids.Length==2&&IdValido(ids[0])&&IdValido(ids[1])){tenant=ids[0];cliente=ids[1];}
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  Text="Central de autenticação";ClientSize=new Size(624,500);
  StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
  var proxy=UI.Por(this,new Panel{BackColor=UI.Area},14,225,596,212);
  Texto(proxy,"Senhasegura   /   Acesso RDP",9,26,true);
  Texto(proxy,"Código de seis dígitos",40,21,true);
  Texto(proxy,"Abra o Microsoft Authenticator no celular e digite o código atual da conta corporativa na tela do proxy. O Yumoba não lê nem salva esse código.",62,43);
  Texto(proxy,"Autenticação externa",109,23,true);
  Texto(proxy,"Se o proxy oferecer essa opção, use o QR ou o endereço exibido na sessão que você iniciou. Confira o domínio e o aplicativo antes de aprovar.",134,43);
  UI.Btn(proxy,"Guia oficial do senhasegura",18,178,235,28,()=>AbrirPaginaOficial("https://docs.senhasegura.io/docs/how-to-access-proxies-with-device-authorization"));
  UI.Btn(proxy,"Autorização Microsoft no navegador",265,178,313,28,delegate{
   if(YumobaMessage.Show(this,"A tela de autenticação externa do RDP que você iniciou indica microsoft.com/devicelogin?\n\nUse apenas o código de dispositivo dessa tela. Não digite o código de seis dígitos do Authenticator nesse campo.","Confirmar endereço do proxy",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   AbrirPaginaOficial("https://microsoft.com/devicelogin");
  });
  var ms=UI.Por(this,new Panel{BackColor=UI.Area},14,12,596,203);
  Texto(ms,"Conta Microsoft   /   Login opcional",9,26,true);
  estado=Texto(ms,"",39,24,true);estado.Name="EstadoEntra";
  identidade=Texto(ms,"",64,46);identidade.Name="IdentidadeEntra";
  entrar=UI.Btn(ms,"Entrar com Microsoft",18,116,196,34,Entrar,true);entrar.Name="EntrarEntra";
  sair=UI.Btn(ms,"Desconectar",222,116,145,34,Esquecer);
  sair.Name="SairEntra";sair.AccessibleDescription="Desconecta apenas do Yumoba.";
  configurar=UI.Btn(ms,"Configurar IDs",375,116,202,34,EditarRegistro);configurar.Name="ConfigurarEntra";
  manter=UI.Check(ms,"Manter conectado neste Windows",18,160,296,true);
  manter.Name="ManterEntra";
  var aviso=UI.TextoEm(ms,"O RDP pode exigir MFA.",318,157,260,33);
  aviso.TextAlign=ContentAlignment.MiddleRight;aviso.ForeColor=UI.Fraco;
  UI.Btn(this,"Métodos de segurança",14,452,205,34,()=>AbrirPaginaOficial("https://mysignins.microsoft.com/security-info"));
  UI.Btn(this,"Requisitos para a TI",230,452,200,34,()=>YumobaMessage.Show(this,
   "Solicite o registro do Yumoba como cliente público de desktop no Microsoft Entra ID. Peça o ID do diretório e o ID do aplicativo.\n\nRedirecionamento WAM para a TI configurar\nms-appx-web://microsoft.aad.brokerplugin/{client_id}\n\nNão é necessário um segredo de aplicativo.","Login Microsoft"));
  var fechar=UI.Btn(this,"Voltar",500,452,110,34,Close);CancelButton=fechar;
  var relogio=new Timer{Interval=1000};
  relogio.Tick+=async delegate{
   if(pendente!=null)return;
   if(revisaoVista!=revisao)Atualizar();
   if(Conta!=null&&DateTimeOffset.UtcNow>=expira){
    Atualizar();
#if ENTRA
    await Restaurar(this);
#endif
   }
  };
  Shown+=async delegate{
   relogio.Start();
#if ENTRA
   if(Conta==null&&File.Exists(memoria))await Restaurar(this);
#endif
  };
  Disposed+=delegate{relogio.Dispose();};
  FormClosing+=delegate{if(pendente!=null)pendente.Cancel();};
  Atualizar();
 }
 static void AbrirPaginaOficial(string destino){Process.Start(new ProcessStartInfo(destino){UseShellExecute=true});}
 void Atualizar(){
  if(DateTimeOffset.UtcNow>=expira||origemConta!=tenant+"/"+cliente)Desconectar();
  bool habilitado=IdValido(tenant)&&IdValido(cliente)&&!String.Equals(tenant,cliente,StringComparison.OrdinalIgnoreCase);
#if !ENTRA
  habilitado=false;
#endif
  revisaoVista=revisao;
  bool salva=File.Exists(memoria);
  bool livre=pendente==null&&!restaurando;
  entrar.Enabled=habilitado&&Conta==null&&livre;
  manter.Enabled=entrar.Enabled;
  if(Conta!=null)manter.Checked=salva;
  entrar.BackColor=entrar.Enabled?UI.Ativo:UI.Barra;
  configurar.BackColor=!habilitado&&!gerenciado?UI.Ativo:UI.Barra;
  sair.Enabled=(Conta!=null||salva)&&livre;
  sair.Text=Conta==null&&salva?"Esquecer conta":"Desconectar";
  configurar.Enabled=!gerenciado&&Conta==null&&livre;
  configurar.Text=gerenciado?"Gerenciado pela TI":"Configurar IDs";
  if(restaurando){estado.Text="Reconectando…";identidade.Text="Verificando a conta escolhida com o Windows.";return;}
  estado.Text=Conta!=null?"Conectado":habilitado?"Desconectado":"Login indisponível • falta configurar o Microsoft Entra";
  identidade.Text=Conta!=null?(Nome.Length>0?Nome:"Conta corporativa")+"\n"+(Email.Length>0?"E-mail · "+Email:Conta.Length>0?"Usuário · "+Conta:"E-mail não informado"):
    habilitado&&salva?"Não foi possível restaurar a sessão. Verifique a rede e clique em Entrar com Microsoft para confirmar a conta.":
    habilitado?"Entre pelo seletor de contas do Windows quando quiser. Você pode continuar usando o Yumoba sem login.":
    gerenciado?"Configuração incompleta. Peça à TI que confira os dois IDs do Microsoft Entra.":"Peça à TI o registro do Yumoba. Em Configurar IDs, informe o Tenant ID e o Client ID do aplicativo. Isso não altera o acesso RDP.";
 }
#if ENTRA
 internal static IPublicClientApplication Criar(string tenant,string cliente,IntPtr hwnd){
  if(!IdValido(tenant)||!IdValido(cliente))throw new ArgumentException();
  return PublicClientApplicationBuilder.Create(cliente)
   .WithAuthority("https://login.microsoftonline.com/"+tenant)
   .WithRedirectUri("ms-appx-web://microsoft.aad.brokerplugin/"+cliente)
   .WithParentActivityOrWindow(()=>hwnd)
   .WithBroker(new BrokerOptions(BrokerOptions.OperatingSystems.Windows){ListOperatingSystemAccounts=true}).Build();
 }
 static readonly string[] escopos={"openid","profile","email"};
 internal async System.Threading.Tasks.Task Restaurar(Form janela){
  if(restaurando||pendente!=null||Conta!=null||janela.IsDisposed)return;
  var id=Lembrada();if(String.IsNullOrWhiteSpace(id))return;
  restaurando=true;revisao++;if(Visible)Atualizar();
  try{
   using(var limite=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(20))){
    var app=Criar(tenant,cliente,janela.Handle);
    var busca=app.GetAccountsAsync();
    if(await System.Threading.Tasks.Task.WhenAny(busca,System.Threading.Tasks.Task.Delay(20000,limite.Token))!=busca)return;
    var contas=await busca;
    if(limite.IsCancellationRequested||janela.IsDisposed)return;
    var conta=contas.FirstOrDefault(x=>x.HomeAccountId!=null&&MesmaConta(id,x.HomeAccountId.Identifier));
    if(conta==null)return;
    var resposta=await app.AcquireTokenSilent(escopos,conta).ExecuteAsync(limite.Token);
    if(janela.IsDisposed||limite.IsCancellationRequested||resposta.Account==null||resposta.Account.HomeAccountId==null||
       !MesmaConta(id,resposta.Account.HomeAccountId.Identifier)||!MesmaConta(id,Lembrada())||
       !String.Equals(resposta.TenantId,tenant,StringComparison.OrdinalIgnoreCase)||resposta.ExpiresOn<=DateTimeOffset.UtcNow)return;
    Identificar(resposta.ClaimsPrincipal,resposta.Account.Username,resposta.ExpiresOn);
   }
  }catch(MsalException){}catch(OperationCanceledException){}catch(Exception){/* Sem confirmação, manter desconectado. */}
  finally{restaurando=false;revisao++;if(!IsDisposed)Atualizar();}
 }
 async void Entrar(){
  if(!entrar.Enabled||pendente!=null||restaurando)return;
  var cancelamento=pendente=new System.Threading.CancellationTokenSource();
  cancelamento.CancelAfter(TimeSpan.FromMinutes(3));
  entrar.Enabled=sair.Enabled=manter.Enabled=configurar.Enabled=false;estado.Text="Aguardando a Microsoft…";identidade.Text="Conclua a autenticação na janela do Windows ou feche esta tela para cancelar.";
  string erro=null;
  try{
   var app=Criar(tenant,cliente,Handle);
   var resposta=await app.AcquireTokenInteractive(escopos)
    .WithPrompt(Prompt.SelectAccount).ExecuteAsync(cancelamento.Token);
   if(cancelamento.IsCancellationRequested||IsDisposed)return;
   if(!String.Equals(resposta.TenantId,tenant,StringComparison.OrdinalIgnoreCase)||resposta.Account==null)
    throw new InvalidOperationException();
   if(resposta.ExpiresOn<=DateTimeOffset.UtcNow)throw new InvalidOperationException();
   if(File.Exists(memoria))File.Delete(memoria);
   Identificar(resposta.ClaimsPrincipal,resposta.Account.Username,resposta.ExpiresOn);
   if(manter.Checked){
    try{Lembrar(resposta.Account.HomeAccountId==null?null:resposta.Account.HomeAccountId.Identifier);}
    catch(Exception){erro="Login concluído apenas nesta execução. Não foi possível guardar a preferência.";}
   }
  }catch(OperationCanceledException){erro="Login cancelado ou tempo esgotado.";}
   catch(MsalException ex){erro=ex.ErrorCode=="authentication_canceled"?"Login cancelado.":"A Microsoft não concluiu o login. Confira o registro com a TI.";}
   catch(Exception){erro="Não foi possível iniciar o login. Verifique o componente de autenticação do Windows.";}
  finally{pendente=null;cancelamento.Dispose();if(!IsDisposed){Atualizar();if(erro!=null)identidade.Text=erro;}}
 }
#else
 void Entrar(){}
#endif
}

static class YumobaMessage{
 static DialogResult Mostrar(IWin32Window dono,string texto,string titulo,MessageBoxButtons botoes,MessageBoxDefaultButton padrao){
  texto=texto??"";titulo=String.IsNullOrWhiteSpace(titulo)?"Yumoba":titulo;
  var medir=TextRenderer.MeasureText(texto,UI.Fonte(14),new Size(460,180),TextFormatFlags.WordBreak|TextFormatFlags.NoPadding);
  int altura=Math.Max(150,Math.Min(230,medir.Height+72));
  using(var f=new YumobaWindow{Text=titulo,ClientSize=new Size(500,altura),StartPosition=dono==null?FormStartPosition.CenterScreen:FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false}){
   var textoUI=new Label{Left=20,Top=14,Width=460,Height=altura-67,Text=texto,ForeColor=UI.Texto,BackColor=Color.Transparent,Font=UI.Fonte(14),AutoEllipsis=true};
   f.Controls.Add(textoUI);
   var escolhas=new List<KeyValuePair<string,DialogResult>>();
   switch(botoes){
    case MessageBoxButtons.OKCancel:escolhas.Add(new KeyValuePair<string,DialogResult>("Cancelar",DialogResult.Cancel));escolhas.Add(new KeyValuePair<string,DialogResult>("OK",DialogResult.OK));break;
    case MessageBoxButtons.YesNo:escolhas.Add(new KeyValuePair<string,DialogResult>("Não",DialogResult.No));escolhas.Add(new KeyValuePair<string,DialogResult>("Sim",DialogResult.Yes));break;
    case MessageBoxButtons.YesNoCancel:escolhas.Add(new KeyValuePair<string,DialogResult>("Cancelar",DialogResult.Cancel));escolhas.Add(new KeyValuePair<string,DialogResult>("Não",DialogResult.No));escolhas.Add(new KeyValuePair<string,DialogResult>("Sim",DialogResult.Yes));break;
    case MessageBoxButtons.RetryCancel:escolhas.Add(new KeyValuePair<string,DialogResult>("Cancelar",DialogResult.Cancel));escolhas.Add(new KeyValuePair<string,DialogResult>("Tentar novamente",DialogResult.Retry));break;
    default:escolhas.Add(new KeyValuePair<string,DialogResult>("OK",DialogResult.OK));break;
   }
   int largura=escolhas.Count==3?118:escolhas.Count==1?120:138,gap=8,total=escolhas.Count*largura+(escolhas.Count-1)*gap,x=500-total-18;
   Button primeiro=null,cancelar=null;
   foreach(var opcao in escolhas){
    var item=opcao;var b=UI.Btn(f,item.Key,x,altura-49,largura,34,delegate{f.DialogResult=item.Value;f.Close();},item.Value==DialogResult.Yes||item.Value==DialogResult.OK);
    if(primeiro==null)primeiro=b;if(item.Value==DialogResult.Cancel)cancelar=b;
    x+=largura+gap;
   }
   f.AcceptButton=primeiro;f.CancelButton=cancelar;
   return dono==null?f.ShowDialog():f.ShowDialog(dono);
  }
 }
 public static DialogResult Show(string texto){return Mostrar(null,texto,"Yumoba",MessageBoxButtons.OK,MessageBoxDefaultButton.Button1);}
 public static DialogResult Show(string texto,string titulo){return Mostrar(null,texto,titulo,MessageBoxButtons.OK,MessageBoxDefaultButton.Button1);}
 public static DialogResult Show(string texto,string titulo,MessageBoxButtons botoes){return Mostrar(null,texto,titulo,botoes,MessageBoxDefaultButton.Button1);}
  public static DialogResult Show(string texto,string titulo,MessageBoxButtons botoes,MessageBoxIcon icone){return Mostrar(null,texto,titulo,botoes,MessageBoxDefaultButton.Button1);}
 public static DialogResult Show(string texto,string titulo,MessageBoxButtons botoes,MessageBoxIcon icone,MessageBoxDefaultButton padrao){return Mostrar(null,texto,titulo,botoes,padrao);}
 public static DialogResult Show(IWin32Window dono,string texto){return Mostrar(dono,texto,"Yumoba",MessageBoxButtons.OK,MessageBoxDefaultButton.Button1);}
 public static DialogResult Show(IWin32Window dono,string texto,string titulo){return Mostrar(dono,texto,titulo,MessageBoxButtons.OK,MessageBoxDefaultButton.Button1);}
 public static DialogResult Show(IWin32Window dono,string texto,string titulo,MessageBoxButtons botoes){return Mostrar(dono,texto,titulo,botoes,MessageBoxDefaultButton.Button1);}
  public static DialogResult Show(IWin32Window dono,string texto,string titulo,MessageBoxButtons botoes,MessageBoxIcon icone){return Mostrar(dono,texto,titulo,botoes,MessageBoxDefaultButton.Button1);}
 public static DialogResult Show(IWin32Window dono,string texto,string titulo,MessageBoxButtons botoes,MessageBoxIcon icone,MessageBoxDefaultButton padrao){return Mostrar(dono,texto,titulo,botoes,padrao);}
}
static class IconeDaBarra {
 [StructLayout(LayoutKind.Sequential,Pack=4)]
 struct Chave {public Guid formato;public uint id;}
 [StructLayout(LayoutKind.Explicit,Size=24)]
 struct Valor {[FieldOffset(0)]public ushort tipo;[FieldOffset(8)]public IntPtr texto;}
 [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Propriedades{
  void GetCount(out uint n);
  void GetAt(uint i,out Chave chave);
  void GetValue(ref Chave chave,out Valor v);
  void SetValue(ref Chave chave,ref Valor v);
  void Commit();
 }
 [DllImport("shell32.dll")]static extern int SHGetPropertyStoreForWindow(IntPtr hwnd,ref Guid iid,out Propriedades p);
 [DllImport("ole32.dll")]static extern int PropVariantClear(ref Valor v);
 static Chave Campo(uint id){return new Chave{formato=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),id=id};}
 static void Escrever(Propriedades p,uint id,string texto){
  var chave=Campo(id);var v=new Valor();
  if(texto!=null){v.tipo=31;v.texto=Marshal.StringToCoTaskMemUni(texto);}
  try{p.SetValue(ref chave,ref v);}finally{PropVariantClear(ref v);}
 }
 internal static string Definir(IntPtr janela,int id,string dir,bool limpar){
  string caminho=null;
  if(!limpar){
   var pasta=Path.Combine(dir,"IconesBarra");Directory.CreateDirectory(pasta);
   caminho=Path.GetFullPath(Path.Combine(pasta,"Yumoba-"+id+".ico"));
   if(!File.Exists(caminho)){
    var tmp=caminho+"."+Guid.NewGuid().ToString("N");
    try{Simbolos.Exportar(id,tmp);File.Move(tmp,caminho);}finally{if(File.Exists(tmp))File.Delete(tmp);}
   }
  }
  var iid=typeof(Propriedades).GUID;Propriedades p;
  Marshal.ThrowExceptionForHR(SHGetPropertyStoreForWindow(janela,ref iid,out p));
  try{
   bool teste=Path.GetFileName(dir)!="v6";
   Escrever(p,2,limpar?null:"\""+Application.ExecutablePath+"\"");
   Escrever(p,3,limpar?null:caminho+",0");
   Escrever(p,4,limpar?null:(teste?"Yumoba":"Yumoba"));
   Escrever(p,5,limpar?null:(teste?"Yumoba.Testes.Icone":"Yumoba.Windows.Icone")+id);
   p.Commit();
   if(limpar)return null;
   var chave=Campo(3);Valor lido;p.GetValue(ref chave,out lido);
   try{return lido.tipo==31?Marshal.PtrToStringUni(lido.texto):null;}finally{PropVariantClear(ref lido);}
  }finally{Marshal.ReleaseComObject(p);}
 }
}


class Painel:Form{

 [System.Runtime.InteropServices.DllImport("dwmapi.dll", PreserveSig=true)]
 static extern int DwmSetWindowAttribute(IntPtr hwnd,int atributo,ref int valor,int tamanho);
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);AtualizarIconesWindows();try{int corBorda=10|(13<<8)|(18<<16);DwmSetWindowAttribute(Handle,34,ref corBorda,sizeof(int));}catch{}}
  protected override CreateParams CreateParams{get{var cp=base.CreateParams;if(telaCheia)cp.Style&=~0x00040000;else cp.Style|=0x00040000;return cp;}}
  const int WM_NCHITTEST=0x84,HTLEFT=10,HTRIGHT=11,HTTOP=12,HTTOPLEFT=13,HTTOPRIGHT=14,HTBOTTOM=15,HTBOTTOMLEFT=16,HTBOTTOMRIGHT=17;
  protected override void WndProc(ref Message m){
   if(m.Msg==0x7f&&iconeAtual!=null&&iconePequeno!=null){
    m.Result=m.WParam==(IntPtr)1?iconeAtual.Handle:iconePequeno.Handle;return;
   }
   if(barraCriada!=0&&m.Msg==barraCriada){base.WndProc(ref m);AtualizarIconesWindows();return;}
   if(!telaCheia&&m.Msg==WM_NCHITTEST&&WindowState==FormWindowState.Normal){
    long lp=m.LParam.ToInt64();var p=PointToClient(new Point(unchecked((short)(lp&0xffff)),unchecked((short)((lp>>16)&0xffff))));const int e=7;
    bool l=p.X<e,r=p.X>=ClientSize.Width-e,t=p.Y<e,b=p.Y>=ClientSize.Height-e;
    if(t&&l)m.Result=(IntPtr)HTTOPLEFT;else if(t&&r)m.Result=(IntPtr)HTTOPRIGHT;
    else if(b&&l)m.Result=(IntPtr)HTBOTTOMLEFT;else if(b&&r)m.Result=(IntPtr)HTBOTTOMRIGHT;
    else if(l)m.Result=(IntPtr)HTLEFT;else if(r)m.Result=(IntPtr)HTRIGHT;
    else if(t)m.Result=(IntPtr)HTTOP;else if(b)m.Result=(IntPtr)HTBOTTOM;
    if(l||r||t||b)return;
   }
   base.WndProc(ref m);
  }
  bool menuMovendo,menuRedimensionando,menuRestaurarAoArrastar;
  Point menuInicioMouse,menuOffset;
  Size menuInicioTamanho;
  Control barraEmArraste;
  bool AreaLivreDaBarra(Control barra,Point local){
   if(barra==menu){var item=menu.GetItemAt(local);return item==null||item.Name=="YumobaMenuLogo";}
   if(barra!=barraAbas||barraAbas.GetChildAtPoint(local)!=null)return false;
   if(local.X<99)return true;
   int pos=(local.X-99)%168,coluna=(local.X-99)/168;
   return coluna>=Visiveis()||primeiro+coluna>=abas.TabCount||pos<142;
  }
  void MenuMouseDown(object sender,MouseEventArgs e){
   var barra=sender as Control;if(telaCheia||e.Button!=MouseButtons.Left||barra==null||!AreaLivreDaBarra(barra,e.Location))return;
   menuInicioMouse=Cursor.Position;menuInicioTamanho=Size;menuOffset=new Point(Cursor.Position.X-Left,Cursor.Position.Y-Top);
   menuRestaurarAoArrastar=WindowState==FormWindowState.Maximized;
   menuRedimensionando=(ModifierKeys&Keys.Control)!=0;menuMovendo=!menuRedimensionando;barraEmArraste=barra;barra.Capture=true;
  }
  void MenuMouseDoubleClick(object sender,MouseEventArgs e){var barra=sender as Control;if(barra==null||!AreaLivreDaBarra(barra,e.Location))return;barra.Capture=false;barraEmArraste=null;menuMovendo=false;menuRedimensionando=false;AlternarMaximizar();}
  void MenuMouseMove(object sender,MouseEventArgs e){
   if(barraEmArraste==null||!barraEmArraste.Capture||(!menuMovendo&&!menuRedimensionando)||e.Button!=MouseButtons.Left)return;
   var ponto=Cursor.Position;int dx=ponto.X-menuInicioMouse.X,dy=ponto.Y-menuInicioMouse.Y;
   if(Math.Abs(dx)<SystemInformation.DragSize.Width/2&&Math.Abs(dy)<SystemInformation.DragSize.Height/2)return;
   if(menuRestaurarAoArrastar){
    WindowState=FormWindowState.Normal;menuRestaurarAoArrastar=false;menuInicioTamanho=Size;
    if(menuMovendo)menuOffset=new Point(Width/2,Math.Max(20,menu.Top+menu.Height/2));
    else{menuInicioMouse=ponto;return;}
   }
   if(menuRedimensionando)Size=new Size(Math.Max(MinimumSize.Width,menuInicioTamanho.Width+dx),Math.Max(MinimumSize.Height,menuInicioTamanho.Height+dy));
   else{
    var monitor=Screen.FromPoint(ponto).Bounds;
    if(ponto.Y<=monitor.Top+1){WindowState=FormWindowState.Maximized;barraEmArraste.Capture=false;barraEmArraste=null;menuMovendo=false;menuRedimensionando=false;menuRestaurarAoArrastar=false;return;}
    Location=new Point(ponto.X-menuOffset.X,ponto.Y-menuOffset.Y);
   }
  }
  void MenuMouseUp(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left&&sender==barraEmArraste){barraEmArraste.Capture=false;barraEmArraste=null;menuMovendo=false;menuRedimensionando=false;menuRestaurarAoArrastar=false;}}
 void AlternarMaximizar(){if(telaCheia){RestaurarTela();return;}
  WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;
 }
 ToolStripButton ControleJanela(string nome,string icone,Action acao){
  var b=new ToolStripButton{AccessibleName=nome,ToolTipText=nome,Name="Janela"+icone,
   Alignment=ToolStripItemAlignment.Right,DisplayStyle=ToolStripItemDisplayStyle.Image,
   Image=UI.Icone(icone,16),ImageScaling=ToolStripItemImageScaling.None,
   AutoSize=false,Size=new Size(39,24),Margin=new Padding(0),Overflow=ToolStripItemOverflow.Never};
  b.Click+=delegate{UI.Tentar(acao);};
  menu.Items.Add(b);
  return b;
 }
 void ControlesJanela(){
  menu.ShowItemToolTips=true;
  ControleJanela("Fechar Yumoba","Fechar",Close);
  var ampliar=ControleJanela("Maximizar","Maximizar",AlternarMaximizar);
  ControleJanela("Minimizar","Minimizar",()=>WindowState=FormWindowState.Minimized);
  Resize+=delegate{
   if(ampliar.IsDisposed)return;
   var nome=WindowState==FormWindowState.Maximized?"Restaurar":"Maximizar";
   if(ampliar.AccessibleName==nome)return;
   var anterior=ampliar.Image;ampliar.Image=UI.Icone(nome,16);anterior.Dispose();
   ampliar.AccessibleName=ampliar.ToolTipText=nome;
  };
 }
 static string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Yumoba","v6");
 static string db=Path.Combine(dir,"perfis.xml");

 static List<Perfil> Ler(){return Repositorio.LerArquivo(db);}
 List<Perfil> dados=new List<Perfil>();
 void Salvar(List<Perfil> novos){Grupos.Normalizar(novos);Repositorio.Gravar(db,novos);RegistroLocal.Anotar(RegistroLocal.Evento.PerfisGravados);dados=novos;Mostrar();}
 void ImportarManual(){
 using(var abrir=new OpenFileDialog{Title="Importar sessões sem senhas",Filter="Configuração do MobaXterm|*.ini",FileName="MobaXterm.ini"}){
 if(abrir.ShowDialog(this)!=DialogResult.OK)return;
 int ignoradas;var perfis=Importacao.LerIni(abrir.FileName,out ignoradas);
 var mescla=Importacao.Mesclar(dados,perfis);int total=mescla.Count-dados.Count;
 if(YumobaMessage.Show(this,"Novos perfis   "+total+"\nJá existentes   "+(perfis.Count-total)+"\nIgnorados   "+ignoradas+"\n\nSomente destinos, nomes, usuários e portas. Bash usa Git Bash. Revise a rota e a autenticação antes de conectar. Importar?","Yumoba • Importação",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes||total==0)return;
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
 }catch(Exception ex){YumobaMessage.Show(this,"Não foi possível concluir a importação privada. O lote será mantido para nova tentativa.\n"+ex.Message,"Yumoba");}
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
 TabPage AbaAberta(string id){
  if(String.IsNullOrEmpty(id))return null;
  foreach(TabPage t in abas.TabPages){var p=t.Tag as Perfil;if(p!=null&&p.Id==id)return t;}
  foreach(TabPage t in secundaria.TabPages){var p=t.Tag as Perfil;if(p!=null&&p.Id==id)return t;}
  return null;
 }
 void FocarPerfil(Perfil p){
  var tab=p==null?null:AbaAberta(p.Id);
  if(tab==null){Marcar(false);abas.SelectedTab=inicio;return;}
  if(tab==fixada){secundaria.SelectedTab=tab;Marcar(true);}
  else{abas.SelectedTab=tab;Marcar(false);}
 }
 void AtualizarIndicadores(){
  foreach(var node in indice.Values){var p=node.Tag as Perfil;if(p==null)continue;
   string key=p.Tipo+(AbaAberta(p.Id)!=null?"Aberta":"");node.ImageKey=key;node.SelectedImageKey=key;}
 }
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
 if(!grupos.TryGetValue(p.Grupo,out pai)){pai=root.Nodes.Add("grupo:"+p.Grupo,p.Grupo,"Pasta","Pasta");grupos[p.Grupo]=pai;}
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
 var p=Contexto();status.Text="  "+(p==null?"Yumoba  •  v7.1.2":p.Tipo+"     "+p.Nome+"     "+p.Host+(String.IsNullOrEmpty(p.Porta)?"":"  ·  "+p.Porta)+(String.IsNullOrEmpty(p.Via)?"":"     via gateway SSH"))+"      |      "+Math.Max(0,abas.TabPages.Count-1+(fixada==null?0:1))+" abas abertas";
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
 if(p.Tipo=="Externo"&&YumobaMessage.Show("Abrir o arquivo "+p.Arquivo+"?","Yumoba",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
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
 if(YumobaMessage.Show(this,"Excluir o perfil "+p.Nome+"?","Yumoba",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)Salvar(dados.Where(x=>x.Id!=p.Id).ToList());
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
 if(!m.Success&&texto.Contains("@"))throw new Exception("Abra Sessão → RDP e preencha Servidor e Usuário separadamente.");
 if(m.Success){p.Host=m.Groups["h"].Value.Trim('[',']');p.Usuario=m.Groups["u"].Value;if(m.Groups["p"].Success)p.Porta=m.Groups["p"].Value;}}
 Iniciar(p,false);
 }
 void PaginaInicial(){
 inicio.BackColor=UI.Fundo;inicio.Padding=Padding.Empty;inicio.UseVisualStyleBackColor=false;
 home=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=UI.Fundo};inicio.Controls.Add(home);
 marca=UI.Por(home,new Panel{BackColor=UI.Fundo},0,0,596,355);
 marca.Paint+=delegate(object s,PaintEventArgs e){e.Graphics.DrawImageUnscaled(logoInicio,174,7);};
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
 var autenticar=Comando(m.Items,"Central de autenticação…",()=>CentralAutenticacao.Abrir(this));
 m.Opening+=delegate{var tab=m.Tag as TabPage;var perfil=tab==null?null:tab.Tag as Perfil;autenticar.Visible=perfil!=null&&perfil.Tipo=="RDP";};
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
 WindowState=FormWindowState.Normal;UpdateStyles();
 if(sessao){
 menu.Hide();faixa.Hide();status.Parent.Hide();barraAbas.Parent.Hide();topoSec.Hide();divisao.Panel1Collapsed=true;
 if(direita)duas.Panel1Collapsed=true;else duas.Panel2Collapsed=true;
 }
 Bounds=monitor;
 }finally{ResumeLayout(true);}
 sairCheia.Left=Math.Max(0,(ClientSize.Width-sairCheia.Width)/2);
 if(sessao){
 t.PerformLayout();
 rdpCheio=DesktopRdp.NaAba(t);
 if(rdpCheio!=null){
 dynamic c=rdpCheio.Cliente();
 tamanhoOriginal=(bool)c.AdvancedSettings7.SmartSizing;
 try{c.AdvancedSettings7.SmartSizing=true;}catch(COMException){}
 if(c.Connected==1){
 try{c.FullScreen=true;nativo=(bool)c.FullScreen;}catch(COMException){nativo=false;}
 }
 rdpCheio.Focus();
 }else{
 var terminal=CamadasSSH.Ativo(t);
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
 barraAbas.Parent.Show();status.Parent.Show();faixa.Show();menu.Show();
 UpdateStyles();Bounds=posicao;WindowState=janela;
 }finally{ResumeLayout(true);restaurando=false;}
 }
 }


 void Ajuda(){
 YumobaMessage.Show(this,"Yumoba v7.1.2"+Environment.NewLine+Environment.NewLine+"SSH encerrado: R reconecta, Q fecha a aba ou volta ao servidor anterior, S salva a saída.\nCtrl+Shift+J    SSH via servidor atual na mesma aba\nCtrl+Shift+C / V    Copiar e colar em SSH\nRDP    Ctrl+C / V habilitado por padrão\nCtrl+N    Nova sessão\nCtrl+E    Editar sessão\nCtrl+W    Fechar aba fora do terminal\nCtrl+Shift+D    Dividir ou reunir SSH\nCtrl+Tab    Próxima aba\nCtrl+B    Ocultar ou mostrar sessões\nCtrl+F    Buscar sessões\nF11    Tela cheia da sessão ativa ou voltar\nCtrl+Alt+Pause    Alternar tela cheia nativa RDP\n\nSSH e RDP abrem em abas. O painel SFTP usa a conexão SSH. Perfis independentes de SFTP e túneis usam OpenSSH. Os perfis da v5 continuam separados.","Sobre o Yumoba");
 }
 ToolStripMenuItem Comando(ToolStripItemCollection itens,string nome,Action acao,Keys atalho=Keys.None){
 var item=new ToolStripMenuItem(Idioma.T(nome)){ForeColor=UI.Texto,BackColor=UI.Area,ShortcutKeys=atalho};
 itens.Add(item);item.Click+=delegate{UI.Tentar(acao);};return item;
 }
 ToolStripItemCollection GrupoMenu(string titulo){
 var g=new ToolStripMenuItem(Idioma.T(titulo)){ForeColor=UI.Texto};g.DropDown.Renderer=new Escuro();g.DropDown.BackColor=UI.Area;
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
 var topoAbas=new Panel{Dock=DockStyle.Top,Height=34,BackColor=UI.Campo};
 duas.Panel1.Controls.Add(abas);duas.Panel1.Controls.Add(topoAbas);
 barraAbas.Dock=DockStyle.Fill;topoAbas.Controls.Add(barraAbas);
 var mostrar=UI.Btn(topoAbas,"Sessões",0,0,106,34,AlternarSessoes,true);
 mostrar.Name="MostrarPainelSessoes";mostrar.Padding=new Padding(18,0,0,0);
 mostrar.AccessibleName="Mostrar sessões";dicas.SetToolTip(mostrar,"Mostrar sessões  •  Ctrl+B");
 mostrar.Dock=DockStyle.Left;mostrar.SendToBack();mostrar.Paint+=DesenharSetaSessoes;
 mostrar.Visible=divisao.Panel1Collapsed;
 divisao.Layout+=delegate{mostrar.Visible=divisao.Panel1Collapsed;};
  abas.Enter+=delegate{Marcar(false);};secundaria.Enter+=delegate{Marcar(true);};
  secundaria.SelectedIndexChanged+=delegate{Marcar(true);ReativarAba(secundaria.SelectedTab);};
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


 void ExportarArquivo(){
 if(!Repositorio.ConfirmarAcesso())return;
 using(var dlg=new SaveFileDialog{Filter="Yumoba criptografado|*.ytx",FileName="Perfis.ytx",DefaultExt="ytx",Title="Exportar perfis sem senhas e chaves"}){
 if(dlg.ShowDialog(this)!=DialogResult.OK)return;
 var frase=Repositorio.Pedir("Senha do arquivo • guarde para importar",true);if(frase==null)return;
 var b=Repositorio.ExportarPerfis(dados,frase);
 using(var stream=new FileStream(dlg.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(b,0,b.Length);stream.Flush(true);}
 YumobaMessage.Show(this,"Perfis exportados sem senhas, chaves privadas ou aplicativos externos. Confira os campos livres antes de compartilhar.");
 }}
 void ImportarArquivo(){
 using(var dlg=new OpenFileDialog{Filter="Yumoba criptografado|*.ytx",Title="Importar de outro computador"}){
 if(dlg.ShowDialog(this)!=DialogResult.OK)return;
 if(new FileInfo(dlg.FileName).Length>67108864)throw new IOException("Arquivo grande demais.");
 var frase=Repositorio.Pedir("Senha do arquivo de transferência",false);if(frase==null)return;
 var novos=Repositorio.ImportarPerfis(File.ReadAllBytes(dlg.FileName),frase,dados);
 if(novos.Count==dados.Count){YumobaMessage.Show(this,"Nenhum perfil novo.");return;}
 if(YumobaMessage.Show(this,"Adicionar "+(novos.Count-dados.Count)+" perfis sem substituir os atuais? Confira endereços e túneis antes de conectar.","Importar",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)Salvar(novos);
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
 if(YumobaMessage.Show(this,"Bloquear toda a sessão do Windows após 10 minutos sem teclado ou mouse enquanto o Yumoba estiver aberto? A preferência fica salva.","Bloqueio automático",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
 Directory.CreateDirectory(dir);File.WriteAllText(arquivo,"10");
 }else File.Delete(arquivo);
 trava.Checked=File.Exists(arquivo);ocioso.Enabled=trava.Checked;
 }
 const string RepoOficial="zhongyu02/Yumoba-GitHub";
 readonly System.Windows.Forms.Timer cicloVersao=new System.Windows.Forms.Timer{Interval=4*60*60*1000};
 sealed class BotaoVersao:ToolStripButton{
  public BotaoVersao(){
   AutoSize=false;Size=new Size(156,24);Margin=new Padding(5,1,5,1);
   DisplayStyle=ToolStripItemDisplayStyle.ImageAndText;
   var imagem=new Bitmap(18,18);
   using(var g=Graphics.FromImage(imagem))
   using(var p=new Pen(Color.FromArgb(13,35,43),1.8f)){
    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    p.StartCap=p.EndCap=System.Drawing.Drawing2D.LineCap.Round;
    g.DrawLine(p,9,2,9,11);g.DrawLines(p,new[]{new Point(5,7),new Point(9,11),new Point(13,7)});
    g.DrawLines(p,new[]{new Point(2,12),new Point(2,15),new Point(16,15),new Point(16,12)});
   }
   Image=imagem;Available=false;
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;var estado=g.Save();
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   using(var path=new System.Drawing.Drawing2D.GraphicsPath())
   using(var cor=new SolidBrush(Pressed?Color.FromArgb(58,192,178):Selected?Color.FromArgb(132,246,223):Color.FromArgb(78,222,201))){
    path.AddArc(0,0,14,14,180,90);path.AddArc(Width-15,0,14,14,270,90);
    path.AddArc(Width-15,Height-15,14,14,0,90);path.AddArc(0,Height-15,14,14,90,90);
    path.CloseFigure();g.FillPath(cor,path);
   }
   g.DrawImageUnscaled(Image,9,(Height-18)/2);
   TextRenderer.DrawText(g,Text,Font,new Rectangle(29,0,Width-34,Height),Color.FromArgb(13,35,43),TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
   g.Restore(estado);
  }
 }

 readonly ToolStripButton atualizar=new BotaoVersao{Name="AtualizarYumoba",Alignment=ToolStripItemAlignment.Right,Overflow=ToolStripItemOverflow.Never};
 bool buscando;
 Oferta oferta,pronta;
 string pacote;
 internal class Oferta {
  internal string tag,nome,hash;
  internal long tamanho;
  internal Version versao;
 }
 internal static Oferta Interpretar(string json,Version atual,bool teste){
  var obj=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=524288,RecursionLimit=32}.DeserializeObject(json) as Dictionary<string,object>;
  if(obj==null||!(obj["draft"] is bool)||!(obj["prerelease"] is bool))throw new InvalidDataException();
  if((bool)obj["draft"]||(bool)obj["prerelease"])return null;
  string tag=obj["tag_name"] as string;
  if(tag==null||!Regex.IsMatch(tag,@"\Av?\d{1,5}\.\d{1,5}\.\d{1,5}\z"))return null;
  var v=new Version(tag.TrimStart('v'));
  if(v<=new Version(atual.Major,atual.Minor,atual.Build))return null;
  string nome="Yumoba-Setup-"+(teste?"Testes-":"")+v+"-x64.exe";
  foreach(var item in (object[])obj["assets"]){
   var a=(Dictionary<string,object>)item;
   if((string)a["name"]!=nome)continue;
   string digest=a.ContainsKey("digest")?a["digest"] as string:null;
   long n=Convert.ToInt64(a["size"]);
   if(n<1||n>268435456||!Regex.IsMatch(digest??"",@"\Asha256:[a-fA-F0-9]{64}\z"))throw new InvalidDataException();
   return new Oferta{tag=tag,nome=nome,hash=digest.Substring(7),versao=v,tamanho=n};
  }
  return null;
 }
 internal static string MotivoGithub(Exception ex,int http=0){
  var web=ex as System.Net.WebException;
  if(web!=null){
   var resp=web.Response as System.Net.HttpWebResponse;
   if(resp!=null){
    http=(int)resp.StatusCode;
    if(http==403&&resp.Headers["X-RateLimit-Remaining"]=="0")http=429;
    resp.Dispose();
   }
   if(http==0)switch(web.Status){
    case System.Net.WebExceptionStatus.Timeout:return "Tempo de conexão esgotado.";
    case System.Net.WebExceptionStatus.TrustFailure:return "Certificado HTTPS não confiável.";
    case System.Net.WebExceptionStatus.SecureChannelFailure:return "Falha na negociação TLS.";
    case System.Net.WebExceptionStatus.NameResolutionFailure:return "Falha de DNS.";
    case System.Net.WebExceptionStatus.ProxyNameResolutionFailure:return "Proxy não encontrado.";
    default:return "Erro de rede ("+web.Status+").";
   }
  }
  switch(http){
   case 404:return "HTTP 404: repositório ou versão não disponível publicamente.";
   case 403:case 401:return "HTTP "+http+": acesso negado.";
   case 407:return "HTTP 407: o proxy exige autenticação.";
   case 429:return "Limite de consultas atingido. Tente mais tarde.";
  }
  if(http>0)return "HTTP "+http+".";
  if(ex is InvalidDataException)return "Dados da versão ou integridade do pacote inválidos.";
  return "Falha ao processar a versão ("+ex.GetType().Name+").";
 }

 static System.Net.HttpWebResponse Resposta(Uri url,bool arquivo){
  for(int i=0;i<4;i++){
   if(url.Scheme!="https"||!url.IsDefaultPort||url.UserInfo!=""||
     !(arquivo?(url.Host=="github.com"||url.Host=="release-assets.githubusercontent.com"||url.Host=="objects.githubusercontent.com"):url.Host=="api.github.com"))throw new InvalidDataException();
   var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
   if((int)System.Net.ServicePointManager.SecurityProtocol!=0)System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.SystemDefault;req.UserAgent="Yumoba";req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;
   req.Timeout=15000;req.ReadWriteTimeout=20000;
   var r=(System.Net.HttpWebResponse)req.GetResponse();
   if((int)r.StatusCode==200)return r;
   using(r){
    if(!arquivo||(int)r.StatusCode<300||(int)r.StatusCode>=400)throw new InvalidDataException();
    url=new Uri(url,r.Headers["Location"]);
   }
  }
  throw new InvalidDataException();
 }
 internal static void ConferirPacote(Stream s,Oferta o){
  using(var h=SHA256.Create()){
   if(s.Length!=o.tamanho||!String.Equals(BitConverter.ToString(h.ComputeHash(s)).Replace("-",""),o.hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
  }
 }
 static string Baixar(Oferta o,string pasta){
  Directory.CreateDirectory(pasta);
  string alvo=Path.Combine(pasta,Guid.NewGuid().ToString("N")+"-"+o.nome);
  try{
   using(var r=Resposta(new Uri("https://github.com/"+RepoOficial+"/releases/download/"+o.tag+"/"+o.nome),true))
   using(var entrada=r.GetResponseStream())
   using(var saida=new FileStream(alvo,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
    byte[] b=new byte[65536];int n;
    while((n=entrada.Read(b,0,b.Length))>0){
     if(saida.Length+n>o.tamanho)throw new InvalidDataException();
     saida.Write(b,0,n);
    }
    saida.Position=0;ConferirPacote(saida,o);
   }
   var info=FileVersionInfo.GetVersionInfo(alvo);
   if(info.FileVersion!=o.versao+".0")throw new InvalidDataException();
   return alvo;
  }catch{try{File.Delete(alvo);}catch{}throw;}
 }
 void MostrarVersao(string texto,string dica){
  atualizar.Text=texto;atualizar.ToolTipText=dica;atualizar.AccessibleName=dica;
  atualizar.Available=oferta!=null&&pronta==null;
  atualizar.Enabled=!buscando&&pronta==null;
  if(pronta!=null)status.Text="  "+dica;
 }
 void DefinirAtualizacao(){if(pronta!=null){YumobaMessage.Show(this,"Atualização pronta. Feche o Yumoba para instalar.");return;}oferta=null;ConsultarVersao(true);}
 async void ConsultarVersao(bool manual){
  if(buscando||pronta!=null||IsDisposed)return;
  buscando=true;var anterior=oferta;
  bool teste=Path.GetFileName(dir)=="v6-testes";
  try{
   if(manual&&oferta!=null){
    var item=oferta;
    MostrarVersao("Baixando…","A instalação começará ao fechar o Yumoba.");
    var pasta=Path.Combine(dir,"Atualizacoes");
    pacote=await System.Threading.Tasks.Task.Run(()=>Baixar(item,pasta));
    pronta=item;return;
   }
   oferta=null;MostrarVersao("Verificando…","Consultando a versão estável no GitHub.");
   oferta=await System.Threading.Tasks.Task.Run(()=>{
    using(var r=Resposta(new Uri("https://api.github.com/repos/"+RepoOficial+"/releases/latest"),false))
    using(var reader=new StreamReader(r.GetResponseStream())){
     var b=new char[524289];int n=reader.ReadBlock(b,0,b.Length);
     if(n==b.Length)throw new InvalidDataException();
     return Interpretar(new string(b,0,n),typeof(Painel).Assembly.GetName().Version,teste);
    }
   });
   if(manual&&oferta==null&&!IsDisposed)YumobaMessage.Show(this,"Nenhuma versão mais recente disponível para este canal.");
  }catch(Exception falha){
   if(!IsDisposed){
    string erro=anterior!=null&&manual?"Não foi possível baixar ou validar o instalador.":"Não foi possível consultar o GitHub.";
    erro+=" "+MotivoGithub(falha);
    RegistroLocal.Gravar("Atualizações","Erro",erro);
    status.Text="  "+erro;
    if(manual)YumobaMessage.Show(this,erro+" Tente novamente.");
   }
  }finally{
   buscando=false;
   if(!IsDisposed){
    if(pronta!=null)MostrarVersao("Ao fechar · "+pronta.versao,"Atualização verificada. Feche o Yumoba normalmente para instalar.");
    else if(oferta!=null)MostrarVersao("Atualizar "+oferta.versao,"Baixar agora e instalar ao fechar o Yumoba.");
    else MostrarVersao("Atualizar","Verificar atualizações agora");
   }
  }
 }
 void AplicarAoSair(){
  if(pronta==null)return;
  try{
   using(var f=File.Open(pacote,FileMode.Open,FileAccess.Read,FileShare.Read)){
    ConferirPacote(f,pronta);
    using(var p=Process.Start(new ProcessStartInfo(pacote,"--atualizar "+Process.GetCurrentProcess().Id){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(pacote)})){
     if(p==null)throw new IOException();
    }
   }
  }catch{YumobaMessage.Show("Falha ao iniciar a atualização. A versão atual foi mantida.");}
 }

 void Transferencia(){
 var tab=Visivel();var p=Contexto();
 if(p==null)throw new InvalidOperationException("Selecione uma conexão RDP ou abra um terminal SSH.");
 if(p.Tipo=="SSH"){
 var term=CamadasSSH.Ativo(tab);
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
 if(YumobaMessage.Show(this,pergunta,"Área de transferência RDP",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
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
  menu.Items.Add(new ToolStripLabel{Name="YumobaMenuLogo",Image=UI.Icone("Marca",20),ImageScaling=ToolStripItemImageScaling.SizeToFit,AutoSize=false,Size=new Size(28,24),Margin=new Padding(1,1,3,1),AccessibleName="Yumoba"});
  menu.MouseDown+=MenuMouseDown;menu.MouseMove+=MenuMouseMove;menu.MouseUp+=MenuMouseUp;menu.MouseDoubleClick+=MenuMouseDoubleClick;
 MainMenuStrip=menu;
 ControlesJanela();
 MostrarVersao("Atualizar","Verificar atualizações agora");
 atualizar.Click+=delegate{ConsultarVersao(true);};
 menu.Items.Add(atualizar);
 cicloVersao.Tick+=delegate{ConsultarVersao(false);};
 Disposed+=delegate{cicloVersao.Dispose();};
 var s=GrupoMenu("&Sessões");
 Comando(s,"Importar sessões do MobaXterm…",ImportarManual);
 Comando(s,"Exportar perfis criptografados…",ExportarArquivo);
 Comando(s,"Importar perfis criptografados…",ImportarArquivo);
 Comando(s,"Nova sessão…",()=>Editar(null,false),Keys.Control|Keys.N);
 Comando(s,"Grupos…",OrganizarGrupos);
 if(Path.GetFileName(dir)=="v6-testes")Comando(s,"Restaurar sessões e grupos…",delegate{
  try{ConferirSessoes(true);}finally{if(File.Exists(db)){dados=Ler();Grupos.Normalizar(dados);Mostrar();}}
 });
 Comando(s,"Conectar",Abrir);Comando(s,"Editar…",()=>EditarSelecionada(false),Keys.Control|Keys.E);
 Comando(s,"Duplicar perfil…",()=>EditarSelecionada(true));Comando(s,"Excluir perfil…",Apagar);
 Comando(s,"Fechar aba",()=>Fechar(Visivel()),Keys.Control|Keys.W);Comando(s,"Sair",Close);
 s=GrupoMenu("&Exibir"); Comando(s,"Personalizar…",()=>Aparencia.Abrir(this,dir));
 Comando(s,"Início",()=>abas.SelectedTab=inicio);
 Comando(s,"Barra lateral",AlternarSessoes,Keys.Control|Keys.B);
 Comando(s,"Localizar sessão",MostrarBarra,Keys.Control|Keys.F);
 Comando(s,"Dividir ou reunir SSH",Dividir,Keys.Control|Keys.Shift|Keys.D);Comando(s,"Tela cheia",Ampliar,Keys.F11);
 s=GrupoMenu("&Ferramentas");
 Comando(s,"Central X11…",CentralX11);
 Comando(s,"Central de logs…",()=>{var logs=OwnedForms.OfType<CentralLogs>().FirstOrDefault();if(logs==null)new CentralLogs().Show(this);else logs.Activate();});
 Comando(s,"Conta Microsoft e autenticação…",()=>CentralAutenticacao.Abrir(this));
 trava=Comando(s,"Bloquear Windows após 10 min sem atividade",AlternarBloqueio);
 Comando(s,"Verificar atualizações agora",DefinirAtualizacao);Comando(s,"Senha mestra…",()=>Repositorio.Configurar(db,dados));Comando(s,"Arquivos SFTP",AbrirSftp);Comando(s,"SFTP externo…",SftpExterno);
 foreach(var nome in new[]{"Local","Remoto","SOCKS5"}){var t=nome;Comando(s,"Túnel "+nome+"…",()=>Editar(null,false,t));}
 s=GrupoMenu("&Terminal");Comando(s,"Copiar e colar • SSH e RDP…",Transferencia);Comando(s,"Nova sessão SSH…",()=>Editar(null,false,"SSH"));Comando(s,"Nova área de trabalho…",()=>Editar(null,false,"RDP"));
 Comando(s,"Duplicar conexão",Abrir);
 s=GrupoMenu("A&bas");Comando(s,"Próxima aba",()=>Mudar(1));Comando(s,"Aba anterior",()=>Mudar(-1));Comando(s,"Fechar aba",()=>Fechar(Visivel()));
 s=GrupoMenu("A&juda");Comando(s,"Sobre e atalhos",Ajuda,Keys.F1);
 faixa=new Panel{BackColor=UI.Barra,Dock=DockStyle.Top,Height=64,AutoScroll=true};
 int x=3;
 Action<string,Action> f=(nome,acao)=>{int w=nome=="Tela cheia"?72:65;var botao=UI.Ferramenta(faixa,nome,x,1,w,60,acao);if(nome=="Grupos"){botao.Image.Dispose();botao.Image=UI.Icone("Pasta",23);}x+=w;};
 f("Sessão",()=>Editar(null,false));f("Conectar",Abrir);f("Editar",()=>EditarSelecionada(false));f("Duplicar",()=>EditarSelecionada(true));
 x+=9;f("Sessões",()=>{if(abas.SelectedTab==inicio&&fixada==null)MostrarBarra();else AlternarSessoes();});
 f("Grupos",OrganizarGrupos);f("Copiar",Transferencia);f("Túneis",FiltroTuneis);f("SFTP",AbrirSftp);f("Dividir",Dividir);f("Tela cheia",Ampliar);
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
 int iconIndex=imagens.Images.IndexOfKey(p==null?"Início":p.Tipo);if(iconIndex>=0)imagens.Draw(g,x+8,9,17,17,iconIndex);
 TextRenderer.DrawText(g,p==null?Idioma.T("Início"):p.Nome,Font,new Rectangle(x+30,2,w-52,30),i==idx?UI.Texto:UI.Fraco,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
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
 void OrganizarGrupos(){
  using(var f=new YumobaWindow{Text="Grupos de sessões",Size=new Size(620,500),MinimumSize=new Size(520,420),
   StartPosition=FormStartPosition.CenterParent,BackColor=UI.Fundo,ForeColor=UI.Texto,Font=UI.Fonte(14)}){
   var topo=new Panel{Dock=DockStyle.Top,Height=123};
   var rodape=new Panel{Dock=DockStyle.Bottom,Height=60};
   var lista=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,BackColor=UI.Area,ForeColor=UI.Texto,
    BorderStyle=BorderStyle.None,IntegralHeight=false,HorizontalScrollbar=true,AccessibleName="Sessões do grupo"};
   UI.TextoEm(topo,"Grupo existente",12,5,224,22,true);
   UI.TextoEm(topo,"Nome do grupo",255,5,220,22,true);
   var sel=UI.Por(topo,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=UI.Campo,ForeColor=UI.Texto},12,32,227,30);
   var nome=UI.CampoEm(topo,"Grupo",255,32,315);nome.MaxLength=128;nome.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;
   var dica=UI.TextoEm(topo,"Marque as sessões que devem ficar neste grupo. Desmarcar uma sessão remove apenas o vínculo com este grupo.",12,65,560,52);
   dica.Anchor=nome.Anchor;
   var itens=dados.OrderBy(p=>p.Nome).ToList();
   var nomes=Grupos.Nomes(dados);
   sel.Items.Add("+ Novo grupo");sel.Items.AddRange(nomes);
   sel.SelectedIndexChanged+=delegate{
    string atual=sel.SelectedIndex<1?"":nomes[sel.SelectedIndex-1];nome.Text=atual;
    lista.Items.Clear();
    foreach(var p in itens)lista.Items.Add("  "+p.Nome+"   ·   "+p.Tipo+"   ·   "+(String.IsNullOrEmpty(p.Grupo)?"Sem grupo":p.Grupo),atual!=""&&p.Grupo==atual);
   };
   sel.SelectedIndex=0;
   UI.Btn(rodape,"Salvar grupo",12,12,138,34,()=>{
    var id=sel.SelectedIndex;string atual=id<1?"":nomes[id-1];var novo=Grupos.Limpar(nome.Text);
    if(novo=="")throw new Exception("Informe o nome do grupo.");
    if(nomes.Any(x=>x!=atual&&String.Equals(x,novo,StringComparison.OrdinalIgnoreCase)))throw new Exception("Esse grupo já existe. Selecione-o na lista.");
    var ids=new HashSet<string>(lista.CheckedIndices.Cast<int>().Select(i=>itens[i].Id));
    if(ids.Count==0)throw new Exception("Marque ao menos uma sessão ou escolha Remover grupo.");
    Salvar(Grupos.Organizar(dados,atual,novo,ids));f.Close();
   },true);
   UI.Btn(rodape,"Remover grupo",160,12,149,34,()=>{
    if(sel.SelectedIndex<1)return;
    var atual=nomes[sel.SelectedIndex-1];
    if(YumobaMessage.Show(f,"Remover o grupo "+atual+"? Todas as sessões serão mantidas.","Grupos",MessageBoxButtons.YesNo)==DialogResult.Yes){
     Salvar(Grupos.Organizar(dados,atual,"",new HashSet<string>()));f.Close();
    }
   });
   f.CancelButton=UI.Btn(rodape,"Cancelar",319,12,120,34,()=>f.Close());
   f.Controls.Add(lista);f.Controls.Add(topo);f.Controls.Add(rodape);
   f.ShowDialog(this);
  }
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


 void DesenharSetaSessoes(object sender,PaintEventArgs e){
  var b=(Button)sender;int x=15,y=b.Height/2,d=divisao.Panel1Collapsed?1:-1;
  e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
  using(var pen=new Pen(Color.White,2.5f)){
   e.Graphics.DrawLines(pen,new[]{new Point(x-3*d,y-6),new Point(x+3*d,y),new Point(x-3*d,y+6)});
  }
 }
 void CentralX11(){
  using(var f=new YumobaWindow{Text="X11 • Aplicativos gráficos",ClientSize=new Size(570,294),StartPosition=FormStartPosition.CenterParent,BackColor=UI.Fundo,ForeColor=UI.Texto,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
   var titulo=UI.TextoEm(f,"",18,14,532,30,true);
   Action atualizar=()=>titulo.Text=Shell.TelaX.Estado+"     |     "+(Shell.TelaX.Instalado?"VcXsrv encontrado":"VcXsrv não encontrado");
   atualizar();
   var info=UI.TextoEm(f,"Ative X11 no perfil SSH antes de conectar. Cada sessão usa um display próprio. O teste local verifica a conexão e a autenticação sem acessar o host remoto.",18,50,530,71);
   info.AutoSize=false;
   var resultado=UI.TextoEm(f,"Somente servidores com escuta restrita à máquina local são aceitos.",18,180,532,95);
   resultado.AutoSize=false;
   var botoes=new List<Button>();
   bool ocupado=false;
   f.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(ocupado&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
   Action<int> executar=async operacao=>{
    ocupado=true;foreach(var b in botoes)b.Enabled=false;
    resultado.Text="Aguarde…";
    try{
     var texto=await System.Threading.Tasks.Task.Run(()=>Shell.TelaX.Gerenciar(operacao));
     if(!f.IsDisposed)resultado.Text=texto;
    }catch(Exception ex){if(!f.IsDisposed)resultado.Text=ex.Message;}
    finally{ocupado=false;if(!f.IsDisposed){atualizar();foreach(var b in botoes)b.Enabled=true;}}
   };
   botoes.Add(UI.Btn(f,"Iniciar",18,128,102,36,()=>executar(0),true));
   botoes.Add(UI.Btn(f,"Testar X11",128,128,117,36,()=>executar(1)));
   botoes.Add(UI.Btn(f,"Parar",253,128,102,36,()=>executar(2)));
   botoes.Add(UI.Btn(f,"Obter VcXsrv ↗",363,128,188,36,()=>System.Diagnostics.Process.Start(new ProcessStartInfo(Shell.TelaX.Download){UseShellExecute=true})));
   f.ShowDialog(this);
  }
 }
 void OcultarAoConectar(TabPage tab){
  if(tab.IsDisposed||!tab.Visible)return;
  if(telaCheia)lateralOculta=true;
  else divisao.Panel1Collapsed=true;
 }
 void AlternarSessoes(){
  if(!telaCheia)divisao.Panel1Collapsed=!divisao.Panel1Collapsed;
 }
 void Lateral(){
 lateral=divisao.Panel1;lateral.BackColor=UI.Area;
 var topo=new Panel{Height=81,Dock=DockStyle.Top,BackColor=UI.Area};
 var rodape=new Panel{Height=32,Dock=DockStyle.Bottom,BackColor=UI.Barra};
 tituloLateral=UI.TextoEm(topo,"Sessões",5,3,93,31,true);tituloLateral.Font=UI.Fonte(14,true);
 var ad=UI.Btn(topo,"+",topo.Width-132,4,28,28,NovaNaBarra);ad.Anchor=AnchorStyles.Right|AnchorStyles.Top;
 var ocultar=UI.Btn(topo,"Ocultar",topo.Width-98,3,92,30,AlternarSessoes,true);
 ocultar.Name="OcultarPainelSessoes";ocultar.Anchor=ad.Anchor;
 ocultar.AccessibleName="Ocultar sessões";ocultar.Padding=new Padding(18,0,0,0);
 ocultar.Paint+=DesenharSetaSessoes;dicas.SetToolTip(ocultar,"Ocultar sessões  •  Ctrl+B");
 topo.Resize+=delegate{tituloLateral.Width=Math.Max(40,ad.Left-9);};
 dicas.SetToolTip(ad,"Criar sessão");
 var lupa=UI.TextoEm(topo,"",9,42,22,25);lupa.Image=UI.Icone("Localizar",18);lupa.Click+=delegate{pesquisa.Focus();};
 pesquisa=UI.CampoEm(topo,"Filtrar sessões",34,41,topo.Width-71);
 var limpar=UI.Btn(topo,"×",topo.Width-34,41,26,29,()=>{pesquisa.Clear();pesquisa.Focus();});
 limpar.Anchor=AnchorStyles.Top|AnchorStyles.Right;dicas.SetToolTip(limpar,"Limpar filtro");dicas.SetToolTip(pesquisa,"Filtrar por nome, pasta, servidor ou usuário");
 pesquisa.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
 pesquisa.TextChanged+=delegate{Mostrar();};
 pesquisa.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;if(Atual()!=null)UI.Tentar(()=>AbrirPerfil(Atual()));}else if(e.KeyCode==Keys.Escape)pesquisa.Clear();};
 contagem=UI.TextoEm(rodape,"",10,2,180,27);
 arvore.Dock=DockStyle.Fill;arvore.Font=UI.Fonte();arvore.BackColor=UI.Area;arvore.ForeColor=UI.Texto;arvore.ImageList=imagens;arvore.BorderStyle=BorderStyle.None;
  arvore.HideSelection=false;arvore.ShowLines=false;arvore.ShowNodeToolTips=true;arvore.ItemHeight=25;arvore.Indent=15;arvore.FullRowSelect=true;arvore.AllowDrop=true;arvore.Scrollable=true;
  arvore.ItemDrag+=delegate(object s,ItemDragEventArgs e){var node=e.Item as TreeNode;if(node!=null&&node.Tag is Perfil)arvore.DoDragDrop(node,DragDropEffects.Move);};
  arvore.DragEnter+=delegate(object s,DragEventArgs e){e.Effect=e.Data.GetDataPresent(typeof(TreeNode))?DragDropEffects.Move:DragDropEffects.None;};
  arvore.DragOver+=delegate(object s,DragEventArgs e){var pt=arvore.PointToClient(new Point(e.X,e.Y));var node=arvore.GetNodeAt(pt);e.Effect=e.Data.GetDataPresent(typeof(TreeNode))&&node!=null&&node.Name!="vazio"?DragDropEffects.Move:DragDropEffects.None;if(node!=null)arvore.SelectedNode=node;};
  arvore.DragDrop+=delegate(object s,DragEventArgs e){
   var origem=e.Data.GetData(typeof(TreeNode)) as TreeNode;var pt=arvore.PointToClient(new Point(e.X,e.Y));var destino=arvore.GetNodeAt(pt);
   var perfil=origem==null?null:origem.Tag as Perfil;if(perfil==null||destino==null||destino.Name=="vazio")return;
   var alvo=destino.Tag as Perfil;string grupo=alvo!=null?(alvo.Grupo??""):destino.Name=="root"?"":destino.Text;
   var salvo=dados.FirstOrDefault(q=>q.Id==perfil.Id);if(salvo==null||String.Equals(salvo.Grupo??"",grupo,StringComparison.OrdinalIgnoreCase))return;
   var atual=dados.ToList();atual.First(q=>q.Id==perfil.Id).Grupo=grupo;Salvar(atual);
  };
 arvore.NodeMouseClick+=delegate(object s,TreeNodeMouseClickEventArgs e){arvore.SelectedNode=e.Node;var p=e.Node.Tag as Perfil;if(p!=null)FocarPerfil(p);else Marcar(false);Estado();};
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
 Text="Yumoba v7.1.2";Font=UI.Fonte(13);AutoScaleMode=AutoScaleMode.None;ForeColor=UI.Texto;BackColor=UI.Fundo;StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.None;
  MinimumSize=new Size(800,500);var work=Screen.FromPoint(Cursor.Position).WorkingArea;ClientSize=new Size(Math.Max(800,Math.Min(1230,work.Width-60)),Math.Max(500,Math.Min(765,work.Height-90)));
 imagens.ImageSize=new Size(15,15);imagens.ColorDepth=ColorDepth.Depth32Bit;
 foreach(var k in UI.tipos.Concat(new[]{"Pasta","Início","Nova"})){imagens.Images.Add(k,UI.Icone(k,15));imagens.Images.Add(k+"Aberta",UI.IconeAberta(k,15));}
 var inf=new Panel{Dock=DockStyle.Bottom,Height=26,BackColor=UI.Barra};
 inf.Width=ClientSize.Width;
 var bx=UI.Btn(inf,Shell.TelaX.Estado,inf.Width-144,1,142,24,CentralX11);
 bx.Name="StatusX11";bx.Anchor=AnchorStyles.Top|AnchorStyles.Right;
 dicas.SetToolTip(bx,"Gerenciar e testar o servidor X11");
 var tempoX=new Timer{Interval=1500};
 tempoX.Tick+=delegate{Shell.TelaX.Limpar();bx.Text=Shell.TelaX.Estado;};
 inf.Disposed+=delegate{tempoX.Dispose();};tempoX.Start();
 status=UI.TextoEm(inf,"",0,1,inf.Width-148,24);status.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;status.ForeColor=UI.Fraco;status.AutoEllipsis=true;
 divisao=new SplitContainer{Dock=DockStyle.Fill,BackColor=UI.Linha,SplitterWidth=4,FixedPanel=FixedPanel.Panel1,Size=ClientSize,Panel1MinSize=222,Panel2MinSize=365,SplitterDistance=269};
 corpo=divisao.Panel2;corpo.BackColor=UI.Fundo;
 Lateral();Menus();
 abas.Dock=DockStyle.Fill;abas.TabPages.Add(inicio);
 barraAbas=new Panel{BackColor=UI.Campo,Dock=DockStyle.Top,Height=34};
  barraAbas.Paint+=DesenharAbas;barraAbas.MouseDown+=AbasMouse;barraAbas.MouseDown+=MenuMouseDown;barraAbas.MouseMove+=MenuMouseMove;barraAbas.MouseUp+=MenuMouseUp;barraAbas.MouseDoubleClick+=MenuMouseDoubleClick;barraAbas.SizeChanged+=delegate{barraAbas.Invalidate();};
 int i=0;foreach(var rot in new[]{"＋","‹","›"}){
 int k=i;var b=UI.Btn(barraAbas,rot,barraAbas.Width-78+i*26,3,25,27,delegate{if(k==0)Editar(null,false);else Mudar(k==1?-1:1);});
 b.Anchor=AnchorStyles.Top|AnchorStyles.Right;i++;}
 abas.SelectedIndexChanged+=delegate{Marcar(false);ReativarAba(abas.SelectedTab);};abas.ControlRemoved+=delegate{PintarAbas();};
 SegundaArea();
 Controls.Add(divisao);Controls.Add(inf);Controls.Add(faixa);Controls.Add(menu);faixa.Resize+=delegate{AlturaFerramentas();};
 EstiloJanela();PrepararTela();PaginaInicial();
 FormClosing+=delegate(object sender,FormClosingEventArgs e){
 if((fixada!=null||abas.TabCount>1)&&YumobaMessage.Show("Encerrar todas as sessões abertas?","Yumoba",MessageBoxButtons.YesNo)!=DialogResult.Yes){e.Cancel=true;return;}
 if(telaCheia)RestaurarTela();Reunir(false);while(abas.TabCount>1)Fechar(abas.TabPages[1]);};
 if(File.Exists(db)){dados=Ler();Grupos.Normalizar(dados);}
 if(File.Exists(favoritos))recentes=File.ReadLines(favoritos).Take(9).ToList();
 Mostrar();
 }
 Bitmap logoInicio;
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern int RegisterWindowMessage(string nome);
 static readonly int barraCriada=RegisterWindowMessage("TaskbarButtonCreated");
 Icon iconeAtual,iconePequeno;
 [DllImport("user32.dll",EntryPoint="SendMessageW")]
 static extern IntPtr MensagemIcone(IntPtr janela,int msg,IntPtr tipo,IntPtr icone);
 internal string recursoBarra;
 int idBarra=-1;
 protected override void OnHandleDestroyed(EventArgs e){
  if(idBarra>=0&&IsHandleCreated)try{IconeDaBarra.Definir(Handle,0,dir,true);}catch{}
  idBarra=-1;recursoBarra=null;base.OnHandleDestroyed(e);
 }
 void AtualizarIconesWindows(){
  if(!IsHandleCreated||iconeAtual==null||iconePequeno==null)return;
  if(idBarra!=Aparencia.icone){
   try{
    recursoBarra=IconeDaBarra.Definir(Handle,Aparencia.icone,dir,false);
    if(recursoBarra!=null)idBarra=Aparencia.icone;
   }catch(Exception ex){RegistroLocal.Gravar("Interface","Erro","IconeBarra "+ex.GetType().Name);}
  }
  MensagemIcone(Handle,0x80,IntPtr.Zero,iconePequeno.Handle);
  MensagemIcone(Handle,0x80,(IntPtr)1,iconeAtual.Handle);
 }
 protected override void OnShown(EventArgs e){base.OnShown(e);AtualizarIconesWindows();}
 void AlturaFerramentas(){faixa.Height=Aparencia.compacta?39:(faixa.Width<950?81:64);}
 internal void EstiloJanela(){
  arvore.ItemHeight=Aparencia.Alturas[Aparencia.espaco];
  menu.Font=UI.Fonte();
  foreach(var item in menu.Items.OfType<ToolStripMenuItem>())item.DropDown.Font=menu.Font;
  var velho=iconeAtual;var pequenoAnterior=iconePequeno;
  iconePequeno=Simbolos.Icone(Aparencia.icone,SystemInformation.SmallIconSize.Width);
  Icon=iconeAtual=Simbolos.Icone(Aparencia.icone);
  AtualizarIconesWindows();
  if(velho!=null)velho.Dispose();
  if(pequenoAnterior!=null)pequenoAnterior.Dispose();
  var rotulo=menu.Items["YumobaMenuLogo"];var ant=rotulo.Image;rotulo.Image=Simbolos.Imagem(Aparencia.icone,20);if(ant!=null)ant.Dispose();
  var anterior=logoInicio;logoInicio=Simbolos.Imagem(Aparencia.icone,69);
  if(anterior!=null)anterior.Dispose();
  if(marca!=null)marca.Invalidate(new Rectangle(174,7,69,69));
  faixa.SuspendLayout();
  try{
   int x=3;
   foreach(var b in faixa.Controls.OfType<Button>()){
    if(b.Tag==null)b.Tag=Tuple.Create(b.Bounds,b.Text);
    var dadosBotao=(Tuple<Rectangle,string>)b.Tag;
    bool mini=Aparencia.compacta;
    b.AccessibleName=dadosBotao.Item2;dicas.SetToolTip(b,dadosBotao.Item2);
    b.TextImageRelation=mini?TextImageRelation.Overlay:TextImageRelation.ImageAboveText;
    b.Text=mini?"":dadosBotao.Item2;
    b.Bounds=mini?new Rectangle(x,1,38,35):dadosBotao.Item1;
    x+=40;
   }
   AlturaFerramentas();
  }finally{faixa.ResumeLayout(true);}
 }
 public Painel(){Disposed+=delegate{if(logoInicio!=null)logoInicio.Dispose();if(iconeAtual!=null)iconeAtual.Dispose();if(iconePequeno!=null)iconePequeno.Dispose();menusDinamicos.Dispose();};Construir();}

 void ReativarAba(TabPage tab){
  if(tab==null)return;
  var shell=CamadasSSH.Ativo(tab);
  if(shell!=null)shell.ReativarAba();
 }


 void Fechar(TabPage tab){
 if(tab==null||tab==inicio)return;if(telaCheia&&abaCheia==tab)RestaurarTela();if(tab==fixada)Reunir(false);
 if(menuAba!=null&&menuAba.Tag==tab)menuAba.Tag=null;
 var r=DesktopRdp.NaAba(tab);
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
 string BuscarSenhaSalto(Perfil alvo,string hash){
  var raiz=dados.FirstOrDefault(x=>x.Id==alvo.RaizSSH&&x.Tipo=="SSH");
  var segredo=raiz==null?null:Perfil.LerSalto(raiz,alvo,hash);
  if(segredo!=null)return segredo;
  var candidatos=dados.Where(x=>x.Tipo=="SSH"&&String.Equals(x.Host,alvo.Host,StringComparison.OrdinalIgnoreCase)
   &&x.Porta==alvo.Porta&&x.Usuario==alvo.Usuario&&String.IsNullOrEmpty(x.Arquivo)&&!String.IsNullOrEmpty(x.Segredo)
   &&(x.Via==alvo.Via||String.IsNullOrEmpty(x.Via))).OrderByDescending(x=>x.Via==alvo.Via).ToList();
  if(candidatos.Count==0||candidatos.Count>1&&candidatos[0].Via==candidatos[1].Via)return null;
  return candidatos[0].Senha();
 }
 void SalvarSenhaSalto(Perfil alvo,string hash,string valor){
  var novos=dados.Select(x=>x.Copia()).ToList();
  var raiz=novos.FirstOrDefault(x=>x.Id==(alvo.RaizSSH??alvo.Id)&&x.Tipo=="SSH");
  if(alvo.RaizSSH==null){
   if(raiz==null){raiz=alvo.Copia();raiz.Ponte=0;raiz.Temporaria=false;novos.Add(raiz);}
   if(raiz.Destinatario()!=alvo.Destinatario())throw new InvalidOperationException("O perfil mudou durante a conexão.");
   raiz.Guardar(valor);
  }else{
   if(raiz==null){
    var origem=alvo.EntradaRota;
    if(origem==null||origem.Id!=alvo.RaizSSH)throw new InvalidOperationException("Rota indisponível.");
    raiz=new Perfil{Id=origem.Id,Tipo="SSH",Nome=origem.Nome,Host=origem.Host,Porta=origem.Porta,Usuario=origem.Usuario,Via=origem.Via};
    novos.Add(raiz);
   }
   raiz.Memorizar(alvo,hash,valor);
  }
  Salvar(novos);
 }
 void Iniciar(Perfil p,bool debug){ if(telaCheia)RestaurarTela();p=p.Copia();
 var cmd=(p.Tipo=="SSH"||p.Tipo=="RDP")?null:p.Comando();
 if(cmd==null)p.Validar();
 Historico(p);
 if(p.Tipo=="Externo"){Process.Start(cmd);return;}
 if(p.Tipo=="RDP"){
 var tab=Nova(p);
 RegistroLocal.Gravar("RDP","Info","Conexão solicitada",p.Host);try{Rede(tab,p);var r=DesktopRdp.Anexar(tab);r.Preparar(p);r.Cliente().Connect();r.Monitorar(p.Host,()=>OcultarAoConectar(tab));}catch(Exception e){RegistroLocal.Gravar("RDP","Erro","Falha "+e.GetType().Name,p.Host);Fechar(tab);throw;}return;
 }
 if(p.Tipo!="SSH"){Process.Start(cmd);return;}
 if(string.IsNullOrEmpty(p.Usuario))p.Usuario=Environment.UserName;
 if(!dados.Any(o=>o.Id==p.Id)&&String.IsNullOrEmpty(p.Via)&&String.IsNullOrEmpty(p.Segredo)&&String.IsNullOrEmpty(p.Arquivo)){
   var iguais=dados.Where(o=>o.Tipo=="SSH"&&String.IsNullOrEmpty(o.Via)&&o.Destinatario()==p.Destinatario()).Take(2).ToList();
   if(iguais.Count==1){p.Id=iguais[0].Id;if(String.IsNullOrEmpty(iguais[0].Arquivo))p.Segredo=iguais[0].Segredo;}
  }
  p.ConsultarSalto=BuscarSenhaSalto;p.PersistirSalto=SalvarSenhaSalto;
  var t=Nova(p);try{Rede(t,p);new CamadasSSH(t,dir,debug,Estado){FecharAba=Fechar,AoConectar=OcultarAoConectar,PrepararRede=Rede}.Entrar(p);}
catch{Fechar(t);throw;}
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
  var tab=Visivel();
  var term=tab==null?null:CamadasSSH.Ativo(tab);
  if(term!=null){term.ShowFiles();return;}
  SftpExterno();
 }
 void SftpExterno(){
 var arquivo=DestinoSftp(Contexto());
 arquivo.Validar();
 var alvo=(String.IsNullOrEmpty(arquivo.Usuario)?"":arquivo.Usuario+"@")+arquivo.Host+" • porta "+arquivo.Porta;
 if(YumobaMessage.Show(this,"Abrir uma nova conexão SFTP externa para "+alvo+"?"+Environment.NewLine+"O OpenSSH pode solicitar autenticação própria. A senha salva não será enviada ao processo externo.","Yumoba v6 • SFTP",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
 Iniciar(arquivo,false);
 }
 void Abrir(){
 var p=Contexto();if(p==null){Editar(null,false);return;}
 if(p.Tipo=="Externo"&&YumobaMessage.Show("Abra apenas arquivos confiáveis. Abrir "+p.Arquivo+"?","Perfil externo",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
 Iniciar(p,false);
 }
 static string PrimeiraInstalacao(int linha){
 string nome="Yumoba-v"+linha+".exe";
 string destino=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Yumoba",nome);
 if(File.Exists(destino))return null;
 var escolha=YumobaMessage.Show("Instalar o Yumoba para sua conta em\n"+destino+"?\n\nSim: instalar e abrir.\nNão: usar a cópia portátil.","Yumoba • Instalação",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
 if(escolha==DialogResult.Cancel)throw new OperationCanceledException();
 if(escolha==DialogResult.No)return null;
 Directory.CreateDirectory(Path.GetDirectoryName(destino));
 var tmp=destino+"."+Guid.NewGuid().ToString("N")+".tmp";
 try{File.Copy(Application.ExecutablePath,tmp);File.Move(tmp,destino);}
 finally{if(File.Exists(tmp))File.Delete(tmp);}
 var pastaApp=Path.GetDirectoryName(destino);
 var arquivosApp=Directory.GetFiles(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath),"Assets"),"*.*").Where(File.Exists);
 foreach(var icone in arquivosApp){
  string assetsApp=Path.Combine(pastaApp,"Assets");Directory.CreateDirectory(assetsApp);string alvo=Path.Combine(assetsApp,Path.GetFileName(icone));File.Copy(icone,alvo,true);
 }
 return destino;
 }
 internal static bool RecuperarSessoes(string origem,string destino,Func<int,int,DialogResult> escolher){
  if(!File.Exists(origem)||!File.Exists(destino)||String.Equals(Path.GetFullPath(origem),Path.GetFullPath(destino),StringComparison.OrdinalIgnoreCase))return false;
  var antes=File.ReadAllBytes(destino);
  var locais=Repositorio.LerArquivo(destino);
  var anteriores=Repositorio.LerArquivo(origem);
  var porId=locais.ToDictionary(p=>p.Id);
  var grupos=anteriores.ToDictionary(p=>p.Id,p=>p.Grupo);
  var faltam=anteriores.Where(p=>!porId.ContainsKey(p.Id)).ToList();
  int conflitos=locais.Count(p=>grupos.ContainsKey(p.Id)&&Grupos.Limpar(p.Grupo)!=Grupos.Limpar(grupos[p.Id]));
  if(faltam.Count==0&&conflitos==0)return false;
  var decisao=escolher(faltam.Count,conflitos);
  if(decisao!=DialogResult.Yes&&decisao!=DialogResult.No)return false;
  if(decisao==DialogResult.No&&faltam.Count==0)return false;
  if(decisao==DialogResult.Yes)foreach(var p in locais)if(grupos.ContainsKey(p.Id))p.Grupo=grupos[p.Id];
  locais.AddRange(faltam);
  if(!File.ReadAllBytes(destino).SequenceEqual(antes))throw new IOException("Os perfis foram modificados. Reabra o Yumoba antes de restaurar.");
  File.Copy(destino,destino+".antes-recuperacao-"+Guid.NewGuid().ToString("N")+".enc");
  Repositorio.Gravar(destino,locais);
  var gravados=Repositorio.LerArquivo(destino).ToDictionary(p=>p.Id);
  if(gravados.Count!=locais.Count||locais.Any(p=>!gravados.ContainsKey(p.Id)||gravados[p.Id].Grupo!=p.Grupo))
   throw new IOException("Confira a cópia anterior à recuperação.");
  return true;
 }
 static void ConferirSessoes(bool manual){
  if(Path.GetFileName(dir)!="v6-testes")return;
  string origem=Path.Combine(Path.GetDirectoryName(dir),"v6","perfis.xml");
  if(!File.Exists(origem)||!File.Exists(db))return;
  string marcador=Path.Combine(dir,"ultima-importacao-v6.txt");
  string revisao;
  using(var sha=SHA256.Create())revisao=Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(origem)));
  if(!manual&&File.Exists(marcador)&&File.ReadAllText(marcador)==revisao)return;
  bool cancelado=false;
  bool mudou=RecuperarSessoes(origem,db,(faltam,conflitos)=>{
   var escolha=YumobaMessage.Show("Sessões novas na produção — "+faltam+"\nGrupos diferentes — "+conflitos+" sessões.\n\nSim — adicionar sessões e usar os grupos de produção.\nNão — adicionar sessões e manter os grupos locais.\nCancelar — manter tudo como está.","Restaurar sessões e grupos",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button3);
   cancelado=escolha==DialogResult.Cancel;return escolha;
  });
  if(!cancelado)File.WriteAllText(marcador,revisao);
  if(manual&&!cancelado)YumobaMessage.Show(mudou?"Sessões recuperadas.":"Nenhuma alteração necessária.");
 }
 internal static bool PrepararDev(string origem,string destino){
 if(File.Exists(destino)||File.Exists(destino+".bak")||!File.Exists(origem))return false;
 var pasta=Path.GetDirectoryName(destino);
 if(Directory.Exists(pasta)&&Directory.GetFiles(pasta,"perfis.xml.history.*").Length>0)return false;
 Directory.CreateDirectory(pasta);
 var tmp=destino+"."+Guid.NewGuid().ToString("N")+".tmp";
 try{
 File.Copy(origem,tmp,false);
 using(var f=File.OpenRead(tmp)){
 if(f.Length<=21||f.ReadByte()!=89||f.ReadByte()!=77||f.ReadByte()!=66||f.ReadByte()!=49)
 throw new InvalidDataException("Formato de perfis incompatível. Para importar, use um cofre protegido do Yumoba.");
 }
 File.Move(tmp,destino);
 return true;
 }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 [STAThread] static void Main(string[] args){

 Application.EnableVisualStyles();
 using(var m=new System.Threading.Mutex(false,@"Local\YumobaV6")){
 bool livre=true;try{livre=m.WaitOne(0);}catch(System.Threading.AbandonedMutexException){}if(!livre){YumobaMessage.Show("Yumoba v7.1.2 já está aberto.");return;}
 var raizDev=AppDomain.CurrentDomain.BaseDirectory;
 RegistroLocal.Iniciar(File.Exists(Path.Combine(raizDev,"Yumoba-v6.cs"))&&Directory.Exists(Path.Combine(raizDev,"logs"))?raizDev:dir);
 Application.ThreadException+=delegate(object sender,System.Threading.ThreadExceptionEventArgs argsErro){RegistroLocal.Erro(argsErro.Exception);YumobaMessage.Show("Falha na interface. Confira a Central de logs antes de continuar.","Yumoba");};
 try{PrepararDev(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Yumoba","v5","perfis.xml"),db);Repositorio.Inicializar(db,()=>Repositorio.Pedir("Desbloquear Yumoba v6",false),true);
 try{ConferirSessoes(false);}catch(Exception){YumobaMessage.Show("Não foi possível comparar as bases. Confira os perfis em Sessões → Restaurar sessões e grupos.");}
 Iconografia.atual=Iconografia.Ler(dir);Aparencia.Ler(dir);using(var w=new Painel()){w.Shown+=delegate{RegistroLocal.Medir();CentralAutenticacao.AoAbrir(w);w.Vigiar();w.VerificarLote();w.cicloVersao.Start();w.ConsultarVersao(false);};Application.Run(w);w.AplicarAoSair();}}catch(OperationCanceledException){}catch(CryptographicException){RegistroLocal.Gravar("Segurança","Erro","Falha ao desbloquear perfis");YumobaMessage.Show("Não foi possível abrir os perfis protegidos. Confira a senha mestra, a conta Windows e a integridade dos arquivos.");}catch(Exception e){RegistroLocal.Erro(e);YumobaMessage.Show(e.Message);}finally{RegistroLocal.Parar();Repositorio.Limpar();m.ReleaseMutex();}
 }
 }
}





public class Regra {
 public string Escuta,Alvo,Porta;
 public Regra(){}
 public Regra(string a,string b,string c){Escuta=a;Alvo=b;Porta=c;}
}
static class Idioma {
 internal static bool ingles;
 static readonly Dictionary<string,string> tabelas=new Dictionary<string,string>{
  {"&Sessões","&Sessions"},
  {"&Exibir","&View"},
  {"&Ferramentas","&Tools"},
  {"Central de logs…","Log viewer…"},
  {"A&bas","Ta&bs"},
  {"A&juda","&Help"},
  {"Importar sessões do MobaXterm…","Import MobaXterm sessions…"},
  {"Exportar perfis criptografados…","Export encrypted profiles…"},
  {"Importar perfis criptografados…","Import encrypted profiles…"},
  {"Nova sessão…","New session…"},
  {"Grupos…","Groups…"},
  {"Restaurar sessões e grupos…","Restore sessions and groups…"},
  {"Conectar","Connect"},
  {"Editar…","Edit…"},
  {"Duplicar perfil…","Duplicate profile…"},
  {"Excluir perfil…","Delete profile…"},
  {"Fechar aba","Close tab"},
  {"Sair","Exit"},
  {"Personalizar…","Customize…"},
  {"Início","Home"},
  {"Barra lateral","Sidebar"},
  {"Localizar sessão","Find session"},
  {"Dividir ou reunir SSH","Split or merge SSH"},
  {"Tela cheia","Full screen"},
  {"Conta Microsoft e autenticação…","Microsoft account and authentication…"},
  {"Bloquear Windows após 10 min sem atividade","Lock Windows after 10 minutes of inactivity"},
  {"Verificar atualizações agora","Check for updates now"},
  {"Senha mestra…","Master password…"},
  {"Arquivos SFTP","SFTP files"},
  {"SFTP externo…","External SFTP…"},
  {"Túnel Local…","Local tunnel…"},
  {"Túnel Remoto…","Remote tunnel…"},
  {"Túnel SOCKS5…","SOCKS5 tunnel…"},
  {"Copiar e colar • SSH e RDP…","Copy and paste • SSH and RDP…"},
  {"Nova sessão SSH…","New SSH session…"},
  {"Nova área de trabalho…","New remote desktop…"},
  {"Duplicar conexão","Duplicate connection"},
  {"Próxima aba","Next tab"},
  {"Aba anterior","Previous tab"},
  {"Sobre e atalhos","About and shortcuts"},
  {"Sessão","Session"},
  {"Editar","Edit"},
  {"Duplicar","Duplicate"},
  {"Sessões","Sessions"},
  {"Grupos","Groups"},
  {"Copiar","Copy"},
  {"Túneis","Tunnels"},
  {"Dividir","Split"},
  {"Fechar","Close"},
  {"Ajuda","Help"},
  {"Personalizar","Customize"},
  {"Tema da interface","Interface theme"},
  {"Fonte do SSH (px)","SSH font (px)"},
  {"Destacar palavras e caminhos no SSH","Highlight words and paths in SSH"},
  {"Restaurar padrão","Reset to defaults"},
  {"Cancelar","Cancel"},
  {"Aplicar","Apply"},
  {"SSH   /   Prévia","SSH   /   Preview"},
  {"Oceano","Ocean"},
  {"Ametista","Amethyst"},
  {"Grafite","Graphite"},
  {"Floresta","Forest"},{"Cobre","Copper"},{"Rubi","Ruby"},{"Eclipse","Eclipse"},
 };
 internal static string T(string texto){string t;return ingles&&texto!=null&&tabelas.TryGetValue(texto,out t)?t:texto;}
}
static class Simbolos {
 internal static readonly string[] Nomes={"Yumoba","Terminal","Órbita","Pulso","Hexa","Aurora"};
 static Color Cor(int n){return Color.FromArgb(255,Color.FromArgb(n));}
 internal static Bitmap Imagem(int id,int tamanho){
  if(id==0){
   using(var original=UI.CarregarAsset("Marca",tamanho))if(original!=null)return new Bitmap(original);
  }
  var img=new Bitmap(tamanho,tamanho);
  using(var g=Graphics.FromImage(img)){
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   g.ScaleTransform(tamanho/64f,tamanho/64f);
   var a=Cor(new[]{0x055966,0x09776a,0x5244c5,0xaf342e,0x12519e,0x943075}[id]);
   var b=Cor(new[]{0x091421,0x092735,0x24134b,0x4b102a,0x06173d,0x302568}[id]);
   using(var bg=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,0,64,64),a,b,55f))
   using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
    path.AddArc(1,1,28,28,180,90);path.AddArc(35,1,28,28,270,90);path.AddArc(35,35,28,28,0,90);path.AddArc(1,35,28,28,90,90);path.CloseFigure();g.FillPath(bg,path);
   }
   using(var p=new Pen(Color.White,5.5f))
   using(var q=new Pen(Cor(new[]{0x48ffe1,0x69ffce,0xfabfff,0xffc776,0x6aeaff,0xffbb9f}[id]),5)){
    p.StartCap=p.EndCap=q.StartCap=q.EndCap=System.Drawing.Drawing2D.LineCap.Round;
    p.LineJoin=q.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
    switch(id){
     case 1:g.DrawLines(p,new[]{new Point(15,17),new Point(30,31),new Point(15,45)});g.DrawLine(q,34,46,49,46);break;
     case 2:g.TranslateTransform(32,32);g.RotateTransform(-35);g.DrawEllipse(q,-25,-10,50,20);g.FillEllipse(Brushes.White,-11,-11,22,22);g.FillEllipse(Brushes.White,15,-12,8,8);break;
     case 3:g.DrawLines(q,new[]{new Point(9,34),new Point(20,34),new Point(27,15),new Point(36,49),new Point(43,30),new Point(54,30)});break;
     case 4:g.DrawPolygon(q,new[]{new Point(32,8),new Point(52,20),new Point(52,44),new Point(32,56),new Point(12,44),new Point(12,20)});g.DrawLines(p,new[]{new Point(23,24),new Point(32,33),new Point(41,24)});g.DrawLine(p,32,33,32,43);break;
     case 5:g.DrawLines(q,new[]{new Point(11,44),new Point(25,18),new Point(33,32)});g.DrawLines(p,new[]{new Point(25,46),new Point(40,17),new Point(53,44)});break;
     default:g.DrawLines(p,new[]{new Point(17,16),new Point(32,33),new Point(47,16)});g.DrawLine(q,32,33,32,50);break;
    }
   }
  }
  return img;
 }
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
 internal static Icon Icone(int id,int tamanho=64){
  if(id==0&&tamanho==64){var original=Icon.ExtractAssociatedIcon(Application.ExecutablePath);if(original!=null)return original;}
  using(var b=Imagem(id,tamanho)){
   IntPtr h=b.GetHicon();try{using(var ic=Icon.FromHandle(h))return (Icon)ic.Clone();}finally{DestroyIcon(h);}
  }
 }
 internal static void Exportar(int id,string arquivo){
  int[] sizes={16,24,32,48,64,128,256};
  var pngs=new List<byte[]>();
  foreach(int n in sizes)using(var b=Imagem(id,n))using(var mem=new MemoryStream()){b.Save(mem,System.Drawing.Imaging.ImageFormat.Png);pngs.Add(mem.ToArray());}
  using(var w=new BinaryWriter(File.Create(arquivo))){
   w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)sizes.Length);int pos=6+sizes.Length*16;
   for(int i=0;i<sizes.Length;i++){
    byte n=(byte)(sizes[i]%256);w.Write(n);w.Write(n);w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)32);
    w.Write(pngs[i].Length);w.Write(pos);pos+=pngs[i].Length;
   }
   foreach(var bytes in pngs)w.Write(bytes);
  }
 }
}

static class Aparencia {
 internal static readonly string[] Familias={"Open Sans","Segoe UI","Arial","Tahoma","Verdana"};
 internal static readonly int[] Alturas={25,21,30,36};
 internal static int familia,escala,espaco,acento;
 internal static Color Destaque(int temaAtual,int cor){
  return cor==0?cores[temaAtual][5]:Color.FromArgb(255,Color.FromArgb(new[]{0,0x63e9ce,0x88caff,0xdeb2ff,0xffce70,0xff99ad}[cor]));
 }
 internal static void Interface(int fam,int tam,int gap,int cor){
  familia=fam;escala=tam;espaco=gap;acento=cor;
 }
 internal static int icone,fonte,tinta;
 internal static bool compacta;
 internal static readonly string[] Fontes={"JetBrains Mono","Consolas","Courier New"};
 internal static readonly string[] Tintas={"Neve","Menta","Âmbar","Celeste"};
 internal static readonly int[] Texto={0xe2edf6,0x97f5c6,0xffd181,0x9ddaff};
 internal static Font Mono(int n,int px){return n==0?UI.FonteMono(px):new Font(Fontes[n],px,FontStyle.Regular,GraphicsUnit.Pixel);}

 internal static int tema, tamanho=12;
 internal static bool destacar=true;
 internal static readonly string[] nomes={"Original","Oceano","Ametista","Grafite","Floresta","Cobre","Rubi","Eclipse"};
 // Fundo, barra, área, campo, linha, destaque, seleção, terminal, botão principal.
 internal static readonly Color[][] cores=new[]{
  "161d27 243040 1c2736 181a1e 42464c 4edac6 195a5f 101b29 0a6d69",
  "101c30 203a58 172941 101929 385675 76caff 214a75 081425 195b91",
  "211a31 392e50 2d2340 191328 58466d d4a5ff 563779 150f21 704398",
  "191a1c 323335 252628 141517 494b50 ffc46b 67451d 101113 865018",
  "10231d 1e4032 173128 0b1916 38634c 83efa6 245940 081912 226446",
  "291d19 482e24 39241f 211815 78503c ffa57a 693923 1b110d 8c4320",
  "291621 482235 351d2c 21121c 71374e ff8eaa 65263f 190d15 95304d",
  "08090e 1c1e2a 121421 0d0f17 41465a c0caff 343958 020309 434c88"
 }.Select(row=>row.Split(' ').Select(v=>Color.FromArgb(255,Color.FromArgb(Convert.ToInt32(v,16)))).ToArray()).ToArray();
 internal static Color Terminal{get{return cores[tema][7];}}
 internal static Color Botao{get{return cores[tema][8];}}
 static void Definir(int i,int px,bool realce){
  tema=i;tamanho=px;destacar=realce;var c=cores[i];
  UI.Fundo=c[0];UI.Barra=c[1];UI.Area=c[2];UI.Campo=c[3];UI.Linha=c[4];UI.Azul=Destaque(i,acento);UI.Ativo=c[6];
 }
 internal static void Ler(string dir){
  try{
   var path=Path.Combine(dir,"aparencia.ini");if(!File.Exists(path)||new FileInfo(path).Length>128)return;var v=File.ReadAllLines(path);int i,px;bool realce;
   if((v.Length==3||v.Length==4||v.Length==8||v.Length==12)&&Int32.TryParse(v[0],out i)&&i>=0&&i<cores.Length&&Int32.TryParse(v[1],out px)&&px>=10&&px<=24&&Boolean.TryParse(v[2],out realce)){int logo=0,f=0,t=0;bool mini=false;
    if(v.Length>=8&&(!int.TryParse(v[4],out logo)||logo<0||logo>=Simbolos.Nomes.Length||
     !int.TryParse(v[5],out f)||f<0||f>=Fontes.Length||!int.TryParse(v[6],out t)||t<0||t>=Texto.Length||!bool.TryParse(v[7],out mini)))return;
    int fam=0,tam=0,gap=0,cor=0;
    if(v.Length==12&&(!int.TryParse(v[8],out fam)||fam<0||fam>=Familias.Length||
      !int.TryParse(v[9],out tam)||tam<0||tam>3||!int.TryParse(v[10],out gap)||gap<0||gap>=Alturas.Length||
      !int.TryParse(v[11],out cor)||cor<0||cor>5))return;
    Interface(fam,tam,gap,cor);
    Definir(i,px,realce);Idioma.ingles=v.Length>=4&&v[3]=="en";icone=logo;fonte=f;tinta=t;compacta=mini;}
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static Color Trocar(Color c,Color[] anterior){
  int k=Array.IndexOf(anterior,c);return k<0?c:k==5?UI.Azul:cores[tema][k];
 }
 static void Atualizar(Control c,Color[] anterior){
  if(c.IsDisposed||c is AxHost)return;
  var terminal=c as Shell;
  if(terminal!=null){terminal.AplicarAparencia();return;}
  UI.RefazerFonte(c);
  var fundo=Trocar(c.BackColor,anterior);if(fundo!=c.BackColor)c.BackColor=fundo;
  var texto=Trocar(c.ForeColor,anterior);if(texto!=c.ForeColor)c.ForeColor=texto;
  var b=c as Button;if(b!=null)b.FlatAppearance.MouseOverBackColor=UI.Ativo;
  if(c.HasChildren)foreach(Control child in c.Controls)Atualizar(child,anterior);
  c.Invalidate();
 }
 internal static void Salvar(Control painel,string dir,int i,int px,bool realce,bool ingles,int logo=0,int f=0,int t=0,bool mini=false,int fam=0,int tam=0,int gap=0,int cor=0){
  Directory.CreateDirectory(dir);
  string path=Path.Combine(dir,"aparencia.ini");
  File.WriteAllLines(path,new[]{i.ToString(),px.ToString(),realce.ToString(),ingles?"en":"pt",logo.ToString(),f.ToString(),t.ToString(),mini.ToString(),fam.ToString(),tam.ToString(),gap.ToString(),cor.ToString()});
  icone=logo;fonte=f;tinta=t;compacta=mini;

  var anterior=(Color[])cores[tema].Clone();anterior[5]=UI.Azul;
  Interface(fam,tam,gap,cor);Definir(i,px,realce);
  painel.SuspendLayout();
  try{Atualizar(painel,anterior);}finally{painel.ResumeLayout(true);}
  var janela=painel as Painel;if(janela!=null)janela.EstiloJanela();
 }
 internal static void Abrir(Form painel,string dir){
  using(var f=new Preferencias(painel,dir))f.ShowDialog(painel);
 }
}
class Iconografia {
 static readonly Dictionary<string,int> glifos=new Dictionary<string,int>{
  {"SSH",0xE756},
  {"Terminal",0xE756},
  {"RDP",0xE7F4},
  {"SFTP",0xE8B7},
  {"Pasta",0xE8B7},
  {"Grupos",0xE902},
  {"Nova pasta",0xE8F4},
  {"Recentes",0xE823},
  {"Local",0xE80F},
  {"Início",0xE80F},
  {"Remoto",0xE774},
  {"SOCKS5",0xE968},
  {"Túneis",0xE968},
  {"Externo",0xE943},
  {"Código",0xE943},
  {"Nova",0xE710},
  {"Sessão",0xE710},
  {"Conectar",0xE703},
  {"Editar",0xE70F},
  {"Renomear",0xE8AC},
  {"Duplicar",0xE8C8},
  {"Sessões",0xE8F1},
  {"Copiar",0xE8C8},
  {"Tela cheia",0xE740},
  {"Dividir",0xE745},
  {"Localizar",0xE721},
  {"Fechar",0xE711},
  {"Minimizar",0xE921},
  {"Maximizar",0xE922},
  {"Restaurar",0xE923},
  {"Anterior",0xE76B},
  {"Próximo",0xE76C},
  {"Ajuda",0xE897},
  {"Atualizar",0xE72C},
  {"Subir",0xE74A},
  {"Pai",0xE74A},
  {"Enviar",0xE898},
  {"Baixar",0xE896},
  {"Arquivo",0xE7C3},
  {"Texto",0xE8A5},
  {"Imagem",0xE91B},
  {"Compactado",0xF012},
  {"Apagar",0xE74D},
  {"Configurações",0xE713},
  {"Link",0xE71B}
 };
 internal static Iconografia atual=new Iconografia();
 internal bool windows;
 internal Dictionary<string,string> itens=new Dictionary<string,string>();
 internal Iconografia Copia(){return new Iconografia{windows=windows,itens=new Dictionary<string,string>(itens)};}
 static string Arquivo(string dir){return Path.Combine(dir,"icones.ini");}
 internal static Iconografia Ler(string dir){
  var c=new Iconografia();
  try{
   foreach(var linha in File.ReadAllLines(Arquivo(dir))){
    var a=linha.Split('=');
    if(a.Length!=2)continue;
    if(a[0]=="Windows")c.windows=a[1]=="1";
    else if(glifos.ContainsKey(a[0])&&a[1].Length>1&&"BW".Contains(a[1][0])&&glifos.ContainsKey(a[1].Substring(1)))c.itens[a[0]]=a[1];
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return c;
 }
 internal void Salvar(string dir){
  Directory.CreateDirectory(dir);
  var path=Arquivo(dir);var temp=path+".tmp";
  File.WriteAllLines(temp,new[]{windows?"Windows=1":"Windows=0"}.Concat(itens.Select(x=>x.Key+"="+x.Value)).ToArray());
  File.Copy(temp,path,true);File.Delete(temp);
 }
 internal Image Imagem(string id,int tam){
  string opt;bool win=windows;
  if(itens.TryGetValue(id,out opt)){win=opt[0]=='W';id=opt.Substring(1);}
  int codigo;
  if(win&&glifos.TryGetValue(id,out codigo)){
   using(var f=new Font("Segoe MDL2 Assets",tam*.86f,FontStyle.Regular,GraphicsUnit.Pixel)){
    if(f.Name=="Segoe MDL2 Assets"){
     var b=new Bitmap(tam,tam);
     using(var g=Graphics.FromImage(b))using(var tinta=new SolidBrush(UI.Texto))
     using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.NoClip}){
      g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
      g.DrawString(((char)codigo).ToString(),f,tinta,new RectangleF(0,0,tam,tam),fmt);
     }
     return b;
    }
   }
  }
  return UI.AssetOriginal(id,tam);
 }
 static string T(string pt,string en){return Idioma.ingles?en:pt;}
 internal bool Editar(Form dono){
  using(var f=new YumobaWindow{Text=T("Ícones da interface","Interface icons"),ClientSize=new Size(580,414),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false}){
   UI.TextoEm(f,T("Conjunto padrão","Default set"),20,14,540,25,true);
   var suite=UI.Por(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},20,44,540,32);
   suite.Items.AddRange(new[]{"Bootstrap","Windows • Segoe MDL2"});suite.SelectedIndex=windows?1:0;
   UI.TextoEm(f,T("Ação","Action"),20,92,210,26,true);
   UI.TextoEm(f,T("Ícone específico","Individual icon"),246,92,310,26,true);
   var lista=UI.Por(f,new ListBox{BackColor=UI.Campo,ForeColor=UI.Texto,IntegralHeight=false},20,126,210,174);
   var escolha=UI.Por(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},246,126,314,32);
   var nomes=glifos.Keys.OrderBy(x=>x).ToArray();
   var opcoes=new List<string>{""};escolha.Items.Add(T("Usar conjunto padrão","Use default set"));
   foreach(var n in nomes)lista.Items.Add(Idioma.T(n));
   foreach(var prefixo in new[]{"B","W"})foreach(var n in nomes){
    opcoes.Add(prefixo+n);escolha.Items.Add((prefixo=="B"?"Bootstrap":"Windows")+"  /  "+Idioma.T(n));
   }
   var previa=UI.Por(f,new Panel{BackColor=UI.Barra},246,168,314,75);
   previa.Paint+=delegate(object sender,PaintEventArgs e){
    if(lista.SelectedIndex<0)return;
    int x=80;
    foreach(int t in new[]{16,24,40})using(var img=Imagem(nomes[lista.SelectedIndex],t)){
     if(img!=null)e.Graphics.DrawImageUnscaled(img,x,(75-t)/2);x+=60;
    }
   };
   Action atualizar=()=>{string v;escolha.SelectedIndex=itens.TryGetValue(nomes[lista.SelectedIndex],out v)?opcoes.IndexOf(v):0;previa.Invalidate();};
   lista.SelectedIndexChanged+=delegate{if(lista.SelectedIndex>=0)atualizar();};
   escolha.SelectedIndexChanged+=delegate{
    if(lista.SelectedIndex<0||escolha.SelectedIndex<0)return;
    string id=nomes[lista.SelectedIndex];
    if(escolha.SelectedIndex==0)itens.Remove(id);else itens[id]=opcoes[escolha.SelectedIndex];
    previa.Invalidate();
   };
   suite.SelectedIndexChanged+=delegate{windows=suite.SelectedIndex==1;previa.Invalidate();};
   lista.SelectedIndex=0;
   UI.Btn(f,T("Limpar todas as exceções","Clear all overrides"),246,262,314,36,()=>{itens.Clear();atualizar();});
   UI.TextoEm(f,T("Clique em Aplicar na personalização e reinicie o Yumoba.","Click Apply in Customize and restart Yumoba."),20,307,540,44);
   f.CancelButton=UI.Btn(f,Idioma.T("Cancelar"),292,358,126,36,()=>f.DialogResult=DialogResult.Cancel);
   f.AcceptButton=UI.Btn(f,"OK",434,358,126,36,()=>f.DialogResult=DialogResult.OK,true);
   return f.ShowDialog(dono)==DialogResult.OK;
  }
 }
}
class Preferencias:YumobaWindow {
 int escolha=Aparencia.tema,logo=Aparencia.icone;
 Button[] temas=new Button[Aparencia.nomes.Length],logos=new Button[Simbolos.Nomes.Length];
 NumericUpDown pixels;
 CheckBox realce,en,mini;
 Panel previa;
 ComboBox fonte,tinta,familia,escala,espaco,acento;
 string T(string pt,string english){return Idioma.ingles?english:pt;}
 void Titulo(string txt,int x,int y,int w){
  var l=UI.TextoEm(this,txt,x,y,w,24,true);l.TextAlign=ContentAlignment.MiddleLeft;
 }
 ComboBox Lista(string nome,string[] itens,int valor,int x,int y,int w){
  var c=UI.Por(this,new ComboBox{Name=nome,AccessibleName=nome,DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=UI.Barra,ForeColor=UI.Texto,Font=UI.Fonte(14)},x,y,w,30);
  c.DrawMode=DrawMode.OwnerDrawFixed;c.ItemHeight=22;
  c.DrawItem+=delegate(object sender,DrawItemEventArgs e){
   if(e.Index<0)return;
   using(var bg=new SolidBrush((e.State&DrawItemState.Selected)!=0?UI.Ativo:UI.Barra))e.Graphics.FillRectangle(bg,e.Bounds);
   TextRenderer.DrawText(e.Graphics,c.Items[e.Index].ToString(),c.Font,e.Bounds,UI.Texto,TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
  };
  c.Items.AddRange(itens);c.SelectedIndex=valor;c.SelectedIndexChanged+=delegate{previa.Invalidate();};return c;
 }
 void Selecionar(int indice,int marca){
  escolha=indice;logo=marca;
  for(int k=0;k<temas.Length;k++){
   var b=temas[k];b.FlatAppearance.BorderSize=k==indice?2:1;
   b.FlatAppearance.BorderColor=Aparencia.cores[k][k==indice?5:4];
   b.Text=(k==indice?"✓  ":"")+Idioma.T(Aparencia.nomes[k]);
  }
  for(int k=0;k<logos.Length;k++){
   var b=logos[k];b.FlatAppearance.BorderSize=k==logo?2:1;
   b.FlatAppearance.BorderColor=k==logo?Aparencia.cores[escolha][5]:UI.Linha;
   b.BackColor=k==logo?Aparencia.cores[escolha][1]:UI.Area;
  }
  previa.Invalidate();
 }
 void Exportar(){
  using(var dlg=new SaveFileDialog{Title=T("Exportar ícone","Export icon"),Filter="Windows (*.ico)|*.ico",DefaultExt="ico",AddExtension=true,FileName="Yumoba-"+Simbolos.Nomes[logo]+".ico"}){
   if(dlg.ShowDialog(this)==DialogResult.OK)Simbolos.Exportar(logo,dlg.FileName);
  }
 }
 internal Preferencias(Form painel,string dir){
  Text=Idioma.T("Personalizar");ClientSize=new Size(748,628);StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
  Titulo(Idioma.T("Tema da interface"),22,12,300);
  for(int k=0;k<temas.Length;k++){
   int id=k;var c=Aparencia.cores[k];
   var b=temas[k]=UI.Btn(this,"",22+k%4*178,43+k/4*41,170,34,()=>Selecionar(id,logo));
   b.Name="Tema"+k;b.BackColor=c[2];b.ForeColor=c[5];b.FlatAppearance.MouseOverBackColor=c[6];
  }
  Titulo(T("Ícone do aplicativo","App icon"),22,133,245);
  var exportar=UI.Btn(this,T("Exportar .ico","Export .ico"),599,129,127,28,Exportar);
  exportar.ForeColor=UI.Azul;exportar.BackColor=UI.Area;
  for(int k=0;k<logos.Length;k++){
   int id=k;var b=logos[k]=UI.Btn(this,Simbolos.Nomes[k],22+k*119,165,109,69,()=>Selecionar(escolha,id));
   b.Name="Icone"+k;b.Image=Simbolos.Imagem(k,34);b.TextImageRelation=TextImageRelation.ImageAboveText;
   b.Disposed+=delegate{b.Image.Dispose();};b.FlatAppearance.MouseOverBackColor=UI.Ativo;
  }
  Titulo(T("Fonte do terminal","Terminal font"),22,249,185);
  Titulo(T("Letra (px)","Size (px)"),216,249,100);
  Titulo(T("Texto padrão","Default text"),332,249,140);
  fonte=Lista("Fonte",Aparencia.Fontes,Aparencia.fonte,22,279,180);
  pixels=UI.Por(this,new NumericUpDown{AccessibleName="Fonte do SSH em pixels",Minimum=10,Maximum=24,Value=Aparencia.tamanho,BackColor=UI.Campo,ForeColor=UI.Texto,Font=UI.Fonte(15)},216,279,100,27);
  tinta=Lista("Texto",Idioma.ingles?new[]{"Snow","Mint","Amber","Sky"}:Aparencia.Tintas,Aparencia.tinta,332,279,142);
  realce=UI.Check(this,T("Destacar palavras no SSH","Highlight SSH keywords"),493,251,232,Aparencia.destacar);
  mini=UI.Check(this,T("Barra compacta","Compact toolbar"),493,279,232,Aparencia.compacta);
  Titulo(T("Fonte da interface","Interface font"),22,319,187);
  Titulo(T("Tamanho","Size"),216,319,100);
  Titulo(T("Espaço entre sessões","Session spacing"),332,319,188);
  Titulo(T("Cor de destaque","Accent color"),538,319,188);
  familia=Lista("Interface",Aparencia.Familias,Aparencia.familia,22,347,180);
  escala=Lista("Escala",new[]{"13 px","12 px","14 px","15 px"},Aparencia.escala,216,347,100);
  espaco=Lista("Espaco",Idioma.ingles?new[]{"Standard","Compact","Comfortable","Wide"}:new[]{"Padrão","Compacto","Confortável","Amplo"},Aparencia.espaco,332,347,190);
  acento=Lista("Acento",Idioma.ingles?new[]{"Theme","Mint","Sky","Lilac","Gold","Rose"}:new[]{"Do tema","Menta","Celeste","Lilás","Dourado","Rosa"},Aparencia.acento,538,347,188);
  previa=UI.Por(this,new Panel(),22,389,704,139);
  previa.Paint+=delegate(object sender,PaintEventArgs e){
   var g=e.Graphics;var c=Aparencia.cores[escolha];g.Clear(c[7]);
   using(var barra=new SolidBrush(c[1]))g.FillRectangle(barra,0,0,704,32);
   var corAtiva=Aparencia.Destaque(escolha,acento.SelectedIndex);
   using(var linha=new SolidBrush(corAtiva))g.FillRectangle(linha,0,30,154,2);
   g.DrawImage(logos[logo].Image,12,5,21,21);
   using(var amostra=UI.FonteInterface(familia.SelectedIndex,escala.SelectedIndex,13,false))
    TextRenderer.DrawText(g,T("Início    /    Sessões    /    Terminal","Home    /    Sessions    /    Terminal"),amostra,new Point(40,6),UI.Texto);
   TextRenderer.DrawText(g,Idioma.T(Aparencia.nomes[escolha]),Font,new Rectangle(510,0,180,30),corAtiva,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
   using(var mono=Aparencia.Mono(fonte.SelectedIndex,(int)pixels.Value)){
    var cor=Color.FromArgb(255,Color.FromArgb(Aparencia.Texto[tinta.SelectedIndex]));
    var flags=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
    int dy=Math.Min(32,Math.Max(22,mono.Height+1));
    TextRenderer.DrawText(g,"dev@servidor:~ $ uptime",mono,new Point(15,38),cor,flags);
    TextRenderer.DrawText(g,"14:32   •   3 users   •   load: 0.24",mono,new Point(15,38+dy),cor,flags);
    TextRenderer.DrawText(g,"status: ",mono,new Point(15,38+2*dy),cor,flags);
    int x=TextRenderer.MeasureText(g,"status: ",mono,new Size(500,36),flags).Width;
    TextRenderer.DrawText(g,"running",mono,new Point(15+x,38+2*dy),realce.Checked?Color.FromArgb(86,214,154):cor,flags);
   }
  };
  pixels.ValueChanged+=delegate{previa.Invalidate();};realce.CheckedChanged+=delegate{previa.Invalidate();};
  en=UI.Check(this,T("Menus em inglês (prévia)  •  Reinicie para mudar o idioma","English menus (preview)  •  Restart to change language"),22,535,693,Idioma.ingles);
  var icones=Iconografia.Ler(dir);
  UI.Btn(this,T("Ícones da interface…","Interface icons…"),210,574,265,36,()=>{var copia=icones.Copia();if(copia.Editar(this))icones=copia;});
  UI.Btn(this,Idioma.T("Restaurar padrão"),22,574,174,36,()=>{icones=new Iconografia();familia.SelectedIndex=escala.SelectedIndex=espaco.SelectedIndex=acento.SelectedIndex=0;en.Checked=false;mini.Checked=false;fonte.SelectedIndex=tinta.SelectedIndex=0;pixels.Value=12;realce.Checked=true;Selecionar(0,0);});
  CancelButton=UI.Btn(this,Idioma.T("Cancelar"),494,574,109,36,()=>{DialogResult=DialogResult.Cancel;});
  AcceptButton=UI.Btn(this,Idioma.T("Aplicar"),613,574,113,36,()=>{try{icones.Salvar(dir);}catch(Exception ex){YumobaMessage.Show(ex.Message);return;}Aparencia.Salvar(painel,dir,escolha,(int)pixels.Value,realce.Checked,en.Checked,logo,fonte.SelectedIndex,tinta.SelectedIndex,mini.Checked,familia.SelectedIndex,escala.SelectedIndex,espaco.SelectedIndex,acento.SelectedIndex);DialogResult=DialogResult.OK;},true);
  Selecionar(escolha,logo);
 }
}

static class UI {
 static readonly PrivateFontCollection fontesPrivadas=new PrivateFontCollection();
 static FontFamily fonteInter,fonteMono;
 static UI(){
  try{
   string baseDir=AppDomain.CurrentDomain.BaseDirectory;
    string assets=Path.Combine(baseDir,"Assets"),sans=Path.Combine(assets,"OpenSans-Regular.ttf"),sansBold=Path.Combine(assets,"OpenSans-Bold.ttf"),mono=Path.Combine(assets,"JetBrainsMono.ttf");
    if(File.Exists(sans)){fontesPrivadas.AddFontFile(sans);if(File.Exists(sansBold))fontesPrivadas.AddFontFile(sansBold);fonteInter=fontesPrivadas.Families.FirstOrDefault(f=>f.Name.IndexOf("Open Sans",StringComparison.OrdinalIgnoreCase)>=0);}
   if(File.Exists(mono)){fontesPrivadas.AddFontFile(mono);fonteMono=fontesPrivadas.Families.FirstOrDefault(f=>f.Name.IndexOf("JetBrains Mono",StringComparison.OrdinalIgnoreCase)>=0);}
  }catch{}
 }
 public static Color Fundo=Color.FromArgb(22,29,39),Barra=Color.FromArgb(36,48,64),Area=Color.FromArgb(28,39,54),Campo=Color.FromArgb(24,26,30),Linha=Color.FromArgb(66,70,76),Texto=Color.FromArgb(238,240,243),Fraco=Color.FromArgb(172,181,193),Azul=Color.FromArgb(78,218,198),Verde=Color.FromArgb(122,216,153),Ouro=Color.FromArgb(249,191,94),Ativo=Color.FromArgb(25,90,95);
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Font,Tuple<float,bool,int,int>> fontesUI=new System.Runtime.CompilerServices.ConditionalWeakTable<Font,Tuple<float,bool,int,int>>();
 internal static Font FonteInterface(int familia,int escala,float size,bool bold){
  var estilo=bold?FontStyle.Bold:FontStyle.Regular;
  float ajustado=size+(size>22?0:new[]{0,-1,1,2}[escala]);
  return familia==0?new Font(fonteInter??FontFamily.GenericSansSerif,ajustado,estilo,GraphicsUnit.Pixel):new Font(Aparencia.Familias[familia],ajustado,estilo,GraphicsUnit.Pixel);
 }
 public static Font Fonte(float size=13,bool bold=false){
  var f=FonteInterface(Aparencia.familia,Aparencia.escala,size,bold);
  fontesUI.Add(f,Tuple.Create(size,bold,Aparencia.familia,Aparencia.escala));return f;
 }
 internal static void RefazerFonte(Control c){
  Tuple<float,bool,int,int> estilo;
  if(fontesUI.TryGetValue(c.Font,out estilo)&&(estilo.Item3!=Aparencia.familia||estilo.Item4!=Aparencia.escala))c.Font=Fonte(estilo.Item1,estilo.Item2);
 }
 public static Font FonteMono(float size=13,bool bold=false){return new Font(fonteMono??FontFamily.GenericMonospace,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 public static void Tentar(Action a){try{a();}catch(Exception e){RegistroLocal.Erro(e);YumobaMessage.Show(e.Message,"Yumoba v6",MessageBoxButtons.OK,MessageBoxIcon.Information);}}
 public static T Por<T>(Control p,T c,int x,int y,int w,int h) where T:Control{
 c.SetBounds(x,y,w,h);p.Controls.Add(c);return c;}
 public static Label TextoEm(Control p,string s,int x,int y,int w,int h,bool bold=false){
  return Por(p,new Label{Text=s,UseMnemonic=false,TextAlign=ContentAlignment.MiddleCenter,AutoEllipsis=true,BackColor=Color.Transparent,ForeColor=Texto,Font=Fonte(13,bold)},x,y,w,h);}
 public static Button Btn(Control p,string s,int x,int y,int w,int h,Action a,bool destaque=false){
  var b=Por(p,new Button{Text=s,AutoEllipsis=true,ForeColor=Texto,BackColor=destaque?Aparencia.Botao:Color.FromArgb(42,60,79),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,Font=Fonte(13,destaque),UseVisualStyleBackColor=false},x,y,w,h);
 b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Ativo;b.Click+=delegate{Tentar(a);};return b;}
 public static TextBox CampoEm(Control p,string id,int x,int y,int w,string val=""){
 var box=Por(p,new TextBox{BorderStyle=BorderStyle.FixedSingle,BackColor=Campo,ForeColor=Texto,Font=Fonte(16),Text=val??"",Name=id,AccessibleName=id},x,y,w,29);return box;}
 public static CheckBox Check(Control p,string s,int x,int y,int w,bool value){
 return Por(p,new CheckBox{ForeColor=Texto,Text=s,Checked=value,FlatStyle=FlatStyle.Standard,BackColor=Color.Transparent},x,y,w,25);}
 public static readonly string[] tipos={"SSH","RDP","SFTP","Local","Remoto","SOCKS5","Externo"};
 static string Asset(string id){
  switch(id){
   case "Marca":return "Yumoba-logo.png";
    case "SSH":case "Terminal":return "Icon-linux-tux.png";
    case "RDP":return "Icon-windows.png";
   case "SFTP":case "Pasta":case "Grupos":case "Nova pasta":return id=="Nova pasta"?"Icon-folder-plus.png":"Icon-folder-fill.png";
   case "Recentes":return "Icon-clock-history.png";
   case "Local":case "Início":return "Icon-house-door-fill.png";
   case "Remoto":return "Icon-globe2.png";
   case "SOCKS5":case "Túneis":return "Icon-diagram-3.png";
   case "Externo":case "Código":return "Icon-file-earmark-code.png";
   case "Nova":case "Sessão":return "Icon-plus-circle.png";
   case "Conectar":return "Icon-box-arrow-in-right.png";
   case "Editar":case "Renomear":return "Icon-pencil.png";
   case "Duplicar":return "Icon-files.png";
   case "Sessões":return "Icon-layers-fill.png";
   case "Copiar":return "Icon-clipboard.png";
   case "Tela cheia":case "Dividir":return "Icon-arrows-fullscreen.png";
   case "Localizar":return "Icon-search.png";
   case "Fechar":return "Icon-x-lg.png";
   case "Minimizar":return "Icon-dash.png";
   case "Maximizar":return "Icon-square.png";
   case "Restaurar":return "Icon-fullscreen-exit.png";
   case "Anterior":return "Icon-chevron-left.png";
   case "Próximo":return "Icon-chevron-right.png";
   case "Ajuda":return "Icon-question-circle.png";
   case "Atualizar":return "Icon-arrow-clockwise.png";
   case "Subir":case "Pai":return "Icon-arrow-up.png";
   case "Enviar":return "Icon-upload.png";
   case "Baixar":return "Icon-download.png";
   case "Arquivo":return "Icon-file-earmark.png";
   case "Texto":return "Icon-file-earmark-text.png";
   case "Imagem":return "Icon-filetype-png.png";
   case "Compactado":return "Icon-file-earmark-zip.png";
   case "Apagar":return "Icon-trash3.png";
   case "Configurações":return "Icon-gear.png";
   case "Link":return "Icon-link-45deg.png";
   default:return null;
  }
 }
  internal static Image CarregarAsset(string id,int tam){return Iconografia.atual.Imagem(id,tam);}
 internal static Image AssetOriginal(string id,int tam){
  var nome=Asset(id);if(nome==null)return null;
   string caminho=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Assets",nome);
  if(!File.Exists(caminho))return null;
  using(var original=Image.FromFile(caminho))return new Bitmap(original,tam,tam);
 }
 internal static Image CarregarIconeArquivo(string id){
   string caminho=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Assets","Icon-"+id+".png");
  if(!File.Exists(caminho))return null;
   using(var original=Image.FromFile(caminho))return new Bitmap(original,14,14);
 }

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
  var asset=CarregarAsset(id,tam);
  if(asset!=null)return asset;
  var fallback=CarregarAsset("Arquivo",tam);
  return fallback??new Bitmap(tam,tam);
 }
 public static Image IconeAberta(string id,int tam){
  var img=Icone(id,tam);
  using(var g=Graphics.FromImage(img))using(var halo=new SolidBrush(Color.FromArgb(18,27,41)))using(var dot=new SolidBrush(Color.FromArgb(68,225,140))){
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   float d=Math.Max(5,tam*.36f),x=tam-d,y=tam-d;
   g.FillEllipse(halo,x-1,y-1,d+2,d+2);g.FillEllipse(dot,x,y,d,d);
  }
  return img;
 }
 public static Button Ferramenta(Control p,string nome,int x,int y,int w,int h,Action a){
  var b=Btn(p,Idioma.T(nome),x,y,w,h,a);b.BackColor=Barra;b.Image=Icone(nome,23);b.TextImageRelation=TextImageRelation.ImageAboveText;b.Font=Fonte(11);b.Margin=Padding.Empty;
 b.Disposed+=delegate{b.Image.Dispose();};return b;}
 public static void Limpar(Control p){while(p.Controls.Count>0)p.Controls[0].Dispose();}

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



class Editor:YumobaWindow {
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
 internal ComboBox grupo;
 internal TextBox nome,host,porta,usuario,senha,chave,arquivo;
 internal ComboBox via;
 internal CheckBox caixaX,arquivosPermitidos,monitorPermitido,lembrar,ctrl,ajustar,reconectar,copiar,imprimir;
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
 Icon=Simbolos.Icone(Aparencia.icone);original=atual;duplicar=copia;perfis=dados;novoGateway=novo;
 var p=atual??new Perfil{Tipo=padrao};
 perfilOriginal=p.Tipo;
 preservada=!copia&&!String.IsNullOrEmpty(p.Segredo);
 Text=(atual==null?"Nova sessão":copia?"Duplicar sessão":"Editar sessão")+"   •   Yumoba v7.1.2";
 BackColor=UI.Fundo;ForeColor=UI.Texto;Font=UI.Fonte();AutoScaleMode=AutoScaleMode.None;
 StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;MinimizeBox=false;MinimumSize=new Size(580,390);
 var wa=Screen.FromPoint(Cursor.Position).WorkingArea;
 ClientSize=new Size(Math.Min(824,wa.Width-42),Math.Min(590,wa.Height-68));
 rolagem=new Panel{Dock=DockStyle.Fill,AutoScroll=true,AutoScrollMinSize=new Size(799,522)};
 var rodape=new Panel{Dock=DockStyle.Bottom,Height=58,BackColor=UI.Area};
 Controls.Add(rolagem);Controls.Add(rodape);rolagem.BringToFront();
 var layout=UI.Por(rolagem,new Panel{BackColor=UI.Fundo},0,0,799,522);
 Action centralizar=()=>{layout.Left=Math.Max(0,(rolagem.ClientSize.Width-layout.Width)/2)+rolagem.AutoScrollPosition.X;};
 rolagem.Resize+=delegate{centralizar();};Shown+=delegate{centralizar();};
 var bar=UI.Por(layout,new Panel{BackColor=UI.Barra},0,0,799,73);
 for(int i=0;i<UI.tipos.Length;i++){
 string id=UI.tipos[i];var b=UI.Ferramenta(bar,id,8+112*i,4,108,64,delegate{Selecionar(id);});b.Name="Tipo"+id;protocolos.Add(b);}
 caption=UI.TextoEm(layout,"",16,79,760,22,true);caption.ForeColor=UI.Azul;
 UI.Por(layout,bloco,16,104,768,122);bloco.BackColor=UI.Area;
 nome=TextoComRotulo(bloco,"Nome da sessão","Nome",14,7,353,p.Nome+(copia?" (cópia)":""));
 UI.TextoEm(bloco,"Grupo",381,7,370,21);
 grupo=UI.Por(bloco,new ComboBox{Name="Grupo",AccessibleName="Grupo",DropDownStyle=ComboBoxStyle.DropDown,
  BackColor=UI.Campo,ForeColor=UI.Texto,FlatStyle=FlatStyle.Flat,Font=UI.Fonte(16),MaxLength=128},381,29,370,29);
 grupo.Items.AddRange(Grupos.Nomes(dados));
 grupo.Text=Grupos.Nome(p.Grupo,dados);
 grupo.KeyDown+=delegate(object sender,KeyEventArgs e){
  if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;ConfirmarGrupo();}
 };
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

 var desk=Pagina("Tela e dispositivos");
 ajustar=UI.Check(desk,"Ajustar a imagem à janela",16,11,344,!p.TamanhoFixo);
 reconectar=UI.Check(desk,"Reconectar automaticamente",376,11,359,p.Reconectar);
 UI.TextoEm(desk,"Resolução da área de trabalho",16,47,372,21,true);
 resolucao=UI.Por(desk,new ComboBox{Name="Resolucao",FlatStyle=FlatStyle.Flat,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=UI.Campo,ForeColor=UI.Texto,Font=UI.Fonte(14)},16,77,290,27);
 resolucao.Items.AddRange(new[]{"Tamanho inicial da aba","1024 × 768","1280 × 720","1366 × 768","1600 × 900","1920 × 1080","2560 × 1440"});
 resolucao.SelectedIndex=Math.Min(resolucao.Items.Count-1,Math.Max(0,p.Resolucao));
 copiar=UI.Check(desk,"Copiar e colar nos dois sentidos",16,126,348,p.CopiarRdp);
 imprimir=UI.Check(desk,"Redirecionar impressoras",376,126,344,p.ImprimirRdp);
 UI.TextoEm(desk,"Ativo por padrão. O servidor pode ler a área de transferência local. Desmarque para bloquear neste perfil. A política do servidor pode restringir o recurso.",16,171,723,40).ForeColor=UI.Fraco;

 var term=Pagina("Terminal");
 caixaX=UI.Check(term,"X11: iniciar VcXsrv autenticado e encaminhar gráficos SSH",16,176,730,p.X11);
 arquivosPermitidos=UI.Check(term,"Abrir navegador SFTP ao conectar por SSH",16,145,730,!p.DesativarArquivos);
 monitorPermitido=UI.Check(term,"Monitorar recursos do servidor Linux nesta sessão SSH",16,83,730,!p.DesativarMonitor);
 UI.TextoEm(term,"Consulta /proc e o disco a cada 3 segundos em um canal SSH separado.",16,109,730,30).ForeColor=UI.Fraco;
 ctrl=UI.Check(term,"Backspace envia Ctrl+H em vez de DEL",16,7,600,p.CtrlH);
 UI.TextoEm(term,"Use Ctrl+H se o sistema remoto não reconhecer a tecla Backspace. Delete apaga à direita em shells compatíveis.",16,35,733,40).ForeColor=UI.Fraco;
 UI.TextoEm(term,"Ctrl+Shift+C copia. Ctrl+V ou Ctrl+Shift+V cola. Sem seleção, Ctrl+C interrompe.",16,204,734,34,true);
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

 internal void ConfirmarGrupo(){
  grupo.DroppedDown=false;grupo.Text=Grupos.Nome(grupo.Text,perfis);
  grupo.SelectionStart=grupo.Text.Length;grupo.SelectionLength=0;
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
  if(grupo!=null&&grupo.ContainsFocus&&keyData==Keys.Enter){ConfirmarGrupo();return true;}
  return base.ProcessCmdKey(ref msg,keyData);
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
 foreach(Control campo in bloco.Controls){
  if((string)campo.Tag=="Host")campo.Width=rdp?218:351;
  if((string)campo.Tag=="Usuario"){campo.Left=rdp?246:380;campo.Width=rdp?390:256;}
 }
 Visivel(bloco,"Arquivo",ext);Visivel(bloco,"arquivo",ext);
 porta.Text=portas.ContainsKey(id)?portas[id]:rdp?"3389":"22";
 var auth=paginas["Autenticação"];foreach(var lab in auth.Controls.OfType<Label>())if((string)lab.Tag=="Senha")lab.Text=rdp?"Senha":"Senha ou frase secreta da chave";
 Visivel(auth,"Senha",rdp||ssh);lembrar.Visible=rdp||ssh;
 Visivel(auth,"Chave",!rdp);Visivel(auth,"chave",!rdp);
 foreach(Control c in auth.Controls)if((string)c.Tag=="Chave"||(string)c.Tag=="chave")c.Top=(ssh||rdp?115:14)+(c is Label?0:22);
 nota.Top=rdp?114:ssh?178:84;
 nota.Text=rdp?@"Para acessar o cofre, informe o IP em Servidor e cole a string completa em Usuário. Digite o código de autenticação somente quando o cofre solicitar.":ssh?"Para usar uma chave, escolha o arquivo acima. Nesse caso a senha é a frase secreta da chave.":"Este cliente usa o OpenSSH do Windows. Se precisar de senha, ele vai solicitá-la ao abrir a conexão.";
 var ep=paginas["Encaminhamento"];
 Visivel(ep,"Destino",id!="SOCKS5");Visivel(ep,"Saida",id!="SOCKS5");
 ep.Controls["Dica"].Text=id=="SOCKS5"?"Configure o aplicativo para usar o proxy SOCKS5 em 127.0.0.1 na porta escolhida.":id=="Remoto"?"A porta no servidor SSH encaminha para o destino visto por este computador.":"A porta neste computador encaminha para o destino visto pelo servidor SSH.";
 UI.Limpar(abas);botoes.Clear();
 var nomes=new List<string>();
 if(tun)nomes.Add("Encaminhamento");
 nomes.Add(ext?"Aplicativo externo":"Autenticação");
 if((ssh||rdp)&&novoGateway!=null)nomes.Add("Rede e gateway");
 if(ssh&&novoGateway!=null)nomes.Add("Túneis");
 if(ssh)nomes.Add("Terminal");if(rdp)nomes.Insert(1,"Tela e dispositivos");
 int xx=0;foreach(var s in nomes){var titulo=s;int w=s.Length>13?166:139;
 var b=UI.Btn(abas,s,xx,0,w,34,()=>Exibir(titulo));xx+=w+2;botoes.Add(b);}
 Exibir(nomes[0]);AtualizarSenha();if(aviso!=null)aviso.Text="";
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
 if(Tipo=="RDP"&&Regex.IsMatch(usuario.Text,@"\]\d+\s*$")){
 usuario.Focus();throw new Exception("Retire o código do campo Usuário. Digite-o somente na tela de autenticação do cofre.");
 }
 var p=new Perfil{Tipo=Tipo,Nome=nome.Text.Trim(),Grupo=Grupos.Nome(grupo.Text,perfis)};
 if(original!=null&&!duplicar){p.Id=original.Id;p.Saltos=original.Saltos.ToList();}
 if(Tipo=="Externo"){p.Arquivo=arquivo.Text.Trim();if(p.Nome=="")p.Nome=Path.GetFileNameWithoutExtension(p.Arquivo);}
 else{
 p.Host=host.Text.Trim();p.Porta=porta.Text.Trim();p.Usuario=usuario.Text.Trim();
 if(p.Nome=="")p.Nome=p.Host;
 if(Tipo!="RDP")p.Arquivo=chave.Text.Trim();
 if(Tipo=="RDP"||Tipo=="SSH")p.Via=Gateway();
 if(Tipo=="RDP"){p.Resolucao=resolucao.SelectedIndex;p.TamanhoFixo=!ajustar.Checked;p.Reconectar=reconectar.Checked;p.CopiarRdp=copiar.Checked;p.ImprimirRdp=imprimir.Checked;}
 if(Tipo=="SSH"){
 p.X11=Tipo=="SSH"&&caixaX.Checked;p.CtrlH=ctrl.Checked;p.DesativarMonitor=!monitorPermitido.Checked;p.DesativarArquivos=!arquivosPermitidos.Checked;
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
 else{Exibir("Autenticação");senha.Focus();throw new Exception("Digite a senha ou desmarque Salvar senha.");}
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
 if(conectar&&p.Tipo=="Externo"&&YumobaMessage.Show(this,"Abrir o arquivo selecionado?","Yumoba",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
 var exec=p.Copia();
 if(conectar&&(Tipo=="SSH"||Tipo=="RDP")&&!lembrar.Checked&&senha.TextLength>0){
 if(String.IsNullOrEmpty(exec.Usuario))exec.Usuario=Environment.UserName;
 exec.Guardar(senha.Text);exec.Temporaria=true;}
 if(Persistir!=null)Persistir(p);
 Resultado=p;Execucao=exec;Conectar=conectar;senha.Clear();DialogResult=DialogResult.OK;Close();
 }catch(Exception ex){aviso.Text=ex.Message;}finally{editando=false;}
 }
}
