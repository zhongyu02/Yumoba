import subprocess
import tkinter as tk
from tkinter import ttk, messagebox, simpledialog

from cryptography.exceptions import InvalidTag
from core import VERSION, TYPES, Vault, command, location, resolve
from terminal import Terminal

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
                          ("Excluir", self.delete), ("Conectar", self.connect),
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
        self.tree.pack(fill="both", expand=True)
        self.tree.bind("<Double-1>", lambda e: self.connect())
        self.tree.bind("<Return>", lambda e: self.connect())
        self.book = ttk.Notebook(root)
        self.book.pack(fill="both", expand=True)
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

    def index(self):
        ids = self.tree.selection()
        return int(ids[0]) if ids else None

    def refresh(self):
        self.tree.delete(*self.tree.get_children())
        for i, item in enumerate(self.vault.items):
            label = item["type"] + "   ·   " + item["name"]
            if self.query.get().casefold() in (label+" "+item["host"]).casefold():
                self.tree.insert("", "end", iid=str(i), text=label)

    def delete(self):
        i = self.index()
        if i is not None and messagebox.askyesno("Excluir", "Remover o perfil selecionado?"):
            try:
                self.vault.save(self.vault.items[:i]+self.vault.items[i+1:])
                self.refresh()
            except (OSError, ValueError) as exc:
                messagebox.showerror("Cofre", str(exc))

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
        full = tk.BooleanVar(value=data.get("full", False))
        check = ttk.Checkbutton(win, text="RDP em tela cheia", variable=full)
        check.grid(row=9, column=1)

        clip = tk.BooleanVar(value=data.get("clipboard", False))
        sharing = ttk.Checkbutton(win, text="RDP • Copiar e colar nos dois sentidos", variable=clip)
        sharing.grid(row=10, column=1)
        def update(event=None):
            protocol = kind.get()
            if event and values["port"].get() in ("22", "3389"):
                values["port"].set("3389" if protocol == "RDP" else "22")
            for key in entries:
                enabled = key in ("name", "host", "port", "user") or (
                    key == "key" and protocol != "RDP") or (
                    key == "listen" and protocol == "SOCKS5") or protocol in ("SSH", "Local", "Remoto")
                entries[key].configure(state="normal" if enabled else "disabled")
            sharing.configure(state="normal" if protocol == "RDP" else "disabled")
            check.configure(state="normal" if protocol == "RDP" else "disabled")

        def save():
            p = {k: v.get().strip() for k, v in values.items() if not entries[k].instate(["disabled"])}
            p.update(type=kind.get(), clipboard=clip.get() and kind.get()=="RDP", full=full.get() and kind.get() == "RDP")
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
        ttk.Button(win, text="Salvar", command=save).grid(row=11, column=1, pady=10)
        entries["name"].focus_set()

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
            tab = Terminal(self.book, args)
            self.book.add(tab, text=item["name"])
            self.book.select(tab)
            tab.focus_set()
        except (OSError, ValueError, ImportError) as exc:
            messagebox.showerror("Conexão", str(exc))

    def watch(self, proc):
        code = proc.poll()
        if code is None:
            self.root.after(750, self.watch, proc)
        elif code:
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
            messagebox.showerror("Cofre", "Senhas diferentes.")
            continue
        try:
            vault = Vault(path, password)
            if first:
                vault.save([])
            break
        except InvalidTag:
            messagebox.showerror("Cofre", "Senha incorreta ou arquivo alterado.")
        except (ValueError, OSError) as exc:
            messagebox.showerror("Cofre", str(exc))
    del password
    App(root, vault)
    root.deiconify()
    root.mainloop()


if __name__ == "__main__":
    main()
