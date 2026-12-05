"""
Vídeos dos ports: quem joga manda um vídeo seu jogando (com o áudio do jogo e o launcher aparecendo), que vira o
"trailer" do port na página dele, com as especificações do PC de quem gravou. Tudo aprovado à mão no painel.

Regras (para não lotar o servidor):
  - até VIDEO_MAX_MB (300) MB, MP4;
  - um vídeo por PC por port (o código anônimo do launcher, guardado só como hash). O dono pode trocar quando quiser
    (VIDEO_REPLACE_DAYS, 0 = sem espera; o padrão): o novo passa por aprovação de novo, e o antigo continua no ar até lá;
  - no máximo VIDEO_MAX_APPROVED (3) aprovados por port: com 3, o port fecha para quem ainda não tem vídeo nele
    (o launcher manda para o canal de specs e prints do Discord);
  - no máximo VIDEO_MAX_PENDING (10) esperando aprovação, somando todos os ports;
  - com o Mercado Pago ligado (MP_ACCESS_TOKEN) e VIDEO_PIX diferente de 0: um Pix de R$ 1 pago por envio (o
    servidor confere o pagamento, que é dele e de vídeo, e que não foi usado antes). O launcher só pede o Pix depois
    de o servidor dizer que o envio vai ser aceito.

Arquivos em DATA_DIR/videos/<id>.mp4 (o volume /data no Easypanel).

    GET  /videos?port=&uid=                 os aprovados do port, se aceita envio agora, e o estado do envio deste PC
    POST /videos/pix {"port","uid"}         confere se pode enviar e cria o Pix de R$ 1 (o /doar/status diz quando caiu)
    POST /videos/enviar?port=&uid=&pid=&nick=   o vídeo no corpo (video/mp4); especificações no cabeçalho X-Specs
                                            (JSON em base64)
    GET  /videos/arquivo/<id>               o vídeo aprovado (com Range: dá para pular no player)
    GET  /videos/miniatura/<id>             a miniatura (JPEG, feita com o ffmpeg ao receber o vídeo)
    painel (senha): /api/videos · /api/videos/arquivo?id= · /api/videos/decidir?id=&ok=1|0
"""

import base64
import hashlib
import json
import os
import re
import shutil
import subprocess
import threading
import time

import doacao
import relatorios

MAX_MB = int(os.environ.get("VIDEO_MAX_MB", "300"))
MAX_BYTES = MAX_MB * 1024 * 1024
MAX_APPROVED = int(os.environ.get("VIDEO_MAX_APPROVED", "3"))
MAX_PENDING = int(os.environ.get("VIDEO_MAX_PENDING", "10"))
REPLACE_DAYS = float(os.environ.get("VIDEO_REPLACE_DAYS", "0"))
PIX_ON = os.environ.get("VIDEO_PIX", "1") != "0"
PRICE = 1.0
DESCRIPTION = "Video do port - Launcher do Rafa"
PORTS = {"nvidia", "amd", "sixmoon", "donnie", "donnieamd", "darner", "coolfox", "foxhound", "vamd", "mandy", "jaxenv", "scarlett", "revictory", "oldwolf", "belobug", "larp", "larpamd", "sandbar", "minivi", "turing", "leila", "whipamd", "whipnv", "xmem"}
DIR = os.path.join(relatorios.DATA_DIR, "videos")
UPLOADS_PER_IP_HOUR = 3

_lock = threading.Lock()
_uploading = set()           # (port, uid) com envio em andamento: um de cada vez
_by_ip = {}


def pix_required():
    return PIX_ON and doacao.active()


def _uid(uid):
    uid = str(uid or "").strip()[:64]
    return hashlib.sha256(("video:" + uid).encode()).hexdigest()[:24] if len(uid) >= 8 else None


def _db():
    c = relatorios.db()
    c.execute("""CREATE TABLE IF NOT EXISTS videos (
        id INTEGER PRIMARY KEY AUTOINCREMENT, port TEXT, uid TEXT, pid TEXT UNIQUE, nick TEXT, specs TEXT,
        ts REAL, size INTEGER, status TEXT, decided REAL)""")
    return c


def _path(vid):
    return os.path.join(DIR, f"{int(vid)}.mp4")


def _thumb(vid):
    return os.path.join(DIR, f"{int(vid)}.jpg")


def make_thumb(vid):
    """A miniatura do vídeo (um quadro a 5 s, ou o primeiro se for curto), 640 de largura, com o ffmpeg. Sem ffmpeg,
    o launcher mostra a arte do port no lugar."""
    ff = shutil.which("ffmpeg")
    if not ff:
        return False
    for at in ("5", "1", "0"):
        try:
            subprocess.run([ff, "-y", "-loglevel", "error", "-ss", at, "-i", _path(vid), "-frames:v", "1",
                            "-vf", "scale=640:-2", "-q:v", "4", _thumb(vid)], timeout=60, check=True,
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            if os.path.isfile(_thumb(vid)) and os.path.getsize(_thumb(vid)) > 0:
                return True
        except (subprocess.SubprocessError, OSError):
            continue
    return False


def _clean(s, n):
    s = re.sub(r"[\x00-\x1f\x7f]", " ", str(s or ""))
    s = re.sub(r"(https?://|www\.)\S*", "", s, flags=re.I)
    return re.sub(r"\s+", " ", s).strip()[:n]


def _specs(raw):
    """As especificações que o launcher manda (placa, processador, RAM, Windows, versão do port, preset, FPS): só
    textos curtos e números, no máximo 16 itens."""
    try:
        d = json.loads(base64.b64decode(raw or "", validate=False).decode("utf-8", "replace")) if raw else {}
    except Exception:
        d = {}
    out = {}
    if isinstance(d, dict):
        for k, v in list(d.items())[:16]:
            key = _clean(k, 24)
            if not key:
                continue
            out[key] = v if isinstance(v, (int, float)) and not isinstance(v, bool) else _clean(v, 80)
    return out


def _check(c, port, me):
    """Pode enviar agora? (ok, motivo, código). Chamar com o lock na mão."""
    if port not in PORTS:
        return False, "port desconhecido", "port"
    if me is None:
        return False, "launcher sem código", "uid"
    mine = c.execute("SELECT status, ts FROM videos WHERE port=? AND uid=? ORDER BY ts DESC", (port, me)).fetchall()
    if any(r["status"] == "pendente" for r in mine):
        return False, "o seu vídeo está esperando aprovação", "pendente"
    if REPLACE_DAYS > 0 and mine and time.time() - mine[0]["ts"] < REPLACE_DAYS * 86400:
        return False, f"dá para trocar o seu vídeo a cada {REPLACE_DAYS:g} dias", "espera"
    has_approved = any(r["status"] == "aprovado" for r in mine)
    approved = c.execute("SELECT COUNT(*) FROM videos WHERE port=? AND status='aprovado'", (port,)).fetchone()[0]
    if approved >= MAX_APPROVED and not has_approved:
        return False, f"este port já tem {MAX_APPROVED} vídeos", "cheio"
    if c.execute("SELECT COUNT(*) FROM videos WHERE status='pendente'").fetchone()[0] >= MAX_PENDING:
        return False, "a fila de aprovação está cheia agora: tente daqui a alguns dias", "fila"
    return True, "", ""


def listing(port, uid):
    """Os vídeos aprovados do port, se ele aceita envio deste PC agora e o envio deste PC."""
    me = _uid(uid)
    with relatorios._db_lock:
        c = _db()
        rows = c.execute("SELECT id, nick, specs, ts, size FROM videos WHERE port=? AND status='aprovado' ORDER BY ts",
                         (port,)).fetchall()
        ok, why, code = _check(c, port, me)
        mine = c.execute("SELECT id, status, ts FROM videos WHERE port=? AND uid=? ORDER BY ts DESC LIMIT 1",
                         (port, me)).fetchone() if me else None
    meu = None
    if mine:
        meu = {"id": mine["id"], "status": mine["status"], "ts": mine["ts"],
               "pode_em": mine["ts"] + REPLACE_DAYS * 86400}
    return {"videos": [{"id": r["id"], "nick": r["nick"], "specs": json.loads(r["specs"] or "{}"), "ts": r["ts"],
                        "mb": round(r["size"] / 1048576, 1), "thumb": os.path.isfile(_thumb(r["id"]))} for r in rows],
            "aberto": ok, "motivo": why, "codigo": code, "meu": meu, "pix": pix_required(), "preco": PRICE,
            "max_mb": MAX_MB, "max": MAX_APPROVED, "troca_dias": REPLACE_DAYS}


def create_pix(port, uid, ip):
    """Confere se pode enviar e cria o Pix de R$ 1."""
    me = _uid(uid)
    with relatorios._db_lock:
        ok, why, code = _check(_db(), port, me)
    if not ok:
        return 409, {"erro": why, "codigo": code}
    if not pix_required():
        return 200, {"sem_pix": True}
    return doacao.create(PRICE, ip, DESCRIPTION)


def _paid(pid):
    """O Pix foi pago, é de vídeo, do valor certo? (sem Pix exigido: sempre)"""
    if not pix_required():
        return True
    if not str(pid or "").isdigit():
        return False
    r = doacao.payment(pid)
    if r:
        doacao._record(r)  # o Pix do vídeo também entra nos recebimentos do painel
    return bool(r) and r.get("status") == "approved" and str(r.get("description", "")) == DESCRIPTION \
        and float(r.get("transaction_amount") or 0) >= PRICE


def upload(port, uid, pid, nick, specs_raw, length, rfile, ip):
    """Recebe o vídeo (o corpo do pedido, `length` bytes) e guarda como pendente. Devolve (código, resposta)."""
    me = _uid(uid)
    if length <= 0:
        return 411, {"erro": "sem tamanho"}
    if length > MAX_BYTES:
        return 413, {"erro": f"o vídeo passa de {MAX_MB} MB"}
    now = time.time()
    with _lock:
        hits = [t for t in _by_ip.get(ip, []) if now - t < 3600]
        if len(hits) >= UPLOADS_PER_IP_HOUR:
            return 429, {"erro": "muitos envios nesta hora"}
        if (port, me) in _uploading:
            return 409, {"erro": "já tem um envio deste PC em andamento"}
        _uploading.add((port, me))
    try:
        with relatorios._db_lock:
            c = _db()
            ok, why, code = _check(c, port, me)
            used = pix_required() and c.execute("SELECT 1 FROM videos WHERE pid=?", (str(pid),)).fetchone()
        if not ok:
            return 409, {"erro": why, "codigo": code}
        if used:
            return 409, {"erro": "esse Pix já foi usado num envio"}
        if not _paid(pid):
            return 402, {"erro": "o Pix de R$ 1 ainda não caiu"}
        os.makedirs(DIR, exist_ok=True)
        tmp = os.path.join(DIR, f"recebendo-{os.getpid()}-{threading.get_ident()}.part")
        got = 0
        head = b""
        try:
            with open(tmp, "wb") as f:
                while got < length:
                    chunk = rfile.read(min(1 << 20, length - got))
                    if not chunk:
                        break
                    if len(head) < 12:
                        head += chunk[:12 - len(head)]
                    f.write(chunk)
                    got += len(chunk)
            if got != length:
                raise ValueError("o envio parou no meio")
            if head[4:8] != b"ftyp":
                raise ValueError("o arquivo não é um vídeo MP4")
            with _lock:
                _by_ip[ip] = hits + [now]
            with relatorios._db_lock:
                c = _db()
                cur = c.execute("INSERT INTO videos (port, uid, pid, nick, specs, ts, size, status) VALUES (?,?,?,?,?,?,?,?)",
                                (port, me, str(pid) if pix_required() else None, _clean(nick, 24) or "Anônimo",
                                 json.dumps(_specs(specs_raw), ensure_ascii=False), time.time(), got, "pendente"))
                vid = cur.lastrowid
                c.commit()
            os.replace(tmp, _path(vid))
            threading.Thread(target=make_thumb, args=(vid,), daemon=True).start()
            return 200, {"ok": True, "id": vid}
        except (OSError, ValueError) as e:
            try:
                os.remove(tmp)
            except OSError:
                pass
            return 400, {"erro": str(e) if isinstance(e, ValueError) else "não deu para guardar o vídeo agora"}
    finally:
        with _lock:
            _uploading.discard((port, me))


def file_of(vid, admin=False):
    """O caminho do vídeo (aprovado; no painel, qualquer um). None se não existe."""
    try:
        vid = int(vid)
    except (TypeError, ValueError):
        return None
    with relatorios._db_lock:
        r = _db().execute("SELECT status FROM videos WHERE id=?", (vid,)).fetchone()
    if not r or (not admin and r["status"] != "aprovado"):
        return None
    p = _path(vid)
    return p if os.path.isfile(p) else None


def share_page(vid, base):
    """
    A página de um vídeo aprovado para mandar no Discord (/v/<id>): as etiquetas Open Graph que o Discord lê (título,
    o PC, a miniatura e o próprio MP4, que ele toca ali mesmo) e, aberta no navegador, o player com o PC e o convite
    para o launcher. None = não existe ou não está aprovado. `base` = o endereço público do servidor.
    """
    import html
    try:
        vid = int(vid)
    except (TypeError, ValueError):
        return None
    with relatorios._db_lock:
        r = _db().execute("SELECT id, port, nick, specs, ts, size, status FROM videos WHERE id=?", (vid,)).fetchone()
    if not r or r["status"] != "aprovado" or not os.path.isfile(_path(vid)):
        return None
    specs = json.loads(r["specs"] or "{}")
    port = relatorios.PORT_NAMES.get(r["port"], r["port"])
    gpu = re.sub(r"^(NVIDIA GeForce|AMD Radeon|NVIDIA|AMD)\s+", "", str(specs.get("Placa", "")))
    fps = specs.get("FPS médio")
    title = f"{r['nick'] or 'Alguém'} jogando o {port}"
    line = " · ".join(x for x in [gpu, str(specs.get("RAM", "")), f"{fps} FPS" if fps not in (None, "") else ""] if x)
    desc = (line + " · " if line else "") + "Vídeo da comunidade do Launcher do Rafa"
    e = lambda s: html.escape(str(s), quote=True)
    video = f"{base}/videos/arquivo/{vid}"
    thumb = f"{base}/videos/miniatura/{vid}"
    has_thumb = os.path.isfile(_thumb(vid)) or make_thumb(vid)
    rows = "".join(f"<tr><th>{e(k)}</th><td>{e(v)}</td></tr>" for k, v in specs.items())
    og_img = (f'<meta property="og:image" content="{e(thumb)}">\n<meta property="og:image:width" content="1280">\n'
              f'<meta property="og:image:height" content="720">\n') if has_thumb else ""
    return f"""<!doctype html>
<html lang="pt-BR"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>{e(title)}</title>
<meta name="description" content="{e(desc)}">
<meta property="og:site_name" content="Launcher do Rafa">
<meta property="og:type" content="video.other">
<meta property="og:title" content="{e(title)}">
<meta property="og:description" content="{e(desc)}">
<meta property="og:url" content="{e(base)}/v/{vid}">
{og_img}<meta property="og:video" content="{e(video)}">
<meta property="og:video:secure_url" content="{e(video)}">
<meta property="og:video:type" content="video/mp4">
<meta property="og:video:width" content="1280">
<meta property="og:video:height" content="720">
<meta name="twitter:card" content="player">
<meta name="theme-color" content="#FF2A6D">
<style>
body{{margin:0;background:#0b0912;color:#eee;font-family:system-ui,Segoe UI,Roboto,sans-serif}}
main{{max-width:960px;margin:0 auto;padding:20px 16px 40px}}
h1{{font-style:italic;font-weight:900;font-size:26px;margin:6px 0 2px;background:linear-gradient(90deg,#ff6fa6,#ffa45c 55%,#ffd45c);-webkit-background-clip:text;background-clip:text;color:transparent}}
.sub{{color:#b7afc6;font-size:14px;margin-bottom:14px}}
video{{width:100%;border-radius:14px;background:#000;border:1px solid #2a2140}}
table{{margin-top:14px;border-collapse:collapse;font-size:14px}}th{{text-align:left;color:#b7afc6;font-weight:600;padding:3px 14px 3px 0}}
a.btn{{display:inline-block;margin-top:18px;padding:10px 18px;border-radius:10px;background:linear-gradient(90deg,#ff2a6d,#ff8a3d);color:#fff;font-weight:900;text-decoration:none;letter-spacing:.5px}}
</style></head><body><main>
<div class="sub">LAUNCHER DO RAFA · VÍDEOS DA COMUNIDADE</div>
<h1>{e(title)}</h1>
<div class="sub">{e(line)}</div>
<video controls preload="metadata" playsinline src="{e(video)}"{f' poster="{e(thumb)}"' if has_thumb else ""}></video>
<table>{rows}</table>
<a class="btn" href="https://github.com/RParagon/Launcher-do-rafa/releases/latest">BAIXAR O LAUNCHER DO RAFA</a>
</main></body></html>"""


def thumb_of(vid):
    """A miniatura de um vídeo aprovado (feita na hora se ainda não existir). None se não tem."""
    p = file_of(vid)
    if not p:
        return None
    t = _thumb(int(vid))
    return t if os.path.isfile(t) or make_thumb(int(vid)) else None


def admin_list():
    with relatorios._db_lock:
        rows = _db().execute("SELECT id, port, uid, nick, specs, ts, size, status, decided FROM videos "
                             "WHERE status IN ('pendente','aprovado') ORDER BY status='pendente' DESC, ts DESC").fetchall()
    out = []
    for r in rows:
        d = dict(r)
        d["specs"] = json.loads(d["specs"] or "{}")
        d["mb"] = round(d.pop("size") / 1048576, 1)
        out.append(d)
    return {"videos": out, "max": MAX_APPROVED, "max_pendentes": MAX_PENDING}


def decide(vid, approve):
    """Aprovar (o anterior aprovado do mesmo dono no mesmo port sai e é apagado) ou recusar (o arquivo é apagado)."""
    try:
        vid = int(vid)
    except (TypeError, ValueError):
        return 400, {"erro": "id inválido"}
    with relatorios._db_lock:
        c = _db()
        r = c.execute("SELECT port, uid, status FROM videos WHERE id=?", (vid,)).fetchone()
        if not r or r["status"] != "pendente":
            return 404, {"erro": "esse vídeo não está esperando aprovação"}
        gone = []
        if approve:
            old = c.execute("SELECT id FROM videos WHERE port=? AND uid=? AND status='aprovado'", (r["port"], r["uid"])).fetchall()
            others = c.execute("SELECT COUNT(*) FROM videos WHERE port=? AND status='aprovado' AND uid<>?",
                               (r["port"], r["uid"])).fetchone()[0]
            if others >= MAX_APPROVED:
                return 409, {"erro": f"o port já tem {MAX_APPROVED} vídeos aprovados de outras pessoas"}
            for o in old:
                c.execute("UPDATE videos SET status='substituido', decided=? WHERE id=?", (time.time(), o["id"]))
                gone.append(o["id"])
            c.execute("UPDATE videos SET status='aprovado', decided=? WHERE id=?", (time.time(), vid))
        else:
            c.execute("UPDATE videos SET status='recusado', decided=? WHERE id=?", (time.time(), vid))
            gone.append(vid)
        c.commit()
    for g in gone:
        for f in (_path(g), _thumb(g)):
            try:
                os.remove(f)
            except OSError:
                pass
    return 200, {"ok": True}


def remove(vid):
    """Tirar do ar um vídeo aprovado (painel): o arquivo é apagado e a vaga do port abre."""
    try:
        vid = int(vid)
    except (TypeError, ValueError):
        return 400, {"erro": "id inválido"}
    with relatorios._db_lock:
        c = _db()
        c.execute("UPDATE videos SET status='removido', decided=? WHERE id=? AND status='aprovado'", (time.time(), vid))
        c.commit()
    for f in (_path(vid), _thumb(vid)):
        try:
            os.remove(f)
        except OSError:
            pass
    return 200, {"ok": True}
