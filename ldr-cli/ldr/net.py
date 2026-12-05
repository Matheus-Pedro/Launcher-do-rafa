"""HTTP com a biblioteca padrão: JSON, downloads com progresso e conferência de SHA-256, e a API do GitHub."""

import hashlib
import json
import os
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

from ldr import VERSION
from ldr.config import token_github
from ldr import ui
from ldr.util import LdrErro

UA = f"ldr-cli/{VERSION}"


def _pedido(url, dados=None, headers=None, metodo=None):
    h = {"User-Agent": UA, "Accept": "application/json"}
    h.update(headers or {})
    corpo = None
    if dados is not None:
        corpo = json.dumps(dados).encode()
        h["Content-Type"] = "application/json"
    return urllib.request.Request(url, data=corpo, headers=h, method=metodo)


def json_de(url, dados=None, headers=None, timeout=30, tentativas=3):
    """GET (ou POST com dados) que devolve JSON. Tenta de novo em erro de rede e 5xx."""
    ultimo = None
    for i in range(tentativas):
        try:
            with urllib.request.urlopen(_pedido(url, dados, headers), timeout=timeout) as r:
                return json.loads(r.read().decode("utf-8") or "null")
        except urllib.error.HTTPError as e:
            corpo = e.read().decode("utf-8", "replace")[:300]
            if e.code < 500 or i == tentativas - 1:
                raise LdrErro(f"{url.split('?')[0]}: HTTP {e.code} {corpo}".strip(), codigo=3) from e
            ultimo = e
        except (urllib.error.URLError, TimeoutError, ConnectionError) as e:
            ultimo = e
        time.sleep(1.5 * (i + 1))
    raise LdrErro(f"sem conexão com {urllib.parse.urlparse(url).netloc}: {ultimo}", codigo=3)


def texto_de(url, headers=None, timeout=30):
    h = {"User-Agent": UA}
    h.update(headers or {})
    try:
        with urllib.request.urlopen(urllib.request.Request(url, headers=h), timeout=timeout) as r:
            return r.read().decode("utf-8", "replace")
    except urllib.error.HTTPError as e:
        raise LdrErro(f"{url}: HTTP {e.code}", codigo=3) from e
    except (urllib.error.URLError, TimeoutError) as e:
        raise LdrErro(f"sem conexão: {url} ({e})", codigo=3) from e


def baixar(url, destino, sha256=None, mostrar=True):
    """Baixa para destino (via .parcial) e confere o SHA-256 quando dado. Devolve o hash."""
    parcial = str(destino) + ".parcial"
    h = hashlib.sha256()
    try:
        with urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": UA}), timeout=60) as r, \
                open(parcial, "wb") as f:
            total = int(r.headers.get("Content-Length") or 0)
            barra = ui.Progresso(os.path.basename(str(destino))[:40], total) if mostrar else None
            while True:
                bloco = r.read(1 << 20)
                if not bloco:
                    break
                f.write(bloco)
                h.update(bloco)
                if barra:
                    barra.avancar(len(bloco))
        if barra:
            barra.fim()
    except (urllib.error.URLError, TimeoutError) as e:
        try:
            os.remove(parcial)
        except OSError:
            pass
        raise LdrErro(f"o download falhou: {e}", codigo=3) from e
    got = h.hexdigest()
    if sha256 and got.lower() != sha256.lower():
        os.remove(parcial)
        raise LdrErro(f"o arquivo baixado não confere (SHA-256 {got[:12]}…, esperado {sha256[:12]}…); nada foi instalado",
                      codigo=4)
    os.replace(parcial, destino)
    return got


# ------------------------------------------------------------------ GitHub

API = "https://api.github.com"


def gh(caminho, **params):
    q = ("?" + urllib.parse.urlencode(params)) if params else ""
    h = {"Accept": "application/vnd.github+json", "X-GitHub-Api-Version": "2022-11-28"}
    tok = token_github()
    if tok:
        h["Authorization"] = f"Bearer {tok}"
    try:
        return json_de(f"{API}/{caminho.lstrip('/')}{q}", headers=h)
    except LdrErro as e:
        if "HTTP 403" in str(e) and "rate limit" in str(e).lower():
            raise LdrErro("limite da API do GitHub (60 por hora sem token)", codigo=3,
                          dica="defina GH_TOKEN com um token (só leitura de repositórios públicos basta)") from e
        raise


def gh_existe(caminho):
    """None quando 404 (repositório fora do ar), senão o JSON."""
    try:
        return gh(caminho)
    except LdrErro as e:
        if "HTTP 404" in str(e) or "HTTP 451" in str(e):
            return None
        raise


def releases(repo, por_pagina=100):
    return gh(f"repos/{repo}/releases", per_page=por_pagina)


def bruto(repo, caminho, ref="main"):
    """Um arquivo do repositório (raw.githubusercontent.com)."""
    return texto_de(f"https://raw.githubusercontent.com/{repo}/{ref}/{caminho}")
