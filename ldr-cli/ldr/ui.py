"""O visual do LDR: logo, paleta do Donnie, caixas, tabelas, barras, sparklines, spinner, progresso e menu.

Só biblioteca padrão. Degrada sozinho:
  cores   truecolor (Windows Terminal, VS Code, COLORTERM=truecolor) → 256 → 16 → nenhuma
          (NO_COLOR, saída num arquivo ou pipe, LDR_COR=0; LDR_COR=1 força)
  traços  Unicode (caixas arredondadas, blocos) → ASCII puro (LDR_ASCII=1, console que não escreve UTF-8)
  menu    setas (msvcrt no Windows, termios no Linux/macOS) → número + Enter (sem terminal de verdade)

Nada aqui importa outros módulos do ldr (o util e todos os textos usam este).
"""

import os
import re
import shutil
import sys
import threading
import time
import unicodedata

# ------------------------------------------------------------------ o que o terminal aguenta

ANSI = re.compile(r"\x1b\[[0-9;?]*[A-Za-z]")


def _liga_vt():
    """Liga as sequências ANSI no console do Windows 10+ (o Windows Terminal já vem ligado)."""
    if os.name != "nt":
        return True
    try:
        import ctypes

        k = ctypes.windll.kernel32
        ok = False
        for n in (-11, -12):
            h = k.GetStdHandle(n)
            modo = ctypes.c_uint32()
            if k.GetConsoleMode(h, ctypes.byref(modo)):
                ok = bool(k.SetConsoleMode(h, modo.value | 0x0004)) or ok
        return ok
    except Exception:
        return False


def _nivel_cor(f=None):
    f = f or sys.stdout
    forca = os.environ.get("LDR_COR")
    if forca == "0" or os.environ.get("NO_COLOR"):
        return 0
    if forca != "1" and not (hasattr(f, "isatty") and f.isatty()):
        return 0
    if os.environ.get("TERM") == "dumb" and forca != "1":
        return 0
    if os.name == "nt" and not _liga_vt() and forca != "1":
        return 0
    ct = os.environ.get("COLORTERM", "").lower()
    if ct in ("truecolor", "24bit") or os.environ.get("WT_SESSION") or os.environ.get("TERM_PROGRAM") in (
            "vscode", "iTerm.app", "WezTerm", "Hyper") or "kitty" in os.environ.get("TERM", ""):
        return 3
    if os.name == "nt":  # o conhost do Windows 10+ aceita truecolor com o VT ligado
        return 3
    if "256" in os.environ.get("TERM", ""):
        return 2
    return 1


def _unicode(f=None):
    if os.environ.get("LDR_ASCII") == "1":
        return False
    enc = (getattr(f or sys.stdout, "encoding", None) or "").lower().replace("-", "")
    return enc.startswith("utf") or enc in ("cp65001",)


class _Estado:
    def __init__(self):
        self.recalcular()

    def recalcular(self):
        self.cor = _nivel_cor()
        self.cor_err = _nivel_cor(sys.stderr)
        self.uni = _unicode()


E = _Estado()


def configurar():
    """Lê o ambiente de novo (testes, ou depois de reconfigurar o stdout para UTF-8)."""
    E.recalcular()


def largura_terminal(padrao=100):
    """A largura de agora (lida a cada desenho: a janela pode ter mudado de tamanho)."""
    try:
        return max(30, min(160, shutil.get_terminal_size((padrao, 30)).columns))
    except (OSError, ValueError):
        return padrao


def estreito():
    """Terminal estreito (janela pela metade, notebook pequeno): blocos um embaixo do outro, menos colunas."""
    return largura_terminal() < 72


def refluir(texto, w=None):
    """A rede de segurança de toda saída: linha mais larga que o terminal quebra nas palavras, com o recuo dela + 2.
    Tabelas e caixas já cabem e passam como estão."""
    w = w or largura_terminal() - 1
    out = []
    for l in str(texto).split("\n"):
        if largura(l) <= w:
            out.append(l)
            continue
        recuo = min(len(l) - len(l.lstrip(" ")), w // 3)
        prefixo = " " * recuo
        out += [prefixo + p for p in quebrar(l.lstrip(" "), w - recuo, recuo=2)]
    return "\n".join(out)


# ------------------------------------------------------------------ paleta e cores

PALETA = {
    "rosa": (255, 47, 147),      # o rosa do Donnie no launcher (#FF2F93)
    "laranja": (255, 138, 42),   # o laranja do Donnie AMD (#FF8A2A)
    "roxo": (170, 90, 255),
    "verde": (60, 214, 130),
    "amarelo": (255, 196, 61),
    "vermelho": (255, 77, 90),
    "azul": (80, 170, 255),
    "ciano": (70, 220, 230),
    "cinza": (128, 132, 145),
    "branco": (235, 235, 240),
    "escuro": (24, 22, 30),
}
_16 = {"rosa": 95, "laranja": 33, "roxo": 35, "verde": 32, "amarelo": 33, "vermelho": 31, "azul": 34, "ciano": 36,
       "cinza": 90, "branco": 97, "escuro": 30}


def _rgb256(r, g, b):
    if abs(r - g) < 10 and abs(g - b) < 10:
        return 232 + min(23, max(0, round((r - 8) / 247 * 24)))
    q = lambda c: 0 if c < 48 else 1 if c < 115 else (c - 35) // 40
    return 16 + 36 * q(r) + 6 * q(g) + q(b)


def _sgr(rgb_ou_nome, fundo=False, nivel=None):
    nivel = E.cor if nivel is None else nivel
    if not nivel:
        return ""
    nome = rgb_ou_nome if isinstance(rgb_ou_nome, str) else None
    rgb = PALETA.get(nome) if nome else rgb_ou_nome
    if rgb is None:
        return ""
    if nivel >= 3:
        return f"\x1b[{48 if fundo else 38};2;{rgb[0]};{rgb[1]};{rgb[2]}m"
    if nivel == 2:
        return f"\x1b[{48 if fundo else 38};5;{_rgb256(*rgb)}m"
    c = _16.get(nome, 37)
    return f"\x1b[{c + 10 if fundo else c}m"


def pinta(texto, cor=None, fundo=None, negrito=False, fraco=False, sublinhado=False, err=False):
    nivel = E.cor_err if err else E.cor
    if not nivel:
        return str(texto)
    pre = ("\x1b[1m" if negrito else "") + ("\x1b[2m" if fraco else "") + ("\x1b[4m" if sublinhado else "")
    pre += (_sgr(cor, nivel=nivel) if cor else "") + (_sgr(fundo, True, nivel) if fundo else "")
    return f"{pre}{texto}\x1b[0m" if pre else str(texto)


def negrito(t):
    return pinta(t, negrito=True)


def fraco(t):
    return pinta(t, "cinza")


def _mistura(c1, c2, t):
    return tuple(round(a + (b - a) * t) for a, b in zip(c1, c2))


def gradiente(texto, c1="rosa", c2="laranja", negrito_=False):
    """Pinta caractere a caractere de c1 até c2 (sem cor: o texto puro)."""
    if not E.cor:
        return texto
    a, b = PALETA.get(c1, c1), PALETA.get(c2, c2)
    vis = [ch for ch in texto]
    n = max(1, len([c for c in vis if not c.isspace()]) - 1)
    out, i = [], 0
    for ch in vis:
        if ch.isspace():
            out.append(ch)
            continue
        out.append(_sgr(_mistura(a, b, i / n)) + ("\x1b[1m" if negrito_ else "") + ch)
        i += 1
    return "".join(out) + "\x1b[0m"


def _gradiente_bloco(linhas, c1="rosa", c2="laranja"):
    """Gradiente por coluna (todas as linhas juntas): o logo fica com a mesma cor de cima a baixo."""
    if not E.cor:
        return linhas
    a, b = PALETA[c1], PALETA[c2]
    w = max(len(l) for l in linhas) or 1
    out = []
    for l in linhas:
        s = []
        for x, ch in enumerate(l):
            if ch == " ":
                s.append(ch)
            else:
                cor = _mistura(a, b, x / max(1, w - 1))
                if ch in "╗╝╚╔═║":  # a sombra do logo, mais escura
                    cor = _mistura(cor, PALETA["escuro"], 0.45)
                s.append(_sgr(cor) + ch)
        out.append("".join(s) + "\x1b[0m")
    return out


# ------------------------------------------------------------------ medir e ajustar texto com cor

def largura(s):
    """Colunas que o texto ocupa na tela (sem as cores; acentos combinados contam 0; largos, 2)."""
    s = ANSI.sub("", str(s))
    w = 0
    for ch in s:
        if unicodedata.combining(ch):
            continue
        w += 2 if unicodedata.east_asian_width(ch) in ("W", "F") else 1
    return w


def cortar(s, w, fim="…"):
    """Corta em w colunas mantendo as cores (fecha a cor no fim)."""
    s = str(s)
    if largura(s) <= w:
        return s
    fim = fim if E.uni else "~"
    alvo, out, n, i = w - largura(fim), [], 0, 0
    while i < len(s):
        m = ANSI.match(s, i)
        if m:
            out.append(m.group())
            i = m.end()
            continue
        cw = largura(s[i])
        if n + cw > alvo:
            break
        out.append(s[i])
        n += cw
        i += 1
    return "".join(out) + fim + ("\x1b[0m" if "\x1b[" in s else "")


def quebrar(s, w, recuo=2):
    """Quebra uma linha (com cores) em linhas de até w colunas, nas palavras; as de baixo com recuo."""
    s = str(s)
    if largura(s) <= w:
        return [s]
    palavras = s.split(" ")
    out, atual = [], ""
    for p in palavras:
        teste = p if not atual else atual + " " + p
        if largura(teste) <= w or not atual:
            atual = teste
        else:
            out.append(atual)
            atual = " " * recuo + p
    if atual:
        out.append(atual)
    return [cortar(l, w) for l in out]


def ajustar(s, w, alinhar="<"):
    s = cortar(s, w)
    falta = max(0, w - largura(s))
    if alinhar == ">":
        return " " * falta + s
    if alinhar == "^":
        return " " * (falta // 2) + s + " " * (falta - falta // 2)
    return s + " " * falta


# ------------------------------------------------------------------ símbolos (com versão ASCII)

def sim(nome):
    u = {"ok": "✔", "erro": "✘", "aviso": "▲", "info": "●", "seta": "❯", "ponto": "•", "mais": "+", "vazio": "○",
         "cheio": "●", "raio": "⚡", "tracos": "─", "flecha": "→", "escudo": "⛨", "estrela": "★"}
    a = {"ok": "+", "erro": "x", "aviso": "!", "info": "*", "seta": ">", "ponto": "-", "mais": "+", "vazio": "o",
         "cheio": "*", "raio": "!", "tracos": "-", "flecha": "->", "escudo": "#", "estrela": "*"}
    return (u if E.uni else a).get(nome, "?")


def ok(t):
    return f"{pinta(sim('ok'), 'verde', negrito=True)} {t}"


def erro(t):
    return f"{pinta(sim('erro'), 'vermelho', negrito=True)} {t}"


def aviso(t):
    return f"{pinta(sim('aviso'), 'amarelo', negrito=True)} {t}"


def info(t):
    return f"{pinta(sim('info'), 'azul')} {t}"


def dica(t):
    return pinta(f"{sim('flecha')} {t}", "cinza")


NIVEL_COR = {"aprovar": "verde", "ok": "verde", "passou": "verde", "funcionou": "verde", "no ar": "verde",
             "reprovar": "vermelho", "falhou": "vermelho", "erro": "vermelho", "caiu": "vermelho", "nao_abriu": "vermelho",
             "atencao": "amarelo", "aviso": "amarelo", "faltam_dados": "cinza", "rascunho": "cinza", "teste": "azul",
             "estavel": "verde", "local": "roxo", "encerrado": "cinza"}


def selo(texto, nivel=None):
    """Etiqueta com fundo colorido ( APROVAR ). Sem cor: [APROVAR]."""
    t = str(texto).upper().replace("_", " ")
    c = NIVEL_COR.get(str(nivel or texto).lower(), "rosa")
    if not E.cor:
        return f"[{t}]"
    return pinta(f" {t} ", "escuro", fundo=c, negrito=True)


# ------------------------------------------------------------------ logo

_LOGO_U = [
    "██╗     ██████╗ ██████╗ ",
    "██║     ██╔══██╗██╔══██╗",
    "██║     ██║  ██║██████╔╝",
    "██║     ██║  ██║██╔══██╗",
    "███████╗██████╔╝██║  ██║",
    "╚══════╝╚═════╝ ╚═╝  ╚═╝",
]
_LOGO_A = [
    " _     ____  ____  ",
    "| |   |  _ \\|  _ \\ ",
    "| |   | | | | |_) |",
    "| |___| |_| |  _ < ",
    "|_____|____/|_| \\_\\",
]


def logo(versao="", compacto=False, sub="Launcher do Rafa  ·  Donnie"):
    """O logo grande (com o gradiente rosa → laranja) e a linha de baixo; compacto: uma linha só."""
    if compacto or largura_terminal() < 60:
        marca = gradiente(" LDR ", negrito_=True) if E.cor else "LDR"
        return f"{marca} {pinta('cli', 'cinza')} {pinta(versao, 'cinza')}  {pinta(sub, 'cinza')}".rstrip()
    linhas = _LOGO_U if E.uni else _LOGO_A
    desenho = _gradiente_bloco(linhas)
    ponto = " · " if E.uni else " - "
    lado = [
        "",
        pinta("C L I", "branco", negrito=True) + (pinta(f"  v{versao}", "cinza") if versao else ""),
        pinta(sub.replace("  ·  ", ponto), "cinza"),
        "",
        pinta("testar", "rosa") + pinta(ponto, "cinza") + pinta("medir", "roxo") + pinta(ponto, "cinza")
        + pinta("melhorar", "laranja"),
        "",
    ]
    w = max(len(l) for l in linhas)
    return "\n".join("  " + ajustar(d, w) + "   " + (lado[i] if i < len(lado) else "") for i, d in enumerate(desenho))


# ------------------------------------------------------------------ blocos de tela

_BORDA = {
    "redonda": "╭╮╰╯─│├┤┬┴┼",
    "dupla": "╔╗╚╝═║╠╣╦╩╬",
    "grossa": "┏┓┗┛━┃┣┫┳┻╋",
    "ascii": "++++-|++++++",
}


def _b(estilo):
    return _BORDA[estilo if E.uni else "ascii"]


def caixa(conteudo, titulo=None, cor="rosa", largura_=None, estilo="redonda", rodape=None, preencher=1):
    """Caixa com borda (título na borda de cima, rodapé na de baixo). conteudo: texto ou lista de linhas."""
    linhas = conteudo.split("\n") if isinstance(conteudo, str) else [l for x in conteudo for l in str(x).split("\n")]
    b = _b(estilo)
    max_w = largura_terminal() - 2
    interno = largura_ or min(max_w - 2 - 2 * preencher, max([largura(l) for l in linhas] + [largura(titulo or "") + 4,
                                                                                         largura(rodape or "") + 4, 20]))
    interno = min(interno, max_w - 2 - 2 * preencher)
    total = interno + 2 * preencher
    pb = lambda s: pinta(s, cor)
    if titulo:
        t = f" {titulo} "
        topo = pb(b[0] + b[4]) + pinta(t, cor, negrito=True) + pb(b[4] * max(0, total - 1 - largura(t)) + b[1])
    else:
        topo = pb(b[0] + b[4] * total + b[1])
    out = [topo]
    pad = " " * preencher
    for l in linhas:
        for parte in quebrar(l, interno):
            out.append(pb(b[5]) + pad + ajustar(parte, interno) + pad + pb(b[5]))
    if rodape:
        r = f" {rodape} "
        out.append(pb(b[2] + b[4] * max(0, total - 1 - largura(r))) + pinta(r, "cinza") + pb(b[4] + b[3]))
    else:
        out.append(pb(b[2] + b[4] * total + b[3]))
    return "\n".join(out)


def secao(texto, cor="rosa", sub=None):
    """Cabeçalho de seção: ▍ texto ────────── (o traço vai até a largura do terminal)."""
    marca = pinta("▍" if E.uni else "#", cor, negrito=True)
    t = pinta(texto, cor, negrito=True)
    s = f" {pinta(sub, 'cinza')}" if sub else ""
    resto = max(3, min(largura_terminal(), 100) - largura(texto) - largura(sub or "") - 5)
    return f"{marca} {t}{s} {pinta(sim('tracos') * resto, 'cinza')}"


def kv(pares, cor_chave="cinza", recuo=2, sep=None):
    """Lista chave: valor alinhada. pares: lista de (chave, valor) ou dict."""
    itens = list(pares.items()) if isinstance(pares, dict) else list(pares)
    if not itens:
        return ""
    w = max(largura(k) for k, _ in itens)
    sep = sep if sep is not None else "  "
    resto = largura_terminal() - 1 - recuo - w - len(sep)
    out = []
    for k, v in itens:
        val = _fmt(v)
        partes = quebrar(val, resto, recuo=0) if resto >= 16 and "\n" not in val else [val]
        out.append(" " * recuo + pinta(ajustar(k, w), cor_chave) + sep + partes[0])
        out += [" " * (recuo + w + len(sep)) + p for p in partes[1:]]
    return "\n".join(out)


def _fmt(v):
    if v is None:
        return pinta("-", "cinza")
    if isinstance(v, bool):
        return pinta("sim", "verde") if v else pinta("não", "cinza")
    if isinstance(v, float):
        return f"{v:.3f}".rstrip("0").rstrip(".") if abs(v) < 1 else f"{v:.1f}"
    return str(v)


def _numerico(s):
    return bool(re.fullmatch(r"[-+]?[\d.,]+\s*(%|ms|fps|GB|MB|h|min|x)?", ANSI.sub("", str(s)).strip()))


def tabela(linhas, colunas, titulos=None, alinhar=None, borda=None, cor_titulo="rosa", zebra=False, max_largura=None):
    """
    Tabela que mede com as cores (uma célula pintada não desalinha as outras), alinha números à direita sozinha e
    encolhe a coluna mais larga quando não cabe no terminal.
    linhas: lista de dicts; colunas: chaves; titulos: os nomes de cima; alinhar: {coluna: "<" | ">" | "^"}.
    """
    titulos = list(titulos or colunas)
    txt = [[_fmt(r.get(c)) for c in colunas] for r in linhas]
    larg = [max([largura(t)] + [largura(x[i]) for x in txt]) for i, t in enumerate(titulos)]
    al = []
    for i, c in enumerate(colunas):
        if alinhar and c in alinhar:
            al.append(alinhar[c])
        else:
            vals = [ANSI.sub("", x[i]).strip() for x in txt if ANSI.sub("", x[i]).strip() not in ("", "-")]
            al.append(">" if vals and all(_numerico(v) for v in vals) else "<")
    sep = "  "
    limite = max_largura or largura_terminal() - 2
    while sum(larg) + len(sep) * (len(larg) - 1) > limite and max(larg) > 8:
        j = larg.index(max(larg))
        larg[j] -= 1
    if sum(larg) + len(sep) * (len(larg) - 1) > limite and len(colunas) > 2:
        return _cartoes(txt, titulos, cor_titulo)
    traco = sim("tracos")
    cab = sep.join(pinta(ajustar(t, larg[i], al[i]), cor_titulo, negrito=True) for i, t in enumerate(titulos))
    out = [cab, pinta(sep.join(traco * w for w in larg), "cinza")]
    for n, x in enumerate(txt):
        linha = sep.join(ajustar(x[i], larg[i], al[i]) for i in range(len(colunas)))
        out.append(pinta(linha, fraco=True) if zebra and n % 2 and E.cor else linha)
    return "\n".join(out)


def _cartoes(txt, titulos, cor_titulo="rosa"):
    """A tabela que não cabe nem encolhida vira cartões: a primeira coluna de título, as outras como chave: valor."""
    out = []
    for x in txt:
        out.append(pinta(sim("ponto"), cor_titulo) + " " + negrito(x[0]))
        pares = [(titulos[i], x[i]) for i in range(1, len(titulos)) if ANSI.sub("", x[i]).strip() not in ("", "-")]
        if pares:
            out.append(kv(pares, recuo=4))
    return "\n".join(out)


_BLOCOS = " ▏▎▍▌▋▊▉█"


def barra(frac, w=20, cor="rosa", cor2=None, fundo=True):
    """Barra horizontal com oitavos de bloco (ASCII: #). frac de 0 a 1; com cor2, gradiente."""
    frac = 0.0 if frac is None else max(0.0, min(1.0, float(frac)))
    if not E.uni:
        n = round(frac * w)
        return pinta("#" * n, cor) + pinta("." * (w - n), "cinza")
    total = frac * w
    cheios = int(total)
    resto = int((total - cheios) * 8)
    s = "█" * cheios + (_BLOCOS[resto] if resto and cheios < w else "")
    vazio = w - largura(s)
    corpo = gradiente(s, cor, cor2) if cor2 and E.cor else pinta(s, cor)
    return corpo + (pinta("·" * vazio, "cinza") if fundo else " " * vazio)


def sparkline(valores, cor="rosa", cor2="laranja"):
    """▁▂▃▅▇ dos valores (None vira espaço)."""
    vs = [v for v in valores if v is not None]
    if not vs:
        return ""
    lo, hi = min(vs), max(vs)
    marcas = "▁▂▃▄▅▆▇█" if E.uni else "_.-=+*#@"
    s = "".join(" " if v is None else marcas[0 if hi == lo else min(7, int((v - lo) / (hi - lo) * 7.999))] for v in valores)
    return gradiente(s, cor, cor2) if E.cor else s


def medidor(valor, maximo, w=16, bom_alto=True, rotulo=None):
    """Barra que muda de cor pelo valor (verde/amarelo/vermelho)."""
    if valor is None or not maximo:
        return pinta("·" * w if E.uni else "." * w, "cinza") + " -"
    f = max(0.0, min(1.0, valor / maximo))
    nota = f if bom_alto else 1 - f
    c = "verde" if nota >= 0.66 else "amarelo" if nota >= 0.33 else "vermelho"
    return barra(f, w, c) + " " + (rotulo if rotulo is not None else _fmt(valor))


def pct_cor(v, bom_alto=True, limites=None, casas=1):
    """Porcentagem pintada: verde, amarelo ou vermelho pelos limites (a, b)."""
    if v is None:
        return pinta("-", "cinza")
    a, b = limites or ((0.7, 0.9) if bom_alto else (0.1, 0.25))
    if bom_alto:
        c = "verde" if v >= b else "amarelo" if v >= a else "vermelho"
    else:
        c = "verde" if v <= a else "amarelo" if v <= b else "vermelho"
    return pinta(f"{v * 100:.{casas}f}%", c)


def veredito(v, motivos=(), alertas=(), rotulo="veredito"):
    """O fim de uma avaliação: o selo grande e os motivos."""
    out = ["", f"  {pinta(rotulo, 'cinza')} {selo(v)}"]
    out += [f"    {pinta(sim('ponto'), 'cinza')} {m}" for m in motivos]
    out += [f"    {aviso(a)}" for a in alertas]
    return "\n".join(out)


def colunas(blocos, espaco=3):
    """Põe blocos de texto lado a lado (cai para um embaixo do outro se não couber)."""
    partes = [b.split("\n") for b in blocos]
    ws = [max(largura(l) for l in p) for p in partes]
    if sum(ws) + espaco * (len(ws) - 1) > largura_terminal():
        return "\n\n".join(blocos)
    altura = max(len(p) for p in partes)
    out = []
    for i in range(altura):
        out.append((" " * espaco).join(ajustar(p[i] if i < len(p) else "", ws[j]) for j, p in enumerate(partes)).rstrip())
    return "\n".join(out)


def rodape(*dicas):
    """A linha das dicas no fim de uma tela: ldr x  ·  ldr y."""
    ponto = "  ·  " if E.uni else "  |  "
    w = largura_terminal() - 1
    linhas, atual = [], ""
    for d in dicas:  # quebra entre as dicas, nunca no meio de um comando
        teste = d if not atual else atual + ponto + d
        if atual and largura(teste) > w:
            linhas.append(atual)
            atual = d
        else:
            atual = teste
    linhas.append(atual)
    return "\n".join(pinta(l, "cinza") for l in linhas)


def passos(lista):
    """Lista numerada (1 ─ 2 ─ 3) para guias."""
    out = []
    for i, (t, d) in enumerate(lista, 1):
        out.append(f"  {pinta(f' {i} ', 'escuro', fundo='rosa', negrito=True) if E.cor else f'[{i}]'} {negrito(t)}")
        if d:
            for l in str(d).split("\n"):
                out.append(f"      {pinta(l, 'cinza')}")
    return "\n".join(out)


# ------------------------------------------------------------------ spinner e progresso (vão para o stderr)

class girando:
    """
    with girando("lendo o painel"): ...   mostra ⠋ lendo o painel (1.2s) no stderr e, no fim, ✔ ou ✘.
    Fora de um terminal (pipes, --json, agentes) não escreve nada.
    """

    QUADROS_U = "⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏"
    QUADROS_A = "|/-\\"

    def __init__(self, texto, fim=None, silencioso=None):
        self.texto = texto
        self.fim = fim
        tty = hasattr(sys.stderr, "isatty") and sys.stderr.isatty()
        self.ativo = tty and not silencioso and os.environ.get("LDR_SPINNER") != "0"
        self._parar = threading.Event()
        self._t = None

    def _laco(self):
        q = self.QUADROS_U if E.uni else self.QUADROS_A
        i = 0
        while not self._parar.wait(0.08):
            dt = time.time() - self.ini
            sys.stderr.write(f"\r\x1b[2K  {pinta(q[i % len(q)], 'rosa', err=True)} {self.texto} "
                             f"{pinta(f'{dt:.1f}s', 'cinza', err=True)}")
            sys.stderr.flush()
            i += 1

    def __enter__(self):
        self.ini = time.time()
        if self.ativo:
            sys.stderr.write("\x1b[?25l")
            self._t = threading.Thread(target=self._laco, daemon=True)
            self._t.start()
        return self

    def texto_novo(self, t):
        self.texto = t

    def __exit__(self, tipo, valor, tb):
        if not self.ativo:
            return False
        self._parar.set()
        self._t.join()
        dt = time.time() - self.ini
        marca = pinta(sim("ok"), "verde", err=True) if tipo is None else pinta(sim("erro"), "vermelho", err=True)
        fim = self.fim if (self.fim and tipo is None) else self.texto
        sys.stderr.write(f"\r\x1b[2K  {marca} {fim} {pinta(f'{dt:.1f}s', 'cinza', err=True)}\n\x1b[?25h")
        sys.stderr.flush()
        return False


class Progresso:
    """Barra de download: ━━━━━━━━──── 45%  12.3/27.0 MB  4.1 MB/s  0:04 (no stderr, só num terminal)."""

    def __init__(self, rotulo, total=None):
        self.rotulo = rotulo
        self.total = total or 0
        self.feito = 0
        self.ini = time.time()
        self.ultimo = 0
        self.ativo = hasattr(sys.stderr, "isatty") and sys.stderr.isatty()

    def avancar(self, n):
        self.feito += n
        agora = time.time()
        if self.ativo and (agora - self.ultimo > 0.1 or (self.total and self.feito >= self.total)):
            self.ultimo = agora
            self._desenhar()

    def _desenhar(self):
        dt = max(1e-3, time.time() - self.ini)
        vel = self.feito / dt
        mb = lambda b: f"{b / 2 ** 20:.1f}"
        if self.total:
            f = self.feito / self.total
            resta = (self.total - self.feito) / vel if vel else 0
            w = 28
            if E.uni:
                n = int(f * w)
                b = pinta("━" * n, "rosa", err=True) + pinta("━" * (w - n), "cinza", err=True) if E.cor_err else "━" * n + "─" * (w - n)
            else:
                n = int(f * w)
                b = "#" * n + "." * (w - n)
            s = (f"  {self.rotulo} {b} {f * 100:5.1f}%  {mb(self.feito)}/{mb(self.total)} MB  {mb(vel)} MB/s  "
                 f"{int(resta) // 60}:{int(resta) % 60:02d}")
        else:
            s = f"  {self.rotulo} {mb(self.feito)} MB  {mb(vel)} MB/s"
        sys.stderr.write("\r\x1b[2K" + s)
        sys.stderr.flush()

    def fim(self, texto=None):
        if self.ativo:
            dt = time.time() - self.ini
            sys.stderr.write(f"\r\x1b[2K  {pinta(sim('ok'), 'verde', err=True)} {texto or self.rotulo} "
                             f"{pinta(f'{self.feito / 2 ** 20:.1f} MB em {dt:.1f}s', 'cinza', err=True)}\n")
            sys.stderr.flush()


# ------------------------------------------------------------------ teclado e menu

def interativo():
    return (hasattr(sys.stdin, "isatty") and sys.stdin.isatty() and hasattr(sys.stdout, "isatty") and sys.stdout.isatty()
            and os.environ.get("LDR_MENU") != "0")


def _tecla(timeout=None):
    """Uma tecla: 'cima', 'baixo', 'enter', 'sair', um dígito ou um caractere. Com timeout (segundos): None se nada
    foi apertado nesse tempo (o menu usa para notar a janela mudando de tamanho; o ldr jogar, para o relógio)."""
    if os.name == "nt":
        import msvcrt

        if timeout is not None:
            fim = time.time() + timeout
            while not msvcrt.kbhit():
                if time.time() >= fim:
                    return None
                time.sleep(0.03)
        c = msvcrt.getwch()
        if c in ("\x00", "\xe0"):
            c2 = msvcrt.getwch()
            return {"H": "cima", "P": "baixo", "K": "esq", "M": "dir", "G": "inicio", "O": "fim"}.get(c2, "")
        if c == "\r":
            return "enter"
        if c in ("\x1b", "\x03"):
            return "sair"
        return c
    import termios
    import tty

    fd = sys.stdin.fileno()
    velho = termios.tcgetattr(fd)
    try:
        tty.setraw(fd)
        if timeout is not None:
            import select

            if not select.select([fd], [], [], timeout)[0]:
                return None
        c = os.read(fd, 1).decode(errors="ignore")
        if c == "\x1b":
            import select

            if select.select([fd], [], [], 0.05)[0]:
                seq = os.read(fd, 2).decode(errors="ignore")
                return {"[A": "cima", "[B": "baixo", "[C": "dir", "[D": "esq", "[H": "inicio", "[F": "fim"}.get(seq, "")
            return "sair"
        if c in ("\r", "\n"):
            return "enter"
        if c == "\x03":
            return "sair"
        return c
    finally:
        termios.tcsetattr(fd, termios.TCSADRAIN, velho)


def menu(opcoes, titulo=None, inicial=0, cor="rosa", cabecalho=None):
    """
    Menu com setas ↑↓ (ou j/k), número para pular, Enter escolhe, Esc/q sai. opcoes: lista de (rótulo, descrição) ou
    de None (separador). Devolve o índice escolhido ou None. Sem terminal de verdade: lista numerada + input().

    Responsivo: num terminal estreito a descrição sai só da opção escolhida, numa linha embaixo; se a janela muda de
    tamanho, a tela é redesenhada inteira (cabecalho(), se veio, imprime o que fica acima do menu).
    """
    validos = [i for i, o in enumerate(opcoes) if o is not None]
    if not validos:
        return None
    if not interativo():
        return _menu_numerado(opcoes, titulo)
    atual = inicial if inicial in validos else validos[0]
    seta = sim("seta")
    wrot = max(largura(o[0]) for o in opcoes if o)

    def desenhar(primeira):
        W = largura_terminal()
        # a descrição ao lado só se couber uma descrição razoável; senão, só a da escolhida, embaixo
        lado = W - (wrot + 10) >= 24
        linhas = []
        if titulo:
            linhas.append(pinta(titulo, cor, negrito=True))
        n = 0
        desc_atual = ""
        for i, o in enumerate(opcoes):
            if o is None:
                linhas.append(pinta("   " + sim("tracos") * min(wrot + 4, W - 4), "cinza"))
                continue
            n += 1
            atalho = str(n) if n < 10 else " "
            rot, desc = o[0], (o[1] if len(o) > 1 else "")
            if i == atual:
                desc_atual = desc
                marca = pinta(seta, cor, negrito=True)
                corpo = pinta(f" {ajustar(rot, wrot)} ", "escuro", fundo=cor, negrito=True) if E.cor else f"[{ajustar(rot, wrot)}]"
                linhas.append(f" {marca} {pinta(atalho, 'cinza')} {corpo}" + (f"  {pinta(desc, 'branco')}" if lado else ""))
            else:
                linhas.append(f"   {pinta(atalho, 'cinza')}  {ajustar(rot, wrot)}" + (f"   {pinta(desc, 'cinza')}" if lado else ""))
        if not lado:
            linhas.append(pinta("   " + (desc_atual or " "), "branco"))
        setas = "↑↓" if E.uni else "setas"
        linhas.append(pinta(f"   {setas} mover  ·  1-9 pular  ·  Enter escolher  ·  Esc sair" if W >= 64
                            else f"   {setas} · 1-9 · Enter · Esc", "cinza"))
        if not primeira:
            sys.stdout.write(f"\x1b[{desenhar.altura}A")
        sys.stdout.write("\n".join("\x1b[2K" + cortar(l, W - 1) for l in linhas) + "\n")
        sys.stdout.flush()
        desenhar.altura = len(linhas)
        desenhar.w = W

    def redesenhar_tudo():
        limpar_tela()
        if cabecalho:
            cabecalho()
        desenhar(True)

    sys.stdout.write("\x1b[?25l")
    try:
        desenhar(True)
        while True:
            k = _tecla(0.25)
            if k is None:  # nada apertado: a janela mudou de largura?
                if largura_terminal() != desenhar.w:
                    redesenhar_tudo()
                continue
            pos = validos.index(atual)
            if k in ("cima", "k"):
                atual = validos[(pos - 1) % len(validos)]
            elif k in ("baixo", "j", "\t"):
                atual = validos[(pos + 1) % len(validos)]
            elif k == "inicio":
                atual = validos[0]
            elif k == "fim":
                atual = validos[-1]
            elif k == "enter":
                return atual
            elif k in ("sair", "q", "Q"):
                return None
            elif k.isdigit() and k != "0" and int(k) <= len(validos):
                atual = validos[int(k) - 1]
                desenhar(False)
                return atual
            desenhar(False)
    except (KeyboardInterrupt, EOFError):
        return None
    finally:
        sys.stdout.write("\x1b[?25h")
        sys.stdout.flush()


def _menu_numerado(opcoes, titulo):
    validos = [i for i, o in enumerate(opcoes) if o is not None]
    if titulo:
        print(pinta(titulo, "rosa", negrito=True))
    for n, i in enumerate(validos, 1):
        rot, desc = opcoes[i][0], (opcoes[i][1] if len(opcoes[i]) > 1 else "")
        print(f"  {pinta(str(n).rjust(2), 'rosa')}  {rot}  {pinta(desc, 'cinza')}")
    try:
        r = input("  número (Enter sai): ").strip()
    except (EOFError, KeyboardInterrupt):
        return None
    return validos[int(r) - 1] if r.isdigit() and 1 <= int(r) <= len(validos) else None


def perguntar(texto, padrao=None):
    try:
        r = input(f"  {pinta(sim('seta'), 'rosa')} {texto}" + (pinta(f" [{padrao}]", "cinza") if padrao else "") + " ").strip()
    except (EOFError, KeyboardInterrupt):
        return padrao
    return r or padrao


def confirmar(texto, padrao=True):
    r = perguntar(texto + (" (S/n)" if padrao else " (s/N)"))
    if r is None or r == "":
        return padrao
    return r.lower() in ("s", "sim", "y", "yes")


def limpar_tela():
    if E.cor:
        sys.stdout.write("\x1b[2J\x1b[H")
        sys.stdout.flush()
