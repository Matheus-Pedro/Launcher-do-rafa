"""ldr jogar: abre o jogo pelo Donnie instalado pelo LDR, com o experimento (às cegas), e mede a partida como o launcher.

NVIDIA: "donnie.exe play <game_scarlett_master.exe> --set CHAVE=VALOR..." (o `play` limpa as outras DONNIE_*; as do
experimento vão por --set), com LAUNCHERDORAFA_DONNIE=1, a variável que o Donnie pede para abrir (o LDR é um launcher
do Rafa). AMD: o donnie.ps1 -NoGui da versão, com as chaves no ambiente.

Antes de abrir, copia os saves (uma versão de teste nunca leva o progresso de ninguém); depois, lê o log da partida,
guarda o resultado em <dados>\\sessoes e, com a permissão do tester, manda para o painel (POST /teste, fora das contas
públicas do launcher).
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
        if s.get("enviado") or not s.get("exp"):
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
          mostrar_lado=False, repo_local=None, sem_perfil=False):
    p = preparar(cfg, placa, versao, exp_id, lado, extras, repo_local, sem_perfil)
    argv, env, cwd, pasta_logs = montar(p["placa"], p["pasta"], p["exe"], p["chaves"])
    if simular:
        return {"simulado": True, "comando": argv, "pasta": cwd, "logs": str(pasta_logs), "versao": p["versao"],
                "exp": p["exp"]["id"] if p["exp"] else None, "lado": p["lado"] if mostrar_lado else "(às cegas)",
                "chaves": p["chaves"] if mostrar_lado or not p["exp"] else "(às cegas)",
                "perfil": p["perfil"], "perfil_chaves": p["perfil_chaves"], "canal": p["canal"]}
    if not sistema.WINDOWS:
        raise LdrErro("abrir o jogo só no Windows (aqui dá para simular: --simular)")
    if sistema.jogo_aberto():
        raise LdrErro("o jogo já está aberto: feche antes")
    # um build local (ldr instalar --local) não vai para o painel: ninguém mais tem aquele exe
    enviar = perguntar_envio(cfg) if p["exp"] and p.get("canal") != "local" else False
    backup = backup_saves(p["placa"], p["pasta"]) if cfg.get("backup_saves", True) else None
    nome_exp = f", experimento {p['exp']['id']}" + (f" lado {p['lado'].upper()}" if mostrar_lado else " (às cegas)") if p["exp"] else ""
    print(titulo(f"Donnie {p['versao']} ({p['placa'].upper()}{nome_exp})"))
    if p["perfil_chaves"]:
        print(cor(f"perfil {p['perfil']}: {len(p['perfil_chaves'])} ajustes deste PC", "cinza"))
    if backup:
        print(cor(f"saves copiados para {backup}", "cinza"))
    inicio = time.time()
    proc = subprocess.Popen(argv, cwd=cwd, env=env)
    while True:
        try:
            codigo = proc.wait()
            break
        except KeyboardInterrupt:
            print("\no jogo continua aberto; o LDR espera ele fechar para medir a partida", file=sys.stderr)
    minutos = (time.time() - inicio) / 60
    time.sleep(3)  # o Donnie termina de escrever o log
    log = logs.mais_novo(pasta_logs, desde=inicio)
    a = logs.analisar(logs.ler(log) if log else "", codigo_saida=codigo, minutos_processo=minutos)
    if not log and minutos < 1:
        a["resultado"] = "nao_abriu"
    if nota is None and p["exp"] and _interativo() and a["resultado"] != "nao_abriu" and minutos >= 3:
        r = input("Nota da partida de 1 a 5 (imagem, fluidez, travadas; Enter pula): ").strip()
        nota = int(r) if r in ("1", "2", "3", "4", "5") else None
    pl = sistema.placa_principal()
    s = {"id": uuid.uuid4().hex, "quando": iso(inicio), "placa": p["placa"], "versao": p["versao"], "tag": p["tag"],
         "canal": p["canal"], "exp": p["exp"]["id"] if p["exp"] else None, "lado": p["lado"], "chaves": p["chaves"],
         "perfil": p["perfil"], "perfil_chaves": len(p["perfil_chaves"]), "classe": pc.classe(pl["nome"], pl["vram_gb"], sistema.ram_gb()),
         "codigo_saida": codigo, "log": str(log) if log else None, "nota": nota, "gpu": pl["nome"], "vram": pl["vram_gb"],
         "ram": sistema.ram_gb(), "cpu": sistema.cpu(), "os": sistema.so(), "backup_saves": backup, **a, "enviado": False}
    if enviar:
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
    r = {"ok": cor("funcionou", "verde"), "caiu": cor("caiu", "vermelho"), "nao_abriu": cor("não abriu", "vermelho")}[s["resultado"]]
    out = [f"partida: {r}, {s.get('minutos') or 0:.0f} min" + (f", FPS {s['fps_avg']} (mínimo {s['fps_low']})" if s.get("fps_avg") else "")]
    if s.get("queda"):
        out.append(f"erro: {s['queda'][:240]}")
    if s.get("endereco"):
        out.append(f"endereço {s['endereco']}: veja com  ldr log --enderecos")
    out.append(("mandada para o painel" if s.get("enviado") else "guardada só aqui") + f": {s['arquivo']}")
    return "\n".join(out)


def resumo_local(exp_id=None):
    hs = [h for h in historico() if exp_id is None or h.get("exp") == exp_id]
    out = {"partidas": len(hs), "caiu": pct(sum(1 for h in hs if h["resultado"] == "caiu") / len(hs)) if hs else None,
           "nao_enviadas": sum(1 for h in hs if h.get("exp") and not h.get("enviado")), "ultimas": hs[-10:]}
    return out
