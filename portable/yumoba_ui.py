"""Dialogs and local file picker with Yumoba's own dark chrome."""
import os
from pathlib import Path
import tkinter as tk
from tkinter import ttk

BG="#151e2b"
PANEL="#233247"
TEXT="#e0edf5"
ACCENT="#66e5c2"


FAMILY="Open Sans"
DELTA=0

def font(size, weight="normal"):
    return (FAMILY, size+DELTA, weight)


def _window(parent,title,width=480,height=190):
    parent=parent.winfo_toplevel()
    win=tk.Toplevel(parent,bg=BG)
    win.overrideredirect(True)
    win.transient(parent)
    win.geometry(f"{width}x{height}")
    bar=tk.Frame(win,bg="#090d12",height=36)
    bar.pack(fill="x")
    source=Path(__file__).resolve().parent
    assets=next((p for p in (source/"Assets",source.parent/"Assets") if p.is_dir()),source/"Assets")
    logo_path=assets/"Yumoba-logo.png"
    if logo_path.exists():
        logo=tk.PhotoImage(file=str(logo_path))
        logo=logo.subsample(max(1,logo.width()//24),max(1,logo.height()//24))
        mark=tk.Label(bar,image=logo,bg="#090d12")
        mark.image=logo
        mark.pack(side="left",padx=(8,5),pady=4)
    tk.Label(bar,text="YUMOBA  /  "+title.upper(),bg="#090d12",fg=TEXT,
             font=font(10, "bold")).pack(side="left",fill="x",expand=True)
    tk.Button(bar,text="×",command=win.destroy,bg="#090d12",fg=TEXT,
              activebackground="#b2313b",activeforeground="white",bd=0,
              font=font(15),width=4,cursor="hand2").pack(side="right",fill="y")
    drag={}
    def start(event):
        drag["x"]=event.x_root-win.winfo_x();drag["y"]=event.y_root-win.winfo_y()
    def move(event):
        win.geometry(f"+{event.x_root-drag.get('x',0)}+{event.y_root-drag.get('y',0)}")
    for child in (bar,*bar.winfo_children()):
        child.bind("<ButtonPress-1>",start);child.bind("<B1-Motion>",move)
    body=tk.Frame(win,bg=BG,padx=18,pady=14)
    body.pack(fill="both",expand=True)
    win.update_idletasks()
    if parent.winfo_viewable():
        x=parent.winfo_rootx()+(parent.winfo_width()-width)//2
        y=parent.winfo_rooty()+(parent.winfo_height()-height)//2
    else:
        x=(win.winfo_screenwidth()-width)//2;y=(win.winfo_screenheight()-height)//2
    win.geometry(f"{width}x{height}+{max(0,x)}+{max(0,y)}")
    win.grab_set()
    return win,body


def ask(parent,title,prompt,kind="yesno",initial="",mask=None):
    height=220 if kind=="string" else 175
    win,body=_window(parent,title,500,height)
    value=[None]
    label=tk.Label(body,text=prompt,bg=BG,fg=TEXT,justify="left",anchor="w",
                   wraplength=455,font=font(11))
    label.pack(fill="x",pady=(0,12))
    entry=None
    if kind=="string":
        entry=ttk.Entry(body,show=mask or "")
        entry.pack(fill="x",pady=(0,10));entry.insert(0,initial or "");entry.focus_set()
    row=tk.Frame(body,bg=BG);row.pack(side="bottom",fill="x")
    def finish(result):
        value[0]=result;win.destroy()
    if kind=="string":
        choices=[("Cancelar",None),("Continuar","")]
    elif kind=="yesnocancel":
        choices=[("Cancelar",None),("Não",False),("Sim",True)]
    else:
        choices=[("Não",False),("Sim",True)]
    for label_text,result in choices:
        def click(r=result):
            finish(entry.get() if kind=="string" and r=="" else r)
        tk.Button(row,text=label_text,command=click,bg=PANEL,fg=TEXT,
                  activebackground="#13665e",activeforeground="white",bd=0,
                  font=font(10, "bold"),padx=16,pady=7,cursor="hand2").pack(side="right",padx=(7,0))
    if entry is not None:
        entry.bind("<Return>",lambda _e:finish(entry.get()))
    win.bind("<Escape>",lambda _e:finish(None))
    win.protocol("WM_DELETE_WINDOW",lambda:finish(None))
    win.wait_window()
    return value[0]


def askyesno(title,message,parent=None):
    return bool(ask(parent or tk._default_root,title,message,"yesno"))


def askyesnocancel(title,message,parent=None):
    return ask(parent or tk._default_root,title,message,"yesnocancel")


def askstring(title,prompt,parent=None,initialvalue=None,show=None):
    return ask(parent or tk._default_root,title,prompt,"string",initialvalue or "",show)


def _notice(title,message,parent=None):
    win,body=_window(parent or tk._default_root,title,500,180)
    tk.Label(body,text=message,bg=BG,fg=TEXT,justify="left",anchor="w",
             wraplength=455,font=font(11)).pack(fill="both",expand=True)
    tk.Button(body,text="OK",command=win.destroy,bg="#13665e",fg="white",
              activebackground="#167d72",bd=0,font=font(10, "bold"),
              padx=22,pady=7,cursor="hand2").pack(side="right")
    win.bind("<Return>",lambda _e:win.destroy());win.bind("<Escape>",lambda _e:win.destroy())
    win.wait_window()


def showerror(title,message,parent=None):
    _notice(title,message,parent)


def showwarning(title,message,parent=None):
    _notice(title,message,parent)


def showinfo(title,message,parent=None):
    _notice(title,message,parent)


def pick_file(parent,save=False,initialfile=""):
    current=Path.home()
    selection=[None]
    win,body=_window(parent,"Salvar arquivo" if save else "Abrir arquivo",640,460)
    path=tk.StringVar(value=str(current))
    filename=tk.StringVar(value=initialfile or "")
    ttk.Label(body,text="Pasta",foreground=ACCENT).pack(anchor="w")
    row=tk.Frame(body,bg=BG);row.pack(fill="x",pady=4)
    location=ttk.Entry(row,textvariable=path);location.pack(side="left",fill="x",expand=True)
    listing=tk.Listbox(body,bg=PANEL,fg=TEXT,selectbackground="#13665e",selectforeground="white",
                       relief="flat",highlightthickness=0,font=font(10),activestyle="none")
    listing.pack(fill="both",expand=True,pady=5)
    files=[]
    def refresh(_event=None):
        nonlocal current
        try:current=Path(path.get()).expanduser().resolve()
        except (OSError,ValueError):return
        if not current.is_dir():return
        path.set(str(current));listing.delete(0,"end");files.clear()
        listing.insert("end","..");files.append(current.parent)
        try:items=sorted(current.iterdir(),key=lambda p:(not p.is_dir(),p.name.casefold()))
        except OSError:return
        for item in items[:2000]:
            try:listing.insert("end",("▸  " if item.is_dir() else "   ")+item.name);files.append(item)
            except OSError:continue
    refresh()
    location.bind("<Return>",refresh)
    def chosen(_event=None):
        ids=listing.curselection()
        if not ids:return
        item=files[ids[0]]
        if item.is_dir():path.set(str(item));refresh();return
        filename.set(item.name)
        if not save:accept(item)
    listing.bind("<Double-1>",chosen)
    ttk.Label(body,text="Nome do arquivo",foreground=ACCENT).pack(anchor="w")
    entry=ttk.Entry(body,textvariable=filename);entry.pack(fill="x",pady=4)
    buttons=tk.Frame(body,bg=BG);buttons.pack(fill="x",pady=(7,0))
    def accept(item=None):
        if item is None:
            name=filename.get().strip()
            if not name:return
            item=current/name
        if save and item.exists() and item.is_dir():return
        selection[0]=str(item);win.destroy()
    tk.Button(buttons,text="Cancelar",command=win.destroy,bg=PANEL,fg=TEXT,bd=0,
              font=font(10, "bold"),padx=15,pady=6).pack(side="right",padx=4)
    tk.Button(buttons,text="Salvar" if save else "Abrir",command=accept,bg="#13665e",fg="white",bd=0,
              font=font(10, "bold"),padx=16,pady=6).pack(side="right",padx=4)
    win.bind("<Escape>",lambda _e:win.destroy())
    win.wait_window()
    return selection[0]
