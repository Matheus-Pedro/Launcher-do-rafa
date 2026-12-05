"""Monta o manual do LDR (HTML com a identidade do Launcher do Rafa) a partir das telas capturadas em ANSI.

Refazer o PDF (a cada versão do LDR):
    python ldr-cli/docs/manual/captura.py      # as telas, com um PC de exemplo (RTX 3060, 16 GB)
    python ldr-cli/docs/manual/build.py        # manual.html
    node ldr-cli/docs/manual/pdf.js            # ldr-cli/docs/manual-ldr.pdf (precisa do Playwright com o Chromium)
"""
import html
import re
import sys
from pathlib import Path

AQUI = Path(__file__).parent
ASSETS = AQUI.parents[2] / "LauncherDoRafa" / "Assets"  # a marca do launcher (logo, banner, ícone)
sys.path.insert(0, str(AQUI.parents[1]))
from ldr import VERSION  # noqa: E402

VERSAO = sys.argv[1] if len(sys.argv) > 1 else VERSION


def ansi(nome, linhas=None, corte=None):
    t = (AQUI / "telas" / f"{nome}.ans").read_text()
    t = t.rstrip("\n")
    ls = t.split("\n")
    if linhas:
        ls = [ls[i] for i in linhas if i < len(ls)]
    if corte:
        ls = ls[:corte]
    t = "\n".join(ls)
    out, st, pos = [], {}, 0

    def span(txt):
        css = []
        if "fg" in st:
            css.append(f"color:{st['fg']}")
        if "bg" in st:
            css.append(f"background:{st['bg']}")
        if st.get("b"):
            css.append("font-weight:700")
        if st.get("d"):
            css.append("opacity:.6")
        e = html.escape(txt)
        return f'<span style="{";".join(css)}">{e}</span>' if css else e

    for m in re.finditer(r"\x1b\[([0-9;?]*)([A-Za-z])", t):
        out.append(span(t[pos:m.start()]))
        pos = m.end()
        if m[2] != "m":
            continue
        ps = [int(x) for x in m[1].split(";") if x.isdigit()] or [0]
        i = 0
        while i < len(ps):
            p = ps[i]
            if p == 0:
                st.clear()
            elif p == 1:
                st["b"] = 1
            elif p == 2:
                st["d"] = 1
            elif p == 22:
                st.pop("b", None); st.pop("d", None)
            elif p == 39:
                st.pop("fg", None)
            elif p == 49:
                st.pop("bg", None)
            elif p in (38, 48) and i + 4 < len(ps) and ps[i + 1] == 2:
                st["fg" if p == 38 else "bg"] = f"rgb({ps[i+2]},{ps[i+3]},{ps[i+4]})"
                i += 4
            elif p in (38, 48) and i + 2 < len(ps) and ps[i + 1] == 5:
                i += 2
            i += 1
    out.append(span(t[pos:]))
    return "".join(out)


def term(nome, titulo="Terminal", linhas=None, corte=None, tam=None):
    estilo = f' style="font-size:{tam}pt"' if tam else ""
    return f'''<div class="term"><div class="term-bar"><i></i><i></i><i></i><span>{titulo}</span></div>
<pre{estilo}>{ansi(nome, linhas, corte)}</pre></div>'''


def cmd(c, d=""):
    return f'<tr><td><code>{html.escape(c)}</code></td><td>{d}</td></tr>'


def passo(n, t, d):
    return f'<div class="passo"><div class="num">{n}</div><div><h4>{t}</h4><p>{d}</p></div></div>'


def menu_ctx():
    itens = [("Exibir", "", False), ("Classificar por", "", False), ("Atualizar", "", False), ("—", "", False),
             ("Abrir no Terminal", "", False), ("Abrir o LDR aqui", "LDR", True), ("—", "", False),
             ("Novo", "", False), ("Propriedades", "", False)]
    li = []
    for t, ic, hl in itens:
        if t == "—":
            li.append('<div class="ctx-sep"></div>')
        else:
            icone = f'<img src="{ASSETS / "icon.png"}">' if ic else '<b></b>'
            li.append(f'<div class="ctx-item{" hl" if hl else ""}">{icone}{t}</div>')
    return f'''<div class="ctx-wrap"><div class="pasta"><div class="pasta-bar">📁 D:\\Jogos\\GTA VI</div>
<div class="pasta-files"><div>🎮 game_scarlett_master.exe</div><div>📄 …</div></div></div>
<div class="ctx">{"".join(li)}</div><div class="cursor">↖</div></div>'''


CSS = f"""
@page {{ size: A4; margin: 0; }}
* {{ box-sizing: border-box; }}
html, body {{ margin: 0; padding: 0; }}
body {{ font-family: 'Inter', sans-serif; color: #ECE7F6; background: #0B0912; font-size: 10.2pt; line-height: 1.5;
       -webkit-print-color-adjust: exact; print-color-adjust: exact; }}
.pagina {{ width: 210mm; height: 297mm; position: relative; overflow: hidden; page-break-after: always;
          padding: 20mm 17mm 18mm; background: radial-gradient(120% 60% at 100% 0%, #241433 0%, #0B0912 55%); }}
.pagina:last-child {{ page-break-after: auto; }}
.topo {{ position: absolute; top: 9mm; left: 17mm; right: 17mm; display: flex; justify-content: space-between;
        align-items: center; font-size: 7.5pt; color: #8E86A3; letter-spacing: .12em; text-transform: uppercase; }}
.topo img {{ height: 6.5mm; }}
.rodape {{ position: absolute; bottom: 8mm; left: 17mm; right: 17mm; display: flex; justify-content: space-between;
          font-size: 7.5pt; color: #6F6884; }}
.rodape .n {{ color: #FF7AA2; font-weight: 700; }}
.faixa {{ position: absolute; left: 0; right: 0; bottom: 0; height: 2.2mm;
         background: linear-gradient(90deg, #8A5CFF, #FF2A6D 35%, #FF8A3D 70%, #FFD166); }}
h1 {{ font-family: 'Inter Display', 'Inter'; font-weight: 800; font-size: 25pt; line-height: 1.1; margin: 6mm 0 2mm;
     letter-spacing: -.01em; }}
h1 .grad, .grad {{ background: linear-gradient(90deg, #FF2A6D, #FF7AA2 45%, #FFD166); -webkit-background-clip: text;
                  background-clip: text; color: transparent; }}
.olho {{ font-size: 8pt; font-weight: 700; letter-spacing: .18em; text-transform: uppercase; color: #FF7AA2; }}
.lead {{ font-size: 11.5pt; color: #C9C1DB; margin: 0 0 6mm; max-width: 160mm; }}
h2 {{ font-size: 13.5pt; margin: 6mm 0 2.5mm; font-weight: 750; color: #fff; }}
h2::before {{ content: ''; display: inline-block; width: 3mm; height: 3mm; border-radius: 1mm; margin-right: 2.4mm;
             background: linear-gradient(135deg, #FF2A6D, #FFD166); vertical-align: 0; }}
h3 {{ font-size: 11pt; margin: 4mm 0 1.5mm; color: #FFD166; }}
h4 {{ margin: 0 0 .8mm; font-size: 10.5pt; color: #fff; }}
p {{ margin: 0 0 2.5mm; }}
code {{ font-family: 'JetBrains Mono', monospace; font-size: 8.8pt; color: #FFD166; background: #1E1729;
       padding: .3mm 1.4mm; border-radius: 1.2mm; white-space: nowrap; }}
.term {{ background: #120E1A; border: 1px solid #2C2340; border-radius: 3mm; overflow: hidden; margin: 2mm 0 4mm;
        box-shadow: 0 4mm 10mm rgba(0,0,0,.45); }}
.term-bar {{ background: #1B1426; padding: 1.6mm 3mm; display: flex; align-items: center; gap: 1.4mm;
            font-size: 7.5pt; color: #8E86A3; }}
.term-bar i {{ width: 2.4mm; height: 2.4mm; border-radius: 50%; background: #FF2A6D; display: inline-block; }}
.term-bar i:nth-child(2) {{ background: #FFD166; }} .term-bar i:nth-child(3) {{ background: #3DDC97; }}
.term-bar span {{ margin-left: 2mm; }}
.term pre {{ margin: 0; padding: 3mm 4mm; font-family: 'JetBrains Mono', 'DejaVu Sans Mono', monospace;
            font-size: 7.3pt; line-height: 1.32; color: #E6E2EE; white-space: pre; overflow: hidden; }}
.cards {{ display: grid; grid-template-columns: repeat(3, 1fr); gap: 4mm; margin: 3mm 0 5mm; }}
.cards.dois {{ grid-template-columns: repeat(2, 1fr); }}
.card {{ background: linear-gradient(180deg, #1A1325, #140F1D); border: 1px solid #2C2340; border-radius: 3mm;
        padding: 4mm; }}
.card .ic {{ font-size: 15pt; margin-bottom: 1.5mm; }}
.card h4 {{ color: #FFD166; }}
.card p {{ font-size: 9pt; color: #C9C1DB; margin: 0; }}
.passo {{ display: flex; gap: 4mm; margin: 0 0 4mm; align-items: flex-start; }}
.num {{ flex: 0 0 9mm; height: 9mm; border-radius: 50%; display: grid; place-items: center; font-weight: 800;
       color: #0B0912; background: linear-gradient(135deg, #FF2A6D, #FFD166); font-size: 11pt; }}
.passo p {{ margin: 0; color: #C9C1DB; font-size: 9.6pt; }}
table.cmds {{ width: 100%; border-collapse: collapse; margin: 1mm 0 4mm; font-size: 9pt; }}
table.cmds td {{ padding: 1.6mm 2mm; border-bottom: 1px solid #241C33; vertical-align: top; color: #C9C1DB; }}
table.cmds td:first-child {{ width: 62mm; }}
table.cmds.mini {{ font-size: 8pt; margin: 0 0 2mm; }}
table.cmds.mini td {{ padding: 1mm 1.5mm; }}
table.cmds.mini td:first-child {{ width: 46%; }}
table.cmds.mini code {{ font-size: 7.6pt; }}
table.cmds tr:nth-child(odd) td {{ background: rgba(255,255,255,.015); }}
.aviso {{ border-left: 1.2mm solid #FFD166; background: #1C1622; padding: 3mm 4mm; border-radius: 0 2.5mm 2.5mm 0;
         margin: 3mm 0 4mm; font-size: 9.3pt; color: #DCD4EA; }}
.aviso.ok {{ border-color: #3DDC97; }} .aviso.rosa {{ border-color: #FF2A6D; }}
.aviso b {{ color: #fff; }}
.duas {{ display: grid; grid-template-columns: 1fr 1fr; gap: 6mm; }}
.kbd {{ display: inline-block; font-family: 'Inter'; font-weight: 700; font-size: 8pt; padding: .4mm 1.8mm;
       border-radius: 1.2mm; background: #2A2138; border-bottom: .6mm solid #120E1A; color: #fff; }}
.fluxo {{ display: flex; gap: 2mm; align-items: stretch; margin: 3mm 0 5mm; }}
.fluxo div {{ flex: 1; background: #17111F; border: 1px solid #2C2340; border-radius: 2.5mm; padding: 2.6mm;
             font-size: 8.2pt; color: #C9C1DB; }}
.fluxo div b {{ display: block; color: #FF7AA2; font-size: 8.8pt; margin-bottom: .6mm; }}
.fluxo .seta {{ flex: 0 0 4mm; border: 0; background: none; padding: 0; display: grid; place-items: center;
               color: #FFD166; font-size: 12pt; }}
/* menu de contexto do Windows (ilustração) */
.ctx-wrap {{ position: relative; height: 76mm; margin: 3mm 0 4mm; }}
.pasta {{ position: absolute; left: 0; top: 0; width: 120mm; height: 72mm; background: #1F1F24; border-radius: 3mm;
         border: 1px solid #34343C; overflow: hidden; }}
.pasta-bar {{ background: #2B2B31; padding: 2.4mm 4mm; font-size: 8.5pt; color: #ddd; }}
.pasta-files {{ padding: 4mm; font-size: 8.5pt; color: #cfcfd6; line-height: 2; }}
.ctx {{ position: absolute; left: 60mm; top: 15mm; width: 62mm; background: #2C2C2C; border: 1px solid #3F3F46;
       border-radius: 2.5mm; padding: 1.2mm; box-shadow: 0 5mm 12mm rgba(0,0,0,.6); font-family: 'Segoe UI', 'Inter';
       font-size: 8.6pt; color: #EDEDED; }}
.ctx-item {{ display: flex; align-items: center; gap: 2.4mm; padding: 1.5mm 2.4mm; border-radius: 1.4mm; }}
.ctx-item b {{ width: 3.6mm; }} .ctx-item img {{ width: 3.6mm; height: 3.6mm; }}
.ctx-item.hl {{ background: linear-gradient(90deg, rgba(255,42,109,.35), rgba(255,209,102,.2)); color: #fff;
               font-weight: 700; outline: 1px solid #FF7AA2; }}
.ctx-sep {{ height: 1px; background: #444; margin: 1mm 0; }}
.cursor {{ position: absolute; left: 118mm; top: 47mm; font-size: 16pt; color: #fff; }}
/* capa */
.capa {{ padding: 0; background: #0B0912; }}
.capa .arte {{ position: absolute; inset: 0 0 auto 0; height: 190mm; background: url('{ASSETS / "banner.jpg"}') center 30%/cover; }}
.capa .arte::after {{ content: ''; position: absolute; inset: 0;
                     background: linear-gradient(180deg, rgba(11,9,18,.15) 0%, rgba(11,9,18,.35) 55%, #0B0912 100%); }}
.capa .conteudo {{ position: absolute; left: 17mm; right: 17mm; bottom: 26mm; }}
.capa .logo {{ height: 17mm; margin-bottom: 9mm; }}
.capa h1 {{ font-size: 44pt; margin: 0 0 3mm; }}
.capa .sub {{ font-size: 13pt; color: #D8D0E8; max-width: 150mm; }}
.capa .selos {{ margin-top: 8mm; display: flex; gap: 3mm; }}
.selo {{ font-size: 8pt; font-weight: 700; letter-spacing: .08em; padding: 1.2mm 3mm; border-radius: 10mm;
        border: 1px solid #FF7AA2; color: #FF7AA2; text-transform: uppercase; }}
.selo.am {{ border-color: #FFD166; color: #FFD166; }} .selo.vd {{ border-color: #3DDC97; color: #3DDC97; }}
.sumario {{ list-style: none; padding: 0; margin: 3mm 0 0; counter-reset: s; columns: 2; column-gap: 8mm; }}
.sumario li {{ counter-increment: s; padding: 2mm 0; border-bottom: 1px solid #241C33; break-inside: avoid;
              display: flex; justify-content: space-between; font-size: 9.6pt; }}
.sumario li::before {{ content: counter(s, decimal-leading-zero); color: #FF7AA2; font-weight: 800; margin-right: 3mm; }}
.sumario li span {{ flex: 1; }} .sumario li em {{ color: #8E86A3; font-style: normal; }}
.contra {{ display: grid; place-items: center; text-align: center;
          background: radial-gradient(80% 50% at 50% 40%, #2A1638 0%, #0B0912 70%); }}
"""


def pagina(n, corpo, secao=""):
    return f'''<section class="pagina"><div class="topo"><img src="{ASSETS / "logo-horizontal.png"}"><span>{secao}</span></div>
{corpo}<div class="rodape"><span>LDR CLI {VERSAO} · Manual de uso</span><span class="n">{n:02d}</span></div><div class="faixa"></div></section>'''


paginas = []

# 1. capa
paginas.append(f'''<section class="pagina capa"><div class="arte"></div><div class="conteudo">
<img class="logo" src="{ASSETS / "logo-horizontal.png"}">
<div class="olho">Manual de uso · versão {VERSAO}</div>
<h1><span class="grad">LDR CLI</span></h1>
<div class="sub">O terminal do Launcher do Rafa para jogar, testar e melhorar o Donnie no seu PC, com segurança.
Para testers, devs e quem usa IA.</div>
<div class="selos"><span class="selo">Windows 10 e 11</span><span class="selo am">um arquivo só: ldr.exe</span>
<span class="selo vd">não mexe no launcher</span></div></div><div class="faixa"></div></section>''')

# 2. o que é
paginas.append(pagina(2, f'''
<div class="olho">Comece por aqui</div>
<h1>O que é o <span class="grad">LDR</span></h1>
<p class="lead">O LDR é um programa de terminal que roda o Donnie, mede cada partida (FPS, quedas, tempo jogado) e
junta esses números entre muitos PCs. Assim, cada versão nova do Donnie é testada em placas diferentes antes de chegar
ao launcher para todo mundo.</p>
<div class="cards">
<div class="card"><div class="ic">🎮</div><h4>Tester</h4><p>Instala a versão de teste ao lado da do launcher,
joga normalmente e o LDR mede a partida. Você ajuda a decidir o que entra no Donnie.</p></div>
<div class="card"><div class="ic">🛠️</div><h4>Dev</h4><p>Confere uma versão nos mesmos PCs antes de publicar, guarda as
suas mudanças no código e acompanha o que os outros ports estão fazendo.</p></div>
<div class="card"><div class="ic">🤖</div><h4>IA</h4><p>Prepara a pasta para o opencode ou o Claude Code ajustarem o
Donnie ao seu PC, sem a próxima atualização apagar o que foi feito.</p></div></div>
<h2>O que o LDR garante</h2>
<div class="cards dois">
<div class="card"><h4>A instalação do launcher fica como está</h4><p>As versões do LDR ficam numa pasta própria
(<code>%LOCALAPPDATA%\\ldr\\versoes</code>). Trocar de versão é instantâneo, e voltar também.</p></div>
<div class="card"><h4>Seus saves ficam guardados</h4><p>Antes de cada partida o LDR copia os saves. Ele guarda as 10
últimas cópias em <code>%LOCALAPPDATA%\\ldr\\saves</code>.</p></div>
<div class="card"><h4>Nada é enviado sem você deixar</h4><p>Ele pergunta uma vez. Vão a placa, a memória, a versão, o FPS e se
caiu. Nada pessoal. <code>ldr config enviar nao</code> desliga.</p></div>
<div class="card"><h4>Seus ajustes não somem</h4><p>O perfil do seu PC e as suas mudanças no código ficam fora da pasta
do Donnie. Atualização nenhuma passa por cima.</p></div></div>
<h2>Neste manual</h2>
<ul class="sumario">
<li><span>Instalar em 1 minuto</span><em>3</em></li><li><span>A tela inicial</span><em>4</em></li>
<li><span>Jogar e testar</span><em>5</em></li><li><span>Configurar, salvar, reabrir</span><em>6</em></li>
<li><span>Cada PC é um PC</span><em>7</em></li><li><span>Compatibilidade</span><em>8</em></li>
<li><span>Usando IA com segurança</span><em>9</em></li><li><span>Para devs</span><em>10</em></li>
<li><span>Problemas comuns</span><em>11</em></li><li><span>Todos os comandos</span><em>12</em></li></ul>
''', "Comece por aqui"))

# 3. instalar
paginas.append(pagina(3, f'''
<div class="olho">Instalação</div>
<h1>Instalar em <span class="grad">1 minuto</span></h1>
<p class="lead">Depois disso é só clicar com o botão direito na pasta do jogo. O LDR abre já sabendo onde o jogo está.</p>
{passo(1, "Baixe o ldr.exe", "Em <b>github.com/RParagon/Launcher-do-rafa/releases</b>, na release <code>ldr-v" + VERSAO + "</code>. É um arquivo só, sem instalador. Se o Windows avisar &quot;O Windows protegeu o computador&quot;, clique em <b>Mais informações › Executar assim mesmo</b>.")}
{passo(2, "Abra e escolha &quot;Colocar o LDR no Windows&quot;", "É a primeira opção do menu (ou digite <code>ldr windows</code>). O LDR se copia para <code>%LOCALAPPDATA%\\Programs\\LDR</code>, entra no PATH e cria o <b>Abrir o LDR aqui</b> no botão direito das pastas. Vale só para o seu usuário e não pede administrador.")}
{passo(3, "Na pasta do jogo: botão direito › Abrir o LDR aqui", "No Windows 11 a opção fica em <b>Mostrar mais opções</b>. Outra forma: botão direito › <b>Abrir no Terminal</b>, digite <code>ldr</code> e Enter.")}
{menu_ctx()}
{term("windows", "ldr windows")}
''', "Instalação"))

# 4. tela inicial
paginas.append(pagina(4, f'''
<div class="olho">O básico</div>
<h1>A <span class="grad">tela inicial</span></h1>
<p class="lead">Digite <code>ldr</code> sozinho. Aparecem o seu PC, a versão do Donnie em uso e um menu.</p>
{term("tela", "ldr")}
{term("menu", "menu")}
<div class="duas"><div>
<h3>Navegar no menu</h3>
<p><span class="kbd">↑</span> <span class="kbd">↓</span> escolhem, <span class="kbd">Enter</span> abre,
<span class="kbd">Esc</span> sai. Também dá para digitar o número da opção. Depois de cada comando,
<span class="kbd">Enter</span> volta ao menu.</p></div><div>
<h3>O que a tela mostra</h3>
<p><b>este PC</b>: placa, memória e a <b>classe</b> do PC. <b>Donnie</b>: a versão e o canal (estável ou teste),
se o jogo está nesta pasta, o seu perfil e as partidas, com um mini gráfico do FPS.</p></div></div>
<div class="aviso">Todo comando funciona direto, sem o menu: <code>ldr jogar</code>, <code>ldr pc</code>…
<code>ldr ajuda</code> lista todos, e <code>ldr &lt;comando&gt; -h</code> explica cada um.</div>
''', "O básico"))

# 5. testers
paginas.append(pagina(5, f'''
<div class="olho">Para testers</div>
<h1>Jogar e <span class="grad">testar</span></h1>
<p class="lead">O teste é às cegas: o LDR sorteia se você joga a versão de hoje (A) ou a mudança (B), sem dizer qual.
Assim ninguém é influenciado, nem você.</p>
<div class="fluxo"><div><b>1 · instalar</b>a versão de teste, ao lado da do launcher</div><div class="seta">›</div>
<div><b>2 · jogar --auto</b>o LDR escolhe o lado e abre o jogo</div><div class="seta">›</div>
<div><b>3 · jogar normal</b>uns 10 minutos ou mais valem mais</div><div class="seta">›</div>
<div><b>4 · nota</b>de 1 a 5 no fim (Enter pula)</div><div class="seta">›</div>
<div><b>5 · painel</b>junta PC a PC e decide</div></div>
<h2>Os comandos do dia a dia</h2>
<table class="cmds">
{cmd("ldr inicio --papel tester --instalar", "primeira vez: acha o jogo e a placa e instala a versão de teste")}
{cmd("ldr jogar --auto", "joga um experimento às cegas e manda o resultado")}
{cmd("ldr jogar", "joga e mede; fechou para configurar? Enter reabre igual (página 6)")}
{cmd("ldr repetir", "a última partida de novo: mesma versão, lado e chaves")}
{cmd("ldr atualizar", "a versão mais nova do seu canal")}
{cmd("ldr versoes", "as instaladas e as disponíveis")}
{cmd("ldr usar 0.2.1", "troca a versão em uso; voltar é instantâneo")}
{cmd("ldr sessoes", "as partidas medidas neste PC")}
{cmd("ldr enviar", "manda as partidas que ficaram sem internet")}
{cmd("ldr doutor", "algo errado? confere o PC, o jogo, a instalação e a conexão")}
</table>
<h2>O que vai para o painel</h2>
<p>Placa, memória, processador, Windows, versão, FPS, se caiu e a linha do erro. Um código aleatório do PC junta os
dois lados do teste (o servidor guarda só um resumo dele). Nada de nome, e-mail ou arquivo seu.</p>
<div class="aviso ok"><b>Dica:</b> a mesma partida nos dois lados vale mais que muitas partidas num lado só. Jogue
algumas vezes com <code>ldr jogar --auto</code>: o LDR alterna os lados sozinho.</div>
''', "Para testers"))

# 6. a rodada
paginas.append(pagina(6, f'''
<div class="olho">Para testers</div>
<h1>Configurar, salvar, <span class="grad">reabrir</span></h1>
<p class="lead">Testar é abrir o jogo, mexer no F1, salvar, fechar e abrir de novo. O <code>ldr jogar</code> não termina
quando o jogo fecha: ele mostra a partida e pergunta o próximo passo. A rodada inteira fica no mesmo lado do teste.</p>
{term("jogando", "enquanto o jogo roda")}
<div class="duas"><div>
<h3>Enquanto joga</h3>
<p>O terminal mostra o tempo e o FPS. <span class="kbd">M</span> marca um momento: uma travada, um bug, uma textura
preta. Escreva o que aconteceu, e a marca fica na partida com o minuto. <span class="kbd">K</span> fecha o jogo
travado, e isso conta como queda ("travou").</p></div><div>
<h3>Quando o jogo fecha</h3>
<p><span class="kbd">Enter</span> reabre igual. <span class="kbd">C</span> muda uma chave e reabre (ou digite direto
<code>DONNIE_X=valor</code>). <span class="kbd">L</span> mostra o log da partida e <span class="kbd">S</span> encerra a rodada.</p></div></div>
{term("rodada", "o jogo fechou")}
{term("rodada_fim", "no fim da rodada")}
<div class="cards">
<div class="card"><h4>Partida curta = configurando</h4><p>Se o jogo fechou normal em menos de 2 minutos, você estava
configurando. A partida fica fora do teste e não pede nota.</p></div>
<div class="card"><h4>O que mudou no F1</h4><p>Cada partida lista o que você trocou no F1. Fica fácil lembrar qual
configuração deu aquele FPS.</p></div>
<div class="card"><h4>F1 por cima do teste</h4><p>Se o F1 tem salva uma chave do experimento, ela pode passar por
cima do lado sorteado. O LDR avisa antes e tira a partida do teste.</p></div></div>
<p><code>ldr repetir</code> joga a última partida de novo (mesma versão, lado e chaves). <code>ldr jogar --uma</code>
joga uma partida só, sem perguntar se reabre.</p>
''', "Para testers"))

# 7. cada PC
paginas.append(pagina(7, f'''
<div class="olho">Seu hardware</div>
<h1>Cada PC é <span class="grad">um PC</span></h1>
<p class="lead">Uma mudança que ajuda uma RTX 4070 pode piorar uma RX 580. O LDR separa os PCs em <b>classes</b>
(marca, família da placa, memória da placa e RAM, ex.: <code>nvidia-rtx30-12g-16r</code>) e compara iguais com iguais.</p>
{term("pc", "ldr pc")}
<div class="duas"><div>
<h3>Perfil deste PC</h3>
<p>Ajustes que valem em toda partida e que <b>nenhuma atualização apaga</b>:</p>
<p><code>ldr perfil set DONNIE_X=valor</code><br><code>ldr perfil sugerir --aplicar</code> (o que mais rendeu em PCs
como o seu)<br><code>ldr perfil exportar</code> / <code>importar</code> (para passar a um amigo de PC parecido)</p>
</div><div>
<h3>Memória virtual (16 GB de RAM)</h3>
<p>Com 16 GB, o que mais evita o jogo fechar sozinho é um arquivo de paginação de <b>32 GB num SSD</b>. O LDR avisa
quando está menor. Para ajustar: tecla Windows, digite <b>sysdm.cpl</b> › Avançado › Desempenho › Configurações ›
Avançado › Memória virtual › Alterar. Use tamanho personalizado com inicial e máximo de 32768 MB e reinicie.</p>
</div></div>
''', "Seu hardware"))

# 7. compat
paginas.append(pagina(8, f'''
<div class="olho">Antes de escolher</div>
<h1>Compatibilidade <span class="grad">na sua placa</span></h1>
<p class="lead"><code>ldr compat</code> mostra como cada port e cada versão do Donnie rodaram em PCs com a mesma placa
que a sua, com os números do painel público do launcher.</p>
{term("compat", "ldr compat (exemplo real, RTX 3060)", corte=16)}
{term("compat", "versões do Donnie nesta placa", linhas=list(range(25, 40)))}
<div class="duas"><div><h3>Como ler</h3>
<p><b>abre</b>: em quantos PCs o port abriu o jogo. <b>caiu</b>: partidas que terminaram em queda. <b>pior caso
(95%)</b>: o quanto a falha pode ser, com a margem de erro; com poucas partidas, ele fica alto.</p></div>
<div><h3>Atenção</h3><p>Cada port mede a queda do seu jeito, então o "caiu" serve para comparar versões do mesmo port
e não ports entre si. A ★ marca a versão do Donnie que menos falhou nessa placa.</p></div></div>
''', "Antes de escolher"))

# 8. IA
paginas.append(pagina(9, f'''
<div class="olho">IA</div>
<h1>Usando IA <span class="grad">com segurança</span></h1>
<p class="lead">A comunidade já pede para a IA adaptar o port ao PC, colando os caminhos das pastas. Funciona, mas a
próxima atualização apaga tudo. O LDR faz o mesmo caminho sem perder nada.</p>
{passo(1, "ldr ia preparar", "Cria uma pasta com o <b>AGENTS.md</b>, que diz para a IA qual é a sua máquina, a classe, as pastas, as versões, o perfil, a última partida, o que o painel sabe da sua placa e as regras. Também configura o opencode e o Claude Code para usarem o LDR.")}
{passo(2, "Abra o agente nessa pasta", "<code>cd %APPDATA%\\ldr\\ia</code> e depois <code>opencode</code> (ou <code>claude</code>). Para um chat comum, <code>ldr ia contexto --copiar</code> copia o mesmo resumo.")}
{passo(3, "Configuração vai para o perfil, código vai para um patch", "Um ajuste de configuração vai para o <code>ldr perfil</code>. Uma mudança no código fica guardada com <code>ldr patch salvar</code> e é reaplicada na versão nova com <code>ldr patch aplicar</code>, numa cópia separada. Seu trabalho nunca é sobrescrito.")}
<h2>Cuidados</h2>
<div class="aviso rosa"><b>Extensões de "tokens de graça"</b> mandam o seu código e o que a IA lê no PC para servidores
de terceiros. <b>Não rode o agente como administrador</b> e não deixe ele aprovar comandos sozinho. Pacotes de
"skills" são só instruções e não dão poder nenhum à IA.</div>
<table class="cmds">
{cmd("ldr pastas --copiar", "todos os caminhos do Donnie, marcados: pode mexer, atualização sobrescreve, só ler")}
{cmd("ldr ia guia", "o passo a passo seguro e os cuidados")}
{cmd("ldr mcp", "o LDR como ferramenta para agentes (só leitura e checagem)")}
</table>
''', "IA"))

# 9. devs
paginas.append(pagina(10, f'''
<div class="olho">Para devs</div>
<h1>Mudar o Donnie <span class="grad">sem quebrar</span></h1>
<p class="lead">Uma mudança por vez, testada às cegas, decidida com números nos mesmos PCs.</p>
<div class="fluxo"><div><b>código</b>atrás de uma chave DONNIE_* desligada</div><div class="seta">›</div>
<div><b>experimento</b>ldr experimento novo</div><div class="seta">›</div>
<div><b>versão de teste</b>ldr release checar</div><div class="seta">›</div>
<div><b>testers</b>ldr jogar --auto</div><div class="seta">›</div>
<div><b>decisão</b>ldr experimento resultado</div></div>
<table class="cmds">
{cmd("ldr instalar --local <pasta>", "instala um Donnie que você compilou, lado a lado (essas partidas não vão para o painel)")}
{cmd("ldr patch salvar | checar | aplicar", "guarda as suas mudanças e reaplica na versão nova")}
{cmd("ldr experimento novo | validar | resultado", "os testes A/B; o resultado sai por família de placa")}
{cmd("ldr release checar --versao X", "as travas antes de publicar: uma mudança de comportamento por versão")}
{cmd("ldr avaliar X", "a versão contra a anterior, nos mesmos PCs, com margem de erro")}
{cmd("ldr painel versoes | erros | placas", "o painel (precisa da chave de leitura em LDR_PAINEL_CHAVE)")}
{cmd("ldr chaves listar | diff", "as chaves DONNIE_* do código e os padrões")}
{cmd("ldr log <arquivo>", "a queda, o endereço conhecido e o FPS de uma partida")}
{cmd("ldr forks status | novidades | gtahub", "o que os outros ports fizeram, inclusive os que saíram do GitHub")}
{cmd("ldr contexto", "a página que um agente lê antes de mexer no Donnie")}
</table>
<div class="aviso"><b>Ideias dos outros ports, com crédito.</b> Muitos ports derivados do VIctory sofreram DMCA.
Traga a ideia, escreva o código no Donnie e dê o crédito <code>(From dono/repo)</code>. Não copie arquivos inteiros.</div>
<p style="color:#8E86A3;font-size:8.8pt">Todo comando aceita <code>--json</code>. Código de saída: 0 ok, 1 reprovou,
2 erro de uso, 3 rede, 4 arquivo que não confere.</p>
''', "Para devs"))

# 10. problemas
faq = [
    ("Digitei ldr e apareceu \"não é reconhecido\"", "Feche e abra o terminal: os que estavam abertos antes do <code>ldr windows</code> não veem o PATH novo. Se continuar, abra o <code>ldr.exe</code> com dois cliques e escolha \"Colocar o LDR no Windows\" de novo."),
    ("Não acho o \"Abrir o LDR aqui\"", "No Windows 11, clique em <b>Mostrar mais opções</b> (ou <span class=\"kbd\">Shift</span> + botão direito). Ou use <b>Abrir no Terminal</b> e digite <code>ldr</code>."),
    ("\"jogo não achado\"", "Abra o LDR dentro da pasta que tem o <code>game_scarlett_master.exe</code>, ou guarde o caminho com <code>ldr config jogo \"D:\\Jogos\\GTA VI\"</code>."),
    ("O Windows bloqueou o ldr.exe", "O arquivo não tem assinatura paga. Clique em <b>Mais informações › Executar assim mesmo</b>. Confira o arquivo com o <code>SHA256SUMS.txt</code> da release."),
    ("O jogo fecha sozinho depois de uns minutos", "Rode <code>ldr doutor</code> e veja a linha <b>memória virtual</b>. Com 16 GB de RAM, use 32 GB de paginação (página 7). Depois, <code>ldr log</code> mostra a causa da queda."),
    ("Quero voltar para a versão anterior", "<code>ldr versoes</code> lista as instaladas e <code>ldr usar 0.2.0</code> troca na hora. A do launcher nunca foi mexida."),
    ("Quero tirar o LDR do Windows", "<code>ldr windows --desfazer</code> tira do PATH e do botão direito. As versões e os saves ficam em <code>%LOCALAPPDATA%\\ldr</code>."),
    ("As cores ou os desenhos saem estranhos", "Use o Windows Terminal. Num console antigo, <code>set LDR_ASCII=1</code> troca os desenhos por texto simples, e <code>set NO_COLOR=1</code> tira as cores."),
]
paginas.append(pagina(11, f'''
<div class="olho">Ajuda</div>
<h1>Problemas <span class="grad">comuns</span></h1>
<p class="lead">Na dúvida, comece pelo <code>ldr doutor</code>: ele confere tudo e diz o que fazer.</p>
{"".join(f'<div class="card" style="margin-bottom:3mm"><h4>{q}</h4><p>{r}</p></div>' for q, r in faq)}
''', "Ajuda"))

# 11. comandos
grupos = [
    ("Começar", [("ldr", "a tela inicial e o menu"), ("ldr windows", "PATH e botão direito"), ("ldr inicio", "primeira vez"),
                 ("ldr doutor", "confere tudo"), ("ldr config", "mostra ou muda a configuração")]),
    ("Jogar e testar", [("ldr instalar [versão]", "lado a lado"), ("ldr atualizar", "a mais nova do canal"),
                        ("ldr usar <versão>", "troca na hora"), ("ldr remover <versão>", "apaga uma instalada"),
                        ("ldr jogar [--auto]", "joga e mede, em rodada"), ("ldr repetir", "a última partida de novo"), ("ldr sessoes", "partidas deste PC"),
                        ("ldr enviar", "manda as pendentes"), ("ldr log", "lê o log de uma partida")]),
    ("Cada PC é um PC", [("ldr pc", "hardware e classe"), ("ldr compat", "como os ports rodam na sua placa"),
                         ("ldr perfil", "os ajustes deste PC"), ("ldr pastas", "os caminhos, para a IA")]),
    ("IA", [("ldr ia preparar", "AGENTS.md + MCP"), ("ldr ia contexto", "o resumo para um chat"),
            ("ldr ia guia", "passo a passo seguro"), ("ldr mcp", "servidor para agentes")]),
    ("Dev", [("ldr patch", "suas mudanças no código"), ("ldr experimento", "testes A/B"), ("ldr avaliar", "veredito de versão"),
             ("ldr release checar", "travas antes de publicar"), ("ldr chaves", "chaves DONNIE_*"),
             ("ldr painel", "o painel do launcher"), ("ldr forks", "a comunidade"), ("ldr backup verificar", "backups dos ports"),
             ("ldr contexto", "página para agentes")]),
]
blocos = "".join(f'<div><h3>{g}</h3><table class="cmds mini">{"".join(cmd(c, d) for c, d in itens)}</table></div>' for g, itens in grupos)
paginas.append(pagina(12, f'''
<div class="olho">Referência</div>
<h1>Todos os <span class="grad">comandos</span></h1>
<p class="lead">Qualquer comando com <code>-h</code> mostra os detalhes e as opções.</p>
<div style="columns:2;column-gap:7mm">{blocos.replace('<div><h3>', '<div style="break-inside:avoid"><h3>')}</div>
''', "Referência"))

# contracapa
paginas.append(f'''<section class="pagina contra"><div>
<img src="{ASSETS / "icon.png"}" style="width:34mm;border-radius:7mm;box-shadow:0 6mm 18mm rgba(255,42,109,.35)">
<h1 style="margin-top:9mm"><span class="grad">testar · medir · melhorar</span></h1>
<p class="lead" style="margin:0 auto 8mm">Cada partida medida ajuda o Donnie a rodar melhor em PCs como o seu.</p>
<img src="{ASSETS / "logo-horizontal.png"}" style="height:13mm">
<p style="color:#8E86A3;font-size:8.5pt;margin-top:8mm">github.com/RParagon/Launcher-do-rafa · LDR CLI {VERSAO}<br>
O Launcher do Rafa não distribui arquivos do jogo. Use a sua própria cópia.</p></div><div class="faixa"></div></section>''')

doc = f'<!DOCTYPE html><html lang="pt-BR"><head><meta charset="utf-8"><title>LDR CLI · Manual de uso</title><style>{CSS}</style></head><body>{"".join(paginas)}</body></html>'
(AQUI / "manual.html").write_text(doc, encoding="utf-8")
print("ok", len(paginas), "páginas")
