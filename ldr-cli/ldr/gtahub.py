"""git.gtahub.st: o Gitea da comunidade, onde ficam os repositórios que saíram do GitHub (as ondas de DMCA de 26/11 a
03/12/2026 levaram o VIctory original, o RAZDA4A-XEN, o VIctory-NVIDIA do trustno1, o cool_fox...).

Lá, "github/<dono>--<repo>" é uma cópia só-leitura de github.com/<dono>/<repo> (de outro host: "github/<host>--<dono>--
<repo>"); a descrição começa com "frozen <data>, gone from GitHub" quando o original sumiu. O resto são repositórios
próprios (forks do Darner e ports que só existem lá).

Só leitura, pela API pública (/api/v1); nada aqui baixa código: para isso, git clone do endereço do repositório.
"""

import re
import urllib.parse

from ldr import net
from ldr.util import LdrErro

BASE = "https://git.gtahub.st"
CONGELADO = re.compile(r"frozen (\d{4}-\d{2}-\d{2}), gone from ([\w.]+)", re.I)
# repositórios enormes provavelmente carregam arquivos que não são código (o LDR só olha, nunca baixa)
GRANDE_MB = 1024


def api(caminho, **params):
    q = ("?" + urllib.parse.urlencode(params)) if params else ""
    return net.json_de(f"{BASE}/api/v1/{caminho.lstrip('/')}{q}", tentativas=2, timeout=30)


def existe(nome):
    """O repositório do gtahub (dono/repo), ou None."""
    try:
        return api(f"repos/{nome}")
    except LdrErro as e:
        if "HTTP 404" in str(e):
            return None
        raise


def copia_de(repo, host="github.com"):
    """O nome da cópia de um repositório de fora: 'github/<dono>--<repo>' (outro host: 'github/<host>--<dono>--<repo>')."""
    dono, nome = repo.split("/", 1)
    return f"github/{dono}--{nome}" if host == "github.com" else f"github/{host}--{dono}--{nome}"


def achar(repo, host="github.com"):
    """Onde o fork está no gtahub: o próprio (host git.gtahub.st) ou a cópia. (nome, info) ou (None, None)."""
    candidatos = [repo] if host == "git.gtahub.st" else [copia_de(repo, host)]
    for c in candidatos:
        info = existe(c)
        if info:
            return c, info
    return None, None


def tipo(r):
    """cópia | saiu do GitHub | fork do Darner | fork | próprio."""
    d = r.get("description") or ""
    if r["owner"]["login"] == "github":
        return "saiu do GitHub" if CONGELADO.search(d) or "gone from" in d else "cópia"
    if r.get("fork"):
        return "fork do Darner" if r["name"].lower() == "darner" else "fork"
    return "próprio"


def saiu_em(r):
    m = CONGELADO.search(r.get("description") or "")
    return m[1] if m else None


def resumo(r):
    d = r.get("description") or ""
    m = CONGELADO.search(d)
    origem = None
    if r["owner"]["login"] == "github":
        m2 = re.search(r"copy of ([\w.-]+/[\w.-]+/[\w.-]+)", d)
        origem = m2[1] if m2 else None
    limpa = re.sub(r"^(Read-only copy of \S+|frozen [^·]+)\s*·?\s*", "", d).strip()
    return {"nome": r["full_name"], "tipo": tipo(r), "atualizado": r.get("updated_at"), "mb": round((r.get("size") or 0) / 1024),
            "descricao": limpa[:160], "saiu_em": m[1] if m else None, "origem": origem, "url": r.get("html_url"),
            "clone": r.get("clone_url"), "grande": (r.get("size") or 0) / 1024 > GRANDE_MB}


def todos(maximo=2000):
    out, pagina = [], 1
    while len(out) < maximo:
        lote = api("repos/search", limit=50, page=pagina, sort="updated", order="desc").get("data") or []
        if not lote:
            break
        out += lote
        pagina += 1
    vistos = {}
    for r in out:
        vistos[r["full_name"]] = r
    return [resumo(r) for r in vistos.values()]


def commits(nome, desde=None, limite=50):
    params = {"limit": limite, "stat": "false", "verification": "false", "files": "false"}
    if desde:
        params["since"] = desde
    return api(f"repos/{nome}/commits", **params) or []


def commit(nome, sha):
    """O commit com os arquivos (no formato que o forks.portar usa)."""
    c = api(f"repos/{nome}/git/commits/{sha}", stat="true", files="true")
    c["files"] = [{"filename": f["filename"], "additions": None, "deletions": None, "status": f.get("status")}
                  for f in c.get("files") or []]
    return c


def ultima_release(nome):
    try:
        rs = api(f"repos/{nome}/releases", limit=1)
    except LdrErro:
        return None
    if rs:
        return {"tag": rs[0].get("tag_name"), "data": rs[0].get("published_at")}
    return None
