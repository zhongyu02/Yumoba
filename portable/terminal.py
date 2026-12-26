"""Terminal POSIX em abas. O processo filho assume a PTY antes de executar o cliente."""
import os
import time
import re
import subprocess
import sys
import tkinter as tk
from tkinter import messagebox
from collections import deque


def paste_text(value, confirm):
    text = value.replace("\r\n", "\n").replace("\r", "\n").rstrip("\n")
    if len(text.encode()) > 65536 or any((ord(c)<32 or 127<=ord(c)<=159) and c not in "\n\t" for c in text):
        raise ValueError("Texto muito longo ou contém controles não permitidos.")
    if ("\n" in text or "\t" in text) and not confirm():
        return b""
    return text.replace("\n", "\r").encode()


ESC = "\x1b"
KEYS = {"Return": "\r", "BackSpace": "\x7f", "Tab": "\t", "Escape": ESC,
        "Up": ESC+"[A", "Down": ESC+"[B", "Right": ESC+"[C", "Left": ESC+"[D",
        "Home": ESC+"[H", "End": ESC+"[F", "Delete": ESC+"[3~",
        "Prior": ESC+"[5~", "Next": ESC+"[6~"}


class Terminal(tk.Text):
    def __init__(self, parent, args):
        import pyte
        super().__init__(parent, background="#101823", foreground="#d4e6ec", wrap="none",
                         font=("JetBrains Mono", 12), borderwidth=0, padx=8, pady=8,
                         insertbackground="#61dfc6", undo=False)
        import tkinter.font as tkfont
        self.face = tkfont.Font(root=parent,family="JetBrains Mono")
        self.face.configure(size=12)
        self.configure(font=self.face)
        self.styles = {}
        self.screen = pyte.Screen(80, 24)
        self.stream = pyte.ByteStream(self.screen)
        self.fd, slave = os.openpty()
        try:
            child = ("import os,sys; os.login_tty(int(sys.argv[1])); "
                     "os.execv(sys.argv[2],sys.argv[2:])")
            self.proc = subprocess.Popen([sys.executable, "-I", "-c", child, str(slave), *args],
                                         pass_fds=(slave,), env=dict(os.environ, TERM="xterm-256color"))
        except Exception:
            os.close(self.fd)
            self.destroy()
            raise
        finally:
            os.close(slave)
        os.set_blocking(self.fd, False)
        self.bind("<Configure>", self.resize)
        self.bind("<KeyPress>", self.send)
        self.jump_history = False
        self.jump_input = ""
        self.pending = deque()
        self.bind("<<Paste>>", self.paste_selection)
        self.bind("<<Copy>>", self.copy_selection)
        self.bind("<Control-c>", self.control_c)
        for k in ("<Control-Shift-C>", "<Control-Insert>"):
            self.bind(k, self.copy_selection)
        for k in ("<Control-v>", "<Control-Shift-V>", "<Shift-Insert>"):
            self.bind(k, self.paste_selection)
        if sys.platform == "darwin":
            self.bind("<Command-c>", self.copy_selection)
            self.bind("<Command-v>", self.paste_selection)
        self.menu = tk.Menu(self, tearoff=False)
        self.menu.add_command(label="Copiar seleção", command=self.copy_selection)
        self.menu.add_command(label="Colar no terminal", command=self.paste_selection)
        self.bind("<Button-3>", self.popup)
        self.bind("<ButtonRelease-1>", self.copy_on_select, add="+")
        if sys.platform == "darwin":
            self.bind("<Button-2>", self.popup)
        self.bind("<<Cut>>", lambda e: "break")
        self.bind("<Destroy>", self.stop)
        self.after(35, self.poll)

    def resize(self, event):
        import termios
        import tkinter.font as font
        face = font.Font(font=self.cget("font"))
        cols = max(12, (event.width-20)//max(1, face.measure("M")))
        rows = max(3, (event.height-20)//face.metrics("linespace"))
        if self.fd is not None:
            termios.tcsetwinsize(self.fd, (rows, cols))
            self.screen.resize(lines=rows, columns=cols)
            self.draw()

    def popup(self, event):
        if self.tag_ranges("sel"):
            self.copy_selection()
        self.paste_selection()
        return "break"

    def copy_on_select(self, event=None):
        if self.tag_ranges("sel"):
            self.copy_selection()
        return "break"

    def control_c(self, event):
        if self.tag_ranges("sel"):
            return self.copy_selection()
        self.jump_input = ""
        self.jump_history = False
        self.write_bytes(b"\x03")
        return "break"

    def copy_selection(self, event=None):
        if self.tag_ranges("sel"):
            data = self.get("sel.first", "sel.last")
            self.clipboard_clear()
            self.clipboard_append(data)
        return "break"

    def paste_selection(self, event=None):
        try:
            data = paste_text(self.clipboard_get(), lambda: messagebox.askyesno(
                "Confirmar colagem", "Quebras de linha podem executar comandos e tabulações podem completar texto. Colar?", default="no"))
            self.track_jump(data.decode())
            self.write_bytes(data)
        except (tk.TclError, ValueError):
            messagebox.showerror("Terminal", "Confira o texto, os controles e o limite de 64 KiB.")
        return "break"

    def write_bytes(self, data):
        if data and self.fd is not None:
            self.pending.append(data)
            self.flush_pending()

    def flush_pending(self):
        if self.pending and self.fd is not None:
            try:
                data = self.pending[0]
                n = os.write(self.fd, data)
                if n == len(data):
                    self.pending.popleft()
                else:
                    self.pending[0] = data[n:]
            except BlockingIOError:
                pass
            except OSError:
                self.pending.clear()
                self.bell()

    def track_jump(self, text):
        if self.jump_input is None or not getattr(self, "jump", None):
            return
        value = self.jump_input + text
        candidate = value.lstrip(" ")
        valid = len(value) <= 1024 and value.isprintable() and (
            "ssh ".startswith(candidate) or candidate.startswith("ssh "))
        self.jump_input = value if valid else None

    def send(self, event):
        if getattr(self, "ended_ssh", False):
            if event.char in ("r","R","q","Q") and not event.state & (4|8):
                self.finish_action(event.char.lower())
            return "break"
        if event.keysym == "F11":
            return
        if event.keysym in ("Return", "KP_Enter"):
            screen = getattr(self, "screen", None)
            if screen is not None:
                line = screen.display[screen.cursor.y].rstrip()
                self.manual_exit = time.monotonic()+5 if re.search(r"(?:^|[#$>%❯➜])\s*(?:exit|logout)(?:\s+\d+)?$",line) else 0
            local, self.jump_input = (self.jump_input or "").strip(), ""
            if getattr(self, "jump_history", False):
                self.jump_history = False
                line = self.screen.display[self.screen.cursor.y].rstrip()
                match = re.search(r"(?:^|[#$>%❯➜])\s*(ssh\s+[^;&|<>]+)$", line)
                if match:
                    local = match.group(1)
            if local.startswith("ssh ") and getattr(self,"jump",None) and self.jump(local):
                return "break"
        elif event.keysym in ("Up","Down","Tab"):
            self.jump_history = True
            self.jump_input = None
        elif event.keysym == "BackSpace":
            if self.jump_input is not None:
                self.jump_input = self.jump_input[:-1]
        elif event.char == "\x04":
            self.manual_exit = time.monotonic()+5
            self.jump_input = None
        elif event.char in ("\x03","\x15"):
            self.jump_input = ""
        elif event.char:
            self.track_jump(event.char)
        elif event.keysym in KEYS:
            self.jump_input = None
        self.write_bytes(KEYS.get(event.keysym, event.char).encode())
        return "break"

    def style_tag(self, key):
        if key in self.styles:
            return self.styles[key]
        if len(self.styles) >= 1024:
            return "plain"
        import re
        palette = {"red":"#f97583","green":"#56d69a","yellow":"#ffd166","blue":"#65adff",
                   "magenta":"#c69aff","cyan":"#35d9ef","white":"#d4dfeb","black":"#142033"}
        def color(value, default):
            if re.fullmatch("[0-9a-fA-F]{6}", value):
                return "#"+value
            return palette.get(value.removeprefix("bright"),default)
        fg, bg, reverse, underline = key
        fg, bg = color(fg,"#d4e6ec"), color(bg,"#101823")
        if reverse:
            fg, bg = bg, fg
        tag = "ansi"+str(len(self.styles))
        self.tag_configure(tag, foreground=fg, background=bg, underline=underline)
        self.styles[key] = tag
        return tag

    def draw(self):
        selection = self.tag_ranges("sel")
        self.delete("1.0", "end")
        self.insert("1.0", "\n".join(self.screen.display))
        for y, row in self.screen.buffer.items():
            if y >= self.screen.lines:
                continue
            start = offset = 0
            current = None
            for x in range(self.screen.columns+1):
                cell = row[x] if x < self.screen.columns else None
                key = (cell.fg,cell.bg,cell.reverse,cell.underscore) if cell else None
                if key != current:
                    if current and current != ("default","default",False,False):
                        tag = self.style_tag(current)
                        self.tag_add(tag, f"{y+1}.{start}", f"{y+1}.{offset}")
                    start, current = offset, key
                if cell:
                    offset += len(cell.data)
        self.tag_raise("sel")
        if selection:
            self.tag_add("sel", *selection)
        c = self.screen.cursor
        self.mark_set("insert", f"{c.y+1}.{c.x}")

        if not selection:
            self.see("insert")

    def activate_tab(self):
        if self.fd is not None:
            self.draw()

    def poll(self):
        if self.fd is None:
            return
        self.flush_pending()
        try:
            data = os.read(self.fd, 65536)
        except BlockingIOError:
            data = None
        except OSError:
            data = b""
        if data:
            self.stream.feed(data)
            self.draw()
        if data == b"":
            self.stop()
            if getattr(self, "finish_action", None):
                tail = "".join(line.rstrip() for line in self.screen.display)[-768:]
                timeout = re.search(r"timed out waiting for input|auto-?logout|idle timeout|inactivity timeout", tail, re.I)
                if timeout and hasattr(self,"log_host"):
                    from diagnostics import event
                    event("ssh_idle",host=self.log_host)
                if not timeout and getattr(self, "back", None) and time.monotonic() < getattr(self,"manual_exit",0):
                    self.after_idle(self.back)
                    return
                self.ended_ssh = True
                label = "Voltar" if getattr(self, "back", None) else "Fechar aba"
                self.insert("end", "\n[SSH encerrado]  R · Reconectar   Q · "+label+"\n")
                self.see("end")
                if self.winfo_viewable() and self.winfo_toplevel().focus_displayof() is not None:
                    self.focus_set()
                return
            if getattr(self, "back", None):
                self.after_idle(self.back)
                return
            self.insert("end", "\n[Sessão encerrada]")
            self.see("end")
            return
        self.after(25, self.poll)

    def stop(self, event=None):
        if getattr(self, "shared", None):
            self.shared.stop()
            self.shared = None
        if self.fd is not None:
            if hasattr(self,"log_host"):
                from diagnostics import event as record
                record("ssh_error" if self.proc.poll()==255 else "ssh_closed",host=self.log_host)
            os.close(self.fd)
            self.fd = None
            if self.proc.poll() is None:
                self.proc.terminate()
                try:
                    self.proc.wait(timeout=1)
                except subprocess.TimeoutExpired:
                    self.proc.kill()
                    self.proc.wait()
