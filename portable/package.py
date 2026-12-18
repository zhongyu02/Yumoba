"""Empacotamento sem baixar dependências. Requer Python 3.11+."""
import io
import os
from pathlib import Path
import plistlib
import subprocess
import sys
import tarfile
import zipfile

from core import VERSION

BASE = Path(__file__).resolve().parent
OUT = BASE / "dist"
OUT.mkdir(exist_ok=True)
FILES = {name: (BASE/name).read_bytes() for name in
         ("core.py", "terminal.py", "yumoba.py", "requirements.txt", "README.md")}
DESKTOP = b"""[Desktop Entry]
Name=Yumoba
Type=Application
Exec=yumoba
Icon=yumoba
Terminal=false
Categories=Network;RemoteAccess;
"""
ICON = b"""<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 128 128">
<rect width="128" height="128" rx="27" fill="#151e2b"/>
<path d="M28 30L64 66L100 30M64 66V99" fill="none" stroke="#66e5c2" stroke-width="15" stroke-linecap="round"/>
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
    launcher = b'''#!/bin/sh
set -eu
PY="$HOME/Library/Application Support/Yumoba/runtime/bin/python3"
if [ ! -x "$PY" ]; then
  /usr/bin/osascript -e 'display alert "Yumoba" message "Execute Preparar.command antes da primeira abertura."'
  exit 1
fi
exec "$PY" -Es "$(dirname "$0")/../Resources/yumoba.py"
'''
    setup = b'''#!/bin/sh
set -eu
cd "$(dirname "$0")"
PY="$HOME/Library/Application Support/Yumoba/runtime"
python3 -c 'import sys,tkinter; assert sys.version_info >= (3,11)'
python3 -m venv "$PY"
"$PY/bin/python3" -m pip install -r Yumoba.app/Contents/Resources/requirements.txt
"$PY/bin/python3" -c 'import pyte,cryptography,tkinter'
echo "Yumoba pronto. Abra Yumoba.app."
'''
    info = plistlib.dumps(dict(CFBundleName="Yumoba", CFBundleExecutable="Yumoba",
        CFBundleIdentifier="org.yumoba.desktop", CFBundlePackageType="APPL",
        CFBundleShortVersionString=VERSION, CFBundleVersion=VERSION))
    bundle = {"Yumoba.app/Contents/Resources/"+n: (b, 0o644) for n,b in FILES.items()}
    bundle["Yumoba.app/Contents/Info.plist"] = info, 0o644
    bundle["Yumoba.app/Contents/MacOS/Yumoba"] = launcher, 0o755
    bundle["Preparar.command"] = setup, 0o755
    bundle["README.md"] = FILES["README.md"], 0o644
    path = OUT/f"Yumoba-{VERSION}-macOS.zip"
    with zipfile.ZipFile(path,"w") as z:
        for name,(data,mode) in bundle.items():
            item = zipfile.ZipInfo(name)
            item.create_system = 3
            item.external_attr = (0o100000 | mode) << 16
            z.writestr(item, data)
    with zipfile.ZipFile(path) as z:
        assert z.testzip() is None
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
