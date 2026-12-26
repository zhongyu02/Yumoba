"""Empacotamento sem baixar dependências. Requer Python 3.11+."""
import io
import os
from pathlib import Path
import plistlib
import re
import subprocess
import sys
import tarfile
import zipfile

BASE = Path(__file__).resolve().parent
ASSET_BASE = next((p for p in (BASE/"Assets",BASE.parent/"Assets") if p.is_dir()),BASE/"Assets")
VERSION = re.search(r'^VERSION = "([0-9.]+)"$', (BASE/"core.py").read_text(encoding="utf-8"), re.M).group(1)
OUT = BASE / "dist"
OUT.mkdir(exist_ok=True)
FILES = {name: (BASE/name).read_bytes() for name in
         ("core.py", "diagnostics.py", "monitor.py", "sftp_browser.py", "terminal.py", "yumoba.py", "yumoba_ui.py",
          "requirements.txt", "README.md")}
FILES.update({"Assets/"+p.name:p.read_bytes() for p in ASSET_BASE.iterdir() if p.is_file() and
              (re.fullmatch(r"Icon-[a-z0-9-]+\.png",p.name) or p.name in {
               "Yumoba-logo.png","Yumoba-logo.icns","Bootstrap-Icons-LICENSE.txt",
               "Tux-attribution.txt","OpenSans-Regular.ttf","OpenSans-Bold.ttf",
               "OpenSans-OFL.txt","JetBrainsMono.ttf","JetBrainsMono-OFL.txt"})})
DESKTOP = b"""[Desktop Entry]
Name=Yumoba
Type=Application
Exec=yumoba
Icon=yumoba
Terminal=false
Categories=Network;RemoteAccess;
"""
ICON = b"""<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 128 128">
<rect x="3" y="3" width="122" height="122" rx="27" fill="#080b10"/>
<rect x="18" y="22" width="92" height="84" rx="13" fill="none" stroke="#00dfe5" stroke-width="8"/>
<circle cx="33" cy="37" r="4.5" fill="#00dfe5"/><circle cx="48" cy="37" r="4.5" fill="#00dfe5"/>
<circle cx="63" cy="37" r="4.5" fill="#00dfe5"/>
<path d="M43 52h14l7 12 7-12h14L70 75v17H58V75zM32 86l9 5-9 5m15 0h10" fill="#00dfe5"/>
</svg>"""


def archive(files):
    out = io.BytesIO()
    with tarfile.open(fileobj=out, mode="w:xz", format=tarfile.GNU_FORMAT) as tar:
        for path, (data, mode) in files.items():
            info = tarfile.TarInfo("./"+path)
            info.mode, info.size = mode, len(data)
            tar.addfile(info, io.BytesIO(data))
    return out.getvalue()


def deb():
    control = f"""Package: yumoba{VERSION[0]}
Version: {VERSION}-1
Architecture: all
Section: net
Priority: optional
Maintainer: Yumoba <maintainer@example.invalid>
Depends: python3 (>= 3.11), python3-tk, python3-cryptography, python3-pyte, openssh-client
Recommends: freerdp3-x11
Conflicts: yumoba{5 if VERSION[0]=='6' else 6}
Description: Gerenciador de conexoes SSH, RDP e tuneis
"""
    tree = {"usr/share/yumoba/"+n: (data, 0o644) for n, data in FILES.items()}
    tree["usr/bin/yumoba"] = (b'#!/bin/sh\nexec /usr/bin/python3 -Es /usr/share/yumoba/yumoba.py\n', 0o755)
    tree["usr/share/applications/yumoba.desktop"] = (DESKTOP, 0o644)
    tree["usr/share/icons/hicolor/scalable/apps/yumoba.svg"] = (ICON, 0o644)
    tree["usr/share/icons/hicolor/256x256/apps/yumoba.png"] = (FILES["Assets/Yumoba-logo.png"],0o644)
    path = OUT/f"yumoba_{VERSION}_all.deb"
    with path.open("wb") as out:
        out.write(b"!<arch>\n")
        for name, data in [("debian-binary", b"2.0\n"), ("control.tar.xz", archive({"control": (control.encode(), 0o644)})),
                           ("data.tar.xz", archive(tree))]:
            out.write(f"{name+'/':<16}{0:<12}{0:<6}{0:<6}{100644:<8}{len(data):<10}\x60\n".encode())
            out.write(data)
            if len(data)%2:
                out.write(b"\n")
    with path.open("rb") as check:
        assert check.read(8) == b"!<arch>\n"
        for expected in ("debian-binary", "control.tar.xz", "data.tar.xz"):
            header = check.read(60)
            assert header[:16].strip().rstrip(b"/").decode() == expected
            data = check.read(int(header[48:58]))
            if expected.endswith("xz"):
                with tarfile.open(fileobj=io.BytesIO(data)) as tar:
                    for member in tar:
                        assert len(tar.extractfile(member).read()) == member.size
            check.read(len(data)%2)
    print(path.name)


def mac():
    launcher = r"""#!/bin/sh
set -eu
umask 077
export PATH="/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin"
RES="$(dirname "$0")/../Resources"
DIR="$HOME/Library/Application Support/Yumoba/runtime-@VERSION@"
PY="$DIR/bin/python3"
fail() {
  /usr/bin/osascript -e 'display alert "Yumoba" message "Confira o Python 3.11+ com Tk, a rede e as dependências. Consulte o manual de instalação."'
  exit 1
}
if ! [ -x "$PY" ] || ! "$PY" -I -c 'import tkinter, pyte, cryptography'; then
  /usr/bin/osascript -e 'display dialog "Preparar o Yumoba? A instalação cria um ambiente Python na sua conta e baixa pyte, cryptography e dependências via pip." buttons {"Cancelar","Instalar"} default button "Instalar" cancel button "Cancelar"' || exit 0
  python3 -I -c 'import sys,tkinter; sys.exit(sys.version_info < (3,11))' || fail
  python3 -I -m venv "$DIR" || fail
  "$PY" -I -m pip --isolated install --only-binary=:all: -r "$RES/requirements.txt" || fail
  "$PY" -I -c 'import tkinter,pyte,cryptography' || fail
fi
exec "$PY" -Es "$RES/yumoba.py"
""".replace("@VERSION@",VERSION).encode()
    info = plistlib.dumps(dict(CFBundleName="Yumoba", CFBundleExecutable="Yumoba",
        CFBundleIdentifier="org.yumoba.desktop", CFBundlePackageType="APPL",
        CFBundleIconFile="Assets/Yumoba-logo.icns",CFBundleShortVersionString=VERSION, CFBundleVersion=VERSION))
    bundle = {"Yumoba.app/Contents/Resources/"+n: (b, 0o644) for n,b in FILES.items()}
    bundle["Yumoba.app/Contents/Info.plist"] = info, 0o644
    bundle["Yumoba.app/Contents/MacOS/Yumoba"] = launcher, 0o755
    path = OUT/f"Yumoba-{VERSION}-macOS.zip"
    with zipfile.ZipFile(path,"w") as z:
        for name,(data,mode) in bundle.items():
            item = zipfile.ZipInfo(name)
            item.create_system = 3
            item.external_attr = (0o100000 | mode) << 16
            z.writestr(item, data)
    with zipfile.ZipFile(path) as z:
        assert z.testzip() is None
        assert all(n.startswith("Yumoba.app/") for n in z.namelist())
        assert plistlib.loads(z.read("Yumoba.app/Contents/Info.plist"))["CFBundleVersion"] == VERSION
        assert (z.getinfo("Yumoba.app/Contents/MacOS/Yumoba").external_attr >> 16) & 0o111
    print(path.name)


def appimage():
    import tempfile
    with tempfile.TemporaryDirectory(dir=OUT) as tmp:
        root = Path(tmp)
        for name, data in FILES.items():
            (root/name).write_bytes(data)
        (root/"yumoba.desktop").write_bytes(DESKTOP)
        (root/"yumoba.svg").write_bytes(ICON)
        runner = root/"AppRun"
        runner.write_bytes(b'#!/bin/sh\nexec /usr/bin/python3 -Es "$APPDIR/yumoba.py"\n')
        runner.chmod(0o755)
        subprocess.run(["appimagetool", tmp, str(OUT/f"Yumoba-{VERSION}-{os.uname().machine}.AppImage")], check=True)


if __name__ == "__main__":
    deb()
    mac()
    if "--appimage" in sys.argv:
        appimage()
