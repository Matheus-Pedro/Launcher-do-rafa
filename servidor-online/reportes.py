"""
Reports (REPORTAR UM PROBLEMA, no launcher): a pessoa conta o que aconteceu, anexa prints e o launcher manda junto o que
ajuda a resolver (o PC sem nada da pessoa, o port e a versão, as configurações, as últimas partidas e o fim do log).
No painel (aba REPORTS): ler, ver os prints e o log, responder, marcar como resolvido e apagar. A resposta aparece no
launcher da pessoa (MEUS REPORTS), sem precisar de Discord.

Envio em duas partes (cada print pode ter alguns MB):
  POST /reportes/enviar   JSON {uid, port, version, texto, contato, pc, contexto, log, prints}  -> {id, token}
  POST /reportes/print?id=&token=&n=   o corpo é a imagem (PNG, JPG, WEBP, GIF ou BMP)
  GET  /reportes/meus?uid=             os reports deste PC (status e a resposta)

Guardado em DATA_DIR/reportes/<id>/ (print-<n>.<ext> e log.txt) e na tabela reportes do relatorios.db.

Contra spam (antispam(), em camadas; cada recusa diz à pessoa o porquê, sem dar a receita de como passar):
  1. PC bloqueado no painel (BLOQUEAR PC): recusado sempre.
  2. O texto: pelo menos 15 letras e 3 palavras, sem letra repetida sem fim, no máximo 2 links.
  3. O mesmo texto (sem acento, maiúscula, pontuação) deste PC nos últimos 7 dias: recusado (é o mesmo report).
  4. O mesmo texto de 3 PCs ou mais na última hora: recusado (enxurrada combinada).
  5. Ritmo deste PC: 2 minutos entre um e outro, REPORT_PER_DAY (3) por dia, no máximo 3 abertos sem resposta.
     PC que nunca jogou pelo launcher (sem nenhuma partida no servidor): só 1 por dia.
  6. Ritmo do IP: 6 por hora. E do servidor todo: REPORT_GLOBAL_HOUR (60) por hora e REPORT_MAX_OPEN (400) abertos.
  7. Prints: só com o token do report, até 1 hora depois dele, e só imagem de verdade (pelos primeiros bytes).
  8. O aviso no Discord: no máximo 10 por hora (o resto fica só no painel).
Limites: REPORT_MAX_PRINTS (4) prints de até REPORT_PRINT_MB (8) MB.
"""
import hashlib
import json
import re
import unicodedata
import os
import secrets
import shutil
import threading
import time
import urllib.request

import relatorios

DIR = os.path.join(relatorios.DATA_DIR, "reportes")
MAX_PRINTS = int(os.environ.get("REPORT_MAX_PRINTS", "4"))
PRINT_MB = int(os.environ.get("REPORT_PRINT_MB", "8"))
PER_DAY = int(os.environ.get("REPORT_PER_DAY", "3"))
PER_DAY_UNKNOWN = 1           # PC que nunca jogou pelo launcher
MAX_OPEN_PER_PC = 3           # abertos sem resposta
MIN_GAP = 120                 # segundos entre um report e outro do mesmo PC
PER_IP_HOUR = 6
GLOBAL_HOUR = int(os.environ.get("REPORT_GLOBAL_HOUR", "60"))
MAX_OPEN = int(os.environ.get("REPORT_MAX_OPEN", "400"))
NOTIFY_PER_HOUR = 10
MAX_TEXT = 3000
MAX_LOG = 600_000
STATUSES = {"aberto", "resolvido"}

_lock = threading.Lock()
_by_ip = {}
_notified = []                # quando foram os últimos avisos no Discord

# o tipo da imagem pelos primeiros bytes (não pelo nome)
_MAGIC = [(b"\x89PNG\r\n\x1a\n", "png"), (b"\xff\xd8\xff", "jpg"), (b"GIF8", "gif"), (b"BM", "bmp")]
_MIME = {"png": "image/png", "jpg": "image/jpeg", "gif": "image/gif", "bmp": "image/bmp", "webp": "image/webp"}


def _uid(uid):
    uid = str(uid or "").strip()[:64]
    return hashlib.sha256(("report:" + uid).encode()).hexdigest()[:24] if len(uid) >= 8 else None


def _db():
    c = relatorios.db()
    c.execute("""CREATE TABLE IF NOT EXISTS reportes (
        id INTEGER PRIMARY KEY AUTOINCREMENT, ts REAL, uid TEXT, port TEXT, version TEXT, launcher TEXT,
        texto TEXT, contato TEXT, pc TEXT, contexto TEXT, prints INTEGER DEFAULT 0, esperados INTEGER DEFAULT 0,
        token TEXT, status TEXT DEFAULT 'aberto', resposta TEXT, resposta_ts REAL, lido INTEGER DEFAULT 0,
        assinatura TEXT, pc_hash TEXT)""")
    c.execute("CREATE TABLE IF NOT EXISTS reportes_bloqueados (uid TEXT PRIMARY KEY, ts REAL, motivo TEXT)")
    c.execute("CREATE INDEX IF NOT EXISTS reportes_uid ON reportes(uid, ts)")
    c.execute("CREATE INDEX IF NOT EXISTS reportes_sig ON reportes(assinatura, ts)")
    return c


def _dir(rid):
    return os.path.join(DIR, str(int(rid)))


def _clean_obj(v, depth=0):
    """Um objeto JSON vindo do launcher, limpo: textos curtos, no máximo 80 chaves e 3 níveis."""
    if depth > 3:
        return None
    if isinstance(v, dict):
        return {relatorios._s(k, 60): _clean_obj(x, depth + 1) for k, x in list(v.items())[:80]}
    if isinstance(v, list):
        return [_clean_obj(x, depth + 1) for x in v[:30]]
    if isinstance(v, bool) or v is None:
        return v
    if isinstance(v, (int, float)):
        return v
    return relatorios._s(v, 400)


def _allow_ip(ip):
    now = time.time()
    hits = [t for t in _by_ip.get(ip, []) if now - t < 3600]
    if len(hits) >= PER_IP_HOUR:
        _by_ip[ip] = hits
        return False
    hits.append(now)
    _by_ip[ip] = hits
    return True


# ------------------------------------------------------------------ contra spam

_URL = re.compile(r"https?://|www\.|discord\.gg/", re.IGNORECASE)


def signature(texto):
    """O texto sem acento, maiúscula, pontuação e espaço sobrando: dois reports "iguais" dão a mesma assinatura."""
    t = unicodedata.normalize("NFKD", texto.lower())
    t = "".join(ch for ch in t if not unicodedata.combining(ch))
    t = re.sub(r"[^a-z0-9]+", " ", t).strip()
    return hashlib.sha256(t.encode()).hexdigest()[:24]


def text_problem(texto):
    """O que há de errado no texto (para a pessoa), ou None."""
    letters = sum(ch.isalpha() for ch in texto)
    words = len(re.findall(r"\w{2,}", texto))
    if letters < 15 or words < 3:
        return "conte um pouco mais o que aconteceu (pelo menos uma frase)"
    if re.search(r"(.)\1{14,}", texto):
        return "o texto tem caracteres repetidos demais"
    if len(_URL.findall(texto)) > 2:
        return "links demais no texto: mande os prints pelo botão de anexar"
    return None


def antispam(c, me, pc_raw, sig, ip, now):
    """Pode mandar este report agora? None = pode; senão (código, motivo). Chamar com o lock do banco."""
    if c.execute("SELECT 1 FROM reportes_bloqueados WHERE uid=?", (me,)).fetchone():
        return 403, "o envio de reports deste PC foi bloqueado: fale no Discord"
    if c.execute("SELECT 1 FROM reportes WHERE uid=? AND assinatura=? AND ts>?", (me, sig, now - 7 * 86400)).fetchone():
        return 409, "você já mandou esse mesmo report: ele está na fila, e a resposta aparece em MEUS REPORTS"
    if c.execute("SELECT COUNT(DISTINCT uid) FROM reportes WHERE assinatura=? AND ts>?", (sig, now - 3600)).fetchone()[0] >= 3:
        return 429, "muitos reports iguais agora: tente daqui a pouco"
    last = c.execute("SELECT MAX(ts) FROM reportes WHERE uid=?", (me,)).fetchone()[0]
    if last and now - last < MIN_GAP:
        return 429, "espere uns minutos antes de mandar outro report"
    played = bool(c.execute("SELECT 1 FROM sessions WHERE pc=? LIMIT 1", (relatorios.pc_hash(pc_raw),)).fetchone())
    limit = PER_DAY if played else PER_DAY_UNKNOWN
    if c.execute("SELECT COUNT(*) FROM reportes WHERE uid=? AND ts>?", (me, now - 86400)).fetchone()[0] >= limit:
        return 429, (f"no máximo {limit} report(s) por dia: o seu último está na fila" if played
                     else "no máximo 1 report por dia até você jogar pelo launcher")
    if c.execute("SELECT COUNT(*) FROM reportes WHERE uid=? AND status='aberto' AND COALESCE(resposta,'')=''",
                 (me,)).fetchone()[0] >= MAX_OPEN_PER_PC:
        return 429, f"você já tem {MAX_OPEN_PER_PC} reports esperando resposta: assim que respondermos, dá para mandar outro"
    if c.execute("SELECT COUNT(*) FROM reportes WHERE ts>?", (now - 3600,)).fetchone()[0] >= GLOBAL_HOUR:
        return 429, "muitos reports chegando agora: tente daqui a pouco"
    if c.execute("SELECT COUNT(*) FROM reportes WHERE status='aberto'").fetchone()[0] >= MAX_OPEN:
        return 429, "a fila de reports está cheia agora: tente amanhã ou fale no Discord"
    with _lock:
        if not _allow_ip(ip):
            return 429, "muitos reports desta internet agora: tente daqui a pouco"
    return None


def create(d, ip):
    """O report (sem os prints). (código, resposta)."""
    pc_raw = relatorios._s(d.get("uid"), 64)
    me = _uid(pc_raw)
    if me is None:
        return 400, {"erro": "launcher sem código"}
    texto = str(d.get("texto") or "").strip()[:MAX_TEXT]
    if (why := text_problem(texto)) is not None:
        return 400, {"erro": why}
    port = relatorios.port_of(d.get("port"))
    try:
        esperados = max(0, min(MAX_PRINTS, int(d.get("prints") or 0)))
    except (TypeError, ValueError):
        esperados = 0
    sig = signature(texto)
    now = time.time()
    with relatorios._db_lock:
        c = _db()
        if (refused := antispam(c, me, pc_raw, sig, ip, now)) is not None:
            return refused[0], {"erro": refused[1]}
        token = secrets.token_hex(16)
        cur = c.execute("""INSERT INTO reportes (ts, uid, port, version, launcher, texto, contato, pc, contexto, esperados, token,
                                                 assinatura, pc_hash)
                           VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?)""",
                        (now, me, port, relatorios._s(d.get("version"), 80), relatorios._s(d.get("launcher"), 20),
                         texto, relatorios._s(d.get("contato"), 80),
                         json.dumps(_clean_obj(d.get("pc") or {}), ensure_ascii=False),
                         json.dumps(_clean_obj(d.get("contexto") or {}), ensure_ascii=False), esperados, token,
                         sig, relatorios.pc_hash(pc_raw)))
        rid = cur.lastrowid
        c.commit()
    log = str(d.get("log") or "")
    if log:
        os.makedirs(_dir(rid), exist_ok=True)
        with open(os.path.join(_dir(rid), "log.txt"), "w", encoding="utf-8") as f:
            f.write(log[-MAX_LOG:])
    if esperados == 0:
        threading.Thread(target=_notify, args=(rid,), daemon=True).start()
    return 200, {"ok": True, "id": rid, "token": token}


def add_print(rid, token, n, length, rfile):
    """Um print do report (o corpo do pedido é a imagem)."""
    try:
        rid, n = int(rid), int(n)
    except (TypeError, ValueError):
        return 400, {"erro": "pedido inválido"}
    if length <= 0 or length > PRINT_MB * 1024 * 1024:
        return 413, {"erro": f"cada print pode ter até {PRINT_MB} MB"}
    with relatorios._db_lock:
        row = _db().execute("SELECT token, esperados, ts FROM reportes WHERE id=?", (rid,)).fetchone()
    if not row or not secrets.compare_digest(str(row["token"] or ""), str(token or "")) or not 0 <= n < row["esperados"]:
        return 403, {"erro": "não é deste report"}
    if time.time() - row["ts"] > 3600:
        return 403, {"erro": "o envio deste report já fechou"}
    data = rfile.read(length)
    if len(data) != length:
        return 400, {"erro": "o envio parou no meio"}
    kind = next((k for m, k in _MAGIC if data.startswith(m)), None)
    if kind is None and data[:4] == b"RIFF" and data[8:12] == b"WEBP":
        kind = "webp"
    if kind is None:
        return 415, {"erro": "só imagens (PNG, JPG, WEBP, GIF ou BMP)"}
    os.makedirs(_dir(rid), exist_ok=True)
    for old in os.listdir(_dir(rid)):
        if old.startswith(f"print-{n}."):
            os.remove(os.path.join(_dir(rid), old))
    with open(os.path.join(_dir(rid), f"print-{n}.{kind}"), "wb") as f:
        f.write(data)
    with relatorios._db_lock:
        c = _db()
        count = sum(1 for x in os.listdir(_dir(rid)) if x.startswith("print-"))
        c.execute("UPDATE reportes SET prints=? WHERE id=?", (count, rid))
        c.commit()
        done = count >= row["esperados"]
    if done:
        threading.Thread(target=_notify, args=(rid,), daemon=True).start()
    return 200, {"ok": True}


def mine(uid):
    """GET /reportes/meus: os reports deste PC (os 20 mais novos), com o status e a resposta."""
    me = _uid(uid)
    if me is None:
        return {"reportes": []}
    with relatorios._db_lock:
        rows = _db().execute("""SELECT id, ts, port, texto, status, resposta, resposta_ts, prints FROM reportes
                                WHERE uid=? ORDER BY ts DESC LIMIT 20""", (me,)).fetchall()
    return {"reportes": [{"id": r["id"], "ts": r["ts"], "port": r["port"], "texto": (r["texto"] or "")[:300],
                          "status": r["status"], "resposta": r["resposta"] or "", "resposta_ts": r["resposta_ts"],
                          "prints": r["prints"]} for r in rows]}


# ------------------------------------------------------------------ painel

def admin_list():
    with relatorios._db_lock:
        c = _db()
        rows = c.execute("SELECT * FROM reportes ORDER BY (status='aberto') DESC, ts DESC LIMIT 300").fetchall()
        blocked = {r["uid"]: r for r in c.execute("SELECT * FROM reportes_bloqueados ORDER BY ts DESC")}
        per_pc = {r[0]: r[1] for r in c.execute("SELECT uid, COUNT(*) FROM reportes WHERE ts>? GROUP BY uid", (time.time() - 7 * 86400,))}
    out = []
    for r in rows:
        d = _dir(r["id"])
        files = sorted(os.listdir(d)) if os.path.isdir(d) else []
        out.append({"id": r["id"], "ts": r["ts"], "port": r["port"], "port_name": relatorios.PORT_NAMES.get(r["port"], r["port"]),
                    "version": r["version"], "launcher": r["launcher"], "texto": r["texto"], "contato": r["contato"],
                    "pc": json.loads(r["pc"] or "{}"), "contexto": json.loads(r["contexto"] or "{}"),
                    "prints": [int(f.split("-")[1].split(".")[0]) for f in files if f.startswith("print-")],
                    "log": "log.txt" in files, "status": r["status"], "resposta": r["resposta"] or "",
                    "resposta_ts": r["resposta_ts"], "lido": bool(r["lido"]), "pc_id": r["uid"][:8],
                    "bloqueado": r["uid"] in blocked, "do_pc_7d": per_pc.get(r["uid"], 0)})
    return {"reportes": out, "abertos": sum(1 for x in out if x["status"] == "aberto"),
            "bloqueados": [{"pc_id": u[:8], "ts": b["ts"], "motivo": b["motivo"] or ""} for u, b in blocked.items()]}


def print_file(rid, n):
    """(caminho, tipo) de um print, ou None."""
    try:
        d = _dir(int(rid))
        n = int(n)
    except (TypeError, ValueError):
        return None
    if not os.path.isdir(d):
        return None
    for f in os.listdir(d):
        if f.startswith(f"print-{n}."):
            return os.path.join(d, f), _MIME.get(f.rsplit(".", 1)[1], "application/octet-stream")
    return None


def log_text(rid):
    try:
        with open(os.path.join(_dir(int(rid)), "log.txt"), encoding="utf-8", errors="replace") as f:
            return f.read()
    except (OSError, TypeError, ValueError):
        return ""


def set_status(rid, status):
    if status not in STATUSES:
        return 400, {"erro": "status inválido"}
    with relatorios._db_lock:
        c = _db()
        n = c.execute("UPDATE reportes SET status=?, lido=1 WHERE id=?", (status, int(rid))).rowcount
        c.commit()
    return (200, {"ok": True}) if n else (404, {"erro": "não achei"})


def mark_read(rid):
    with relatorios._db_lock:
        c = _db()
        c.execute("UPDATE reportes SET lido=1 WHERE id=?", (int(rid),))
        c.commit()
    return 200, {"ok": True}


def answer(rid, text, resolve):
    """A resposta para a pessoa (aparece no launcher dela). Com resolve, marca como resolvido junto."""
    text = str(text or "").strip()[:2000]
    with relatorios._db_lock:
        c = _db()
        n = c.execute("UPDATE reportes SET resposta=?, resposta_ts=?, lido=1, status=CASE WHEN ? THEN 'resolvido' ELSE status END WHERE id=?",
                      (text, time.time() if text else None, 1 if resolve else 0, int(rid))).rowcount
        c.commit()
    return (200, {"ok": True}) if n else (404, {"erro": "não achei"})


def block(rid, on, motivo=""):
    """Bloqueia (ou libera) o PC de um report: os próximos dele são recusados. Bloqueando, os abertos dele somem da fila."""
    with relatorios._db_lock:
        c = _db()
        row = c.execute("SELECT uid FROM reportes WHERE id=?", (int(rid),)).fetchone()
        if not row:
            return 404, {"erro": "não achei"}
        if on:
            c.execute("INSERT OR REPLACE INTO reportes_bloqueados (uid, ts, motivo) VALUES (?,?,?)", (row["uid"], time.time(), str(motivo)[:200]))
            ids = [r[0] for r in c.execute("SELECT id FROM reportes WHERE uid=? AND status='aberto' AND COALESCE(resposta,'')=''", (row["uid"],))]
            c.execute("DELETE FROM reportes WHERE uid=? AND status='aberto' AND COALESCE(resposta,'')=''", (row["uid"],))
        else:
            c.execute("DELETE FROM reportes_bloqueados WHERE uid=?", (row["uid"],))
            ids = []
        c.commit()
    for x in ids:
        shutil.rmtree(_dir(x), ignore_errors=True)
    return 200, {"ok": True, "apagados": len(ids)}


def unblock_uid(uid_prefix):
    """Libera um PC pelo começo do código (o "PC xxxxxxxx" do painel)."""
    with relatorios._db_lock:
        c = _db()
        n = c.execute("DELETE FROM reportes_bloqueados WHERE uid LIKE ?", (str(uid_prefix)[:24] + "%",)).rowcount
        c.commit()
    return (200, {"ok": True}) if n else (404, {"erro": "não achei"})


def delete(rid):
    with relatorios._db_lock:
        c = _db()
        n = c.execute("DELETE FROM reportes WHERE id=?", (int(rid),)).rowcount
        c.commit()
    shutil.rmtree(_dir(int(rid)), ignore_errors=True)
    return (200, {"ok": True}) if n else (404, {"erro": "não achei"})


def _notify(rid):
    """Report novo: avisa no canal de alertas do Discord (se configurado), sem o log nem os prints."""
    hook = relatorios.DISCORD_ALERTS_WEBHOOK
    if not hook.startswith("https://discord.com/api/webhooks/"):
        return
    with _lock:  # no máximo NOTIFY_PER_HOUR avisos por hora: uma enxurrada não lota o canal
        now = time.time()
        _notified[:] = [t for t in _notified if now - t < 3600]
        if len(_notified) >= NOTIFY_PER_HOUR:
            return
        _notified.append(now)
    try:
        with relatorios._db_lock:
            r = _db().execute("SELECT * FROM reportes WHERE id=?", (rid,)).fetchone()
        if not r:
            return
        pc = json.loads(r["pc"] or "{}")
        text = (f"**📝 Report #{rid}** · {relatorios.PORT_NAMES.get(r['port'], r['port'])} {r['version'] or ''}\n"
                f"**Placa:** {pc.get('gpu', '?')} · RAM {pc.get('ram', '?')} GB · {r['prints']} print(s)\n"
                f">>> {(r['texto'] or '')[:900]}\n\nResponder no painel: aba REPORTS")[:1990]
        req = urllib.request.Request(hook, data=json.dumps({"username": "Launcher do Rafa", "content": text,
                                                            "allowed_mentions": {"parse": []}}).encode(),
                                     method="POST", headers={"Content-Type": "application/json", "User-Agent": "LauncherDoRafaOnline"})
        urllib.request.urlopen(req, timeout=20).close()
    except Exception:
        pass


def cleanup(days=180):
    """Reports resolvidos há mais de 180 dias saem (com os prints)."""
    cut = time.time() - days * 86400
    with relatorios._db_lock:
        c = _db()
        ids = [r[0] for r in c.execute("SELECT id FROM reportes WHERE status='resolvido' AND ts<?", (cut,)).fetchall()]
        c.execute("DELETE FROM reportes WHERE status='resolvido' AND ts<?", (cut,))
        c.commit()
    for rid in ids:
        shutil.rmtree(_dir(rid), ignore_errors=True)

