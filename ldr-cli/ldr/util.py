"""Saída (texto ou JSON), cores, erros e pequenas ajudas comuns."""

import json
import os
import re
import sys
import time


class LdrErro(Exception):
    """Erro que o usuário entende: a mensagem vai para a tela, sem traceback. codigo: o código de saída."""

    def __init__(self, msg, codigo=2, dica=None):
        super().__init__(msg)
        self.codigo = codigo
        self.dica = dica


from ldr import ui


class _Cor:
    """util.COR: se a saída tem cor agora (o ui decide, e muda se o ambiente mudar)."""

    def __bool__(self):
        return bool(ui.E.cor)


COR = _Cor()
_NOMES = {"rosa", "laranja", "verde", "amarelo", "vermelho", "cinza", "azul", "roxo", "ciano", "branco"}


def cor(texto, nome):
    if nome == "negrito":
        return ui.negrito(texto)
    return ui.pinta(texto, nome) if nome in _NOMES else str(texto)


def titulo(texto):
    """O título de uma tela (a seção com o traço até o fim)."""
    return ui.secao(texto)


def veredito_cor(v):
    return ui.NIVEL_COR.get(v, "branco")


def tabela(linhas, colunas, titulos=None, **kw):
    """Tabela: linhas = lista de dicts; colunas = chaves (mede com as cores; ui.tabela)."""
    return ui.tabela(linhas, colunas, titulos, **kw)


def fmt(v):
    if v is None:
        return "-"
    if isinstance(v, bool):
        return "sim" if v else "não"
    if isinstance(v, float):
        return f"{v:.3f}".rstrip("0").rstrip(".") if abs(v) < 1 else f"{v:.1f}"
    return str(v)


def pct(v, casas=1):
    return "-" if v is None else f"{v * 100:.{casas}f}%"


def emitir(dados, texto=None, como_json=False):
    """Imprime o resultado: JSON (agentes, --json) ou o texto feito por texto(dados)."""
    if como_json or texto is None:
        print(json.dumps(dados, ensure_ascii=False, indent=2, default=str))
    else:
        s = texto(dados)
        if s:
            from ldr import ui

            print(ui.refluir(s) if sys.stdout.isatty() else s)


def duracao(s):
    """'7d', '12h', '30m', '2w' ou um número de dias -> segundos."""
    m = re.fullmatch(r"\s*(\d+(?:\.\d+)?)\s*([smhdw]?)\s*", str(s))
    if not m:
        raise LdrErro(f"duração inválida: {s} (use 7d, 12h, 30m)")
    n, u = float(m[1]), m[2] or "d"
    return n * {"s": 1, "m": 60, "h": 3600, "d": 86400, "w": 7 * 86400}[u]


def iso(ts=None):
    return time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime(ts if ts is not None else time.time()))


def versao_tupla(v):
    """'v0.2.10' / 'donnie-v0.2.1' / '0.2.1-teste.3' -> tupla comparável (0, 2, 1, 3)."""
    nums = re.findall(r"\d+", re.sub(r"^[^\d]*", "", str(v)))
    return tuple(int(n) for n in nums) or (0,)


def so_versao(tag):
    """'donnie-v0.2.0' -> '0.2.0'; 'donnieteste-v0.2.1.2' -> '0.2.1.2'."""
    m = re.search(r"v?(\d+(?:\.\d+)*(?:[-+][0-9A-Za-z.-]+)?)$", str(tag))
    return m[1] if m else str(tag)
