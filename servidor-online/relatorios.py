"""
Relatórios do Launcher do Rafa: os erros (agrupados por tipo) e as partidas (funcionou ou não, com o desempenho),
para saber de verdade em que PCs cada port roda, a que FPS, e o que mais quebra.

Guardado num SQLite (DATA_DIR/relatorios.db; no Easypanel, monte um volume em /data para não perder num deploy).
Nada que identifique a pessoa: o código do PC chega sorteado pelo launcher e ainda passa por um hash aqui; IP não
é guardado; o launcher já tira o nome do usuário e do PC dos logs.

Alerta no Discord (DISCORD_WEBHOOK, variável do servidor, nunca no launcher): só quando aparece um tipo de erro
que nunca tinha acontecido, com o log. Os repetidos só somam na conta.
"""

import hashlib
import html
import json
import os
import re
import sqlite3
import threading
import time
import urllib.request
import uuid

DATA_DIR = os.environ.get("DATA_DIR", "/data" if os.path.isdir("/data") else os.path.dirname(os.path.abspath(__file__)))
DB_PATH = os.path.join(DATA_DIR, "relatorios.db")
ADMIN_KEY = os.environ.get("ADMIN_KEY", "")          # senha do painel e da API de leitura (vazio = painel desligado)
DISCORD_WEBHOOK = os.environ.get("DISCORD_WEBHOOK", "")
LOGS_PER_ERROR = 5                                   # logs de exemplo guardados por tipo de erro (os mais novos)
MAX_LOG = 600_000                                    # bytes de log aceitos por relatório
KEEP_DAYS = 120                                      # depois disso, o detalhe sai (a conta do tipo de erro fica)
PORTS = {"nvidia", "amd", "sixmoon", "coolfox"}
PORT_NAMES = {"nvidia": "Victory NVIDIA", "amd": "RAZDA4A XEN", "sixmoon": "sixmoon", "coolfox": "cool_fox"}
RESULTS = {"ok", "caiu", "nao_abriu"}
# O FPS só conta de partidas com pelo menos 15 leituras "em jogo" (1 minuto jogando de verdade: janela do jogo na
# frente, a pessoa mexendo, o mundo na tela). As partidas de antes dessa medição (samples vazio) não entram no FPS.
MIN_SAMPLES = 15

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
        """)
        # coluna nova (as configurações da partida): bancos criados antes dela ganham agora
        have = {r[1] for r in conn.execute("PRAGMA table_info(sessions)")}
        for col, kind in (("settings", "TEXT"), ("samples", "INTEGER"), ("active_minutes", "REAL")):
            if col not in have:
                conn.execute(f"ALTER TABLE sessions ADD COLUMN {col} {kind}")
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

def add_error(d):
    """Um erro: soma no tipo (sig) e guarda o detalhe. Devolve True se o tipo é novo (para avisar no Discord)."""
    sig = re.sub(r"[^0-9a-f]", "", _s(d.get("sig"), 64).lower())[:64] or hashlib.sha256(
        (_s(d.get("kind")) + "|" + _s(d.get("message"), 400)).encode()).hexdigest()
    now = time.time()
    port, gpu = port_of(d.get("port")), _s(d.get("gpu"))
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
        c.execute("INSERT INTO error_hits VALUES (?,?,?,?,?,?,?,?)",
                  (sig, now, pc_hash(_s(d.get("pc"), 64)), port, _s(d.get("version"), 60), _s(d.get("launcher"), 20), gpu, gpu_key(gpu)))
        if log:
            c.execute("INSERT INTO error_logs (sig, ts, port, version, gpu, message, log) VALUES (?,?,?,?,?,?,?)",
                      (sig, now, port, _s(d.get("version"), 60), gpu, _s(d.get("message"), 2000), log))
            c.execute("DELETE FROM error_logs WHERE sig=? AND id NOT IN (SELECT id FROM error_logs WHERE sig=? ORDER BY ts DESC LIMIT ?)",
                      (sig, sig, LOGS_PER_ERROR))
        c.commit()
    if new and not _s(d.get("known")):
        threading.Thread(target=_alert, args=(sig, d, log), daemon=True).start()
    return new


def add_session(d):
    """Uma partida: funcionou (ok), caiu no meio (caiu) ou não abriu (nao_abriu), com o desempenho."""
    result = d.get("result") if d.get("result") in RESULTS else "ok"
    gpu = _s(d.get("gpu"))
    with _db_lock:
        c = db()
        c.execute("""INSERT INTO sessions (ts, pc, port, version, launcher, gpu, gpu_key, vram, ram, cpu, os, result, minutes,
                     fps_avg, fps_low, known, settings, samples, active_minutes) VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)""", (
            time.time(), pc_hash(_s(d.get("pc"), 64)), port_of(d.get("port")), _s(d.get("version"), 60), _s(d.get("launcher"), 20),
            gpu, gpu_key(gpu), _f(d.get("vram"), 0, 512), _f(d.get("ram"), 0, 4096), _s(d.get("cpu"), 120), _s(d.get("os"), 120),
            result, _f(d.get("minutes"), 0, 100000), _f(d.get("fps_avg"), 0, 1000), _f(d.get("fps_low"), 0, 1000),
            _s(d.get("known"), 40) or None, _settings_json(d.get("settings")),
            int(_f(d.get("samples"), 0, 1e6) or 0) if d.get("samples") is not None else None, _f(d.get("active_minutes"), 0, 100000)))
        c.commit()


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
    "amd": [("XEN_PROFILE", "perfil"), ("XEN_FRAMEGEN", "FSR FG")],
    "coolfox": [("COOLFOX_PROFILE_RESOLVED", "perfil"), ("VICTORY_FRAME_INTERVAL_MS", "limite (ms/quadro)"),
                ("VICTORY_RENDER_SCALE", "escala"), ("VICTORY_OUTPUT", "saída")],
}


def config_label(port, settings_json):
    """'console=series-s · DLSS=performance · FG=2' (só as opções principais; sem configurações: 'padrão')."""
    try:
        cfg = json.loads(settings_json) if settings_json else {}
    except ValueError:
        cfg = {}
    parts = [f"{name}={cfg[k]}" for k, name in MAIN_SETTINGS.get(port, []) if cfg.get(k)]
    return " · ".join(parts) if parts else "padrão"


def _per_pc(rows):
    """Média de cada PC primeiro, depois a média entre os PCs: quem abre o jogo 50 vezes não pesa 50 vezes mais."""
    by_pc = {}
    for r in rows:
        if r["fps_avg"] is None or r["samples"] is None or r["samples"] < MIN_SAMPLES:
            continue  # sem 1 minuto jogando de verdade (ou de antes dessa medição): não vale como FPS em jogo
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
    if not DISCORD_WEBHOOK.startswith("https://discord.com/api/webhooks/"):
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
        req = urllib.request.Request(DISCORD_WEBHOOK, data=body, method="POST", headers={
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
    conseguiram e o FPS médio. Só números juntos, nada de cada pessoa."""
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
                   SUM(CASE WHEN result = 'caiu' THEN 1 ELSE 0 END) AS crashes
            FROM sessions WHERE gpu_key=? AND ts>=? GROUP BY port""", (key, since)).fetchall()
        played = db().execute("""SELECT port, pc, fps_avg, fps_low, minutes, samples, active_minutes FROM sessions
                                 WHERE gpu_key=? AND ts>=? AND result IN ('ok','caiu')""", (key, since)).fetchall()
    for r in rows:
        fps, low, _, _ = _per_pc([p for p in played if p["port"] == r["port"]])
        out[r["port"]] = {"pcs_ok": r["pcs_ok"], "pcs_fail": r["pcs_fail"], "sessions": r["sessions"], "crashes": r["crashes"],
                          "fps": fps, "fps_low": low}
    return {"gpu": gpu, "ports": out}


def summary(days=30, limit=60):
    """Tudo para o painel e para a API de leitura: compatibilidade por placa e port, e os erros mais comuns."""
    since = time.time() - days * 86400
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
        played = c.execute("""SELECT gpu, gpu_key, port, pc, fps_avg, fps_low, minutes, samples, active_minutes, settings FROM sessions
                              WHERE ts>=? AND result IN ('ok','caiu')""", (since,)).fetchall()
        # FPS, FPS mínimo e minutos: média de cada PC, depois entre os PCs (abrir o jogo muitas vezes não pesa mais)
        by_combo = {}
        for p in played:
            by_combo.setdefault((p["gpu_key"], p["port"]), []).append(p)
        for r in comp:
            r["fps"], r["fps_low"], r["minutes"], _ = _per_pc(by_combo.get((r["gpu_key"], r["port"]), []))
        # as configurações: por placa, port e opções principais, com o FPS (também por PC)
        by_cfg = {}
        for p in played:
            by_cfg.setdefault((p["gpu_key"], p["port"], config_label(p["port"], p["settings"])), []).append(p)
        configs = []
        for (gk, port, label), rows in by_cfg.items():
            fps, low, minutes, pcs = _per_pc(rows)
            if pcs:
                configs.append({"gpu": max(r["gpu"] or "" for r in rows), "gpu_key": gk, "port": port, "config": label,
                                "pcs": pcs, "sessions": len(rows), "fps": fps, "fps_low": low, "minutes": minutes})
        configs.sort(key=lambda x: (x["gpu_key"], x["port"], -(x["fps"] or 0)))
        errs = []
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
            errs.append(e)
        totals = dict(c.execute("""
            SELECT COUNT(DISTINCT pc) AS pcs, COUNT(*) AS sessions,
                   SUM(CASE WHEN result='ok' THEN 1 ELSE 0 END) AS ok,
                   SUM(CASE WHEN result='caiu' THEN 1 ELSE 0 END) AS crashed,
                   SUM(CASE WHEN result='nao_abriu' THEN 1 ELSE 0 END) AS failed
            FROM sessions WHERE ts>=?""", (since,)).fetchone())
    return {"days": days, "totals": totals, "compat": comp, "configs": configs, "errors": errs}


def error_logs(sig):
    with _db_lock:
        return [dict(r) for r in db().execute(
            "SELECT ts, port, version, gpu, message, log FROM error_logs WHERE sig=? ORDER BY ts DESC", (sig,))]


# ------------------------------------------------------------------ painel (HTML simples, com a senha)

_CSS = """
:root{color-scheme:dark}body{background:#0d0619;color:#eee;font:14px/1.45 system-ui,Segoe UI,sans-serif;margin:0;padding:20px}
h1{font-size:18px;color:#ff7aa2;letter-spacing:2px}h2{font-size:14px;color:#ff7aa2;letter-spacing:1.5px;margin-top:28px}
table{border-collapse:collapse;width:100%;font-size:13px}th,td{padding:6px 8px;border-bottom:1px solid #2a1d40;text-align:left;vertical-align:top}
th{color:#aaa;font-weight:600;position:sticky;top:0;background:#0d0619}.n{text-align:right;font-variant-numeric:tabular-nums}
.ok{color:#3ddc97}.bad{color:#ff5c7a}.warn{color:#ffd166}.dim{color:#888}code{white-space:pre-wrap;color:#ccc;font-size:12px}
.cards{display:flex;gap:12px;flex-wrap:wrap}.card{background:#1a1030;border-radius:10px;padding:10px 14px}.card b{font-size:20px;display:block}
a{color:#ffb36b}nav a{margin-right:14px}
"""


def _ago(ts):
    s = time.time() - ts
    return f"{int(s // 60)} min" if s < 3600 else f"{int(s // 3600)} h" if s < 86400 else f"{int(s // 86400)} d"


def painel(key, days):
    data = summary(days)
    e = html.escape
    t = data["totals"]
    q = f"key={e(key)}"
    out = [f"<!doctype html><meta charset=utf-8><meta name=viewport content='width=device-width'><title>Painel do Launcher</title>",
           f"<style>{_CSS}</style><h1>PAINEL DO LAUNCHER DO RAFA</h1>",
           f"<nav>Últimos: <a href='?{q}&dias=1'>1 dia</a><a href='?{q}&dias=7'>7 dias</a><a href='?{q}&dias=30'>30 dias</a>"
           f"<a href='?{q}&dias=120'>120 dias</a> · <a href='/api/resumo?{q}&dias={days}'>JSON</a></nav>",
           f"<div class=cards><div class=card><b>{t['pcs'] or 0}</b>PCs</div><div class=card><b>{t['sessions'] or 0}</b>partidas</div>"
           f"<div class=card><b class=ok>{t['ok'] or 0}</b>funcionaram</div><div class=card><b class=warn>{t['crashed'] or 0}</b>caíram no meio</div>"
           f"<div class=card><b class=bad>{t['failed'] or 0}</b>não abriram</div></div>",
           "<p class=dim>FPS em jogo: medido a cada 4 s só com a pessoa jogando de verdade (janela do jogo na frente, mexendo no "
           "teclado, mouse ou controle, e com o mundo na tela: menus, pausa e telas de carregamento ficam de fora), sem o "
           "primeiro minuto. Média de cada PC, depois entre os PCs; só partidas com pelo menos 1 minuto jogando. FPS mínimo: "
           "os 10% piores. No RAZDA4A XEN não tem (ele não mostra o FPS no título da janela).</p>"
           "<h2>COMPATIBILIDADE POR PLACA</h2><table><tr><th>Placa</th><th>Port</th><th class=n>PCs</th><th class=n>rodaram</th>"
           "<th class=n>não abriram</th><th class=n>partidas</th><th class=n>caíram</th><th class=n>FPS em jogo</th><th class=n>FPS mínimo</th>"
           "<th class=n>min jogando</th><th class=n>VRAM</th><th class=n>RAM</th></tr>"]
    for r in data["compat"]:
        out.append(f"<tr><td>{e(r['gpu'] or '?')}</td><td>{e(PORT_NAMES.get(r['port'], r['port']))}</td><td class=n>{r['pcs']}</td>"
                   f"<td class='n ok'>{r['pcs_ok']}</td><td class='n bad'>{r['pcs_fail']}</td><td class=n>{r['sessions']}</td>"
                   f"<td class='n warn'>{r['crashes']}</td><td class=n>{r['fps'] or '–'}</td><td class=n>{r['fps_low'] or '–'}</td>"
                   f"<td class=n>{r['minutes'] or '–'}</td><td class=n>{r['vram'] or '–'}</td><td class=n>{r['ram'] or '–'}</td></tr>")
    out.append("</table><h2>CONFIGURAÇÕES POR PLACA (FPS EM JOGO DE CADA UMA)</h2><table><tr><th>Placa</th><th>Port</th><th>Configuração</th>"
               "<th class=n>PCs</th><th class=n>partidas</th><th class=n>FPS em jogo</th><th class=n>FPS mínimo</th><th class=n>min jogando</th></tr>")
    for r in data["configs"]:
        out.append(f"<tr><td>{e(r['gpu'] or '?')}</td><td>{e(PORT_NAMES.get(r['port'], r['port']))}</td><td>{e(r['config'])}</td>"
                   f"<td class=n>{r['pcs']}</td><td class=n>{r['sessions']}</td><td class=n>{r['fps'] or '–'}</td>"
                   f"<td class=n>{r['fps_low'] or '–'}</td><td class=n>{r['minutes'] or '–'}</td></tr>")
    out.append("</table><h2>ERROS (MAIS COMUNS PRIMEIRO)</h2><table><tr><th class=n>vezes</th><th class=n>PCs</th><th>Erro</th>"
               "<th>Ports</th><th>Placas</th><th>Versões</th><th>Último</th></tr>")
    for r in data["errors"]:
        tag = f" <span class=dim>[conhecido: {e(r['known'])}]</span>" if r["known"] else ""
        logs = f" · <a href='/painel/logs?{q}&sig={e(r['sig'])}'>{r['logs']} log(s)</a>" if r["logs"] else ""
        out.append(f"<tr><td class=n>{r['recent']}</td><td class=n>{r['pcs']}</td><td><b>{e(r['kind'] or '')}</b>{tag}{logs}<br>"
                   f"<code>{e((r['message'] or '')[:400])}</code></td>"
                   f"<td>{'<br>'.join(f'{e(PORT_NAMES.get(p, p))}: {n}' for p, n in r['ports'].items())}</td>"
                   f"<td>{'<br>'.join(f'{e(g or chr(63))}: {n}' for g, n in r['gpus'].items())}</td>"
                   f"<td>{'<br>'.join(f'{e(v or chr(63))}: {n}' for v, n in r['versions'].items())}</td><td>{_ago(r['last'])}</td></tr>")
    out.append("</table>")
    return "".join(out)


def painel_logs(key, sig):
    e = html.escape
    out = [f"<!doctype html><meta charset=utf-8><title>Logs</title><style>{_CSS}</style>",
           f"<p><a href='/painel?key={e(key)}'>← voltar</a></p>"]
    for r in error_logs(sig):
        out.append(f"<h2>{e(PORT_NAMES.get(r['port'], r['port']))} {e(r['version'] or '')} · {e(r['gpu'] or '')} · há {_ago(r['ts'])}</h2>"
                   f"<code>{e(r['message'] or '')}</code><details><summary>log</summary><code>{e(r['log'] or '')}</code></details>")
    return "".join(out)
