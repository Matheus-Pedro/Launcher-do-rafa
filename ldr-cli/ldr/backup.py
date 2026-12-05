"""ldr backup verificar: todo port do launcher precisa de backup completo (todos os branches, tags e histórico).

Lê a lista do .github/workflows/backup-codigo.yml do launcher, confere a release codigo-<port> de cada um (um .bundle
recente: o workflow roda a cada 6 h) e avisa de quem está fora da lista. Lição de 04/12/2026: o jaxe saiu do ar e o
código do jaxe AMD se perdeu porque o backup só tinha o zip da tag.
"""

import calendar
import re
import time
from pathlib import Path

from ldr import net
from ldr.util import cor, tabela, titulo

WORKFLOW = ".github/workflows/backup-codigo.yml"
ITEM = re.compile(r"-\s*\{\s*port:\s*([\w.-]+),\s*url:\s*'([^']+)'(?:\s*,\s*alt:\s*'([^']+)')?\s*\}")
ESSENCIAIS = {"https://github.com/RParagon/Donnie": "o próprio Donnie"}


def lista(texto):
    """Os ports do matrix; "alt" é a cópia (git.gtahub.st) que segue o backup quando a origem sai do GitHub."""
    return [{"port": m[1], "url": m[2].rstrip("/"), "alt": m[3]} for m in ITEM.finditer(texto)]


def verificar(cfg, repo_local=None, horas_max=30):
    repo = cfg.get("launcher_repo", "RParagon/Launcher-do-rafa")
    if repo_local and (Path(repo_local) / WORKFLOW).is_file():
        texto = (Path(repo_local) / WORKFLOW).read_text(encoding="utf-8")
    else:
        texto = net.bruto(repo, WORKFLOW)
    itens = lista(texto)
    rels = {}
    for pagina in range(1, 6):
        lote = net.gh(f"repos/{repo}/releases", per_page=100, page=pagina)
        for r in lote:
            if r["tag_name"].startswith("codigo-"):
                rels[r["tag_name"][7:]] = r
        if len(lote) < 100:
            break
    agora = time.time()
    out = []
    for it in itens:
        r = rels.get(it["port"])
        bundles = sorted(a["name"] for a in (r or {}).get("assets", []) if a["name"].endswith(".bundle"))
        quando = max((a.get("updated_at") or "" for a in (r or {}).get("assets", []) if a["name"].endswith(".bundle")), default="")
        horas = (agora - calendar.timegm(time.strptime(quando, "%Y-%m-%dT%H:%M:%SZ"))) / 3600 if quando else None
        estado = "sem backup" if not bundles else ("ok" if horas is not None and horas <= horas_max else "velho")
        out.append({**it, "reserva": "gtahub" if it.get("alt") and "gtahub" in it["alt"] else "", "estado": estado, "bundles": len(bundles), "ultimo": quando[:16], "horas": None if horas is None else round(horas)})
    urls = {i["url"].lower() for i in itens}
    faltando = [{"url": u, "o_que": o} for u, o in ESSENCIAIS.items() if u.lower() not in urls]
    problemas = [o for o in out if o["estado"] != "ok"] + faltando
    return {"ports": out, "fora_da_lista": faltando, "resultado": "ok" if not problemas else "atencao"}


def texto(d):
    linhas = [{**p, "estado": cor(p["estado"], "verde" if p["estado"] == "ok" else "amarelo")} for p in d["ports"]]
    t = titulo("backup completo do código dos ports") + "\n" + tabela(linhas, ["port", "estado", "bundles", "ultimo", "url", "reserva"],
                                                                     ["port", "estado", "bundles", "último", "origem", "reserva"])
    for f in d["fora_da_lista"]:
        t += "\n" + cor(f"! fora do backup: {f['url']} ({f['o_que']}): ponha no matrix do {WORKFLOW}", "amarelo")
    return t
