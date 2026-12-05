"""A tela inicial (`ldr` sozinho): o logo, o estado deste PC e do Donnie, e o menu (setas, número ou Esc).

Num terminal de verdade abre o menu; num pipe ou num agente mostra o estado e os comandos por grupo (sem esperar
tecla nenhuma). Tudo aqui é local e rápido: nada de rede antes do menu aparecer.
"""

from ldr import VERSION, instalar, patch, pc, perfil, sistema, ui, windows

GRUPOS = [
    ("começar", "rosa", [
        ("windows", "ldr em qualquer terminal e \"Abrir o LDR aqui\" no botão direito"),
        ("inicio", "primeira vez: acha o jogo e a placa, escolhe tester ou dev"),
        ("doutor", "confere PC, jogo, instalação e conexão"),
        ("pc", "o hardware e a classe deste PC (o que a placa tem)"),
    ]),
    ("jogar e testar", "laranja", [
        ("instalar", "uma versão do Donnie lado a lado (não mexe na do launcher)"),
        ("atualizar", "a mais nova do seu canal (estável ou teste)"),
        ("jogar", "abre o jogo e mede; fechou para configurar? Enter reabre igual"),
        ("repetir", "a última partida de novo (mesma versão, lado e chaves)"),
        ("sessoes", "as partidas medidas neste PC"),
        ("log", "lê o log de uma partida: queda, endereço, FPS"),
    ]),
    ("cada PC é um PC", "roxo", [
        ("perfil", "os ajustes DESTE PC (atualização não apaga)"),
        ("compat", "como cada port e versão rodam na sua placa"),
        ("pastas", "todos os caminhos, para colar na IA"),
    ]),
    ("IA", "ciano", [
        ("ia preparar", "AGENTS.md + MCP para opencode, Claude Code e outros"),
        ("ia contexto", "o briefing da máquina para colar num chat"),
        ("ia guia", "o passo a passo seguro"),
    ]),
    ("dev", "azul", [
        ("patch", "guarda as suas mudanças no código e reaplica na versão nova"),
        ("instalar --local", "instala um donnie.exe que você compilou"),
        ("experimento", "testes A/B às cegas entre testers"),
        ("avaliar", "veredito de uma versão nos mesmos PCs"),
        ("release checar", "as travas antes de publicar"),
        ("chaves", "as chaves DONNIE_* e o padrão de cada uma"),
        ("painel", "versões, erros, placas e testes do painel"),
        ("forks", "o que a comunidade do VIctory anda fazendo"),
        ("forks gtahub", "o git.gtahub.st: o que saiu do GitHub (DMCA) continua lá"),
        ("contexto", "a página que um agente lê antes de mexer"),
        ("mcp", "servidor MCP com as ferramentas do LDR"),
    ]),
]


def estado(cfg):
    """O que a tela mostra (rápido e sem rede)."""
    pl = sistema.placa_principal() if sistema.WINDOWS else {"nome": "", "vram_gb": None}
    ram = sistema.ram_gb()
    placa = pc.entender_placa(pl["nome"])
    versoes = {}
    for p in ("nvidia", "amd"):
        v, _ = instalar.atual(p)
        if v:
            info = instalar.info_versao(p, v) or {}
            versoes[p] = {"versao": v, "canal": info.get("canal")}
    try:
        ch = perfil.chaves_ativas(cfg)
    except Exception:
        ch = {}
    try:
        pts = patch.listar()
    except Exception:
        pts = []
    from ldr import jogar

    hs = jogar.historico()
    ult = hs[-1] if hs else None
    return {"gpu": pl["nome"], "familia": placa["rotulo"] if pl["nome"] else None, "vram": pl.get("vram_gb"), "ram": ram,
            "classe": pc.classe(pl["nome"], pl.get("vram_gb"), ram) if pl["nome"] else None, "versoes": versoes,
            "perfil": cfg.get("perfil"), "perfil_chaves": len(ch), "patches": len(pts), "papel": cfg.get("papel"),
            "canal": cfg.get("canal"), "jogo": bool(sistema.achar_jogo(cfg)), "jogo_aqui": bool(sistema.jogo_aqui()),
            "integrado": windows.integrado(), "partidas": len(hs),
            "nao_enviadas": sum(1 for h in hs if h.get("exp") and not h.get("enviado")),
            "ultima": {k: ult.get(k) for k in ("quando", "versao", "resultado", "minutos", "fps_avg")} if ult else None,
            "fps": [h.get("fps_avg") for h in hs[-20:]]}


def painel_estado(e):
    marca = lambda okv: ui.pinta(ui.sim("cheio"), "verde") if okv else ui.pinta(ui.sim("vazio"), "amarelo")
    pc_l = [
        f"{marca(e['gpu'])} {ui.negrito(e['gpu'] or ('placa: rode no Windows' if not sistema.WINDOWS else 'placa não detectada'))}",
        ui.fraco(f"  {e['familia'] or '-'}") if e["familia"] else ui.fraco("  ldr pc"),
        ui.kv([("memória", f"{e['vram']:g} GB placa · {e['ram']:g} GB RAM" if e.get("vram") and e.get("ram")
                else f"{e['ram']:g} GB RAM" if e.get("ram") else None),
               ("classe", ui.pinta(e["classe"], "roxo") if e["classe"] else None)], recuo=2),
    ]
    don = []
    if e["versoes"]:
        for p, v in e["versoes"].items():
            don.append(f"{marca(True)} Donnie {p.upper()} {ui.negrito(v['versao'])} {ui.selo(v['canal'] or '-')}")
    else:
        don.append(f"{marca(False)} nenhum Donnie pelo LDR " + ui.fraco("(ldr instalar)"))
    don.append(f"{marca(e['jogo'])} jogo " + ("nesta pasta" if e.get("jogo_aqui") else "achado" if e["jogo"]
                                             else ui.pinta("não achado: abra o ldr na pasta do jogo", "amarelo")))
    don.append(ui.kv([("perfil", f"{e['perfil']} ({e['perfil_chaves']} ajustes)"),
                      ("patches", e["patches"] or None),
                      ("partidas", f"{e['partidas']}" + (f"  {ui.sparkline(e['fps'])}" if any(e["fps"]) else "")
                       + (ui.pinta(f"  {e['nao_enviadas']} por enviar", "amarelo") if e["nao_enviadas"] else ""))], recuo=2))
    W = ui.largura_terminal()
    if W >= 84:  # lado a lado, crescendo com a janela até 120 colunas
        total = min(W, 120) - 2 - 8  # o espaço entre as duas e as bordas
        la = max(34, total * 46 // 100)
        a = ui.caixa(pc_l, titulo="este PC", cor="roxo", largura_=la)
        b = ui.caixa(don, titulo=f"Donnie · {e['papel']}", cor="rosa", largura_=total - la)
        return ui.colunas([a, b], 2)
    # estreito: uma embaixo da outra, as duas da mesma largura
    lw = min(W - 6, 64)
    return ui.caixa(pc_l, titulo="este PC", cor="roxo", largura_=lw) + "\n" + \
        ui.caixa(don, titulo=f"Donnie · {e['papel']}", cor="rosa", largura_=lw)


def opcoes_menu(papel, integrado=True):
    base = ([] if integrado else [("Colocar o LDR no Windows", "ldr em qualquer terminal + botão direito na pasta do jogo",
                                   ["windows"])]) + [("Jogar", "abre o Donnie e mede; Enter reabre depois de configurar", ["jogar"]),
            ("Testar às cegas", "um experimento A/B (o LDR sorteia o lado)", ["jogar", "--auto"]),
            ("Atualizar o Donnie", "a mais nova do seu canal", ["atualizar"]),
            ("Meu PC", "hardware, classe e o que a placa tem", ["pc"]),
            ("Compatibilidade", "como cada port roda na sua placa", ["compat"]),
            ("Perfil deste PC", "ajustes que a atualização não apaga", ["perfil"]),
            ("Preparar a IA", "AGENTS.md + MCP (opencode, Claude Code...)", ["ia", "preparar"]),
            ("Pastas", "os caminhos, para colar na IA", ["pastas"]),
            ("Partidas", "o que foi medido neste PC", ["sessoes"]),
            ("Doutor", "confere tudo", ["doutor"])]
    dev = [None,
           ("Patches", "as suas mudanças no código", ["patch", "listar"]),
           ("Checar a release", "as travas antes de publicar", ["release", "checar"]),
           ("Experimentos", "os testes A/B", ["experimento", "listar"]),
           ("Versões no painel", "PCs, quedas, 10 min+, FPS", ["painel", "versoes"]),
           ("Novidades dos forks", "o que a comunidade fez", ["forks", "novidades"])]
    return base + (dev if papel == "dev" else []) + [None, ("Guia da IA", "o passo a passo seguro", ["ia", "guia"]),
                                                     ("Sair", "", None)]


def ajuda_texto():
    out = []
    for nome, cor, cmds in GRUPOS:
        out.append(ui.secao(nome, cor))
        w = max(len(c) for c, _ in cmds)
        out += [f"  {ui.pinta('ldr', 'cinza')} {ui.pinta(c.ljust(w), cor, negrito=True)}  {d}" for c, d in cmds]
        out.append("")
    out.append(ui.rodape("ldr <comando> -h (detalhes)", "--json (saída para agentes)", "ldr (menu)"))
    return "\n".join(out)


def mostrar(cfg, executar):
    """executar(argv) roda um comando do ldr (o main) e devolve o código."""
    e = estado(cfg)
    if not ui.interativo():
        print(ui.logo(VERSION))
        print()
        print(painel_estado(e))
        print()
        print(ajuda_texto())
        return 0
    inicial = 0
    while True:
        def cabecalho():
            print(ui.logo(VERSION))
            print()
            print(painel_estado(e))
            print()

        ui.limpar_tela()
        cabecalho()
        ops = opcoes_menu(cfg.get("papel"), e.get("integrado", True))
        i = ui.menu([(o[0], o[1]) if o else None for o in ops], inicial=inicial, cabecalho=cabecalho)
        if i is None or ops[i][2] is None:
            print(ui.fraco("  até mais!"))
            return 0
        inicial = i
        print()
        try:
            executar(ops[i][2])
        except KeyboardInterrupt:
            pass
        print()
        try:
            input(ui.fraco("  Enter volta ao menu "))
        except (EOFError, KeyboardInterrupt):
            return 0
        from ldr import config

        cfg = config.carregar()
        e = estado(cfg)
