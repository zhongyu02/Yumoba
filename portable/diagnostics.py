"""Local diagnostic records. Never pass server output, command lines or credentials."""
from datetime import datetime, timezone
from pathlib import Path
import os, re, sys, time, threading
from collections import deque

LIMIT=30*1024*1024
DEBUG=False
CODES={
    'start':('Sistema','Info'), 'stop':('Sistema','Info'), 'profiles_saved':('Sistema','Info'),
    'monitor_unavailable':('SSH','Aviso'), 'ssh_open':('SSH','Info'), 'ssh_closed':('SSH','Info'),
    'ssh_idle':('SSH','Aviso'), 'ssh_retry':('SSH','Info'), 'ssh_error':('SSH','Erro'),
    'rdp_open':('RDP','Info'), 'rdp_closed':('RDP','Info'), 'rdp_error':('RDP','Erro'),
    'upload':('SFTP','Info'),'download':('SFTP','Info'),'sftp_error':('SFTP','Erro'),
    'unlock_failed':('Segurança','Erro'), 'exception':('Aplicação','Erro'),
    'sample':('Desempenho','Info'),'ui_delay':('Desempenho','Aviso'),'listing':('SFTP','Debug')}
LOCK=threading.Lock()
NAME=re.compile(r'(?:Sistema|SSH|RDP|SFTP|Segurança|Aplicação|Desempenho)-[0-9]{8}-[0-9]{4,}\.log')
_last=None
revision=0

def event(code,folder=None,host=None,metrics=None):
    global _last, revision
    if code not in CODES:
        return
    kind,level=CODES[code]
    if level=='Debug' and not DEBUG:
        return
    from core import location
    logs=(folder or location().parent)/'logs'
    host=host if isinstance(host,str) and re.fullmatch(r'[a-zA-Z0-9_.:\[\]-]{1,253}',host) else '-'
    now=datetime.now(timezone.utc)
    if code=='sample' and metrics:
        code='CPU %.1f%% RAM %.1f MiB (pico)'%metrics
    line=f'{now.isoformat()}\t{kind}\t{level}\t{host}\t{code}\n'.encode()
    try:
        with LOCK:
            if logs.is_symlink():
                return
            logs.mkdir(parents=True,mode=0o700 if os.name=="posix" else 0o750,exist_ok=True)
            if _last!=(logs,now.date()):
                for file in logs.glob('*.log'):
                    if NAME.fullmatch(file.name) and not file.is_symlink() and file.stat().st_mtime<time.time()-30*86400:
                        file.unlink()
                _last=(logs,now.date())
            part=1
            while True:
                path=logs/f'{kind}-{now:%Y%m%d}-{part:04d}.log'
                if path.is_symlink():
                    return
                fd=os.open(path,os.O_WRONLY|os.O_APPEND|os.O_CREAT|getattr(os,'O_NOFOLLOW',0),0o600)
                with os.fdopen(fd,'ab',buffering=0) as stream:
                    if os.name=='posix':
                        import fcntl
                        fcntl.flock(fd,fcntl.LOCK_EX)
                    if os.fstat(fd).st_size+len(line)<=LIMIT:
                        stream.write(line)
                        revision+=1
                        return
                part+=1
    except OSError:
        pass

def watch(root):
    event('start')
    prev=root.report_callback_exception
    def report(*args):
        event('exception')
        prev(*args)
    root.report_callback_exception=report
    last=time.monotonic()
    sampled=last
    cpu=time.process_time()
    def tick():
        nonlocal last,sampled,cpu
        now=time.monotonic()
        if now-last>=6:
            event('ui_delay')
        last=now
        if now-sampled>=(5 if DEBUG else 60) and os.name=='posix':
            import resource
            usage=resource.getrusage(resource.RUSAGE_SELF)
            used=time.process_time()
            event('sample',metrics=(100*(used-cpu)/(now-sampled)/(os.cpu_count() or 1),usage.ru_maxrss/(1048576 if sys.platform=='darwin' else 1024)))
            sampled,cpu=now,used
        root.after(1000,tick)
    tick()

def read(logs,day,kind,level,host):
    rows=deque(maxlen=2000)
    for file in sorted((f for f in logs.glob('*.log') if NAME.fullmatch(f.name) and not f.is_symlink()),key=lambda f:f.stat().st_mtime):
        with file.open(encoding='utf8',errors='replace') as stream:
            for line in stream:
                fields=line.rstrip().split('\t')
                if len(fields)!=5:
                    continue
                stamp,c,l,h,msg=fields
                try:
                    local=datetime.fromisoformat(stamp).astimezone()
                except ValueError:
                    continue
                if local.strftime('%Y-%m-%d')==day and kind in ('*',c) and level in ('*',l) and host.lower() in h.lower():
                    rows.append((local.strftime('%H:%M:%S.%f')[:-3],c,l,h,msg))
    return sorted(rows,reverse=True)

def viewer(root):
    import tkinter as tk
    from tkinter import ttk,filedialog,messagebox
    from core import location
    import queue
    win=tk.Toplevel(root)
    win.title('Yumoba • Central de logs')
    top=ttk.Frame(win);top.pack(fill='x',pady=8)
    day=tk.StringVar(value=datetime.now().strftime('%Y-%m-%d'))
    host=tk.StringVar()
    ttk.Label(top,text='Data').pack(side='left')
    ttk.Entry(top,textvariable=day,width=12).pack(side='left')
    def options(values):
        box=ttk.Combobox(top,values=['*']+sorted(values),state='readonly',width=14)
        box.current(0);box.pack(side='left',padx=5)
        return box
    cat=options({x[0] for x in CODES.values()})
    severity=options({x[1] for x in CODES.values()})
    ttk.Label(top,text='Servidor').pack(side='left')
    ttk.Entry(top,textvariable=host,width=22).pack(side='left')
    debug=tk.BooleanVar(value=DEBUG)
    def change():
        global DEBUG
        DEBUG=debug.get()
    ttk.Checkbutton(top,text='Debug',variable=debug,command=change).pack(side='left')
    cols=['Horário','Categoria','Nível','Servidor','Evento']
    grid=ttk.Treeview(win,columns=cols,show='headings',height=16)
    for col,width in zip(cols,[122,122,90,200,285]):
        grid.column(col,width=width);grid.heading(col,text=col)
    scroll=ttk.Scrollbar(win,command=grid.yview)
    grid.configure(yscrollcommand=scroll.set)
    def export():
        path=filedialog.asksaveasfilename(parent=win,defaultextension='.txt')
        if path:
            with open(path,'w',encoding='utf8') as out:
                for item in grid.get_children():
                    row=list(grid.item(item,'values'));row[3]='-'
                    out.write('\t'.join(row)+'\n')
    ttk.Button(win,text='Exportar sem endereços',command=export).pack(side='bottom')
    scroll.pack(side='right',fill='y');grid.pack(fill='both',expand=True)
    q=queue.Queue();active=False;previous=None
    def fetch(key):
        try:
            q.put((key,read(location().parent/'logs',*key[1:])))
        except OSError:
            q.put((key,None))
    def update():
        nonlocal active,previous
        key=(revision,day.get(),cat.get(),severity.get(),host.get())
        if not q.empty():
            previous,result=q.get();active=False
            if previous==key:
                grid.delete(*grid.get_children())
                if result is None:
                    messagebox.showerror('Logs','Falha ao abrir os registros.',parent=win)
                for row in result or []:
                    grid.insert('','end',values=row)
        if not active and previous!=key:
            active=True
            threading.Thread(target=fetch,args=(key,),daemon=True).start()
        win.after(700,update)
    update()
