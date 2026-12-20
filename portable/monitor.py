"""Um canal OpenSSH por aba, sem reautenticação nem encaminhamentos extras."""
import os
import subprocess
import tempfile
import time
import tkinter as tk
from pathlib import Path
from core import event

COMMAND = r'''LC_ALL=C; export LC_ALL
test -r /proc/stat && test -r /proc/net/dev || exit 1
login=$(id -un 2>/dev/null || printf '?')
parent=$PPID
while :; do
 host=$(hostname 2>/dev/null || uname -n)
 who=$(ps -eo pid=,ppid=,tty=,pgid=,tpgid=,euser:64=,comm= 2>/dev/null | awk -v pp="$parent" -v self="$$" '
 {par[$1]=$2;tty[$1]=$3;user[$1]=$6;fg[$1]=($4==$5);cmd[$1]=$7}
 END{
  for(i in par)if(par[i]==pp && i!=self && tty[i]!="?"){base=i;count++}
  if(count!=1)exit
  best=-1
  for(i in par){
   if(!fg[i] || tty[i]=="?" || cmd[i]!~/^(ba|da|z|k|tc|c|fi|a)?sh$|^(sudo|su|login|fish)$/)continue
   j=i;d=0;while(j!=base && j in par && d<48){j=par[j];d++}
   if(j==base && d>best){best=d;name=user[i]}
  }
  if(name!="")print name;else print user[base]
 }')
 mem=$(free -k 2>/dev/null | awk '$1=="Mem:" {m=$2;u=$3} $1=="Swap:" {s=$2;v=$3} END{if(m>0 && u!="")printf "%.0f %.0f %.0f %.0f",m,u,s,v;else print "-1 -1 -1 -1"}')
 disks=$(df -Pk / /u01 /u02 2>/dev/null | awk 'NF>=6 && $(NF-1) ~ /^[0-9]+%$/ {v[$NF]=$(NF-1)+0} END{print ("/" in v?v["/"]:-1),("/u01" in v?v["/u01"]:-1),("/u02" in v?v["/u02"]:-1)}')
 awk -v mem="$mem" -v disks="$disks" -v usr="${who:-$login}" -v host="$host" '
 BEGIN{split(mem,m);split(disks,d)}
 FILENAME=="/proc/uptime" {up=$1}
 $1=="cpu" {for(i=2;i<=9;i++)total+=$i;idle=$5+$6}
 FILENAME=="/proc/net/dev" && $1 ~ /:$/ && $1!="lo:" {rx+=$2;tx+=$10}
 FILENAME=="/proc/loadavg" {load=$1;split($4,tasks,"/")}
 END{if(total>0 && up>0)printf "YM2 %.0f %.0f %.0f %s %s %s %.0f %.0f %s %s %.0f %.0f %.0f %s %s %s %s\n",up*100,total,idle,m[1],m[2],d[1],rx,tx,m[3],m[4],load*100,tasks[1],tasks[2],d[2],d[3],usr,host}
 ' /proc/uptime /proc/stat /proc/net/dev /proc/loadavg || exit
 sleep 3 || exit
done'''
NAMES = ("CPU", "RAM", "Disco /", "Entrada", "Saída", "Swap", "Carga 1m", "Tarefas", "Ligado", "/u01", "/u02", "Sessão")
ICONS = ("▥", "▤", "◉", "↓", "↑", "⇄", "∿", "☷", "◷", "◉", "◉", "◴")


def rate(kib):
    return f"{kib/1024:.1f} MiB/s" if kib >= 1024 else f"{kib:.1f} KiB/s"


def gb(kib):
    return f"{kib / 1048576:.2f}".rstrip("0").rstrip(".").replace(".", ",")


class Counters:
    previous = None

    def sample(self, line):
        fields = line.split()
        if len(fields) != 18 or fields[0] != "YM2":
            return
        try:
            a = list(map(int, fields[1:16]))
        except ValueError:
            return
        if any(x < (-1 if i in (3,4,5,8,9,13,14) else 0) or x > 2**64 for i, x in enumerate(a)):
            return
        ticks, total, idle, ram, used, disk, rx, tx, swap, swap_used, load, run, tasks, u01, u02 = a
        if not ram or used > ram or max(disk,u01,u02) > 100 or swap_used > swap or run > tasks or idle > total:
            return
        self.identity = fields[16]+"@"+fields[17] if all(x.isprintable() for x in fields[16:]) else ""
        old, self.previous = self.previous, a
        cpu = down = up = "…"
        if old and ticks > old[0] and total > old[1]:
            dt = (ticks-old[0])*10.24
            cpu = f"{min(100,max(0,100-100*(idle-old[2])/(total-old[1]))):.0f}%"
            down, up = rate(max(0, rx-old[6])/dt), rate(max(0, tx-old[7])/dt)
        return [cpu, "—" if used < 0 else f"{gb(used)} / {gb(ram)} GB",
                "—" if disk < 0 else f"{disk}%", down, up,
                "—" if swap_used < 0 else f"{gb(swap_used)} / {gb(swap)} GB",
                f"{load/100:.2f}", f"{run}/{tasks}",
                f"{ticks//8640000}d {ticks//360000%24}h {ticks//6000%60}m",
                "—" if u01<0 else f"{u01}%", "—" if u02<0 else f"{u02}%"]


class Monitor(tk.Frame):
    def __init__(self, parent, host, args):
        super().__init__(parent, bg="#0f2330", height=34)
        self.pack(side="bottom", fill="x")
        self.pack_propagate(False)
        from sftp_browser import SharedSSH
        self.owned = not isinstance(args,SharedSSH)
        self.shared = SharedSSH(args) if self.owned else args
        self.tmp, self.sock, self.ssh_args = self.shared.tmp, self.shared.sock, self.shared.ssh_args
        self.probe = [*self.shared.slave,self.shared.dest,COMMAND]
        self.original_host=host
        self.server = tk.Label(self, bg=self["bg"], fg="#4adbef", text="● "+host, anchor="w")
        self.server.pack(side="left", padx=5)
        self.canvas = tk.Canvas(self, bg=self["bg"], highlightthickness=0)
        for sign, step in (("›", 1), ("‹", -1)):
            arrow = tk.Label(self, text=sign, font=("Helvetica", 16), fg="#4adbef",
                             bg=self["bg"], cursor="hand2", width=2)
            arrow.pack(side="right")
            arrow.bind("<Button-1>", lambda e, d=step: self.turn(d))
        self.canvas.pack(fill="both", expand=True)
        self.counters = Counters()
        self.data = self.proc = self.started = self.last = None
        self.page, self.pages, self.buf = 0, 1, b""
        self.closed = False
        self.status = "Conectando…"
        self.bind("<Configure>", self.resize)
        self.job = self.after(200, self.poll)

    def resize(self, event):
        self.server.configure(width=max(7, min(26, event.width//32)))
        self.draw()

    def turn(self, step):
        self.page = (self.page + step) % self.pages
        self.draw()

    def draw(self):
        self.server.configure(text="● "+(getattr(self.counters,"identity",None) or self.original_host if self.data else self.original_host))
        c = self.canvas
        c.delete("all")
        if not self.data:
            c.create_text(4, 17, text=self.status, fill="#d4e6ec", anchor="w")
            return
        elapsed = int(time.monotonic()-self.started)
        values = self.data + [f"{elapsed//3600:02}:{elapsed//60%60:02}:{elapsed%60:02}"]
        groups, x = [[]], 0
        for icon, name, value in zip(ICONS, NAMES, values):
            color = "#4adbef"
            if value.endswith("%"):
                n = int(value[:-1])
                color = "#ff8578" if n >= 90 else "#ffd166" if n >= 75 else color
            item = c.create_text(0, 17, text=f"{icon}  {name} {value}", anchor="w", fill=color)
            w = c.bbox(item)[2]+20
            if x and x+w > c.winfo_width():
                groups.append([])
                x = 0
            groups[-1].append((item, x+5))
            x += w
        self.pages = len(groups)
        self.page %= self.pages
        for i, group in enumerate(groups):
            for item, pos in group:
                if i == self.page:
                    c.coords(item, pos, 17)
                else:
                    c.delete(item)

    def poll(self):
        now = time.monotonic()
        try:
            if self.started is None and os.path.exists(self.sock):
                self.started = now
                self.status = "Aguardando dados…"
                self.proc = subprocess.Popen(self.probe, stdin=subprocess.DEVNULL,
                    stdout=subprocess.PIPE, stderr=subprocess.DEVNULL)
                os.set_blocking(self.proc.stdout.fileno(), False)
            if self.proc:
                try:
                    chunk = os.read(self.proc.stdout.fileno(), 4096)
                except BlockingIOError:
                    chunk = None
                if chunk:
                    self.buf += chunk
                    while b"\n" in self.buf:
                        line, self.buf = self.buf.split(b"\n", 1)
                        values = self.counters.sample(line.decode("ascii", "replace"))
                        if values:
                            self.last, self.data = now, values
                    self.buf = self.buf[-512:]
                if chunk == b"" or now-(self.last or self.started) > 12:
                    self.status, self.data = "Métricas indisponíveis", None
                    if chunk == b"":
                        self.proc.wait(timeout=0.1)
                        self.proc.stdout.close()
                        self.proc = None
        except (OSError, subprocess.TimeoutExpired):
            self.status, self.data = "Métricas indisponíveis", None
        if self.status == "Métricas indisponíveis" and not getattr(self, "reported", False):
            event("monitor_unavailable")
            self.reported = True
        if self.data:
            self.reported = False
        self.draw()
        self.job = self.after(750, self.poll)

    def stop(self):
        if self.closed:
            return
        self.closed = True
        self.after_cancel(self.job)
        if self.proc:
            if self.proc.poll() is None:
                self.proc.terminate()
                try:
                    self.proc.wait(timeout=1)
                except subprocess.TimeoutExpired:
                    self.proc.kill()
                    self.proc.wait()
            self.proc.stdout.close()
        if self.owned:
            self.tmp.cleanup()
        if self.winfo_exists():
            self.status, self.data = "Sessão encerrada", None
            self.draw()
