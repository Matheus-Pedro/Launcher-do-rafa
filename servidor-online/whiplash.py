"""
Whiplash pelo painel (aba WHIPLASH): o time do Whiplash publica cada build só como código-fonte, num torrent. Aqui se
cola o magnet da build nova e a versão; o servidor dispara o workflow "Compilar o Whiplash" (build-whiplash.yml), que
baixa pelo torrent (conferindo peça por peça), compila o AMD e o NVIDIA e publica as releases
whiplash-amd-v<versão> e whiplash-nvidia-v<versão> (com o código-fonte e o .torrent). Os launchers acham a versão nova
como nos outros ports, e o backup-versoes.ps1 guarda essas releases no PC junto com as outras.

Precisa do GITHUB_TOKEN do servidor (o mesmo do mandy: fine-grained, só este repositório, Actions: leitura e escrita).
"""
import re
import threading
import time
import urllib.error
import urllib.parse

WORKFLOW = "build-whiplash.yml"
_MAGNET = re.compile(r"^magnet:\?\S*xt=urn:btih:([0-9a-fA-F]{40})\S*$")
_VERSION = re.compile(r"^[0-9A-Za-z][0-9A-Za-z.-]{0,39}$")
_SHA = re.compile(r"^[0-9a-fA-F]{64}$")

_lock = threading.Lock()
_cache = {"at": 0.0, "data": None}


class _Client:
    """O jeito de falar com o GitHub (o _gh, o token e o repositório do online.py): configure() na hora de ligar."""
    GITHUB_TOKEN = ""
    GITHUB_REPO = ""
    _gh = None


_github = _Client()


def configure(gh, token, repo):
    _github._gh = gh  # (num atributo da instância a função não vira método)
    _github.GITHUB_TOKEN = token
    _github.GITHUB_REPO = repo


def _client():
    return _github


def suggest_version(dn):
    """Do nome do torrent ("Whiplash 2026-11-29 BUILD #1"), a versão (2026.11.29-b1). "" = não deu."""
    m = re.search(r"(20\d\d)\D{0,3}(\d{1,2})\D{0,3}(\d{1,2}).*?(?:build|b)\s*#?\s*(\d+)", dn or "", re.IGNORECASE)
    return f"{m.group(1)}.{int(m.group(2)):02d}.{int(m.group(3)):02d}-b{m.group(4)}" if m else ""


def state():
    """As compilações recentes do workflow e as versões publicadas (guardado 30 s: o painel recarrega)."""
    o = _client()
    if not o.GITHUB_TOKEN:
        return {"token": False, "runs": [], "versions": []}
    with _lock:
        if _cache["data"] and time.time() - _cache["at"] < 30:
            return _cache["data"]
    runs, versions, error = [], {}, ""
    try:
        for r in o._gh(f"https://api.github.com/repos/{o.GITHUB_REPO}/actions/workflows/{WORKFLOW}/runs?per_page=8").get("workflow_runs", []):
            runs.append({"id": r["id"], "title": r.get("display_title") or r.get("name"), "event": r["event"], "status": r["status"],
                         "conclusion": r.get("conclusion"), "created": r["created_at"], "url": r["html_url"]})
        for rel in o._gh(f"https://api.github.com/repos/{o.GITHUB_REPO}/releases?per_page=100"):
            m = re.match(r"^whiplash-(amd|nvidia)-v(.+)$", rel["tag_name"])
            if not m:
                continue
            v = versions.setdefault(m.group(2), {"version": m.group(2), "published": rel["published_at"], "ports": {}})
            v["ports"][m.group(1)] = {"tag": rel["tag_name"], "url": rel["html_url"],
                                      "mb": round(sum(a["size"] for a in rel["assets"] if a["name"].endswith("-win64.zip")) / 1048576, 1),
                                      "torrent": any(a["name"].endswith(".torrent") for a in rel["assets"])}
    except (urllib.error.URLError, OSError, ValueError, KeyError) as e:
        error = f"não deu para falar com o GitHub ({e})"
    data = {"token": True, "runs": runs, "versions": sorted(versions.values(), key=lambda v: v["published"], reverse=True),
            "error": error}
    with _lock:
        _cache.update(at=time.time(), data=data)
    return data


def build(d):
    """Dispara o workflow com o magnet (ou o link .zip com o SHA-256) e a versão. (código, resposta)."""
    o = _client()
    if not o.GITHUB_TOKEN:
        return 400, {"erro": "o servidor está sem o GITHUB_TOKEN (Actions: leitura e escrita): veja o README do servidor"}
    fonte = str(d.get("fonte") or "").strip()
    versao = str(d.get("versao") or "").strip()
    sha = str(d.get("sha256") or "").strip()
    m = _MAGNET.match(fonte)
    if m:
        if not versao:
            dn = re.search(r"[?&]dn=([^&]+)", fonte)
            versao = suggest_version(urllib.parse.unquote_plus(dn.group(1)) if dn else "")
    elif fonte.startswith("https://") and len(fonte) < 2000:
        if not _SHA.match(sha):
            return 400, {"erro": "com um link .zip, informe o SHA-256 do arquivo (64 letras e números)"}
    else:
        return 400, {"erro": "cole o magnet da build (magnet:?xt=urn:btih:...) ou um link https de um .zip"}
    if not _VERSION.match(versao):
        return 400, {"erro": "informe a versão (ex.: 2026.11.29-b1 para a \"2026 - 11 - 29 BUILD #1\")"}
    if len(fonte) > 4000:
        return 400, {"erro": "magnet comprido demais"}
    s = state()
    if any(r["status"] in ("queued", "in_progress", "waiting", "pending") for r in s["runs"]):
        return 409, {"erro": "já tem uma compilação do Whiplash rodando: espere ela terminar"}
    if any(v["version"] == versao and len(v["ports"]) == 2 for v in s["versions"]) and not d.get("forcar"):
        return 409, {"erro": f"a versão {versao} já está publicada (marque \"compilar de novo\" para refazer)"}
    inputs = {"fonte": fonte, "versao": versao}
    if sha:
        inputs["sha256"] = sha
    if d.get("forcar"):
        inputs["forcar"] = "1"
    try:
        o._gh(f"https://api.github.com/repos/{o.GITHUB_REPO}/actions/workflows/{WORKFLOW}/dispatches", "POST",
              {"ref": "main", "inputs": inputs})
    except urllib.error.HTTPError as e:
        return 502, {"erro": f"o GitHub recusou ({e.code}): confira se o GITHUB_TOKEN tem Actions: leitura e escrita"}
    except (urllib.error.URLError, OSError) as e:
        return 502, {"erro": f"não deu para falar com o GitHub ({e})"}
    with _lock:
        _cache["at"] = 0  # o painel vê a compilação nova na próxima leitura
    print(f"whiplash: compilação da {versao} disparada pelo painel", flush=True)
    return 200, {"ok": True, "versao": versao}

