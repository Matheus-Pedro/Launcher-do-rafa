"""ldr perfil: os ajustes DONNIE_* DESTE PC, guardados fora da pasta do Donnie (atualização nenhuma apaga).

O problema da comunidade: a IA adapta o port à máquina mexendo nos arquivos instalados, e a próxima atualização
escreve por cima. Aqui o ajuste fica em <pasta do LDR>\\perfis\\<nome>.json e vai em toda partida do `ldr jogar`
(no NVIDIA por --set, no AMD pelo ambiente). Trocar de versão, atualizar, reinstalar: o perfil continua.

Ordem (quem vem depois manda): perfil → experimento (o teste A/B precisa das chaves dele) → --set da linha de comando.

Um perfil leva a classe do PC em que foi feito (ldr pc): dá para exportar e outro tester com uma máquina parecida
importar (o LDR avisa se a classe for outra).
"""

import json
import re
import time
from pathlib import Path

from ldr import config, net, pc, sistema
from ldr.util import LdrErro, iso

CHAVE = re.compile(r"^DONNIE_[A-Z0-9_]{2,60}$")
NOME = re.compile(r"^[a-z0-9][a-z0-9._-]{0,40}$")
MENU_RS = "crates/donnie-gpu/src/host/menu.rs"


def pasta():
    return config.pasta("perfis")


def _arq(nome):
    if not NOME.match(nome or ""):
        raise LdrErro(f"nome de perfil inválido: {nome} (minúsculas, números, ponto e hífen)")
    return pasta() / f"{nome}.json"


def carregar(nome):
    f = _arq(nome)
    if not f.exists():
        return {"nome": nome, "chaves": {}, "motivos": {}, "classe": None, "gpu": None, "criado": None,
                "atualizado": None, "historico": []}
    try:
        return json.loads(f.read_text(encoding="utf-8"))
    except ValueError as e:
        raise LdrErro(f"{f} está estragado ({e})") from e


def salvar(p):
    f = _arq(p["nome"])
    p["atualizado"] = iso()
    p.setdefault("criado", p["atualizado"])
    p["criado"] = p["criado"] or p["atualizado"]
    tmp = f.with_suffix(".tmp")
    tmp.write_text(json.dumps(p, ensure_ascii=False, indent=2), encoding="utf-8")
    tmp.replace(f)
    return f


def ativo(cfg):
    return carregar(cfg.get("perfil") or "meu-pc")


def chaves_ativas(cfg):
    """As chaves que vão na partida (vazio se não houver perfil)."""
    try:
        return dict(ativo(cfg).get("chaves") or {})
    except LdrErro:
        return {}


def _carimbar(p):
    """Grava no perfil a máquina em que ele foi feito (só na primeira vez, ou se estava vazio)."""
    if not p.get("classe"):
        hw = pc.perfil() if sistema.WINDOWS else None
        if hw and hw.get("gpu"):
            p["classe"], p["gpu"] = hw["classe"], hw["gpu"]


def definir(cfg, pares, motivo=None, nome=None):
    p = carregar(nome or cfg.get("perfil") or "meu-pc")
    mudou = []
    for item in pares:
        if "=" not in item:
            raise LdrErro(f"espere CHAVE=VALOR, veio {item}")
        k, v = (x.strip() for x in item.split("=", 1))
        k = k.upper()
        if not CHAVE.match(k):
            raise LdrErro(f"{k}: o perfil só leva chaves DONNIE_* (as do F1 e as do código)",
                          dica="ldr perfil opcoes  ·  ldr chaves listar --filtro <parte>")
        if len(v) > 300 or "\n" in v:
            raise LdrErro(f"{k}: valor grande demais ou com quebra de linha")
        antes = p["chaves"].get(k)
        p["chaves"][k] = v
        if motivo:
            p.setdefault("motivos", {})[k] = motivo
        p.setdefault("historico", []).append({"quando": iso(), "chave": k, "de": antes, "para": v, "motivo": motivo})
        mudou.append({"chave": k, "de": antes, "para": v})
    p["historico"] = p["historico"][-200:]
    _carimbar(p)
    f = salvar(p)
    return {"perfil": p["nome"], "arquivo": str(f), "mudou": mudou, "chaves": p["chaves"],
            "conflitos": conflitos_f1(p["chaves"])}


def tirar(cfg, chaves, nome=None):
    p = carregar(nome or cfg.get("perfil") or "meu-pc")
    tiradas = []
    for k in chaves:
        k = k.upper()
        if k in p["chaves"]:
            p.setdefault("historico", []).append({"quando": iso(), "chave": k, "de": p["chaves"][k], "para": None})
            del p["chaves"][k]
            p.get("motivos", {}).pop(k, None)
            tiradas.append(k)
    salvar(p)
    return {"perfil": p["nome"], "tiradas": tiradas, "chaves": p["chaves"]}


def lista():
    out = []
    for f in sorted(pasta().glob("*.json")):
        try:
            d = json.loads(f.read_text(encoding="utf-8"))
            out.append({"nome": d.get("nome", f.stem), "chaves": len(d.get("chaves") or {}), "classe": d.get("classe"),
                        "atualizado": d.get("atualizado")})
        except ValueError:
            continue
    return out


def settings_f1():
    """As escolhas do menu F1 (donnie-settings.txt): CHAVE=VALOR por linha."""
    f = sistema.donnie_home() / "donnie-settings.txt"
    out = {}
    try:
        for linha in f.read_text(encoding="utf-8-sig").splitlines():
            linha = linha.strip()
            if "=" in linha and not linha.startswith("#"):
                k, v = linha.split("=", 1)
                out[k.strip()] = v.strip()
    except OSError:
        pass
    return out


def conflitos_f1(chaves):
    f1 = settings_f1()
    return [{"chave": k, "perfil": v, "f1": f1[k]} for k, v in chaves.items() if k in f1 and f1[k] != v]


def mesclar(perfil_ch, exp_ch=None, extras=None):
    """Junta na ordem perfil → experimento → --set. Devolve (chaves, sobrepostas: as do perfil que o resto trocou)."""
    out = dict(perfil_ch or {})
    sobre = []
    for fonte in (exp_ch or {}, extras or {}):
        for k, v in fonte.items():
            if k in (perfil_ch or {}) and perfil_ch[k] != v:
                sobre.append(k)
            out[k] = v
    return out, sorted(set(sobre))


# ------------------------------------------------------------------ as opções do F1 (lidas do código)

_ITEM = re.compile(r'Item\s*\{\s*var:\s*(?P<var>"[^"]*"|[A-Z_]+)\s*,\s*tab:\s*(?P<tab>\d+|[A-Z_]+)\s*,\s*label:\s*L3\("(?P<rot>[^"]*)"'
                   r'.*?values:\s*(?P<vals>&\[.*?\]|[A-Z_]+)\s*,\s*live:\s*(?P<live>true|false)\s*,\s*about:\s*L3\("(?P<sobre>[^"]*)"',
                   re.S)
_VAL = re.compile(r'\("(?P<v>[^"]*)",\s*(?:L3\("(?P<a>[^"]*)"|same\("(?P<b>[^"]*)"\)|(?P<c>[A-Z_]+))')


def opcoes_de(texto):
    """[{var, aba, rotulo, valores: [(valor, rótulo)], ao_vivo, sobre}] do menu.rs."""
    consts = dict(re.findall(r'const\s+([A-Z_]+):\s*&str\s*=\s*"([^"]*)"', texto))
    listas = {}
    for nome, corpo in re.findall(r'const\s+([A-Z_]+):\s*&\[\(&str,\s*L3\)\]\s*=\s*(&\[.*?\]);', texto, re.S):
        listas[nome] = corpo
    rot_const = {"ON": "Ligado", "OFF": "Desligado"}
    rot_const.update(dict(re.findall(r'const\s+([A-Z_]+):\s*L3\s*=\s*L3\("([^"]*)"', texto)))
    nums = {k: int(v) for k, v in re.findall(r'const\s+([A-Z_]+):\s*usize\s*=\s*(\d+)', texto)}
    # os comentários "// ---- Luz ----" antes dos itens dão o nome de cada aba
    abas = [(m.start(), m[1].strip()) for m in re.finditer(r"//\s*-{3,}\s*([^-\n]+?)\s*-{3,}", texto)]
    out = []
    for m in _ITEM.finditer(texto):
        var = m["var"].strip('"') if m["var"].startswith('"') else consts.get(m["var"], m["var"])
        vals_txt = m["vals"] if m["vals"].startswith("&") else listas.get(m["vals"], "")
        vals = [(v["v"], v["a"] or v["b"] or rot_const.get(v["c"], v["c"])) for v in _VAL.finditer(vals_txt)]
        tab = int(m["tab"]) if m["tab"].isdigit() else nums.get(m["tab"], 99)
        antes = [n for pos, n in abas if pos < m.start()]
        nome_aba = antes[-1] if antes else str(tab)
        if not m["tab"].isdigit():  # aba por constante (CONTROLS_TAB): o nome vem dela
            nome_aba = {"CONTROLS_TAB": "Controles"}.get(m["tab"], m["tab"].replace("_TAB", "").title())
        out.append({"var": var, "aba": tab, "aba_nome": nome_aba, "rotulo": m["rot"], "valores": vals, "ao_vivo": m["live"] == "true",
                    "sobre": m["sobre"]})
    nomes = {}
    for o in out:  # uma aba com itens espalhados fica com o nome do primeiro trecho dela
        nomes.setdefault(o["aba"], o["aba_nome"])
    for o in out:
        o["aba_nome"] = nomes[o["aba"]]
    return sorted(out, key=lambda o: o["aba"])


def opcoes(cfg, repo=None):
    if repo and (Path(repo) / MENU_RS).is_file():
        txt, fonte = (Path(repo) / MENU_RS).read_text(encoding="utf-8"), f"{repo} (checkout)"
    else:
        txt, fonte = net.bruto(cfg.get("donnie_repo", "RParagon/Donnie"), MENU_RS), "GitHub (main)"
    return {"fonte": fonte, "opcoes": opcoes_de(txt)}


# ------------------------------------------------------------------ sugerir, exportar, importar

def sugerir(cfg, gpu, port="donnie"):
    """A configuração que mais rendeu em PCs com esta placa (o /recomenda do painel, público)."""
    d = net.json_de(cfg["painel"].rstrip("/") + "/recomenda?" + net.urllib.parse.urlencode({"gpu": gpu, "port": port}),
                    tentativas=2)
    c = d.get("config") or {}
    return {"gpu": gpu, "port": port, "pcs": d.get("pcs"), "melhor_versao": d.get("best_version"),
            "config": c, "chaves": c.get("settings") or {}}


def exportar(cfg, nome=None):
    p = ativo(cfg) if not nome else carregar(nome)
    return {"ldr_perfil": 1, "nome": p["nome"], "classe": p.get("classe"), "gpu": p.get("gpu"), "chaves": p["chaves"],
            "motivos": p.get("motivos") or {}, "exportado": iso()}


def importar(cfg, arquivo, nome=None, forcar=False):
    try:
        d = json.loads(Path(arquivo).read_text(encoding="utf-8-sig"))
    except (OSError, ValueError) as e:
        raise LdrErro(f"não deu para ler {arquivo}: {e}") from e
    if d.get("ldr_perfil") != 1 or not isinstance(d.get("chaves"), dict):
        raise LdrErro(f"{arquivo} não é um perfil exportado pelo LDR")
    ruins = [k for k in d["chaves"] if not CHAVE.match(k)]
    if ruins:
        raise LdrErro(f"o perfil traz chaves que não são DONNIE_*: {', '.join(ruins[:5])}")
    meu = pc.perfil()["classe"] if sistema.WINDOWS else None
    aviso = None
    if d.get("classe") and meu and d["classe"] != meu:
        aviso = f"o perfil foi feito num PC {d['classe']} e este é {meu}: confira em uma partida antes de confiar"
        if d["classe"].split("-")[:2] != meu.split("-")[:2] and not forcar:
            raise LdrErro(aviso.replace("confira", "é outra família de placa;"), dica="use --forcar se quiser assim mesmo")
    destino = nome or (d.get("nome") or "importado")
    if _arq(destino).exists() and not forcar:
        raise LdrErro(f"já existe o perfil {destino}", dica="--nome outro-nome  ou  --forcar")
    p = {"nome": destino, "chaves": d["chaves"], "motivos": d.get("motivos") or {}, "classe": d.get("classe"),
         "gpu": d.get("gpu"), "criado": None, "historico": [{"quando": iso(), "importado_de": str(arquivo)}],
         "origem": {"classe": d.get("classe"), "gpu": d.get("gpu"), "exportado": d.get("exportado")}}
    salvar(p)
    return {"perfil": destino, "chaves": p["chaves"], "aviso": aviso, "usar": f"ldr perfil usar {destino}"}


def usar(cfg, nome):
    if not _arq(nome).exists():
        raise LdrErro(f"não há o perfil {nome}", dica="ldr perfil listar")
    config.definir(cfg, "perfil", nome)
    return {"perfil": nome}


def texto(d):
    from ldr import ui

    out = [ui.secao(f"perfil {d['nome']}", sub="(vai em toda partida do ldr jogar; atualização não apaga)")]
    if d.get("classe"):
        out.append(ui.fraco(f"  feito em: {d.get('gpu')}  ·  classe {d['classe']}"))
    if not d["chaves"]:
        out.append("  " + ui.info("vazio: o Donnie roda como vem (os padrões e as escolhas do F1)"))
    else:
        linhas = [{"chave": ui.pinta(k, "rosa"), "valor": ui.negrito(v), "motivo": (d.get("motivos") or {}).get(k, "")}
                  for k, v in sorted(d["chaves"].items())]
        out.append(ui.tabela(linhas, ["chave", "valor", "motivo"], ["chave", "valor", "por quê"]))
    for c in d.get("conflitos") or []:
        out.append("  " + ui.aviso(f"{c['chave']}: o perfil diz {c['perfil']}, o F1 (donnie-settings.txt) diz {c['f1']}; "
                                   "jogue uma partida e confira qual ficou valendo"))
    if d.get("outros"):
        out.append(ui.fraco("  outros perfis: " + ", ".join(f"{x['nome']} ({x['chaves']})" for x in d["outros"])))
    out.append("\n" + ui.rodape("ldr perfil set DONNIE_X=1 --motivo \"...\"", "ldr perfil opcoes", "ldr perfil sugerir",
                                "ldr perfil exportar"))
    return "\n".join(out)


def texto_opcoes(d):
    from ldr import ui

    out = [ui.secao("opções do menu F1", sub=f"lidas de {d['fonte']}")]
    aba = None
    for o in d["opcoes"]:
        if o["aba"] != aba:
            aba = o["aba"]
            out.append("\n" + ui.pinta(f"  {o['aba_nome'].upper()}", "laranja", negrito=True))
        vals = "  ".join(ui.pinta(v or '""', "rosa") + ui.fraco(f" {r}") for v, r in o["valores"])
        out.append(f"  {ui.negrito(o['rotulo'])}  {ui.fraco(o['var'])}")
        out.append(f"      {vals}")
    out.append("\n" + ui.rodape("ldr perfil set DONNIE_MENU_DLSS=performance", "\"\" = desligado / padrão"))
    return "\n".join(out)


def _agora():
    return time.time()
