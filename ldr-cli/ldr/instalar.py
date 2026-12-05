"""Instalar, atualizar e voltar versões do Donnie, lado a lado e sem tocar na instalação do launcher.

Cada versão fica na pasta dela (%LOCALAPPDATA%\\ldr\\versoes\\<pacote>-<versão>): trocar é instantâneo e voltar para a
anterior também (ldr usar). A pasta <jogo>\\donnie do launcher fica como está, para as partidas do launcher continuarem
contando a versão certa no painel.

Canais (tags das releases do RParagon/Donnie):
  estavel  donnie-v<versão>         (o que o launcher oferece)
  teste    donnieteste-v<versão>    (só pelo LDR: o launcher não vê esse prefixo)
  e as do AMD: donnieamd-v / donnieamdteste-v.
"""

import json
import os
import re
import shutil
import sys
import time
import zipfile
from pathlib import Path

from ldr import VERSION, net
from ldr.util import LdrErro, cor, iso, so_versao, tabela, titulo, versao_tupla

PREFIXOS = {("nvidia", "estavel"): "donnie-v", ("nvidia", "teste"): "donnieteste-v",
            ("amd", "estavel"): "donnieamd-v", ("amd", "teste"): "donnieamdteste-v"}
ARQUIVO = {"nvidia": "donnie-{v}-windows.zip", "amd": "donnie-amd-{v}-windows.zip"}
PACOTE = {"nvidia": "donnie", "amd": "donnie-amd"}


def dados():
    env = os.environ.get("LDR_DADOS")
    if env:
        p = Path(env)
    elif os.name == "nt" and os.environ.get("LOCALAPPDATA"):
        p = Path(os.environ["LOCALAPPDATA"]) / "ldr"
    else:
        p = Path(os.environ.get("XDG_DATA_HOME") or Path.home() / ".local" / "share") / "ldr"
    p.mkdir(parents=True, exist_ok=True)
    return p


def _estado_arq():
    return dados() / "instalados.json"


def estado():
    f = _estado_arq()
    if f.exists():
        try:
            return json.loads(f.read_text(encoding="utf-8"))
        except ValueError:
            pass
    return {"atual": {}, "versoes": {}}


def _salvar(e):
    f = _estado_arq()
    tmp = f.with_suffix(".tmp")
    tmp.write_text(json.dumps(e, ensure_ascii=False, indent=2), encoding="utf-8")
    os.replace(tmp, f)


def _tag_prefixo(tag):
    for (placa, canal), pre in sorted(PREFIXOS.items(), key=lambda x: -len(x[1])):
        if tag.startswith(pre) and re.fullmatch(r"\d+(\.\d+)*([-.][0-9A-Za-z.]+)?", tag[len(pre):]):
            return placa, canal
    return None


def disponiveis(repo, placa="nvidia", canal=None):
    """As releases do Donnie daquela placa (e canal), da mais nova para a mais velha."""
    out = []
    for r in net.releases(repo):
        pc = _tag_prefixo(r["tag_name"])
        if not pc or pc[0] != placa or (canal and pc[1] != canal) or r.get("draft"):
            continue
        out.append({"tag": r["tag_name"], "versao": so_versao(r["tag_name"]), "canal": pc[1], "placa": placa,
                    "publicada": r.get("published_at"), "notas": (r.get("body") or "")[:2000],
                    "assets": {a["name"]: a["browser_download_url"] for a in r.get("assets", [])}})
    out.sort(key=lambda x: versao_tupla(x["versao"]), reverse=True)
    return out


def _somas(texto):
    out = {}
    for linha in texto.splitlines():
        p = linha.strip().split()
        if len(p) == 2 and re.fullmatch(r"[0-9a-fA-F]{64}", p[0]):
            out[p[1].lstrip("*")] = p[0].lower()
    return out


def instalar(cfg, placa, canal="estavel", versao=None, forcar=False, mostrar=True):
    repo = cfg.get("donnie_repo", "RParagon/Donnie")
    rels = disponiveis(repo, placa, None if versao else canal)
    if not rels and not versao and canal == "teste":
        # ainda não saiu versão de teste: a estável (o tester joga o mesmo que todo mundo até sair uma)
        rels = disponiveis(repo, placa, "estavel")
    if versao:
        rel = next((r for r in rels if r["versao"] == so_versao(versao) or r["tag"] == versao), None)
        if not rel:
            raise LdrErro(f"não há release {versao} do Donnie {placa.upper()}", dica="ldr versoes --disponiveis")
    elif rels:
        rel = rels[0]
    else:
        raise LdrErro(f"nenhuma release no canal {canal} para {placa.upper()}")
    chave = f"{placa}/{rel['versao']}"
    e = estado()
    destino = dados() / "versoes" / f"{PACOTE[placa]}-{rel['versao']}"
    if chave in e["versoes"] and Path(e["versoes"][chave]["pasta"]).is_dir() and not forcar:
        e["atual"][placa] = rel["versao"]
        _salvar(e)
        return {"versao": rel["versao"], "tag": rel["tag"], "pasta": str(destino), "ja_tinha": True}
    nome = ARQUIVO[placa].format(v=rel["versao"])
    if nome not in rel["assets"]:
        zips = [n for n in rel["assets"] if n.endswith("-windows.zip")]
        if not zips:
            raise LdrErro(f"a release {rel['tag']} não tem o pacote do Windows")
        nome = zips[0]
    somas = {}
    if "SHA256SUMS.txt" in rel["assets"]:
        somas = _somas(net.texto_de(rel["assets"]["SHA256SUMS.txt"]))
    if not somas.get(nome):
        raise LdrErro(f"a release {rel['tag']} não traz o SHA256SUMS.txt com o {nome}: sem conferir, não instalo", codigo=4)
    tmp = dados() / "baixando"
    tmp.mkdir(exist_ok=True)
    zipf = tmp / nome
    if mostrar:
        print(f"baixando {rel['tag']} ({nome})", file=sys.stderr)
    sha = net.baixar(rel["assets"][nome], zipf, somas[nome], mostrar=mostrar)
    novo = destino.with_name(destino.name + ".novo")
    shutil.rmtree(novo, ignore_errors=True)
    with zipfile.ZipFile(zipf) as z:
        for info in z.infolist():
            alvo = (novo / info.filename).resolve()
            if not str(alvo).startswith(str(novo.resolve())):
                raise LdrErro(f"o pacote tem um caminho perigoso: {info.filename}", codigo=4)
        z.extractall(novo)
    # um pacote com uma pasta só dentro: sobe o conteúdo
    filhos = list(novo.iterdir())
    if len(filhos) == 1 and filhos[0].is_dir():
        for f in filhos[0].iterdir():
            shutil.move(str(f), novo / f.name)
        filhos[0].rmdir()
    shutil.rmtree(destino, ignore_errors=True)
    os.replace(novo, destino)
    zipf.unlink(missing_ok=True)
    e["versoes"][chave] = {"tag": rel["tag"], "canal": rel["canal"], "placa": placa, "pasta": str(destino),
                           "sha256": sha, "instalada": iso(), "ts": time.time()}
    e["atual"][placa] = rel["versao"]
    _salvar(e)
    removidas = limpar(cfg, placa)
    return {"versao": rel["versao"], "tag": rel["tag"], "canal": rel["canal"], "pasta": str(destino), "sha256": sha,
            "removidas": removidas, "ja_tinha": False}


def instalar_local(cfg, placa, origem, rotulo=None):
    """
    Um Donnie que você (ou a IA) compilou: vira uma versão a mais, lado a lado, com o canal "local" (as partidas dele
    ficam marcadas e não vão para o painel). origem: a pasta do build (com o donnie.exe ou o donnie.ps1) ou só o
    donnie.exe, que entra por cima de uma cópia da versão em uso.
    """
    origem = Path(origem)
    if not origem.exists():
        raise LdrErro(f"não existe: {origem}")
    exe_nome = "donnie.exe" if placa == "nvidia" else "donnie.ps1"
    base_v, base_p = atual(placa)
    rotulo = re.sub(r"[^0-9A-Za-z.-]", "-", rotulo or time.strftime("%Y%m%d%H%M"))[:30]
    versao = f"{(base_v or '0').split('+')[0]}+local.{rotulo}"
    destino = dados() / "versoes" / f"{PACOTE[placa]}-{versao}"
    novo = destino.with_name(destino.name + ".novo")
    shutil.rmtree(novo, ignore_errors=True)
    if origem.is_dir():
        if not (origem / exe_nome).is_file():
            raise LdrErro(f"a pasta {origem} não tem o {exe_nome}")
        shutil.copytree(origem, novo)
    else:
        if origem.name.lower() != exe_nome:
            raise LdrErro(f"espere a pasta do build ou o {exe_nome}, veio {origem.name}")
        if not base_p:
            raise LdrErro("só o exe precisa de uma versão em uso para servir de base", dica="ldr instalar  (ou passe a pasta inteira)")
        shutil.copytree(base_p, novo)
        shutil.copy2(origem, novo / exe_nome)
    import hashlib

    sha = hashlib.sha256((novo / exe_nome).read_bytes()).hexdigest()
    shutil.rmtree(destino, ignore_errors=True)
    os.replace(novo, destino)
    e = estado()
    e["versoes"][f"{placa}/{versao}"] = {"tag": None, "canal": "local", "placa": placa, "pasta": str(destino), "sha256": sha,
                                         "instalada": iso(), "ts": time.time(), "origem": str(origem), "base": base_v}
    e["atual"][placa] = versao
    _salvar(e)
    return {"versao": versao, "canal": "local", "pasta": str(destino), "sha256": sha, "base": base_v, "ja_tinha": False,
            "removidas": limpar(cfg, placa)}


def limpar(cfg, placa):
    """Guarda as manter_versoes mais novas (a em uso nunca sai)."""
    e = estado()
    manter = max(1, int(cfg.get("manter_versoes") or 3))
    minhas = sorted([k for k in e["versoes"] if k.startswith(placa + "/")],
                    key=lambda k: e["versoes"][k].get("ts", 0), reverse=True)
    atual = f"{placa}/{e['atual'].get(placa)}"
    fora = [k for k in minhas[manter:] if k != atual]
    for k in fora:
        shutil.rmtree(e["versoes"][k]["pasta"], ignore_errors=True)
        del e["versoes"][k]
    _salvar(e)
    return fora


def usar(placa, versao):
    e = estado()
    chave = f"{placa}/{so_versao(versao)}"
    if chave not in e["versoes"]:
        raise LdrErro(f"a {versao} não está instalada", dica=f"ldr instalar --versao {versao}")
    anterior = e["atual"].get(placa)
    e["atual"][placa] = so_versao(versao)
    _salvar(e)
    return {"placa": placa, "versao": so_versao(versao), "antes": anterior}


def remover(placa, versao):
    e = estado()
    chave = f"{placa}/{so_versao(versao)}"
    if chave not in e["versoes"]:
        raise LdrErro(f"a {versao} não está instalada")
    if e["atual"].get(placa) == so_versao(versao):
        raise LdrErro("essa é a versão em uso", dica="troque antes com: ldr usar <outra versão>")
    shutil.rmtree(e["versoes"][chave]["pasta"], ignore_errors=True)
    del e["versoes"][chave]
    _salvar(e)
    return {"removida": chave}


def atual(placa):
    """(versão, pasta) em uso, ou (None, None)."""
    e = estado()
    v = e["atual"].get(placa)
    info = e["versoes"].get(f"{placa}/{v}") if v else None
    if not info or not Path(info["pasta"]).is_dir():
        return None, None
    return v, Path(info["pasta"])


def info_versao(placa, versao):
    return estado()["versoes"].get(f"{placa}/{versao}")


def instaladas():
    e = estado()
    out = []
    for k, v in sorted(e["versoes"].items(), key=lambda kv: versao_tupla(kv[0].split("/")[1]), reverse=True):
        placa, ver = k.split("/", 1)
        out.append({"placa": placa, "versao": ver, "canal": v.get("canal"), "em_uso": e["atual"].get(placa) == ver,
                    "instalada": v.get("instalada"), "pasta": v.get("pasta")})
    return out


def texto_instaladas(d):
    if not d["instaladas"]:
        t = "nenhuma versão instalada pelo LDR (ldr instalar)"
    else:
        t = titulo("instaladas") + "\n" + tabela(
            [{**x, "em_uso": cor("● em uso", "verde") if x["em_uso"] else ""} for x in d["instaladas"]],
            ["placa", "versao", "canal", "em_uso", "instalada"], ["placa", "versão", "canal", "", "instalada em"])
    if d.get("disponiveis"):
        t += "\n\n" + titulo("disponíveis") + "\n" + tabela(d["disponiveis"], ["placa", "versao", "canal", "publicada", "tag"],
                                                           ["placa", "versão", "canal", "publicada", "tag"])
    return t


# ------------------------------------------------------------------ o próprio LDR

def atualizar_ldr(cfg):
    rels = [r for r in net.releases(cfg.get("launcher_repo", "RParagon/Launcher-do-rafa"), 50)
            if r["tag_name"].startswith("ldr-v") and not r.get("draft") and not r.get("prerelease")]
    if not rels:
        return {"atual": VERSION, "nova": None, "texto": "ainda não há release do LDR CLI"}
    rel = max(rels, key=lambda r: versao_tupla(r["tag_name"]))
    nova = so_versao(rel["tag_name"])
    if versao_tupla(nova) <= versao_tupla(VERSION):
        return {"atual": VERSION, "nova": None, "texto": f"o LDR {VERSION} já é o mais novo"}
    if not getattr(sys, "frozen", False):
        return {"atual": VERSION, "nova": nova, "texto": f"há o LDR {nova}: rodando do código, atualize com git pull"}
    assets = {a["name"]: a["browser_download_url"] for a in rel.get("assets", [])}
    if "ldr.exe" not in assets or "SHA256SUMS.txt" not in assets:
        raise LdrErro(f"a release {rel['tag_name']} não tem o ldr.exe e o SHA256SUMS.txt")
    soma = _somas(net.texto_de(assets["SHA256SUMS.txt"])).get("ldr.exe")
    exe = Path(sys.executable)
    novo = exe.with_name("ldr.exe.novo")
    net.baixar(assets["ldr.exe"], novo, soma)
    velho = exe.with_name("ldr.exe.velho")
    velho.unlink(missing_ok=True)
    os.replace(exe, velho)  # o Windows deixa renomear o .exe em uso
    os.replace(novo, exe)
    return {"atual": VERSION, "nova": nova, "texto": f"LDR atualizado para {nova} (abra de novo)"}


def _agora():
    return time.time()
