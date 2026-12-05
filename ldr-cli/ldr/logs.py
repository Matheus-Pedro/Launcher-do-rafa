"""Lê o log de uma partida do Donnie como o launcher lê (ErrorReports.CrashLine/HardCrash/CrashExitCode) e tira o FPS
das linhas de quadro que o Donnie escreve a cada 5 s ("12.3 fps, 81.2 ms/frame (...), 812 draws/frame, ...").

O FPS conta como no launcher: sem os 3 primeiros minutos e só com o mundo na tela (500 desenhos por quadro ou mais;
menu e carregamento têm poucos). fps_low: os 10% piores momentos.
"""

import os
import re
from datetime import datetime
from pathlib import Path

from ldr.stats import percentil

MARCAS = ["panicked at", "memory allocation of", "stack overflow", "exception_access_violation", "0xc0000005",
          "0x80000003", "0xc0000409", "fatal error", "unhandled exception", "device removed", "dxgi_error_device",
          "host gpu failure", "command list did not close"]
DURAS = ["device removed", "dxgi_error_device", "memory allocation of", "host gpu failure", "command list did not close"]

QUADRO = re.compile(r"\b(\d+(?:\.\d+)?) fps, (\d+(?:\.\d+)?) ms/frame\b.*?(\d+) draws/frame")
LEGENDA = re.compile(r"donnie (\d+) fps(?: \(frame gen (\d+) fps\))? (\d+(?:\.\d+)?) ms/frame (\d+) draws/frame")
HORA = re.compile(r"^(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d+)?)Z?")
ENDERECO = re.compile(r"donnie-image-[0-9a-f]+\.dll\+(0x[0-9a-f]+)", re.I)
CHAVE = re.compile(r"\b(DONNIE_[A-Z0-9_]+)=([^\s,;]*)")

AQUECIMENTO_S = 180
MUNDO_DRAWS = 500


def linha_de_queda(linhas):
    for linha in reversed(linhas[-400:]):
        low = linha.lower()
        if "first-chance" in low or "first chance" in low:
            continue
        if any(m in low for m in MARCAS):
            return linha.strip()
    return None


def queda_dura(linha):
    low = (linha or "").lower()
    return any(m in low for m in DURAS)


def codigo_de_queda(codigo):
    u = codigo & 0xFFFFFFFF
    return (u & 0xF0000000) == 0xC0000000 or u in (0x80000003, 0x887A0005, 0x887A0006, 0x887A0007, 3)


def _hora(linha):
    m = HORA.match(linha)
    if not m:
        return None
    try:
        return datetime.fromisoformat(m[1]).timestamp()
    except ValueError:
        return None


def analisar(texto, codigo_saida=None, minutos_processo=None):
    """O resultado de uma partida a partir do texto do log (e do código de saída, quando há)."""
    linhas = texto.replace("\r", "").split("\n")
    quadros = []  # (hora, fps, draws)
    primeira = ultima = None
    for linha in linhas:
        t = _hora(linha)
        if t is not None:
            primeira = primeira if primeira is not None else t
            ultima = t
        m = QUADRO.search(linha)
        if m:
            quadros.append((t, float(m[1]), int(m[3])))
    queda = linha_de_queda(linhas)
    if codigo_saida is not None:
        if codigo_saida == 0 and queda and not queda_dura(queda):
            queda = None  # erro tratado: saiu normal
        elif queda is None and codigo_de_queda(codigo_saida):
            queda = f"O jogo saiu com o código 0x{codigo_saida & 0xFFFFFFFF:08X}."
    viu_jogo = any(d >= MUNDO_DRAWS for _, _, d in quadros) or bool(quadros)
    minutos = minutos_processo
    if minutos is None and primeira is not None and ultima is not None:
        minutos = (ultima - primeira) / 60
    inicio = next((t for t, _, d in quadros if t is not None and d >= MUNDO_DRAWS), None)
    jogando = [f for t, f, d in quadros if d >= MUNDO_DRAWS and (inicio is None or t is None or t - inicio >= AQUECIMENTO_S)
               and f <= 240]
    resultado = "nao_abriu" if not viu_jogo and (minutos or 0) < 1.5 else ("caiu" if queda else "ok")
    end = ENDERECO.search(queda or "") or next((ENDERECO.search(x) for x in reversed(linhas[-200:]) if ENDERECO.search(x)), None)
    chaves = {}
    for linha in linhas[:300]:
        for k, v in CHAVE.findall(linha):
            chaves.setdefault(k, v)
    return {
        "resultado": resultado,
        "queda": queda,
        "endereco": end[1].lower() if end else None,
        "minutos": None if minutos is None else round(minutos, 1),
        "fps_avg": round(sum(jogando) / len(jogando), 1) if jogando else None,
        "fps_low": round(percentil(jogando, 0.10), 1) if jogando else None,
        "amostras": len(jogando),
        "quadros": len(quadros),
        "chaves": chaves,
    }


LIMITE = 64 << 20


def ler(caminho):
    """O texto do log; um log enorme vira o começo (as opções da partida) mais os últimos 64 MB (a queda)."""
    tam = os.path.getsize(caminho)
    with open(caminho, "rb") as f:
        if tam <= LIMITE:
            dados = f.read()
        else:
            cabeca = f.read(1 << 20)
            f.seek(tam - LIMITE)
            dados = cabeca + b"\n" + f.read()
    return dados.decode("utf-8", "replace")


def mais_novo(pasta, desde=None):
    """O .log/.txt mais novo da pasta (escrito depois de 'desde', quando dado)."""
    p = Path(pasta)
    if not p.is_dir():
        return None
    arqs = [f for f in p.iterdir() if f.is_file() and f.suffix.lower() in (".log", ".txt")]
    arqs.sort(key=lambda f: f.stat().st_mtime, reverse=True)
    for f in arqs:
        if desde is None or f.stat().st_mtime >= desde - 5:
            return f
        break
    return None


# ------------------------------------------------------------------ endereços conhecidos (docs/crash-addresses.md)

def enderecos_conhecidos(md):
    """{'0x2219650': {'titulo': ..., 'texto': ...}} a partir do crash-addresses.md do Donnie."""
    out, atual, buf = {}, None, []
    for linha in md.splitlines():
        m = re.match(r"^##\s+`\+?(0x[0-9a-fA-F]+)`:?\s*(.*)", linha)
        if m:
            if atual:
                out[atual[0]]["texto"] = "\n".join(buf).strip()
            atual, buf = (m[1].lower(), m[2]), []
            out[m[1].lower()] = {"titulo": m[2].strip()}
        elif atual:
            buf.append(linha)
    if atual:
        out[atual[0]]["texto"] = "\n".join(buf).strip()
    return out
