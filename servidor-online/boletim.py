"""
Boletim do dia no Discord (DISCORD_WEBHOOK): uma mensagem por dia, para a comunidade, com como foram as últimas 24
horas de quem joga pelo launcher: quantos PCs jogaram, o pico de online, e para cada port quantas partidas rodaram
bem, o FPS em jogo e a versão mais estável. Só números juntos: nada de erro, log, placa de alguém ou código de PC.

Sai uma vez por dia na hora BOLETIM_HORA (horário de Brasília, padrão 21). O dia já mandado fica no banco: reiniciar
ou fazer deploy não manda de novo.
"""

import json
import os
import threading
import time
import urllib.request
from datetime import datetime, timedelta, timezone

import relatorios

WEBHOOK = os.environ.get("DISCORD_WEBHOOK", "")
try:
    HOUR = max(0, min(23, int(os.environ.get("BOLETIM_HORA", "21"))))
except ValueError:
    HOUR = 21
BRT = timezone(timedelta(hours=-3))          # Brasília (sem horário de verão)
PORT_ORDER = ["nvidia", "amd", "sixmoon", "donnie", "donnieamd", "darner", "coolfox", "foxhound", "vamd", "mandy", "jaxenv", "scarlett", "revictory", "oldwolf", "belobug", "larp", "larpamd", "sandbar", "minivi", "turing", "leila", "whipamd", "whipnv", "xmem"]
MIN_SESSIONS = 5                             # port com menos partidas que isso no dia não entra (número sem sentido)

_peak = {"day": None, "online": 0, "playing": 0}
_peak_lock = threading.Lock()


def note_counts(online, playing):
    """O online agora (chamado pelo contador a cada mudança): guarda o pico do dia."""
    day = datetime.now(BRT).date()
    with _peak_lock:
        if _peak["day"] != day:
            _peak.update(day=day, online=0, playing=0)
        _peak["online"] = max(_peak["online"], online)
        _peak["playing"] = max(_peak["playing"], playing)


def _rate(ok, total):
    return round(100 * ok / total) if total else None


def stats(now=None):
    """As últimas 24 horas (e as 24 de antes, para comparar)."""
    now = now or time.time()
    since, before = now - 86400, now - 2 * 86400
    with relatorios._db_lock:
        c = relatorios.db()
        rows = c.execute("""SELECT ts, pc, port, version, gpu_key, result, fps_avg, fps_low, fps_fg, minutes, samples,
                                   active_minutes FROM sessions WHERE ts >= ?""", (before,)).fetchall()
    today = [r for r in rows if r["ts"] >= since]
    yesterday = [r for r in rows if r["ts"] < since]
    ports = {}
    for port in PORT_ORDER:
        rs = [r for r in today if r["port"] == port]
        if len(rs) < MIN_SESSIONS:
            continue
        bad = sum(1 for r in rs if r["result"] in ("caiu", "nao_abriu"))
        fps, _, _, fps_pcs = relatorios._per_pc(rs)
        by_ver = {}
        for r in rs:
            if r["version"]:
                by_ver.setdefault(r["version"], []).append(r)
        # a versão mais estável: a que menos caiu ou deixou de abrir, entre as bem usadas no dia (pelo menos 20
        # partidas e 10% das do port). Com poucas partidas, um "100%" de 6 partidas numa versão velha engana.
        need = max(20, len(rs) * 0.1)
        solid = [(v, sum(1 for r in vs if r["result"] in ("caiu", "nao_abriu")) / len(vs), len(vs))
                 for v, vs in by_ver.items() if len(vs) >= need]
        # (só com duas ou mais versões em uso: com uma só, "a mais estável" não diz nada)
        best = min(solid, key=lambda x: (x[1], -x[2]), default=None) if len(solid) >= 2 else None
        most = max(by_ver.items(), key=lambda kv: len(kv[1]), default=(None, []))[0]
        ports[port] = {"pcs": len({r["pc"] for r in rs}), "sessions": len(rs), "ok_rate": _rate(len(rs) - bad, len(rs)),
                       "fps": fps, "fps_fg": relatorios._per_pc_fg(rs), "fps_pcs": fps_pcs,
                       "best_version": best[0] if best else None,
                       "best_rate": round(100 * (1 - best[1])) if best else None, "best_sessions": best[2] if best else 0,
                       "most_used": most, "hours": round(sum(r["minutes"] or 0 for r in rs) / 60)}
    # as placas que mais jogaram (com o FPS em jogo delas, no port em que mais jogaram)
    gpus = {}
    for r in today:
        if r["gpu_key"]:
            gpus.setdefault(r["gpu_key"], set()).add(r["pc"])
    top = []
    for key, pcs in sorted(gpus.items(), key=lambda kv: -len(kv[1]))[:3]:
        rs = [r for r in today if r["gpu_key"] == key]
        with relatorios._db_lock:
            name = relatorios.db().execute("SELECT gpu FROM sessions WHERE gpu_key=? AND gpu != '' ORDER BY ts DESC LIMIT 1",
                                           (key,)).fetchone()
        fps, _, _, _ = relatorios._per_pc(rs)
        top.append({"gpu": (name["gpu"] if name else key), "pcs": len(pcs), "fps": fps})
    with _peak_lock:
        peak = {"online": _peak["online"], "playing": _peak["playing"]}
    return {"pcs": len({r["pc"] for r in today}), "pcs_before": len({r["pc"] for r in yesterday}),
            "sessions": len(today), "minutes": round(sum(r["minutes"] or 0 for r in today)),
            "peak": peak, "ports": ports, "top_gpus": top}


def _short_gpu(name):
    for junk in ("NVIDIA ", "GeForce ", "AMD ", "Radeon ", "(TM)", "Graphics"):
        name = name.replace(junk, "")
    return " ".join(name.split()) or "?"


def message(s, day=None):
    """O boletim como mensagem do Discord (embed nas cores do launcher)."""
    day = day or datetime.now(BRT)
    delta = s["pcs"] - s["pcs_before"]
    trend = f" ({'+' if delta >= 0 else ''}{delta} que ontem)" if s["pcs_before"] else ""
    hours = s["minutes"] // 60
    lines = [f"🎮 **{s['pcs']}** PCs jogaram pelo launcher{trend}",
             f"🕹️ **{s['sessions']}** partidas · **{f'{hours:,}'.replace(',', '.')}** horas de jogo, somando todo mundo"]
    if s["peak"]["online"]:
        lines.append(f"🟢 Pico de **{s['peak']['online']}** online e de **{s['peak']['playing']}** jogando")
    fields = []
    for port in PORT_ORDER:
        p = s["ports"].get(port)
        if not p:
            continue
        rate = p["ok_rate"]
        icon = "🟢" if rate is not None and rate >= 85 else "🟡" if rate is not None and rate >= 65 else "🔴"
        v = [f"{icon} **{rate}%** das partidas rodaram sem cair", f"{p['pcs']} PCs · {p['sessions']} partidas"]
        if p["fps"] is not None:
            v.append(f"⚡ ~**{round(p['fps'])} FPS** em jogo" + (f" (~{round(p['fps_fg'])} com frame gen)" if p["fps_fg"] else ""))
        if p["best_version"]:
            v.append(f"✅ Mais estável: **{p['best_version']}** ({p['best_rate']}% de {p['best_sessions']} partidas)")
        fields.append({"name": relatorios.PORT_NAMES[port], "value": "\n".join(v)[:1000], "inline": True})
    if s["top_gpus"]:
        top = "\n".join(f"**{_short_gpu(g['gpu'])}** · {g['pcs']} PCs" + (f" · ~{round(g['fps'])} FPS" if g["fps"] else "")
                        for g in s["top_gpus"])
        fields.append({"name": "Placas que mais jogaram", "value": top[:1000], "inline": False})
    embed = {
        "title": f"📊 Boletim do dia · {day:%d/%m}",
        "description": "\n".join(lines),
        "color": 0xFF2A6D,
        "fields": fields,
        "footer": {"text": "Últimas 24 horas · números juntos e anônimos de quem joga pelo Launcher do Rafa. "
                           "\"Sem cair\" não conta quem fechou o jogo de propósito."},
    }
    return {"username": "Launcher do Rafa", "embeds": [embed], "allowed_mentions": {"parse": []}}


def post(payload):
    if not WEBHOOK.startswith("https://discord.com/api/webhooks/"):
        return False
    req = urllib.request.Request(WEBHOOK, data=json.dumps(payload).encode(), method="POST", headers={
        "Content-Type": "application/json", "User-Agent": "LauncherDoRafaOnline"})
    urllib.request.urlopen(req, timeout=20).close()
    return True


def _sent_day():
    with relatorios._db_lock:
        c = relatorios.db()
        c.execute("CREATE TABLE IF NOT EXISTS meta (k TEXT PRIMARY KEY, v TEXT)")
        r = c.execute("SELECT v FROM meta WHERE k='boletim'").fetchone()
        return r["v"] if r else None


def _mark_sent(day):
    with relatorios._db_lock:
        c = relatorios.db()
        c.execute("INSERT OR REPLACE INTO meta (k, v) VALUES ('boletim', ?)", (day,))
        c.commit()


def loop():
    """A cada minuto: passou da hora e o boletim de hoje ainda não saiu? Manda."""
    while True:
        try:
            now = datetime.now(BRT)
            today = now.strftime("%Y-%m-%d")
            if now.hour >= HOUR and _sent_day() != today:
                s = stats()
                if s["sessions"] and post(message(s, now)):
                    _mark_sent(today)
        except Exception:
            pass  # Discord fora: tenta de novo no próximo minuto
        time.sleep(60)
