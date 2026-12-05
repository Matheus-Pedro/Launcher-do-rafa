"""ldr jogar: abre o jogo pelo Donnie instalado pelo LDR, com o experimento (às cegas), e mede a partida como o launcher.

NVIDIA: "donnie.exe play <game_scarlett_master.exe> --set CHAVE=VALOR..." (o `play` limpa as outras DONNIE_*; as do
experimento vão por --set), com LAUNCHERDORAFA_DONNIE=1, a variável que o Donnie pede para abrir (o LDR é um launcher
do Rafa). AMD: o donnie.ps1 -NoGui da versão, com as chaves no ambiente.

Antes de abrir, copia os saves (uma versão de teste nunca leva o progresso de ninguém); depois, lê o log da partida,
guarda o resultado em <dados>\\sessoes e, com a permissão do tester, manda para o painel (POST /teste, fora das contas
públicas do launcher).

A RODADA: testar é abrir, configurar no F1, salvar, fechar e abrir de novo. Num terminal, o ldr jogar não acaba quando
o jogo fecha: mostra a partida e pergunta o próximo passo (Enter reabre igual). A rodada inteira fica no MESMO lado do
experimento (reabrir não sorteia de novo), cada partida diz o que mudou no F1, e:
  - partida curta que fechou normal (menos de CURTA_MIN): "configurando", fica fora do teste e não pede nota;
  - F1 com valor salvo para uma chave do experimento: o F1 pode passar por cima do lado sorteado, a partida fica fora;
  - enquanto o jogo roda: o relógio e o FPS do log, M marca um momento (com uma nota), K fecha o jogo travado (conta
    como queda: "travou").
"""

import json
import os
import shutil
import subprocess
import sys
import time
import uuid
from pathlib import Path

from ldr import VERSION, config, experimentos, instalar, logs, painel, pc, perfil, sistema
from ldr.util import LdrErro, cor, iso, pct, titulo

PREFIXOS_PORTS = ["VICTORY_", "JAXE_", "SIXMOON_", "DONNIE_", "DARNER_", "XEN_", "COOLFOX_", "LEONIDA_", "SCARLETT_",
                  "WHIPLASH_", "LEILA_"]
PORTAO = "LAUNCHERDORAFA_DONNIE"
MANTER_BACKUPS = 10
CURTA_MIN = 2.0  # menos que isso e fechou normal: estava configurando, não jogando


def diff_f1(antes, depois):
    """O que mudou no donnie-settings.txt entre o começo e o fim da partida: {chave: (antes, depois)}."""
    return {k: (antes.get(k), depois.get(k)) for k in sorted(set(antes) | set(depois)) if antes.get(k) != depois.get(k)}


def chaves_do_exp(exp):
    return set((exp or {}).get("a") or {}) | set((exp or {}).get("b") or {})


def f1_sobre_exp(exp, f1):
    """As chaves do experimento que o F1 tem salvas: o F1 pode passar por cima do lado sorteado."""
    return sorted(chaves_do_exp(exp) & set(f1 or {}))


def classificar(a, minutos, travou=False, contaminada=False):
    """O que a partida vale para o teste: 'teste' (conta), 'configurando' (curta e fechou normal) ou 'fora' (o F1
    passou por cima do experimento). Travou: queda, e conta."""
    if travou:
        a["resultado"] = "caiu"
        a["queda"] = "travou: o tester fechou o jogo pelo LDR (K)"
    if contaminada:
        return "fora"
    if a["resultado"] == "ok" and minutos < CURTA_MIN:
        return "configurando"
    return "teste"


def _fps_agora(log):
    """O FPS da última linha de quadro do log (para o relógio enquanto o jogo roda)."""
    try:
        with open(log, "rb") as f:
            f.seek(0, 2)
            f.seek(max(0, f.tell() - 16384))
            fim = f.read().decode("utf-8", "ignore")
    except OSError:
        return None
    ms = list(logs.QUADRO.finditer(fim)) or list(logs.LEGENDA.finditer(fim))
    return float(ms[-1][1]) if ms else None


def _fechar_arvore(proc):
    try:
        subprocess.run(["taskkill", "/PID", str(proc.pid), "/T", "/F"], capture_output=True, timeout=15,
                       creationflags=0x08000000)
    except (OSError, subprocess.TimeoutExpired):
        proc.kill()
    try:
        subprocess.run(["taskkill", "/IM", "game_scarlett_master.exe", "/F"], capture_output=True, timeout=15,
                       creationflags=0x08000000)
    except (OSError, subprocess.TimeoutExpired):
        pass


def esperar(proc, pasta_logs, inicio, teclas=True):
    """Espera o jogo fechar. Num terminal: uma linha viva (tempo, FPS) e as teclas M (marcar) e K (fechar travado).
    Devolve (código de saída, marcas, travou)."""
    from ldr import ui

    marcas, travou = [], False
    vivo = teclas and _interativo()
    log, ultimo_log = None, 0.0
    if vivo:
        print(ui.fraco("  enquanto joga: M marca um momento (travada, bug)  ·  K fecha o jogo travado"), file=sys.stderr)
    while True:
        try:
            if not vivo:
                return proc.wait(), marcas, travou
            codigo = proc.poll()
            if codigo is not None:
                sys.stderr.write("\r\x1b[2K")
                return codigo, marcas, travou
            agora = time.time()
            if agora - ultimo_log > 10:
                log = logs.mais_novo(pasta_logs, desde=inicio) or log
                ultimo_log = agora
            fps = _fps_agora(log) if log else None
            mm, ss = divmod(int(agora - inicio), 60)
            linha = f"  {ui.pinta('●', 'verde')} jogando {mm:02d}:{ss:02d}" + (f"  ·  {fps:g} fps" if fps else "") + \
                (f"  ·  {len(marcas)} marca(s)" if marcas else "")
            sys.stderr.write("\r\x1b[2K" + ui.cortar(linha, ui.largura_terminal() - 1))
            sys.stderr.flush()
            k = ui._tecla(1.0)
            if k in ("m", "M"):
                sys.stderr.write("\r\x1b[2K")
                nota = input(f"  marca em {mm:02d}:{ss:02d} (o que aconteceu? Enter = só a hora): ").strip()
                marcas.append({"min": round((agora - inicio) / 60, 1), "nota": nota[:200]})
            elif k in ("k", "K"):
                sys.stderr.write("\r\x1b[2K")
                if input("  fechar o jogo agora? conta como travada [s/N] ").strip().lower() in ("s", "sim"):
                    _fechar_arvore(proc)
                    travou = True
        except KeyboardInterrupt:
            print("\no jogo continua aberto; o LDR espera ele fechar para medir a partida (K fecha travado)",
                  file=sys.stderr)


def montar(placa, pasta, exe_jogo, chaves, ambiente=None):
    """(argv, env, cwd, pasta dos logs) para abrir o jogo."""
    env = {k: v for k, v in (ambiente if ambiente is not None else os.environ).items()
           if not any(k.upper().startswith(p) for p in PREFIXOS_PORTS)}
    env[PORTAO] = "1"
    pasta = Path(pasta)
    if placa == "nvidia":
        exe = pasta / "donnie.exe"
        argv = [str(exe), "play", str(exe_jogo)]
        for k, v in chaves.items():
            argv += ["--set", f"{k}={v}"]
        return argv, env, str(pasta), sistema.donnie_home() / "logs"
    script = pasta / "donnie.ps1"
    env.update(chaves)
    argv = ["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(script), "-NoGui"]
    return argv, env, str(pasta), pasta / "logs"


def backup_saves(placa, pasta_versao):
    """Copia as pastas de saves para <dados>\\saves\\<hora> e guarda só as últimas MANTER_BACKUPS."""
    base = sistema.donnie_home() / "data" if placa == "nvidia" else Path(pasta_versao) / "data"
    origens = [p for p in base.glob("*/saves") if p.is_dir()] if base.is_dir() else []
    if not origens:
        return None
    destino = instalar.dados() / "saves" / time.strftime("%Y%m%d-%H%M%S")
    for o in origens:
        shutil.copytree(o, destino / placa / o.parent.name / "saves", dirs_exist_ok=True)
    todos = sorted((instalar.dados() / "saves").iterdir())
    for velho in todos[:-MANTER_BACKUPS]:
        shutil.rmtree(velho, ignore_errors=True)
    return str(destino)


def historico():
    pasta = instalar.dados() / "sessoes"
    out = []
    for f in sorted(pasta.glob("*.json")) if pasta.is_dir() else []:
        try:
            out.append(json.loads(f.read_text(encoding="utf-8")))
        except ValueError:
            continue
    # na ordem em que foram jogadas (duas partidas de uma rodada podem ser guardadas no mesmo segundo)
    out.sort(key=lambda h: (h.get("quando") or "", h.get("n_rodada") or 0))
    return out


def guardar(sessao):
    pasta = instalar.dados() / "sessoes"
    pasta.mkdir(parents=True, exist_ok=True)
    f = pasta / f"{time.strftime('%Y%m%d-%H%M%S')}-{sessao['id'][:8]}.json"
    f.write_text(json.dumps(sessao, ensure_ascii=False, indent=2), encoding="utf-8")
    return f


def _interativo():
    return sys.stdin.isatty() and sys.stdout.isatty()


def perguntar_envio(cfg):
    if cfg.get("enviar") is not None:
        return cfg["enviar"]
    if not _interativo():
        return False
    print("Mandar o resultado das partidas de teste para o painel do Launcher do Rafa?")
    print("  vai: placa, memória, processador, Windows, versão, FPS, se caiu e a linha do erro. Nada pessoal.")
    r = input("  [S/n] ").strip().lower()
    cfg["enviar"] = r in ("", "s", "sim", "y")
    config.salvar(cfg)
    return cfg["enviar"]


def carga(cfg, s):
    """O que vai para o POST /teste."""
    return {"tester": cfg["tester_id"], "exp": s.get("exp") or "", "lado": s.get("lado") or "",
            "port": "donnie" if s["placa"] == "nvidia" else "donnieamd", "versao": s["versao"], "canal": s.get("canal"),
            "ldr": VERSION, "gpu": s.get("gpu"), "vram": s.get("vram"), "ram": s.get("ram"), "cpu": s.get("cpu"),
            "os": s.get("os"), "result": s["resultado"], "minutes": s.get("minutos"), "fps_avg": s.get("fps_avg"),
            "fps_low": s.get("fps_low"), "samples": s.get("amostras"), "nota": s.get("nota"),
            "crash": (s.get("queda") or "")[:300], "address": s.get("endereco"), "settings": s.get("chaves") or {}}


def reenviar(cfg):
    """Manda as partidas guardadas que ainda não foram (sem internet na hora, por exemplo)."""
    pasta = instalar.dados() / "sessoes"
    enviadas = falhas = 0
    for f in sorted(pasta.glob("*.json")) if pasta.is_dir() else []:
        s = json.loads(f.read_text(encoding="utf-8"))
        if s.get("enviado") or not s.get("exp") or s.get("vale", "teste") != "teste":
            continue
        try:
            painel.enviar_teste(cfg, carga(cfg, s))
            s["enviado"] = True
            f.write_text(json.dumps(s, ensure_ascii=False, indent=2), encoding="utf-8")
            enviadas += 1
        except LdrErro:
            falhas += 1
    return {"enviadas": enviadas, "falhas": falhas}


def preparar(cfg, placa=None, versao=None, exp_id=None, lado=None, extras=None, repo_local=None, sem_perfil=False):
    """Tudo o que a partida precisa, sem abrir nada (usado por --simular e pelos testes)."""
    placa = placa or cfg.get("placa")
    if placa in (None, "", "auto"):
        placa = sistema.tipo_placa(sistema.placa_principal()["nome"]) or "nvidia"
    if versao:
        if not instalar.info_versao(placa, versao):
            raise LdrErro(f"a {versao} não está instalada", dica=f"ldr instalar --versao {versao}")
        pasta = Path(instalar.info_versao(placa, versao)["pasta"])
    else:
        versao, pasta = instalar.atual(placa)
        if not versao:
            raise LdrErro(f"nenhum Donnie {placa.upper()} instalado pelo LDR", dica="ldr instalar")
    exe = sistema.achar_jogo(cfg)
    if not exe:
        raise LdrErro("não achei o jogo", dica="ldr config jogo \"C:\\caminho\\da\\pasta do jogo\"")
    exp_ch, exp = {}, None
    if exp_id:
        lista = experimentos.carregar(cfg, repo_local)
        exp = experimentos.achar(lista, exp_id)
        if exp.get("estado") not in ("teste", "rascunho"):
            raise LdrErro(f"o experimento {exp_id} está {exp.get('estado')}: não está mais em teste")
        if exp.get("port", "donnie") != ("donnie" if placa == "nvidia" else "donnieamd"):
            raise LdrErro(f"o experimento {exp_id} é do {exp.get('port')}")
        lado = lado or experimentos.escolher_lado(historico(), exp_id)
        exp_ch = dict(exp.get(lado) or {})
    extra_ch = {}
    for item in extras or []:
        if "=" not in item:
            raise LdrErro(f"--set espera CHAVE=VALOR, veio {item}")
        k, v = item.split("=", 1)
        extra_ch[k.strip()] = v.strip()
    # o perfil do PC (ldr perfil) vai primeiro; o experimento e o --set mandam por cima dele
    perfil_ch = {} if sem_perfil else perfil.chaves_ativas(cfg)
    chaves, sobrepostas = perfil.mesclar(perfil_ch, exp_ch, extra_ch)
    info = instalar.info_versao(placa, versao) or {}
    return {"placa": placa, "versao": versao, "pasta": pasta, "canal": info.get("canal"), "tag": info.get("tag"),
            "exe": exe, "exp": exp, "lado": lado, "chaves": chaves, "perfil": None if sem_perfil else cfg.get("perfil"),
            "perfil_chaves": perfil_ch, "sobrepostas": sobrepostas}


def jogar(cfg, placa=None, versao=None, exp_id=None, lado=None, extras=None, nota=None, simular=False,
          mostrar_lado=False, repo_local=None, sem_perfil=False, uma=False):
    """Uma partida, ou (num terminal, sem --uma) a rodada: o jogo fecha, o LDR mostra a partida e pergunta o próximo
    passo; reabrir mantém o lado do experimento."""
    extras = list(extras or [])
    p = preparar(cfg, placa, versao, exp_id, lado, extras, repo_local, sem_perfil)
    if simular:
        return _simulado(p, mostrar_lado)
    rodada = {"id": uuid.uuid4().hex[:12], "partidas": []}
    while True:
        s = _partida(cfg, p, nota if not rodada["partidas"] else None, mostrar_lado, rodada)
        rodada["partidas"].append(s)
        if uma or not _interativo():
            break
        print()
        print(texto(s))
        acao = _proximo(s)
        if acao == "sair":
            break
        if acao.startswith("set "):
            extras.append(acao[4:])
            p = preparar(cfg, p["placa"], p["versao"], exp_id, p["lado"], extras, repo_local, sem_perfil)
    s = dict(rodada["partidas"][-1])
    s["rodada_partidas"] = [{k: x.get(k) for k in ("quando", "resultado", "minutos", "fps_avg", "vale", "nota",
                                                    "f1_mudou", "marcas")} for x in rodada["partidas"]]
    s["ja_mostrada"] = len(rodada["partidas"]) > 1 or (not uma and _interativo())
    return s


def _proximo(s):
    """O que fazer depois que o jogo fechou (Enter reabre igual)."""
    from ldr import ui

    print()
    print(ui.rodape("Enter reabre igual", "C muda uma chave e reabre", "L o log", "S sai"))
    while True:
        try:
            r = input("  > ").strip()
        except (EOFError, KeyboardInterrupt):
            return "sair"
        if r == "":
            return "reabrir"
        if r.lower() in ("s", "sair", "q"):
            return "sair"
        if r.lower() == "l":
            if s.get("log"):
                a = logs.analisar(logs.ler(s["log"]))
                print(ui.kv([("log", s["log"]), ("resultado", a.get("resultado")), ("queda", a.get("queda")),
                             ("FPS", a.get("fps_avg")), ("mínimo", a.get("fps_low"))]))
            else:
                print(ui.aviso("essa partida não deixou log"))
            continue
        if r.lower() == "c" or "=" in r:
            kv = r if "=" in r else input("  CHAVE=VALOR (ex.: DONNIE_MENU_DLSS=performance): ").strip()
            if "=" in kv and kv.split("=", 1)[0].strip().upper().startswith("DONNIE_"):
                return "set " + kv.split("=", 1)[0].strip().upper() + "=" + kv.split("=", 1)[1].strip()
            print(ui.aviso("use CHAVE=VALOR com uma chave DONNIE_*"))
            continue
        print(ui.aviso("Enter, C, L ou S"))


def _simulado(p, mostrar_lado):
    argv, env, cwd, pasta_logs = montar(p["placa"], p["pasta"], p["exe"], p["chaves"])
    return {"simulado": True, "comando": argv, "pasta": cwd, "logs": str(pasta_logs), "versao": p["versao"],
            "exp": p["exp"]["id"] if p["exp"] else None, "lado": p["lado"] if mostrar_lado else "(às cegas)",
            "chaves": p["chaves"] if mostrar_lado or not p["exp"] else "(às cegas)",
            "perfil": p["perfil"], "perfil_chaves": p["perfil_chaves"], "canal": p["canal"]}


def _partida(cfg, p, nota, mostrar_lado, rodada):
    argv, env, cwd, pasta_logs = montar(p["placa"], p["pasta"], p["exe"], p["chaves"])
    if not sistema.WINDOWS:
        raise LdrErro("abrir o jogo só no Windows (aqui dá para simular: --simular)")
    if sistema.jogo_aberto():
        raise LdrErro("o jogo já está aberto: feche antes")
    # um build local (ldr instalar --local) não vai para o painel: ninguém mais tem aquele exe
    enviar = perguntar_envio(cfg) if p["exp"] and p.get("canal") != "local" else False
    backup = backup_saves(p["placa"], p["pasta"]) if cfg.get("backup_saves", True) else None
    nome_exp = f", experimento {p['exp']['id']}" + (f" lado {p['lado'].upper()}" if mostrar_lado else " (às cegas)") if p["exp"] else ""
    n = len(rodada["partidas"]) + 1
    print(titulo(f"Donnie {p['versao']} ({p['placa'].upper()}{nome_exp})" + (f" · partida {n} da rodada" if n > 1 else "")))
    f1_antes = perfil.settings_f1()
    sobre = f1_sobre_exp(p["exp"], f1_antes) if p["exp"] else []
    if sobre:
        print(cor(f"atenção: o F1 tem {', '.join(sobre)} salvo; ele pode passar por cima do experimento. Esta partida "
                  "fica fora do teste (no F1, volte essa opção ao padrão para valer)", "amarelo"))
    primeira = not any(h.get("versao") == p["versao"] and h.get("placa") == p["placa"] for h in historico())
    if primeira:
        print(cor("primeira partida desta versão: os shaders são traduzidos de novo, o começo pode travar e o FPS ser "
                  "baixo (é normal, a próxima já vem com o cache)", "cinza"))
    if p["perfil_chaves"]:
        print(cor(f"perfil {p['perfil']}: {len(p['perfil_chaves'])} ajustes deste PC", "cinza"))
    if backup:
        print(cor(f"saves copiados para {backup}", "cinza"))
    inicio = time.time()
    proc = subprocess.Popen(argv, cwd=cwd, env=env)
    codigo, marcas, travou = esperar(proc, pasta_logs, inicio)
    minutos = (time.time() - inicio) / 60
    time.sleep(3)  # o Donnie termina de escrever o log
    log = logs.mais_novo(pasta_logs, desde=inicio)
    a = logs.analisar(logs.ler(log) if log else "", codigo_saida=codigo, minutos_processo=minutos)
    if not log and minutos < 1 and not travou:
        a["resultado"] = "nao_abriu"
    vale = classificar(a, minutos, travou, bool(sobre))
    f1_mudou = diff_f1(f1_antes, perfil.settings_f1())
    if nota is None and p["exp"] and vale == "teste" and _interativo() and a["resultado"] != "nao_abriu" and minutos >= 3:
        r = input("Nota da partida de 1 a 5 (imagem, fluidez, travadas; Enter pula): ").strip()
        nota = int(r) if r in ("1", "2", "3", "4", "5") else None
    pl = sistema.placa_principal()
    s = {"id": uuid.uuid4().hex, "quando": iso(inicio), "placa": p["placa"], "versao": p["versao"], "tag": p["tag"],
         "canal": p["canal"], "exp": p["exp"]["id"] if p["exp"] else None, "lado": p["lado"], "chaves": p["chaves"],
         "perfil": p["perfil"], "perfil_chaves": len(p["perfil_chaves"]), "classe": pc.classe(pl["nome"], pl["vram_gb"], sistema.ram_gb()),
         "codigo_saida": codigo, "log": str(log) if log else None, "nota": nota, "gpu": pl["nome"], "vram": pl["vram_gb"],
         "ram": sistema.ram_gb(), "cpu": sistema.cpu(), "os": sistema.so(), "backup_saves": backup, **a, "enviado": False,
         "vale": vale, "f1_mudou": f1_mudou, "f1_sobre_exp": sobre, "marcas": marcas, "travou": travou,
         "primeira_da_versao": primeira, "rodada": rodada["id"], "n_rodada": n,
         "pedido": {"versao": p["versao"], "placa": p["placa"], "exp": p["exp"]["id"] if p["exp"] else None,
                    "lado": p["lado"], "extras": [f"{k}={v}" for k, v in p["chaves"].items() if k not in p["perfil_chaves"]
                                                  and k not in ((p["exp"] or {}).get(p["lado"] or "") or {})]}}
    # as chaves que o log diz que valeram (a leitura do log) ou, sem elas no log, as que o LDR mandou
    s["chaves_pedidas"] = p["chaves"]
    if not s.get("chaves"):
        s["chaves"] = dict(p["chaves"])
    if enviar and vale == "teste":
        try:
            painel.enviar_teste(cfg, carga(cfg, s))
            s["enviado"] = True
        except LdrErro as e:
            print(cor(f"não deu para mandar agora ({e}); ldr enviar manda depois", "amarelo"), file=sys.stderr)
    s["arquivo"] = str(guardar(s))
    return s


def texto(s):
    if s.get("simulado"):
        from ldr import ui

        cmd = " ".join(f'"{x}"' if " " in x else x for x in s["comando"])
        linhas = [ui.kv([("versão", f"{s['versao']} " + ui.selo(s.get("canal") or "-")), ("logs", s["logs"]),
                         ("perfil", f"{s.get('perfil')} ({len(s.get('perfil_chaves') or {})} ajustes)" if s.get("perfil") else "desligado"),
                         ("experimento", f"{s['exp']}, lado {s['lado']}" if s.get("exp") else None)], recuo=0),
                  "", ui.pinta(cmd, "branco")]
        return ui.caixa(linhas, titulo="simulado: o jogo não abriu", cor="azul")
    from ldr import ui

    rp = s.get("rodada_partidas") or []
    if s.get("ja_mostrada"):  # a rodada já mostrou cada partida: no fim, só o resumo dela
        if len(rp) <= 1:
            return ui.fraco("rodada encerrada")
        linhas = [{"n": i + 1, "min": round(x.get("minutos") or 0), "resultado": _res(x["resultado"]),
                   "fps": x.get("fps_avg"), "vale": VALE.get(x.get("vale"), x.get("vale")),
                   "F1": ", ".join(x.get("f1_mudou") or {}) or "", "marcas": len(x.get("marcas") or []) or ""}
                  for i, x in enumerate(rp)]
        return ui.secao(f"rodada: {len(rp)} partidas") + "\n" + ui.tabela(
            linhas, ["n", "min", "resultado", "fps", "vale", "F1", "marcas"],
            ["#", "min", "resultado", "FPS", "conta?", "mudou no F1", "marcas"])
    out = [f"partida: {_res(s['resultado'])}, {s.get('minutos') or 0:.0f} min"
           + (f", FPS {s['fps_avg']} (mínimo {s['fps_low']})" if s.get("fps_avg") else "")]
    if s.get("queda"):
        out.append(f"erro: {s['queda'][:240]}")
    if s.get("endereco"):
        out.append(f"endereço {s['endereco']}: veja com  ldr log --enderecos")
    if s.get("vale") and s["vale"] != "teste" and s.get("exp"):
        out.append(ui.info(VALE_POR_QUE[s["vale"]]))
    for k, (a, b) in (s.get("f1_mudou") or {}).items():
        out.append(ui.fraco(f"  mudou no F1: {k}  {a or '(padrão)'} → {b or '(padrão)'}"))
    for m in s.get("marcas") or []:
        out.append(ui.fraco(f"  marca aos {m['min']:g} min" + (f": {m['nota']}" if m.get("nota") else "")))
    out.append(("mandada para o painel" if s.get("enviado") else "guardada só aqui") + f": {s['arquivo']}")
    return "\n".join(out)


VALE = {"teste": "conta", "configurando": "configurando", "fora": "fora (F1)"}
VALE_POR_QUE = {"configurando": "partida curta que fechou normal: estava configurando, fica fora do teste",
                "fora": "o F1 tinha uma chave do experimento salva: esta partida fica fora do teste"}


def _res(r):
    return {"ok": cor("funcionou", "verde"), "caiu": cor("caiu", "vermelho"),
            "nao_abriu": cor("não abriu", "vermelho")}.get(r, r)


def resumo_local(exp_id=None):
    hs = [h for h in historico() if exp_id is None or h.get("exp") == exp_id]
    out = {"partidas": len(hs), "caiu": pct(sum(1 for h in hs if h["resultado"] == "caiu") / len(hs)) if hs else None,
           "nao_enviadas": sum(1 for h in hs if h.get("exp") and not h.get("enviado")), "ultimas": hs[-10:]}
    return out
