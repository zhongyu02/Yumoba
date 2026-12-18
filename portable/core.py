"""Yumoba portable. Cofre independente do DPAPI do Windows."""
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

VERSION = "5.8.0"
MAGIC = b"YMP1"
TYPES = ("SSH", "SFTP", "RDP", "Local", "Remoto", "SOCKS5")


def location():
    if sys.platform == "darwin":
        base = Path.home() / "Library/Application Support"
    else:
        base = Path.home() / ".local/share"
    return base / "Yumoba" / ("v" + VERSION[0]) / "profiles.ymp"


class Vault:
    def __init__(self, path, password):
        self.path = Path(path)
        self.backup = self.path.with_suffix(".bak")
        if not self.path.exists() and self.backup.exists():
            raise ValueError("Base ausente. Preserve o backup e restaure uma cópia.")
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
            self.replace(self.backup, current or data)
            self.replace(self.path, data)
            self.items, self.previous = items, data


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
    server, number = host(p["host"]), port(p["port"])
    if kind not in TYPES or not p["name"].strip():
        raise ValueError("Informe nome e protocolo.")
    if kind == "RDP":
        if not user or any(ord(c) < 32 for c in user) or any(c in user for c in ",/"):
            raise ValueError("Informe um usuário RDP válido.")
        return ["rdp", f"/v:{server}:{number}", "/u:" + user, "/from-stdin:force",
                "+clipboard" if p.get("clipboard") else "-clipboard",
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
