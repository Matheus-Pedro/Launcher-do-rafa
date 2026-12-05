"""
Caixinha de Natal: Pix com o valor que a pessoa escolhe, pela API do Mercado Pago.

O token (MP_ACCESS_TOKEN) fica só aqui no servidor, numa variável de ambiente do Easypanel: nunca no launcher nem no
GitHub (o launcher é público). Sem a variável, a caixinha fica desligada (o launcher esconde o botão).

    GET  /doar/ativo              {"ativo": true|false}
    POST /doar {"valor": 10}      cria o Pix: {"id": ..., "pix": "<copia e cola>", "expira": <unix>}
    GET  /doar/status?id=<id>     {"status": "pending"|"approved"|...} (só dos Pix criados por este servidor)

Nada da pessoa vai para o Mercado Pago: o e-mail do pagador é um genérico (MP_PAYER_EMAIL), o que a API exige.
"""

import json
import os
import hashlib
import re
import threading
import time
import urllib.error
import urllib.request
import uuid

import paypal
import relatorios

TOKEN = os.environ.get("MP_ACCESS_TOKEN", "").strip()
PAYER_EMAIL = os.environ.get("MP_PAYER_EMAIL", "caixinha@launcherdorafa.app").strip()
API = "https://api.mercadopago.com/v1/payments"
MIN, MAX = 1, 1000           # reais
PER_IP_HOUR = 8              # Pix criados por IP por hora (ninguém enche a conta de cobranças)
EXPIRE_MIN = 30

_lock = threading.Lock()
_made = {}                   # id -> criado em (para o /status só responder dos nossos)
_by_ip = {}                  # ip -> [horários]


def active():
    return bool(TOKEN)


def _call(method, url, body=None):
    req = urllib.request.Request(url, method=method, data=json.dumps(body).encode() if body is not None else None)
    req.add_header("Authorization", "Bearer " + TOKEN)
    req.add_header("Content-Type", "application/json")
    if method == "POST":
        req.add_header("X-Idempotency-Key", str(uuid.uuid4()))
    with urllib.request.urlopen(req, timeout=20) as r:
        return json.loads(r.read())


def create(valor, ip, description="Caixinha de Natal - Launcher do Rafa"):
    """Cria o Pix. Devolve (código HTTP, resposta). A descrição separa os Pix: o do mural só aceita os da caixinha,
    e o do vídeo dos ports (videos.py) só os dele."""
    if not TOKEN:
        return 503, {"erro": "caixinha desligada"}
    try:
        valor = round(float(valor), 2)
    except (TypeError, ValueError):
        return 400, {"erro": "valor inválido"}
    if not MIN <= valor <= MAX:
        return 400, {"erro": f"o valor vai de R$ {MIN} a R$ {MAX}"}
    now = time.time()
    with _lock:
        hits = [t for t in _by_ip.get(ip, []) if now - t < 3600]
        if len(hits) >= PER_IP_HOUR:
            return 429, {"erro": "muitos Pix nesta hora"}
        hits.append(now)
        _by_ip[ip] = hits
        for k in [k for k, t in _made.items() if now - t > 86400]:
            del _made[k]
    expira = now + EXPIRE_MIN * 60
    body = {
        "transaction_amount": valor,
        "description": description,
        "payment_method_id": "pix",
        "payer": {"email": PAYER_EMAIL},
        "date_of_expiration": time.strftime("%Y-%m-%dT%H:%M:%S.000-00:00", time.gmtime(expira)),
    }
    try:
        r = _call("POST", API, body)
    except urllib.error.HTTPError as e:
        detail = e.read()[:300].decode("utf-8", "replace")
        print(f"[doacao] Mercado Pago recusou ({e.code}): {detail}", flush=True)
        return 502, {"erro": "o Mercado Pago não aceitou agora"}
    except Exception as e:  # sem rede, tempo esgotado
        print(f"[doacao] erro: {e}", flush=True)
        return 502, {"erro": "sem resposta do Mercado Pago"}
    pix = ((r.get("point_of_interaction") or {}).get("transaction_data") or {}).get("qr_code")
    if not pix or not r.get("id"):
        return 502, {"erro": "o Mercado Pago não mandou o Pix"}
    with _lock:
        _made[str(r["id"])] = now
    return 200, {"id": str(r["id"]), "pix": pix, "valor": valor, "expira": int(expira)}


def payment(pid):
    """O pagamento no Mercado Pago (só dos Pix criados por este servidor, ou que ele já viu): dict ou None."""
    if not TOKEN:
        return None
    try:
        return _call("GET", f"{API}/{str(pid)[:30]}")
    except Exception:
        return None


def status(pid):
    if not TOKEN:
        return 503, {"erro": "caixinha desligada"}
    pid = str(pid)[:30]
    with _lock:
        ours = pid in _made
    if not ours:
        return 404, {"erro": "não existe"}
    try:
        r = _call("GET", f"{API}/{pid}")
        _record(r)
        return 200, {"status": r.get("status", "")}
    except Exception:
        return 502, {"erro": "sem resposta do Mercado Pago"}


# ------------------------------------------------------------------ o mural de quem ajudou
#
# Quem fez um Pix pela caixinha pode deixar um apelido e uma mensagem curta, que todos veem na caixinha. Só com um Pix
# pago de verdade (o servidor confere no Mercado Pago, e que é da caixinha), uma mensagem por Pix. Sem links, sem
# palavrão, sem o valor (ninguém se sente diminuído). No painel dá para esconder qualquer uma.


NICK_MAX, MSG_MAX = 20, 120
_URL = re.compile(r"(https?://|www\.|\b[\w-]+\.(com|net|org|br|gg|io|xyz|me|tv|app|link|ly)\b)", re.I)
_BAD = re.compile(r"\b(" + "|".join([
    "porra", "caralho", "puta", "puto", "merda", "buceta", "cu", "fdp", "vsf", "vtnc", "arrombad\\w*", "viad\\w*",
    "bicha", "macac\\w*", "cuzao", "corno", "otario", "fuck\\w*", "shit", "bitch", "nigg\\w*",
]) + r")\b", re.I)


def _save_message(pid, nick, msg):
    with relatorios._db_lock:
        c = _mural_db()
        c.execute("INSERT OR IGNORE INTO mural (pid, ts, nick, msg) VALUES (?,?,?,?)", (pid, time.time(), nick, msg))
        c.commit()


def _post_paypal_message(pid, nick, msg):
    """O recado de quem doou pelo PayPal (paypal.py confere que o pedido é desta caixinha e foi pago)."""
    pid = "pp-" + str(pid)[3:33].upper()
    msg = _clean(msg, MSG_MAX)
    nick = _clean(nick, NICK_MAX) or "Anônimo"
    if len(msg) < 2:
        return 400, {"erro": "escreva uma mensagem"}
    with relatorios._db_lock:
        if _mural_db().execute("SELECT 1 FROM mural WHERE pid=?", (pid,)).fetchone():
            return 409, {"erro": "essa doação já deixou a mensagem dela"}
    if not paypal.paid(pid):
        return 403, {"erro": "só quem doou pela caixinha"}
    _save_message(pid, nick, msg)
    return 200, {"ok": True}


def _mural_db():
    c = relatorios.db()
    c.execute("""CREATE TABLE IF NOT EXISTS mural (
        pid TEXT PRIMARY KEY, ts REAL, nick TEXT, msg TEXT, hidden INTEGER DEFAULT 0)""")
    return c


def _clean(s, n):
    s = re.sub(r"[\x00-\x1f\x7f]", " ", str(s or ""))
    s = _URL.sub("", s)
    s = _BAD.sub(lambda m: "*" * len(m.group(0)), s)
    return re.sub(r"\s+", " ", s).strip()[:n]


def post_message(pid, nick, msg):
    """Uma mensagem no mural, para um Pix (ou um PayPal) pago da caixinha. Devolve (código HTTP, resposta)."""
    if paypal.is_paypal(pid):
        return _post_paypal_message(pid, nick, msg)
    if not TOKEN:
        return 503, {"erro": "caixinha desligada"}
    pid = str(pid or "")[:30]
    msg = _clean(msg, MSG_MAX)
    nick = _clean(nick, NICK_MAX) or "Anônimo"
    if not pid.isdigit() or len(msg) < 2:
        return 400, {"erro": "escreva uma mensagem"}
    with relatorios._db_lock:
        if _mural_db().execute("SELECT 1 FROM mural WHERE pid=?", (pid,)).fetchone():
            return 409, {"erro": "esse Pix já deixou a mensagem dele"}
    try:
        r = _call("GET", f"{API}/{pid}")
    except Exception:
        return 502, {"erro": "sem resposta do Mercado Pago"}
    if r.get("status") != "approved" or not str(r.get("description", "")).startswith("Caixinha de Natal"):
        return 403, {"erro": "só quem fez o Pix pela caixinha"}
    _record(r)
    _save_message(pid, nick, msg)
    return 200, {"ok": True}


# Reações no mural: cada launcher (o código anônimo dele, guardado só como hash) liga ou desliga cada emoji de uma
# mensagem. Só estes emojis.
REACTIONS = ["❤️", "🔥", "😂", "👏", "🙏"]


def _uid(uid):
    uid = str(uid or "").strip()[:64]
    return hashlib.sha256(("mural:" + uid).encode()).hexdigest()[:24] if len(uid) >= 8 else None


def _reactions_db(c):
    c.execute("""CREATE TABLE IF NOT EXISTS mural_reacoes (
        mid INTEGER, uid TEXT, emoji TEXT, ts REAL, PRIMARY KEY (mid, uid, emoji))""")
    return c


# o mural mostra todos os recados (antes, só os 30 mais novos); o teto só protege o servidor e o launcher
MURAL_MAX = 2000


def mural(limit=MURAL_MAX, admin=False, uid=None):
    """Os recados do mural, do mais novo para o mais antigo: todos (até MURAL_MAX), com as reações de cada um."""
    me = _uid(uid)
    with relatorios._db_lock:
        c = _reactions_db(_mural_db())
        rows = c.execute(("SELECT rowid AS id, pid, ts, nick, msg, hidden FROM mural" if admin else
                          "SELECT rowid AS id, ts, nick, msg FROM mural WHERE hidden=0") + " ORDER BY ts DESC LIMIT ?", (limit,)).fetchall()
        out = [dict(r) for r in rows]
        # as reações de todos os recados de uma vez (antes eram duas consultas por recado)
        counts, mine = {}, {}
        for r in c.execute("SELECT mid, emoji, COUNT(*) AS n FROM mural_reacoes GROUP BY mid, emoji"):
            if r["emoji"] in REACTIONS:
                counts.setdefault(r["mid"], {})[r["emoji"]] = r["n"]
        if me:
            for r in c.execute("SELECT mid, emoji FROM mural_reacoes WHERE uid=?", (me,)):
                if r["emoji"] in REACTIONS:
                    mine.setdefault(r["mid"], []).append(r["emoji"])
        for m in out:
            m["reacoes"] = counts.get(m["id"], {})
            m["minhas"] = mine.get(m["id"], [])
    return out


def react(mid, uid, emoji):
    """Liga ou desliga a reação deste launcher numa mensagem do mural. Devolve (código HTTP, resposta)."""
    me = _uid(uid)
    if emoji not in REACTIONS or me is None:
        return 400, {"erro": "reação inválida"}
    try:
        mid = int(mid)
    except (TypeError, ValueError):
        return 400, {"erro": "mensagem inválida"}
    with relatorios._db_lock:
        c = _reactions_db(_mural_db())
        if not c.execute("SELECT 1 FROM mural WHERE rowid=? AND hidden=0", (mid,)).fetchone():
            return 404, {"erro": "mensagem não existe"}
        if c.execute("SELECT 1 FROM mural_reacoes WHERE mid=? AND uid=? AND emoji=?", (mid, me, emoji)).fetchone():
            c.execute("DELETE FROM mural_reacoes WHERE mid=? AND uid=? AND emoji=?", (mid, me, emoji))
            on = False
        else:
            c.execute("INSERT INTO mural_reacoes (mid, uid, emoji, ts) VALUES (?,?,?,?)", (mid, me, emoji, time.time()))
            on = True
        c.commit()
        n = c.execute("SELECT COUNT(*) FROM mural_reacoes WHERE mid=? AND emoji=?", (mid, emoji)).fetchone()[0]
    return 200, {"ok": True, "ligada": on, "total": n}


def hide(pid, hidden):
    with relatorios._db_lock:
        c = _mural_db()
        c.execute("UPDATE mural SET hidden=? WHERE pid=?", (1 if hidden else 0, str(pid)[:30]))
        c.commit()
    return {"ok": True}


# ------------------------------------------------------------------ quanto a caixinha já arrecadou
#
# O total aparece no MURAL do launcher (e no painel). Só os Pix pagos da caixinha (a descrição começa com "Caixinha de
# Natal"; os do vídeo dos ports ficam de fora). Cada um é guardado uma vez (pelo id do Pix) quando o servidor o vê pago:
# no /doar/status que o launcher consulta, no recado do mural e numa busca no Mercado Pago a cada 10 minutos (que pega
# também quem fechou o launcher antes de o Pix cair). Só o valor doado, o que chegou na conta (o líquido, depois da
# taxa do Mercado Pago) e a hora em que foi aprovado: nada de quem pagou.

CAIXINHA = "Caixinha de Natal"
VIDEO = "Video do port"   # o Pix de quem manda vídeo de um port (videos.DESCRIPTION): também é ajuda que chega na conta
_SYNC_EVERY = 600
_synced = 0.0
_syncing = threading.Lock()


def _donations_db():
    c = relatorios.db()
    c.execute("CREATE TABLE IF NOT EXISTS doacoes (pid TEXT PRIMARY KEY, valor REAL, ts REAL)")
    have = {r[1] for r in c.execute("PRAGMA table_info(doacoes)")}
    if "liquido" not in have:
        c.execute("ALTER TABLE doacoes ADD COLUMN liquido REAL")  # o que chegou na conta, depois da taxa
    if "origem" not in have:
        c.execute("ALTER TABLE doacoes ADD COLUMN origem TEXT DEFAULT 'caixinha'")  # caixinha, video ou paypal
    if "moeda" not in have:  # o PayPal vem em dólar: o valor fica em reais (para somar) e o original aqui
        c.execute("ALTER TABLE doacoes ADD COLUMN moeda TEXT")
        c.execute("ALTER TABLE doacoes ADD COLUMN valor_original REAL")
    return c


def _approved_ts(r):
    """A hora em que o Pix foi aprovado (date_approved do Mercado Pago), ou agora."""
    from datetime import datetime
    try:
        return datetime.fromisoformat(str(r.get("date_approved") or "").replace("Z", "+00:00")).timestamp()
    except ValueError:
        return time.time()


def _record(r):
    """Guarda um Pix pago da caixinha ou de vídeo (dict do Mercado Pago). Nada se não for."""
    try:
        desc = str(r.get("description", ""))
        origem = "caixinha" if desc.startswith(CAIXINHA) else "video" if desc.startswith(VIDEO) else None
        if r.get("status") != "approved" or origem is None:
            return
        pid, valor = str(r["id"])[:30], float(r.get("transaction_amount") or 0)
        liquido = float((r.get("transaction_details") or {}).get("net_received_amount") or 0) or None
    except (KeyError, TypeError, ValueError):
        return
    if valor <= 0:
        return
    with relatorios._db_lock:
        c = _donations_db()
        c.execute("INSERT OR IGNORE INTO doacoes (pid, valor, ts, liquido, origem) VALUES (?,?,?,?,?)",
                  (pid, valor, _approved_ts(r), liquido, origem))
        if liquido:  # visto antes sem o líquido (o Mercado Pago às vezes manda depois): completa
            c.execute("UPDATE doacoes SET liquido=? WHERE pid=? AND liquido IS NULL", (liquido, pid))
        c.commit()


def _sync():
    """Busca no Mercado Pago os Pix pagos (os mais novos primeiro, até 2.000) e guarda os da caixinha e dos vídeos."""
    global _synced
    if not TOKEN or not _syncing.acquire(blocking=False):
        return
    try:
        for offset in range(0, 2000, 100):
            r = _call("GET", f"{API}/search?status=approved&sort=date_created&criteria=desc&limit=100&offset={offset}")
            results = r.get("results") or []
            for p in results:
                _record(p)
            if len(results) < 100:
                break
        _synced = time.time()
    except Exception as e:  # sem rede ou sem permissão de busca: fica o que já foi visto pelo /status e pelo mural
        print(f"[doacao] busca dos Pix: {e}", flush=True)
        _synced = time.time()  # tenta de novo só daqui a 10 minutos
    finally:
        _syncing.release()


def totals():
    """{"arrecadado": reais doados, "doacoes": quantas}, da caixinha (Pix e PayPal) e dos vídeos juntos. Dispara a busca no Mercado
    Pago em segundo plano se passou do tempo. É o que aparece no launcher (o valor que as pessoas mandaram)."""
    if TOKEN and time.time() - _synced > _SYNC_EVERY:
        threading.Thread(target=_sync, daemon=True).start()
    if paypal.active() and time.time() - paypal._swept > paypal.SWEEP_EVERY:
        threading.Thread(target=paypal.sweep, daemon=True).start()
    with relatorios._db_lock:
        row = _donations_db().execute("SELECT COALESCE(SUM(valor), 0), COUNT(*) FROM doacoes").fetchone()
    return {"arrecadado": round(float(row[0]), 2), "doacoes": int(row[1])}


def receipts(limit=500):
    """Para o painel: cada Pix pago da caixinha e dos vídeos (hora, valor doado, o que chegou na conta; no de vídeo, o
    vídeo que ele pagou, ou nada se o envio não chegou) e os totais, com o recebido de verdade (a soma dos líquidos; um
    Pix ainda sem o líquido conta pelo valor doado)."""
    t = totals()
    with relatorios._db_lock:
        _mural_db()  # a tabela do mural existe (o LEFT JOIN usa)
        import videos  # aqui dentro: videos.py importa este arquivo
        videos._db()   # e a dos vídeos também (o Pix de vídeo mostra se o vídeo chegou)
        c = _donations_db()
        rows = c.execute("""SELECT d.ts, d.valor, d.liquido, COALESCE(d.origem, 'caixinha') AS origem,
                                   (m.pid IS NOT NULL) AS recado, d.moeda, d.valor_original, v.id AS video_id, v.status AS video_status FROM doacoes d
                            LEFT JOIN mural m ON m.pid = d.pid LEFT JOIN videos v ON v.pid = d.pid
                            ORDER BY d.ts DESC LIMIT ?""", (limit,)).fetchall()
        net = c.execute("SELECT COALESCE(SUM(COALESCE(liquido, valor)), 0) FROM doacoes").fetchone()[0]
        by = {o: {"doado": round(float(v), 2), "recebido": round(float(n), 2), "pix": int(k)} for o, v, n, k in c.execute(
            """SELECT COALESCE(origem, 'caixinha'), SUM(valor), SUM(COALESCE(liquido, valor)), COUNT(*) FROM doacoes
               GROUP BY COALESCE(origem, 'caixinha')""")}
    return {**t, "recebido": round(float(net), 2), "taxas": round(t["arrecadado"] - float(net), 2), "por_origem": by,
            "lista": [{"ts": r["ts"], "valor": r["valor"], "liquido": r["liquido"], "origem": r["origem"],
                       "recado": bool(r["recado"]), "moeda": r["moeda"], "valor_original": r["valor_original"], "video_id": r["video_id"], "video_status": r["video_status"]} for r in rows]}
