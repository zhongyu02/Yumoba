import diagnostics
import subprocess
import ctypes
import ctypes.util
import os
import sys
from pathlib import Path
import tkinter as tk
from tkinter import ttk
import yumoba_ui as ui

from cryptography.exceptions import InvalidTag
from core import jump_profile, jump_args, event, monitor_allowed, VERSION, TYPES, Vault, command, location, resolve
from terminal import Terminal
from monitor import Monitor
from sftp_browser import Browser, SharedSSH

BG, PANEL, TEXT, GREEN = "#151e2b", "#233247", "#e0edf5", "#66e5c2"
FIELDS = dict(name="Nome", host="Servidor", port="Porta", user="Usuário", key="Chave SSH (caminho)",
              listen="Porta de escuta", target="Destino do túnel", to="Porta de destino")


def asset_dir(base):
    for candidate in (base/"Assets", base.parent/"Assets"):
        if candidate.is_dir():
            return candidate
    return base/"Assets"


SPACING=31
SELECTED="#13665e"
FAMILIES=("Open Sans","Arial","Helvetica","DejaVu Sans","Liberation Sans")
ACCENTS=("#13665e","#224e80","#603e81","#75451f","#7b304a")
HEIGHTS=(31,26,36,42)


def apply_look(root,values):
    global SPACING,SELECTED
    family,size,height,color=values
    ui.FAMILY=FAMILIES[family]
    ui.DELTA=size-1
    SPACING=HEIGHTS[height]
    SELECTED=ACCENTS[color]
    theme(root)
    import tkinter.font as tkfont
    for name in ("TkDefaultFont","TkTextFont","TkMenuFont","TkHeadingFont"):
        tkfont.nametofont(name,root=root).configure(family=ui.FAMILY,size=10+ui.DELTA)


def load_look(path):
    try:
        if path.stat().st_size<=100:
            values=list(map(int,path.read_text(encoding="ascii").split()))
            if len(values)==4 and all(0<=v<n for v,n in zip(values,(len(FAMILIES),4,len(HEIGHTS),len(ACCENTS)))):
                return values
    except (ValueError,OSError):
        pass
    return [0,1,0,0]


def theme(root):
    root.configure(bg=BG)
    style = ttk.Style(root)
    if style.theme_use()!="clam":
        style.theme_use("clam")
    style.configure(".", background=BG, foreground=TEXT, bordercolor=PANEL, fieldbackground=PANEL,
                    lightcolor=PANEL, darkcolor=PANEL, insertcolor=TEXT, padding=6,font=ui.font(10))
    style.configure("TButton", background=PANEL, padding=9,font=ui.font(10, "bold"))
    style.configure("TNotebook.Tab", background=PANEL,font=ui.font(10, "bold"))
    style.map("TButton", background=[("active", "#13665e")])
    style.map("TNotebook.Tab", background=[("selected", SELECTED)])
    style.map("TCombobox", fieldbackground=[("readonly", PANEL)], foreground=[("readonly", TEXT)])
    style.configure("Treeview", rowheight=SPACING, background=PANEL, fieldbackground=PANEL,font=ui.font(10))
    style.map("Treeview", background=[("selected", SELECTED)])


def register_fonts():
    base=asset_dir(Path(__file__).resolve().parent)
    files=[base/"OpenSans-Regular.ttf",base/"OpenSans-Bold.ttf",base/"JetBrainsMono.ttf"]
    if os.name=="nt":
        gdi=ctypes.WinDLL("gdi32",use_last_error=True)
        for path in files:
            if path.exists():gdi.AddFontResourceExW(str(path),0x10,None)
    elif sys.platform=="darwin":
        core=ctypes.CDLL("/System/Library/Frameworks/CoreText.framework/CoreText")
        cf=ctypes.CDLL("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")
        create=cf.CFURLCreateFromFileSystemRepresentation;create.restype=ctypes.c_void_p
        create.argtypes=[ctypes.c_void_p,ctypes.c_char_p,ctypes.c_long,ctypes.c_bool]
        register=core.CTFontManagerRegisterFontsForURL;register.restype=ctypes.c_bool
        register.argtypes=[ctypes.c_void_p,ctypes.c_int,ctypes.POINTER(ctypes.c_void_p)]
        release=cf.CFRelease;release.argtypes=[ctypes.c_void_p]
        for path in files:
            if path.exists():
                raw=str(path).encode();url=create(None,raw,len(raw),False)
                if url:
                    try:register(url,1,None)
                    finally:release(url)
    else:
        name=ctypes.util.find_library("fontconfig")
        if name:
            fc=ctypes.CDLL(name);fc.FcConfigGetCurrent.restype=ctypes.c_void_p
            fc.FcConfigAppFontAddFile.argtypes=[ctypes.c_void_p,ctypes.c_char_p]
            fc.FcConfigBuildFonts.argtypes=[ctypes.c_void_p]
            config=fc.FcConfigGetCurrent()
            for path in files:
                if path.exists():fc.FcConfigAppFontAddFile(config,os.fsencode(path))
            fc.FcConfigBuildFonts(config)


def group_name(value):
    name = (value or "").strip()
    return "Windows" if name.casefold() == "windows" else name


def tr(pt, en):
    lang = os.environ.get("YUMOBA_LANG") or os.environ.get("LC_ALL") or os.environ.get("LANG", "pt")
    return en if lang.lower().startswith("en") else pt


class App:
    def __init__(self, root, vault):
        self.root, self.vault = root, vault
        self.look_path=location().parent/"interface.ini"
        self.look=load_look(self.look_path)
        apply_look(root,self.look)
        root.title("Yumoba " + VERSION)
        root.geometry("1060x680")
        root.minsize(780, 460)
        root.overrideredirect(True)
        self.assets=asset_dir(Path(__file__).resolve().parent)
        self.logo=tk.PhotoImage(file=str(self.assets/"Yumoba-logo.png"))
        root.iconphoto(True,self.logo)
        self.chrome=tk.Frame(root,bg="#090d12",height=38,highlightthickness=0)
        self.chrome.pack(fill="x")
        tk.Label(self.chrome,image=self.logo,bg="#090d12").pack(side="left",padx=(10,7),pady=4)
        tk.Label(self.chrome,text="YUMOBA",bg="#090d12",fg="#eaf4fc",
                 font=ui.font(12, "bold")).pack(side="left")
        tk.Label(self.chrome,text="  SECURE CONSOLE  ·  "+VERSION,bg="#090d12",fg="#7990a2",
                 font=ui.font(9, "bold")).pack(side="left",padx=5)
        controls=tk.Frame(self.chrome,bg="#090d12")
        controls.pack(side="right",fill="y")
        self._normal_geometry="1060x680+80+60"
        self._maximized=False
        for icon,command,hover in [("square",self.maximize,"#233247"),("x-lg",self.quit,"#b2313b")]:
            image=self.load_icon(icon)
            button=tk.Button(controls,image=image,command=command,bg="#090d12",fg="#e7f0f7",
                             activebackground=hover,activeforeground="white",bd=0,relief="flat",
                             highlightthickness=0,padx=12,cursor="hand2")
            button.image=image
            if icon=="square":self.max_button=button
            button.pack(side="left",fill="y")
        for target in (self.chrome, *self.chrome.winfo_children()):
            target.bind("<ButtonPress-1>",self.begin_drag)
            target.bind("<B1-Motion>",self.drag_window)
        self.top = ttk.Frame(root)
        self.top.pack(fill="x")
        actions=[(tr("+ Nova", "+ New"),"plus-circle",lambda: self.edit(None)), (tr("Editar", "Edit"),"pencil",lambda: self.edit(self.index())),
                 (tr("Grupos", "Groups"),"folder-fill",self.groups), (tr("Excluir", "Delete"),"trash3",self.delete),
                 (tr("Conectar", "Connect"),"box-arrow-in-right",self.connect), (tr("Fechar aba", "Close tab"),"x-lg",self.close_tab),
                 (tr("Tela cheia", "Full screen"),"arrows-fullscreen",self.toggle)]
        self.toolbar_images=[]
        for label,icon,fn in actions:
            image=self.load_icon(icon)
            self.toolbar_images.append(image)
            ttk.Button(self.top,text=label,image=image,compound="left",command=fn).pack(side="left",padx=2)
        self.side = ttk.Frame(root)
        self.side.pack(side="left", fill="y")
        self.query = tk.StringVar()
        ttk.Label(self.side, text=tr("BUSCAR SESSÕES", "SEARCH SESSIONS"), foreground=GREEN).pack(anchor="w")
        ttk.Entry(self.side, textvariable=self.query).pack(fill="x", pady=4)
        self.query.trace_add("write", lambda *_: self.refresh())
        self.tree = ttk.Treeview(self.side, show="tree", selectmode="browse")
        self.tree.column("#0", width=230)
        self.session_icons = self.make_session_icons()
        ttk.Button(self.side, text="Copiar e colar • RDP", command=self.clipboard_rdp).pack(side="bottom", fill="x")
        ttk.Button(self.side, text=tr("Central de logs","Log viewer"),command=lambda:diagnostics.viewer(root)).pack(side="bottom",fill="x")
        ttk.Button(self.side,text=tr("Personalizar…","Customize…"),command=self.customize).pack(side="bottom",fill="x")
        self.tree.pack(fill="both", expand=True)
        self.tree.bind("<Double-1>", lambda e: self.connect())
        self.tree.bind("<Return>", lambda e: self.connect())
        self.tree.bind("<ButtonPress-1>",self.group_drag_start,add="+")
        self.tree.bind("<B1-Motion>",self.group_drag_move,add="+")
        self.tree.bind("<ButtonRelease-1>",self.group_drag_end,add="+")
        self.book = ttk.Notebook(root)
        self.book.pack(fill="both", expand=True)
        self.book.bind("<<NotebookTabChanged>>", self.activate_tab)
        self.home = ttk.Frame(self.book)
        self.book.add(self.home, text=tr("Início", "Home"))
        ttk.Label(self.home, text=tr("Suas conexões", "Your connections"), font=ui.font(22, "bold"),
                  foreground=GREEN).pack(pady=(95, 15))
        ttk.Label(self.home, text=tr("Abra uma sessão com dois cliques ou crie uma nova.\n\n"
                  "SSH, SFTP e túneis em abas   •   RDP em janela própria", "Double-click a session or create one.\n\nSSH, SFTP and tunnels in tabs   •   RDP in a separate window"), justify="center").pack()
        ttk.Button(self.home, text=tr("+  Nova sessão", "+  New session"), command=lambda: self.edit(None)).pack(pady=24)
        self.full = False
        root.bind("<F11>", self.toggle)
        root.protocol("WM_DELETE_WINDOW", self.quit)
        self.refresh()

    def load_icon(self,name):
        return tk.PhotoImage(file=str(self.assets/("Icon-"+name+".png"))).subsample(5,5)

    def begin_drag(self,event):
        self._drag_x=event.x_root-self.root.winfo_x()
        self._drag_y=event.y_root-self.root.winfo_y()

    def drag_window(self,event):
        if not self._maximized and not self.full:
            self.root.geometry(f"+{event.x_root-self._drag_x}+{event.y_root-self._drag_y}")

    def maximize(self):
        if self._maximized:
            self.root.geometry(self._normal_geometry)
            self._maximized=False
            name="square"
        else:
            self._normal_geometry=self.root.geometry()
            w=self.root.winfo_screenwidth()
            h=max(400,self.root.winfo_screenheight()-42)
            self.root.geometry(f"{w}x{h}+0+0")
            self._maximized=True
            name="fullscreen-exit"
        image=self.load_icon(name)
        self.max_button.configure(image=image)
        self.max_button.image=image

    @staticmethod
    def make_session_icons():
        assets={"SSH":"linux-tux","SFTP":"folder-fill","RDP":"windows","Local":"house-door-fill",
                "Remoto":"globe2","SOCKS5":"diagram-3"}
        base=asset_dir(Path(__file__).resolve().parent)
        icons={}
        for kind,asset in assets.items():
            img=tk.PhotoImage(file=str(base/("Icon-"+asset+".png"))).subsample(5,5)
            icons[kind]=img
            opened=img.copy()
            opened.put("#101823",to=(10,10,16,16))
            opened.put("#44e18c",to=(11,11,15,15))
            icons[kind+"Aberta"]=opened
        return icons

    def activate_tab(self, event=None):
        selected = self.book.select()
        if not selected:
            return
        tab = self.root.nametowidget(selected)
        for child in tab.winfo_children():
            if not child.winfo_manager():
                continue
            activate = getattr(child, "activate_tab", None)
            if activate:
                activate()
        self.update_session_icons()

    @staticmethod
    def session_key(item):
        return tuple(item.get(k,"") for k in ("type","name","host","port","user"))

    def update_session_icons(self):
        opened=set()
        for tab_id in self.book.tabs():
            key=getattr(self.root.nametowidget(tab_id),"session_key",None)
            if key:opened.add(key)
        for i,item in enumerate(self.vault.items):
            iid=str(i)
            if self.tree.exists(iid):
                suffix="Aberta" if self.session_key(item) in opened else ""
                self.tree.item(iid,image=self.session_icons[item["type"]+suffix])

    def index(self):
        ids = self.tree.selection()
        return int(ids[0]) if ids and ids[0].isdigit() else None

    def group_drag_start(self,event):
        row=self.tree.identify_row(event.y)
        self._group_drag_source=row if row.isdigit() else None
        self._group_drag_start=(event.x,event.y)
        self._group_drag_moved=False

    def group_drag_move(self,event):
        if not getattr(self,"_group_drag_source",None):
            return
        sx,sy=self._group_drag_start
        if abs(event.x-sx)+abs(event.y-sy)<7:
            return
        self._group_drag_moved=True
        target=self.tree.identify_row(event.y)
        if target:
            self.tree.selection_set(target)

    def group_drag_end(self,event):
        source=getattr(self,"_group_drag_source",None)
        moved=getattr(self,"_group_drag_moved",False)
        self._group_drag_source=None
        if not source or not moved:
            return
        target=self.tree.identify_row(event.y)
        if not target or target==source:
            return
        target_item=self.vault.items[int(target)] if target.isdigit() else None
        destination=group_name(target_item.get("group")) if target_item else target.removeprefix("group:")
        items=[dict(item) for item in self.vault.items]
        items[int(source)]["group"]=destination
        try:
            self.vault.save(items)
            self.refresh()
        except (OSError,ValueError) as exc:
            ui.showerror("Mover sessão",str(exc))

    def customize(self):
        win=tk.Toplevel(self.root,bg=BG)
        win.title(tr("Personalizar","Customize"))
        win.transient(self.root)
        fields=[]
        groups=[(tr("Fonte da interface","Interface font"),FAMILIES),
                (tr("Tamanho","Size"),("9 pt","10 pt","11 pt","12 pt")),
                (tr("Espaço entre sessões","Session spacing"),HEIGHTS),
                (tr("Destaque","Accent"),("Menta","Celeste","Lilás","Cobre","Rubi"))]
        for i,(label,values) in enumerate(groups):
            ttk.Label(win,text=label).grid(row=i,column=0,sticky="w",padx=12,pady=5)
            field=ttk.Combobox(win,values=values,state="readonly")
            field.current(self.look[i])
            field.grid(row=i,column=1,padx=12,pady=5)
            fields.append(field)
        def save():
            values=[field.current() for field in fields]
            try:
                self.look_path.parent.mkdir(exist_ok=True,parents=True)
                self.look_path.write_text(" ".join(map(str,values)),encoding="ascii")
            except OSError as exc:
                ui.showerror("Yumoba",str(exc),parent=win)
                return
            self.look=values
            apply_look(self.root,values)
            for ctrl in self.chrome.winfo_children():
                if isinstance(ctrl,tk.Label) and ctrl.cget("text"):
                    ctrl.configure(font=ui.font(12 if ctrl.cget("text")=="YUMOBA" else 9,"bold"))
            self.home.winfo_children()[0].configure(font=ui.font(22,"bold"))
            win.destroy()
        def reset():
            for field,index in zip(fields,[0,1,0,0]):
                field.current(index)
        ttk.Button(win,text=tr("Restaurar padrão","Reset"),command=reset).grid(row=4,column=0,pady=10)
        ttk.Button(win,text=tr("Aplicar","Apply"),command=save).grid(row=4,column=1,pady=10)
        win.grab_set()

    def clipboard_rdp(self):
        count = sum(p["type"] == "RDP" for p in self.vault.items)
        if not count:
            ui.showinfo("Área de transferência", "Nenhum perfil RDP salvo.")
            return
        result = ui.askyesnocancel("Área de transferência RDP",
            f"Ativar a cópia de texto nos dois sentidos para {count} perfil(is) RDP? Use apenas em servidores confiáveis. "
            "Escolha Não para desativar em todos. A alteração vale após reconectar.", default="cancel")
        if result is not None:
            try:
                self.vault.save([dict(p, clipboard=result, clipboard_disabled=not result) if p["type"]=="RDP" else p for p in self.vault.items])
                self.refresh()
            except (OSError, ValueError) as exc:
                ui.showerror("Perfis", str(exc))

    def groups(self):
        win = tk.Toplevel(self.root)
        win.title("Grupos de sessões")
        win.transient(self.root)
        options = sorted({group_name(p.get("group")) for p in self.vault.items} - {""}, key=str.casefold)
        choice = ttk.Combobox(win, values=["+ Novo grupo", *options], state="readonly")
        choice.pack(fill="x", padx=12, pady=8)
        name = ttk.Entry(win)
        name.pack(fill="x", padx=12)
        ttk.Label(win, text="Selecione as sessões do grupo. Desmarcar preserva a sessão.").pack(padx=12, pady=6)
        rows = tk.Listbox(win, selectmode="multiple", exportselection=False)
        rows.pack(fill="both", expand=True, padx=12)
        for p in self.vault.items:
            rows.insert("end", p["name"]+"   ·   "+(group_name(p.get("group")) or "Sem grupo"))
        def select(event=None):
            name.delete(0, "end")
            rows.selection_clear(0,"end")
            if choice.current()>0:
                name.insert(0, choice.get())
                for i,p in enumerate(self.vault.items):
                    if group_name(p.get("group")) == choice.get():
                        rows.selection_set(i)
        def save(remove=False):
            source = choice.get() if choice.current()>0 else ""
            dest = "" if remove else group_name(name.get())
            selected = set() if remove else set(rows.curselection())
            if remove:
                if not source or not ui.askyesno("Grupos", "Remover o grupo e manter as sessões?",parent=win):
                    return
            elif not dest or not selected or any(x!=source and x.casefold()==dest.casefold() for x in options):
                ui.showerror("Grupos","Use um nome único e selecione ao menos uma sessão.",parent=win)
                return
            items=[dict(item) for item in self.vault.items]
            for i,item in enumerate(items):
                if i in selected:
                    item["group"]=dest
                elif source and group_name(item.get("group"))==source:
                    item["group"]=""
            try:
                self.vault.save(items)
            except (OSError,ValueError) as exc:
                ui.showerror("Grupos",str(exc),parent=win)
                return
            self.refresh()
            win.destroy()
        choice.bind("<<ComboboxSelected>>",select)
        choice.current(0)
        ttk.Button(win,text="Salvar grupo",command=save).pack(side="left",padx=12,pady=10)
        ttk.Button(win,text="Remover grupo",command=lambda:save(True)).pack(side="right",padx=12,pady=10)
        win.grab_set()

    def refresh(self):
        self.tree.delete(*self.tree.get_children())
        groups={}
        for i,item in enumerate(self.vault.items):
            group=group_name(item.get("group"))
            label=item["type"]+"   ·   "+item["name"]
            if self.query.get().casefold() not in (label+" "+item["host"]+" "+group).casefold():
                continue
            if group and group not in groups:
                gid="group:"+group
                groups[group]=gid
                self.tree.insert("","end",iid=gid,text=group,open=True,values=("group",))
            opened=any(getattr(self.root.nametowidget(tab_id),"session_key",None)==self.session_key(item) for tab_id in self.book.tabs())
            suffix="Aberta" if opened else ""
            parent=groups.get(group,"") if group else ""
            self.tree.insert(parent,"end",iid=str(i),text=label,image=self.session_icons[item["type"]+suffix])
    def delete(self):
        i = self.index()
        if i is not None and ui.askyesno("Excluir", "Remover o perfil selecionado?"):
            try:
                self.vault.save(self.vault.items[:i]+self.vault.items[i+1:])
                self.refresh()
            except (OSError, ValueError) as exc:
                ui.showerror("Perfis", str(exc))

    def edit(self, i):
        win = tk.Toplevel(self.root, bg=BG)
        win.title("Nova sessão" if i is None else "Editar sessão")
        win.transient(self.root)
        win.grab_set()
        data = self.vault.items[i] if i is not None else {"type": "SSH", "port": "22"}
        kind = tk.StringVar(value=data["type"])
        values = {key: tk.StringVar(value=data.get(key, "")) for key in FIELDS}
        ttk.Label(win, text="Protocolo").grid(row=0, column=0)
        menu = ttk.Combobox(win, values=TYPES, textvariable=kind, state="readonly")
        menu.grid(row=0, column=1, sticky="ew", padx=10, pady=10)
        entries = {}
        for j, (k, label) in enumerate(FIELDS.items(), 1):
            ttk.Label(win, text=label).grid(row=j, column=0, sticky="w")
            entries[k] = ttk.Entry(win, textvariable=values[k], width=36)
            entries[k].grid(row=j, column=1, padx=10, pady=3)
        ttk.Label(win,text="Grupo").grid(row=13,column=0,sticky="w")
        group = ttk.Combobox(win,values=sorted({group_name(p.get("group")) for p in self.vault.items}-{""}))
        group.set(group_name(data.get("group")))
        group.grid(row=13,column=1,sticky="ew",padx=10,pady=3)
        full = tk.BooleanVar(value=data.get("full", False))
        check = ttk.Checkbutton(win, text="RDP em tela cheia", variable=full)
        check.grid(row=9, column=1)

        clip = tk.BooleanVar(value=not data.get("clipboard_disabled", False))
        sharing = ttk.Checkbutton(win, text="RDP • Copiar e colar nos dois sentidos", variable=clip)
        sharing.grid(row=10, column=1)
        files_enabled = tk.BooleanVar(value=data.get("browser", True))
        file_check = ttk.Checkbutton(win, text="Abrir navegador SFTP ao conectar", variable=files_enabled)
        file_check.grid(row=12, column=1)
        monitor_enabled = tk.BooleanVar(value=data.get("monitor", True))
        monitor_check = ttk.Checkbutton(win, text="Monitorar Linux por SSH a cada 3 s", variable=monitor_enabled)
        monitor_check.grid(row=11, column=1)
        def update(event=None):
            protocol = kind.get()
            if event and values["port"].get() in ("22", "3389"):
                values["port"].set("3389" if protocol == "RDP" else "22")
            for key in entries:
                enabled = key in ("name", "host", "port", "user") or (
                    key == "key" and protocol != "RDP") or (
                    key == "listen" and protocol == "SOCKS5") or protocol in ("SSH", "Local", "Remoto")
                entries[key].configure(state="normal" if enabled else "disabled")
            file_check.configure(state="normal" if protocol == "SSH" else "disabled")
            monitor_check.configure(state="normal" if protocol == "SSH" else "disabled")
            sharing.configure(state="normal" if protocol == "RDP" else "disabled")
            check.configure(state="normal" if protocol == "RDP" else "disabled")

        def save():
            p = {k: v.get().strip() for k, v in values.items() if not entries[k].instate(["disabled"])}
            if kind.get() == "SSH":
                p["monitor"] = monitor_enabled.get()
                p["browser"] = files_enabled.get()
            p.update(group=group_name(group.get()), type=kind.get(), clipboard=clip.get() and kind.get()=="RDP", clipboard_disabled=not clip.get() and kind.get()=="RDP", full=full.get() and kind.get() == "RDP")
            try:
                command(p)
                items = self.vault.items.copy()
                if i is None:
                    items.append(p)
                else:
                    items[i] = p
                self.vault.save(items)
            except (OSError, ValueError) as exc:
                ui.showerror("Perfil", str(exc), parent=win)
                return
            win.destroy()
            self.query.set("")
            self.tree.selection_set(str(len(items)-1 if i is None else i))

        menu.bind("<<ComboboxSelected>>", update)
        update()
        ttk.Button(win, text="Salvar", command=save).grid(row=14, column=1, pady=10)
        entries["name"].focus_set()

    def layer(self, tab, item, args):
        frame = tk.Frame(tab, bg=BG)
        shared = None
        try:
            if item["type"] == "SSH" and (monitor_allowed(item) or item.get("browser", True)):
                host = item["host"] + (":"+item["port"] if item["port"] != "22" else "")
                shared = SharedSSH(args)
                if monitor_allowed(item):
                    shared.children.append(Monitor(frame, host, shared))
                if item.get("browser", True):
                    shared.children.append(Browser(frame, shared, host))
            terminal = Terminal(frame, shared.ssh_args if shared else args)
            terminal.shared = shared
            terminal.pack(fill="both", expand=True)
        except Exception:
            if shared:
                shared.stop()
            frame.destroy()
            raise

        def activate():
            terminal.activate_tab()
            for child in (shared.children if shared else []):
                if hasattr(child, "activate_tab"):
                    child.activate_tab()
            terminal.focus_set()

        def back():
            if not tab.winfo_exists() or tab.levels[-1][0] != frame:
                return
            while len(tab.levels) > 1 and tab.levels[-1][1].fd is None:
                tab.levels.pop()[0].destroy()
            parent, term, previous = tab.levels[-1]
            parent.pack(fill="both", expand=True)
            self.book.tab(tab, text=previous["name"])
            parent.activate_tab()

        def jump(line="ssh "):
            if terminal.fd is None:
                return True
            text = line if line != "ssh " else ui.askstring("SSH via "+item["host"], "Conectar nesta aba pelo gateway. Use ssh [-X] [-p porta] usuario@destino.", initialvalue=line, parent=tab)
            if not text:
                return True
            try:
                dest = jump_profile(text, item)
                if dest["x11"] and not ui.askyesno("X11", "Permitir aplicativos gráficos de "+dest["host"]+" no display local?", parent=tab):
                    return True
                self.layer(tab, dest, resolve(jump_args(dest)))
                if line != "ssh ":
                    terminal.write_bytes(b"\x03")
            except (ValueError, OSError, ImportError) as exc:
                ui.showerror("SSH", str(exc), parent=tab)
            return True

        def finish_action(key):
            if not tab.winfo_exists() or not tab.levels or tab.levels[-1][0] != frame or terminal.fd is not None:
                return
            if key == "q":
                if len(tab.levels)>1:
                    back()
                else:
                    tab.destroy()
                    self.update_session_icons()
                return
            if key != "r":
                return
            event("ssh_retry",host=item["host"])
            previous = tab.levels.pop()
            try:
                replacement = self.layer(tab, item, list(args))
            except (ValueError, OSError, ImportError, tk.TclError) as exc:
                tab.levels.append(previous)
                ui.showerror("SSH", str(exc), parent=tab)
                terminal.focus_set()
                return
            frame.destroy()
            replacement.focus_set()

        if item["type"] == "SSH":
            terminal.finish_action = finish_action
            terminal.log_host = item["host"]
            event("ssh_open",host=item["host"])
            terminal.jump = jump
            terminal.bind("<Control-Shift-J>", lambda e: "break" if jump() else None)
            terminal.menu.add_command(label="SSH via este servidor", command=jump)
        if tab.levels:
            tab.levels[-1][0].pack_forget()
            terminal.back = back
        tab.levels.append((frame, terminal, item))
        frame.activate_tab = activate
        frame.pack(fill="both", expand=True)
        if len(tab.levels)>1:
            self.book.tab(tab, text=item["name"])
            terminal.focus_set()
        return terminal

    def connect(self):
        i = self.index()
        if i is None:
            return
        item = self.vault.items[i]
        try:
            args = resolve(command(item, item.get("full", False)))
            if item["type"] == "RDP":
                pwd = ui.askstring("RDP", "Senha da sessão", show="*", parent=self.root)
                if pwd is None:
                    return
                if "\n" in pwd or "\r" in pwd:
                    raise ValueError("Senha com quebra de linha.")
                proc = subprocess.Popen(args, stdin=subprocess.PIPE)
                try:
                    proc.stdin.write((pwd+"\n").encode())
                    proc.stdin.close()
                except BrokenPipeError:
                    pass
                event("rdp_open",host=item["host"])
                self.watch(proc,item["host"])
                return
            tab = tk.Frame(self.book, bg=BG)
            tab.session_key = self.session_key(item)
            tab.levels = []
            try:
                terminal = self.layer(tab, item, args)
            except Exception:
                tab.destroy()
                raise
            self.book.add(tab, text=item["name"])
            self.book.select(tab)
            terminal.focus_set()
        except (OSError, ValueError, ImportError) as exc:
            ui.showerror("Conexão", str(exc))

    def watch(self, proc, host):
        code = proc.poll()
        if code is None:
            self.root.after(750, self.watch, proc, host)
        elif code:
            event("rdp_error",host=host)
            ui.showerror("RDP", f"FreeRDP encerrou com código {code}. Confira certificado e autenticação.")

        else:
            event("rdp_closed",host=host)

    def toggle(self, event=None):
        if not self.full:
            self._was_borderless = bool(self.root.overrideredirect())
            self.root.overrideredirect(False)
            try:
                self.root.attributes("-fullscreen", True)
            except tk.TclError:
                self.root.overrideredirect(self._was_borderless)
                raise
            self.full = True
            self.chrome.pack_forget()
            self.side.pack_forget()
            self.top.pack_forget()
        else:
            self.root.attributes("-fullscreen", False)
            self.root.overrideredirect(self._was_borderless)
            self.full = False
            self.chrome.pack(before=self.book, fill="x")
            self.top.pack(before=self.book, fill="x")
            self.side.pack(before=self.book, side="left", fill="y")

    def close_tab(self):
        tab = self.root.nametowidget(self.book.select())
        if tab != self.home:
            tab.destroy()
            self.update_session_icons()

    def quit(self):
        if len(self.book.tabs()) == 1 or ui.askyesno("Sair", "Fechar todas as abas?"):
            self.root.destroy()


def main():
    register_fonts()
    root = tk.Tk()
    root.withdraw()
    path = location()
    while True:
        first = not path.exists()
        password = ui.askstring("Yumoba", "Crie uma senha mestra de 12 caracteres ou mais"
                                          if first else "Senha mestra", show="*", parent=root)
        if password is None:
            root.destroy()
            return
        if first and password != ui.askstring("Yumoba", "Confirme a senha", show="*", parent=root):
            ui.showerror("Perfis", "Senhas diferentes.")
            continue
        try:
            vault = Vault(path, password)
            if first:
                vault.save([])
            break
        except InvalidTag:
            event("unlock_failed")
            ui.showerror("Perfis", "Senha incorreta ou arquivo alterado.")
        except (ValueError, OSError) as exc:
            ui.showerror("Perfis", str(exc))
    del password
    diagnostics.watch(root)
    try:
        App(root, vault)
        root.deiconify()
        root.mainloop()
    except Exception:
        event("exception")
        raise
    finally:
        event("stop")


if __name__ == "__main__":
    main()
