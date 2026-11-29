#!/usr/bin/env python3
"""
Contador de online do Launcher do Rafa: quantos estão com o launcher aberto e quantos estão jogando agora.

Cada launcher aberto manda, a cada 60 segundos, um "estou aqui" com um código anônimo (gerado ao acaso na
instalação, sem nome, PC ou nada da pessoa), o port escolhido e se o jogo está aberto. Quem não mandar nada por
2 minutos e meio sai da conta. Ao fechar, o launcher avisa e sai na hora.

Só a biblioteca padrão do Python 3 (nenhum pip install). Tudo fica na memória: reiniciou, em um minuto a conta
volta sozinha. Nenhum IP é guardado em disco (só na memória, para limitar quantos códigos cada IP pode mandar).

    POST /ping   {"id": "<32 hex>", "port": "nvidia|amd|sixmoon|coolfox", "playing": true|false}
    POST /bye    {"id": "<32 hex>"}
    GET  /online
      → {"online": 248, "playing": 97, "ports": {"nvidia": {"online": 120, "playing": 50}, ...}, "peak": 310}

Uso:  python3 online.py [--host 0.0.0.0] [--port 8787]
"""

import argparse
import json
import os
import re
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

WINDOW = 150            # segundos sem "estou aqui" até sair da conta (o launcher manda a cada 60)
MAX_IDS = 200_000       # teto de códigos na memória (proteção)
MAX_IDS_PER_IP = 8      # uma casa com vários PCs passa; alguém inventando códigos para inflar a conta, não
MAX_BODY = 1024
PORTS = {"nvidia", "amd", "sixmoon", "coolfox"}
ID_RE = re.compile(r"^[0-9a-f]{32}$")
TRUST_PROXY = os.environ.get("TRUST_PROXY") == "1"

lock = threading.Lock()
seen = {}               # id -> (quando, port, jogando, ip)
peak = {"online": 0, "playing": 0}


def prune(now):
    for k in [k for k, v in seen.items() if now - v[0] > WINDOW]:
        del seen[k]


def counts():
    ports = {p: {"online": 0, "playing": 0} for p in sorted(PORTS)}
    online = playing = 0
    for _, port, is_playing, _ in seen.values():
        online += 1
        ports[port]["online"] += 1
        if is_playing:
            playing += 1
            ports[port]["playing"] += 1
    peak["online"] = max(peak["online"], online)
    peak["playing"] = max(peak["playing"], playing)
    return {"online": online, "playing": playing, "ports": ports, "peak": peak["online"]}


class Handler(BaseHTTPRequestHandler):
    server_version = "LauncherDoRafaOnline/1"
    protocol_version = "HTTP/1.1"
    timeout = 10  # conexão parada (pedido pela metade) é derrubada: não prende uma thread para sempre

    def log_message(self, *_):
        pass  # sem log de cada pedido (nem de IP)

    def client_ip(self):
        # atrás de um proxy com HTTPS (Easypanel/Traefik, Caddy, nginx), o IP de verdade vem no X-Forwarded-For.
        # TRUST_PROXY=1 (o Dockerfile liga) diz que sempre tem um proxy na frente; senão, só confia vindo do próprio PC.
        fwd = self.headers.get("X-Forwarded-For", "")
        if fwd and (TRUST_PROXY or self.client_address[0] in ("127.0.0.1", "::1")):
            return fwd.split(",")[0].strip()
        return self.client_address[0]

    def reply(self, code, obj):
        body = json.dumps(obj, separators=(",", ":")).encode()
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.send_header("Access-Control-Allow-Origin", "*")
        self.end_headers()
        self.wfile.write(body)

    def read_json(self):
        try:
            n = int(self.headers.get("Content-Length", "0"))
        except ValueError:
            return None
        if n <= 0 or n > MAX_BODY:
            return None
        try:
            data = json.loads(self.rfile.read(n))
            return data if isinstance(data, dict) else None
        except (ValueError, UnicodeDecodeError):
            return None

    def do_GET(self):
        if self.path.split("?")[0] in ("/online", "/"):
            with lock:
                now = time.time()
                prune(now)
                self.reply(200, counts())
        else:
            self.reply(404, {"erro": "não existe"})

    def do_POST(self):
        path = self.path.split("?")[0]
        data = self.read_json()
        if data is None or not ID_RE.match(str(data.get("id", ""))):
            self.reply(400, {"erro": "pedido inválido"})
            return
        uid = data["id"]
        ip = self.client_ip()
        with lock:
            now = time.time()
            prune(now)
            if path == "/bye":
                seen.pop(uid, None)
                self.reply(200, counts())
                return
            if path != "/ping":
                self.reply(404, {"erro": "não existe"})
                return
            port = data.get("port") if data.get("port") in PORTS else "nvidia"
            playing = data.get("playing") is True
            if uid not in seen:
                if len(seen) >= MAX_IDS or sum(1 for v in seen.values() if v[3] == ip) >= MAX_IDS_PER_IP:
                    self.reply(429, counts())
                    return
            seen[uid] = (now, port, playing, ip)
            self.reply(200, counts())


def main():
    ap = argparse.ArgumentParser(description="Contador de online do Launcher do Rafa")
    ap.add_argument("--host", default="0.0.0.0")
    ap.add_argument("--port", type=int, default=int(os.environ.get("PORT", "8787")))
    a = ap.parse_args()
    httpd = ThreadingHTTPServer((a.host, a.port), Handler)
    httpd.daemon_threads = True
    print(f"Contador de online ouvindo em {a.host}:{a.port}", flush=True)
    httpd.serve_forever()


if __name__ == "__main__":
    main()
