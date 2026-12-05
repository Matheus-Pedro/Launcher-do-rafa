"""
Relatórios do Launcher do Rafa: os erros (agrupados por tipo) e as partidas (funcionou ou não, com o desempenho),
para saber de verdade em que PCs cada port roda, a que FPS, e o que mais quebra.

Guardado num SQLite (DATA_DIR/relatorios.db; no Easypanel, monte um volume em /data para não perder num deploy).
Nada que identifique a pessoa: o código do PC chega sorteado pelo launcher e ainda passa por um hash aqui; IP não
é guardado; o launcher já tira o nome do usuário e do PC dos logs.

Alerta de erro no Discord (DISCORD_ALERTS_WEBHOOK, opcional, num canal só da equipe; variável do servidor, nunca no
launcher): só quando aparece um tipo de erro que nunca tinha acontecido, com o log. Os repetidos só somam na conta.
O DISCORD_WEBHOOK (o canal da comunidade) recebe só o boletim do dia (boletim.py), sem erro nem log.
"""

import hashlib
import json
import os
import re
import sqlite3
import threading
import time
import urllib.request
import uuid
from datetime import datetime, timedelta, timezone

DATA_DIR = os.environ.get("DATA_DIR", "/data" if os.path.isdir("/data") else os.path.dirname(os.path.abspath(__file__)))
DB_PATH = os.path.join(DATA_DIR, "relatorios.db")
ADMIN_KEY = os.environ.get("ADMIN_KEY", "")          # senha do painel e da API de leitura (vazio = painel desligado)
# os alertas de erro novo vão para um canal só da equipe (têm log e mensagem técnica); o da comunidade fica com o boletim
DISCORD_ALERTS_WEBHOOK = os.environ.get("DISCORD_ALERTS_WEBHOOK", "")
LOGS_PER_ERROR = 5                                   # logs de exemplo guardados por tipo de erro (os mais novos)
MAX_LOG = 600_000                                    # bytes de log aceitos por relatório
KEEP_DAYS = 120                                      # depois disso, o detalhe sai (a conta do tipo de erro fica)
PORTS = {"nvidia", "amd", "sixmoon", "donnie", "donnieamd", "darner", "coolfox", "foxhound", "vamd", "mandy", "jaxenv", "scarlett", "revictory", "oldwolf", "belobug", "larp", "larpamd", "sandbar", "minivi", "turing", "leila", "whipamd", "whipnv", "xmem"}
PORT_NAMES = {"nvidia": "Victory NVIDIA", "amd": "RAZDA4A XEN", "sixmoon": "sixmoon", "donnie": "Donnie", "donnieamd": "Donnie AMD", "darner": "Darner", "coolfox": "cool_fox", "foxhound": "foxhound",
              "vamd": "VIctory AMD", "mandy": "mandy", "jaxenv": "jaxe NVIDIA", "scarlett": "ScarlettPort", "revictory": "ReVIctory", "oldwolf": "Old Wolf", "belobug": "Belobug", "larp": "larp", "larpamd": "larp AMD", "sandbar": "SandBar", "minivi": "MiniVI", "turing": "Turing", "leila": "Leila", "whipamd": "Whiplash AMD", "whipnv": "Whiplash NVIDIA", "xmem": "VIctory xmem"}
RESULTS = {"ok", "caiu", "nao_abriu"}
# O FPS só conta de partidas com pelo menos 45 leituras "em jogo" (3 minutos jogando de verdade: janela do jogo na
# frente, a pessoa mexendo, o mundo na tela). Menos que isso, a partida ainda pegava menu e compilação de shaders.
# As partidas de antes dessa medição (samples vazio) não entram no FPS. Média acima de 240: não é jogando (menu).
MIN_SAMPLES = 45
MAX_FPS = 240

_db_lock = threading.Lock()
_open_lock = threading.Lock()
_db = None


def db():
    global _db
    if _db is not None:
        return _db
    with _open_lock:  # duas threads abrindo ao mesmo tempo dariam "database is locked"
        if _db is not None:
            return _db
        os.makedirs(DATA_DIR, exist_ok=True)
        conn = sqlite3.connect(DB_PATH, check_same_thread=False, timeout=15)
        conn.row_factory = sqlite3.Row
        conn.executescript("""
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS errors (
                sig TEXT PRIMARY KEY, kind TEXT, known TEXT, message TEXT,
                first REAL, last REAL, count INTEGER DEFAULT 0, alerted INTEGER DEFAULT 0);
            CREATE TABLE IF NOT EXISTS error_hits (
                sig TEXT, ts REAL, pc TEXT, port TEXT, version TEXT, launcher TEXT, gpu TEXT, gpu_key TEXT);
            CREATE INDEX IF NOT EXISTS error_hits_sig ON error_hits(sig, ts);
            CREATE TABLE IF NOT EXISTS error_logs (
                id INTEGER PRIMARY KEY AUTOINCREMENT, sig TEXT, ts REAL, port TEXT, version TEXT, gpu TEXT, message TEXT, log TEXT);
            CREATE INDEX IF NOT EXISTS error_logs_sig ON error_logs(sig, ts);
            CREATE TABLE IF NOT EXISTS sessions (
                ts REAL, pc TEXT, port TEXT, version TEXT, launcher TEXT, gpu TEXT, gpu_key TEXT, vram REAL, ram REAL,
                cpu TEXT, os TEXT, result TEXT, minutes REAL, fps_avg REAL, fps_low REAL, known TEXT);
            CREATE INDEX IF NOT EXISTS sessions_gpu ON sessions(gpu_key, port, ts);
            -- o /recomenda e o painel procuram por port e data (sem esse índice, cada um lia a tabela inteira)
            CREATE INDEX IF NOT EXISTS sessions_port ON sessions(port, ts);
        """)
        # coluna nova (as configurações da partida): bancos criados antes dela ganham agora
        have = {r[1] for r in conn.execute("PRAGMA table_info(sessions)")}
        for col, kind in (("settings", "TEXT"), ("samples", "INTEGER"), ("active_minutes", "REAL"), ("fps_fg", "REAL"),
                          ("mod_menu", "TEXT"),
                          # o que o jogo usou do PC na partida (launcher 3.0.90+): picos e o mínimo livre, em GB
                          ("ram_game", "REAL"), ("commit_game", "REAL"), ("vram_game", "REAL"),
                          ("ram_free_min", "REAL"), ("commit_free_min", "REAL")):
            if col not in have:
                conn.execute(f"ALTER TABLE sessions ADD COLUMN {col} {kind}")
        # os detalhes para o autor do port (driver, Windows, opções da partida...): em cada log guardado e o driver
        # em cada ocorrência (para o resumo "em quais drivers acontece")
        if "extra" not in {r[1] for r in conn.execute("PRAGMA table_info(error_logs)")}:
            conn.execute("ALTER TABLE error_logs ADD COLUMN extra TEXT")
        if "driver" not in {r[1] for r in conn.execute("PRAGMA table_info(error_hits)")}:
            conn.execute("ALTER TABLE error_hits ADD COLUMN driver TEXT")
        conn.commit()
        _db = conn
        return _db


# ------------------------------------------------------------------ limpeza dos dados que chegam

def _s(v, n=200):
    return str(v)[:n].strip() if isinstance(v, (str, int, float)) else ""


def _f(v, lo=0.0, hi=1e6):
    try:
        x = float(v)
        return x if lo <= x <= hi else None
    except (TypeError, ValueError):
        return None


def gpu_key(name):
    """'NVIDIA GeForce RTX 4070' e 'GeForce RTX 4070 ' viram a mesma: 'rtx 4070'."""
    k = re.sub(r"\((tm|r)\)", " ", name.lower())
    k = re.sub(r"\b(nvidia|geforce|amd|radeon|graphics|gpu)\b", " ", k)
    return re.sub(r"\s+", " ", k).strip()


def pc_hash(pc):
    return hashlib.sha256(("pc|" + pc).encode()).hexdigest()[:12] if pc else ""


def port_of(v):
    return v if v in PORTS else "nvidia"


# ------------------------------------------------------------------ gravar

# Launchers antigos mandavam "fechou logo depois de abrir" (menos de 3 min, sem erro no log) como erro. Não é: a
# pessoa fecha para abrir de novo. Fica marcado assim, fora da lista e do ranking de erros (e sem alerta).
CLOSED_EARLY = "fechou_cedo"


def _closed_early(kind):
    return str(kind or "").startswith("O jogo fechou logo depois de abrir")


_TS = re.compile(r"^\s*\d{4}-\d\d-\d\dT[\d:.]+(?:Z|[+-]\d\d:\d\d)?\s*")
_ADDR = re.compile(r"(?<![+\w])0x[0-9a-fA-F]{9,}")   # endereços na memória (mudam a cada vez); "+0x..." (o ponto do código) fica
_BIG = re.compile(r"\b\d{5,}\b")


def _error_key(message):
    """
    O que identifica "o mesmo erro" numa mensagem: sem a hora, sem a linha "Launcher vX" (a versão vai à parte), sem
    endereços de memória e números grandes (mudam a cada vez). Ficam o tipo da exceção, o ponto do código e as
    primeiras linhas do que aconteceu.
    """
    out = []
    for line in str(message or "").splitlines():
        line = _TS.sub("", line).strip()
        if not line or line.startswith("Launcher v"):
            continue
        line = _BIG.sub("N", _ADDR.sub("0x…", line))
        out.append(line)
        if len(out) >= 3:
            break
    return "\n".join(out)


def nvidia_driver(version):
    """A versão do driver como a NVIDIA mostra: 32.0.15.6094 (a do Windows) vira 560.94. As outras ficam como vieram."""
    m = re.fullmatch(r"\d+\.\d+\.(\d+)\.(\d+)", version or "")
    if not m:
        return version or ""
    digits = (m.group(1) + m.group(2).zfill(4))[-5:]
    return f"{int(digits[:-2])}.{digits[-2:]}"


def _driver_of(gpu_full):
    """De "NVIDIA GeForce RTX 4070 32.0.15.6094 | ..." (a placa principal com o driver), a versão do driver."""
    first = (gpu_full or "").split("|")[0].strip()
    m = re.search(r"(\d+\.\d+\.\d+\.\d+)\s*$", first)
    if not m:
        return ""
    ver = m.group(1)
    return nvidia_driver(ver) if re.search(r"nvidia|geforce|rtx|gtx", first, re.I) else ver


def _extra_json(d):
    """
    O que ajuda o autor do port a achar a causa, sem nada da pessoa: launcher, processador, Windows, RAM, VRAM, driver,
    agendamento de GPU, limite de memória (RAM + virtual) e, da partida, as opções principais, o mod menu e os minutos.
    """
    ctx = d.get("context") if isinstance(d.get("context"), dict) else {}
    settings = ctx.get("settings") if isinstance(ctx.get("settings"), dict) else {}
    clean = {
        "launcher": _s(d.get("launcher"), 20), "cpu": _s(d.get("cpu"), 80), "os": _s(d.get("os"), 80),
        "ram": _f(d.get("ram"), 0, 4096), "vram": _f(d.get("vram"), 0, 512), "driver": _driver_of(_s(d.get("gpu_full"), 300)),
        "hags": d.get("hags") if isinstance(d.get("hags"), bool) else None, "commit_gb": _f(d.get("commit_gb"), 0, 65536),
        "settings": {_s(k, 60): _s(v, 60) for k, v in list(settings.items())[:40]},
        "mod_menu": bool(ctx.get("mod_menu")) if "mod_menu" in ctx else None, "minutes": _f(ctx.get("minutes"), 0, 100000),
    }
    return json.dumps({k: v for k, v in clean.items() if v not in (None, "", {})}, ensure_ascii=False, separators=(",", ":"))


def _first_chance(message):
    """
    "first-chance exception" não é queda: é o aviso de uma exceção que o próprio programa trata e segue (o foxhound
    escreve no log; o ScriptHook VI do mod menu lê memória protegida e gera várias de propósito). Launchers até a
    v3.0.58 contavam como "caiu" e o foxhound aparecia com 15% de quedas sem cair.
    """
    m = str(message or "").lower()
    return "first-chance" in m or "first chance" in m


def _undo_false_crash(c, pc, port, ts):
    """A partida desse PC e port perto dessa hora que foi contada como queda por um first-chance: volta a ser "ok"."""
    c.execute("""UPDATE sessions SET result='ok', known=NULL WHERE pc=? AND port=? AND result='caiu' AND ts BETWEEN ? AND ?""",
              (pc, port, ts - 900, ts + 900))


def fix_first_chance():
    """
    Uma vez ao subir: as quedas que já estão no banco por causa de um first-chance voltam a ser partidas que deram
    certo (pelo relatório de erro do mesmo PC e port, na mesma hora), e esses "erros" saem da lista.
    """
    with _db_lock:
        c = db()
        sigs = [r["sig"] for r in c.execute("SELECT sig, message FROM errors") if _first_chance(r["message"])]
        fixed = 0
        for sig in sigs:
            for h in c.execute("SELECT pc, port, ts FROM error_hits WHERE sig=?", (sig,)).fetchall():
                before = c.total_changes
                _undo_false_crash(c, h["pc"], h["port"], h["ts"])
                fixed += c.total_changes - before
            c.execute("DELETE FROM error_hits WHERE sig=?", (sig,))
            c.execute("DELETE FROM error_logs WHERE sig=?", (sig,))
            c.execute("DELETE FROM errors WHERE sig=?", (sig,))
        c.commit()
    if sigs:
        print(f"first-chance: {len(sigs)} tipos de erro tirados, {fixed} partidas voltaram a 'ok'", flush=True)


def add_error(d):
    """Um erro: soma no tipo (sig) e guarda o detalhe. Devolve True se o tipo é novo (para avisar no Discord)."""
    if "caiu" in str(d.get("kind") or "") and _first_chance(d.get("message")):
        # launcher antigo achou que caiu por um first-chance: a partida (que ele já mandou) volta a ser "ok"
        with _db_lock:
            c = db()
            _undo_false_crash(c, pc_hash(_s(d.get("pc"), 64)), port_of(d.get("port")), time.time())
            c.commit()
        return False
    if _closed_early(d.get("kind")):
        d = {**d, "known": CLOSED_EARLY}
    now = time.time()
    port, gpu = port_of(d.get("port")), _s(d.get("gpu"))
    # o tipo do erro é calculado aqui (não o "sig" do launcher): o launcher punha a linha da queda com a hora exata, e
    # cada queda virava um tipo novo (o mesmo erro do cool_fox aparecia em centenas de linhas no painel)
    sig = hashlib.sha256((_s(d.get("kind")) + "|" + port + "|" + _error_key(_s(d.get("message"), 4000))).encode()).hexdigest()
    log = d.get("log") if isinstance(d.get("log"), str) else ""
    log = log[-MAX_LOG:]
    with _db_lock:
        c = db()
        row = c.execute("SELECT count, alerted FROM errors WHERE sig=?", (sig,)).fetchone()
        new = row is None
        if new:
            c.execute("INSERT INTO errors (sig, kind, known, message, first, last, count) VALUES (?,?,?,?,?,?,1)",
                      (sig, _s(d.get("kind"), 120), _s(d.get("known"), 40) or None, _s(d.get("message"), 2000), now, now))
        else:
            c.execute("UPDATE errors SET count=count+1, last=? WHERE sig=?", (now, sig))
        c.execute("INSERT INTO error_hits (sig, ts, pc, port, version, launcher, gpu, gpu_key, driver) VALUES (?,?,?,?,?,?,?,?,?)",
                  (sig, now, pc_hash(_s(d.get("pc"), 64)), port, _s(d.get("version"), 60), _s(d.get("launcher"), 20), gpu, gpu_key(gpu),
                   _driver_of(_s(d.get("gpu_full"), 300))))
        if log or not _s(d.get("known")):
            c.execute("INSERT INTO error_logs (sig, ts, port, version, gpu, message, log, extra) VALUES (?,?,?,?,?,?,?,?)",
                      (sig, now, port, _s(d.get("version"), 60), gpu, _s(d.get("message"), 2000), log, _extra_json(d)))
            c.execute("DELETE FROM error_logs WHERE sig=? AND id NOT IN (SELECT id FROM error_logs WHERE sig=? ORDER BY ts DESC LIMIT ?)",
                      (sig, sig, LOGS_PER_ERROR))
        c.commit()
    if new and not _s(d.get("known")):
        threading.Thread(target=_alert, args=(sig, d, log), daemon=True).start()
    return new


USAGE_COLS = ("ram_game", "commit_game", "vram_game", "ram_free_min", "commit_free_min")


def _usage(rows):
    """O que o jogo usou do PC nas partidas de 3 minutos ou mais (launcher novo): a média, entre os PCs, do pico de cada
    um (RAM do jogo, memória reservada, memória de vídeo) e do mínimo que sobrou no Windows. None sem medida."""
    out = {}
    for col in USAGE_COLS:
        by_pc = {}
        for r in rows:
            if r[col] is not None and r[col] > 0 and (r["minutes"] or 0) >= 3:
                by_pc.setdefault(r["pc"], []).append(r[col])
        # o pior de cada PC (o maior pico, o menor livre), depois a média entre os PCs
        worst = [min(v) if col.endswith("_min") else max(v) for v in by_pc.values()]
        out[col] = round(sum(worst) / len(worst), 1) if worst else None
    return out


def add_session(d):
    """Uma partida: funcionou (ok), caiu no meio (caiu) ou não abriu (nao_abriu), com o desempenho."""
    result = d.get("result") if d.get("result") in RESULTS else "ok"
    gpu = _s(d.get("gpu"))
    with _db_lock:
        c = db()
        c.execute("""INSERT INTO sessions (ts, pc, port, version, launcher, gpu, gpu_key, vram, ram, cpu, os, result, minutes,
                     fps_avg, fps_low, known, settings, samples, active_minutes, fps_fg, mod_menu,
                     ram_game, commit_game, vram_game, ram_free_min, commit_free_min)
                     VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)""", (
            time.time(), pc_hash(_s(d.get("pc"), 64)), port_of(d.get("port")), _s(d.get("version"), 60), _s(d.get("launcher"), 20),
            gpu, gpu_key(gpu), _f(d.get("vram"), 0, 512), _f(d.get("ram"), 0, 4096), _s(d.get("cpu"), 120), _s(d.get("os"), 120),
            result, _f(d.get("minutes"), 0, 100000), _f(d.get("fps_avg"), 0, 1000), _f(d.get("fps_low"), 0, 1000),
            _s(d.get("known"), 40) or None, _settings_json(d.get("settings")),
            int(_f(d.get("samples"), 0, 1e6) or 0) if d.get("samples") is not None else None, _f(d.get("active_minutes"), 0, 100000),
            _f(d.get("fps_fg"), 0, 1000), _mod_menu_json(d.get("mod_menu")),
            _f(d.get("ram_game"), 0, 4096), _f(d.get("commit_game"), 0, 4096), _f(d.get("vram_game"), 0, 512),
            _f(d.get("ram_free_min"), 0, 4096), _f(d.get("commit_free_min"), 0, 4096)))
        c.commit()


def _mod_menu_json(v):
    """
    A partida com o mod menu (botão MOD MENU do launcher): {"tag", "started", "opened", "faults": ["opção|native", ...],
    "diag": {"ran", "refused"}, "loader", "shvi", "note", "hint"}. loader e shvi: até onde o carregador e o ScriptHook VI
    chegaram (para saber por que não ligou); note: o motivo, curto. Limpo: textos curtos, até 12 falhas. Sem mod menu: None.
    """
    if not isinstance(v, dict):
        return None
    faults = [_s(x, 90) for x in (v.get("faults") if isinstance(v.get("faults"), list) else [])[:12] if _s(x, 90)]
    diag = v.get("diag") if isinstance(v.get("diag"), dict) else {}
    clean = {"tag": _s(v.get("tag"), 40), "started": bool(v.get("started")), "opened": bool(v.get("opened")),
             "used": int(_f(v.get("used"), 0, 100000) or 0), "faults": faults,
             # quantas vezes a pessoa abriu o menu (F4 / RB + seta esquerda), do zrox.log: com "opened" diz se ele aparece
             "tries": int(_f(v.get("tries"), 0, 100000) or 0),
             "diag_ran": int(_f(diag.get("ran"), 0, 1000) or 0), "diag_refused": int(_f(diag.get("refused"), 0, 1000) or 0),
             "loader": _s(v.get("loader"), 24), "shvi": _s(v.get("shvi"), 24), "note": _s(v.get("note"), 100),
             "hint": bool(v.get("hint")),
             # o desenho do menu na tela: desenhando / falhou / outra_tela / nao_ligou (F4 "não abre" com os atalhos funcionando)
             "overlay": _s(v.get("overlay"), 24), "overlay_note": _s(v.get("overlay_note"), 100),
             # qual mod menu: shvi (o Menu do Rafa), zrox (o Z-ROX) ou lrafa (o LDR Menu); sem o campo, as antigas: shvi
             "engine": v.get("engine") if v.get("engine") in ("zrox", "lrafa") else "shvi",
             # o idioma em que o LDR Menu rodou (pt, en, es, ru)
             "idioma": _s(v.get("idioma"), 4)}
    return json.dumps(clean, separators=(",", ":"), ensure_ascii=False)


def _menu_same_pc(c, since, menu_rows):
    """
    O mod menu pesa no jogo? Por port, só os PCs que jogaram com o menu ligado E sem o menu no período: quedas, partidas
    de 10 min ou mais e minutos de cada lado. Tira a diferença de PC (quem usa o menu pode ter outro PC); ainda mistura
    versões do port e do launcher, então vale olhar junto com o número de PCs.
    """
    ports = sorted({p for p, _ in menu_rows})
    if not ports:
        return []
    plain = {}
    for r in c.execute(f"""SELECT pc, port, result, minutes FROM sessions
                           WHERE ts>=? AND mod_menu IS NULL AND port IN ({",".join("?" * len(ports))})""", (since, *ports)):
        if (r["port"], r["pc"]) in menu_rows:
            plain.setdefault((r["port"], r["pc"]), []).append(r)

    def side(rs):
        n = len(rs)
        return {"sessions": n,
                "crashed": round(sum(1 for r in rs if r["result"] == "caiu") / n, 3) if n else None,
                "failed": round(sum(1 for r in rs if r["result"] == "nao_abriu") / n, 3) if n else None,
                "long10": round(sum(1 for r in rs if (r["minutes"] or 0) >= 10) / n, 3) if n else None,
                "minutes": round(sum(r["minutes"] or 0 for r in rs) / n, 1) if n else None}

    out = []
    for port in ports:
        both = [k for k in plain if k[0] == port]
        if not both:
            continue
        out.append({"port": port, "pcs": len(both),
                    "with": side([r for k in both for r in menu_rows[k]]),
                    "without": side([r for k in both for r in plain[k]])})
    return sorted(out, key=lambda x: -x["pcs"])


def mod_menu_summary(c, since):
    """O mod menu no período: por port e versão do pacote, quantos abriram o jogo com ele, em quantos ligou e abriu, e as falhas."""
    rows = c.execute("""SELECT pc, port, version, result, minutes, mod_menu FROM sessions
                        WHERE ts>=? AND mod_menu IS NOT NULL""", (since,)).fetchall()
    groups, faults, stages, notes, pcs_port, pcs_all = {}, {}, {}, {}, {}, set()
    menu_rows = {}  # (port, pc) -> as partidas em que o mod menu ligou
    for r in rows:
        try:
            m = json.loads(r["mod_menu"])
        except ValueError:
            continue
        engine = m.get("engine") or "shvi"
        tag = m.get("tag") or "?"
        g = groups.setdefault((r["port"], engine, tag), {"port": r["port"], "engine": engine, "tag": tag, "pcs": set(),
                              "sessions": 0, "started": 0, "opened": 0, "ok": 0, "crashed": 0, "failed": 0, "with_faults": 0,
                              "diag": 0, "used": 0, "long": 0, "started_long": 0, "hint": 0, "invisible": 0, "tried": 0,
                              "_world": [], "_waiting": []})
        g["pcs"].add(r["pc"])
        pcs_all.add(r["pc"])
        if m.get("started"):
            menu_rows.setdefault((r["port"], r["pc"]), []).append(r)
        pcs_port.setdefault(r["port"], set()).add(r["pc"])
        g["sessions"] += 1
        # partidas de 3 minutos ou mais: dá tempo de o jogo carregar (as curtas não dizem se o menu ligaria)
        if (r["minutes"] or 0) >= 3:
            g["long"] += 1
            g["started_long"] += 1 if m.get("started") else 0
        g["hint"] += 1 if m.get("hint") else 0
        if not m.get("started") and m.get("loader"):
            # onde parou: no carregador, ou (se ele ligou) no ScriptHook VI
            stage = m["loader"] if m["loader"] != "ligou" else "shvi:" + (m.get("shvi") or "?")
            short = (r["minutes"] or 0) < 3
            x = stages.setdefault((r["port"], engine, tag, stage), {"port": r["port"], "engine": engine, "tag": tag, "stage": stage, "count": 0, "short": 0})
            x["count"] += 1
            x["short"] += 1 if short else 0
            if m.get("note"):
                n = notes.setdefault((r["port"], m["note"]), {"port": r["port"], "engine": engine, "note": m["note"], "count": 0})
                n["count"] += 1
        # LDR Menu e Z-ROX (o launcher novo manda "tries"): partidas em que a pessoa abriu o menu, e as em que ele não
        # apareceu na tela mesmo assim (o "menu invisível" deles)
        if (m.get("tries") or 0) > 0:
            g["tried"] += 1
            if engine != "shvi" and not m.get("opened"):
                g["invisible"] += 1
        if engine == "shvi" and m.get("started") and m.get("overlay") and m["overlay"] != "desenhando":
            # ligou, mas o menu não apareceu na tela: conta no grupo e entra em "por que não ligou" com o motivo
            g["invisible"] += 1
            stage = "overlay:" + m["overlay"]
            x = stages.setdefault((r["port"], engine, tag, stage), {"port": r["port"], "engine": engine, "tag": tag, "stage": stage, "count": 0, "short": 0})
            x["count"] += 1
            x["short"] += 1 if (r["minutes"] or 0) < 3 else 0
            if m.get("overlay_note"):
                n = notes.setdefault((r["port"], m["overlay_note"]), {"port": r["port"], "note": m["overlay_note"], "count": 0})
                n["count"] += 1
        g["started"] += 1 if m.get("started") else 0
        # minutos até o jogo chegar no mundo (o LDR Menu e o Z-ROX só começam lá); sem começar, quanto a partida durou
        if isinstance(m.get("world_min"), (int, float)) and 0 < m["world_min"] < 720:
            g["_world"].append(float(m["world_min"]))
        elif engine != "shvi" and not m.get("started") and m.get("shvi") == "ligado":
            g["_waiting"].append(float(r["minutes"] or 0))
        g["opened"] += 1 if m.get("opened") else 0
        g["used"] += m.get("used") or 0
        g["diag"] += 1 if m.get("diag_ran") else 0
        g["ok" if r["result"] == "ok" else "crashed" if r["result"] == "caiu" else "failed"] += 1
        g["with_faults"] += 1 if m.get("faults") else 0
        for f in m.get("faults") or []:
            option, _, native = f.partition("|")
            x = faults.setdefault((r["port"], engine, tag, option, native), {"port": r["port"], "engine": engine, "tag": tag, "option": option, "native": native,
                                                               "count": 0, "pcs": set(), "crashed": 0})
            x["count"] += 1
            x["pcs"].add(r["pc"])
            x["crashed"] += 1 if r["result"] == "caiu" else 0
    out = []
    for g in groups.values():
        g["pcs"] = len(g["pcs"])
        world, waiting = sorted(g.pop("_world")), g.pop("_waiting")
        # quanto o jogo costuma levar até o mundo neste port e versão do menu (a mediana), e as partidas em que o menu
        # ligou e não começou mesmo jogando bem mais que isso (o dobro, e pelo menos 10 minutos): a falha de verdade.
        # As outras fecharam antes de chegar no mundo (carregamento, shaders, menus).
        g["world_med"] = world[len(world) // 2] if world else None
        limit = max(10.0, 2 * g["world_med"]) if world else None
        g["missed"] = sum(1 for x in waiting if x >= limit) if limit else None
        g["before_world"] = len(waiting) - (g["missed"] or 0) if limit else None
        out.append(g)
    fl = []
    for x in faults.values():
        x["pcs"] = len(x["pcs"])
        fl.append(x)
    return {"groups": sorted(out, key=lambda g: -g["sessions"]), "faults": sorted(fl, key=lambda x: (-x["pcs"], -x["count"]))[:120],
            "same_pc": _menu_same_pc(c, since, menu_rows),
            "stages": sorted(stages.values(), key=lambda x: -x["count"]), "notes": sorted(notes.values(), key=lambda x: -x["count"])[:20],
            # PCs diferentes (somar os grupos contaria duas vezes quem jogou com duas versões do menu)
            "pcs": len(pcs_all), "pcs_port": {p: len(v) for p, v in pcs_port.items()}}


def _settings_json(v):
    """As configurações da partida (opção → valor), limpas: até 60 opções, textos curtos."""
    if not isinstance(v, dict):
        return None
    clean = {}
    for k, val in list(v.items())[:60]:
        k, val = _s(k, 60), _s(val, 60)
        if re.fullmatch(r"[A-Za-z0-9_]+", k) and val:
            clean[k] = val
    return json.dumps(clean, separators=(",", ":"), sort_keys=True) if clean else None


# As opções que definem o desempenho de cada port (as dos presets rápidos do launcher): agrupam as partidas
# em "configurações" no painel. Nome curto para mostrar.
MAIN_SETTINGS = {
    "nvidia": [("VICTORY_MENU_CONSOLE", "console"), ("VICTORY_MENU_RES", "resolução"), ("VICTORY_MENU_S_RES", "resolução (S)"),
               ("VICTORY_MENU_DLSS", "DLSS"), ("VICTORY_MENU_FRAMEGEN", "FG"), ("VICTORY_MENU_FG_TYPE", "tipo de FG")],
    "sixmoon": [("SIXMOON_MENU_CONSOLE", "console"), ("SIXMOON_MENU_RES", "resolução"), ("SIXMOON_MENU_S_RES", "resolução (S)"),
                ("SIXMOON_MENU_DLSS", "DLSS"), ("SIXMOON_MENU_FRAMEGEN", "FG"), ("SIXMOON_MENU_FG_TYPE", "tipo de FG")],
    "donnie": [("DONNIE_MENU_CONSOLE", "console"), ("DONNIE_MENU_RES", "resolução"), ("DONNIE_MENU_S_RES", "resolução (S)"),
               ("DONNIE_MENU_DLSS", "DLSS"), ("DONNIE_MENU_FRAMEGEN", "FG"), ("DONNIE_MENU_FG_TYPE", "tipo de FG")],
    "darner": [("DARNER_MENU_CONSOLE", "console"), ("DARNER_MENU_RES", "resolução"), ("DARNER_MENU_S_RES", "resolução (S)"),
               ("DARNER_MENU_DLSS", "DLSS"), ("DARNER_MENU_RT", "RT"), ("DARNER_MENU_FRAMEGEN", "FG"), ("DARNER_MENU_FG_TYPE", "tipo de FG")],
    "amd": [("XEN_PROFILE", "perfil"), ("XEN_FRAMEGEN", "FSR FG")],
    "foxhound": [("FOXHOUND_RES", "resolução"), ("FOXHOUND_DLSS", "DLSS"), ("FOXHOUND_FRAMEGEN", "FG"), ("FOXHOUND_FPS", "FPS alvo")],
    "vamd": [("VAMD_QUALITY", "qualidade"), ("VAMD_CONSOLE", "console"), ("VAMD_UPSCALER", "upscaler"), ("VAMD_FRAMEGEN", "FG")],
    "donnieamd": [("DONNIEAMD_QUALITY", "qualidade"), ("DONNIEAMD_CONSOLE", "console"), ("DONNIEAMD_UPSCALER", "upscaler"), ("DONNIEAMD_FRAMEGEN", "FG")],
    "mandy": [("MANDY_PROFILE", "perfil"), ("MANDY_RESOLUTION", "resolução"), ("MANDY_FRAMEGEN", "FG"), ("MANDY_RAYTRACING", "RT")],
    "jaxenv": [("JNV_CONSOLE", "console"), ("JNV_PICTURE", "imagem"), ("JNV_LOD", "detalhe"), ("JNV_FRAMEGEN", "FG"), ("JNV_RAYTRACING", "RT")],
    "xmem": [("CONSOLE", "console"), ("VICTORY_OUTPUT", "saída"), ("VICTORY_FSR_4K", "FSR 4"), ("VICTORY_BVH_BUILDER", "RT")],
    "revictory": [("REV_FSR", "FSR"), ("REV_FRAMEGEN", "FG"), ("REV_CAP", "FPS"), ("REV_SERIES_S", "Series S")],
    "oldwolf": [("OW_OUTPUT", "janela"), ("OW_SUN", "sombras do sol"), ("OW_CUTS", "cortes"), ("OW_SOUND", "som")],
    "larp": [("LP_CONSOLE", "console"), ("LP_FPS", "fps"), ("LP_BUDGET", "texturas"), ("LP_HDR", "HDR"), ("LP_MOUSE", "mouse 1:1"), ("LP_HEAP", "shader heap")],
    "larpamd": [("LP_CONSOLE", "console"), ("LP_FPS", "fps"), ("LP_BUDGET", "texturas"), ("LP_HDR", "HDR"), ("LP_MOUSE", "mouse 1:1")],
    "belobug": [("BB_CONSOLE", "console"), ("BB_FSR", "FSR 4K"), ("BB_RT", "ray tracing"), ("BB_PORTS", "patches"), ("BB_FPS", "acima de 30"), ("BB_SAFE", "seguro"), ("BB_KBM", "teclado e mouse")],
    "sandbar": [("VICTORY_MENU_CONSOLE", "console"), ("VICTORY_MENU_RES", "resolução"), ("VICTORY_MENU_DLSS", "DLSS"), ("VICTORY_MENU_RT", "RT"),
                ("VICTORY_MENU_FRAMEGEN", "FG"), ("VICTORY_CARD_POOLS", "ReBAR")],
    "minivi": [("VICTORY_MENU_CONSOLE", "console"), ("VICTORY_MENU_RES", "resolução"), ("VICTORY_MENU_DLSS", "DLSS"), ("VICTORY_MENU_RT", "RT"),
               ("VICTORY_MENU_FRAMEGEN", "FG")],
    "turing": [("VICTORY_MENU_CONSOLE", "console"), ("VICTORY_MENU_DLSS", "DLSS"), ("VICTORY_MENU_FRAMEGEN", "FG"), ("VICTORY_MENU_FPS", "FPS"),
               ("TURING_LOWSPEC", "ajustes 6 GB"), ("VICTORY_MENU_FACES", "rostos")],
    "leila": [("LEILA_PRESET", "qualidade"), ("LEILA_CONSOLE", "console"), ("LEILA_DLSS", "DLSS"), ("LEILA_FRAMEGEN", "FG"), ("LEILA_RT", "RT")],
    "whipamd": [("WA_MODE", "modo"), ("WA_RT", "RT"), ("WA_RES", "resolução"), ("WA_CONSOLE", "Series S"), ("WA_FSR", "FSR 4K")],
    "whipnv": [("VICTORY_MENU_CONSOLE", "console"), ("VICTORY_MENU_DLSS", "DLSS"), ("VICTORY_MENU_FRAMEGEN", "FG"), ("VICTORY_MENU_FPS", "FPS")],
    "scarlett": [("SCARLETT_CONSOLE", "console"), ("SCARLETT_RES", "resolução"), ("SCARLETT_DLSS", "DLSS"), ("SCARLETT_FRAMEGEN", "FG")],
    "coolfox": [("COOLFOX_PROFILE_RESOLVED", "perfil"), ("VICTORY_FRAME_INTERVAL_MS", "limite (ms/quadro)"),
                ("VICTORY_RENDER_SCALE", "escala"), ("VICTORY_OUTPUT", "saída")],
}


def main_settings(port, cfg):
    """As opções principais da partida, na ordem de MAIN_SETTINGS. A resolução que vale é a do console escolhido
    (o Series S tem a dele): a do outro fica de fora."""
    console = cfg.get("VICTORY_MENU_CONSOLE") or cfg.get("SIXMOON_MENU_CONSOLE") or cfg.get("DONNIE_MENU_CONSOLE") or cfg.get("DARNER_MENU_CONSOLE") or ""
    skip = ({"VICTORY_MENU_RES", "SIXMOON_MENU_RES", "DONNIE_MENU_RES", "DARNER_MENU_RES"} if console == "series-s"
            else {"VICTORY_MENU_S_RES", "SIXMOON_MENU_S_RES", "DONNIE_MENU_S_RES", "DARNER_MENU_S_RES"} if console else set())
    return {k: cfg[k] for k, _ in MAIN_SETTINGS.get(port, []) if cfg.get(k) and k not in skip}


def config_label(port, settings_json):
    """'console=series-s · DLSS=performance · FG=2' (só as opções principais; sem configurações: 'padrão')."""
    try:
        cfg = json.loads(settings_json) if settings_json else {}
    except ValueError:
        cfg = {}
    names = dict(MAIN_SETTINGS.get(port, []))
    parts = [f"{names[k]}={v}" for k, v in main_settings(port, cfg).items()]
    return " · ".join(parts) if parts else "padrão"


def _per_pc(rows):
    """Média de cada PC primeiro, depois a média entre os PCs: quem abre o jogo 50 vezes não pesa 50 vezes mais."""
    by_pc = {}
    for r in rows:
        if r["fps_avg"] is None or r["samples"] is None or r["samples"] < MIN_SAMPLES or r["fps_avg"] > MAX_FPS:
            continue  # sem 3 minutos jogando de verdade, de antes dessa medição, ou FPS de menu: não vale como FPS em jogo
        a = by_pc.setdefault(r["pc"], [[], [], []])
        a[0].append(r["fps_avg"])
        if r["fps_low"] is not None:
            a[1].append(r["fps_low"])
        if r["active_minutes"] is not None:
            a[2].append(r["active_minutes"])
    if not by_pc:
        return None, None, None, 0
    avg = lambda xs: sum(xs) / len(xs)
    pcs = list(by_pc.values())
    lows = [avg(p[1]) for p in pcs if p[1]]
    mins = [avg(p[2]) for p in pcs if p[2]]
    return (round(avg([avg(p[0]) for p in pcs]), 1), round(avg(lows), 1) if lows else None,
            round(avg(mins)) if mins else None, len(pcs))


def _per_pc_fg(rows):
    """O FPS na tela com a geração de quadros (quem jogou com ela ligada), com os mesmos filtros e a média por PC."""
    by_pc = {}
    for r in rows:
        if (r["fps_fg"] is None or r["fps_avg"] is None or r["samples"] is None or r["samples"] < MIN_SAMPLES
                or r["fps_avg"] > MAX_FPS or r["fps_fg"] <= r["fps_avg"]):
            continue
        by_pc.setdefault(r["pc"], []).append(r["fps_fg"])
    if not by_pc:
        return None
    return round(sum(sum(v) / len(v) for v in by_pc.values()) / len(by_pc), 1)


def cleanup():
    """Detalhes velhos saem (a conta de cada tipo de erro e as partidas resumidas ficam)."""
    old = time.time() - KEEP_DAYS * 86400
    with _db_lock:
        c = db()
        c.execute("DELETE FROM error_hits WHERE ts < ?", (old,))
        c.execute("DELETE FROM error_logs WHERE ts < ?", (old,))
        c.execute("DELETE FROM sessions WHERE ts < ?", (old,))
        c.commit()


def _alert(sig, d, log):
    """Tipo de erro novo: avisa no Discord (com o log). Uma vez por tipo."""
    if not DISCORD_ALERTS_WEBHOOK.startswith("https://discord.com/api/webhooks/"):
        return
    try:
        text = (f"**🆕 Erro novo: {_s(d.get('kind'), 120)}**\n"
                f"**Port:** {PORT_NAMES.get(port_of(d.get('port')))} {_s(d.get('version'), 60)} · Launcher v{_s(d.get('launcher'), 20)}\n"
                f"**Placa:** {_s(d.get('gpu'))} · RAM {_s(d.get('ram'), 10)} GB\n"
                f"```\n{_s(d.get('message'), 1200).replace('```', chr(39) * 3)}\n```\n"
                f"Os próximos iguais só somam na conta (painel: /painel).")[:1990]
        boundary = uuid.uuid4().hex
        parts = [("payload_json", "application/json", json.dumps({
            "username": "Launcher do Rafa", "content": text, "allowed_mentions": {"parse": []}}).encode())]
        if log:
            parts.append(("files[0]", "text/plain", log.encode()))
        body = b""
        for name, ctype, data in parts:
            extra = '; filename="log.txt"' if name.startswith("files") else ""
            body += (f"--{boundary}\r\nContent-Disposition: form-data; name=\"{name}\"{extra}\r\n"
                     f"Content-Type: {ctype}\r\n\r\n").encode() + data + b"\r\n"
        body += f"--{boundary}--\r\n".encode()
        req = urllib.request.Request(DISCORD_ALERTS_WEBHOOK, data=body, method="POST", headers={
            "Content-Type": f"multipart/form-data; boundary={boundary}", "User-Agent": "LauncherDoRafaOnline"})
        urllib.request.urlopen(req, timeout=20).close()
        with _db_lock:
            db().execute("UPDATE errors SET alerted=1 WHERE sig=?", (sig,))
            db().commit()
    except Exception:
        pass


# ------------------------------------------------------------------ ler

def compat(gpu, days=60):
    """Público (o launcher mostra embaixo de "Sua placa"): por port, quantos PCs com essa placa jogaram, quantos não
    conseguiram, o FPS médio e o mínimo típico, as quedas e as horas jogadas. Só números juntos, nada de cada pessoa."""
    key = gpu_key(gpu)
    out = {}
    if not key:
        return {"gpu": gpu, "ports": out}
    since = time.time() - days * 86400
    with _db_lock:
        rows = db().execute("""
            SELECT port,
                   COUNT(DISTINCT CASE WHEN result IN ('ok','caiu') AND minutes >= 3 THEN pc END) AS pcs_ok,
                   COUNT(DISTINCT CASE WHEN result = 'nao_abriu' THEN pc END) AS pcs_fail,
                   COUNT(*) AS sessions,
                   SUM(CASE WHEN result = 'caiu' THEN 1 ELSE 0 END) AS crashes,
                   SUM(CASE WHEN result IN ('ok','caiu') THEN minutes ELSE 0 END) AS minutes
            FROM sessions WHERE gpu_key=? AND ts>=? GROUP BY port""", (key, since)).fetchall()
        played = db().execute("""SELECT port, pc, fps_avg, fps_low, minutes, samples, active_minutes FROM sessions
                                 WHERE gpu_key=? AND ts>=? AND result IN ('ok','caiu')""", (key, since)).fetchall()
    for r in rows:
        fps, low, _, _ = _per_pc([p for p in played if p["port"] == r["port"]])
        out[r["port"]] = {"pcs_ok": r["pcs_ok"], "pcs_fail": r["pcs_fail"], "sessions": r["sessions"], "crashes": r["crashes"],
                          "fps": fps, "fps_low": low,
                          # horas jogadas com essa placa (o launcher mostra quedas por hora, não só por partida)
                          "hours": round((r["minutes"] or 0) / 60, 1)}
    return {"gpu": gpu, "ports": out}


def requirements(port, days=30):
    """
    Público (o launcher compara com o PC da pessoa): a RAM e a memória da placa dos PCs que jogam bem este port nos
    últimos dias (jogaram 15 minutos ou mais numa partida e caíram em menos de 30% das partidas). Mínimo típico (o
    quartil de baixo: 3 de cada 4 têm isso ou mais) e a mediana. Só números juntos, nada de cada pessoa.
    """
    port = port_of(port)
    since = time.time() - days * 86400
    with _db_lock:
        rows = db().execute("""SELECT pc, result, minutes, ram, vram FROM sessions
                               WHERE port=? AND ts>=? ORDER BY ts""", (port, since)).fetchall()
    by_pc = {}
    for r in rows:
        p = by_pc.setdefault(r["pc"], {"n": 0, "bad": 0, "long": False, "ram": None, "vram": None})
        p["n"] += 1
        p["bad"] += r["result"] in ("caiu", "nao_abriu")
        p["long"] |= r["result"] == "ok" and (r["minutes"] or 0) >= 15
        if r["ram"]:
            p["ram"] = r["ram"]  # o mais recente
        if r["vram"]:
            p["vram"] = r["vram"]
    good = [p for p in by_pc.values() if p["long"] and p["bad"] / p["n"] < 0.3]

    def stats(key):
        vals = sorted(p[key] for p in good if p[key])
        if len(vals) < 5:
            return None
        return {"p25": vals[len(vals) // 4], "median": vals[len(vals) // 2]}
    return {"port": port, "days": days, "pcs": len(good), "ram": stats("ram"), "vram": stats("vram")}


def _fail_upper(failed, sessions, z=1.96):
    """
    O pior que a taxa de falha pode ser, com 95% de confiança (limite de cima de Wilson). Assim, 0 quedas em 38
    partidas (até ~9%) não passa na frente de 6% em 3.000 partidas (até ~7%): versão com poucas partidas não ganha
    por sorte.
    """
    if not sessions:
        return 1.0
    p = failed / sessions
    d = 1 + z * z / sessions
    c = p + z * z / (2 * sessions)
    m = z * ((p * (1 - p) + z * z / (4 * sessions)) / sessions) ** 0.5
    return (c + m) / d


MOD_PORTS = PORTS - {"xmem"}  # os ports com mod menu: todos menos o xmem (Linux); ReVIctory e Old Wolf desde 04/12


REC_CACHE_S = 120          # o /recomenda muda devagar (14 dias de partidas): 2 minutos de cache
_rec_cache = {}            # (port, placa, dias) -> (quando, resposta)
_health_cache = {}         # (port, dias) -> (quando, (versões, PCs, mais estável, mais estável com mod menu))
_rec_locks = {}
_rec_locks_lock = threading.Lock()


def recommend(gpu, port, days=14):
    """
    Público (o launcher mostra e aplica): para um port, a saúde de cada versão (todas as placas: quedas e "não abriu"
    por partida; fechar cedo sem erro não conta) e, para a placa, a configuração com mais FPS em jogo (de pelo menos
    2 PCs). Só números juntos.
    best_version: a mais estável (o menor "pior caso" da taxa de falha, com 10 partidas ou mais).
    mod_best_version: a mais estável entre as versões em que o mod menu funciona. Versão com 5
    ou mais partidas longas com o mod menu e que liga em menos de 40% delas fica de fora; se alguma versão já tem o
    mod menu ligando em 2 partidas longas ou mais, a escolha fica só entre essas.
    """
    port = port_of(port)
    key = gpu_key(gpu)
    ck = (port, key, days)
    now = time.time()
    hit = _rec_cache.get(ck)
    if hit and now - hit[0] < REC_CACHE_S:
        return hit[1]
    with _rec_locks_lock:
        plock = _rec_locks.setdefault(port, threading.Lock())
    with plock:  # muitos launchers abrindo ao mesmo tempo: um calcula, os outros esperam e pegam o cache
        hit = _rec_cache.get(ck)
        if hit and time.time() - hit[0] < REC_CACHE_S:
            return hit[1]
        out = _recommend(gpu, port, key, days)
        if len(_rec_cache) > 5000:
            _rec_cache.clear()
        _rec_cache[ck] = (time.time(), out)
        return out


def _port_health(port, days):
    """A parte do /recomenda que não depende da placa (a saúde de cada versão), guardada REC_CACHE_S por port."""
    hit = _health_cache.get((port, days))
    if hit and time.time() - hit[0] < REC_CACHE_S:
        return hit[1]
    since = time.time() - days * 86400
    with _db_lock:
        c = db()
        vers = [dict(r) for r in c.execute("""
            SELECT version, COUNT(*) AS sessions, COUNT(DISTINCT pc) AS pcs,
                   SUM(CASE WHEN result IN ('caiu','nao_abriu') THEN 1 ELSE 0 END) AS failed
            FROM sessions WHERE port=? AND ts>=? AND version != '' GROUP BY version""", (port, since))]
        pcs_total = c.execute("SELECT COUNT(DISTINCT pc) FROM sessions WHERE port=? AND ts>=? AND version != ''",
                              (port, since)).fetchone()[0]
    for v in vers:
        v["fail_rate"] = round(v["failed"] / v["sessions"], 3) if v["sessions"] else None
        v["fail_upper"] = round(_fail_upper(v["failed"], v["sessions"]), 3)
    solid = [v for v in vers if v["sessions"] >= 10]
    best = min(solid, key=lambda v: (v["fail_upper"], -v["sessions"]), default=None)
    mod_best = None
    if port in MOD_PORTS:
        # o mod menu em cada versão: partidas, as de 3 min ou mais, em quantas dessas ligou, e as que caíram
        with _db_lock:
            mrows = db().execute("""SELECT version, result, minutes, mod_menu FROM sessions
                                    WHERE port=? AND ts>=? AND version != '' AND mod_menu IS NOT NULL""", (port, since)).fetchall()
        mm = {}
        for r in mrows:
            try:
                m = json.loads(r["mod_menu"])
            except ValueError:
                continue
            x = mm.setdefault(r["version"], {"sessions": 0, "long": 0, "started_long": 0, "failed": 0})
            x["sessions"] += 1
            x["failed"] += 1 if r["result"] in ("caiu", "nao_abriu") else 0
            if (r["minutes"] or 0) >= 3:
                x["long"] += 1
                x["started_long"] += 1 if m.get("started") else 0
        for v in vers:
            x = mm.get(v["version"])
            if x:
                v["mod"] = {**x, "started_rate": round(x["started_long"] / x["long"], 3) if x["long"] else None}
        ok = [v for v in solid if not (v.get("mod", {}).get("long", 0) >= 5 and v["mod"]["started_long"] / v["mod"]["long"] < 0.4)]
        proven = [v for v in ok if v.get("mod", {}).get("started_long", 0) >= 2]
        pick = min(proven or ok, key=lambda v: (v["fail_upper"], -v["sessions"]), default=None)
        mod_best = pick["version"] if pick else None
    res = (vers, pcs_total, best, mod_best)
    _health_cache[(port, days)] = (time.time(), res)
    return res


def _recommend(gpu, port, key, days):
    vers, pcs_total, best, mod_best = _port_health(port, days)
    since = time.time() - days * 86400
    played = []
    if key:
        with _db_lock:
            played = db().execute("""SELECT pc, fps_avg, fps_low, minutes, samples, active_minutes, settings FROM sessions
                                     WHERE gpu_key=? AND port=? AND ts>=? AND result IN ('ok','caiu')""", (key, port, since)).fetchall()
    by_cfg = {}
    for p in played:
        by_cfg.setdefault(config_label(port, p["settings"]), []).append(p)
    config = None
    for label, rows in by_cfg.items():
        fps, low, _, pcs = _per_pc(rows)
        if label == "padrão" or pcs < 2 or fps is None:
            continue
        if config is None or fps > config["fps"]:
            try:
                cfg = json.loads(next(r["settings"] for r in rows if r["settings"]))
            except (StopIteration, ValueError, TypeError):
                continue
            main = main_settings(port, cfg)
            config = {"label": label, "fps": fps, "fps_low": low, "pcs": pcs, "settings": main}
    return {"port": port, "gpu": gpu, "pcs": pcs_total, "versions": sorted(vers, key=lambda v: -v["sessions"]),
            "best_version": best["version"] if best else None, "mod_best_version": mod_best, "config": config}


def compare_versions(port, a, b, days=30):
    """
    Duas versões de um port nos MESMOS PCs (os que jogaram as duas no período): partidas, quedas, partidas de 10 min ou
    mais, minutos e FPS de cada versão. Compara sem a diferença de quem joga cada versão (quem fica numa versão velha
    costuma ter outro PC). "long10" não depende de como cada versão registra as quedas: uma queda encurta a partida em
    qualquer versão.
    """
    port = port_of(port)
    since = time.time() - days * 86400
    with _db_lock:
        rows = db().execute("""SELECT pc, version, result, minutes, fps_avg, fps_low, fps_fg, samples, active_minutes,
                                      ram_game, commit_game, vram_game, ram_free_min, commit_free_min
                               FROM sessions WHERE port=? AND ts>=? AND version IN (?, ?)""", (port, since, a, b)).fetchall()
    pcs = {}
    for r in rows:
        pcs.setdefault(r["pc"], set()).add(r["version"])
    both = {pc for pc, vs in pcs.items() if a in vs and b in vs}
    out = {"port": port, "a": a, "b": b, "pcs": len(both), "days": days}
    for key, ver in (("va", a), ("vb", b)):
        rs = [r for r in rows if r["pc"] in both and r["version"] == ver]
        n = len(rs)
        fps, low, minutes, fps_pcs = _per_pc(rs)
        out[key] = {
            "sessions": n,
            "crashed": round(sum(1 for r in rs if r["result"] == "caiu") / n, 3) if n else None,
            "failed": round(sum(1 for r in rs if r["result"] == "nao_abriu") / n, 3) if n else None,
            "long10": round(sum(1 for r in rs if (r["minutes"] or 0) >= 10) / n, 3) if n else None,
            "minutes": round(sum(r["minutes"] or 0 for r in rs) / n, 1) if n else None,
            "fps": fps, "fps_low": low, "fps_pcs": fps_pcs, "fps_fg": _per_pc_fg(rs),
            **_usage(rs),
        }
    return out


def _today_start():
    """A meia-noite de hoje em Brasília (sem horário de verão), em segundos."""
    brt = timezone(timedelta(hours=-3))
    return datetime.now(brt).replace(hour=0, minute=0, second=0, microsecond=0).timestamp()


def players(days=30):
    """Quantos PCs jogaram pelo launcher nos últimos `days` dias (para o aviso da caixinha: "se cada um mandasse R$ 1")."""
    since = time.time() - days * 86400
    with _db_lock:
        row = db().execute("SELECT COUNT(DISTINCT pc) FROM sessions WHERE ts>=?", (since,)).fetchone()
    return int(row[0] or 0)


def summary(days=30, limit=60):
    """Tudo para o painel e para a API de leitura: compatibilidade por placa e port, e os erros mais comuns.
    days=1 é "Hoje": desde a meia-noite de Brasília (não as últimas 24 horas), com o dia hora a hora."""
    since = _today_start() if days == 1 else time.time() - days * 86400
    with _db_lock:
        c = db()
        comp = [dict(r) for r in c.execute("""
            SELECT MAX(gpu) AS gpu, gpu_key, port,
                   COUNT(DISTINCT pc) AS pcs,
                   COUNT(DISTINCT CASE WHEN result IN ('ok','caiu') AND minutes >= 3 THEN pc END) AS pcs_ok,
                   COUNT(DISTINCT CASE WHEN result = 'nao_abriu' THEN pc END) AS pcs_fail,
                   COUNT(*) AS sessions, SUM(CASE WHEN result='caiu' THEN 1 ELSE 0 END) AS crashes,
                   ROUND(AVG(vram), 0) AS vram, ROUND(AVG(ram), 0) AS ram
            FROM sessions WHERE ts>=? GROUP BY gpu_key, port ORDER BY pcs DESC, sessions DESC LIMIT 400""", (since,))]
        played = c.execute("""SELECT gpu, gpu_key, port, version, pc, fps_avg, fps_low, fps_fg, minutes, samples, active_minutes, settings,
                                     ram_game, commit_game, vram_game, ram_free_min, commit_free_min FROM sessions
                              WHERE ts>=? AND result IN ('ok','caiu')""", (since,)).fetchall()
        # FPS, FPS mínimo e minutos: média de cada PC, depois entre os PCs (abrir o jogo muitas vezes não pesa mais)
        by_combo = {}
        for p in played:
            by_combo.setdefault((p["gpu_key"], p["port"]), []).append(p)
        for r in comp:
            r["fps"], r["fps_low"], r["minutes"], _ = _per_pc(by_combo.get((r["gpu_key"], r["port"]), []))
            r["fps_fg"] = _per_pc_fg(by_combo.get((r["gpu_key"], r["port"]), []))
            r.update(_usage(by_combo.get((r["gpu_key"], r["port"]), [])))
        # as configurações: por placa, port e opções principais, com o FPS (também por PC)
        by_cfg = {}
        for p in played:
            by_cfg.setdefault((p["gpu_key"], p["port"], config_label(p["port"], p["settings"])), []).append(p)
        configs = []
        for (gk, port, label), rows in by_cfg.items():
            fps, low, minutes, pcs = _per_pc(rows)
            if pcs:
                configs.append({"gpu": max(r["gpu"] or "" for r in rows), "gpu_key": gk, "port": port, "config": label,
                                "pcs": pcs, "sessions": len(rows), "fps": fps, "fps_low": low, "fps_fg": _per_pc_fg(rows),
                                "minutes": minutes})
        configs.sort(key=lambda x: (x["gpu_key"], x["port"], -(x["fps"] or 0)))
        errs = []
        closed_early = 0
        closed_reasons = {}  # o que a pessoa respondeu ao fechar cedo ("tela preta", "travou", "só testando")
        for r in c.execute("""
            SELECT e.sig, e.kind, e.known, e.message, e.first, e.last, e.count, COUNT(h.sig) AS recent, COUNT(DISTINCT h.pc) AS pcs
            FROM errors e LEFT JOIN error_hits h ON h.sig=e.sig AND h.ts>=?
            GROUP BY e.sig HAVING recent > 0 ORDER BY recent DESC LIMIT ?""", (since, limit)):
            e = dict(r)
            e["ports"] = {p: n for p, n in c.execute(
                "SELECT port, COUNT(*) FROM error_hits WHERE sig=? AND ts>=? GROUP BY port ORDER BY 2 DESC", (r["sig"], since))}
            e["gpus"] = {g: n for g, n in c.execute(
                "SELECT gpu, COUNT(*) FROM error_hits WHERE sig=? AND ts>=? GROUP BY gpu_key ORDER BY 2 DESC LIMIT 8", (r["sig"], since))}
            e["versions"] = {v: n for v, n in c.execute(
                "SELECT version, COUNT(*) FROM error_hits WHERE sig=? AND ts>=? GROUP BY version ORDER BY 2 DESC LIMIT 5", (r["sig"], since))}
            e["logs"] = c.execute("SELECT COUNT(*) FROM error_logs WHERE sig=?", (r["sig"],)).fetchone()[0]
            if _closed_early(e["kind"]):
                closed_early += e["recent"]  # não é erro: só a conta, para o painel dizer quantos foram
                reason = e["kind"].split(":", 1)[1].strip() if ":" in e["kind"] else ""
                if reason:
                    closed_reasons[reason] = closed_reasons.get(reason, 0) + e["recent"]
                continue
            errs.append(e)
        # "fechou logo depois de abrir" por port, com os motivos que a pessoa respondeu: o Donnie tinha 59% de partidas
        # curtas contra 39% do sixmoon com o mesmo motor (04/12), e o total junto não dizia de qual port vinha cada uma
        closed_by_port = {}
        for r in c.execute("""
            SELECT h.port AS port, e.kind AS kind, COUNT(*) AS n FROM error_hits h JOIN errors e ON e.sig = h.sig
            WHERE h.ts>=? AND e.kind LIKE 'O jogo fechou logo depois de abrir%' GROUP BY h.port, e.kind""", (since,)):
            x = closed_by_port.setdefault(r["port"], {"total": 0, "reasons": {}})
            x["total"] += r["n"]
            reason = r["kind"].split(":", 1)[1].strip() if ":" in r["kind"] else ""
            if reason:
                x["reasons"][reason] = x["reasons"].get(reason, 0) + r["n"]
        # saúde de cada versão de cada port: funcionou (3 min ou mais), fechou logo (menos de 3 min), caiu, não abriu
        versions = [dict(r) for r in c.execute("""
            SELECT port, version, COUNT(DISTINCT pc) AS pcs, COUNT(*) AS sessions,
                   SUM(CASE WHEN result='ok' AND (minutes IS NULL OR minutes >= 3) THEN 1 ELSE 0 END) AS ok,
                   SUM(CASE WHEN result='ok' AND minutes < 3 THEN 1 ELSE 0 END) AS short,
                   SUM(CASE WHEN result='caiu' THEN 1 ELSE 0 END) AS crashed,
                   SUM(CASE WHEN result='nao_abriu' THEN 1 ELSE 0 END) AS failed,
                   SUM(CASE WHEN minutes >= 10 THEN 1 ELSE 0 END) AS long10,
                   MAX(ts) AS last
            FROM sessions WHERE ts>=? AND version != '' GROUP BY port, version
            ORDER BY sessions DESC LIMIT 60""", (since,))]
        # o desempenho de cada versão (as partidas que jogaram): FPS em jogo e com geração de quadros por PC, minutos
        # jogados e a memória que o jogo usou. Para comparar uma versão nova com as anteriores do mesmo port pelo que
        # não depende de como as quedas são contadas.
        by_ver = {}
        for p in played:
            by_ver.setdefault((p["port"], p["version"]), []).append(p)
        for v in versions:
            rows = by_ver.get((v["port"], v["version"]), [])
            v["fps"], v["fps_low"], v["minutes"], v["fps_pcs"] = _per_pc(rows)
            v["fps_fg"] = _per_pc_fg(rows)
            v.update(_usage(rows))
        # por dia (horário de Brasília): PCs diferentes e partidas
        daily = [dict(r) for r in c.execute("""
            SELECT date(ts, 'unixepoch', '-3 hours') AS day, COUNT(DISTINCT pc) AS pcs, COUNT(*) AS sessions,
                   SUM(CASE WHEN result IN ('caiu','nao_abriu') THEN 1 ELSE 0 END) AS failed
            FROM sessions WHERE ts>=? GROUP BY day ORDER BY day""", (since,))]
        # Hoje: hora a hora (Brasília), com os ports de cada hora
        hourly = None
        if days == 1:
            hourly = [dict(r) for r in c.execute("""
                SELECT CAST(strftime('%H', ts, 'unixepoch', '-3 hours') AS INTEGER) AS hour, COUNT(DISTINCT pc) AS pcs,
                       COUNT(*) AS sessions,
                       SUM(CASE WHEN result='caiu' THEN 1 ELSE 0 END) AS crashed,
                       SUM(CASE WHEN result='nao_abriu' THEN 1 ELSE 0 END) AS failed,
                       ROUND(SUM(COALESCE(minutes, 0)), 0) AS minutes
                FROM sessions WHERE ts>=? GROUP BY hour ORDER BY hour""", (since,))]
            ports_by_hour = {}
            for r in c.execute("""
                SELECT CAST(strftime('%H', ts, 'unixepoch', '-3 hours') AS INTEGER) AS hour, port, COUNT(DISTINCT pc) AS pcs
                FROM sessions WHERE ts>=? GROUP BY hour, port""", (since,)):
                ports_by_hour.setdefault(r["hour"], {})[r["port"]] = r["pcs"]
            for h in hourly:
                h["ports"] = ports_by_hour.get(h["hour"], {})
        totals = dict(c.execute("""
            SELECT COUNT(DISTINCT pc) AS pcs, COUNT(*) AS sessions,
                   SUM(CASE WHEN result='ok' THEN 1 ELSE 0 END) AS ok,
                   SUM(CASE WHEN result='caiu' THEN 1 ELSE 0 END) AS crashed,
                   SUM(CASE WHEN result='nao_abriu' THEN 1 ELSE 0 END) AS failed
            FROM sessions WHERE ts>=?""", (since,)).fetchone())
        modmenu = mod_menu_summary(c, since)
    return {"days": days, "generated": time.time(), "totals": totals, "compat": comp, "configs": configs, "modmenu": modmenu,
            "versions": versions, "daily": daily, "hourly": hourly,
            "now_hour": datetime.now(timezone(timedelta(hours=-3))).hour, "errors": errs, "closed_early_reports": closed_early,
            "closed_early_reasons": closed_reasons, "closed_early_by_port": closed_by_port, "port_names": PORT_NAMES}


def error_logs(sig):
    """Os logs guardados de um erro (com os detalhes do PC e da partida) e o resumo de todas as ocorrências."""
    with _db_lock:
        c = db()
        logs = [dict(r) for r in c.execute(
            "SELECT ts, port, version, gpu, message, log, extra FROM error_logs WHERE sig=? ORDER BY ts DESC", (sig,))]
        since = time.time() - 30 * 86400
        def top(col):
            return [{"name": r[0], "count": r[1]} for r in c.execute(
                f"SELECT {col}, COUNT(*) FROM error_hits WHERE sig=? AND ts>=? AND {col} IS NOT NULL AND {col} != '' "
                f"GROUP BY {col} ORDER BY 2 DESC LIMIT 8", (sig, since))]
        summary = {"gpus": top("gpu"), "drivers": top("driver"), "versions": top("version"), "launchers": top("launcher"),
                   "pcs": c.execute("SELECT COUNT(DISTINCT pc) FROM error_hits WHERE sig=? AND ts>=?", (sig, since)).fetchone()[0],
                   "count": c.execute("SELECT COUNT(*) FROM error_hits WHERE sig=? AND ts>=?", (sig, since)).fetchone()[0]}
        row = c.execute("SELECT kind, message, first, last, known FROM errors WHERE sig=?", (sig,)).fetchone()
    for l in logs:
        try:
            l["extra"] = json.loads(l["extra"]) if l["extra"] else {}
        except ValueError:
            l["extra"] = {}
    return {"error": dict(row) if row else None, "summary": summary, "logs": logs}


def public_issues(port, days=7, limit=8):
    """
    Público (a aba RELATÓRIOS do launcher, para a comunidade e os autores dos ports): os problemas mais comuns de um
    port, juntos e sem nada de ninguém: o tipo, a primeira linha (sem caminhos de pasta), quantas vezes, em quantos PCs,
    as placas, os drivers e as versões do port.
    """
    port = port_of(port)
    since = time.time() - days * 86400
    with _db_lock:
        c = db()
        rows = c.execute("""
            SELECT e.sig, e.kind, e.known, e.message, COUNT(*) AS n, COUNT(DISTINCT h.pc) AS pcs, MAX(h.ts) AS last
            FROM error_hits h JOIN errors e ON e.sig = h.sig
            WHERE h.port=? AND h.ts>=? GROUP BY e.sig ORDER BY pcs DESC, n DESC LIMIT 40""", (port, since)).fetchall()
        out = []
        for r in rows:
            if _closed_early(r["kind"]) or len(out) >= limit:
                continue
            def top(col):
                return [{"name": x[0], "count": x[1]} for x in c.execute(
                    f"SELECT {col}, COUNT(*) FROM error_hits WHERE sig=? AND port=? AND ts>=? AND {col} IS NOT NULL AND {col} != '' "
                    f"GROUP BY {col} ORDER BY 2 DESC LIMIT 5", (r["sig"], port, since))]
            line = _error_key(r["message"] or "").split("\n")[0]
            line = re.sub(r"[A-Za-z]:\\(?:[^\\'\"\r\n:]+\\)*", "<pasta>\\\\", line)[:220]
            out.append({"kind": r["kind"], "known": r["known"], "line": line, "count": r["n"], "pcs": r["pcs"], "last": r["last"],
                        "gpus": top("gpu"), "drivers": top("driver"), "versions": top("version")})
        totals = dict(c.execute("""SELECT COUNT(*) AS sessions, SUM(CASE WHEN result IN ('caiu','nao_abriu') THEN 1 ELSE 0 END) AS failed,
                                          COUNT(DISTINCT pc) AS pcs FROM sessions WHERE port=? AND ts>=?""", (port, since)).fetchone())
    return {"port": port, "name": PORT_NAMES.get(port, port), "days": days, "totals": totals, "issues": out}
