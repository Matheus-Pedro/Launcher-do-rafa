"""O código do Donnie lido direto do git (qualquer referência, sem checkout): as chaves DONNIE_*, o padrão de cada uma,
a tabela de opções com que o `donnie play` abre o jogo e o que mudou entre duas versões.

O padrão vem de como o código lê a chave: `toggled!("X")` = ligada a menos que X=0; `asked_for!("X")` = desligada a
menos que X=1 (crates/donnie-gpu/src/switch.rs). As lidas à mão (std::env::var) pelo jeito da comparação na linha.
"""

import os
import re
import subprocess
from pathlib import Path

from ldr.util import LdrErro

NOME = re.compile(r"\bDONNIE_[A-Z0-9_]+\b")
PASTAS = ["crates", "apps"]
PLAY = "apps/donnie/src/play.rs"
MENU = "crates/donnie-gpu/src/host/menu.rs"
NAO_CHAVES = {"DONNIE_HOME", "DONNIE_LOG", "DONNIE_DEV", "DONNIE_BUILD_NAME"}


def git(repo, *args, ok=(0,)):
    r = subprocess.run(["git", "-C", str(repo), *args], capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode not in ok:
        raise LdrErro(f"git {' '.join(args[:3])}: {r.stderr.strip()[:300]}")
    return r.stdout


def achar_repo(cfg=None, explicito=None):
    """O checkout do Donnie: --repo, a config repo_donnie, a pasta atual (ou acima) ou ../Donnie."""
    candidatos = [explicito, (cfg or {}).get("repo_donnie"), os.getcwd()]
    candidatos.append(str(Path.cwd().parent / "Donnie"))
    pais = Path(__file__).resolve().parents
    if len(pais) > 3:  # rodando do código: o Donnie ao lado do Launcher-do-rafa
        candidatos.append(str(pais[3] / "Donnie"))
    for c in candidatos:
        if not c:
            continue
        p = Path(c).resolve()
        for d in [p, *p.parents]:
            if (d / "crates" / "donnie-gpu").is_dir() and (d / "apps" / "donnie").is_dir():
                return d
    raise LdrErro("não achei o checkout do Donnie", dica="rode dentro dele, passe --repo <pasta> ou use: ldr config repo_donnie <pasta>")


def ultima_tag(repo, prefixo="donnie-v"):
    tags = [t for t in git(repo, "tag", "--list", f"{prefixo}*").split() if re.fullmatch(re.escape(prefixo) + r"\d+(\.\d+)*", t)]
    if not tags:
        return None
    return max(tags, key=lambda t: tuple(int(x) for x in t[len(prefixo):].split(".")))


def _padrao(linha, nome):
    l = linha.replace(" ", "")
    if f'toggled!("{nome}")' in l:
        return "ligada"
    if f'asked_for!("{nome}")' in l:
        return "desligada"
    # "só desliga com 0" (X=0 desliga) = ligada por padrão; "só liga com 1" = desligada
    if re.search(r'(is_none_or|map_or\(true)', l) or '!="0"' in l or '=="0"' in l or "!=Some(\"0\")" in l:
        return "ligada"
    if '=="1"' in l or "!=Some(\"1\")" in l or "==Some(\"1\")" in l or "is_some_and" in l or "is_ok_and" in l:
        return "desligada"
    if "parse::<" in l or ".parse()" in l or "parse_" in l:
        return "valor"
    return None


def chaves(repo, ref="HEAD"):
    """{nome: {"padrao", "arquivos", "usos", "menu", "play"}} das chaves DONNIE_* do código em ref."""
    saida = git(repo, "grep", "-n", "-I", "-E", r"DONNIE_[A-Z0-9_]+", ref, "--", *PASTAS, ok=(0, 1))
    out = {}
    for linha in saida.splitlines():
        # ref:caminho:linha:texto
        partes = linha.split(":", 3)
        if len(partes) < 4:
            continue
        _, caminho, num, texto = partes
        if texto.lstrip().startswith(("//", "///", "//!")):
            continue  # citada num comentário não é uma leitura
        for nome in set(NOME.findall(texto)):
            if nome in NAO_CHAVES:
                continue
            c = out.setdefault(nome, {"padrao": None, "arquivos": set(), "usos": 0, "menu": False, "play": None})
            c["arquivos"].add(caminho)
            c["usos"] += 1
            p = _padrao(texto, nome)
            if p and (c["padrao"] is None or p in ("ligada", "desligada") and c["padrao"] == "valor"):
                c["padrao"] = p
            if caminho == MENU and f'var: "{nome}"' in texto:
                c["menu"] = True
    play = tabela_play(repo, ref)
    for nome, valor in play.items():
        out.setdefault(nome, {"padrao": None, "arquivos": {PLAY}, "usos": 1, "menu": False, "play": None})["play"] = valor
    for c in out.values():
        c["arquivos"] = sorted(c["arquivos"])
    return out


def tabela_play(repo, ref="HEAD"):
    """A tabela SETTINGS do play.rs: as opções com que o `donnie play` abre o jogo (o padrão real de quem joga)."""
    try:
        txt = git(repo, "show", f"{ref}:{PLAY}")
    except LdrErro:
        return {}
    m = re.search(r"const SETTINGS: &\[\(&str, &str\)\] = &\[(.*?)\n\];", txt, re.S)
    if not m:
        return {}
    out = {}
    for linha in m[1].splitlines():
        if linha.strip().startswith("//"):
            continue
        for nome, valor in re.findall(r'\("(DONNIE_[A-Z0-9_]+)",\s*"([^"]*)"\)', linha):
            out[nome] = valor
    return out


def diff_chaves(repo, base, topo="HEAD"):
    a, b = chaves(repo, base), chaves(repo, topo)
    novas = {n: b[n] for n in b.keys() - a.keys()}
    sairam = sorted(a.keys() - b.keys())
    padrao = {n: (a[n]["padrao"], b[n]["padrao"]) for n in a.keys() & b.keys()
              if a[n]["padrao"] in ("ligada", "desligada") and b[n]["padrao"] in ("ligada", "desligada")
              and a[n]["padrao"] != b[n]["padrao"]}
    play = {n: (a.get(n, {}).get("play"), b.get(n, {}).get("play")) for n in a.keys() | b.keys()
            if a.get(n, {}).get("play") != b.get(n, {}).get("play")}
    return {"base": base, "topo": topo, "novas": novas, "sairam": sairam, "padrao_mudou": padrao, "play_mudou": play}


def arquivos_mudados(repo, base, topo="HEAD"):
    out = []
    for linha in git(repo, "diff", "--numstat", f"{base}...{topo}").splitlines():
        p = linha.split("\t")
        if len(p) == 3:
            out.append({"arquivo": p[2], "mais": int(p[0]) if p[0].isdigit() else 0, "menos": int(p[1]) if p[1].isdigit() else 0})
    return out


def diff_texto(repo, base, topo="HEAD", caminhos=()):
    return git(repo, "diff", "-U0", f"{base}...{topo}", "--", *caminhos)
