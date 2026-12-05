"""ldr mcp: servidor MCP (stdio, JSON-RPC 2.0, uma mensagem por linha) com os comandos de leitura e de checagem do LDR
como ferramentas. Para um agente (opencode, Claude Code: `claude mcp add ldr -- ldr mcp`; o `ldr ia preparar` já
configura os dois) ler a máquina, o painel, conferir uma release ou um experimento sem montar comandos de terminal.

Nada que mude algo fora da máquina: nada de publicar, instalar, jogar ou mandar dados. As únicas que escrevem são
perfil_definir e perfil_tirar, e só no perfil deste PC (um JSON do LDR, com histórico, que se desfaz com um comando).
"""

import argparse
import json
import sys
import traceback

from ldr import VERSION, config
from ldr import cli
from ldr.util import LdrErro

PROTOCOLO = "2025-06-18"


def _s(**props):
    req = [k for k, v in props.items() if v.pop("obrigatorio", False)]
    return {"type": "object", "properties": props, "required": req}


def _str(desc, obrigatorio=False, enum=None, padrao=None):
    d = {"type": "string", "description": desc, "obrigatorio": obrigatorio}
    if enum:
        d["enum"] = enum
    if padrao is not None:
        d["default"] = padrao
    return d


def _int(desc, padrao):
    return {"type": "integer", "description": desc, "default": padrao}


PORT = _str("port", enum=["donnie", "donnieamd", "darner", "vamd", "nvidia", "sixmoon"], padrao="donnie")
REPO = _str("checkout local do RParagon/Donnie (opcional se o servidor rodar dentro dele)")

# nome: (descrição, schema, ação, padrões do argparse)
FERRAMENTAS = {
    "contexto": ("A página que um agente lê antes de mexer no Donnie: regras, versões, PRs, painel, experimentos e planos.",
                 _s(repo=REPO, dias=_int("dias do painel", 14)), cli.a_contexto, {"dias": 14}),
    "painel_versoes": ("Versões do port no painel: PCs, partidas, caiu, 10 min+, FPS, RAM e VRAM.",
                       _s(port=PORT, dias=_int("dias", 14)), cli.a_painel_versoes, {"port": "donnie", "dias": 14}),
    "avaliar": ("Veredito (aprovar/reprovar/atencao/faltam_dados) de uma versão contra outra nos mesmos PCs, com intervalos de 95%.",
                _s(versao=_str("a versão avaliada, ex. 0.2.1", True), contra=_str("versão de comparação (padrão: a anterior com dados)"),
                   port=PORT, dias=_int("dias", 30), repo=REPO), cli.a_avaliar, {"port": "donnie", "dias": 30, "contra": None}),
    "painel_erros": ("Os erros que mais aparecem no painel, com versões e placas.",
                     _s(port=PORT, dias=_int("dias", 7), limite=_int("quantos", 20)), cli.a_painel_erros, {"port": "donnie", "dias": 7, "limite": 20}),
    "painel_placas": ("Como cada placa roda o port (FPS, quedas, VRAM).",
                      _s(port=PORT, dias=_int("dias", 30), minimo=_int("PCs mínimos", 5)), cli.a_painel_placas, {"port": "donnie", "dias": 30, "minimo": 5}),
    "chaves_listar": ("Chaves DONNIE_* do código com o padrão (ligada/desligada/valor), o valor do donnie play e se estão no F1.",
                      _s(filtro=_str("parte do nome"), padrao=_str("filtrar pelo padrão", enum=["ligada", "desligada", "valor"]),
                         ref=_str("referência git", padrao="HEAD"), repo=REPO), cli.a_chaves_listar, {"filtro": None, "padrao": None, "ref": "HEAD"}),
    "chaves_diff": ("Chaves novas, removidas e padrões trocados entre duas referências git.",
                    _s(base=_str("referência base, ex. donnie-v0.2.0", True), topo=_str("referência topo", padrao="HEAD"), repo=REPO),
                    cli.a_chaves_diff, {"topo": "HEAD"}),
    "release_checar": ("As travas antes de publicar: uma mudança de comportamento por versão, medição separada, NOVIDADES, dados da anterior.",
                       _s(base=_str("referência base (padrão: última tag donnie-v*)"), topo=_str("topo", padrao="HEAD"),
                          versao=_str("a versão que vai sair"), repo=REPO), cli.a_release_checar,
                       {"base": None, "topo": "HEAD", "versao": None, "permitir": None, "motivo": None, "politica": False, "offline": False}),
    "experimento_listar": ("Os experimentos A/B (.ldr/experimentos).", _s(repo=REPO), cli.a_exp_listar, {}),
    "experimento_resultado": ("Veredito de um experimento A/B pelos PCs que jogaram os dois lados.",
                              _s(id=_str("id do experimento", True), dias=_int("dias", 60), repo=REPO), cli.a_exp_resultado, {"dias": 60, "local": False}),
    "experimento_validar": ("Confere os arquivos de experimento contra o código.", _s(repo=REPO), cli.a_exp_validar, {}),
    "forks_novidades": ("Commits recentes dos forks do VIctory, os de mais interesse para o Donnie primeiro.",
                        _s(desde=_str("ex. 7d, 48h", padrao="7d"), filtro=_str("parte do nome do fork"),
                           tema=_str("tema", enum=["memória", "quedas", "fps", "imagem"])), cli.a_forks_novidades,
                        {"desde": "7d", "filtro": None, "tema": None}),
    "forks_status": ("Quem está no ar, versões novas e quem saiu (DMCA) entre os forks.", _s(filtro=_str("parte do nome")),
                     cli.a_forks_status, {"filtro": None}),
    "forks_portar": ("Um commit de um fork pronto para trazer ao Donnie: arquivos, mensagem com crédito e passos.",
                     _s(repo_fork=_str("dono/repo", True), sha=_str("commit", True)), cli.a_forks_portar, {}),
    "forks_gtahub": ("Os repositórios do git.gtahub.st, o Gitea da comunidade onde ficam as cópias do que saiu do GitHub "
                     "(DMCA): tipo (saiu do GitHub, cópia, fork do Darner, próprio), quando saiu, tamanho e os novos.",
                     _s(filtro=_str("parte do nome ou da descrição"),
                        tipo=_str("tipo", enum=["saiu do GitHub", "cópia", "fork do Darner", "fork", "próprio"])),
                     cli.a_forks_gtahub, {"filtro": None, "tipo": None}),
    "backup_verificar": ("Confere o backup completo do código de cada port do launcher.", _s(), cli.a_backup, {}),
    "pc_perfil": ("O hardware deste PC: placa, família, memória, driver, RAM, CPU, a classe do PC e o que a placa tem "
                  "(mesh shaders, DLSS, geração de quadros), com conselhos para essa máquina.", _s(), cli.a_pc, {}),
    "pastas": ("Todos os caminhos do Donnie neste PC (jogo, versões, saves, logs, cache, F1, perfis, patches), cada um "
               "marcado: pode mexer, atualização sobrescreve, progresso, só ler.", _s(repo=REPO), cli.a_pastas,
               {"copiar": False, "so_bloco": False}),
    "compat": ("Como cada port e cada versão do Donnie rodam em PCs com esta placa (ou outra): PCs, abre, quedas, FPS, "
               "a versão que menos falhou e a configuração que mais rendeu.",
               _s(gpu=_str("o nome da placa (padrão: a deste PC)"), port=_str("port", enum=["donnie", "donnieamd"], padrao="donnie")),
               cli.a_compat, {"gpu": None, "port": "donnie"}),
    "perfil_mostrar": ("O perfil deste PC: as chaves DONNIE_* que vão em toda partida do ldr jogar (atualização não apaga), "
                       "com o motivo de cada uma e conflitos com as escolhas do F1.", _s(), cli.a_perfil_mostrar, {"nome": None}),
    "perfil_opcoes": ("As opções do menu F1 do Donnie com os valores aceitos (lidas do código).",
                      _s(filtro=_str("parte do nome ou da aba"), repo=REPO), cli.a_perfil_opcoes, {"filtro": None}),
    "perfil_definir": ("Põe chaves no perfil deste PC (o jeito de ajustar o Donnie sem a atualização apagar). Uma mudança "
                       "por vez, sempre com motivo; desfaz com perfil_tirar.",
                       {"type": "object", "properties": {
                           "pares": {"type": "array", "items": {"type": "string"}, "description": "CHAVE=VALOR, ex. DONNIE_MENU_DLSS=performance"},
                           "motivo": {"type": "string", "description": "por quê (fica guardado)"}}, "required": ["pares", "motivo"]},
                       cli.a_perfil_set, {"perfil": None}),
    "perfil_tirar": ("Tira chaves do perfil deste PC (voltam ao padrão do Donnie).",
                     {"type": "object", "properties": {"chaves": {"type": "array", "items": {"type": "string"}}},
                      "required": ["chaves"]}, cli.a_perfil_tirar, {"perfil": None}),
    "sessoes": ("As partidas medidas neste PC pelo ldr jogar: resultado, minutos, FPS, queda, versão, perfil.",
                _s(exp=_str("só de um experimento")), cli.a_sessoes, {"exp": None}),
    "patch_listar": ("Os patches guardados (mudanças no código protegidas da atualização) e os que já têm versão nova.",
                     _s(repo=REPO), cli.a_patch_listar, {}),
    "patch_checar": ("Testa numa cópia temporária se um patch guardado entra numa versão (padrão: a mais nova).",
                     _s(nome=_str("o patch", True), alvo=_str("a tag alvo"), repo=REPO), cli.a_patch_checar, {"alvo": None}),
    "ia_briefing": ("O briefing desta máquina para a IA (o AGENTS.md): máquina, instalado, perfil, última partida, painel, "
                    "pastas e as regras para mexer sem perder nada.", _s(repo=REPO), cli.a_ia_contexto,
                    {"copiar": False, "offline": False}),
    "log_analisar": ("Lê o log de uma partida do Donnie: resultado, linha da queda, endereço conhecido, FPS.",
                     _s(arquivo=_str("caminho do log", True), repo=REPO), cli.a_log, {"enderecos": False}),
}


def _args(nome, dados):
    padroes = FERRAMENTAS[nome][3]
    ns = argparse.Namespace(json=True, repo=None, **padroes)
    for k, v in (dados or {}).items():
        setattr(ns, k, v)
    return ns


def chamar(nome, argumentos):
    if nome not in FERRAMENTAS:
        raise LdrErro(f"ferramenta desconhecida: {nome}")
    cfg = config.carregar()
    return FERRAMENTAS[nome][2](cfg, _args(nome, argumentos))


def responder(msg):
    """Uma mensagem JSON-RPC -> a resposta (ou None para notificações)."""
    metodo, id_ = msg.get("method"), msg.get("id")
    if id_ is None:
        return None
    if metodo == "initialize":
        pedido = (msg.get("params") or {}).get("protocolVersion") or PROTOCOLO
        res = {"protocolVersion": pedido, "capabilities": {"tools": {"listChanged": False}},
               "serverInfo": {"name": "ldr", "version": VERSION},
               "instructions": "Ferramentas do LDR CLI para melhorar o Donnie com segurança. Comece por `contexto`."}
    elif metodo == "ping":
        res = {}
    elif metodo == "tools/list":
        res = {"tools": [{"name": n, "description": d, "inputSchema": s} for n, (d, s, _, _) in FERRAMENTAS.items()]}
    elif metodo == "tools/call":
        p = msg.get("params") or {}
        try:
            dados = chamar(p.get("name"), p.get("arguments") or {})
            res = {"content": [{"type": "text", "text": json.dumps(dados, ensure_ascii=False, default=str)}], "isError": False}
        except LdrErro as e:
            res = {"content": [{"type": "text", "text": f"erro: {e}" + (f" ({e.dica})" if e.dica else "")}], "isError": True}
        except Exception as e:  # noqa: BLE001 - a ferramenta falhou, o servidor segue
            res = {"content": [{"type": "text", "text": f"erro interno: {e}\n{traceback.format_exc()[-1500:]}"}], "isError": True}
    else:
        return {"jsonrpc": "2.0", "id": id_, "error": {"code": -32601, "message": f"método desconhecido: {metodo}"}}
    return {"jsonrpc": "2.0", "id": id_, "result": res}


def servir(entrada=None, saida=None):
    entrada = entrada or sys.stdin
    saida = saida or sys.stdout
    for linha in entrada:
        linha = linha.strip()
        if not linha:
            continue
        try:
            msg = json.loads(linha)
        except ValueError:
            saida.write(json.dumps({"jsonrpc": "2.0", "id": None, "error": {"code": -32700, "message": "JSON inválido"}}) + "\n")
            saida.flush()
            continue
        for m in msg if isinstance(msg, list) else [msg]:
            r = responder(m)
            if r is not None:
                saida.write(json.dumps(r, ensure_ascii=False) + "\n")
                saida.flush()
    return 0
