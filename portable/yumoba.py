import subprocess
import tkinter as tk
from tkinter import ttk, messagebox, simpledialog

from cryptography.exceptions import InvalidTag
from core import jump_profile, jump_args, event, monitor_allowed, VERSION, TYPES, Vault, command, location, resolve
from terminal import Terminal
from monitor import Monitor
from sftp_browser import Browser, SharedSSH

BG, PANEL, TEXT, GREEN = "#151e2b", "#233247", "#e0edf5", "#66e5c2"
FIELDS = dict(name="Nome", host="Servidor", port="Porta", user="Usuário", key="Chave SSH (caminho)",
              listen="Porta de escuta", target="Destino do túnel", to="Porta de destino")


def theme(root):
    root.configure(bg=BG)
    style = ttk.Style(root)
    style.theme_use("clam")
    style.configure(".", background=BG, foreground=TEXT, bordercolor=PANEL, fieldbackground=PANEL,
                    lightcolor=PANEL, darkcolor=PANEL, insertcolor=TEXT, padding=6)
    style.configure("TButton", background=PANEL, padding=9)
    style.configure("TNotebook.Tab", background=PANEL)
    style.map("TButton", background=[("active", "#13665e")])
    style.map("TNotebook.Tab", background=[("selected", "#13665e")])
    style.map("TCombobox", fieldbackground=[("readonly", PANEL)], foreground=[("readonly", TEXT)])
    style.configure("Treeview", rowheight=31, background=PANEL, fieldbackground=PANEL)
    style.map("Treeview", background=[("selected", "#13665e")])


def group_name(value):
    name = (value or "").strip()
    return "Windows" if name.casefold() == "windows" else name


class App:
    def __init__(self, root, vault):
        self.root, self.vault = root, vault
        theme(root)
        root.title("Yumoba " + VERSION)
        root.geometry("1060x680")
        root.minsize(780, 460)
        self.top = ttk.Frame(root)
        self.top.pack(fill="x")
        ttk.Label(self.top, text="YUMOBA   /   "+VERSION, foreground=GREEN,
                  font=("Helvetica", 13, "bold")).pack(side="left", padx=10)
        for label, fn in [("+ Nova", lambda: self.edit(None)), ("Editar", lambda: self.edit(self.index())),
                          ("Grupos", self.groups), ("Excluir", self.delete), ("Conectar", self.connect),
                          ("Fechar aba", self.close_tab), ("Tela cheia   F11", self.toggle)]:
            ttk.Button(self.top, text=label, command=fn).pack(side="left", padx=2)
        self.side = ttk.Frame(root)
        self.side.pack(side="left", fill="y")
        self.query = tk.StringVar()
        ttk.Label(self.side, text="BUSCAR SESSÕES", foreground=GREEN).pack(anchor="w")
        ttk.Entry(self.side, textvariable=self.query).pack(fill="x", pady=4)
        self.query.trace_add("write", lambda *_: self.refresh())
        self.tree = ttk.Treeview(self.side, show="tree", selectmode="browse")
        self.tree.column("#0", width=230)
        self.session_icons = self.make_session_icons()
        ttk.Button(self.side, text="Copiar e colar • RDP", command=self.clipboard_rdp).pack(side="bottom", fill="x")
        self.tree.pack(fill="both", expand=True)
        self.tree.bind("<Double-1>", lambda e: self.connect())
        self.tree.bind("<Return>", lambda e: self.connect())
        self.book = ttk.Notebook(root)
        self.book.pack(fill="both", expand=True)
        self.book.bind("<<NotebookTabChanged>>", self.activate_tab)
        self.home = ttk.Frame(self.book)
        self.book.add(self.home, text="Início")
        ttk.Label(self.home, text="Suas conexões", font=("Helvetica", 22, "bold"),
                  foreground=GREEN).pack(pady=(95, 15))
        ttk.Label(self.home, text="Abra uma sessão com dois cliques ou crie uma nova.\n\n"
                  "SSH, SFTP e túneis em abas   •   RDP em janela própria", justify="center").pack()
        ttk.Button(self.home, text="+  Nova sessão", command=lambda: self.edit(None)).pack(pady=24)
        self.full = False
        root.bind("<F11>", self.toggle)
        root.protocol("WM_DELETE_WINDOW", self.quit)
        self.refresh()

    @staticmethod
    def make_session_icons():
        palette={"SSH":"#63dfa8","SFTP":"#ffc64a","RDP":"#69b8ff","Local":"#b9a0ff",
                 "Remoto":"#ff9b73","SOCKS5":"#e58bdf"}
        icons={}
        for kind,color in palette.items():
            img=tk.PhotoImage(width=16,height=16)
            points=set()
            def line(x1,y1,x2,y2):
                dx,dy=abs(x2-x1),abs(y2-y1);sx=1 if x1<x2 else -1;sy=1 if y1<y2 else -1;err=dx-dy
                while True:
                    if 0<=x1<16 and 0<=y1<16:points.add((x1,y1))
                    if x1==x2 and y1==y2:break
                    e=2*err
                    if e>-dy:err-=dy;x1+=sx
                    if e<dx:err+=dx;y1+=sy
            def rect(x1,y1,x2,y2):
                line(x1,y1,x2,y1);line(x1,y2,x2,y2);line(x1,y1,x1,y2);line(x2,y1,x2,y2)
            if kind=="SSH":
                rect(2,2,13,11);line(5,5,7,7);line(7,7,5,9);line(8,9,11,9);line(7,12,9,12);line(5,13,11,13)
            elif kind=="SFTP":
                line(1,4,6,4);line(6,4,8,6);line(8,6,14,6);line(14,6,13,13);line(13,13,1,13);line(1,13,1,4)
            elif kind=="RDP":
                rect(1,2,14,10);line(6,11,6,13);line(9,11,9,13);line(4,14,11,14);line(3,5,12,5);line(3,7,10,7)
            elif kind=="Local":
                rect(1,5,5,10);rect(11,5,15,10);line(5,7,11,7);line(9,5,11,7);line(9,9,11,7)
            elif kind=="Remoto":
                rect(1,5,5,10);rect(11,5,15,10);line(11,7,5,7);line(7,5,5,7);line(7,9,5,7)
            else:
                points.update({(8,2),(8,3),(4,6),(5,6),(11,6),(12,6),(3,11),(4,11),(12,11),(13,11)})
                line(8,3,5,6);line(8,3,11,6);line(5,7,4,11);line(11,7,12,11)
                rect(6,1,10,4);rect(2,5,7,8);rect(9,5,14,8);rect(2,10,6,13);rect(10,10,14,13)
            for x,y in points:img.put(color,(x,y))
            icons[kind]=img
            opened=img.copy()
            for x in range(10,15):
                for y in range(9,14):opened.put("#172331",(x,y))
            for x in range(11,14):
                for y in range(10,13):opened.put("#44e18c",(x,y))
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
        return int(ids[0]) if ids else None

    def clipboard_rdp(self):
        count = sum(p["type"] == "RDP" for p in self.vault.items)
        if not count:
            messagebox.showinfo("Área de transferência", "Nenhum perfil RDP salvo.")
            return
        result = messagebox.askyesnocancel("Área de transferência RDP",
            f"Ativar a cópia de texto nos dois sentidos para {count} perfil(is) RDP? Use apenas em servidores confiáveis. "
            "Escolha Não para desativar em todos. A alteração vale após reconectar.", default="cancel")
        if result is not None:
            try:
                self.vault.save([dict(p, clipboard=result) if p["type"]=="RDP" else p for p in self.vault.items])
                self.refresh()
            except (OSError, ValueError) as exc:
                messagebox.showerror("Perfis", str(exc))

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
                if not source or not messagebox.askyesno("Grupos", "Remover o grupo e manter as sessões?",parent=win):
                    return
            elif not dest or not selected or any(x!=source and x.casefold()==dest.casefold() for x in options):
                messagebox.showerror("Grupos","Use um nome único e selecione ao menos uma sessão.",parent=win)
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
                messagebox.showerror("Grupos",str(exc),parent=win)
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
        for i, item in enumerate(self.vault.items):
            group = group_name(item.get("group"))
            label = (group+"  /  " if group else "") + item["type"] + "   ·   " + item["name"]
            if self.query.get().casefold() in (label+" "+item["host"]).casefold():
                opened=any(getattr(self.root.nametowidget(tab_id),"session_key",None)==self.session_key(item) for tab_id in self.book.tabs())
                suffix="Aberta" if opened else ""
                self.tree.insert("", "end", iid=str(i), text=label, image=self.session_icons[item["type"]+suffix])

    def delete(self):
        i = self.index()
        if i is not None and messagebox.askyesno("Excluir", "Remover o perfil selecionado?"):
            try:
                self.vault.save(self.vault.items[:i]+self.vault.items[i+1:])
                self.refresh()
            except (OSError, ValueError) as exc:
                messagebox.showerror("Perfis", str(exc))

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

        clip = tk.BooleanVar(value=data.get("clipboard", False))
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
            p.update(group=group_name(group.get()), type=kind.get(), clipboard=clip.get() and kind.get()=="RDP", full=full.get() and kind.get() == "RDP")
            try:
                command(p)
                items = self.vault.items.copy()
                if i is None:
                    items.append(p)
                else:
                    items[i] = p
                self.vault.save(items)
            except (OSError, ValueError) as exc:
                messagebox.showerror("Perfil", str(exc), parent=win)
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
            text = line if line != "ssh " else simpledialog.askstring("SSH via "+item["host"], "Conectar nesta aba pelo gateway. Use ssh [-X] [-p porta] usuario@destino.", initialvalue=line, parent=tab)
            if not text:
                return True
            try:
                dest = jump_profile(text, item)
                if dest["x11"] and not messagebox.askyesno("X11", "Permitir aplicativos gráficos de "+dest["host"]+" no display local?", parent=tab):
                    return True
                self.layer(tab, dest, resolve(jump_args(dest)))
                if line != "ssh ":
                    terminal.write_bytes(b"\x03")
            except (ValueError, OSError, ImportError) as exc:
                messagebox.showerror("SSH", str(exc), parent=tab)
            return True

        if item["type"] == "SSH":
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
                pwd = simpledialog.askstring("RDP", "Senha da sessão", show="*", parent=self.root)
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
                self.watch(proc)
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
            messagebox.showerror("Conexão", str(exc))

    def watch(self, proc):
        code = proc.poll()
        if code is None:
            self.root.after(750, self.watch, proc)
        elif code:
            event("rdp_error")
            messagebox.showerror("RDP", f"FreeRDP encerrou com código {code}. Confira certificado e autenticação.")

    def toggle(self, event=None):
        self.full = not self.full
        self.root.attributes("-fullscreen", self.full)
        if self.full:
            self.side.pack_forget()
            self.top.pack_forget()
        else:
            self.top.pack(before=self.book, fill="x")
            self.side.pack(before=self.book, side="left", fill="y")

    def close_tab(self):
        tab = self.root.nametowidget(self.book.select())
        if tab != self.home:
            tab.destroy()
            self.update_session_icons()

    def quit(self):
        if len(self.book.tabs()) == 1 or messagebox.askyesno("Sair", "Fechar todas as abas?"):
            self.root.destroy()


def main():
    root = tk.Tk()
    root.withdraw()
    path = location()
    while True:
        first = not path.exists()
        password = simpledialog.askstring("Yumoba", "Crie uma senha mestra de 12 caracteres ou mais"
                                          if first else "Senha mestra", show="*", parent=root)
        if password is None:
            root.destroy()
            return
        if first and password != simpledialog.askstring("Yumoba", "Confirme a senha", show="*", parent=root):
            messagebox.showerror("Perfis", "Senhas diferentes.")
            continue
        try:
            vault = Vault(path, password)
            if first:
                vault.save([])
            break
        except InvalidTag:
            event("unlock_failed")
            messagebox.showerror("Perfis", "Senha incorreta ou arquivo alterado.")
        except (ValueError, OSError) as exc:
            messagebox.showerror("Perfis", str(exc))
    del password
    App(root, vault)
    root.deiconify()
    root.mainloop()


if __name__ == "__main__":
    main()
