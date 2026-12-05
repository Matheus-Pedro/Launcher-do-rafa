"""A configuração do LDR CLI: um JSON na pasta do LDR (%APPDATA%\\ldr no Windows, ~/.config/ldr no resto, ou LDR_HOME).

Nenhum segredo fica aqui: a chave de leitura do painel vem só da variável LDR_PAINEL_CHAVE, e o token do GitHub de
GH_TOKEN/GITHUB_TOKEN.
"""

import json
import os
import secrets
from pathlib import Path

from ldr.util import LdrErro

PAINEL_PADRAO = "https://automate-online.hr91bv.easypanel.host"  # o OnlineUrl padrão do launcher (Config.cs)

PADRAO = {
    "papel": "tester",          # tester | dev
    "jogo": "",                 # pasta do jogo (onde está o game_scarlett_master.exe)
    "canal": "estavel",         # estavel | teste
    "placa": "auto",            # auto | nvidia | amd: qual pacote do Donnie
    "painel": PAINEL_PADRAO,
    "enviar": None,             # None = perguntar na primeira partida; True/False = a resposta
    "manter_versoes": 3,        # quantas versões instaladas guardar (a em uso nunca sai)
    "backup_saves": True,       # copia os saves antes de cada partida
    "repo_donnie": "",          # dev: o checkout do RParagon/Donnie
    "repo_launcher": "",        # dev: o checkout do RParagon/Launcher-do-rafa
    "perfil": "meu-pc",         # o perfil deste PC (ldr perfil): chaves DONNIE_* que vão em toda partida
    "donnie_repo": "RParagon/Donnie",
    "launcher_repo": "RParagon/Launcher-do-rafa",
}

CHAVES_TEXTO = {"papel": ("tester", "dev"), "canal": ("estavel", "teste"), "placa": ("auto", "nvidia", "amd")}


def home():
    env = os.environ.get("LDR_HOME")
    if env:
        return Path(env)
    if os.name == "nt" and os.environ.get("APPDATA"):
        return Path(os.environ["APPDATA"]) / "ldr"
    return Path(os.environ.get("XDG_CONFIG_HOME") or Path.home() / ".config") / "ldr"


def arquivo():
    return home() / "config.json"


def carregar():
    cfg = dict(PADRAO)
    f = arquivo()
    if f.exists():
        try:
            cfg.update(json.loads(f.read_text(encoding="utf-8")))
        except ValueError as e:
            raise LdrErro(f"{f} está estragado ({e}); apague ou conserte o arquivo") from e
    if not cfg.get("tester_id"):
        # um código aleatório deste PC, só para juntar as partidas dos dois lados de um teste (o servidor guarda o hash)
        cfg["tester_id"] = secrets.token_hex(12)
        salvar(cfg)
    return cfg


def salvar(cfg):
    f = arquivo()
    f.parent.mkdir(parents=True, exist_ok=True)
    tmp = f.with_suffix(".tmp")
    tmp.write_text(json.dumps(cfg, ensure_ascii=False, indent=2), encoding="utf-8")
    os.replace(tmp, f)


def definir(cfg, chave, valor):
    if chave not in PADRAO:
        raise LdrErro(f"opção desconhecida: {chave}", dica="opções: " + ", ".join(sorted(PADRAO)))
    if chave in CHAVES_TEXTO and valor not in CHAVES_TEXTO[chave]:
        raise LdrErro(f"{chave} aceita: {', '.join(CHAVES_TEXTO[chave])}")
    atual = PADRAO[chave]
    if isinstance(atual, bool) or chave == "enviar":
        valor = {"sim": True, "true": True, "1": True, "nao": False, "não": False, "false": False, "0": False}.get(
            str(valor).lower(), None)
        if valor is None:
            raise LdrErro(f"{chave} aceita sim ou não")
    elif isinstance(atual, int):
        try:
            valor = int(valor)
        except ValueError as e:
            raise LdrErro(f"{chave} precisa ser um número") from e
    cfg[chave] = valor
    salvar(cfg)
    return cfg


def chave_painel():
    return os.environ.get("LDR_PAINEL_CHAVE", "").strip()


def token_github():
    return (os.environ.get("GH_TOKEN") or os.environ.get("GITHUB_TOKEN") or "").strip()


def pasta(nome):
    p = home() / nome
    p.mkdir(parents=True, exist_ok=True)
    return p
