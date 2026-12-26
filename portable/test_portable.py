import os
from pathlib import Path

import unittest
from unittest.mock import patch

from cryptography.exceptions import InvalidTag
from core import Vault, command, resolve, TYPES
from terminal import KEYS

EXAMPLE = dict(type="SSH", name="Exemplo", user="qa", host="host.invalid", port="22",
               listen="32001", target="target.invalid", to="80")


def clear_logs(folder):
    logs=folder/"logs"
    if logs.exists():
        for p in logs.glob("*.log"):
            p.unlink()
        logs.rmdir()


class Tests(unittest.TestCase):
    def test_jump_without_echo(self):
        from types import SimpleNamespace
        from terminal import Terminal
        jumps, writes = [], []
        t = SimpleNamespace(jump_input="", jump=lambda line: jumps.append(line) or True,
                            write_bytes=writes.append)
        t.track_jump = lambda value: Terminal.track_jump(t, value)
        enter = SimpleNamespace(keysym="Return", char="\\r")
        for text in ("ssh qa@node.invalid", "echo ssh fake.invalid", " ssh -p 2222 qa@node.invalid"):
            for c in text:
                Terminal.send(t, SimpleNamespace(keysym=c,char=c))
            Terminal.send(t, enter)
        self.assertEqual(jumps, ["ssh qa@node.invalid", "ssh -p 2222 qa@node.invalid"])

    def test_jump_chain(self):
        from core import jump_profile, jump_args
        first = jump_profile("ssh -X -p 2222 adm@node.invalid", EXAMPLE)
        second = jump_profile("ssh backup.invalid", first)
        self.assertIn("-X", jump_args(first))
        self.assertNotIn("-X", jump_args(second))
        self.assertEqual(jump_args(second)[2], "qa@host.invalid:22,adm@node.invalid:2222")
        self.assertNotIn("listen", first)
        for bad in ("ssh -p 0 a", "ssh abc; echo test", "ssh -oProxyCommand=x target"):
            with self.assertRaises(ValueError):
                jump_profile(bad, EXAMPLE)

    def test_commands(self):
        for t, flag in zip(TYPES, ("-L", "-P", "/cert:deny", "-L", "-R", "-D")):
            args = command(dict(EXAMPLE, type=t))
            self.assertIn(flag, args)
            self.assertNotIn("/cert:ignore", args)
            if flag in ("-L", "-R", "-D"):
                self.assertTrue(args[args.index(flag)+1].startswith("127.0.0.1:"))

    def test_gateway(self):
        user = "adm@target.invalid]"
        args = command(dict(EXAMPLE, type="RDP", user=user, port="3389"), True)
        self.assertIn("/u:"+user, args)
        self.assertIn("/f", args)
        self.assertFalse(any(a.startswith("/p:") for a in args))

    def test_clipboard(self):
        from terminal import paste_text
        self.assertIn("/clipboard:direction-to:all,files-to:off", command(dict(EXAMPLE, type="RDP")))
        self.assertIn("/clipboard:direction-to:all,files-to:off", command(dict(EXAMPLE, type="RDP", clipboard=False)))
        self.assertIn("-clipboard", command(dict(EXAMPLE, type="RDP", clipboard_disabled=True)))
        self.assertIn("/clipboard:direction-to:all,files-to:off", command(dict(EXAMPLE, type="RDP", clipboard=True)))
        self.assertEqual(paste_text("olá\r\n", lambda: False), "olá".encode())
        self.assertEqual(paste_text("um\ndois", lambda: False), b"")
        self.assertEqual(paste_text("um\ndois", lambda: True), b"um\rdois")
        with self.assertRaises(ValueError):
            paste_text("\x1b[2J", lambda: True)

    def test_fields(self):
        for key, value in [("host", "-bad"), ("host", "x y"), ("user", "-x"),
                           ("port", "0"), ("to", "65536"), ("listen", "bad")]:
            with self.assertRaises(ValueError):
                command(dict(EXAMPLE, **{key:value}))
        self.assertIn("qa@[::1]", command(dict(EXAMPLE, type="SFTP", host="::1")))
        self.assertEqual(KEYS["BackSpace"], "\x7f")

    def test_missing_client(self):
        with patch("core.shutil.which", return_value=None), self.assertRaises(ValueError):
            resolve(["rdp"])

    def test_vault(self):
        from contextlib import ExitStack
        with ExitStack() as cleanup:
            folder = Path.cwd() / os.urandom(12).hex()
            folder.mkdir(mode=0o750)
            cleanup.callback(folder.rmdir)
            cleanup.callback(clear_logs,folder)
            for ext in ('bak','ymp','lock'):
                cleanup.callback((folder/('qa.'+ext)).unlink, missing_ok=True)
            f = Path(folder)/"qa.ymp"
            pwd = os.urandom(20).hex()
            v = Vault(f, pwd)
            v.save([EXAMPLE])
            before = f.read_bytes()
            other = Vault(f, pwd)
            self.assertEqual(other.items, [EXAMPLE])
            v.save([])
            history = list(folder.glob("qa.ymp.history.*.bak"))
            for item in history:
                cleanup.callback(item.unlink, missing_ok=True)
            self.assertEqual(len(history), 1)
            self.assertEqual(history[0].read_bytes(), before)
            self.assertEqual(v.backup.read_bytes(), before)
            self.assertNotIn(b"host.invalid", before)
            with self.assertRaises(ValueError):
                other.save([])
            with self.assertRaises(InvalidTag):
                Vault(f, pwd+"x")
            f.write_bytes(before[:-1]+bytes([before[-1]^1]))
            with self.assertRaises(InvalidTag):
                Vault(f, pwd)
            f.unlink()
            with self.assertRaises(ValueError):
                Vault(f, pwd)

    def test_policy(self):
        from core import monitor_allowed, event
        self.assertTrue(monitor_allowed(EXAMPLE))
        self.assertFalse(monitor_allowed(dict(EXAMPLE, monitor=False)))
        for kind in ("SFTP", "RDP", "Remoto", "SOCKS5", "Local"):
            self.assertFalse(monitor_allowed(dict(EXAMPLE, type=kind, monitor=True)))
        for field in ("name", "user", "host"):
            with self.assertRaises(ValueError):
                command(dict(EXAMPLE, **{field:"X"*513}))
        folder = Path.cwd() / os.urandom(12).hex()
        folder.mkdir(mode=0o750)
        self.addCleanup(folder.rmdir)
        self.addCleanup(clear_logs,folder)
        event("host.invalid",folder)
        logs=folder/"logs"
        self.assertFalse(logs.exists())
        event("profiles_saved",folder)
        log=next(logs.glob("Sistema-*.log"))
        self.assertNotIn("host.invalid",log.read_text())
        with log.open("ab") as f:
            f.truncate(30*1024*1024)
        event("profiles_saved",folder)
        self.assertEqual(log.stat().st_size,31457280)
        self.assertEqual(len(list(logs.glob("Sistema-*.log"))),2)
        event("rdp_error",folder,"user:password@host")
        data=next(logs.glob("RDP-*.log")).read_text()
        self.assertIn("rdp_error",data)
        self.assertNotIn("password",data)

    def test_form(self):
        import tkinter as tk
        from tkinter import ttk
        from yumoba import App
        root = tk.Tk()
        root.withdraw()
        self.addCleanup(root.destroy)
        class Fake:
            items = [EXAMPLE]
            def save(self, items):
                self.items = items
        view = App(root, Fake())
        from yumoba import load_look
        view.look_path=Path.cwd()/(os.urandom(10).hex()+".ini")
        self.addCleanup(view.look_path.unlink,missing_ok=True)
        view.customize()
        prefs=next(w for w in root.winfo_children() if isinstance(w,tk.Toplevel))
        for idx,n in enumerate((1,2,3,2)):
            prefs.grid_slaves(row=idx,column=1)[0].current(n)
        prefs.grid_slaves(row=4,column=1)[0].invoke()
        self.assertEqual(load_look(view.look_path),[1,2,3,2])
        self.assertEqual(int(ttk.Style(root).lookup("Treeview","rowheight")),42)
        view.query.set("missing")
        self.assertFalse(view.tree.get_children())
        view.query.set("")
        view.edit(0)
        dialog = next(w for w in root.winfo_children() if isinstance(w, tk.Toplevel))
        box = dialog.grid_slaves(row=1, column=1)[0]
        box.delete(0, "end")
        box.insert(0, "Editado")
        next(w for w in dialog.winfo_children() if isinstance(w, ttk.Button)).invoke()
        self.assertEqual(view.vault.items[0]["name"], "Editado")
        layout = root.pack_slaves()
        for _ in range(2):
            view.toggle()
            self.assertTrue(view.full)
            self.assertFalse(root.overrideredirect())
            self.assertEqual(root.pack_slaves(), [view.book])
            view.toggle()
            self.assertFalse(view.full)
            self.assertTrue(root.overrideredirect())
            self.assertEqual(root.pack_slaves(), layout)
        with patch("yumoba.ui.askyesno", return_value=True):
            view.delete()
        self.assertEqual(view.vault.items, [])
        view.vault.items = [dict(EXAMPLE, type="RDP"), EXAMPLE]
        with patch("yumoba.ui.askyesnocancel", return_value=True):
            view.clipboard_rdp()
        self.assertTrue(view.vault.items[0]["clipboard"])
        self.assertNotIn("clipboard", view.vault.items[1])

    @unittest.skipUnless(os.name == "posix", "Requer PTY POSIX e pyte")
    def test_pty(self):
        import tkinter as tk
        import time
        from terminal import Terminal
        root = tk.Tk()
        self.addCleanup(root.destroy)
        term = Terminal(root, ["/bin/echo", "LOCAL-OK"])
        term.pack()
        end = time.monotonic()+5
        while term.fd is not None and time.monotonic() < end:
            root.update()
            time.sleep(.02)
        self.assertIn("LOCAL-OK", term.get("1.0", "end"))
        self.assertIsNone(term.fd)


if __name__ == "__main__":
    unittest.main()
