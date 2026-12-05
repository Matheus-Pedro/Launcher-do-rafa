"""ldr patch: guardar as SUAS mudanças no código do Donnie e reaplicar numa versão nova (nada se perde ao atualizar).

O caminho da comunidade ("a IA adapta o port à minha máquina") quebra na atualização: os arquivos mudados são
sobrescritos. Aqui a mudança vira um patch guardado fora do checkout (<pasta do LDR>\\patches\\<nome>\\), com a versão
base de onde saiu. Quando sai uma versão nova:

  ldr patch checar meu-ajuste            testa numa cópia temporária se o patch entra na versão nova (3-way)
  ldr patch aplicar meu-ajuste           cria um worktree novo, num ramo novo, com a versão nova + o seu patch

Nada aqui apaga trabalho: não há reset, checkout por cima nem stash. O seu checkout não é tocado (o aplicar usa um
`git worktree` ao lado); o que não entra limpo fica marcado como conflito, para você (ou a IA) resolver.
"""

import hashlib
import json
import re
import shutil
import subprocess
import tempfile
import time
from pathlib import Path

from ldr import config, donnie_src
from ldr.util import LdrErro, iso, so_versao, versao_tupla

NOME = re.compile(r"^[a-z0-9][a-z0-9._-]{0,40}$")
PREFIXOS_TAG = ("donnie-v", "donnieamd-v", "donnieteste-v", "donnieamdteste-v")


def pasta(nome=None):
    p = config.pasta("patches")
    if nome is None:
        return p
    if not NOME.match(nome):
        raise LdrErro(f"nome inválido: {nome} (minúsculas, números, ponto e hífen)")
    return p / nome


def _git_bytes(repo, *args, ok=(0,)):
    r = subprocess.run(["git", "-C", str(repo), *args], capture_output=True)
    if r.returncode not in ok:
        raise LdrErro(f"git {' '.join(args[:3])}: {r.stderr.decode(errors='replace').strip()[:300]}")
    return r.stdout


def _info(nome):
    f = pasta(nome) / "info.json"
    if not f.exists():
        raise LdrErro(f"não há o patch {nome}", dica="ldr patch listar")
    return json.loads(f.read_text(encoding="utf-8"))


def base_de(repo):
    """A tag do Donnie mais perto do HEAD (de onde o trabalho saiu)."""
    for pre in PREFIXOS_TAG:
        try:
            t = donnie_src.git(repo, "describe", "--tags", "--abbrev=0", "--match", f"{pre}*", "HEAD").strip()
            if t:
                return t
        except LdrErro:
            continue
    return None


def _arquivos(diff):
    return sorted(set(re.findall(rb"^diff --git a/(.+?) b/", diff, re.M)), key=bytes.lower)


def _contagem(diff):
    mais = sum(1 for l in diff.splitlines() if l.startswith(b"+") and not l.startswith(b"+++"))
    menos = sum(1 for l in diff.splitlines() if l.startswith(b"-") and not l.startswith(b"---"))
    return mais, menos


def salvar(repo, nome, base=None, descricao=""):
    repo = Path(repo)
    base = base or base_de(repo)
    if not base:
        raise LdrErro("não achei a tag do Donnie de onde o trabalho saiu", dica="passe --base donnie-v0.2.1")
    base_sha = donnie_src.git(repo, "rev-parse", f"{base}^{{commit}}").strip()
    diff = _git_bytes(repo, "diff", "--binary", "--no-color", "--no-ext-diff", base_sha)
    novos = [f for f in _git_bytes(repo, "ls-files", "--others", "--exclude-standard", "-z").split(b"\0") if f]
    for f in novos:
        diff += _git_bytes(repo, "diff", "--binary", "--no-color", "--no-index", "--", "/dev/null", f.decode(), ok=(0, 1))
    if not diff.strip():
        raise LdrErro(f"nada mudou desde {base}: não há o que guardar")
    d = pasta(nome)
    d.mkdir(parents=True, exist_ok=True)
    try:
        info = json.loads((d / "info.json").read_text(encoding="utf-8"))
    except (OSError, ValueError):
        info = {"nome": nome, "criado": iso(), "versoes": []}
    sha = hashlib.sha256(diff).hexdigest()
    if info["versoes"] and info["versoes"][-1]["sha256"] == sha:
        return {"nome": nome, "igual": True, **info["versoes"][-1], "pasta": str(d)}
    arq = d / f"{time.strftime('%Y%m%d-%H%M%S')}.diff"
    n = 2
    while arq.exists():
        arq, n = d / f"{time.strftime('%Y%m%d-%H%M%S')}-{n}.diff", n + 1
    arq.write_bytes(diff)
    mais, menos = _contagem(diff)
    if descricao:
        info["descricao"] = descricao
    v = {"arquivo": arq.name, "base": base, "base_sha": base_sha, "head": donnie_src.git(repo, "rev-parse", "HEAD").strip(),
         "arquivos": [a.decode(errors="replace") for a in _arquivos(diff)], "mais": mais, "menos": menos,
         "sha256": sha, "salvo": iso(), "novos": len(novos)}
    info["versoes"].append(v)
    (d / "info.json").write_text(json.dumps(info, ensure_ascii=False, indent=2), encoding="utf-8")
    return {"nome": nome, "igual": False, **v, "pasta": str(d)}


def ultimo(nome):
    info = _info(nome)
    v = info["versoes"][-1]
    return info, v, pasta(nome) / v["arquivo"]


def alvo_padrao(repo, base):
    """A tag mais nova do mesmo canal da base (donnie-v0.2.0 → a donnie-v* mais nova)."""
    pre = next((p for p in sorted(PREFIXOS_TAG, key=len, reverse=True) if base.startswith(p)), "donnie-v")
    return donnie_src.ultima_tag(repo, pre) or base


def _aplicar_em(pasta_wt, arq):
    """Aplica num worktree: direto se der, senão 3-way. Devolve {modo, conflitos, rejeitado}."""
    direto = subprocess.run(["git", "-C", str(pasta_wt), "apply", "--check", str(arq)], capture_output=True)
    if direto.returncode == 0:
        subprocess.run(["git", "-C", str(pasta_wt), "apply", "--index", str(arq)], capture_output=True, check=True)
        return {"modo": "direto", "conflitos": [], "erro": None}
    r = subprocess.run(["git", "-C", str(pasta_wt), "apply", "--3way", str(arq)], capture_output=True)
    conflitos = [l for l in _git_bytes(pasta_wt, "diff", "--name-only", "--diff-filter=U").decode().splitlines() if l]
    if r.returncode == 0:
        return {"modo": "3way", "conflitos": [], "erro": None}
    erro = r.stderr.decode(errors="replace").strip()
    return {"modo": "3way", "conflitos": conflitos, "erro": None if conflitos else erro[:600]}


def checar(repo, nome, alvo=None):
    repo = Path(repo)
    info, v, arq = ultimo(nome)
    alvo = alvo or alvo_padrao(repo, v["base"])
    tmp = Path(tempfile.mkdtemp(prefix="ldr-patch-"))
    wt = tmp / "wt"
    try:
        donnie_src.git(repo, "worktree", "add", "--detach", str(wt), f"{alvo}^{{commit}}")
        r = _aplicar_em(wt, arq)
    finally:
        subprocess.run(["git", "-C", str(repo), "worktree", "remove", "--force", str(wt)], capture_output=True)
        subprocess.run(["git", "-C", str(repo), "worktree", "prune"], capture_output=True)
        shutil.rmtree(tmp, ignore_errors=True)
    ok = not r["conflitos"] and not r["erro"]
    return {"nome": nome, "base": v["base"], "alvo": alvo, "mesma_versao": alvo == v["base"], "entra": ok, **r,
            "arquivos": v["arquivos"]}


def aplicar(repo, nome, alvo=None, destino=None):
    repo = Path(repo)
    info, v, arq = ultimo(nome)
    alvo = alvo or alvo_padrao(repo, v["base"])
    ramo_base = f"ldr/{nome}-{so_versao(alvo)}"
    ramo, n = ramo_base, 2
    existentes = set(donnie_src.git(repo, "branch", "--list", "--format=%(refname:short)").split())
    while ramo in existentes:
        ramo, n = f"{ramo_base}-{n}", n + 1
    destino = Path(destino) if destino else repo.parent / f"{repo.name}-{nome}-{so_versao(alvo)}"
    k = 2
    while destino.exists():
        destino, k = destino.with_name(f"{repo.name}-{nome}-{so_versao(alvo)}-{k}"), k + 1
    donnie_src.git(repo, "worktree", "add", "-b", ramo, str(destino), f"{alvo}^{{commit}}")
    r = _aplicar_em(destino, arq)
    return {"nome": nome, "base": v["base"], "alvo": alvo, "ramo": ramo, "pasta": str(destino), **r,
            "entra": not r["conflitos"] and not r["erro"]}


def listar():
    out = []
    for d in sorted(pasta().iterdir()) if pasta().is_dir() else []:
        try:
            info = json.loads((d / "info.json").read_text(encoding="utf-8"))
        except (OSError, ValueError):
            continue
        v = info["versoes"][-1]
        out.append({"nome": info["nome"], "base": v["base"], "arquivos": len(v["arquivos"]), "mais": v["mais"],
                    "menos": v["menos"], "salvo": v["salvo"], "versoes": len(info["versoes"]),
                    "descricao": info.get("descricao", "")})
    return out


def mostrar(nome):
    info, v, arq = ultimo(nome)
    return {**info, "ultimo": v, "diff": arq.read_bytes().decode(errors="replace")}


def pendentes(repo):
    """Os patches com base mais velha que a versão mais nova (para o aviso do ldr atualizar)."""
    out = []
    for p in listar():
        try:
            alvo = alvo_padrao(repo, p["base"]) if repo else None
        except LdrErro:
            alvo = None
        if alvo and versao_tupla(alvo) > versao_tupla(p["base"]):
            out.append({**p, "alvo": alvo})
    return out


# ------------------------------------------------------------------ textos

def texto_salvar(d):
    from ldr import ui

    if d.get("igual"):
        return ui.info(f"o patch {d['nome']} já está guardado assim (nada mudou desde o último)")
    return "\n".join([
        ui.ok(f"patch {ui.negrito(d['nome'])} guardado: {len(d['arquivos'])} arquivos, "
              f"{ui.pinta('+' + str(d['mais']), 'verde')} {ui.pinta('-' + str(d['menos']), 'vermelho')}, sobre {d['base']}"),
        ui.fraco(f"  em {d['pasta']}  (atualizar o Donnie não apaga)"),
        *[ui.fraco(f"    {ui.sim('ponto')} {a}") for a in d["arquivos"][:12]],
        "", ui.rodape(f"ldr patch checar {d['nome']}", f"ldr patch aplicar {d['nome']}"),
    ])


def texto_checar(d):
    from ldr import ui

    out = [ui.secao(f"patch {d['nome']}: {d['base']} {ui.sim('flecha')} {d['alvo']}")]
    if d["mesma_versao"]:
        out.append("  " + ui.info("o alvo é a mesma versão da base (ainda não saiu versão nova)"))
    if d["entra"]:
        out.append("  " + ui.ok(f"entra {'limpo' if d['modo'] == 'direto' else 'com 3-way (sem conflito)'}"))
        out.append("\n" + ui.rodape(f"ldr patch aplicar {d['nome']}" + ("" if d["mesma_versao"] else f" --alvo {d['alvo']}")))
    elif d["conflitos"]:
        out.append("  " + ui.aviso(f"{len(d['conflitos'])} arquivos com conflito:"))
        out += [f"      {ui.pinta(c, 'amarelo')}" for c in d["conflitos"]]
        out.append(ui.fraco("  o aplicar cria o worktree assim mesmo, com os conflitos marcados para resolver"))
    else:
        out.append("  " + ui.erro("não entra: " + (d.get("erro") or "?")))
    return "\n".join(out)


def texto_aplicar(d):
    from ldr import ui

    out = [ui.secao(f"patch {d['nome']} aplicado sobre {d['alvo']}")]
    out.append(ui.kv([("pasta", d["pasta"]), ("ramo", d["ramo"]), ("modo", d["modo"])]))
    if d["entra"]:
        out.append("  " + ui.ok("entrou sem conflito"))
    elif d["conflitos"]:
        out.append("  " + ui.aviso("resolva os conflitos (marcados com <<<<<<< nos arquivos):"))
        out += [f"      {ui.pinta(c, 'amarelo')}" for c in d["conflitos"]]
    else:
        out.append("  " + ui.erro(d.get("erro") or "não entrou"))
    out.append("\n" + ui.rodape("cargo build --release (na pasta nova)", "ldr instalar --local <pasta do build>",
                                "ldr patch salvar <nome> (de novo, na pasta nova)"))
    return "\n".join(out)


def texto_listar(d):
    from ldr import ui

    if not d["patches"]:
        return ui.info("nenhum patch guardado (ldr patch salvar <nome>, dentro do checkout do Donnie)")
    linhas = [{**p, "mud": f"{ui.pinta('+' + str(p['mais']), 'verde')} {ui.pinta('-' + str(p['menos']), 'vermelho')}"}
              for p in d["patches"]]
    t = ui.secao("patches guardados") + "\n" + ui.tabela(
        linhas, ["nome", "base", "arquivos", "mud", "versoes", "salvo", "descricao"],
        ["nome", "base", "arquivos", "linhas", "versões", "salvo", "descrição"], alinhar={"mud": "<"})
    for p in d.get("pendentes") or []:
        t += "\n  " + ui.aviso(f"{p['nome']} é da {p['base']}; já saiu a {p['alvo']}: ldr patch checar {p['nome']}")
    return t
