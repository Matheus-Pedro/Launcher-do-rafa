"""ldr pastas: todos os caminhos do Donnie neste PC, num bloco para colar na IA (o "PASTAS" do launcher, completo).

Inclui o que o PASTAS do launcher mostra para o Donnie (saves, logs, cache de shaders, configurações do F1, port
instalado) e o que só o LDR tem (as versões lado a lado, o perfil do PC, os patches guardados, as partidas medidas,
o backup dos saves), marcando o que a IA pode mexer e o que uma atualização sobrescreve.
"""

import os
import subprocess
from pathlib import Path

from ldr import config, instalar, sistema

# o que cada pasta é para quem vai mexer: "livre" (é seu), "sobrescreve" (uma atualização apaga), "cuidado" (progresso)
LIVRE, SOBRESCREVE, CUIDADO, LEITURA = "livre", "sobrescreve", "cuidado", "leitura"


def listar(cfg, repo=None):
    jogo_exe = sistema.achar_jogo(cfg)
    jogo = jogo_exe.parent if jogo_exe else None
    home = sistema.donnie_home()
    itens = []

    def add(grupo, rotulo, caminho, o_que, regra, arquivo=False):
        p = Path(caminho) if caminho else None
        itens.append({"grupo": grupo, "rotulo": rotulo, "caminho": str(p) if p else None,
                      "existe": bool(p and (p.is_file() if arquivo else p.exists())), "o_que": o_que, "regra": regra,
                      "arquivo": arquivo})

    add("jogo", "pasta do jogo", jogo, "o GTA VI do Xbox (game_scarlett_master.exe)", LEITURA)
    add("jogo", "executável do jogo", jogo_exe, "o jogo em si: nenhum port muda este arquivo", LEITURA, True)
    for placa in ("nvidia", "amd"):
        v, p = instalar.atual(placa)
        if v:
            add("ldr", f"Donnie {placa.upper()} em uso (LDR)", p, f"a versão {v}, instalada pelo LDR lado a lado",
                SOBRESCREVE)
    if jogo:
        add("launcher", "Donnie do launcher", jogo / "donnie", "o Donnie NVIDIA que o launcher instalou e atualiza",
            SOBRESCREVE)
        add("launcher", "Donnie AMD do launcher", jogo / "donnie-amd", "o Donnie AMD que o launcher instalou e atualiza",
            SOBRESCREVE)
    add("donnie", "dados do Donnie", home, "%LOCALAPPDATA%\\donnie (ou DONNIE_HOME)", CUIDADO)
    add("donnie", "saves", home / "data", "o progresso do jogo: não apague; o LDR copia antes de cada partida", CUIDADO)
    add("donnie", "logs", home / "logs", "o log de cada partida (FPS, quedas): o que a IA deve ler primeiro", LEITURA)
    add("donnie", "crashes.log", home / "crashes.log", "as quedas registradas pelo Donnie", LEITURA, True)
    add("donnie", "cache de shaders", home / "cache", "pode apagar se o jogo ficar estranho (recompila na próxima vez)",
        LIVRE)
    add("donnie", "escolhas do F1", home / "donnie-settings.txt", "o menu F1 grava aqui; vale em toda partida", LIVRE,
        True)
    add("launcher", "configurações do launcher", Path(os.environ.get("APPDATA", "")) / "LauncherDoRafa" / "settings.json"
        if os.environ.get("APPDATA") else None, "a pasta do jogo e as escolhas do launcher", LEITURA, True)
    add("ldr", "configuração do LDR", config.arquivo(), "ldr config", LIVRE, True)
    add("ldr", "perfis do PC", config.home() / "perfis", "ldr perfil: os ajustes deste PC (atualização não apaga)", LIVRE)
    add("ldr", "patches guardados", config.home() / "patches", "ldr patch: as suas mudanças no código (atualização não "
        "apaga)", LIVRE)
    add("ldr", "dados do LDR", instalar.dados(), "versões, partidas medidas e backups", LEITURA)
    add("ldr", "partidas medidas", instalar.dados() / "sessoes", "uma por partida: ldr sessoes", LEITURA)
    add("ldr", "backup dos saves", instalar.dados() / "saves", "as 10 últimas cópias, antes de cada partida", CUIDADO)
    if repo:
        add("dev", "código do Donnie", repo, "o checkout do RParagon/Donnie: mexa aqui, num ramo seu", LIVRE)
    return {"itens": itens}


REGRA_TXT = {LIVRE: "pode mexer", SOBRESCREVE: "atualização sobrescreve", CUIDADO: "progresso: só com backup",
             LEITURA: "só ler"}


def bloco(d, so_existentes=False, nivel=1):
    """O texto simples (sem cor) para colar na IA."""
    linhas = ["#" * nivel + " Pastas do Donnie neste PC (ldr pastas)"]
    grupo = None
    for i in d["itens"]:
        if (so_existentes and not i["existe"]) or not i["caminho"]:
            continue
        if i["grupo"] != grupo:
            grupo = i["grupo"]
            linhas.append("\n" + "#" * (nivel + 1) + f" {grupo}")
        if i["caminho"]:
            marca = "" if i["existe"] else "  (não existe ainda)"
            linhas.append(f"- {i['rotulo']}: {i['caminho']}{marca}\n  {i['o_que']} [{REGRA_TXT[i['regra']]}]")
    return "\n".join(linhas)


def copiar(texto):
    """Põe na área de transferência (Windows: clip; macOS: pbcopy; Linux: wl-copy/xclip). True se deu."""
    for cmd in (["clip"], ["pbcopy"], ["wl-copy"], ["xclip", "-selection", "clipboard"]):
        try:
            entrada = texto.encode("utf-16le") if cmd == ["clip"] else texto.encode()
            r = subprocess.run(cmd, input=entrada, capture_output=True, timeout=5)
            if r.returncode == 0:
                return True
        except (OSError, subprocess.TimeoutExpired):
            continue
    return False


def texto(d):
    from ldr import ui

    cores = {LIVRE: "verde", SOBRESCREVE: "amarelo", CUIDADO: "vermelho", LEITURA: "azul"}
    out = [ui.secao("pastas do Donnie neste PC")]
    grupo = None
    for i in d["itens"]:
        if i["grupo"] != grupo:
            grupo = i["grupo"]
            out.append("\n" + ui.pinta(f"  {grupo.upper()}", "laranja", negrito=True))
        marca = ui.pinta(ui.sim("cheio"), "verde") if i["existe"] else ui.pinta(ui.sim("vazio"), "cinza")
        out.append(f"  {marca} {ui.ajustar(i['rotulo'], 30)} {ui.pinta(REGRA_TXT[i['regra']], cores[i['regra']])}")
        out.append(f"      {ui.pinta(i['caminho'] or '-', 'branco' if i['existe'] else 'cinza')}")
    if d.get("copiado") is not None:
        out.append("\n" + (ui.ok("copiado: cole na sua IA") if d["copiado"] else ui.aviso("não deu para copiar; use ldr pastas --texto")))
    out.append("\n" + ui.rodape("ldr pastas --copiar", "ldr ia preparar (já leva as pastas para a IA)"))
    return "\n".join(out)
