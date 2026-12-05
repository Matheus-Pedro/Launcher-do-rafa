"""Experimentos A/B: uma mudança do Donnie atrás de uma chave DONNIE_*, testada às cegas pelos testers antes de virar
padrão. O arquivo fica no repositório do Donnie, em .ldr/experimentos/<id>.toml:

    id = "thin-upload-order"
    titulo = "Ordem dos envios nas listas finas"
    descricao = "Corrige os piscos de pele preta; um envio pode esperar até 50 ms."
    estado = "teste"            # rascunho | teste | aprovado | reprovado | encerrado
    port = "donnie"             # donnie | donnieamd
    versao_minima = "0.2.0"
    objetivo = "imagem"         # quedas | fps | memoria | imagem
    origem = "Darner PR #302"
    [a]                         # o controle (o padrão de hoje)
    DONNIE_THIN_UPLOAD_ORDER = "0"
    [b]                         # a mudança
    DONNIE_THIN_UPLOAD_ORDER = "1"
    [criterios]                 # opcional: o que precisa para decidir
    min_sessoes = 10
    min_pcs = 5

A partida de teste sorteia o lado que o PC jogou menos (equilibra os dois) e não diz qual foi: a nota do tester fica
sem o viés de saber. O resultado junta, PC a PC, só quem jogou os dois lados (tira a diferença de PC).
"""

import re
import statistics
import tomllib
from pathlib import Path

from ldr import pc, ui
from ldr import net, stats
from ldr.util import LdrErro, cor, pct, tabela, titulo, veredito_cor, versao_tupla

PASTA = ".ldr/experimentos"
ESTADOS = ("rascunho", "teste", "aprovado", "reprovado", "encerrado")
ID = re.compile(r"^[a-z0-9][a-z0-9-]{1,40}$")
CRITERIOS_TESTE = {"min_sessoes": 10, "min_pcs": 5}


def validar(e, nome="?", chaves_codigo=None):
    """Lista de problemas do experimento (vazia = bom)."""
    p = []
    if not ID.match(str(e.get("id", ""))):
        p.append(f"{nome}: id inválido (minúsculas, números e hífen)")
    if e.get("estado") not in ESTADOS:
        p.append(f"{nome}: estado deve ser um de {', '.join(ESTADOS)}")
    a, b = e.get("a") or {}, e.get("b") or {}
    if not b:
        p.append(f"{nome}: falta a seção [b] (as chaves da mudança)")
    for lado, d in (("a", a), ("b", b)):
        for k, v in d.items():
            if not re.fullmatch(r"(DONNIE|JAXE)_[A-Z0-9_]+", k):
                p.append(f"{nome}: [{lado}] {k}: só chaves DONNIE_* (ou JAXE_* no AMD)")
            if not isinstance(v, str):
                p.append(f"{nome}: [{lado}] {k}: o valor vai entre aspas")
            if chaves_codigo is not None and k.startswith("DONNIE_") and k not in chaves_codigo:
                p.append(f"{nome}: [{lado}] {k} não existe no código")
    if a and b and all(a.get(k) == b.get(k) for k in set(a) | set(b)):
        p.append(f"{nome}: os lados a e b são iguais")
    para = e.get("para") or {}
    for f in para.get("familias") or []:
        if f not in pc.FAMILIAS:
            p.append(f"{nome}: [para] família desconhecida: {f} (as de ldr pc: {', '.join(pc.FAMILIAS)})")
    if "vram_max_gb" in para and not isinstance(para["vram_max_gb"], (int, float)):
        p.append(f"{nome}: [para] vram_max_gb é um número (ex.: 6)")
    if len(set(a) | set(b)) > 3:
        p.append(f"{nome}: mais de 3 chaves: um experimento testa uma ideia só")
    return p


def carregar_local(repo):
    pasta = Path(repo) / PASTA
    out = []
    for f in sorted(pasta.glob("*.toml")) if pasta.is_dir() else []:
        try:
            e = tomllib.loads(f.read_text(encoding="utf-8"))
        except tomllib.TOMLDecodeError as ex:
            raise LdrErro(f"{f}: TOML inválido ({ex})") from ex
        e["_arquivo"] = str(f)
        out.append(e)
    return out


def carregar_github(repo_gh, ref="main"):
    try:
        itens = net.gh(f"repos/{repo_gh}/contents/{PASTA}", ref=ref)
    except LdrErro as ex:
        if "HTTP 404" in str(ex):
            return []
        raise
    out = []
    for it in itens:
        if it.get("name", "").endswith(".toml"):
            e = tomllib.loads(net.bruto(repo_gh, f"{PASTA}/{it['name']}", ref))
            e["_arquivo"] = f"{repo_gh}:{PASTA}/{it['name']}"
            out.append(e)
    return out


def carregar(cfg, repo=None):
    """Do checkout local (dev) ou do GitHub (tester)."""
    if repo:
        return carregar_local(repo)
    return carregar_github(cfg.get("donnie_repo", "RParagon/Donnie"))


def achar(lista, id_):
    for e in lista:
        if e.get("id") == id_:
            return e
    raise LdrErro(f"experimento não encontrado: {id_}", dica="ldr experimento listar")


def serve(e, maquina):
    """Se o experimento vale para esta máquina. [para] é opcional: familias = [...] (as de ldr pc) e vram_max_gb
    (ideias de placa pouca memória não rodam numa de 12 GB: lá só fariam ruído e tirariam nitidez). Máquina
    desconhecida (sem placa detectada) não entra num experimento com alvo."""
    para = e.get("para") or {}
    if not para:
        return True
    if not maquina or not maquina.get("familia"):
        return False
    if para.get("familias") and maquina["familia"] not in para["familias"]:
        return False
    if para.get("vram_max_gb") is not None and not (maquina.get("vram_gb") and maquina["vram_gb"] <= para["vram_max_gb"] + 0.5):
        return False
    return True


def ativos(lista, versao=None, port="donnie", maquina=None):
    out = [e for e in lista if e.get("estado") == "teste" and e.get("port", "donnie") == port]
    if versao:
        out = [e for e in out if versao_tupla(versao) >= versao_tupla(e.get("versao_minima", "0"))]
    return [e for e in out if serve(e, maquina)]


def escolher_lado(historico, id_, sorteio=None):
    """O lado que este PC jogou menos neste experimento; empate: sorteio (secrets)."""
    n = {"a": 0, "b": 0}
    for s in historico:
        if s.get("exp") == id_ and s.get("lado") in n and s.get("resultado") != "nao_abriu":
            n[s["lado"]] += 1
    if n["a"] != n["b"]:
        return "a" if n["a"] < n["b"] else "b"
    if sorteio is None:
        import secrets

        sorteio = secrets.randbelow(2)
    return "ab"[sorteio]


def novo(repo, id_, chaves_b, titulo_="", descricao="", objetivo="", origem="", chaves_a=None, versao_minima="", port="donnie"):
    if not ID.match(id_):
        raise LdrErro("id inválido: minúsculas, números e hífen (ex.: thin-upload-order)")
    f = Path(repo) / PASTA / f"{id_}.toml"
    if f.exists():
        raise LdrErro(f"já existe: {f}")
    a = chaves_a or {}
    for k in chaves_b:
        a.setdefault(k, "0" if chaves_b[k] != "0" else "1")
    linhas = [f'id = "{id_}"', f'titulo = "{titulo_ or id_}"', f'descricao = "{descricao}"', 'estado = "rascunho"',
              f'port = "{port}"', f'versao_minima = "{versao_minima}"', f'objetivo = "{objetivo}"', f'origem = "{origem}"', "",
              "[a]  # o controle: como é hoje"]
    linhas += [f'{k} = "{v}"' for k, v in a.items()] + ["", "[b]  # a mudança"] + [f'{k} = "{v}"' for k, v in chaves_b.items()]
    linhas += ["", "[criterios]", "min_sessoes = 10", "min_pcs = 5", ""]
    f.parent.mkdir(parents=True, exist_ok=True)
    f.write_text("\n".join(linhas), encoding="utf-8")
    return str(f)


# ------------------------------------------------------------------ resultado

def resultado(e, linhas):
    """
    linhas: as partidas do experimento ({"tester", "lado", "resultado", "minutos", "fps_avg", "nota", ...}), do servidor
    ou locais. Junta PC a PC só quem jogou os dois lados.
    """
    por_pc = {}
    for r in linhas:
        if r.get("lado") in ("a", "b") and r.get("tester"):
            por_pc.setdefault(r["tester"], {"a": [], "b": []})[r["lado"]].append(r)
    pares = {pc: d for pc, d in por_pc.items() if d["a"] and d["b"]}

    def soma(lado):
        rs = [r for d in pares.values() for r in d[lado]]
        jogou = [r for r in rs if r.get("resultado") != "nao_abriu"]
        notas = [r["nota"] for r in rs if isinstance(r.get("nota"), (int, float))]
        return {"sessoes": len(rs), "quedas": sum(1 for r in rs if r.get("resultado") == "caiu"),
                "long10": sum(1 for r in rs if (r.get("minutos") or 0) >= 10), "pcs": len(pares),
                "nao_abriu": sum(1 for r in rs if r.get("resultado") == "nao_abriu"),
                "minutos": round(statistics.fmean([r.get("minutos") or 0 for r in jogou]), 1) if jogou else None,
                "nota": round(statistics.fmean(notas), 2) if notas else None, "notas": len(notas)}

    fps_rel = []
    for d in pares.values():
        fa = [r["fps_avg"] for r in d["a"] if r.get("fps_avg")]
        fb = [r["fps_avg"] for r in d["b"] if r.get("fps_avg")]
        if fa and fb:
            fps_rel.append(statistics.median(fb) / statistics.median(fa) - 1)
    a, b = soma("a"), soma("b")
    b["fps_rel"] = fps_rel
    crit = {**CRITERIOS_TESTE, **(e.get("criterios") or {})}
    v = stats.veredito(a, b, crit, objetivo=e.get("objetivo"))
    if a["nota"] is not None and b["nota"] is not None:
        v["metricas"]["nota"] = {"a": a["nota"], "b": b["nota"], "diff": round(b["nota"] - a["nota"], 2)}
    b.pop("fps_rel")
    return {"id": e.get("id"), "titulo": e.get("titulo"), "objetivo": e.get("objetivo"), "pcs_total": len(por_pc),
            "pcs_pareados": len(pares), "partidas": len(linhas), "a": a, "b": b, **v,
            **por_familia(por_pc, pares)}


def por_familia(por_pc, pares):
    """Cada PC é um PC: o resultado por família de placa (ldr pc) e as famílias que ainda não têm tester."""
    grupos = {}
    for t, d in pares.items():
        rs = d["a"] + d["b"]
        gpu = next((r.get("gpu") for r in rs if r.get("gpu")), "")
        g = grupos.setdefault(pc.familia_de(gpu), {"pcs": 0, "a": [0, 0], "b": [0, 0], "fps_rel": []})
        g["pcs"] += 1
        for lado in "ab":
            g[lado][0] += sum(1 for r in d[lado] if r.get("resultado") == "caiu")
            g[lado][1] += len(d[lado])
        fa = [r["fps_avg"] for r in d["a"] if r.get("fps_avg")]
        fb = [r["fps_avg"] for r in d["b"] if r.get("fps_avg")]
        if fa and fb:
            g["fps_rel"].append(statistics.median(fb) / statistics.median(fa) - 1)
    out = []
    for fam, g in sorted(grupos.items(), key=lambda kv: -kv[1]["pcs"]):
        out.append({"familia": fam, "rotulo": pc.FAMILIAS.get(fam, (fam,))[0], "pcs": g["pcs"],
                    "quedas_a": g["a"][0] / g["a"][1] if g["a"][1] else None,
                    "quedas_b": g["b"][0] / g["b"][1] if g["b"][1] else None,
                    "fps_rel": statistics.median(g["fps_rel"]) if g["fps_rel"] else None,
                    "pouco": g["pcs"] < 3})
    so_um_lado = {pc.familia_de(next((r.get("gpu") for r in d["a"] + d["b"] if r.get("gpu")), ""))
                  for t, d in por_pc.items() if t not in pares}
    faltam = [f for f in pc.FAMILIAS_CHAVE if f not in grupos]
    return {"familias": out, "faltam_familias": [{"familia": f, "rotulo": pc.FAMILIAS[f][0],
                                                   "so_um_lado": f in so_um_lado} for f in faltam]}


def texto_resultado(d):
    out = [titulo(f"experimento {d['id']}: {d.get('titulo') or ''}"),
           f"{d['partidas']} partidas de {d['pcs_total']} PCs; {d['pcs_pareados']} PCs jogaram os dois lados (só eles contam)"]
    a, b = d["a"], d["b"]
    linhas = [
        {"m": "partidas", "a": a["sessoes"], "b": b["sessoes"]},
        {"m": "caiu", "a": pct(d["metricas"]["taxa_quedas"][0]), "b": pct(d["metricas"]["taxa_quedas"][1])},
        {"m": "10 min+", "a": pct(d["metricas"]["taxa_long10"][0]), "b": pct(d["metricas"]["taxa_long10"][1])},
        {"m": "não abriu", "a": a["nao_abriu"], "b": b["nao_abriu"]},
        {"m": "minutos", "a": a["minutos"], "b": b["minutos"]},
        {"m": "nota (1-5)", "a": a["nota"], "b": b["nota"]},
    ]
    out.append(tabela(linhas, ["m", "a", "b"], ["", "a (controle)", "b (mudança)"]))
    f = d["metricas"].get("fps")
    if f:
        faixa = f" (95%: {f['lo'] * 100:+.1f}% a {f['hi'] * 100:+.1f}%)" if f.get("lo") is not None else ""
        out.append(f"FPS no mesmo PC: {f['diff_rel'] * 100:+.1f}%{faixa}, {f['pcs']} PCs")
    if d.get("familias"):
        out.append("")
        out.append(ui.secao("por família de placa", "laranja", sub="(cada PC é um PC)"))
        linhas = []
        for g in d["familias"]:
            fr = g["fps_rel"]
            linhas.append({"fam": g["rotulo"] + (ui.fraco(" (poucos)") if g["pouco"] else ""), "pcs": g["pcs"],
                           "qa": pct(g["quedas_a"]), "qb": pct(g["quedas_b"]),
                           "fps": "-" if fr is None else ui.pinta(f"{fr * 100:+.1f}%", "verde" if fr > 0.01 else "vermelho" if fr < -0.01 else "cinza")})
        out.append(ui.tabela(linhas, ["fam", "pcs", "qa", "qb", "fps"], ["família", "PCs", "caiu a", "caiu b", "FPS b vs a"]))
    if d.get("faltam_familias"):
        nomes = ", ".join(f["rotulo"] + (" (só um lado)" if f["so_um_lado"] else "") for f in d["faltam_familias"])
        out.append("  " + ui.aviso(f"sem tester pareado: {nomes}"))
        out.append(ui.fraco("      um resultado sem essas placas não vale para elas: chame testers com elas (ldr jogar --auto)"))
    out.append(ui.veredito(d["veredito"], d["motivos"], d["alertas"]))
    return "\n".join(out)


def texto_lista(lista):
    linhas = [{"id": e.get("id"), "estado": e.get("estado"), "port": e.get("port", "donnie"), "obj": e.get("objetivo"),
               "desde": e.get("versao_minima"), "titulo": e.get("titulo")} for e in lista]
    return tabela(linhas, ["id", "estado", "port", "obj", "desde", "titulo"],
                  ["id", "estado", "port", "objetivo", "desde", "título"]) if linhas else "nenhum experimento"
