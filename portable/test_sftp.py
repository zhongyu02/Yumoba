import io
import os
import queue
import stat
import subprocess
import unittest
from pathlib import Path
from unittest.mock import patch
from sftp_browser import Sftp,Packet,SharedSSH,Browser,valid_name,string,u32

class Stub:
    """Small in-memory SFTP v3 peer. No network or server accounts."""
    def __init__(self):
        self.stdin=self
        self.files={"/home/olá mundo.txt":b"test"}
        self.dirs={"/home"}
        self.handles={}
        self.steps=[]
        self.denied=False

    def flush(self):
        pass

    def write(self,frame):
        assert int.from_bytes(frame[:4],"big")==len(frame)-4
        req=Packet(frame[4:])
        op=req.integer(1)
        self.steps.append(op)
        ident=req.take(4)
        if op==1:
            assert ident==u32(3)
            self.stdout=io.BytesIO(u32(5)+b"\x02"+u32(3))
            return
        def reply(kind,body):
            data=bytes([kind])+ident+body
            self.stdout=io.BytesIO(u32(len(data))+data)
        def status(n):
            reply(101,u32(n)+string("")+string(""))
        def attr(path):
            folder=path in self.dirs
            return u32(5)+len(self.files.get(path,b"")).to_bytes(8,"big")+u32(0o40755 if folder else 0o100644)
        name=req.string().decode()
        if self.denied:
            return status(3)
        if op==16:
            return reply(104,u32(1)+string("/home" if name=="." else name)+string("")+u32(0))
        if op in (3,11):
            if op==3:
                flags=req.integer()
                if flags==42:
                    if name in self.files:
                        return status(4)
                    self.files[name]=b""
                elif flags!=1 or name not in self.files:
                    return status(2)
            elif name not in self.dirs:
                return status(2)
            self.handles["handle"]=name
            self.read=False
            return reply(102,string("handle"))
        if op==12:
            if self.read:
                return status(1)
            self.read=True
            prefix=self.handles[name].rstrip("/")+"/"
            entries=[x for x in list(self.files)+list(self.dirs) if x.startswith(prefix) and "/" not in x[len(prefix):]]
            if not entries:
                return status(1)
            return reply(104,u32(len(entries))+b"".join(string(x[len(prefix):])+string("")+attr(x) for x in entries))
        if op==4:
            self.handles.pop(name)
            return status(0)
        if op==7:
            return reply(105,attr(name)) if name in self.files else status(2)
        if op==6:
            path=self.handles[name]
            assert req.integer(8)==len(self.files[path])
            self.files[path]+=req.string()
            return status(0)
        if op==5:
            offset=req.integer(8)
            chunk=self.files[self.handles[name]][offset:offset+req.integer()]
            return reply(103,string(chunk)) if chunk else status(1)
        if op==14:
            self.dirs.add(name)
            return status(0)
        if op==18:
            dest=req.string().decode()
            if dest in self.files or dest in self.dirs:
                return status(4)
            self.files[dest]=self.files.pop(name)
            return status(0)
        if op==13:
            assert name.endswith(".part")
            del self.files[name]
            return status(0)
        raise AssertionError(op)


class TestFiles(unittest.TestCase):
    def setUp(self):
        self.tmp=Path.cwd()/("qa-files-"+os.urandom(8).hex())
        self.tmp.mkdir(mode=0o750)
        self.addCleanup(self.clean)
        self.peer=Stub()
        self.client=Sftp(self.peer)

    def clean(self):
        for f in self.tmp.iterdir():
            if f.is_file() or f.is_symlink():
                f.unlink()
            else:
                f.rmdir()
        self.tmp.rmdir()

    def test_file_icon_categories(self):
        classify=Browser.file_icon
        for name,mode,expected in [
            ("folder",stat.S_IFDIR,"folder"),("link",stat.S_IFLNK,"link"),
            ("notes.md",stat.S_IFREG,"text"),("main.py",stat.S_IFREG,"code"),
            ("deploy.sh",stat.S_IFREG,"script"),("image.webp",stat.S_IFREG,"image"),
            ("backup.tar.gz",stat.S_IFREG,"archive"),("app.deb",stat.S_IFREG,"package"),
            ("mystery.dat",stat.S_IFREG,"file")]:
            self.assertEqual(classify(name,mode),expected)

    def test_master_readiness_probe(self):
        from types import SimpleNamespace
        browser=object.__new__(Browser)
        browser.closed=False
        browser.shared=SimpleNamespace(slave=["ssh","-S","/tmp/qa-socket"],dest="qa@server")
        browser.messages=queue.Queue()
        with patch("sftp_browser.subprocess.run",return_value=subprocess.CompletedProcess([],0)) as run:
            browser.check_master()
        self.assertEqual(run.call_args.args[0],browser.shared.slave+[
            "-O","check","qa@server"])
        self.assertEqual(browser.messages.get_nowait(),("master_ready",True))
        with patch("sftp_browser.subprocess.run",side_effect=subprocess.TimeoutExpired("ssh",3)):
            browser.check_master()
        self.assertEqual(browser.messages.get_nowait(),("master_ready",False))

    def run_transfer(self,client,path):
        data=os.urandom(103201)
        src=self.tmp/"send.bin"
        src.write_bytes(data)
        dest=self.tmp/"download.bin"
        seen=[]
        args=(lambda n,t:seen.append(n),lambda:None)
        client.transfer(True,path+"/novo.bin",src,*args)
        client.rename(path+"/novo.bin",path+"/cópia teste.bin")
        client.transfer(False,path+"/cópia teste.bin",dest,*args)
        self.assertEqual(dest.read_bytes(),data)
        self.assertEqual(seen[-1],len(data))
        self.assertGreater(len(seen),2)
        with self.assertRaises(OSError):
            client.transfer(False,path+"/cópia teste.bin",dest,*args)
        self.assertEqual(dest.read_bytes(),data)

    def test_transfer(self):
        folder,rows=self.client.listing(".",lambda:None)
        self.assertEqual(rows,[("olá mundo.txt",0o100644,4)])
        self.client.mkdir(folder+"/pasta")
        self.assertTrue(stat.S_ISDIR(self.client.listing(folder,lambda:None)[1][0][1]))
        self.run_transfer(self.client,folder)
        self.assertFalse(self.peer.handles)
        self.assertEqual(self.client.listing(folder+"/pasta",lambda:None)[1],[])

    def test_cancel_and_conflict(self):
        src=self.tmp/"s"
        src.write_bytes(b"x"*90000)
        steps=[]
        def check():
            if steps:
                raise InterruptedError()
        with self.assertRaises(InterruptedError):
            self.client.transfer(True,"/home/send",src,lambda n,t:steps.append(n),check)
        with self.assertRaises(OSError):
            self.client.transfer(True,"/home/olá mundo.txt",src,lambda n,t:None,lambda:None)
        with self.assertRaises(InterruptedError):
            self.client.transfer(False,"/home/olá mundo.txt",self.tmp/"d",lambda n,t:None,check)
        self.assertEqual(self.peer.files,{"/home/olá mundo.txt":b"test"})
        self.assertEqual(list(self.tmp.iterdir()),[src])
        self.assertFalse(self.peer.handles)

    def test_validation_and_denial(self):
        for name in ("..",".","/a","a/b","a\\b","\0","x\n","a"*256):
            self.assertFalse(valid_name(name))
        self.assertTrue(valid_name("arquivo 1.txt"))
        self.peer.denied=True
        with self.assertRaisesRegex(OSError,"negado"):
            self.client.listing(".",lambda:None)
        with self.assertRaises(OSError):
            Packet(b"x").integer()

    def test_isolation(self):
        import tkinter as tk
        root=tk.Tk()
        root.withdraw()
        self.addCleanup(root.destroy)
        paths=[self.tmp/"a",self.tmp/"b"]
        class Dir:
            def __init__(self,**kw):
                self.name=str(paths.pop())
                os.mkdir(self.name)
            def cleanup(self):
                os.rmdir(self.name)
        with patch("tempfile.TemporaryDirectory",Dir):
            a,b=[SharedSSH(["ssh",name]) for name in ("a.invalid","b.invalid")]
            self.assertNotEqual(a.sock,b.sock)
            self.assertNotIn(a.sock,b.slave)
            self.assertIn("-oProxyCommand=false",b.slave)
            for session in (a,b):
                panel=Browser(root,session,session.dest)
                session.children.append(panel)
                panel.messages.put(("ok",("/home",[("pasta",0o40755,0)],"")))
                panel.after_cancel(panel.job)
                panel.poll()
                self.assertEqual(len(panel.rows),1)
                panel.fold()
                panel.fold()
            a.stop()
            self.assertFalse(b.children[0].closed)
            b.stop()


    def test_app_routing(self):
        import tkinter as tk
        from yumoba import App
        root=tk.Tk()
        root.withdraw()
        self.addCleanup(root.destroy)
        class Vault:
            items=[dict(type="SSH",name="A",user="qa",host="a.invalid",port="22",monitor=False),
                   dict(type="SSH",name="B",user="qa",host="b.invalid",port="22",monitor=True,browser=False),
                   dict(type="SFTP",name="C",user="qa",host="c.invalid",port="22")]
        app=App(root,Vault())
        with patch("yumoba.resolve",side_effect=lambda x:x), patch("yumoba.SharedSSH") as conn, patch("yumoba.Monitor") as monitor, patch("yumoba.Browser") as browser, patch("yumoba.Terminal"):
            for i in range(3):
                app.tree.selection_set(str(i))
                app.connect()
            self.assertEqual(conn.call_count,2)
            self.assertEqual(browser.call_count,1)
            self.assertEqual(monitor.call_count,1)
            self.assertEqual(browser.call_args.args[2],"a.invalid")
            self.assertEqual(monitor.call_args.args[1],"b.invalid")

    @unittest.skipUnless(os.name=="posix","Servidor OpenSSH local requer POSIX")
    def test_real_subsystem(self):
        exe=next((Path(p) for p in ("/usr/lib/openssh/sftp-server","/usr/libexec/sftp-server","/usr/lib/ssh/sftp-server") if Path(p).is_file()),None)
        if not exe:
            self.skipTest("Sem subsistema sftp-server")
        with subprocess.Popen([str(exe)],cwd=self.tmp,stdin=subprocess.PIPE,stdout=subprocess.PIPE) as proc:
            try:
                client=Sftp(proc)
                home,_=client.listing(".",lambda:None)
                self.run_transfer(client,home)
            finally:
                proc.stdin.close()
                proc.wait(timeout=5)
