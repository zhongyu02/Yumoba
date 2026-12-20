import os
import unittest
import tkinter as tk
from pathlib import Path
from monitor import Monitor, Counters, COMMAND

class TestMonitor(unittest.TestCase):
    def test_counters(self):
        a,b = Counters(),Counters()
        for line in ("", "YM invalid", "YM "+"0 "*13):
            self.assertIsNone(a.sample(line))
        a.sample("YM2 100 200 100 400 100 25 0 0 8388608 4194304 25 2 80 41 -1 qa node")
        b.sample("YM2 100 900 300 200 100 75 0 0 0 0 400 4 100 41 -1 qa node")
        self.assertEqual(a.sample("YM2 400 500 250 16777216 8388608 25 3072 6144 8388608 4194304 25 2 80 41 -1 qa node")[:8],
                         ["50%","8 / 16 GB","25%","1.0 KiB/s","2.0 KiB/s","4 / 8 GB","0.25","2/80"])
        self.assertEqual(b.sample("YM2 400 1000 310 16777216 4194304 75 6144 3072 0 0 400 4 100 41 -1 qa node")[:6],
                         ["90%","4 / 16 GB","75%","2.0 KiB/s","1.0 KiB/s","0 / 0 GB"])

    def test_sessions(self):
        root = tk.Tk()
        root.withdraw()
        self.addCleanup(root.destroy)
        if os.name != "posix":
            from unittest.mock import patch
            class LocalDir:
                def __init__(self, **kwargs):
                    self.name = str(Path.cwd()/os.urandom(10).hex())
                    os.mkdir(self.name)
                def cleanup(self):
                    os.rmdir(self.name)
            mock = patch("monitor.tempfile.TemporaryDirectory", LocalDir)
            mock.start()
            self.addCleanup(mock.stop)
        monitors = [Monitor(root,h,["ssh","-p","22",h]) for h in ("a.invalid","b.invalid")]
        self.assertNotEqual(monitors[0].sock,monitors[1].sock)
        for bar in monitors:
            self.assertIn(bar.sock,bar.ssh_args)
            self.assertIn(bar.sock,bar.probe)
            self.assertIn("-oProxyCommand=false",bar.probe)
            bar.started = 1
            bar.data = bar.counters.sample("YM2 100 200 100 400 100 25 0 0 8388608 4194304 25 2 80 41 -1 qa node")
            bar.draw()
            bar.turn(1)
            bar.stop()
            self.assertFalse(Path(bar.tmp.name).exists())

    @unittest.skipUnless(Path("/proc/loadavg").exists(),"Requer Linux")
    def test_linux_sampler(self):
        import subprocess
        line = subprocess.check_output(["sh","-c",COMMAND.replace("sleep 3 || exit","break")],timeout=10)
        self.assertIsNotNone(Counters().sample(line.decode()))
