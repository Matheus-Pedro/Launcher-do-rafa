"""ldr: a linha de comando. Cada comando devolve dados (impressos em texto ou, com --json, em JSON para agentes)."""

import argparse
import json
import sys
from pathlib import Path

from ldr import (VERSION, backup, windows, compat, config, contexto, donnie_src, experimentos, forks, ia, instalar, jogar, logs,
                 net, painel, pastas, patch, pc, perfil, release, sistema, tela, ui)
from ldr.util import LdrErro, cor, duracao, emitir, fmt, tabela, titulo


# ------------------------------------------------------------------ ações (também usadas pelo ldr mcp)

def _repo_opcional(cfg, a):
    try:
        return donnie_src.achar_repo(cfg, getattr(a, "repo", None))
    except LdrErro:
        return None


def a_doutor(cfg, a):
    exe = sistema.achar_jogo(cfg)
    pl = sistema.placa_principal()
    itens = []

    def item(nome, ok, texto, dica=None):
        itens.append({"item": nome, "ok": ok, "texto": texto, "dica": dica})

    item("python", sys.version_info >= (3, 11), sys.version.split()[0], "precisa do Python 3.11 ou mais novo")
    item("sistema", sistema.WINDOWS, sistema.so(), None if sistema.WINDOWS else "jogar só no Windows; o resto funciona aqui")
    item("jogo", exe is not None, str(exe) if exe else "não achado", "ldr config jogo \"<pasta do jogo>\"")
    item("placa", bool(pl["nome"]) or not sistema.WINDOWS, f"{pl['nome'] or '-'} ({fmt(pl['vram_gb'])} GB)", None)
    item("memória", (sistema.ram_gb() or 0) >= 16 or not sistema.WINDOWS, f"{fmt(sistema.ram_gb())} GB de RAM", "o jogo pede 16 GB ou mais (32 recomendados)")
    if sistema.WINDOWS:
        ok_pf, txt_pf, dica_pf = pc.avaliar_pagefile(sistema.pagefile(), sistema.ram_gb())
        if ok_pf is not None:
            item("memória virtual", ok_pf, txt_pf, dica_pf)
    for placa in ("nvidia", "amd"):
        v, p = instalar.atual(placa)
        if v:
            item(f"donnie {placa}", True, f"{v} em {p}")
    livre = sistema.espaco_livre_gb(instalar.dados())
    item("disco", (livre or 0) >= 5, f"{fmt(livre)} GB livres na pasta do LDR", "cada versão ocupa uns 200 MB; o cache de shaders, mais")
    try:
        net.json_de(cfg["painel"].rstrip("/") + "/compat", tentativas=1)
        item("painel", True, cfg["painel"])
    except LdrErro as e:
        item("painel", False, str(e))
    try:
        net.gh("rate_limit")
        item("github", True, "api.github.com responde")
    except LdrErro as e:
        item("github", False, str(e), getattr(e, "dica", None))
    if cfg.get("papel") == "dev":
        try:
            painel.ler(cfg, "/api/resumo", dias=1)
            item("leitura do painel", True, "o painel deixa ler (versões, erros, testes)")
        except LdrErro as e:
            item("leitura do painel", False, str(e), e.dica)
    item("papel", True, f"{cfg['papel']} (canal {cfg['canal']})")
    return {"itens": itens, "ok": all(i["ok"] for i in itens if i["item"] in ("python", "jogo", "painel"))}


def t_doutor(d):
    out = [ui.logo(VERSION, compacto=True), "", titulo("doutor")]
    w = max(ui.largura(i["item"]) for i in d["itens"])
    for i in d["itens"]:
        marca = ui.pinta(ui.sim("ok"), "verde", negrito=True) if i["ok"] else ui.pinta(ui.sim("aviso"), "amarelo", negrito=True)
        out.append(f"  {marca} {ui.pinta(ui.ajustar(i['item'], w), 'cinza')}  {i['texto']}")
        if not i["ok"] and i.get("dica"):
            out.append(" " * (w + 6) + ui.dica(i["dica"]))
    bons = sum(1 for i in d["itens"] if i["ok"])
    out.append("")
    out.append(f"  {ui.barra(bons / len(d['itens']), 24, 'verde' if d['ok'] else 'amarelo')}  {bons}/{len(d['itens'])} em ordem  "
               + ui.selo("ok" if d["ok"] else "atencao"))
    return "\n".join(out)


def a_inicio(cfg, a):
    """Primeira vez: acha o jogo, a placa e (se pedido) instala a versão do canal."""
    passos = []
    if not sistema.exe_do_jogo(cfg.get("jogo")):
        g = a.jogo or sistema.pasta_do_launcher()
        if g and sistema.exe_do_jogo(g):
            config.definir(cfg, "jogo", str(Path(g)))
            passos.append(f"jogo: {g}" + (" (do Launcher do Rafa)" if not a.jogo else ""))
        elif a.jogo:
            raise LdrErro(f"não há game_scarlett_master.exe em {a.jogo}")
        else:
            passos.append("jogo não achado: ldr inicio --jogo \"<pasta do jogo>\"")
    if a.papel:
        config.definir(cfg, "papel", a.papel)
        config.definir(cfg, "canal", "teste" if a.papel in ("tester", "dev") and a.canal != "estavel" else "estavel")
    pl = sistema.placa_principal()
    tipo = sistema.tipo_placa(pl["nome"])
    if tipo:
        passos.append(f"placa: {pl['nome']} → pacote {tipo.upper()}")
    if a.instalar:
        r = instalar.instalar(cfg, tipo or "nvidia", cfg["canal"])
        passos.append(f"instalado: Donnie {r['versao']} ({r.get('canal', cfg['canal'])})")
    return {"passos": passos, "config": {k: cfg.get(k) for k in ("papel", "canal", "jogo", "placa")}}


def a_config(cfg, a):
    if a.chave and a.valor is not None:
        config.definir(cfg, a.chave, a.valor)
    if a.chave and a.valor is None:
        if a.chave not in config.PADRAO and a.chave != "tester_id":
            raise LdrErro(f"opção desconhecida: {a.chave}")
        return {a.chave: cfg.get(a.chave)}
    return {"arquivo": str(config.arquivo()), **{k: v for k, v in cfg.items() if k != "tester_id"}}


def _placa(cfg, a):
    p = getattr(a, "placa", None) or cfg.get("placa")
    if p in (None, "", "auto"):
        p = sistema.tipo_placa(sistema.placa_principal()["nome"]) or "nvidia"
    return p


def a_versoes(cfg, a):
    d = {"instaladas": instalar.instaladas()}
    if a.disponiveis:
        d["disponiveis"] = [{k: r[k] for k in ("placa", "versao", "canal", "publicada", "tag")}
                            for p in ("nvidia", "amd") for r in instalar.disponiveis(cfg["donnie_repo"], p)][:30]
    return d


def a_instalar(cfg, a):
    if a.local:
        return instalar.instalar_local(cfg, _placa(cfg, a), a.local, a.rotulo)
    return instalar.instalar(cfg, _placa(cfg, a), a.canal or cfg["canal"], a.versao, a.forcar, mostrar=not a.json)


def t_instalar(d):
    if d["ja_tinha"]:
        return ui.info(f"a {d['versao']} já estava instalada; agora é a versão em uso")
    if d.get("canal") == "local":
        t = ui.ok(f"Donnie {ui.negrito(d['versao'])} {ui.selo('local')} instalado (sobre a {d.get('base') or '-'})")
        t += "\n" + ui.kv([("pasta", d["pasta"]), ("sha256", d["sha256"][:16] + "…")])
        t += "\n" + ui.fraco("  as partidas dele ficam marcadas como local e não vão para o painel")
    else:
        t = ui.ok(f"Donnie {ui.negrito(d['versao'])} {ui.selo(d.get('canal') or '-')} instalado") + ui.fraco("  SHA-256 conferido")
        t += "\n" + ui.kv([("pasta", d["pasta"])])
    if d.get("removidas"):
        t += "\n" + ui.fraco(f"  removidas as velhas: {', '.join(d['removidas'])}")
    return t + "\n\n" + ui.rodape("ldr jogar", "ldr usar <versão> (voltar)")


def a_atualizar(cfg, a):
    if a.ldr:
        return instalar.atualizar_ldr(cfg)
    placa = _placa(cfg, a)
    antes, _ = instalar.atual(placa)
    r = instalar.instalar(cfg, placa, cfg["canal"], mostrar=not a.json)
    r["antes"] = antes
    r["texto"] = (ui.info(f"já na mais nova ({r['versao']})") if r["versao"] == antes else
                  ui.ok(f"{antes or 'nada'} {ui.sim('flecha')} {ui.negrito(r['versao'])}")) + \
                 (ui.fraco(f"   voltar: ldr usar {antes}") if antes and antes != r["versao"] else "")
    ch = perfil.chaves_ativas(cfg)
    if ch:
        r["texto"] += "\n" + ui.ok(f"o perfil {cfg.get('perfil')} ({len(ch)} ajustes) continua valendo")
    repo = _repo_opcional(cfg, a)
    pend = patch.pendentes(repo) if repo else [dict(p, alvo=None) for p in patch.listar()]
    r["patches"] = pend
    for p in pend:
        r["texto"] += "\n" + ui.aviso(f"patch {p['nome']} é da {p['base']}: ldr patch checar {p['nome']}"
                                      + (f" --alvo {p['alvo']}" if p.get("alvo") else ""))
    return r


def a_usar(cfg, a):
    return instalar.usar(_placa(cfg, a), a.versao)


def a_remover(cfg, a):
    return instalar.remover(_placa(cfg, a), a.versao)


def a_jogar(cfg, a):
    exp = a.exp
    if a.auto and not exp:
        placa = _placa(cfg, a)
        versao, _ = instalar.atual(placa)
        pl = sistema.placa_principal()
        maquina = {"familia": pc.entender_placa(pl["nome"])["familia"], "vram_gb": pl.get("vram_gb")}
        lista = experimentos.ativos(experimentos.carregar(cfg, _repo_opcional(cfg, a) if a.repo else None), versao,
                                    "donnie" if placa == "nvidia" else "donnieamd", maquina)
        if lista:
            hist = jogar.historico()
            exp = min(lista, key=lambda e: sum(1 for h in hist if h.get("exp") == e["id"]))["id"]
    mostrar = a.mostrar_lado or cfg.get("papel") == "dev" and a.lado is not None
    return jogar.jogar(cfg, getattr(a, "placa", None), a.versao, exp, a.lado, a.set, a.nota, a.simular, mostrar,
                       _repo_opcional(cfg, a) if a.repo else None, a.sem_perfil, a.uma)


def a_repetir(cfg, a):
    """A última partida de novo: a mesma versão, o mesmo experimento e lado, as mesmas chaves do --set."""
    hs = [h for h in jogar.historico() if h.get("pedido")]
    if not hs:
        raise LdrErro("nenhuma partida para repetir ainda", dica="ldr jogar")
    q = hs[-1]["pedido"]
    return jogar.jogar(cfg, q["placa"], q["versao"], q["exp"], q["lado"], q["extras"], None, a.simular, False,
                       None, False, a.uma)


def a_enviar(cfg, a):
    return jogar.reenviar(cfg)


def a_sessoes(cfg, a):
    return jogar.resumo_local(a.exp)


def t_sessoes(d):
    t = titulo("partidas medidas neste PC") + "\n" + ui.kv([("partidas", d["partidas"]), ("caiu", d["caiu"]),
                                                            ("por mandar", d["nao_enviadas"] or None)])
    if d["ultimas"]:
        fps = [s.get("fps_avg") for s in d["ultimas"]]
        if any(fps):
            t += "\n" + ui.kv([("FPS", ui.sparkline(fps) + ui.fraco(f"  {min(f for f in fps if f):g} a {max(f for f in fps if f):g}"))])
        res = lambda r: ui.pinta({"ok": "funcionou", "caiu": "caiu", "nao_abriu": "não abriu"}.get(r, r), ui.NIVEL_COR.get(r, "branco"))
        t += "\n\n" + tabela([{**s, "quando": s["quando"][:16].replace("T", " "), "exp": s.get("exp") or "",
                                "resultado": res(s.get("resultado")), "minutos": round(s.get("minutos") or 0),
                                "enviado": s.get("enviado") if s.get("exp") else None,
                                "versao": s.get("versao", "") + (" " + ui.selo("local") if s.get("canal") == "local" else "")}
                               for s in d["ultimas"]],
                              ["quando", "versao", "exp", "resultado", "minutos", "fps_avg", "nota", "enviado"],
                              ["quando", "versão", "experimento", "resultado", "min", "FPS", "nota", "mandada"])
    else:
        t += "\n  " + ui.info("nenhuma ainda: ldr jogar")
    return t


def a_log(cfg, a):
    arq = Path(a.arquivo) if a.arquivo else logs.mais_novo(sistema.donnie_home() / "logs")
    if not arq or not Path(arq).is_file():
        raise LdrErro("nenhum log achado", dica="passe o arquivo: ldr log <arquivo.log>")
    d = {"arquivo": str(arq), **logs.analisar(logs.ler(arq))}
    if d.get("endereco") or a.enderecos:
        repo = _repo_opcional(cfg, a)
        try:
            md = (Path(repo) / "docs/crash-addresses.md").read_text(encoding="utf-8") if repo else net.bruto(cfg["donnie_repo"], "docs/crash-addresses.md")
            conhecidos = logs.enderecos_conhecidos(md)
            d["conhecido"] = conhecidos.get(d.get("endereco") or "")
            if a.enderecos:
                d["enderecos"] = {k: v["titulo"] for k, v in conhecidos.items()}
        except LdrErro as e:
            d["conhecido_erro"] = str(e)
    return d


def t_log(d):
    out = [titulo("log da partida", ), ui.fraco(f"  {d['arquivo']}"), "",
           f"  {ui.selo({'ok': 'funcionou', 'caiu': 'caiu', 'nao_abriu': 'nao_abriu'}.get(d['resultado'], d['resultado']))}  "
           f"{fmt(d['minutos'])} min · FPS {ui.negrito(fmt(d['fps_avg']))} (mínimo {fmt(d['fps_low'])}, {d['amostras']} leituras jogando)"]
    if d.get("queda"):
        out.append("\n" + ui.caixa(d["queda"][:600], titulo="a queda", cor="vermelho"))
    if d.get("endereco"):
        out.append(f"endereço no jogo: {d['endereco']}")
    if d.get("conhecido"):
        out.append(cor(f"conhecido: {d['conhecido']['titulo']}", "amarelo") + "\n" + d["conhecido"].get("texto", "")[:1200])
    elif d.get("endereco"):
        out.append("endereço ainda não está em docs/crash-addresses.md")
    if d.get("chaves"):
        out.append("opções no log: " + ", ".join(f"{k}={v}" for k, v in list(d["chaves"].items())[:20]))
    if d.get("enderecos"):
        out.append(tabela([{"endereço": k, "o que é": v} for k, v in d["enderecos"].items()], ["endereço", "o que é"]))
    return "\n".join(out)


# experimentos

def a_exp_listar(cfg, a):
    return {"experimentos": [{k: v for k, v in e.items() if not k.startswith("_")} for e in experimentos.carregar(cfg, _repo_opcional(cfg, a) if a.repo else None)]}


def a_exp_mostrar(cfg, a):
    e = experimentos.achar(experimentos.carregar(cfg, _repo_opcional(cfg, a) if a.repo else None), a.id)
    if cfg.get("papel") != "dev" and not a.repo:
        e = {k: v for k, v in e.items() if k not in ("a", "b")}  # tester não vê as chaves: o teste é às cegas
    return e


def a_exp_novo(cfg, a):
    repo = donnie_src.achar_repo(cfg, a.repo)
    chaves_b = dict(x.split("=", 1) for x in a.chave)
    codigo = donnie_src.chaves(repo)
    faltam = [k for k in chaves_b if k not in codigo]
    if faltam and not a.forcar:
        raise LdrErro(f"chave(s) que o código não lê: {', '.join(faltam)}", dica="crie a chave no código antes (ou --forcar)")
    f = experimentos.novo(repo, a.id, chaves_b, a.titulo, a.descricao, a.objetivo, a.origem, versao_minima=a.versao_minima, port=a.port)
    return {"arquivo": f, "proximo": "revise o arquivo, mude estado para \"teste\" quando a versão com a chave sair no canal teste"}


def a_exp_validar(cfg, a):
    repo = donnie_src.achar_repo(cfg, a.repo)
    codigo = set(donnie_src.chaves(repo))
    probs = []
    lista = experimentos.carregar_local(repo)
    ids = {}
    for e in lista:
        nome = Path(e["_arquivo"]).name
        probs += experimentos.validar(e, nome, codigo)
        if e.get("id") in ids:
            probs.append(f"{nome}: id repetido ({ids[e['id']]})")
        ids[e.get("id")] = nome
        if Path(e["_arquivo"]).stem != e.get("id"):
            probs.append(f"{nome}: o nome do arquivo deve ser o id ({e.get('id')}.toml)")
    return {"experimentos": len(lista), "problemas": probs, "resultado": "passou" if not probs else "falhou"}


def a_exp_resultado(cfg, a):
    repo = _repo_opcional(cfg, a) if a.repo else None
    e = experimentos.achar(experimentos.carregar(cfg, repo), a.id)
    if a.local:
        linhas = [{"tester": "este-pc", "lado": s.get("lado"), "resultado": s["resultado"], "minutos": s.get("minutos"),
                   "fps_avg": s.get("fps_avg"), "nota": s.get("nota")} for s in jogar.historico() if s.get("exp") == a.id]
    else:
        linhas = painel.testes(cfg, a.id, a.dias).get("linhas", [])
        linhas = [{"tester": r.get("tester"), "lado": r.get("lado"), "resultado": r.get("result"), "minutos": r.get("minutes"),
                   "fps_avg": r.get("fps_avg"), "nota": r.get("nota"), "versao": r.get("versao")} for r in linhas]
    return experimentos.resultado(e, linhas)


# painel

def a_painel_versoes(cfg, a):
    return painel.versoes(cfg, a.port, a.dias)


def a_painel_comparar(cfg, a):
    return painel.comparar(cfg, a.port, a.a, a.b, a.dias)


def a_painel_erros(cfg, a):
    return painel.erros(cfg, a.port, a.dias, a.limite)


def t_painel_erros(d):
    out = [titulo(f"{d['port']}: erros dos últimos {d['dias']} dias ({d['total']})")]
    for e in d["erros"]:
        vers = ", ".join(f"{k} {v}" for k, v in sorted((e.get("versions") or {}).items(), key=lambda kv: -kv[1])[:3])
        out.append(f"  {e.get('count', 0):>5}x {e.get('pcs', 0):>4} PCs  [{e.get('known') or '?'}] {(e.get('message') or '')[:150]}")
        if vers:
            out.append(cor(f"         versões: {vers}", "cinza"))
    return "\n".join(out)


def a_painel_placas(cfg, a):
    return painel.placas(cfg, a.port, a.dias, a.minimo)


def t_painel_placas(d):
    linhas = [{**p, "caiu": f"{p['caiu'] * 100:.1f}%" if p["caiu"] is not None else "-"} for p in d["placas"]]
    return titulo(f"{d['port']}: placas ({d['dias']} dias)") + "\n" + tabela(
        linhas, ["placa", "pcs", "partidas", "caiu", "nao_abriram", "fps", "fps_low", "vram", "vram_jogo"],
        ["placa", "PCs", "partidas", "caiu", "PCs sem abrir", "FPS", "FPS mín.", "VRAM", "VRAM jogo"])


def a_painel_testes(cfg, a):
    return painel.lista_testes(cfg, a.dias)


def a_avaliar(cfg, a):
    return painel.avaliar(cfg, a.port, a.versao, a.contra, a.dias, _repo_opcional(cfg, a))


# código

def a_chaves_listar(cfg, a):
    repo = donnie_src.achar_repo(cfg, a.repo)
    cs = donnie_src.chaves(repo, a.ref)
    linhas = [{"chave": n, **{k: c[k] for k in ("padrao", "play", "menu", "usos")}, "arquivo": c["arquivos"][0] if c["arquivos"] else ""}
              for n, c in sorted(cs.items()) if not a.filtro or a.filtro.upper() in n]
    if a.padrao:
        linhas = [l for l in linhas if l["padrao"] == a.padrao]
    return {"ref": a.ref, "total": len(cs), "chaves": linhas}


def t_chaves_listar(d):
    return tabela(d["chaves"], ["chave", "padrao", "play", "menu", "usos", "arquivo"],
                  ["chave", "padrão", "play", "F1", "usos", "arquivo"]) + f"\n{len(d['chaves'])} de {d['total']} chaves em {d['ref']}"


def a_chaves_mostrar(cfg, a):
    repo = donnie_src.achar_repo(cfg, a.repo)
    cs = donnie_src.chaves(repo, a.ref)
    if a.nome not in cs:
        raise LdrErro(f"{a.nome} não aparece no código em {a.ref}")
    usos = donnie_src.git(repo, "grep", "-n", "-I", "-B2", "-A1", a.nome, a.ref, "--", "crates", "apps", ok=(0, 1))
    return {"chave": a.nome, **cs[a.nome], "trechos": usos.replace(f"{a.ref}:", "")[:6000]}


def a_chaves_diff(cfg, a):
    repo = donnie_src.achar_repo(cfg, a.repo)
    d = donnie_src.diff_chaves(repo, a.base, a.topo)
    d["novas"] = {n: {"padrao": c["padrao"], "play": c["play"], "arquivos": c["arquivos"]} for n, c in d["novas"].items()}
    return d


def t_chaves_diff(d):
    out = [titulo(f"chaves: {d['base']} → {d['topo']}")]
    out += [f"  + {n} ({c['padrao'] or '?'}" + (f", play={c['play']}" if c["play"] else "") + f") {c['arquivos'][0] if c['arquivos'] else ''}" for n, c in sorted(d["novas"].items())]
    out += [f"  - {n}" for n in d["sairam"]]
    out += [f"  ~ {n}: padrão {de} → {para}" for n, (de, para) in sorted(d["padrao_mudou"].items())]
    out += [f"  ~ {n}: donnie play {de} → {para}" for n, (de, para) in sorted(d["play_mudou"].items())]
    return "\n".join(out) if len(out) > 1 else out[0] + "\n  nada mudou"


def a_release_checar(cfg, a):
    repo = donnie_src.achar_repo(cfg, a.repo)
    return release.checar(repo, a.base, a.topo, a.versao, a.permitir, a.motivo, a.politica, not a.offline, cfg["donnie_repo"])


def a_release_preparar(cfg, a):
    """O comando para a versão de teste (ou estável) sair pelo workflow. Não roda nada."""
    workflow = "donnie-versao.yml" if a.placa != "amd" else "donnie-amd-versao.yml"
    canal = a.canal
    cmd = (f"gh workflow run {workflow} -R {cfg['donnie_repo']} --ref {a.ref} -f versao={a.versao}"
           f" -f canal={canal} -f publicar=true")
    return {"versao": a.versao, "canal": canal, "comando": cmd,
            "antes": [f"ldr release checar --versao {a.versao}" + ("" if canal == "teste" else " (precisa passar)"),
                      "o Rafa decide publicar: este comando só é rodado por ele, na hora"],
            "tag": ("donnieteste-v" if canal == "teste" else "donnie-v") + a.versao if a.placa != "amd" else ("donnieamdteste-v" if canal == "teste" else "donnieamd-v") + a.versao}


# comunidade

def a_forks_listar(cfg, a):
    return {"forks": forks.listar()}


def a_forks_status(cfg, a):
    lista = forks.listar()
    if a.filtro:
        lista = [f for f in lista if a.filtro.lower() in (f["nome"] + f["repo"]).lower()]
    return forks.status(lista)


def a_forks_novidades(cfg, a):
    lista = forks.listar()
    if a.filtro:
        lista = [f for f in lista if a.filtro.lower() in (f["nome"] + f["repo"]).lower()]
    d = forks.novidades(lista, duracao(a.desde))
    if a.tema:
        d["commits"] = [c for c in d["commits"] if a.tema in c["temas"]]
    return d


def a_windows(cfg, a):
    return windows.desfazer() if a.desfazer else windows.integrar(menu=not a.sem_menu, simular=a.simular)


def a_forks_gtahub(cfg, a):
    return forks.gtahub_lista(a.filtro, a.tipo)


def a_forks_portar(cfg, a):
    return forks.portar(a.repo_fork, a.sha)


def t_forks_portar(d):
    out = [titulo(f"{d['repo']}@{d['sha'][:12]}: {d['titulo']}"), f"autor: {d['autor']}, {d['data'][:10]}"]
    out += [f"  {f['arquivo']} (+{f['mais']} -{f['menos']})" for f in d["arquivos"][:30]]
    if d["chaves"]:
        out.append("chaves citadas: " + ", ".join(d["chaves"]))
    out += ["", "mensagem do commit no Donnie (modelo):", d["modelo_commit"], "", "passos:"] + [f"  {i + 1}. {p}" for i, p in enumerate(d["passos"])]
    return "\n".join(out)


def a_backup(cfg, a):
    pais = Path(__file__).resolve().parents
    perto = pais[2] if len(pais) > 2 else None  # rodando do código, dentro do Launcher-do-rafa
    repo_l = cfg.get("repo_launcher") or (str(perto) if perto and (perto / backup.WORKFLOW).is_file() else None)
    return backup.verificar(cfg, repo_l)


def a_contexto(cfg, a):
    return contexto.montar(cfg, _repo_opcional(cfg, a), a.dias)


# cada PC é um PC

def a_pc(cfg, a):
    return pc.perfil()


def a_pastas(cfg, a):
    d = pastas.listar(cfg, _repo_opcional(cfg, a))
    d["bloco"] = pastas.bloco(d)
    if a.copiar:
        d["copiado"] = pastas.copiar(d["bloco"])
    if getattr(a, "so_bloco", False):
        d["_texto"] = True
    return d


def t_pastas(d):
    return d["bloco"] if d.get("_texto") else pastas.texto(d)


def a_compat(cfg, a):
    return compat.consultar(cfg, a.gpu, a.port)


def _perfil_d(cfg, nome=None):
    p = perfil.carregar(nome) if nome else perfil.ativo(cfg)
    return {**p, "conflitos": perfil.conflitos_f1(p["chaves"]),
            "outros": [x for x in perfil.lista() if x["nome"] != p["nome"]]}


def a_perfil_mostrar(cfg, a):
    return _perfil_d(cfg, getattr(a, "nome", None))


def a_perfil_set(cfg, a):
    perfil.definir(cfg, a.pares, a.motivo, a.perfil)
    return _perfil_d(cfg, a.perfil)


def a_perfil_tirar(cfg, a):
    perfil.tirar(cfg, a.chaves, a.perfil)
    return _perfil_d(cfg, a.perfil)


def a_perfil_opcoes(cfg, a):
    d = perfil.opcoes(cfg, _repo_opcional(cfg, a))
    if a.filtro:
        f = a.filtro.lower()
        d["opcoes"] = [o for o in d["opcoes"] if f in (o["var"] + o["rotulo"] + o["aba_nome"]).lower()]
    return d


def a_perfil_sugerir(cfg, a):
    gpu = a.gpu or sistema.placa_principal()["nome"]
    if not gpu:
        raise LdrErro("não sei a sua placa", dica="ldr perfil sugerir --gpu \"NVIDIA GeForce RTX 3060\"")
    d = perfil.sugerir(cfg, gpu, a.port)
    if a.aplicar and d["chaves"]:
        motivo = f"painel: {d['config'].get('label')} rendeu {d['config'].get('fps')} FPS em {d['config'].get('pcs')} PCs com {gpu}"
        perfil.definir(cfg, [f"{k}={v}" for k, v in d["chaves"].items()], motivo)
        d["aplicado"] = True
    return d


def t_perfil_sugerir(d):
    if not d["chaves"]:
        return ui.info(f"o painel ainda não tem uma configuração que se destaque para {d['gpu']}")
    c = d["config"]
    out = [ui.secao(f"sugestão para {d['gpu']}", sub=f"{d['pcs'] or 0} PCs no painel"),
           ui.kv([("config", ui.negrito(c.get("label"))), ("FPS", c.get("fps")), ("FPS 1%", c.get("fps_low")),
                  ("PCs", c.get("pcs")), ("versão que menos falhou", d.get("melhor_versao"))]),
           "", *[f"    {ui.pinta(k, 'rosa')}={ui.negrito(v)}" for k, v in d["chaves"].items()], ""]
    out.append(ui.ok("posto no perfil deste PC") if d.get("aplicado") else ui.dica("ldr perfil sugerir --aplicar  (põe no perfil)"))
    if (c.get("pcs") or 0) < 5:
        out.append(ui.aviso("poucos PCs: trate como palpite e meça com ldr jogar"))
    return "\n".join(out)


def a_perfil_listar(cfg, a):
    return {"perfis": perfil.lista(), "ativo": cfg.get("perfil")}


def t_perfil_listar(d):
    if not d["perfis"]:
        return ui.info("nenhum perfil ainda (ldr perfil set DONNIE_X=valor)")
    linhas = [{**p, "nome": (ui.pinta(p["nome"] + " ●", "verde") if p["nome"] == d["ativo"] else p["nome"])} for p in d["perfis"]]
    return ui.secao("perfis") + "\n" + ui.tabela(linhas, ["nome", "chaves", "classe", "atualizado"])


def a_perfil_usar(cfg, a):
    return perfil.usar(cfg, a.nome)


def a_perfil_exportar(cfg, a):
    return perfil.exportar(cfg, a.nome)


def a_perfil_importar(cfg, a):
    return perfil.importar(cfg, a.arquivo, a.nome, a.forcar)


# IA

def a_ia_preparar(cfg, a):
    with ui.girando("montando o briefing da máquina", "briefing pronto", silencioso=a.json):
        return ia.preparar(cfg, a.pasta, a.agente, _repo_opcional(cfg, a), not a.offline)


def a_ia_contexto(cfg, a):
    with ui.girando("montando o briefing da máquina", "briefing pronto", silencioso=a.json):
        md = ia.briefing(cfg, _repo_opcional(cfg, a), not a.offline)
    d = {"markdown": md}
    if a.copiar:
        d["copiado"] = pastas.copiar(md)
    return d


def t_ia_contexto(d):
    if d.get("copiado") is not None:
        return ui.ok("briefing copiado: cole no chat da sua IA") if d["copiado"] else d["markdown"]
    return d["markdown"]


def a_ia_guia(cfg, a):
    return {"passos": [{"titulo": t, "texto": x} for t, x in ia.GUIA], "cuidados": ia.CUIDADOS}


# patches

def _repo(cfg, a):
    return donnie_src.achar_repo(cfg, getattr(a, "repo", None))


def a_patch_salvar(cfg, a):
    return patch.salvar(_repo(cfg, a), a.nome, a.base, a.descricao)


def a_patch_checar(cfg, a):
    return patch.checar(_repo(cfg, a), a.nome, a.alvo)


def a_patch_aplicar(cfg, a):
    return patch.aplicar(_repo(cfg, a), a.nome, a.alvo, a.destino)


def a_patch_listar(cfg, a):
    repo = _repo_opcional(cfg, a)
    return {"patches": patch.listar(), "pendentes": patch.pendentes(repo) if repo else []}


def a_patch_mostrar(cfg, a):
    return patch.mostrar(a.nome)


def a_ajuda(cfg, a):
    return {"grupos": [{"grupo": g, "comandos": [{"comando": c, "o_que": d} for c, d in cmds]} for g, _, cmds in tela.GRUPOS]}


# ------------------------------------------------------------------ argparse

def _t_simples(chave):
    return lambda d: d.get(chave) if isinstance(d.get(chave), str) else json.dumps(d, ensure_ascii=False, indent=2)


def _t_kv(d):
    return "\n".join(f"{k}: {fmt(v)}" for k, v in d.items())


def construir():
    p = argparse.ArgumentParser(prog="ldr", description="LDR CLI: testar e melhorar o Donnie com segurança (Launcher do Rafa).")
    p.add_argument("--version", action="version", version=f"ldr {VERSION}")
    comum = argparse.ArgumentParser(add_help=False)
    comum.add_argument("--json", action="store_true", help="saída em JSON (agentes e scripts)")
    comum.add_argument("--repo", help="checkout do RParagon/Donnie (dev)")
    sub = p.add_subparsers(dest="cmd", metavar="comando")

    def cmd(nome, ajuda, acao, texto=None, pai=sub, girar=None):
        s = pai.add_parser(nome, help=ajuda, description=ajuda, parents=[comum])
        s.set_defaults(acao=acao, texto=texto, girar=girar)
        return s

    def grupo(nome, ajuda, padrao=None, texto=None):
        g = sub.add_parser(nome, help=ajuda, description=ajuda, parents=[comum])
        g.set_defaults(acao=padrao, texto=texto, girar=None)
        return g.add_subparsers(dest="sub", metavar="ação")

    def placa(s):
        s.add_argument("--placa", choices=["nvidia", "amd"], help="o pacote (padrão: pela placa do PC)")

    # tester
    s = cmd("inicio", "primeira vez: acha o jogo e a placa, escolhe o papel e (opcional) instala", a_inicio, _t_simples("passos"))
    s.add_argument("--jogo", help="pasta do jogo")
    s.add_argument("--papel", choices=["tester", "dev"])
    s.add_argument("--canal", choices=["estavel", "teste"])
    s.add_argument("--instalar", action="store_true", help="já instala a versão do canal")
    s.set_defaults(texto=lambda d: "\n".join(d["passos"]) + "\n" + _t_kv(d["config"]))
    cmd("doutor", "confere o PC, o jogo, a instalação e a conexão", a_doutor, t_doutor)
    s = cmd("config", "mostra ou muda a configuração (ldr config jogo \"D:\\Jogos\\GTA VI\")", a_config, _t_kv)
    s.add_argument("chave", nargs="?")
    s.add_argument("valor", nargs="?")
    s = cmd("versoes", "versões do Donnie instaladas pelo LDR (e as disponíveis)", a_versoes, instalar.texto_instaladas)
    s.add_argument("--disponiveis", action="store_true")
    s = cmd("instalar", "instala uma versão do Donnie lado a lado (não mexe na do launcher)", a_instalar, t_instalar)
    placa(s)
    s.add_argument("--canal", choices=["estavel", "teste"])
    s.add_argument("--versao")
    s.add_argument("--forcar", action="store_true", help="baixa de novo mesmo se já tiver")
    s.add_argument("--local", metavar="PASTA_OU_EXE", help="dev: instala um Donnie que você compilou (canal local)")
    s.add_argument("--rotulo", help="o nome do build local (ex.: meu-fix); vira <versão>+local.<rotulo>")
    s = cmd("atualizar", "instala a mais nova do seu canal (com --ldr: atualiza o próprio LDR)", a_atualizar, _t_simples("texto"))
    placa(s)
    s.add_argument("--ldr", action="store_true")
    s = cmd("usar", "troca a versão em uso (voltar para a anterior é instantâneo)", a_usar,
            lambda d: f"em uso: {d['versao']}" + (f" (antes {d['antes']})" if d.get("antes") else ""))
    placa(s)
    s.add_argument("versao")
    s = cmd("remover", "apaga uma versão instalada pelo LDR", a_remover, _t_kv)
    placa(s)
    s.add_argument("versao")
    s = cmd("jogar", "abre o jogo pelo Donnie do LDR, mede a partida e manda o resultado do teste", a_jogar, jogar.texto)
    placa(s)
    s.add_argument("--exp", help="o experimento A/B (às cegas)")
    s.add_argument("--auto", action="store_true", help="escolhe um experimento em teste para esta versão")
    s.add_argument("--lado", choices=["a", "b"], help="força um lado (dev)")
    s.add_argument("--mostrar-lado", action="store_true", help="mostra o lado (estraga o às cegas)")
    s.add_argument("--versao", help="uma versão instalada que não a em uso")
    s.add_argument("--set", action="append", default=[], metavar="CHAVE=VALOR", help="chave extra (dev)")
    s.add_argument("--nota", type=int, choices=range(1, 6), help="a nota da partida, sem perguntar")
    s.add_argument("--simular", action="store_true", help="mostra o comando sem abrir o jogo")
    s.add_argument("--sem-perfil", action="store_true", help="joga sem o perfil deste PC (o Donnie como vem)")
    s.add_argument("--uma", action="store_true", help="uma partida só (sem a rodada: não pergunta se reabre)")
    s = cmd("repetir", "a última partida de novo: mesma versão, experimento, lado e chaves", a_repetir, jogar.texto)
    s.add_argument("--simular", action="store_true", help="mostra o comando sem abrir o jogo")
    s.add_argument("--uma", action="store_true", help="uma partida só")
    cmd("enviar", "manda as partidas de teste guardadas que ainda não foram", a_enviar, _t_kv)
    s = cmd("sessoes", "as partidas guardadas neste PC", a_sessoes, t_sessoes)
    s.add_argument("--exp")
    s = cmd("log", "lê o log de uma partida: queda, endereço conhecido, FPS", a_log, t_log)
    s.add_argument("arquivo", nargs="?")
    s.add_argument("--enderecos", action="store_true", help="lista os endereços conhecidos")

    # experimentos
    e = sub.add_parser("experimento", help="experimentos A/B (listar, mostrar, novo, validar, resultado)").add_subparsers(dest="sub", metavar="ação")
    cmd("listar", "os experimentos", a_exp_listar, lambda d: experimentos.texto_lista(d["experimentos"]), e)
    s = cmd("mostrar", "um experimento", a_exp_mostrar, None, e)
    s.add_argument("id")
    s = cmd("novo", "cria .ldr/experimentos/<id>.toml no checkout do Donnie (dev)", a_exp_novo, _t_kv, e)
    s.add_argument("id")
    s.add_argument("--chave", action="append", required=True, metavar="DONNIE_X=1", help="o lado b (a mudança)")
    s.add_argument("--titulo", default="")
    s.add_argument("--descricao", default="")
    s.add_argument("--objetivo", choices=["quedas", "fps", "memoria", "imagem"], default="")
    s.add_argument("--origem", default="", help="de onde veio (ex.: \"Darner PR #302\")")
    s.add_argument("--versao-minima", default="")
    s.add_argument("--port", choices=["donnie", "donnieamd"], default="donnie")
    s.add_argument("--forcar", action="store_true")
    cmd("validar", "confere os arquivos de experimento contra o código (CI)", a_exp_validar,
        lambda d: "\n".join([f"{d['experimentos']} experimentos: {d['resultado']}"] + [f"  ✘ {x}" for x in d["problemas"]]), e)
    s = cmd("resultado", "o veredito do experimento (PCs que jogaram os dois lados)", a_exp_resultado, experimentos.texto_resultado, e)
    s.add_argument("id")
    s.add_argument("--dias", type=int, default=60)
    s.add_argument("--local", action="store_true", help="só as partidas deste PC")

    # painel
    pn = sub.add_parser("painel", help="o painel do launcher (versões, comparar, erros, placas, testes)").add_subparsers(dest="sub", metavar="ação")

    def port_dias(s, dias=14):
        s.add_argument("--port", default="donnie", choices=["donnie", "donnieamd", "darner", "vamd", "nvidia", "sixmoon"])
        s.add_argument("--dias", type=int, default=dias)

    port_dias(cmd("versoes", "as versões com partidas, quedas, 10 min+ e FPS", a_painel_versoes, painel.texto_versoes, pn))
    s = cmd("comparar", "duas versões nos mesmos PCs (os números do servidor)", a_painel_comparar, None, pn)
    s.add_argument("a")
    s.add_argument("b")
    port_dias(s, 30)
    s = cmd("erros", "os erros que mais aparecem", a_painel_erros, t_painel_erros, pn)
    port_dias(s, 7)
    s.add_argument("--limite", type=int, default=20)
    s = cmd("placas", "como cada placa roda", a_painel_placas, t_painel_placas, pn)
    port_dias(s, 30)
    s.add_argument("--minimo", type=int, default=5, help="PCs mínimos por placa")
    s = cmd("testes", "os experimentos com partidas de testers", a_painel_testes, None, pn)
    s.add_argument("--dias", type=int, default=60)
    s = cmd("avaliar", "veredito de uma versão contra a anterior, nos mesmos PCs", a_avaliar, painel.texto_avaliar)
    s.add_argument("versao")
    s.add_argument("--contra", help="a versão de comparação (padrão: a anterior com dados)")
    port_dias(s, 30)

    # código
    ch = sub.add_parser("chaves", help="as chaves DONNIE_* do código (listar, mostrar, diff)").add_subparsers(dest="sub", metavar="ação")
    s = cmd("listar", "todas as chaves com o padrão de cada uma", a_chaves_listar, t_chaves_listar, ch)
    s.add_argument("--filtro")
    s.add_argument("--padrao", choices=["ligada", "desligada", "valor"])
    s.add_argument("--ref", default="HEAD")
    s = cmd("mostrar", "onde e como uma chave é lida", a_chaves_mostrar, lambda d: titulo(d["chave"]) + f" padrão {d['padrao']}, play {d['play']}, F1 {fmt(d['menu'])}\n" + d["trechos"], ch)
    s.add_argument("nome")
    s.add_argument("--ref", default="HEAD")
    s = cmd("diff", "chaves novas, que saíram e padrões trocados entre duas referências", a_chaves_diff, t_chaves_diff, ch)
    s.add_argument("base")
    s.add_argument("topo", nargs="?", default="HEAD")
    rl = sub.add_parser("release", help="as travas antes de publicar (checar) e o comando da versão (preparar)").add_subparsers(dest="sub", metavar="ação")
    s = cmd("checar", "uma mudança por versão, medição separada, NOVIDADES, dados da anterior", a_release_checar, release.texto, rl)
    s.add_argument("--base", help="padrão: a última tag donnie-v*")
    s.add_argument("--topo", default="HEAD")
    s.add_argument("--versao")
    s.add_argument("--permitir", type=int, help="aceita até N mudanças (precisa de --motivo)")
    s.add_argument("--motivo")
    s.add_argument("--politica", action="store_true", help="roda cargo xtask policy")
    s.add_argument("--offline", action="store_true")
    s = cmd("preparar", "o comando do workflow para publicar (não roda nada)", a_release_preparar,
            lambda d: "\n".join(["antes:"] + [f"  - {x}" for x in d["antes"]] + ["", d["comando"], f"(sai a tag {d['tag']})"]), rl)
    s.add_argument("--versao", required=True)
    s.add_argument("--canal", choices=["teste", "estavel"], default="teste")
    s.add_argument("--placa", choices=["nvidia", "amd"], default="nvidia")
    s.add_argument("--ref", default="main")

    # comunidade
    fk = sub.add_parser("forks", help="a comunidade: forks do VIctory (listar, status, novidades, portar)").add_subparsers(dest="sub", metavar="ação")
    cmd("listar", "os forks da lista da comunidade", a_forks_listar,
        lambda d: tabela(d["forks"], ["nome", "repo", "host", "grupo"]), fk)
    s = cmd("status", "quem está no ar, versões novas, quem saiu", a_forks_status, forks.texto_status, fk)
    s.add_argument("--filtro")
    s = cmd("novidades", "commits recentes, os de mais interesse para o Donnie primeiro", a_forks_novidades, forks.texto_novidades, fk)
    s.add_argument("--desde", default="7d")
    s.add_argument("--filtro")
    s.add_argument("--tema", choices=list(forks.INTERESSE))
    s = cmd("portar", "um commit de um fork, pronto para trazer (com crédito; sem o GitHub, pela cópia do gtahub)",
            a_forks_portar, t_forks_portar, fk)
    s.add_argument("repo_fork", metavar="dono/repo", help="do GitHub, ou gtahub:<dono>/<repo>")
    s.add_argument("sha")
    s = cmd("gtahub", "os repositórios do git.gtahub.st (onde está o que saiu do GitHub), com os novos", a_forks_gtahub,
            forks.texto_gtahub, fk, girar="lendo o gtahub")
    s.add_argument("--filtro")
    s.add_argument("--tipo", choices=["saiu do GitHub", "cópia", "fork do Darner", "fork", "próprio"])
    bk = sub.add_parser("backup", help="backup completo do código dos ports").add_subparsers(dest="sub", metavar="ação")
    cmd("verificar", "confere a release codigo-<port> de cada port", a_backup, backup.texto, bk)
    s = cmd("contexto", "a página que um agente lê antes de mexer no Donnie", a_contexto, _t_simples("markdown"))
    s.add_argument("--dias", type=int, default=14)
    s = cmd("windows", "põe o ldr no PATH e o \"Abrir o LDR aqui\" no botão direito das pastas (só este usuário)",
            a_windows, windows.texto)
    s.add_argument("--desfazer", action="store_true", help="tira do PATH e do botão direito")
    s.add_argument("--sem-menu", action="store_true", help="só o PATH, sem o botão direito")
    s.add_argument("--simular", action="store_true", help="mostra o que faria, sem mexer")
    # cada PC é um PC
    cmd("pc", "o hardware e a classe deste PC: o que a placa tem e o que já se sabe dela", a_pc, pc.texto)
    s = cmd("pastas", "todos os caminhos do Donnie neste PC, para colar na IA (o PASTAS do launcher, completo)", a_pastas, t_pastas)
    s.add_argument("--copiar", action="store_true", help="põe o bloco na área de transferência")
    s.add_argument("--texto", dest="so_bloco", action="store_true", help="só o bloco simples (para colar)")
    s = cmd("compat", "como cada port e cada versão do Donnie rodam em PCs com a sua placa", a_compat, compat.texto,
            girar="lendo o painel")
    s.add_argument("--gpu", help="outra placa (padrão: a deste PC)")
    s.add_argument("--port", default="donnie", choices=["donnie", "donnieamd"])
    pf = grupo("perfil", "os ajustes DONNIE_* deste PC: vão em toda partida e nenhuma atualização apaga",
               a_perfil_mostrar, perfil.texto)
    s = cmd("mostrar", "o perfil em uso (ou outro)", a_perfil_mostrar, perfil.texto, pf)
    s.add_argument("nome", nargs="?")
    s = cmd("set", "põe chaves no perfil: ldr perfil set DONNIE_MENU_DLSS=performance --motivo \"...\"", a_perfil_set, perfil.texto, pf)
    s.add_argument("pares", nargs="+", metavar="CHAVE=VALOR")
    s.add_argument("--motivo", help="por quê (fica guardado; a IA e você lembram depois)")
    s.add_argument("--perfil", help="outro perfil que não o em uso")
    s = cmd("tirar", "tira chaves do perfil (volta ao padrão do Donnie)", a_perfil_tirar, perfil.texto, pf)
    s.add_argument("chaves", nargs="+")
    s.add_argument("--perfil")
    s = cmd("opcoes", "as opções do menu F1 com os valores (lidas do código)", a_perfil_opcoes, perfil.texto_opcoes, pf,
            girar="lendo o menu do Donnie")
    s.add_argument("--filtro")
    s = cmd("sugerir", "a configuração que mais rendeu em PCs com a sua placa (painel)", a_perfil_sugerir, t_perfil_sugerir, pf,
            girar="perguntando ao painel")
    s.add_argument("--gpu")
    s.add_argument("--port", default="donnie", choices=["donnie", "donnieamd"])
    s.add_argument("--aplicar", action="store_true", help="põe no perfil deste PC")
    cmd("listar", "os perfis guardados", a_perfil_listar, t_perfil_listar, pf)
    s = cmd("usar", "troca o perfil em uso", a_perfil_usar, lambda d: ui.ok(f"perfil em uso: {d['perfil']}"), pf)
    s.add_argument("nome")
    s = cmd("exportar", "o perfil em JSON, para outro tester com PC parecido", a_perfil_exportar,
            lambda d: json.dumps(d, ensure_ascii=False, indent=2), pf)
    s.add_argument("nome", nargs="?")
    s = cmd("importar", "traz um perfil exportado (avisa se a classe do PC for outra)", a_perfil_importar,
            lambda d: ui.ok(f"perfil {d['perfil']} importado ({len(d['chaves'])} chaves)") + (("\n" + ui.aviso(d["aviso"])) if d.get("aviso") else "")
            + "\n" + ui.dica(d["usar"]), pf)
    s.add_argument("arquivo")
    s.add_argument("--nome")
    s.add_argument("--forcar", action="store_true")

    # IA
    ig = grupo("ia", "a IA adaptando o Donnie à sua máquina, sem perder nada (preparar, contexto, guia)", a_ia_guia, ia.texto_guia)
    s = cmd("preparar", "escreve AGENTS.md, CLAUDE.md, opencode.json e .mcp.json numa pasta de trabalho", a_ia_preparar, ia.texto_preparar, ig)
    s.add_argument("--pasta", help="padrão: o checkout do Donnie (dev) ou <pasta do LDR>/ia")
    s.add_argument("--agente", choices=["todos", "opencode", "claude"], default="todos")
    s.add_argument("--offline", action="store_true", help="sem consultar o painel")
    s = cmd("contexto", "o briefing da máquina em markdown (para colar num chat)", a_ia_contexto, t_ia_contexto, ig)
    s.add_argument("--copiar", action="store_true")
    s.add_argument("--offline", action="store_true")
    cmd("guia", "o passo a passo (e os cuidados)", a_ia_guia, ia.texto_guia, ig)

    # patches
    pt = grupo("patch", "dev: guarda as suas mudanças no código e reaplica na versão nova", a_patch_listar, patch.texto_listar)
    s = cmd("salvar", "guarda o que mudou no checkout desde a tag base (inclui arquivos novos)", a_patch_salvar, patch.texto_salvar, pt)
    s.add_argument("nome")
    s.add_argument("--base", help="padrão: a tag donnie* mais perto do HEAD")
    s.add_argument("--descricao", default="")
    s = cmd("checar", "testa numa cópia temporária se o patch entra na versão nova", a_patch_checar, patch.texto_checar, pt)
    s.add_argument("nome")
    s.add_argument("--alvo", help="padrão: a tag mais nova do mesmo canal")
    s = cmd("aplicar", "cria um worktree novo (ramo ldr/<nome>-<versão>) com a versão nova + o patch", a_patch_aplicar,
            patch.texto_aplicar, pt)
    s.add_argument("nome")
    s.add_argument("--alvo")
    s.add_argument("--destino", help="a pasta do worktree (padrão: ao lado do checkout)")
    cmd("listar", "os patches guardados (e os que já têm versão nova)", a_patch_listar, patch.texto_listar, pt)
    s = cmd("mostrar", "o diff guardado", a_patch_mostrar, lambda d: d["diff"], pt)
    s.add_argument("nome")
    cmd("ajuda", "os comandos por grupo", a_ajuda, lambda d: tela.ajuda_texto())

    s = sub.add_parser("mcp", help="servidor MCP (stdio): os comandos como ferramentas para agentes")
    s.set_defaults(acao=None)
    return p


def main(argv=None):
    if sys.platform == "win32":  # o console e os pipes do Windows (cp1252) não escrevem ✔ nem os acentos de tudo
        for f in (sys.stdout, sys.stderr):
            try:
                f.reconfigure(encoding="utf-8", errors="replace")
            except (AttributeError, ValueError):
                pass
        ui.configurar()
    p = construir()
    argv = sys.argv[1:] if argv is None else argv
    if not argv:  # ldr sozinho: a tela inicial (menu num terminal; estado e comandos num pipe)
        try:
            return tela.mostrar(config.carregar(), lambda av: main(av))
        except LdrErro as e:
            print(ui.erro(str(e)), file=sys.stderr)
            return e.codigo
    a = p.parse_args(argv)
    if a.cmd == "mcp":
        from ldr import mcp

        return mcp.servir()
    if not getattr(a, "acao", None):
        p.print_help() if not a.cmd else p.parse_args([a.cmd, "-h"])
        return 0
    try:
        cfg = config.carregar()
        if getattr(a, "girar", None) and not a.json:
            with ui.girando(a.girar):
                dados = a.acao(cfg, a)
        else:
            dados = a.acao(cfg, a)
        emitir(dados, a.texto, a.json)
        r = dados.get("resultado") if isinstance(dados, dict) else None
        v = dados.get("veredito") if isinstance(dados, dict) else None
        return 1 if r == "falhou" or v == "reprovar" else 0
    except LdrErro as e:
        if getattr(a, "json", False):
            print(json.dumps({"erro": str(e), "dica": e.dica}, ensure_ascii=False))
        else:
            print(ui.erro(ui.pinta(str(e), "vermelho", err=True)), file=sys.stderr)
            if e.dica:
                print("  " + ui.dica(e.dica), file=sys.stderr)
        return e.codigo
    except KeyboardInterrupt:
        return 130
