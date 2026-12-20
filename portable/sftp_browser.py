"""SFTP v3 on a private OpenSSH control socket. No shell parsing."""
import os
import posixpath as remote
import stat
import struct
import subprocess
import tempfile
import threading
import queue
import time
import tkinter as tk
from pathlib import Path
from tkinter import ttk, filedialog, simpledialog, messagebox

class SharedSSH:
    def __init__(self, args):
        self.tmp = tempfile.TemporaryDirectory(prefix="ym-", dir="/tmp" if os.name=="posix" else None)
        self.sock = str(Path(self.tmp.name)/"s")
        self.ssh_args = [args[0], "-oControlMaster=yes", "-oControlPersist=no", "-S", self.sock, *args[1:]]
        self.slave = [args[0], "-S", self.sock, "-oControlMaster=no", "-oProxyCommand=false",
                      "-oBatchMode=yes", "-oClearAllForwardings=yes", "-T"]
        self.dest = args[-1]
        self.children = []

    def stop(self):
        for child in self.children:
            try:
                child.stop()
            except (OSError, tk.TclError, subprocess.TimeoutExpired):
                continue
        try:
            self.tmp.cleanup()
        except OSError:
            pass


def valid_name(name):
    return (isinstance(name, str) and name not in ("", ".", "..") and "/" not in name
            and "\\" not in name and len(name.encode("utf8")) <= 255
            and not any(ord(c)<32 or 127<=ord(c)<=159 or 0x202a<=ord(c)<=0x202e for c in name))


def u32(n):
    return struct.pack(">I", n)


def string(s):
    raw = s.encode("utf8") if isinstance(s,str) else s
    return u32(len(raw))+raw


class Packet:
    def __init__(self, data):
        self.data = memoryview(data)

    def take(self,n):
        if n > len(self.data):
            raise OSError("Resposta SFTP incompleta.")
        result = self.data[:n]
        self.data = self.data[n:]
        return result.tobytes()

    def integer(self,n=4):
        return int.from_bytes(self.take(n),"big")

    def string(self):
        return self.take(self.integer())

    def attr(self):
        flags = self.integer()
        size = self.integer(8) if flags & 1 else None
        if flags & 2:
            self.take(8)
        mode = self.integer() if flags & 4 else 0
        if flags & 8:
            self.take(8)
        if flags & 0x80000000:
            for _ in range(self.integer()):
                self.string()
                self.string()
        return mode, size


class Sftp:
    def __init__(self, pipe):
        self.pipe, self.index = pipe, 0
        self.write(b"\x01"+u32(3))
        answer = self.read()
        if answer.integer(1)!=2 or answer.integer()!=3:
            raise OSError("O servidor não oferece SFTP v3.")

    def write(self,data):
        self.pipe.stdin.write(u32(len(data))+data)
        self.pipe.stdin.flush()

    def read(self):
        head = self.pipe.stdout.read(4)
        if len(head)!=4:
            raise OSError("SFTP indisponível neste servidor.")
        n = int.from_bytes(head,"big")
        if not 5<=n<=1048576:
            raise OSError("Resposta SFTP inválida.")
        data = self.pipe.stdout.read(n)
        if len(data)!=n:
            raise OSError("Canal SFTP encerrado.")
        return Packet(data)

    def call(self, code, body, expected=101, eof=False):
        self.index += 1
        self.write(bytes([code])+u32(self.index)+body)
        reply = self.read()
        kind = reply.integer(1)
        if reply.integer()!=self.index:
            raise OSError("Sequência SFTP inválida.")
        if kind==101:
            status = reply.integer()
            if status==1 and eof:
                return None
            if status or expected!=101:
                raise OSError({2:"Caminho inexistente.",3:"Acesso negado.",4:"Operação recusada. Confira nome e permissões.",
                               8:"Operação não suportada."}.get(status,"Erro SFTP "+str(status)))
        if kind!=expected:
            raise OSError("Resposta inesperada.")
        return reply

    def canonical(self,path):
        p = self.call(16,string(path),104)
        if p.integer()!=1:
            raise OSError("Diretório inválido.")
        result = p.string().decode()
        if not result.startswith("/") or len(result)>4096 or any(ord(c)<32 for c in result):
            raise OSError("Caminho inválido.")
        return result

    def listing(self,path,cancel):
        path = self.canonical(path)
        h = string(self.call(11,string(path),102).string())
        rows = []
        try:
            while True:
                cancel()
                p = self.call(12,h,104,True)
                if p is None:
                    break
                count = p.integer()
                if not 1<=count<=10000:
                    raise OSError("Listagem inválida.")
                for _ in range(count):
                    raw = p.string()
                    p.string()
                    mode,size = p.attr()
                    try:
                        name = raw.decode()
                    except UnicodeError:
                        continue
                    if valid_name(name):
                        rows.append((name,mode,size))
                        if len(rows)>10000:
                            raise OSError("Limite de 10.000 itens. Abra uma subpasta.")
        finally:
            self.call(4,h)
        rows.sort(key=lambda x:(not stat.S_ISDIR(x[1]),x[0].casefold()))
        return path,rows

    def mkdir(self,path):
        self.call(14,string(path)+u32(4)+u32(0o750))

    def rename(self,path,target):
        self.call(18,string(path)+string(target))

    def transfer(self,upload,path,local,progress,cancel):
        local = Path(local)
        if local.is_symlink():
            raise OSError("Links locais não são permitidos.")
        partial = None
        if upload:
            if not local.is_file():
                raise OSError("Escolha um arquivo comum.")
            stream = local.open("rb")
            size = os.fstat(stream.fileno()).st_size
            tmp = remote.join(remote.dirname(path),".yumoba-"+os.urandom(12).hex()+".part")
        else:
            mode,size = self.call(7,string(path),105).attr()
            if not stat.S_ISREG(mode):
                raise OSError("Escolha um arquivo comum.")
            if local.exists():
                raise OSError("Escolha um nome local livre.")
            stream = tempfile.NamedTemporaryFile(dir=local.parent,prefix=".yumoba-",delete=False)
            partial = stream.name
        try:
            with stream:
                flags = u32(42)+u32(4)+u32(0o600) if upload else u32(1)+u32(0)
                h = string(self.call(3,string(tmp if upload else path)+flags,102).string())
                if upload:
                    partial = tmp
                try:
                    offset = 0
                    while True:
                        cancel()
                        pos = h + struct.pack(">Q",offset)
                        if upload:
                            data = stream.read(32768)
                            if not data:
                                break
                            self.call(6,pos+string(data))
                        else:
                            p = self.call(5,pos+u32(32768),103,True)
                            if p is None:
                                break
                            data = p.string()
                            if not 0<len(data)<=32768:
                                raise OSError("Bloco SFTP inválido.")
                            stream.write(data)
                        offset += len(data)
                        progress(offset,size)
                    if size is not None and offset!=size:
                        raise OSError("O tamanho mudou durante a transferência.")
                finally:
                    self.call(4,h)
            cancel()
            if upload:
                self.rename(tmp,path)
            else:
                os.link(partial,local)
                os.unlink(partial)
            partial = None
        finally:
            if partial:
                if upload:
                    try:
                        self.call(13,string(partial))
                    except OSError:
                        pass
                else:
                    Path(partial).unlink(missing_ok=True)


class Browser(tk.Frame):
    def __init__(self, parent, shared, host):
        super().__init__(parent,bg="#101e2d",width=286)
        self.shared, self.host = shared, host
        self.closed = self.busy = self.cancelled = False
        self.proc = self.client = None
        self.probing = False
        self.probe_started = None
        self.activity = time.monotonic()
        self.path = "."
        self.rows = {}
        self.messages = queue.Queue()
        self.pack_propagate(False)
        self.icons = self.make_icons()
        self.toggle = tk.Button(parent,text="SFTP",image=self.icons["collapse"],compound="top",bg="#23374c",fg="#61e2e7",activebackground="#31516a",activeforeground="white",bd=0,width=37,command=self.fold,takefocus=True)
        self.toggle.pack(side="left",fill="y")
        self.pack(side="left",fill="y")
        self.open = True
        tk.Label(self,text="SFTP   •   "+host,anchor="w",bg="#123745",fg="#73ebea",padx=8,pady=7).pack(fill="x")
        nav = tk.Frame(self,bg="#122334")
        nav.pack(fill="x",pady=4)
        self.addr = tk.StringVar(value=".")
        for name,label,action in [("parent","Subir",lambda:self.list(remote.dirname(self.path))),("refresh","Atualizar",self.list)]:
            tk.Button(nav,text=label,image=self.icons[name],compound="left",command=action,bd=0,bg="#25445a",fg="white",activebackground="#31516a",activeforeground="white").pack(side="left",padx=2)
        self.entry = tk.Entry(nav,textvariable=self.addr,bg="#233247",fg="white",insertbackground="white",bd=0)
        self.entry.pack(side="left",fill="x",expand=True,ipady=5)
        self.entry.bind("<Return>",lambda e:self.list(self.addr.get()))
        for actions in [[("upload","Enviar",self.send),("download","Baixar",self.get)],[("newfolder","Nova pasta",self.mkdir),("rename","Renomear",self.rename)]]:
            line = tk.Frame(self,bg="#101e2d")
            line.pack(fill="x")
            for col,(icon,title,action) in enumerate(actions):
                line.columnconfigure(col, weight=1, uniform="actions")
                tk.Button(line,text=title,image=self.icons[icon],compound="left",command=action,bg="#224056",fg="#dcf5fa",activebackground="#31516a",activeforeground="white",bd=0,pady=5).grid(row=0,column=col,sticky="ew",padx=2,pady=2)
        self.stopbtn = tk.Button(self,text="Cancelar",state="disabled",command=self.cancel)
        self.stopbtn.pack(side="bottom",fill="x")
        self.note = tk.StringVar(value="Aguardando SSH…")
        tk.Label(self,textvariable=self.note,bg="#123745",fg="#87f1dd",anchor="w",wraplength=266,padx=6,pady=4).pack(side="bottom",fill="x")
        self.bar = ttk.Progressbar(self,maximum=100)
        self.bar.pack(side="bottom",fill="x")
        self.tree = ttk.Treeview(self,columns=("size","mode"),selectmode="browse",height=4)
        for key,title,width in (("#0","Nome",133),("size","Tamanho",66),("mode","Modo",55)):
            self.tree.heading(key,text=title)
            self.tree.column(key,width=width,minwidth=38,stretch=key=="#0")
        scroll=ttk.Scrollbar(self,command=self.tree.yview)
        scroll.pack(side="right",fill="y")
        self.tree.configure(yscrollcommand=scroll.set)
        self.tree.pack(fill="both",expand=True)
        self.tree.tag_configure("folder",foreground="#6ee4ef")
        self.tree.tag_configure("link",foreground="#aeb9ff")
        self.tree.bind("<Double-1>",self.activate)
        self.tree.bind("<Return>",self.activate)
        self.tree.bind("<<TreeviewSelect>>",self.details)
        try:
            self.tk.call("package","require","tkdnd")
            self.tk.call("tkdnd::drop_target","register",self.tree._w,"DND_Files")
            self.tk.call("bind",self.tree._w,"<<Drop:DND_Files>>",self.register(self.drop)+" %D")
        except tk.TclError:
            pass
        self.started = False
        self.job = self.after(150,self.poll)

    @staticmethod
    def make_icons():
        """Original Yumoba icons with recognizable protocol and file categories."""
        names=("folder","file","text","code","script","image","archive","package","link","parent","refresh","upload","download","newfolder","rename","collapse","expand")
        colors={"folder":"#ffc64a","newfolder":"#ffc64a","file":"#aecddc","text":"#64beff",
                "code":"#55dca0","script":"#aae05e","image":"#da8fff","archive":"#ffa65b",
                "package":"#aa9dff","link":"#73baff","parent":"#72e3ec","refresh":"#72e3ec",
                "upload":"#72e3ec","download":"#72e3ec","rename":"#72e3ec",
                "collapse":"#72e3ec","expand":"#72e3ec"}
        images={}
        for name in names:
            pix=[[None]*16 for _ in range(16)]
            accent=colors[name]
            def dot(x,y,color=None):
                if 0<=x<16 and 0<=y<16:pix[y][x]=color or accent
            def line(x1,y1,x2,y2):
                dx,dy=abs(x2-x1),abs(y2-y1);sx=1 if x1<x2 else -1;sy=1 if y1<y2 else -1;err=dx-dy
                while True:
                    dot(x1,y1)
                    if x1==x2 and y1==y2:break
                    e=2*err
                    if e>-dy:err-=dy;x1+=sx
                    if e<dx:err+=dx;y1+=sy
            def rect(x1,y1,x2,y2):
                line(x1,y1,x2,y1);line(x1,y2,x2,y2);line(x1,y1,x1,y2);line(x2,y1,x2,y2)
            def fill(x1,y1,x2,y2,color):
                for yy in range(y1,y2+1):
                    for xx in range(x1,x2+1):dot(xx,yy,color)
            if name in ("folder","newfolder"):
                fill(2,7,13,12,"#4d6273")
                line(1,4,6,4);line(6,4,8,6);line(8,6,14,6);line(14,6,13,13);line(13,13,1,13);line(1,13,1,4)
                if name=="newfolder":line(7,9,11,9);line(9,7,9,11)
            elif name in ("file","text","code","script","image","archive","package"):
                fill(4,2,12,13,"#dbe7ef")
                line(4,1,10,1);line(10,1,13,4);line(13,4,13,14);line(13,14,3,14);line(3,14,3,2);line(3,2,4,1);line(10,1,10,4);line(10,4,13,4)
                if name in ("file","text"):
                    for y in (7,9,11):line(5,y,11,y)
                elif name=="code":
                    line(8,7,6,9);line(6,9,8,11);line(11,7,13,9);line(13,9,11,11)
                elif name=="script":
                    fill(5,6,11,11,"#26374a");line(6,8,8,9);line(8,9,6,10);line(9,10,11,10)
                elif name=="image":
                    dot(7,7);dot(8,7);line(5,12,8,9);line(8,9,10,11);line(10,11,12,8);line(12,8,13,12)
                elif name=="archive":
                    line(8,6,8,12);line(7,7,9,7);line(7,9,9,9);line(7,11,9,11)
                elif name=="package":
                    line(5,8,8,6);line(8,6,12,8);line(12,8,8,10);line(8,10,5,8);line(5,8,5,11);line(5,11,8,13);line(8,13,12,11);line(12,11,12,8);line(8,10,8,13)
            elif name=="link":
                rect(1,3,8,10);rect(7,6,14,13);line(5,8,10,8)
            elif name=="parent":
                line(8,14,8,3);line(4,7,8,3);line(8,3,12,7);line(3,13,13,13)
            elif name=="refresh":
                for x,y in ((5,2),(8,1),(11,2),(13,5),(13,9),(11,12),(8,13),(5,12),(3,9),(3,5)):dot(x,y)
                line(11,1,14,2);line(14,2,13,5)
            elif name=="upload":
                line(8,12,8,2);line(4,6,8,2);line(8,2,12,6);line(2,11,2,14);line(2,14,14,14);line(14,14,14,11)
            elif name=="download":
                line(8,2,8,12);line(4,8,8,12);line(8,12,12,8);line(2,11,2,14);line(2,14,14,14);line(14,14,14,11)
            elif name=="rename":
                line(2,12,3,9);line(3,9,11,1);line(11,1,14,4);line(14,4,6,12);line(6,12,2,12)
            elif name=="collapse":line(3,5,8,10);line(8,10,13,5)
            elif name=="expand":line(3,10,8,5);line(8,5,13,10)
            icon=tk.PhotoImage(width=16,height=16)
            for y,row in enumerate(pix):
                for x,color in enumerate(row):
                    if color:icon.put(color,(x,y))
            images[name]=icon
        return images

    @staticmethod
    def file_icon(name,mode):
        if stat.S_ISDIR(mode):return "folder"
        if stat.S_ISLNK(mode):return "link"
        ext=Path(name).suffix.casefold()
        if ext in {".txt",".md",".log",".csv",".json",".yaml",".yml",".ini",".conf",".cfg",".xml",".toml"}:return "text"
        if ext in {".py",".js",".ts",".cs",".java",".go",".rs",".c",".h",".cpp",".sql",".html",".css"}:return "code"
        if ext in {".sh",".bash",".zsh",".ps1",".bat"}:return "script"
        if ext in {".png",".jpg",".jpeg",".gif",".svg",".webp",".bmp",".ico"}:return "image"
        if ext in {".zip",".tar",".gz",".tgz",".bz2",".xz",".7z",".rar"}:return "archive"
        if ext in {".deb",".rpm",".apk",".jar",".whl"}:return "package"
        return "file"

    def drop(self,raw):
        paths = self.tk.splitlist(raw)
        if len(paths)==1:
            self.send(paths[0])
        else:
            self.note.set("Envie um arquivo de cada vez.")
        return "copy"

    def fold(self):
        if self.open:
            self.pack_forget()
        else:
            self.pack(side="left",fill="y",after=self.toggle)
        self.open = not self.open
        self.toggle.configure(image=self.icons["collapse"] if self.open else self.icons["expand"],
                              text="SFTP" if self.open else "SFTP fechado")

    def cancel(self):
        self.cancelled = True
        self.cancel_time = time.monotonic()
        self.note.set("Cancelando…")

    def stop(self):
        if self.closed:
            return
        self.closed = self.cancelled = True
        self.after_cancel(self.job)
        if self.proc:
            if self.proc.poll() is None:
                self.proc.terminate()
            if not self.busy:
                try:
                    self.proc.wait(timeout=1)
                except subprocess.TimeoutExpired:
                    self.proc.kill()
                    self.proc.wait()
                self.proc.stdin.close()
                self.proc.stdout.close()
        if self.winfo_exists():
            self.note.set("Sessão encerrada")
            self.stopbtn.configure(state="disabled")

    def check(self):
        self.activity = time.monotonic()
        if self.closed or self.cancelled:
            raise InterruptedError("Operação cancelada.")

    def progress(self,n,total):
        if time.monotonic()-self.last_progress>.12 or n==total:
            self.messages.put(("progress",(n,total)))
            self.last_progress = time.monotonic()

    def poll(self):
        if self.closed:
            return
        if self.busy and self.proc and self.proc.poll() is None:
            if (self.cancelled and time.monotonic()-self.cancel_time > 4) or time.monotonic()-self.activity>45:
                self.proc.terminate()
        if not self.started and not self.probing and os.path.exists(self.shared.sock):
            self.probing = True
            if self.probe_started is None:
                self.probe_started = time.monotonic()
            threading.Thread(target=self.check_master,daemon=True).start()
        while not self.messages.empty():
            kind,value = self.messages.get()
            if kind=="master_ready":
                self.probing = False
                if value:
                    self.started = True
                    self.list(".")
                elif time.monotonic()-self.probe_started >= 60:
                    self.started = True
                    self.note.set("Não foi possível confirmar a sessão SSH. Confira a autenticação e a chave do servidor.")
                continue
            if kind=="progress":
                n,total = value
                self.bar["value"]=min(100,n*100/total) if total else 0
                self.note.set(f"{n:,} / {total:,} bytes" if total else f"{n:,} bytes")
                continue
            self.busy = False
            self.stopbtn.configure(state="disabled")
            self.bar["value"]=0
            if kind=="error":
                self.note.set(value)
                self.addr.set(self.path)
                continue
            path,rows,msg = value
            if rows is not None:
                self.path = path
                self.addr.set(path)
                self.tree.delete(*self.tree.get_children())
                self.rows.clear()
                for name,mode,size in rows:
                    folder = stat.S_ISDIR(mode)
                    is_link=stat.S_ISLNK(mode)
                    icon=self.file_icon(name,mode)
                    key = self.tree.insert("","end",text=name,image=self.icons[icon],values=("" if folder or size is None else f"{size:,}",f"{mode&4095:04o}" if mode else "—"),tags=("folder",) if folder else ("link",) if is_link else ())
                    self.rows[key]=(name,mode,size)
            self.note.set(msg or f"{len(self.rows)} itens")
        self.job = self.after(120,self.poll)

    def check_master(self):
        ready=False
        try:
            result=subprocess.run([*self.shared.slave,"-O","check",self.shared.dest],
                                  stdin=subprocess.DEVNULL,stdout=subprocess.DEVNULL,
                                  stderr=subprocess.DEVNULL,timeout=3,check=False)
            ready=result.returncode==0
        except (OSError,subprocess.TimeoutExpired):
            pass
        if not self.closed:
            self.messages.put(("master_ready",ready))

    def run(self,op,path,other=None):
        if self.busy or self.closed:
            return
        if not os.path.exists(self.shared.sock):
            self.note.set("Aguardando conexão SSH.")
            return
        self.activity = time.monotonic()
        self.busy, self.cancelled = True,False
        self.last_progress = 0
        self.note.set("Conectando ao SFTP…" if self.client is None else "Processando…")
        self.stopbtn.configure(state="normal")
        current = self.path
        def work():
            try:
                if not self.client:
                    self.proc = subprocess.Popen([*self.shared.slave,"-s",self.shared.dest,"sftp"],
                        stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=subprocess.DEVNULL)
                    if self.closed:
                        self.proc.terminate()
                        raise InterruptedError()
                    self.client = Sftp(self.proc)
                c = self.client
                self.check()
                if op=="mkdir":
                    c.mkdir(path)
                elif op=="rename":
                    c.rename(path,other)
                elif op in ("put","get"):
                    c.transfer(op=="put",path,other,self.progress,self.check)
                if op=="get":
                    self.messages.put(("ok",(current,None,"Download concluído.")))
                    return
                folder,rows=c.listing(path if op=="list" else current,self.check)
                self.messages.put(("ok",(folder,rows,"" if op=="list" else "Operação concluída.")))
            except Exception as exc:
                if self.proc:
                    if self.proc.poll() is None:
                        self.proc.terminate()
                    self.proc.wait()
                    self.proc.stdin.close()
                    self.proc.stdout.close()
                self.proc = self.client = None
                self.messages.put(("error","Cancelado." if self.cancelled else str(exc)[:150]+"  Use ↻ para tentar de novo."))
        threading.Thread(target=work,daemon=True).start()

    def list(self,path=None):
        path = path or self.path
        if len(path)<=4096 and not any(ord(c)<32 for c in path):
            self.run("list",remote.join(self.path,path) if path!=self.path else path)

    def activate_tab(self):
        if not self.closed and self.started and not self.busy:
            self.list(self.path)

    def selected(self):
        return self.rows.get(self.tree.focus())

    def details(self,event):
        row=self.selected()
        if row and not self.busy:
            self.note.set(stat.filemode(row[1])+"  "+row[0][:64])

    def activate(self,event):
        row=self.selected()
        if row and stat.S_ISDIR(row[1]):
            self.list(remote.join(self.path,row[0]))
        else:
            self.get()

    def name(self,initial=""):
        name=simpledialog.askstring("SFTP • "+self.host,"Nome no servidor",initialvalue=initial,parent=self)
        if name is None:
            return
        if not valid_name(name) or any(row[0]==name for row in self.rows.values()):
            messagebox.showwarning("SFTP","Escolha um nome válido e livre.",parent=self)
            return
        return remote.join(self.path,name)

    def mkdir(self):
        if not self.busy and self.path.startswith("/") and not self.closed:
            path=self.name()
            if path:
                self.run("mkdir",path)

    def rename(self):
        row=self.selected()
        if row and not self.busy and not self.closed:
            dest=self.name(row[0])
            if dest:
                self.run("rename",remote.join(self.path,row[0]),dest)

    def send(self,local=None):
        if self.closed or self.busy or not self.path.startswith("/"):
            return
        local=local or filedialog.askopenfilename(parent=self)
        if local:
            target=self.name(Path(local).name)
            if target:
                self.run("put",target,local)

    def get(self):
        row=self.selected()
        if self.busy or self.closed:
            return
        if not row or not stat.S_ISREG(row[1]):
            self.note.set("Selecione um arquivo comum.")
            return
        local=filedialog.asksaveasfilename(parent=self,initialfile=row[0])
        if local:
            self.run("get",remote.join(self.path,row[0]),local)
