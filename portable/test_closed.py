from types import SimpleNamespace
from terminal import Terminal
import unittest
class ClosedSSH(unittest.TestCase):
    def test_remote(self):
        for jump in (True,False):
            keys=[]
            term=SimpleNamespace(fd=123,screen=SimpleNamespace(display=["timed out waiting for input: auto-","logout"]),manual_exit=float("inf"),
                stop=lambda:None, flush_pending=lambda:None,finish_action=keys.append,insert=lambda *a:None,see=lambda *_:None,
                winfo_viewable=lambda:False,back=(lambda:None) if jump else None)
            from unittest.mock import patch
            with patch("terminal.os.read",return_value=b""):
                Terminal.poll(term)
            for c in "rRqQz":
                Terminal.send(term,SimpleNamespace(char=c,keysym=c,state=0))
            self.assertEqual(keys,list("rrqq"))
