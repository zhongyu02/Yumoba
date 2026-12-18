import os
from pathlib import Path

import unittest
from unittest.mock import patch

from cryptography.exceptions import InvalidTag
from core import Vault, command, resolve, TYPES
from terminal import KEYS

EXAMPLE = dict(type="SSH", name="Exemplo", user="qa", host="host.invalid", port="22",
               listen="32001", target="target.invalid", to="80")


class Tests(unittest.TestCase):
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
        self.assertIn("-clipboard", command(dict(EXAMPLE, type="RDP")))
        self.assertIn("+clipboard", command(dict(EXAMPLE, type="RDP", clipboard=True)))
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
        view.toggle()
        view.toggle()
        with patch("yumoba.messagebox.askyesno", return_value=True):
            view.delete()
        self.assertEqual(view.vault.items, [])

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
