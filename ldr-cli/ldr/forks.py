"""A comunidade: os forks do VIctory da lista awesome-gta6-reverse-engineering (seção "VIctory forks") e os ports do
launcher. Mostra quem está no ar, quem saiu (DMCA), as versões novas e os commits que valem olhar para o Donnie.

Portar continua manual (cada fork tem outra base), mas `ldr forks portar` já traz o commit, os arquivos e a mensagem com
o crédito no formato do Donnie ("(From dono/repo sha)"), e lembra a regra: chave própria, desligada, com experimento.
"""

import concurrent.futures
import json
import re
import time

from ldr import gtahub, net
from ldr.instalar import dados
from ldr.util import LdrErro, cor, iso, tabela, titulo

AWESOME = "Ahmet-Dedeler/awesome-gta6-reverse-engineering"
LINK = re.compile(r"\[([^\]]+)\]\((https?://(?:github\.com|codeberg\.org|git\.[^/)]+)/([^/)\s]+)/([^/)\s#]+))\)")

# assuntos que costumam render para o Donnie (memória, quedas, FPS, imagem)
INTERESSE = {
    "memória": r"\b(vram|memory|memória|mem[oó]ria|heap|pool|alloc|evict|budget|commit|leak|oom|working set|trim)\b",
    "quedas": r"\b(crash|queda|device removed|tdr|hang|freeze|deadlock|panic|fix(es|ed)?|corrup)\b",
    "fps": r"\b(fps|perf|faster|speed|stall|frame ?time|latency|cpu|thread|cache)\b",
    "imagem": r"\b(flicker|pisca|artifact|shimmer|black|texture|shader|dlss|fsr|upscal|ray ?trac)\b",
}
CHAVE = re.compile(r"\b(?:DONNIE|JAXE|DARNER|VICTORY|SIXMOON|LEILA|WHIPLASH|XEN|SCARLETT|COOLFOX|LEONIDA|MINIVI|SANDBAR|TURING)_[A-Z0-9_]{3,}\b")


def da_lista(md):
    """[{nome, url, repo, host, grupo}] da seção VIctory forks (tabela e a lista dos menores)."""
    ini = md.find("### VIctory forks")
    if ini < 0:
        return []
    fim = md.find("\n## ", ini)
    sec = md[ini:fim if fim > 0 else None]
    out, vistos = [], set()
    for linha in sec.splitlines():
        if linha.startswith("> "):
            continue  # o aviso dos derrubados
        grupo = "tabela" if linha.startswith("| **[") else "menores" if linha.startswith("- [") else None
        if not grupo:
            continue
        m = LINK.search(linha)
        if not m:
            continue
        host = m[2].split("/")[2]
        repo = f"{m[3]}/{m[4]}".removesuffix(".git")
        if repo.lower() in vistos:
            continue
        vistos.add(repo.lower())
        out.append({"nome": m[1].strip(), "url": m[2], "repo": repo, "host": host, "grupo": grupo})
    return out


def listar(fonte_md=None):
    md = fonte_md if fonte_md is not None else net.bruto(AWESOME, "README.md")
    return da_lista(md)


def _no_gtahub(f, estado_sem):
    """O fork fora do GitHub: procura a cópia (ou o original) no git.gtahub.st."""
    try:
        nome, info = gtahub.achar(f["repo"], f["host"])
    except LdrErro as e:
        return {**f, "estado": estado_sem, "push": None, "release": None, "erro": str(e)[:160]}
    if not nome:
        return {**f, "estado": estado_sem, "push": None, "release": None}
    return {**f, "estado": "no gtahub", "gtahub": nome, "push": info.get("updated_at"), "release": gtahub.ultima_release(nome),
            "saiu_em": gtahub.saiu_em(info), "url_gtahub": info.get("html_url")}


def _status_um(f):
    if f["host"] != "github.com":
        return _no_gtahub(f, "fora do GitHub")
    try:
        info = net.gh_existe(f"repos/{f['repo']}")
    except LdrErro as e:  # um recusado (limite, acesso) não derruba a lista
        return {**f, "estado": "sem resposta", "push": None, "release": None, "erro": str(e)[:160]}
    if info is None:
        return _no_gtahub(f, "fora do ar")
    rel = None
    try:
        rels = net.gh(f"repos/{f['repo']}/releases", per_page=1)
        if rels:
            rel = {"tag": rels[0]["tag_name"], "data": rels[0].get("published_at")}
    except LdrErro:
        pass
    return {**f, "estado": "arquivado" if info.get("archived") else "no ar", "push": info.get("pushed_at"),
            "estrelas": info.get("stargazers_count"), "ramo": info.get("default_branch"), "release": rel}


def status(lista, paralelo=6):
    with concurrent.futures.ThreadPoolExecutor(paralelo) as ex:
        res = list(ex.map(_status_um, lista))
    anterior = _snapshot()
    for r in res:
        a = anterior.get(r["repo"])
        if a:
            if a.get("estado") == "no ar" and r["estado"] in ("fora do ar", "no gtahub"):
                r["mudou"] = "saiu do GitHub" + (" (cópia no gtahub)" if r["estado"] == "no gtahub" else "")
            elif (a.get("release") or {}).get("tag") != (r.get("release") or {}).get("tag") and r.get("release"):
                r["mudou"] = f"versão nova {r['release']['tag']}"
    _snapshot({r["repo"]: r for r in res})
    res.sort(key=lambda r: r.get("push") or "", reverse=True)
    return {"quando": iso(), "forks": res}


def _snapshot(novo=None):
    f = dados() / "forks.json"
    if novo is None:
        try:
            return json.loads(f.read_text(encoding="utf-8"))
        except (OSError, ValueError):
            return {}
    f.write_text(json.dumps(novo, ensure_ascii=False, indent=1), encoding="utf-8")
    return novo


def classificar(msg):
    low = msg.lower()
    temas = [t for t, rx in INTERESSE.items() if re.search(rx, low)]
    chaves = sorted(set(CHAVE.findall(msg)))
    return temas, chaves, len(temas) + 2 * len(chaves)


def novidades(lista, desde_s, paralelo=6):
    desde = iso(time.time() - desde_s)

    def um(f):
        onde, cs = f["repo"], None
        if f["host"] == "github.com":
            try:
                cs = net.gh(f"repos/{f['repo']}/commits", since=desde, per_page=50)
            except LdrErro:
                cs = None
        if cs is None:  # saiu do GitHub (ou nunca esteve): a cópia do gtahub
            try:
                nome, _ = gtahub.achar(f["repo"], f["host"])
                cs = gtahub.commits(nome, desde) if nome else []
                onde = f"gtahub:{nome}" if nome else onde
            except LdrErro:
                return []
        out = []
        for c in cs or []:
            msg = c["commit"]["message"]
            temas, chaves, nota = classificar(msg)
            out.append({"repo": onde, "nome": f["nome"], "sha": c["sha"][:12], "data": c["commit"]["author"]["date"],
                        "titulo": msg.splitlines()[0][:140], "temas": temas, "chaves": chaves, "interesse": nota,
                        "url": c.get("html_url")})
        return out

    with concurrent.futures.ThreadPoolExecutor(paralelo) as ex:
        tudo = [c for lst in ex.map(um, lista) for c in lst]
    tudo.sort(key=lambda c: (c["interesse"], c["data"]), reverse=True)
    return {"desde": desde, "commits": tudo}


def portar(repo, sha):
    """repo: dono/repo do GitHub, ou gtahub:<dono>/<repo> (também quando o GitHub não tem mais o repositório)."""
    c = None
    if not repo.startswith("gtahub:"):
        try:
            c = net.gh(f"repos/{repo}/commits/{sha}")
        except LdrErro as e:
            if "HTTP 404" not in str(e) and "HTTP 451" not in str(e) and "HTTP 422" not in str(e):
                raise
    if c is None:
        nome = repo.removeprefix("gtahub:") if repo.startswith("gtahub:") else gtahub.achar(repo)[0]
        if not nome:
            raise LdrErro(f"não achei {repo} nem no GitHub nem no gtahub")
        c = gtahub.commit(nome, sha)
        repo = repo.removeprefix("gtahub:")
    msg = c["commit"]["message"]
    temas, chaves, _ = classificar(msg)
    arqs = [{"arquivo": f["filename"], "mais": f.get("additions"), "menos": f.get("deletions")} for f in c.get("files") or []]
    curto = c["sha"][:8]
    titulo_ = msg.splitlines()[0][:72]
    modelo = (f"<o que muda, em português, para quem joga>\n\n<por quê, com o número medido>\n"
              f"Atrás de DONNIE_<NOME> (desligada por padrão até o experimento aprovar).\n\n"
              f"(From {repo} {curto}: \"{titulo_}\")")
    return {"repo": repo, "sha": c["sha"], "titulo": msg.splitlines()[0], "mensagem": msg, "autor": c["commit"]["author"]["name"],
            "data": c["commit"]["author"]["date"], "arquivos": arqs, "temas": temas, "chaves": chaves,
            "modelo_commit": modelo,
            "passos": ["portar só a ideia, atrás de uma chave DONNIE_* nova e desligada (asked_for!)",
                       "comentário //! com o porquê e o crédito (From dono/repo sha), como o resto do código",
                       "ldr experimento novo <id> --chave DONNIE_<NOME>=1 --origem \"" + f"{repo} {curto}" + "\"",
                       "ldr release checar antes de pedir a versão de teste"]}


def gtahub_lista(filtro=None, tipo=None):
    """Todos os repositórios do gtahub, com os novos desde a última vez (snapshot em <dados>/gtahub.json)."""
    rs = gtahub.todos()
    if filtro:
        rs = [r for r in rs if filtro.lower() in (r["nome"] + r["descricao"]).lower()]
    if tipo:
        rs = [r for r in rs if r["tipo"] == tipo]
    f = dados() / "gtahub.json"
    try:
        antes = set(json.loads(f.read_text(encoding="utf-8")))
    except (OSError, ValueError):
        antes = None
    if not filtro and not tipo:
        f.write_text(json.dumps(sorted(r["nome"] for r in rs)), encoding="utf-8")
    for r in rs:
        r["novo"] = antes is not None and r["nome"] not in antes
    rs.sort(key=lambda r: (not r["novo"], r["atualizado"] or ""), reverse=False)
    rs.sort(key=lambda r: r["novo"], reverse=True)
    contagem = {}
    for r in rs:
        contagem[r["tipo"]] = contagem.get(r["tipo"], 0) + 1
    return {"quando": iso(), "total": len(rs), "tipos": contagem, "primeira_vez": antes is None, "repos": rs}


def texto_gtahub(d):
    from ldr import ui

    cores = {"saiu do GitHub": "vermelho", "cópia": "azul", "fork do Darner": "cinza", "fork": "roxo", "próprio": "laranja"}
    out = [ui.secao(f"git.gtahub.st: {d['total']} repositórios"),
           "  " + "  ".join(ui.pinta(f"{t} {n}", cores.get(t, "branco")) for t, n in sorted(d["tipos"].items(), key=lambda x: -x[1]))]
    novos = [r for r in d["repos"] if r["novo"]]
    if novos:
        out.append("  " + ui.ok(f"{len(novos)} novos desde a última vez"))
    lista = [r for r in d["repos"] if r["tipo"] != "fork do Darner"] if len(d["repos"]) > 80 else d["repos"]
    linhas = [{"nome": (ui.pinta("● ", "verde") if r["novo"] else "") + r["nome"],
               "tipo": ui.pinta(r["tipo"], cores.get(r["tipo"], "branco")),
               "quando": (r["saiu_em"] and f"saiu {r['saiu_em']}") or (r["atualizado"] or "")[:10],
               "mb": r["mb"], "descricao": r["descricao"] + (ui.pinta("  (grande)", "amarelo") if r["grande"] else "")}
              for r in lista[:150]]
    out.append(ui.tabela(linhas, ["nome", "tipo", "quando", "mb", "descricao"], ["repositório", "tipo", "quando", "MB", "o que é"]))
    if len(lista) < len(d["repos"]):
        out.append(ui.fraco(f"  {len(d['repos']) - len(lista)} forks do Darner escondidos (--tipo \"fork do Darner\")"))
    out.append(ui.fraco("  cuidado: código de repositório derrubado por DMCA, trazido para o Donnie (no GitHub), pode atrair a mesma "
                        "derrubada; traga a ideia, como experimento, com crédito"))
    return "\n".join(out)


def texto_status(d):
    linhas = [{"nome": f["nome"][:28], "repo": (f.get("gtahub") or f["repo"])[:44],
               "estado": cor(f["estado"], "verde" if f["estado"] == "no ar" else "amarelo" if f["estado"] == "no gtahub" else "vermelho"),
               "push": (f.get("push") or "")[:10], "release": (f.get("release") or {}).get("tag", ""), "mudou": f.get("mudou", "")}
              for f in d["forks"]]
    return titulo(f"forks do VIctory ({len(linhas)})") + "\n" + tabela(linhas, ["nome", "repo", "estado", "push", "release", "mudou"],
                                                                     ["nome", "repositório", "estado", "último push", "release", "novidade"])


def texto_novidades(d):
    if not d["commits"]:
        return f"nenhum commit desde {d['desde'][:10]}"
    out = [titulo(f"commits desde {d['desde'][:10]} (os de mais interesse primeiro)")]
    for c in d["commits"][:60]:
        marca = ", ".join(c["temas"] + c["chaves"])
        out.append(f"  {c['data'][:10]} {c['repo']}@{c['sha'][:8]}  {c['titulo']}" + (cor(f"  [{marca}]", "rosa") if marca else ""))
    return "\n".join(out)
