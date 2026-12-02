"""
Extras pelo painel: os arquivos que o launcher põe na pasta do jogo (e as receitas de torrent, .torrent e magnet.txt, do
presente), sem precisar lançar um launcher novo.

- No painel (aba EXTRAS) sobe o arquivo com o caminho dele dentro da pasta do jogo: entra no RASCUNHO, quietinho, e
  nenhum launcher vê. Dá para tirar um do rascunho.
- PUBLICAR: o rascunho vira a versão publicada (número novo). Os launchers conferem ao abrir: baixam o que falta ou
  mudou (pela soma SHA-256) e as receitas de torrent viram download, como os extras de dentro do .exe.
- DESPUBLICAR: a versão publicada fica vazia (os launchers param de baixar; o que já baixaram fica).

Guardado em DATA_DIR/extras: arquivos/<sha256> (um por conteúdo: o mesmo arquivo em dois caminhos ocupa uma vez) e
estado.json (o rascunho e a publicada). Arquivo que não está nem no rascunho nem na publicada é apagado.

Público (os launchers): GET /extras (a lista publicada) e GET /extras/arquivo/<sha256> (só os da publicada).
"""
import hashlib
import json
import os
import re
import tempfile
import threading
import time

import relatorios

DIR = os.path.join(relatorios.DATA_DIR, "extras")
FILES = os.path.join(DIR, "arquivos")
STATE = os.path.join(DIR, "estado.json")
MAX_MB = int(os.environ.get("EXTRAS_MAX_MB", "2048"))
MAX_BYTES = MAX_MB * 1024 * 1024
MAX_FILES = 200

_lock = threading.Lock()

# um caminho dentro da pasta do jogo: pedaços com letras, números, espaço e . _ - ( ) + [ ], separados por /
_PART = re.compile(r"^[\w .()+\[\]-]{1,120}$", re.UNICODE)


def clean_path(raw):
    """O caminho relativo, com / e sem nada que saia da pasta do jogo (.., C:, \\, começo em /). None = inválido."""
    p = str(raw or "").strip().replace("\\", "/")
    if not p or len(p) > 240 or p.startswith("/") or ":" in p:
        return None
    parts = p.split("/")
    if any(not _PART.match(x) or x in (".", "..") or x.endswith((" ", ".")) for x in parts):
        return None
    return "/".join(parts)


def _empty():
    return {"rascunho": [], "publicado": {"versao": 0, "ts": 0, "arquivos": []}}


def _load():
    try:
        with open(STATE, encoding="utf-8") as f:
            d = json.load(f)
        d.setdefault("rascunho", [])
        d.setdefault("publicado", {"versao": 0, "ts": 0, "arquivos": []})
        return d
    except (OSError, ValueError):
        return _empty()


def _save(d):
    os.makedirs(DIR, exist_ok=True)
    fd, tmp = tempfile.mkstemp(dir=DIR, suffix=".tmp")
    with os.fdopen(fd, "w", encoding="utf-8") as f:
        json.dump(d, f, ensure_ascii=False, indent=1)
    os.replace(tmp, STATE)


def _sweep(d):
    """Apaga os arquivos que nem o rascunho nem a publicada usam mais."""
    used = {x["sha256"] for x in d["rascunho"]} | {x["sha256"] for x in d["publicado"]["arquivos"]}
    try:
        for name in os.listdir(FILES):
            if name not in used and not name.endswith(".part"):
                try:
                    os.remove(os.path.join(FILES, name))
                except OSError:
                    pass
    except OSError:
        pass


def _is_recipe(path):
    return path.lower().endswith(".torrent") or path.lower() == "magnet.txt"


def admin_state():
    """O rascunho, a publicada e o que muda se publicar (para o painel)."""
    with _lock:
        d = _load()
    pub = {x["caminho"]: x for x in d["publicado"]["arquivos"]}
    draft = {x["caminho"]: x for x in d["rascunho"]}
    changes = {
        "novos": sorted(p for p in draft if p not in pub),
        "trocados": sorted(p for p in draft if p in pub and pub[p]["sha256"] != draft[p]["sha256"]),
        "saem": sorted(p for p in pub if p not in draft),
    }
    for lst in (d["rascunho"], d["publicado"]["arquivos"]):
        for x in lst:
            x["receita"] = _is_recipe(x["caminho"])
    return {"rascunho": d["rascunho"], "publicado": d["publicado"], "mudancas": changes, "max_mb": MAX_MB}


def upload(raw_path, length, rfile):
    """Um arquivo para o rascunho (o corpo do pedido é o arquivo). Mesmo caminho: troca o do rascunho."""
    path = clean_path(raw_path)
    if not path:
        return 400, {"erro": "caminho inválido (use algo como pasta/arquivo.ext, sem .. nem C:)"}
    if length <= 0:
        return 400, {"erro": "arquivo vazio"}
    if length > MAX_BYTES:
        return 413, {"erro": f"o arquivo passa de {MAX_MB} MB"}
    os.makedirs(FILES, exist_ok=True)
    fd, part = tempfile.mkstemp(dir=FILES, suffix=".part")
    h = hashlib.sha256()
    got = 0
    try:
        with os.fdopen(fd, "wb") as f:
            while got < length:
                chunk = rfile.read(min(1 << 20, length - got))
                if not chunk:
                    break
                f.write(chunk)
                h.update(chunk)
                got += len(chunk)
        if got != length:
            raise OSError("o envio parou no meio")
        sha = h.hexdigest()
        target = os.path.join(FILES, sha)
        if os.path.exists(target):
            os.remove(part)
        else:
            os.replace(part, target)
    except OSError as e:
        try:
            os.remove(part)
        except OSError:
            pass
        return 400, {"erro": f"não deu para receber o arquivo ({e})"}
    with _lock:
        d = _load()
        d["rascunho"] = [x for x in d["rascunho"] if x["caminho"] != path]
        if len(d["rascunho"]) >= MAX_FILES:
            return 409, {"erro": f"no máximo {MAX_FILES} arquivos"}
        d["rascunho"].append({"caminho": path, "sha256": sha, "tamanho": got, "ts": time.time()})
        d["rascunho"].sort(key=lambda x: x["caminho"].lower())
        _save(d)
        _sweep(d)
    return 200, {"ok": True, "caminho": path, "sha256": sha, "tamanho": got}


def remove(raw_path):
    """Tira um arquivo do rascunho (a publicada não muda até publicar)."""
    path = clean_path(raw_path)
    with _lock:
        d = _load()
        before = len(d["rascunho"])
        d["rascunho"] = [x for x in d["rascunho"] if x["caminho"] != path]
        if len(d["rascunho"]) == before:
            return 404, {"erro": "não está no rascunho"}
        _save(d)
        _sweep(d)
    return 200, {"ok": True}


def publish():
    """O rascunho vira a publicada (versão nova). Os launchers pegam na próxima abertura."""
    with _lock:
        d = _load()
        d["publicado"] = {"versao": d["publicado"]["versao"] + 1, "ts": time.time(),
                          "arquivos": [dict(x) for x in d["rascunho"]]}
        _save(d)
        _sweep(d)
        return 200, {"ok": True, "versao": d["publicado"]["versao"]}


def unpublish():
    """A publicada fica vazia (os launchers param de baixar; o rascunho continua)."""
    with _lock:
        d = _load()
        d["publicado"] = {"versao": d["publicado"]["versao"] + 1, "ts": time.time(), "arquivos": []}
        _save(d)
        _sweep(d)
        return 200, {"ok": True, "versao": d["publicado"]["versao"]}


def public_list():
    """GET /extras: a versão publicada (caminho, tamanho e SHA-256 de cada arquivo)."""
    with _lock:
        pub = _load()["publicado"]
    return {"versao": pub["versao"], "arquivos": [{"caminho": x["caminho"], "tamanho": x["tamanho"], "sha256": x["sha256"]}
                                                   for x in pub["arquivos"]]}


def file_of(sha):
    """O arquivo de uma soma da publicada (só esses saem para os launchers). None = não."""
    sha = str(sha or "").lower()
    if not re.fullmatch(r"[0-9a-f]{64}", sha):
        return None
    with _lock:
        pub = _load()["publicado"]["arquivos"]
    if not any(x["sha256"] == sha for x in pub):
        return None
    path = os.path.join(FILES, sha)
    return path if os.path.isfile(path) else None
