"""O PC do tester: onde está o jogo, qual placa, quanta memória, se o jogo já está aberto."""

import json
import os
import platform
import shutil
import subprocess
from pathlib import Path

JOGO_EXES = ["game_scarlett_master.exe"]
WINDOWS = os.name == "nt"


def donnie_home():
    """%DONNIE_HOME% ou %LOCALAPPDATA%\\donnie (o mesmo do launcher: Donnie.Home)."""
    h = os.environ.get("DONNIE_HOME")
    if h:
        return Path(h)
    base = os.environ.get("LOCALAPPDATA") or str(Path.home() / "AppData" / "Local")
    return Path(base) / "donnie"


def pasta_do_launcher():
    """A pasta do jogo que o Launcher do Rafa usa (settings.json dele), se houver."""
    app = os.environ.get("APPDATA")
    if not app:
        return None
    f = Path(app) / "LauncherDoRafa" / "settings.json"
    try:
        g = json.loads(f.read_text(encoding="utf-8-sig")).get("GamePath")
        return g or None
    except (OSError, ValueError):
        return None


def exe_do_jogo(pasta):
    if not pasta:
        return None
    for n in JOGO_EXES:
        p = Path(pasta) / n
        if p.is_file():
            return p
    return None


def jogo_aqui():
    """O jogo na pasta em que o ldr foi aberto (botão direito na pasta do jogo > Abrir o LDR aqui), ou None."""
    try:
        return exe_do_jogo(Path.cwd())
    except OSError:
        return None


def achar_jogo(cfg):
    """A pasta em que o ldr foi aberto vem primeiro: quem abriu o terminal na pasta do jogo quer esse jogo."""
    aqui = jogo_aqui()
    if aqui:
        return aqui
    for c in (cfg.get("jogo"), pasta_do_launcher()):
        e = exe_do_jogo(c)
        if e:
            return e
    return None


def _ps(cmd, timeout=20):
    if not WINDOWS:
        return None
    try:
        r = subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-Command", cmd], capture_output=True,
                           text=True, timeout=timeout, creationflags=0x08000000)
        return r.stdout.strip() if r.returncode == 0 else None
    except (OSError, subprocess.TimeoutExpired):
        return None


def placas():
    """[{"nome", "vram_gb"}]: no Windows pelo registro da placa (o AdapterRAM do WMI para em 4 GB)."""
    if not WINDOWS:
        return []
    out = _ps("Get-CimInstance Win32_VideoController | Select-Object Name,AdapterRAM,PNPDeviceID,DriverVersion,CurrentHorizontalResolution,CurrentVerticalResolution,CurrentRefreshRate | ConvertTo-Json -Compress")
    try:
        lst = json.loads(out) if out else []
    except ValueError:
        lst = []
    if isinstance(lst, dict):
        lst = [lst]
    res = []
    reg = _ps(r"Get-ItemProperty 'HKLM:\SYSTEM\ControlSet001\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\0*' "
              r"-ErrorAction SilentlyContinue | Select-Object DriverDesc,'HardwareInformation.qwMemorySize' | ConvertTo-Json -Compress")
    try:
        regs = json.loads(reg) if reg else []
    except ValueError:
        regs = []
    if isinstance(regs, dict):
        regs = [regs]
    mem = {r.get("DriverDesc"): r.get("HardwareInformation.qwMemorySize") for r in regs if r.get("DriverDesc")}
    for p in lst:
        nome = (p.get("Name") or "").strip()
        b = mem.get(nome) or p.get("AdapterRAM") or 0
        res.append({"nome": nome, "vram_gb": round(int(b) / 2 ** 30, 1) if b else None,
                    "driver": p.get("DriverVersion"),
                    "tela": f"{p['CurrentHorizontalResolution']}x{p['CurrentVerticalResolution']}"
                    if p.get("CurrentHorizontalResolution") else None,
                    "hz": p.get("CurrentRefreshRate")})
    return res


def placa_principal():
    ps = placas()
    for marca in ("nvidia", "amd", "radeon", "intel"):
        for p in ps:
            if marca in p["nome"].lower() and "microsoft" not in p["nome"].lower():
                return p
    return ps[0] if ps else {"nome": "", "vram_gb": None}


def tipo_placa(nome):
    n = (nome or "").lower()
    return "nvidia" if "nvidia" in n or "geforce" in n or "rtx" in n else "amd" if "amd" in n or "radeon" in n else None


def ram_gb():
    if WINDOWS:
        try:
            import ctypes

            class M(ctypes.Structure):
                _fields_ = [("l", ctypes.c_ulong), ("load", ctypes.c_ulong), ("total", ctypes.c_ulonglong),
                            ("avail", ctypes.c_ulonglong), ("pt", ctypes.c_ulonglong), ("pa", ctypes.c_ulonglong),
                            ("vt", ctypes.c_ulonglong), ("va", ctypes.c_ulonglong), ("ve", ctypes.c_ulonglong)]

            m = M()
            m.l = ctypes.sizeof(M)
            ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(m))
            return round(m.total / 2 ** 30, 1)
        except Exception:
            return None
    try:
        with open("/proc/meminfo") as f:
            return round(int(f.readline().split()[1]) / 2 ** 20, 1)
    except OSError:
        return None


def _commit_gb():
    """O limite de memória do Windows (RAM + arquivo de paginação de agora), em GB."""
    try:
        import ctypes

        class M(ctypes.Structure):
            _fields_ = [("l", ctypes.c_ulong), ("load", ctypes.c_ulong), ("total", ctypes.c_ulonglong),
                        ("avail", ctypes.c_ulonglong), ("pt", ctypes.c_ulonglong), ("pa", ctypes.c_ulonglong),
                        ("vt", ctypes.c_ulonglong), ("va", ctypes.c_ulonglong), ("ve", ctypes.c_ulonglong)]

        m = M()
        m.l = ctypes.sizeof(M)
        ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(m))
        return round(m.pt / 2 ** 30, 1)
    except Exception:
        return None


def pagefile():
    """O arquivo de paginação do Windows (memória virtual). Os forks de pouca memória mediram: em PC de 16 GB de RAM
    é o que mais evita o jogo fechar sozinho. None fora do Windows ou se o PowerShell não respondeu.

    {automatico, atual_gb, maximo_gb (None = o Windows decide), pico_gb, unidades, limite_gb (RAM + paginação)}
    """
    if not WINDOWS:
        return None
    out = _ps("$c = Get-CimInstance Win32_ComputerSystem; "
              "$u = @(Get-CimInstance Win32_PageFileUsage | Select-Object Name,AllocatedBaseSize,PeakUsage); "
              "$s = @(Get-CimInstance Win32_PageFileSetting | Select-Object Name,InitialSize,MaximumSize); "
              "@{auto=$c.AutomaticManagedPagefile; uso=$u; conf=$s} | ConvertTo-Json -Compress -Depth 4")
    if not out:
        return None
    try:
        return ler_pagefile(json.loads(out), _commit_gb())
    except (ValueError, TypeError, KeyError):
        return None


def ler_pagefile(d, limite_gb=None):
    """A resposta do PowerShell (tamanhos em MB) → GB. Separado para testar fora do Windows."""
    lista = lambda v: v if isinstance(v, list) else ([v] if v else [])
    uso, conf = lista(d.get("uso")), lista(d.get("conf"))
    auto = bool(d.get("auto"))
    atual = sum(int(u.get("AllocatedBaseSize") or 0) for u in uso) / 1024
    pico = sum(int(u.get("PeakUsage") or 0) for u in uso) / 1024
    # MaximumSize 0 numa configuração = "tamanho gerenciado pelo sistema" naquela unidade
    gerenciado = auto or any(int(c.get("MaximumSize") or 0) == 0 for c in conf)
    maximo = None if gerenciado else sum(int(c.get("MaximumSize") or 0) for c in conf) / 1024
    return {"automatico": auto, "gerenciado": gerenciado, "atual_gb": round(atual, 1), "maximo_gb": None if maximo is None else round(maximo, 1),
            "pico_gb": round(pico, 1), "unidades": [str(u.get("Name") or "")[:3] for u in uso], "limite_gb": limite_gb}


def cpu():
    if WINDOWS:
        return _ps("(Get-CimInstance Win32_Processor | Select-Object -First 1).Name") or platform.processor()
    try:
        with open("/proc/cpuinfo") as f:
            for l in f:
                if l.startswith("model name"):
                    return l.split(":", 1)[1].strip()
    except OSError:
        pass
    return platform.processor()


def so():
    return f"{platform.system()} {platform.release()} ({platform.version()})"[:120]


def jogo_aberto():
    if not WINDOWS:
        return False
    try:
        r = subprocess.run(["tasklist", "/FI", "IMAGENAME eq game_scarlett_master.exe", "/NH"], capture_output=True,
                           text=True, timeout=10, creationflags=0x08000000)
        return "game_scarlett_master.exe" in r.stdout.lower()
    except (OSError, subprocess.TimeoutExpired):
        return False


def espaco_livre_gb(pasta):
    try:
        return round(shutil.disk_usage(pasta).free / 2 ** 30, 1)
    except OSError:
        return None
