#!/usr/bin/env python3
"""
Contador de online do Launcher do Rafa: quantos estão com o launcher aberto e quantos estão jogando agora,
em tempo real.

Cada launcher aberto:
  - manda um "estou aqui" (POST /ping) com um código anônimo (sorteado na instalação, sem nome, PC ou nada da
    pessoa), o port escolhido e se o jogo está aberto: ao abrir, quando o jogo abre ou fecha, e a cada 25 s;
  - fica com uma conexão aberta em GET /stream (Server-Sent Events): o servidor manda a conta nova na hora em que
    alguém entra, sai, abre ou fecha o jogo. Se essa conexão cai (fechou o launcher, o PC desligou, a internet
    caiu), aquele código sai da conta na hora.
Quem não mandar nada por 75 s também sai (versões antigas do launcher só mandam o ping, a cada 60 s).

Também as estrelas do repositório no GitHub: o servidor pergunta a cada 2 minutos (uma consulta para todo mundo,
em vez de cada launcher gastar as 60 por hora que o GitHub deixa) e manda junto, no campo "stars".

Só a biblioteca padrão do Python 3 (nenhum pip install). Tudo fica na memória: reiniciou, em segundos a conta
volta sozinha (os launchers reconectam). Nenhum IP é guardado em disco (só na memória, para limitar quantos
códigos cada IP pode mandar).

    POST /ping    {"id": "<32 hex>", "port": "nvidia|amd|sixmoon|donnie|donnieamd|darner|coolfox|foxhound|vamd|mandy|jaxenv|scarlett|revictory|oldwolf|belobug|larp|larpamd|sandbar|minivi|turing|leila|whipamd|whipnv|xmem", "playing": true|false}
    POST /bye     {"id": "<32 hex>"}
    GET  /online  → {"online": 248, "playing": 97, "ports": {"nvidia": {"online": 120, "playing": 50}, ...}, "peak": 310,
                     "stars": 163}
    GET  /stream?id=<32 hex>  → text/event-stream: "data: <o mesmo JSON do /online>" a cada mudança

Relatórios (relatorios.py): os erros agrupados e as partidas (funcionou ou não, com FPS), num SQLite.
    POST /report   um erro (com o fim do log)
    POST /session  uma partida: {"result": "ok|caiu|nao_abriu", "minutes", "fps_avg", "fps_low", "fps_fg", "gpu", "cpu", ...}
    GET  /compat?gpu=<placa>   público: por port, quantos PCs com essa placa rodaram / não abriram, e o FPS médio
    GET  /painel?key=<ADMIN_KEY>[&dias=30]      o painel (compatibilidade por placa e os erros mais comuns)
    GET  /api/resumo?key=<ADMIN_KEY>[&dias=30]  o mesmo, em JSON
    GET  /doar/ativo · POST /doar {"valor": 10} · GET /doar/status?id=   caixinha de Natal (doacao.py, MP_ACCESS_TOKEN)
    GET  /doar/mural?uid= · POST /doar/mensagem {"id", "apelido", "mensagem"}   o mural de quem ajudou (só com Pix pago)
    POST /doar/reagir {"id", "uid", "emoji"}                              liga/desliga uma reação no mural
    POST /doar/paypal {"valor": 5} · GET /doar/paypal/volta · /doar/paypal/cancelou   a caixinha pelo PayPal (paypal.py)
    GET  /videos?port=&uid= · POST /videos/pix · POST /videos/enviar · GET /videos/arquivo/<id>   vídeos dos ports (videos.py)
    GET  /api/videos · /api/videos/arquivo?id= · /api/videos/decidir?id=&ok=1|0 · /api/videos/remover?id= (senha)
    GET  /api/mural · /api/mural/ocultar?pid=&oculto=1|0 (senha)          moderar o mural
    POST /reportes/enviar · POST /reportes/print?id=&token=&n= · GET /reportes/meus?uid=   reports com prints (reportes.py)
    GET  /api/reportes · /api/reportes/print?id=&n= · /api/reportes/log?id= · /api/reportes/status?id=&status=
         /api/reportes/lido?id= · /api/reportes/apagar?id= · /api/reportes/bloquear?id=&on=1|0 · /api/reportes/liberar?pc=
         POST /api/reportes/responder (senha)
    GET  /api/whiplash · POST /api/whiplash/compilar {"fonte", "versao", "sha256", "forcar"} (senha)   compilar o Whiplash
    GET  /problemas?port=<port>&days=7          público: os problemas mais comuns de um port, juntos e anônimos
    GET  /api/logs?key=<ADMIN_KEY>&sig=<tipo>   os logs de exemplo de um tipo de erro
    GET  /api/boletim?key=<ADMIN_KEY>[&enviar=1] o boletim do dia de agora (com enviar=1, manda no Discord)
    GET  /api/mapa[?port=]                       o mapa ao vivo (geo.py): online por país e por cidade (3 PCs ou mais), sem IP
    GET  /painel/mundo.json                      o desenho do mapa-múndi do painel (Natural Earth, domínio público)

Uso:  python3 online.py [--host 0.0.0.0] [--port 8787]
"""

import argparse
import datetime
import hashlib
import html
import hmac
import json
import os
import re
import select
import socket
import threading
import time
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

import boletim
import doacao
import extras
import geo
import paypal
import reportes
import videos
import whiplash
import relatorios
import testes

WINDOW = 75             # segundos sem "estou aqui" até sair da conta (o launcher novo manda a cada 25, o antigo a cada 60)
KEEPALIVE = 15          # o /stream manda um comentário vazio a cada 15 s: o proxy não fecha e uma conexão morta aparece
MAX_IDS = 200_000       # teto de códigos na memória (proteção)
MAX_IDS_PER_IP = 8      # uma casa com vários PCs passa; alguém inventando códigos para inflar a conta, não
MAX_STREAMS = 5_000     # teto de conexões abertas no /stream (cada uma é uma thread)
MAX_BODY = 1024
MAX_REPORT = 700_000    # um relatório de erro, com o fim do log
REPORTS_PER_HOUR = 30   # por IP (relatórios de erro + partidas): ninguém enche o banco
PORTS = {"nvidia", "amd", "sixmoon", "donnie", "donnieamd", "darner", "coolfox", "foxhound", "vamd", "mandy", "jaxenv", "scarlett", "revictory", "oldwolf", "belobug", "larp", "larpamd", "sandbar", "minivi", "turing", "leila", "whipamd", "whipnv", "xmem"}
ID_RE = re.compile(r"^[0-9a-f]{32}$")
TRUST_PROXY = os.environ.get("TRUST_PROXY") == "1"
GITHUB_REPO = os.environ.get("GITHUB_REPO", "RParagon/Launcher-do-rafa")  # de onde vêm as estrelas
GITHUB_TOKEN = os.environ.get("GITHUB_TOKEN", "")
# chave só de leitura do painel (opcional): no cabeçalho "Authorization: Bearer <chave>", abre só as leituras da API
# (resumo, reports com prints e logs, logs de erro). Não responde, não apaga, não publica nem dispara nada. Serve para
# um assistente (ou outra ferramenta) ler os reports sem a senha do painel. Vazio = desligada.
READ_KEY = os.environ.get("PAINEL_LEITURA_KEY", "")
READ_ONLY_PATHS = {"/api/resumo", "/api/testes", "/api/testes/lista", "/api/logs", "/api/reportes", "/api/reportes/print", "/api/reportes/log", "/api/whiplash", "/api/comparar", "/api/mapa"}  # opcional: com ele, 5000 consultas por hora em vez de 60
STARS_EVERY = 120

lock = threading.Lock()
changed = threading.Condition(lock)  # avisa os /stream que a conta mudou
seen = {}               # id -> (quando, port, jogando, ip)
streams = {}            # id -> quantas conexões /stream abertas com esse código
open_streams = [0]
peak = {"online": 0, "playing": 0}
version = [0]           # sobe a cada mudança na conta
sent_by_ip = {}         # ip -> [hora, quantos relatórios nessa hora] (só na memória)
login_tries = {}        # ip -> (janela de 15 min, tentativas de senha)
HERE = os.path.dirname(os.path.abspath(__file__))


def painel_file(name):
    """painel.html e painel.js, ao lado deste arquivo (lidos a cada pedido: dá para mexer sem reiniciar)."""
    with open(os.path.join(HERE, name), "rb") as f:
        return f.read()


def login_page(error):
    """A tela de entrada do painel (a senha vai num formulário, não no endereço)."""
    msg = f'<p class="err">{html.escape(error)}</p>' if error else ""
    return f"""<!doctype html><html lang="pt-BR"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Painel · Launcher do Rafa</title><style>
:root{{color-scheme:dark}}body{{margin:0;min-height:100vh;display:grid;place-items:center;background:#0d0619;color:#efefef;
font:15px/1.5 system-ui,-apple-system,"Segoe UI",sans-serif}}form{{background:#171026;border:1px solid rgba(255,255,255,.1);
border-radius:16px;padding:28px;width:min(340px,calc(100vw - 32px));box-sizing:border-box}}h1{{margin:0 0 4px;font-size:16px;
letter-spacing:2px;color:#ff7aa2}}p{{margin:0 0 18px;color:#9c9c9c;font-size:13px}}label{{display:block;font-size:12px;color:#9c9c9c;
margin-bottom:6px}}input{{width:100%;box-sizing:border-box;padding:10px 12px;border-radius:10px;border:1px solid rgba(255,255,255,.18);
background:#0d0619;color:#efefef;font:inherit}}input:focus{{outline:2px solid #ff7aa2;outline-offset:1px}}button{{margin-top:14px;width:100%;
padding:10px;border:0;border-radius:10px;background:linear-gradient(135deg,#ff2a6d,#ff8f3d);color:#fff;font:600 14px system-ui;cursor:pointer}}
.err{{color:#ff8a8a;margin:10px 0 0}}</style>
<form method="post" action="/painel/entrar"><h1>PAINEL DO LAUNCHER</h1><p>Compatibilidade, desempenho e erros.</p>
<label for="s">Senha</label><input id="s" name="senha" type="password" autocomplete="current-password" autofocus required>
<button type="submit">Entrar</button>{msg}</form></html>"""
stars = [None]          # estrelas do repositório (None = ainda não deu para saber)


def bump():
    """A conta (pode ter) mudado: acorda os /stream. Chamar com o lock na mão."""
    version[0] += 1
    changed.notify_all()


def prune(now):
    """Tira quem sumiu (sem ping há WINDOW s e sem /stream aberto). Chamar com o lock na mão."""
    gone = [k for k, v in seen.items() if now - v[0] > WINDOW and not streams.get(k)]
    for k in gone:
        del seen[k]
    if gone:
        bump()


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
    boletim.note_counts(online, playing)
    out = {"online": online, "playing": playing, "ports": ports, "peak": peak["online"]}
    if stars[0] is not None:
        out["stars"] = stars[0]
    return out


def stars_loop():
    """A cada 2 minutos, as estrelas do repositório no GitHub. Mudou: os /stream mandam na hora."""
    while True:
        try:
            req = urllib.request.Request(f"https://api.github.com/repos/{GITHUB_REPO}",
                                         headers={"Accept": "application/vnd.github+json", "User-Agent": "LauncherDoRafaOnline"})
            if GITHUB_TOKEN:
                req.add_header("Authorization", f"Bearer {GITHUB_TOKEN}")
            with urllib.request.urlopen(req, timeout=15) as r:
                n = int(json.load(r)["stargazers_count"])
            with lock:
                if stars[0] != n:
                    stars[0] = n
                    bump()
        except Exception:
            pass  # GitHub fora ou no limite: fica com o último número
        time.sleep(STARS_EVERY)


# O vigia dos ports: de quantos em quantos minutos cada workflow de backup/compilação tem de ter rodado. O agendamento
# do GitHub (cron) pula a maior parte dos horários num repositório com muitos workflows (em 04/12/2026 os backups "de
# hora em hora" rodaram 2 ou 3 vezes no dia, e o Leila v2 ficou horas sem entrar). Cada workflow decide sozinho se tem
# versão nova (sem nada novo, ele termina em segundos); o vigia só garante que ele rode.
WATCH_WORKFLOWS = {
    "backup-victory.yml": 60, "backup-vamd.yml": 60, "backup-xen.yml": 60, "backup-sixmoon.yml": 60,
    "backup-foxhound.yml": 60, "backup-coolfox.yml": 60, "backup-scarlett.yml": 60, "backup-darner.yml": 60,
    "build-leila.yml": 60, "build-mandy.yml": 60, "build-minivi.yml": 60, "build-oldwolf.yml": 60, "build-belobug.yml": 360, "backup-larp.yml": 60, "build-victory-nvidia.yml": 360,
    "build-revictory.yml": 60, "build-sandbar.yml": 60, "build-turing.yml": 360, "backup-codigo.yml": 360,
}
WATCH_EVERY = 10 * 60  # de quanto em quanto tempo o vigia confere


def _gh(url, method="GET", body=None):
    req = urllib.request.Request(url, method=method, data=json.dumps(body).encode() if body is not None else None,
                                 headers={"Accept": "application/vnd.github+json", "User-Agent": "LauncherDoRafaOnline",
                                          "Authorization": f"Bearer {GITHUB_TOKEN}"})
    if body is not None:
        req.add_header("Content-Type", "application/json")
    with urllib.request.urlopen(req, timeout=20) as r:
        data = r.read()
        return json.loads(data) if data else None


whiplash.configure(_gh, GITHUB_TOKEN, GITHUB_REPO)  # a aba WHIPLASH do painel dispara a compilação pelo mesmo token


def watch_loop():
    """
    Todos os ports sempre com backup e versão nova: com GITHUB_TOKEN (fine-grained, só este repositório, permissão
    Actions: leitura e escrita), a cada WATCH_EVERY o servidor olha a última execução de cada workflow de
    WATCH_WORKFLOWS e, se ela começou há mais que o prazo dele e nenhuma está na fila ou rodando, dispara o workflow
    (sem campos: o modo automático, o mesmo do agendamento). Sem token: não faz nada (fica só o cron do GitHub).
    """
    if not GITHUB_TOKEN:
        return
    time.sleep(60)
    base = f"https://api.github.com/repos/{GITHUB_REPO}/actions/workflows"
    while True:
        for wf, minutes in WATCH_WORKFLOWS.items():
            try:
                runs = (_gh(f"{base}/{wf}/runs?per_page=3") or {}).get("workflow_runs", [])
                if any(r["status"] in ("queued", "in_progress", "waiting", "pending", "requested") for r in runs):
                    continue
                last = max((datetime.datetime.fromisoformat(r["created_at"].replace("Z", "+00:00")).timestamp()
                            for r in runs), default=0)
                if time.time() - last >= minutes * 60:
                    _gh(f"{base}/{wf}/dispatches", "POST", {"ref": "main"})
                    print(f"vigia: {wf} disparado (a última execução foi há mais de {minutes} min)", flush=True)
            except Exception as e:
                print(f"vigia: não deu para conferir {wf} ({e})", flush=True)
        time.sleep(WATCH_EVERY)


REACTIONS_PER_HOUR = 120  # reações no mural por IP (separado dos relatórios)
reacted_by_ip = {}


def allow_reaction(ip):
    """No máximo REACTIONS_PER_HOUR reações por IP por hora. Chamar com o lock na mão."""
    hour = int(time.time() // 3600)
    h, n = reacted_by_ip.get(ip, (hour, 0))
    if h != hour:
        h, n = hour, 0
    if n >= REACTIONS_PER_HOUR:
        return False
    reacted_by_ip[ip] = (h, n + 1)
    if len(reacted_by_ip) > 50_000:
        for k in [k for k, v in reacted_by_ip.items() if v[0] != hour]:
            del reacted_by_ip[k]
    return True


def allow_report(ip):
    """No máximo REPORTS_PER_HOUR relatórios por IP por hora. Chamar com o lock na mão."""
    hour = int(time.time() // 3600)
    h, n = sent_by_ip.get(ip, (hour, 0))
    if h != hour:
        h, n = hour, 0
    if n >= REPORTS_PER_HOUR:
        return False
    sent_by_ip[ip] = (h, n + 1)
    if len(sent_by_ip) > 50_000:
        for k in [k for k, v in sent_by_ip.items() if v[0] != hour]:
            del sent_by_ip[k]
    return True


def cleaner():
    """Uma vez por dia: os detalhes velhos dos relatórios saem."""
    while True:
        try:
            relatorios.cleanup()
            reportes.cleanup()
        except Exception:
            pass
        time.sleep(86400)


def pruner():
    """A cada 5 s tira quem sumiu (sem isso, só sairia da conta quando chegasse algum pedido)."""
    while True:
        time.sleep(5)
        with lock:
            prune(time.time())


class Handler(BaseHTTPRequestHandler):
    server_version = "LauncherDoRafaOnline/2"
    protocol_version = "HTTP/1.1"
    timeout = 20  # conexão parada (pedido pela metade, ou um /stream que não recebe nada) é derrubada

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

    def read_body(self, limit):
        """O corpo do pedido: pelo Content-Length ou, sem ele, em pedaços (Transfer-Encoding: chunked, o jeito do
        PostAsJsonAsync do .NET). None se faltar, se vier quebrado ou se passar do limite."""
        if "chunked" in self.headers.get("Transfer-Encoding", "").lower():
            body = b""
            while True:
                line = self.rfile.readline(64)
                try:
                    size = int(line.split(b";")[0].strip(), 16)
                except ValueError:
                    return None
                if size == 0:
                    self.rfile.readline(64)  # a linha vazia do fim
                    return body or None
                if len(body) + size > limit:
                    return None
                body += self.rfile.read(size)
                self.rfile.readline(64)  # o \r\n de cada pedaço
        try:
            n = int(self.headers.get("Content-Length", "0"))
        except ValueError:
            return None
        if n <= 0 or n > limit:
            return None
        return self.rfile.read(n)

    def read_json(self, limit=MAX_BODY):
        raw = self.read_body(limit)
        if raw is None:
            return None
        try:
            data = json.loads(raw)
            return data if isinstance(data, dict) else None
        except (ValueError, UnicodeDecodeError):
            return None

    def do_GET(self):
        url = urlparse(self.path)
        if url.path in ("/online", "/"):
            with lock:
                prune(time.time())
                self.reply(200, counts())
        elif url.path == "/stream":
            self.stream(parse_qs(url.query).get("id", [""])[0])
        elif url.path == "/compat":
            self.reply(200, relatorios.compat(parse_qs(url.query).get("gpu", [""])[0][:200]))
        elif url.path == "/problemas":
            q = parse_qs(url.query)
            try:
                days = max(1, min(30, int(q.get("days", ["7"])[0])))
            except ValueError:
                days = 7
            self.reply(200, relatorios.public_issues(q.get("port", ["nvidia"])[0][:20], days))
        elif url.path == "/doar/ativo":
            # ativo: a caixinha tem algum jeito de pagar; pix e paypal: quais (o launcher antigo só olha o ativo)
            self.reply(200, {"ativo": doacao.active() or paypal.active(), "pix": doacao.active(), "paypal": paypal.active(),
                             "moeda_paypal": paypal.CURRENCY})
        elif url.path == "/doar/meta":
            # o aviso da caixinha no launcher: quantos PCs jogaram nos últimos 30 dias e a meta do PC de testes (só
            # números, nada de ninguém); a meta muda pela variável DONATION_GOAL do servidor
            try:
                goal = max(1, int(os.environ.get("DONATION_GOAL", "5000")))
            except ValueError:
                goal = 5000
            self.reply(200, {"pcs_30d": relatorios.players(30), "meta": goal, "ativo": doacao.active() or paypal.active(),
                             **doacao.totals()})
        elif url.path == "/doar/mural":
            self.reply(200, {"mensagens": doacao.mural(uid=(parse_qs(url.query).get("uid") or [""])[0]),
                             "reacoes": doacao.REACTIONS})
        elif url.path == "/doar/status":
            pid = parse_qs(url.query).get("id", [""])[0]
            code, obj = (paypal.status if paypal.is_paypal(pid) else doacao.status)(pid)
            self.reply(code, obj)
        elif url.path == "/doar/paypal/volta":
            self.send_page(200, paypal.return_page(url.query))
        elif url.path == "/doar/paypal/cancelou":
            self.send_page(200, paypal.cancel_page())
        elif url.path == "/requisitos":
            self.reply(200, relatorios.requirements(parse_qs(url.query).get("port", ["nvidia"])[0][:20]))
        elif url.path == "/recomenda":
            q = parse_qs(url.query)
            self.reply(200, relatorios.recommend(q.get("gpu", [""])[0][:200], q.get("port", ["nvidia"])[0][:20]))
        elif url.path == "/videos":
            q = parse_qs(url.query)
            self.reply(200, videos.listing(q.get("port", [""])[0][:20], q.get("uid", [""])[0]))
        elif url.path.startswith("/videos/miniatura/"):
            t = videos.thumb_of(url.path.rsplit("/", 1)[-1])
            if t:
                with open(t, "rb") as f:
                    data = f.read()
                self.send_response(200)
                self.send_header("Content-Type", "image/jpeg")
                self.send_header("Content-Length", str(len(data)))
                self.send_header("Cache-Control", "public, max-age=86400")
                self.end_headers()
                self.wfile.write(data)
            else:
                self.reply(404, {"erro": "sem miniatura"})
        elif url.path.startswith("/videos/arquivo/"):
            self.send_video(videos.file_of(url.path.rsplit("/", 1)[-1]))
        elif url.path.startswith("/v/"):
            # a página de um vídeo para o Discord (as etiquetas do Discord e o player)
            page = videos.share_page(url.path[3:].strip("/"), self.public_base())
            if page:
                self.send_page(200, page)
            else:
                self.send_page(404, "<!doctype html><meta charset=utf-8><title>Vídeo não encontrado</title><p>Esse vídeo não existe ou saiu do ar.")
        elif url.path == "/extras":
            self.reply(200, extras.public_list())
        elif url.path == "/reportes/meus":
            self.reply(200, reportes.mine(parse_qs(url.query).get("uid", [""])[0]))
        elif url.path.startswith("/extras/arquivo/"):
            self.send_video(extras.file_of(url.path.rsplit("/", 1)[-1]), "application/octet-stream")
        elif url.path in ("/painel", "/painel/app.js", "/painel/logo.png", "/painel/mundo.json", "/painel/sair", "/api/mapa", "/api/resumo", "/api/logs", "/api/boletim", "/api/mural", "/api/mural/ocultar", "/api/doacoes", "/api/comparar",
                          "/api/videos", "/api/videos/arquivo", "/api/videos/decidir", "/api/videos/remover",
                          "/api/extras", "/api/extras/remover", "/api/extras/publicar", "/api/extras/despublicar",
                          "/api/reportes", "/api/reportes/print", "/api/reportes/log", "/api/reportes/status", "/api/reportes/lido",
                          "/api/reportes/apagar", "/api/reportes/bloquear", "/api/reportes/liberar", "/api/whiplash",
                          "/api/testes", "/api/testes/lista"):
            self.admin(url.path, parse_qs(url.query))
        else:
            self.reply(404, {"erro": "não existe"})

    # ---- painel: login com senha (cookie), a página e a API de leitura

    def session_token(self):
        """O cookie do painel: tirado da senha (trocou a ADMIN_KEY, todo mundo sai). Não é a senha."""
        return hmac.new(relatorios.ADMIN_KEY.encode(), b"painel-v1", hashlib.sha256).hexdigest()

    def authed(self, q):
        if not relatorios.ADMIN_KEY:
            return False
        key = q.get("key", [""])[0]
        if key and hmac.compare_digest(key.encode(), relatorios.ADMIN_KEY.encode()):
            return True
        for part in self.headers.get("Cookie", "").split(";"):
            name, _, value = part.strip().partition("=")
            if name == "painel" and hmac.compare_digest(value.encode(), self.session_token().encode()):
                return True
        return False

    def read_key_ok(self):
        """O pedido traz a chave só de leitura (Authorization: Bearer)."""
        if len(READ_KEY) < 16:  # curta demais: desligada (não vale abrir o painel por uma chave fraca)
            return False
        auth = self.headers.get("Authorization", "")
        return auth.startswith("Bearer ") and hmac.compare_digest(auth[7:].strip().encode(), READ_KEY.encode())

    def public_base(self):
        """O endereço público do servidor (os links da página de vídeo): PUBLIC_URL, ou o domínio que o pedido usou."""
        env = os.environ.get("PUBLIC_URL", "").rstrip("/")
        if env:
            return env
        host = re.sub(r"[^A-Za-z0-9.:\-]", "", self.headers.get("Host", ""))[:200] or "localhost"
        proto = "https" if TRUST_PROXY or self.headers.get("X-Forwarded-Proto", "") == "https" else "http"
        return f"{proto}://{host}"

    def send_page(self, code, body, ctype="text/html; charset=utf-8", cookie=None, location=None):
        data = body.encode() if isinstance(body, str) else body
        self.send_response(code)
        if location:
            self.send_header("Location", location)
        if cookie is not None:
            self.send_header("Set-Cookie", cookie)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(data)))
        self.send_header("Cache-Control", "no-store")
        self.send_header("Referrer-Policy", "no-referrer")
        self.send_header("X-Frame-Options", "DENY")
        self.send_header("X-Content-Type-Options", "nosniff")
        self.send_header("Content-Security-Policy",
                         "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'")
        self.end_headers()
        self.wfile.write(data)

    def cookie(self, value, max_age):
        return f"painel={value}; Path=/; HttpOnly; Secure; SameSite=Strict; Max-Age={max_age}"

    def send_video(self, path, ctype="video/mp4"):
        """Um vídeo (MP4) ou um extra, com Range: o player pede pedaços para começar logo e pular para qualquer ponto
        (e o launcher continua um download parado)."""
        if not path:
            self.reply(404, {"erro": "arquivo não encontrado"})
            return
        size = os.path.getsize(path)
        start, end = 0, size - 1
        m = re.match(r"bytes=(\d*)-(\d*)$", self.headers.get("Range", "").strip())
        partial = bool(m and (m.group(1) or m.group(2)))
        if partial:
            if m.group(1):
                start = int(m.group(1))
                end = min(int(m.group(2)), size - 1) if m.group(2) else size - 1
            else:
                start = max(0, size - int(m.group(2)))
            if start > end or start >= size:
                self.send_response(416)
                self.send_header("Content-Range", f"bytes */{size}")
                self.send_header("Content-Length", "0")
                self.end_headers()
                return
        self.send_response(206 if partial else 200)
        self.send_header("Content-Type", ctype)
        self.send_header("Accept-Ranges", "bytes")
        self.send_header("Content-Length", str(end - start + 1))
        if partial:
            self.send_header("Content-Range", f"bytes {start}-{end}/{size}")
        self.send_header("Cache-Control", "public, max-age=86400")
        self.end_headers()
        try:
            with open(path, "rb") as f:
                f.seek(start)
                left = end - start + 1
                while left > 0:
                    chunk = f.read(min(1 << 20, left))
                    if not chunk:
                        break
                    self.wfile.write(chunk)
                    left -= len(chunk)
        except (BrokenPipeError, ConnectionResetError, socket.timeout):
            pass  # o player fechou ou pulou para outro ponto

    def admin(self, path, q):
        """Painel e API de leitura: só com a senha (ADMIN_KEY). Sem ADMIN_KEY configurada, não existem."""
        if path == "/painel/app.js":
            self.send_page(200, painel_file("painel.js"), "text/javascript; charset=utf-8")
            return
        if path == "/painel/logo.png":
            self.send_page(200, painel_file("logo.png"), "image/png")
            return
        if path == "/painel/mundo.json":
            self.send_page(200, painel_file("mundo.json"), "application/json")
            return
        if path == "/painel/sair":
            self.send_page(303, "", cookie=self.cookie("", 0), location="/painel")
            return
        ok = self.authed(q)
        if path == "/painel":
            if not ok:
                self.send_page(200 if relatorios.ADMIN_KEY else 503, login_page(None if relatorios.ADMIN_KEY else
                               "O painel está desligado: falta a variável ADMIN_KEY no servidor."))
            elif "key" in q:  # entrou com ?key=: guarda no cookie e tira a senha do endereço
                self.send_page(303, "", cookie=self.cookie(self.session_token(), 30 * 86400), location="/painel")
            else:
                self.send_page(200, painel_file("painel.html"))
            return
        if not ok and path in READ_ONLY_PATHS and self.read_key_ok():
            ok = True  # a chave só de leitura: só os caminhos de leitura
        if not ok:
            self.reply(403, {"erro": "senha errada"})
            return
        try:
            days = max(1, min(365, int(q.get("dias", ["30"])[0])))
        except ValueError:
            days = 30
        if path == "/api/resumo":
            self.reply(200, relatorios.summary(days))
        elif path == "/api/mapa":
            port = q.get("port", [""])[0]
            with lock:
                prune(time.time())
                people = [(v[3], v[1], v[2]) for v in seen.values() if port not in PORTS or v[1] == port]
            self.reply(200, geo.snapshot(people))  # fora do lock: as consultas na base não seguram os pings
        elif path == "/api/mural":
            self.reply(200, {"mensagens": doacao.mural(admin=True), **doacao.totals()})
        elif path == "/api/comparar":
            self.reply(200, relatorios.compare_versions(q.get("port", [""])[0][:20], q.get("a", [""])[0][:60], q.get("b", [""])[0][:60]))
        elif path == "/api/doacoes":
            self.reply(200, doacao.receipts())
        elif path == "/api/mural/ocultar":
            self.reply(200, doacao.hide(q.get("pid", [""])[0], q.get("oculto", ["1"])[0] == "1"))
        elif path == "/api/videos":
            self.reply(200, videos.admin_list())
        elif path == "/api/videos/arquivo":
            self.send_video(videos.file_of(q.get("id", [""])[0], admin=True))
        elif path == "/api/videos/decidir":
            code, obj = videos.decide(q.get("id", [""])[0], q.get("ok", ["0"])[0] == "1")
            self.reply(code, obj)
        elif path == "/api/videos/remover":
            code, obj = videos.remove(q.get("id", [""])[0])
            self.reply(code, obj)
        elif path == "/api/extras":
            self.reply(200, extras.admin_state())
        elif path == "/api/reportes":
            self.reply(200, reportes.admin_list())
        elif path == "/api/reportes/print":
            f = reportes.print_file(q.get("id", [""])[0], q.get("n", [""])[0])
            self.send_video(f[0] if f else None, f[1] if f else "image/png")
        elif path == "/api/reportes/log":
            body = reportes.log_text(q.get("id", [""])[0]).encode("utf-8")
            self.send_response(200)
            self.send_header("Content-Type", "text/plain; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Cache-Control", "no-store")
            self.end_headers()
            self.wfile.write(body)
        elif path == "/api/whiplash":
            self.reply(200, whiplash.state())
        elif path == "/api/reportes/liberar":
            code, obj = reportes.unblock_uid(q.get("pc", [""])[0])
            self.reply(code, obj)
        elif path in ("/api/reportes/status", "/api/reportes/lido", "/api/reportes/apagar", "/api/reportes/bloquear"):
            try:
                rid = int(q.get("id", [""])[0])
            except ValueError:
                self.reply(400, {"erro": "id inválido"})
                return
            code, obj = (reportes.set_status(rid, q.get("status", [""])[0]) if path.endswith("status")
                         else reportes.mark_read(rid) if path.endswith("lido")
                         else reportes.block(rid, q.get("on", ["1"])[0] == "1", q.get("motivo", [""])[0]) if path.endswith("bloquear")
                         else reportes.delete(rid))
            self.reply(code, obj)
        elif path == "/api/extras/remover":
            code, obj = extras.remove(q.get("caminho", [""])[0])
            self.reply(code, obj)
        elif path == "/api/extras/publicar":
            code, obj = extras.publish()
            self.reply(code, obj)
        elif path == "/api/extras/despublicar":
            code, obj = extras.unpublish()
            self.reply(code, obj)
        elif path == "/api/logs":
            self.reply(200, relatorios.error_logs(q.get("sig", [""])[0][:64]))
        elif path == "/api/testes":
            # as partidas de teste do LDR CLI (fora das contas públicas): o ldr experimento resultado lê daqui
            self.reply(200, testes.linhas(q.get("exp", [""])[0][:41], days))
        elif path == "/api/testes/lista":
            self.reply(200, testes.lista(days))
        elif path == "/api/boletim":
            # o boletim de agora (para conferir); com &enviar=1, manda no Discord também (não conta como o do dia)
            msg = boletim.message(boletim.stats())
            sent = q.get("enviar", [""])[0] == "1" and boletim.post(msg)
            self.reply(200, {"enviado": bool(sent), "mensagem": msg})
        else:
            self.reply(404, {"erro": "não existe"})

    def login(self):
        """POST /painel/entrar (formulário com a senha). Errou muitas vezes: espera (contra quem tenta adivinhar)."""
        try:
            n = int(self.headers.get("Content-Length", "0"))
        except ValueError:
            n = 0
        body = self.rfile.read(n).decode("utf-8", "replace") if 0 < n <= 4096 else ""
        senha = parse_qs(body).get("senha", [""])[0]
        ip = self.client_ip()
        with lock:
            window = int(time.time() // 900)
            w, tries = login_tries.get(ip, (window, 0))
            if w != window:
                w, tries = window, 0
            blocked = tries >= 10
            login_tries[ip] = (w, tries + 1)
        if not blocked and relatorios.ADMIN_KEY and hmac.compare_digest(senha.encode(), relatorios.ADMIN_KEY.encode()):
            with lock:
                login_tries.pop(ip, None)
            self.send_page(303, "", cookie=self.cookie(self.session_token(), 30 * 86400), location="/painel")
        else:
            self.send_page(429 if blocked else 401, login_page(
                "Muitas tentativas. Espere 15 minutos." if blocked else "Senha errada."))

    def stream(self, uid):
        """Server-Sent Events: a conta agora e a cada mudança. Fechou, o código dela sai da conta na hora."""
        uid = uid if ID_RE.match(uid) else ""
        with lock:
            if open_streams[0] >= MAX_STREAMS:
                self.reply(503, {"erro": "cheio"})
                return
            open_streams[0] += 1
            if uid:
                streams[uid] = streams.get(uid, 0) + 1
        self.close_connection = True
        try:
            self.send_response(200)
            self.send_header("Content-Type", "text/event-stream")
            self.send_header("Cache-Control", "no-store")
            self.send_header("X-Accel-Buffering", "no")  # nginx: não segura os eventos
            self.send_header("Connection", "close")
            self.end_headers()
            last = None
            last_write = 0.0
            while not self.peer_closed():
                with lock:
                    data = json.dumps(counts(), separators=(",", ":"))
                    if data == last:
                        changed.wait(timeout=1.0)  # acorda na mudança, ou a cada 1 s para ver se a conexão caiu
                        data = json.dumps(counts(), separators=(",", ":"))
                now = time.time()
                if data != last:
                    time.sleep(0.3)  # junta as mudanças que chegam juntas (várias pessoas abrindo ao mesmo tempo)
                    with lock:
                        data = json.dumps(counts(), separators=(",", ":"))
                    self.wfile.write(f"data: {data}\n\n".encode())
                    self.wfile.flush()
                    last, last_write = data, now
                elif now - last_write >= KEEPALIVE:
                    self.wfile.write(b": ka\n\n")  # mantém viva no proxy
                    self.wfile.flush()
                    last_write = now
        except (OSError, ValueError):
            pass  # a conexão caiu
        finally:
            with lock:
                open_streams[0] -= 1
                if uid:
                    left = streams.get(uid, 1) - 1
                    if left > 0:
                        streams[uid] = left
                    else:
                        streams.pop(uid, None)
                        if seen.pop(uid, None) is not None:  # fechou o launcher (ou caiu): sai da conta já
                            bump()

    def peer_closed(self):
        """O launcher fechou a conexão? (o socket fica "legível" com 0 bytes). Sem esperar."""
        try:
            ready, _, _ = select.select([self.connection], [], [], 0)
            return bool(ready) and self.connection.recv(1, socket.MSG_PEEK) == b""
        except (OSError, ValueError):
            return True

    def do_POST(self):
        path = urlparse(self.path).path
        if path == "/painel/entrar":
            self.login()
            return
        if path == "/doar/mensagem":
            data = self.read_json(2048)
            if data is None:
                self.reply(400, {"erro": "pedido inválido"})
                return
            code, obj = doacao.post_message(data.get("id"), data.get("apelido"), data.get("mensagem"))
            self.reply(code, obj)
            return
        if path == "/videos/pix":
            data = self.read_json(1024)
            if data is None:
                self.reply(400, {"erro": "pedido inválido"})
                return
            code, obj = videos.create_pix(str(data.get("port", ""))[:20], data.get("uid"), self.client_ip())
            self.reply(code, obj)
            return
        if path == "/api/extras/enviar":
            # um extra para o rascunho (só pelo painel): o corpo do pedido é o arquivo
            q = parse_qs(urlparse(self.path).query)
            if not self.authed(q):
                self.close_connection = True
                self.reply(403, {"erro": "senha errada"})
                return
            try:
                length = int(self.headers.get("Content-Length", "0"))
            except ValueError:
                length = 0
            code, obj = extras.upload(q.get("caminho", [""])[0], length, self.rfile)
            if code != 200:
                self.close_connection = True  # o corpo pode não ter sido lido inteiro
            self.reply(code, obj)
            return
        if path == "/videos/enviar":
            q = parse_qs(urlparse(self.path).query)
            try:
                length = int(self.headers.get("Content-Length", "0"))
            except ValueError:
                length = 0
            code, obj = videos.upload(q.get("port", [""])[0][:20], q.get("uid", [""])[0], q.get("pid", [""])[0][:30],
                                      q.get("nick", [""])[0], self.headers.get("X-Specs", "")[:8192], length, self.rfile,
                                      self.client_ip())
            if code != 200:
                self.close_connection = True  # o corpo não foi lido: a conexão não serve para o próximo pedido
            self.reply(code, obj)
            return
        if path == "/reportes/enviar":
            data = self.read_json(1_200_000)  # o fim do log vai junto (até uns 600 KB)
            if data is None:
                self.close_connection = True
                self.reply(400, {"erro": "pedido inválido"})
                return
            code, obj = reportes.create(data, self.client_ip())
            self.reply(code, obj)
            return
        if path == "/reportes/print":
            q = parse_qs(urlparse(self.path).query)
            try:
                length = int(self.headers.get("Content-Length", "0"))
            except ValueError:
                length = 0
            code, obj = reportes.add_print(q.get("id", [""])[0], q.get("token", [""])[0], q.get("n", [""])[0], length, self.rfile)
            if code != 200:
                self.close_connection = True
            self.reply(code, obj)
            return
        if path == "/api/whiplash/compilar":
            if not self.authed(parse_qs(urlparse(self.path).query)):
                self.close_connection = True
                self.reply(403, {"erro": "senha errada"})
                return
            data = self.read_json(8192)
            if data is None:
                self.reply(400, {"erro": "pedido inválido"})
                return
            code, obj = whiplash.build(data)
            self.reply(code, obj)
            return
        if path == "/api/reportes/responder":
            if not self.authed(parse_qs(urlparse(self.path).query)):
                self.close_connection = True
                self.reply(403, {"erro": "senha errada"})
                return
            data = self.read_json(16_384)
            if data is None:
                self.reply(400, {"erro": "pedido inválido"})
                return
            try:
                code, obj = reportes.answer(int(data.get("id")), data.get("texto"), bool(data.get("resolver")))
            except (TypeError, ValueError):
                code, obj = 400, {"erro": "id inválido"}
            self.reply(code, obj)
            return
        if path == "/doar/reagir":
            data = self.read_json(1024)
            if data is None:
                self.reply(400, {"erro": "pedido inválido"})
                return
            with lock:
                ok = allow_reaction(self.client_ip())
            if not ok:
                self.reply(429, {"erro": "devagar"})
                return
            code, obj = doacao.react(data.get("id"), data.get("uid"), data.get("emoji"))
            self.reply(code, obj)
            return
        if path == "/doar/paypal":
            data = self.read_json(1024)
            if data is None:
                self.reply(400, {"erro": "pedido inválido"})
                return
            code, obj = paypal.create(data.get("valor"), self.client_ip(), self.public_base())
            self.reply(code, obj)
            return
        if path == "/doar":
            data = self.read_json(1024)
            if data is None:
                self.reply(400, {"erro": "pedido inválido"})
                return
            code, obj = doacao.create(data.get("valor"), self.client_ip())
            self.reply(code, obj)
            return
        if path in ("/report", "/session", "/teste"):
            data = self.read_json(MAX_REPORT if path == "/report" else 8192)
            if data is None:
                self.reply(400, {"erro": "pedido inválido"})
                return
            with lock:
                ok = allow_report(self.client_ip())
            if not ok:
                self.reply(429, {"erro": "muitos relatórios nesta hora"})
                return
            try:
                if path == "/report":
                    self.reply(200, {"novo": relatorios.add_error(data)})
                elif path == "/teste":
                    # uma partida do LDR CLI: numa tabela só dela (testes.py), fora do /recomenda e do painel público
                    code, obj = testes.add(data)
                    self.reply(code, obj)
                else:
                    relatorios.add_session(data)
                    self.reply(200, {"ok": True})
            except Exception:
                self.reply(500, {"erro": "não deu para guardar"})
            return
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
                if seen.pop(uid, None) is not None:
                    bump()
                self.reply(200, counts())
                return
            if path != "/ping":
                self.reply(404, {"erro": "não existe"})
                return
            port = data.get("port") if data.get("port") in PORTS else "nvidia"
            playing = data.get("playing") is True
            old = seen.get(uid)
            if old is None:
                if len(seen) >= MAX_IDS or sum(1 for v in seen.values() if v[3] == ip) >= MAX_IDS_PER_IP:
                    self.reply(429, counts())
                    return
            seen[uid] = (now, port, playing, ip)
            if old is None or old[1] != port or old[2] != playing:
                bump()  # entrou, trocou de port ou abriu/fechou o jogo: os /stream mandam na hora
            self.reply(200, counts())


def main():
    ap = argparse.ArgumentParser(description="Contador de online do Launcher do Rafa")
    ap.add_argument("--host", default="0.0.0.0")
    ap.add_argument("--port", type=int, default=int(os.environ.get("PORT", "8787")))
    a = ap.parse_args()
    relatorios.db()  # cria o banco antes de tudo (e mostra o erro já se a pasta não der para escrever)
    threading.Thread(target=pruner, daemon=True, name="pruner").start()
    threading.Thread(target=stars_loop, daemon=True, name="stars").start()
    threading.Thread(target=cleaner, daemon=True, name="cleaner").start()
    threading.Thread(target=boletim.loop, daemon=True, name="boletim").start()
    threading.Thread(target=watch_loop, daemon=True, name="vigia").start()  # backups e versões novas de todos os ports
    threading.Thread(target=geo.loop, daemon=True, name="geo").start()  # a base de localização do mapa ao vivo
    try:
        relatorios.fix_first_chance()  # quedas contadas por engano (first-chance) voltam a ser partidas que deram certo
    except Exception as e:
        print(f"first-chance: não deu para corrigir ({e})", flush=True)
    print(f"Relatórios em {relatorios.DB_PATH}" + ("" if relatorios.ADMIN_KEY else " (painel desligado: falta ADMIN_KEY)"), flush=True)
    httpd = ThreadingHTTPServer((a.host, a.port), Handler)
    httpd.daemon_threads = True
    print(f"Contador de online ouvindo em {a.host}:{a.port}", flush=True)
    httpd.serve_forever()


if __name__ == "__main__":
    main()
