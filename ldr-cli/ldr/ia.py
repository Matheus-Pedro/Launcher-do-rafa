"""ldr ia: a estratégia da comunidade ("dá as pastas para a IA e ela adapta o port à sua máquina"), do jeito seguro.

O que a comunidade faz à mão — abrir o PASTAS, copiar os caminhos, explicar o problema para o agente — o LDR monta
sozinho, com mais do que os caminhos: a máquina (classe, o que a placa tem), as versões, a última partida e o log, o
que o painel já sabe dessa placa e, principalmente, as REGRAS para a IA mexer sem perder nada na próxima atualização:

  ajuste de configuração  → ldr perfil set   (fica fora da pasta do Donnie; vai em toda partida)
  mudança no código       → checkout + ramo, ldr instalar --local, ldr patch salvar   (reaplica na versão nova)

Funciona com qualquer agente que lê AGENTS.md e fala MCP: opencode, Claude Code, Codex, Cursor, Gemini CLI...

  ldr ia preparar    escreve AGENTS.md (+ CLAUDE.md, opencode.json, .mcp.json) numa pasta de trabalho
  ldr ia contexto    o mesmo briefing na tela (ou --copiar), para colar num chat
  ldr ia guia        o passo a passo
"""

import json
import sys
from pathlib import Path

from ldr import VERSION, config, instalar, logs, pastas, patch, pc, perfil, sistema
from ldr.util import LdrErro, iso

INICIO, FIM = "<!-- ldr:inicio (gerado pelo ldr ia preparar: o que estiver fora destas marcas é seu) -->", "<!-- ldr:fim -->"

REGRAS = """\
## Regras para mexer sem perder nada

1. **Não edite arquivos dentro das pastas marcadas "atualização sobrescreve"** (as versões instaladas pelo LDR e o
   `donnie`/`donnie-amd` do launcher). A próxima atualização escreve por cima e o trabalho some.
2. **Ajuste de configuração (chaves `DONNIE_*`)** vai no perfil deste PC, que nenhuma atualização apaga:
   `ldr perfil set DONNIE_X=valor --motivo "por quê"`. As opções do menu F1: `ldr perfil opcoes`; todas as chaves
   do código: `ldr chaves listar` (precisa do checkout). Desfazer: `ldr perfil tirar DONNIE_X`.
3. **Uma mudança por vez**, e meça cada uma: `ldr jogar` abre o jogo, mede FPS e quedas e guarda a partida;
   `ldr sessoes` compara. Mudou duas coisas e melhorou? Não dá para saber qual foi.
4. **Mudança no código**: num checkout do Donnie (`git clone https://github.com/RParagon/Donnie`), num ramo próprio.
   Compile (`cargo build --release`), instale lado a lado (`ldr instalar --local <pasta do build>`) e guarde a
   mudança: `ldr patch salvar <nome>`. Saiu versão nova: `ldr patch checar <nome>` e `ldr patch aplicar <nome>`.
5. **Saves**: nunca apague nem mova a pasta `data` do Donnie. O LDR copia os saves antes de cada partida.
6. **Medição**: não mexa no jeito de registrar quedas e FPS (crash.rs, logging.rs) junto com outra mudança: os
   números de antes e de depois deixam de ser comparáveis.
7. **Segurança**: não desligue antivírus nem proteções do Windows, não baixe executáveis de fora do GitHub do port,
   não rode scripts que pedem administrador sem explicar, e não peça nem guarde senhas ou tokens.
8. **Diga o que foi testado de verdade**: "compilou" não é "rodou o jogo"; "abriu" não é "jogou 10 minutos".
"""

FERRAMENTAS_MCP = """\
## Ferramentas (servidor MCP `ldr`, já configurado nesta pasta)

`pc_perfil`, `pastas`, `perfil_mostrar`, `perfil_opcoes`, `perfil_definir`, `perfil_tirar`, `compat`, `sessoes`,
`log_analisar`, `patch_listar`, `patch_checar`, `chaves_listar`, `painel_versoes`, `avaliar`, `contexto`.
Sem MCP, os mesmos comandos no terminal: `ldr <comando> --json`.
"""


def comando_ldr():
    """Como abrir o ldr de fora (para o MCP do agente): o ldr.exe, ou o Python + o ldr_exe.py do código."""
    if getattr(sys, "frozen", False):
        return [sys.executable]
    raiz = Path(__file__).resolve().parents[1]
    return [sys.executable, str(raiz / "ldr_exe.py")]


def _ultima_partida():
    hs = []
    try:
        from ldr import jogar

        hs = jogar.historico()
    except Exception:
        pass
    s = hs[-1] if hs else None
    log = logs.mais_novo(sistema.donnie_home() / "logs")
    analise = None
    if log:
        try:
            analise = logs.analisar(logs.ler(log))
        except (OSError, LdrErro):
            analise = None
    return s, log, analise


def briefing(cfg, repo=None, online=True):
    """O AGENTS.md: tudo o que a IA precisa saber desta máquina e de como mexer com segurança."""
    hw = pc.perfil()
    pl = hw["placa"]
    sim_nao = lambda v: "sim" if v else "não" if v is False else "?"
    l = [f"# Donnie neste PC: briefing para a IA", "",
         f"> Gerado pelo LDR CLI {VERSION} em {iso()}. Gere de novo com `ldr ia preparar` (a máquina, as versões e a",
         "> última partida mudam). Fonte: o próprio PC e o painel público do Launcher do Rafa.", "",
         "O jogo é o GTA VI do Xbox rodando no PC pelo **Donnie**, um port (camada de compatibilidade) feito pela",
         "comunidade, aberto pelo Launcher do Rafa ou pelo `ldr`. Seu trabalho: adaptar o Donnie a ESTA máquina,",
         "explicar o que mudou, medir, e não perder nada na próxima atualização.", "",
         "## A máquina", "",
         f"- Placa: **{hw['gpu'] or 'não detectada'}** ({pl['rotulo']}), {hw.get('vram_gb') or '?'} GB",
         f"- Classe do PC: `{hw['classe']}` (placa-família-memória-RAM: compare só com PCs da mesma classe)",
         f"- Mesh shaders: {sim_nao(pl['mesh'])} · DLSS: {sim_nao(pl['dlss'])} · geração de quadros DLSS: "
         f"{sim_nao(pl['fg'])} · ray tracing: {sim_nao(pl['rt'])}",
         f"- Driver: {hw.get('driver') or '?'} · tela: "
         + (f"{hw['tela']} {hw.get('hz') or '?'} Hz" if hw.get("tela") else "?"),
         f"- RAM: {hw.get('ram_gb') or '?'} GB · processador: {hw.get('cpu') or '?'}",
         f"- Sistema: {hw.get('so')}"]
    if hw.get("outras_placas"):
        l.append(f"- Outras placas: {', '.join(hw['outras_placas'])} (o jogo deve usar a principal)")
    if hw["conselhos"]:
        l += ["", "O que já se sabe para esta máquina:"] + [f"- {c}" for c in hw["conselhos"]]
    l += ["", "## O que está instalado", ""]
    inst = instalar.instaladas()
    if inst:
        for v in inst:
            l.append(f"- Donnie {v['placa'].upper()} {v['versao']} ({v.get('canal')})" + (" **em uso**" if v["em_uso"] else "")
                     + f": `{v['pasta']}`")
    else:
        l.append("- Nenhuma versão instalada pelo LDR ainda (`ldr instalar`). O launcher pode ter a dele (veja as pastas).")
    p = perfil.ativo(cfg)
    if p["chaves"]:
        l += ["", f"Perfil deste PC (`{p['nome']}`, vai em toda partida do `ldr jogar`):"]
        l += [f"- `{k}={v}`" + (f" ({p['motivos'][k]})" if (p.get("motivos") or {}).get(k) else "") for k, v in sorted(p["chaves"].items())]
    else:
        l += ["", f"Perfil deste PC (`{p['nome']}`): vazio, o Donnie roda como vem."]
    f1 = perfil.settings_f1()
    if f1:
        l += ["", "Escolhas do menu F1 (donnie-settings.txt, valem em toda partida):"] + [f"- `{k}={v}`" for k, v in sorted(f1.items())]
    pts = patch.listar()
    if pts:
        l += ["", "Patches guardados (mudanças no código, `ldr patch`):"]
        l += [f"- `{x['nome']}` sobre {x['base']}: {x['arquivos']} arquivos (+{x['mais']} -{x['menos']}) {x['descricao']}" for x in pts]
    s, log, analise = _ultima_partida()
    l += ["", "## A última partida", ""]
    if s:
        l.append(f"- {s.get('quando')}: Donnie {s.get('versao')}, **{s.get('resultado')}**, {round(s.get('minutos') or 0)} min"
                 + (f", FPS {s['fps_avg']} (mínimo {s.get('fps_low')})" if s.get("fps_avg") else ""))
        if s.get("queda"):
            l.append(f"- Erro: `{s['queda'][:300]}`")
    if log:
        l.append(f"- Log mais novo: `{log}`" + (f" ({analise['resultado']})" if analise else ""))
        if analise and analise.get("queda") and (not s or analise.get("queda") != s.get("queda")):
            l.append(f"- Linha da queda nesse log: `{analise['queda'][:300]}`")
    if not s and not log:
        l.append("- Nenhuma partida ainda. Peça ao dono do PC para jogar uma com `ldr jogar` e conte o que aconteceu.")
    if online and not hw["gpu"]:
        l += ["", "## Como esta placa roda", "", "- A placa não foi detectada aqui; no Windows, `ldr compat` mostra os números do painel."]
    elif online:
        try:
            from ldr import compat

            c = compat.consultar(cfg, hw["gpu"] or None)
            l += ["", f"## Como esta placa roda (painel público, {c['gpu']})", ""]
            for x in c["ports"][:8]:
                l.append(f"- {x['nome']}: {x['pcs']} PCs, abre em {round((x['abre'] or 0) * 100)}%, caiu em "
                         f"{round(x['quedas'] * 100)}% das partidas, FPS {x['fps'] or '-'}")
            if c.get("melhor_versao"):
                l.append(f"- Donnie que menos falhou nessa placa: {c['melhor_versao']}")
            cf = c.get("config") or {}
            if cf.get("settings"):
                l.append(f"- Configuração que mais rendeu nesses PCs: {cf.get('label')} ({cf.get('fps')} FPS, {cf.get('pcs')} PCs): "
                         + ", ".join(f"`{k}={v}`" for k, v in cf["settings"].items()))
        except (LdrErro, OSError, KeyError, TypeError):
            l += ["", "## Como esta placa roda", "", "- Sem conexão com o painel agora (`ldr compat` mostra quando houver)."]
    l += ["", pastas.bloco(pastas.listar(cfg, repo), nivel=2), "", REGRAS,
          FERRAMENTAS_MCP,
          "## Quando funcionar", "",
          "- Exporte o perfil para quem tem uma máquina parecida: `ldr perfil exportar > perfil.json` (leva a classe do PC).",
          "- Mudança no código que ajuda mais gente: abra um PR no RParagon/Donnie com o patch e o antes/depois medido;",
          "  os devs testam como experimento A/B entre testers de várias placas antes de virar padrão."]
    return "\n".join(l) + "\n"


def _gerenciado(arquivo, conteudo):
    """Escreve só entre as marcas do LDR (o resto do arquivo, que a pessoa ou a IA escreveu, fica)."""
    novo = f"{INICIO}\n{conteudo.rstrip()}\n{FIM}\n"
    if arquivo.exists():
        atual = arquivo.read_text(encoding="utf-8")
        if INICIO in atual and FIM in atual:
            antes, resto = atual.split(INICIO, 1)
            depois = resto.split(FIM, 1)[1]
            novo = antes + novo.rstrip("\n") + depois if depois.strip() else antes + novo
        else:
            novo = novo + "\n" + atual
    arquivo.write_text(novo, encoding="utf-8")


def _juntar_json(arquivo, caminho, valor):
    """Põe valor em arquivo[caminho...] sem apagar o resto (opencode.json, .mcp.json)."""
    d = {}
    if arquivo.exists():
        try:
            d = json.loads(arquivo.read_text(encoding="utf-8"))
        except ValueError as e:
            raise LdrErro(f"{arquivo} não é um JSON válido ({e}); conserte ou apague") from e
    alvo = d
    for k in caminho[:-1]:
        alvo = alvo.setdefault(k, {})
    alvo[caminho[-1]] = valor
    arquivo.write_text(json.dumps(d, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def preparar(cfg, destino=None, agente="todos", repo=None, online=True):
    destino = Path(destino) if destino else (Path(repo) if repo else config.home() / "ia")
    destino.mkdir(parents=True, exist_ok=True)
    cmd = comando_ldr() + ["mcp"]
    feitos = []
    agents = destino / "AGENTS.md"
    _gerenciado(agents, briefing(cfg, repo, online))
    feitos.append(str(agents))
    if agente in ("todos", "opencode"):
        f = destino / "opencode.json"
        if not f.exists():
            _juntar_json(f, ["$schema"], "https://opencode.ai/config.json")
        _juntar_json(f, ["mcp", "ldr"], {"type": "local", "command": cmd, "enabled": True})
        feitos.append(str(f))
    if agente in ("todos", "claude"):
        f = destino / ".mcp.json"
        _juntar_json(f, ["mcpServers", "ldr"], {"command": cmd[0], "args": cmd[1:]})
        feitos.append(str(f))
        c = destino / "CLAUDE.md"
        if not c.exists():
            c.write_text("@AGENTS.md\n", encoding="utf-8")
            feitos.append(str(c))
    return {"pasta": str(destino), "arquivos": feitos, "mcp": cmd, "agente": agente,
            "abrir": {"opencode": f'cd "{destino}" && opencode', "claude": f'cd "{destino}" && claude',
                      "outro": f'abra o agente em "{destino}" (ele lê o AGENTS.md); MCP: {" ".join(cmd)}'}}


GUIA = [
    ("Instale um agente de código", "opencode, Claude Code, Codex, Gemini CLI, Cursor... qualquer um que leia AGENTS.md.\n"
                                    "Teste com uma coisa simples antes (\"liste os arquivos desta pasta\")."),
    ("Escolha e instale o port", "No launcher: placa nova (RTX, RX 6000+) tem vários ports; placa sem mesh shaders\n"
                                 "(GTX 10, RX 400/500/5000) vai no Old Wolf. Pré-carregue os shaders.\n"
                                 "Para o Donnie: ldr inicio --instalar (ldr pc diz o que a sua placa tem)."),
    ("Prepare a pasta da IA", "ldr ia preparar  → escreve o AGENTS.md com a sua máquina, as PASTAS, a última partida,\n"
                              "o que o painel sabe da sua placa e as regras; e liga o MCP do ldr no agente."),
    ("Abra o agente nessa pasta e explique o problema", "\"cai depois de 5 minutos\", \"FPS baixo na cidade\", \"tela preta\".\n"
                                                         "Ela lê os logs, propõe UMA mudança por vez e mede com ldr jogar."),
    ("As mudanças ficam protegidas", "Configuração → ldr perfil (fora da pasta do Donnie).\n"
                                     "Código → ldr patch salvar (reaplica na versão nova com ldr patch aplicar)."),
    ("Funcionou? Passe adiante", "ldr perfil exportar > perfil.json (com a classe do PC) para quem tem placa parecida;\n"
                                 "ldr compat mostra quem roda o quê na sua placa."),
]

CUIDADOS = [
    "Extensões que prometem \"tokens de graça\" passam o seu código e o que a IA lê no seu PC por servidores de terceiros "
    "que você não conhece. Use só com o que você toparia tornar público, e leia os termos do provedor.",
    "Pacotes de skills (como o \"superpowers\") são instruções de fluxo de trabalho para o agente, não dão privilégio "
    "nenhum. Não rode o agente como administrador nem com aprovação automática de comandos.",
    "A IA erra com confiança: peça para ela mostrar a mudança antes, guarde com ldr perfil/ldr patch e meça com ldr jogar.",
]


def texto_preparar(d):
    from ldr import ui

    out = [ui.secao("pasta da IA pronta", sub=d["pasta"])]
    out += ["  " + ui.ok(a) for a in d["arquivos"]]
    out.append("")
    out.append(ui.caixa([ui.kv([("opencode", d["abrir"]["opencode"]), ("Claude Code", d["abrir"]["claude"]),
                                ("outro agente", d["abrir"]["outro"])], recuo=0),
                         "", ui.fraco("diga o problema (\"cai depois de 5 min\", \"FPS baixo\") e peça uma mudança por vez")],
                        titulo="abra o agente", cor="laranja"))
    out.append(ui.fraco("  o AGENTS.md tem a máquina, as pastas, a última partida e as regras para não perder nada."))
    out.append(ui.fraco("  gere de novo depois de jogar ou atualizar: ldr ia preparar"))
    return "\n".join(out)


def texto_guia(_d=None):
    from ldr import ui

    out = [ui.secao("a IA adaptando o Donnie à SUA máquina, sem perder nada"), "", ui.passos(GUIA), "",
           ui.caixa([ui.aviso(c) for c in CUIDADOS], titulo="cuidados", cor="amarelo"), "",
           ui.rodape("ldr ia preparar", "ldr ia contexto --copiar", "ldr pc", "ldr pastas")]
    return "\n".join(out)
