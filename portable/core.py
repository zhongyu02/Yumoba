"""Yumoba portable. Cofre independente do DPAPI do Windows."""
from datetime import datetime, timezone
import ipaddress
import json
import os
import re
import shutil
import sys
import tempfile
from pathlib import Path

from cryptography.hazmat.primitives.ciphers.aead import AESGCM
from cryptography.hazmat.primitives.kdf.scrypt import Scrypt

VERSION = "6.13.8"
MAGIC = b"YMP1"
TYPES = ("SSH", "SFTP", "RDP", "Local", "Remoto", "SOCKS5")


def location():
    if sys.platform == "darwin":
        base = Path.home() / "Library/Application Support"
    else:
        base = Path.home() / ".local/share"
    return base / "Yumoba" / ("v" + VERSION[0]) / "profiles.ymp"


def event(code, folder=None):
    """Only fixed codes and UTC timestamps are written."""
    from datetime import datetime, timezone
    if code not in {"profiles_saved", "monitor_unavailable", "rdp_error", "unlock_failed"}:
        return
    try:
        folder = folder or location().parent
        folder.mkdir(parents=True, mode=0o700, exist_ok=True)
        log = folder / "events.log"
        if log.is_symlink():
            return
        if log.exists() and log.stat().st_size >= 131072:
            os.replace(log, folder / "events.log.1")
        flags = os.O_APPEND | os.O_CREAT | os.O_WRONLY | getattr(os, "O_NOFOLLOW", 0)
        with os.fdopen(os.open(log, flags, 0o600), "a", encoding="utf8") as f:
            f.write(f"{datetime.now(timezone.utc).isoformat()} {code}\n")
    except OSError:
        return


def monitor_allowed(profile):
    return profile.get("type") == "SSH" and profile.get("monitor", True) is True


class Vault:
    def __init__(self, path, password):
        self.path = Path(path)
        self.backup = self.path.with_suffix(".bak")
        if not self.path.exists() and self.backup.exists():
            raise ValueError("Base ausente. Preserve o backup e restaure uma cópia.")
        if self.path.is_symlink() or self.path.with_suffix(".lock").is_symlink():
            raise ValueError("Use arquivos locais de perfil sem links simbólicos.")
        if self.path.exists() and self.path.stat().st_size > 32 * 1024 * 1024:
            raise ValueError("Arquivo de perfis acima de 32 MiB.")
        self.previous = self.path.read_bytes() if self.path.exists() else None
        if self.previous is None and len(password.strip()) < 12:
            raise ValueError("Use pelo menos 12 caracteres.")
        if self.previous is not None and (len(self.previous) < 48 or not self.previous.startswith(MAGIC)):
            raise ValueError("Formato de cofre inválido.")
        self.header = self.previous[:20] if self.previous else MAGIC + os.urandom(16)
        self.aes = AESGCM(Scrypt(salt=self.header[4:], length=32, n=2**17, r=8, p=1).derive(password.encode()))
        self.items = self.decode(self.previous) if self.previous else []

    def decode(self, data):
        return json.loads(self.aes.decrypt(data[20:32], data[32:], self.header))

    @staticmethod
    def replace(path, data):
        fd, tmp = tempfile.mkstemp(dir=path.parent)
        try:
            with os.fdopen(fd, "wb") as stream:
                stream.write(data)
                stream.flush()
                os.fsync(stream.fileno())
            os.replace(tmp, path)
        finally:
            Path(tmp).unlink(missing_ok=True)

    def save(self, items):
        self.path.parent.mkdir(parents=True, mode=0o700, exist_ok=True)
        nonce = os.urandom(12)
        data = self.header + nonce + self.aes.encrypt(nonce, json.dumps(items).encode(), self.header)
        if self.decode(data) != items:
            raise ValueError("Falha ao validar a gravação.")
        with self.path.with_suffix(".lock").open("a+b") as lock:
            if os.name == "posix":
                import fcntl
                fcntl.flock(lock, fcntl.LOCK_EX)
            current = self.path.read_bytes() if self.path.exists() else None
            if current != self.previous:
                raise ValueError("O cofre mudou. Feche e abra novamente.")
            if len(data) > 32 * 1024 * 1024:
                raise ValueError("Arquivo de perfis acima de 32 MiB.")
            if self.backup.exists():
                previous_backup = self.backup.read_bytes()
                self.decode(previous_backup)
                stamp = datetime.now(timezone.utc).strftime("%Y%m%d%H%M%S%f")
                history = self.path.with_name(self.path.name + ".history." + stamp + ".bak")
                self.replace(history, previous_backup)
                archives = sorted(self.path.parent.glob(self.path.name + ".history.*.bak"), key=lambda p: p.stat().st_mtime_ns, reverse=True)
                for archive in archives[10:]:
                    archive.unlink()
            self.replace(self.backup, current or data)
            self.replace(self.path, data)
            self.items, self.previous = items, data
            event("profiles_saved", self.path.parent)


def host(value):
    try:
        ip = ipaddress.ip_address(value)
    except ValueError:
        if not re.fullmatch(r"[a-zA-Z0-9][a-zA-Z0-9_.-]{0,252}", value):
            raise ValueError("Servidor inválido.") from None
        return value
    if "%" in value:
        raise ValueError("Use IP sem identificador de interface.")
    return f"[{ip}]" if ip.version == 6 else str(ip)


def port(value):
    if not re.fullmatch(r"[0-9]{1,5}", str(value)) or not 1 <= int(value) <= 65535:
        raise ValueError("A porta precisa estar entre 1 e 65535.")
    return str(int(value))


def command(p, full=False):
    kind, user = p["type"], p["user"]
    for key in ("name", "host", "user", "target", "key"):
        value = p.get(key, "")
        if not isinstance(value, str) or len(value) > (4096 if key == "key" else 512) or any(ord(c) < 32 or 127 <= ord(c) <= 159 for c in value):
            raise ValueError("Campo inválido, longo demais ou com caracteres de controle.")
    server, number = host(p["host"]), port(p["port"])
    if kind not in TYPES or not p["name"].strip():
        raise ValueError("Informe nome e protocolo.")
    if kind == "RDP":
        if not user or any(ord(c) < 32 for c in user) or any(c in user for c in ",/"):
            raise ValueError("Informe um usuário RDP válido.")
        return ["rdp", f"/v:{server}:{number}", "/u:" + user, "/from-stdin:force",
                "/clipboard:direction-to:all,files-to:off" if p.get("clipboard") else "-clipboard",
                "/cert:deny", "/f" if full else "/dynamic-resolution"]
    if user and not re.fullmatch(r"[a-zA-Z0-9_.][a-zA-Z0-9_.-]*", user):
        raise ValueError("Usuário SSH inválido.")
    ftp = kind == "SFTP"
    args = ["sftp" if ftp else "ssh", "-P" if ftp else "-p", number,
            "-oStrictHostKeyChecking=ask", "-oServerAliveInterval=30"]
    if p.get("key"):
        key = Path(p["key"]).expanduser()
        if not key.is_absolute() or not key.is_file():
            raise ValueError("Confira o caminho da chave privada.")
        args.extend(["-i", str(key)])
    if kind in ("Local", "Remoto", "SOCKS5") or (kind == "SSH" and p.get("listen")):
        args.append("-oExitOnForwardFailure=yes")
        if kind != "SSH":
            args.append("-N")
        spec = "127.0.0.1:" + port(p["listen"])
        if kind != "SOCKS5":
            spec += ":" + host(p["target"]) + ":" + port(p["to"])
        args.extend([{"Remoto": "-R", "SOCKS5": "-D"}.get(kind, "-L"), spec])
    args.append((user + "@" if user else "") + (server if ftp else server.strip("[]")))
    return args



def jump_profile(line, source):
    match = re.fullmatch(r"ssh\s+(?:(-X)\s+)?(?:-p\s*([0-9]{1,5})\s+)?(?:([\w.-]+)@)?([\w.-]+|\[[0-9a-fA-F:]+\])", line.strip(), re.ASCII)
    if not match:
        raise ValueError("Use ssh [-X] [-p porta] usuario@destino")
    x11, number, user, target = match.groups()
    command(source)
    if source["type"] != "SSH" or len(source.get("hops", [])) >= 7:
        raise ValueError("Gateway SSH indisponível ou limite de saltos atingido.")
    via = (source["user"] + "@" if source["user"] else "") + host(source["host"]) + ":" + port(source["port"])
    target = target.strip("[]")
    dest = dict(type="SSH", user=user or source["user"], name=target, host=target, port=number or "22",
                monitor=source.get("monitor", True), browser=source.get("browser", True),
                hops=[*source.get("hops", []), via], x11=bool(x11))
    command(dest)
    return dest


def jump_args(dest):
    args = command(dest)
    return [args[0], "-J", ",".join(dest["hops"]), *(["-X"] if dest["x11"] else []), *args[1:]]

def resolve(args):
    if args[0] == "rdp":
        names = ["sdl-freerdp", "sdl-freerdp3", "xfreerdp3", "xfreerdp"]
    else:
        names = [args[0]]
    for name in names:
        path = shutil.which(name, path="/usr/bin:/opt/homebrew/bin:/usr/local/bin:/bin")
        if path:
            return [path, *args[1:]]
    raise ValueError("Instale o cliente correspondente a " + " ou ".join(names))
