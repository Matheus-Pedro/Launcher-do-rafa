"""O que o repositório do Donnie declara em .ldr/ (versionado junto do código):

  .ldr/release.toml        quais arquivos e textos são "medição" (o que o launcher lê para contar quedas e FPS)
  .ldr/medicao.toml        as versões em que a forma de medir mudou (o "caiu" não se compara através delas)
  .ldr/experimentos/*.toml os experimentos A/B (ldr experimento)

Sem o arquivo (ou sem o checkout), valem os padrões daqui.
"""

import tomllib
from pathlib import Path

from ldr.util import LdrErro, versao_tupla

MEDICAO_PADRAO = {
    "arquivos": [
        "crates/donnie-loader/src/crash.rs",
        "crates/donnie-core/src/logging.rs",
        "amd/crates/donnie-loader/src/crash.rs",
    ],
    # trechos que, numa linha mudada, mexem no que o launcher lê do log ou da janela
    "padroes": ["ms/frame", "draws/frame", "crashes.log", "panicked at", "unhandled exception"],
}

# mudanças de comportamento que não são chaves: os modos e a configuração recomendada do F1
COMPORTAMENTO_PADRAO = {
    "crates/donnie-gpu/src/host/menu.rs": [r"\bmode\(\[", r'\("DONNIE_[A-Z0-9_]+",\s*"[^"]*"\)'],
}

MUDANCAS_PADRAO = [
    {"port": "donnie", "versao": "0.1.6", "o_que": "a queda passou a ir também para o log da partida (commit 8174411)"},
    {"port": "donnieamd", "versao": "0.1.6", "o_que": "a queda passou a ir também para o log da partida"},
]


def _ler(caminho):
    try:
        return tomllib.loads(Path(caminho).read_text(encoding="utf-8"))
    except FileNotFoundError:
        return None
    except tomllib.TOMLDecodeError as e:
        raise LdrErro(f"{caminho}: TOML inválido ({e})") from e


def medicao(repo):
    d = _ler(Path(repo) / ".ldr" / "release.toml") if repo else None
    m = dict(MEDICAO_PADRAO)
    if d and isinstance(d.get("medicao"), dict):
        m.update({k: v for k, v in d["medicao"].items() if k in m})
    return m


def comportamento(repo):
    d = _ler(Path(repo) / ".ldr" / "release.toml") if repo else None
    c = dict(COMPORTAMENTO_PADRAO)
    if d and isinstance(d.get("comportamento"), dict):
        c.update(d["comportamento"])
    return c


def mudancas_de_medicao(repo=None, texto=None):
    d = tomllib.loads(texto) if texto else (_ler(Path(repo) / ".ldr" / "medicao.toml") if repo else None)
    return list(d.get("mudanca", [])) if d else list(MUDANCAS_PADRAO)


def medicao_entre(mudancas, port, a, b):
    """As mudanças de medição do port entre as versões a (exclusiva) e b (inclusiva), em qualquer ordem."""
    lo, hi = sorted([versao_tupla(a), versao_tupla(b)])
    return [m for m in mudancas if m.get("port") == port and lo < versao_tupla(m.get("versao", "0")) <= hi]
