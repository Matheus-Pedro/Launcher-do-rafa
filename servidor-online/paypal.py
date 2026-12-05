"""
Caixinha pelo PayPal: para quem é de fora (ou não tem Pix). Mesmo jeito da caixinha do Mercado Pago (doacao.py).

As chaves (PAYPAL_CLIENT_ID e PAYPAL_SECRET, de um app "Live" em developer.paypal.com, com conta PayPal Business) ficam
só aqui no servidor, em variáveis de ambiente do Easypanel: nunca no launcher nem no GitHub. Sem elas, o PayPal fica
desligado (o launcher mostra só o Pix). PAYPAL_ENV=sandbox usa o ambiente de testes do PayPal.

    POST /doar/paypal {"valor": 5}       cria o pedido: {"id": "pp-<pedido>", "url": <página do PayPal>, "valor", "moeda"}
    GET  /doar/status?id=pp-<pedido>     {"status": "approved"|"pending"|"cancelled"} (o mesmo do Pix)
    GET  /doar/paypal/volta?token=...    a página para onde o PayPal manda a pessoa depois de pagar (cobra e agradece)
    GET  /doar/paypal/cancelou           a página de quando ela desiste

O fluxo: o launcher pede o pedido, abre o link no navegador, a pessoa paga lá (com a conta PayPal ou com cartão) e
o PayPal a devolve para /doar/paypal/volta. O pedido aprovado ainda precisa ser cobrado ("capture"): o servidor cobra
na volta, quando o launcher pergunta o status e numa ronda a cada 10 minutos (quem fechou tudo antes também é
cobrado). Nada da pessoa é guardado: só o número do pedido, o valor e a hora.
"""

import base64
import json
import os
import re
import threading
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid

import relatorios

CLIENT_ID = os.environ.get("PAYPAL_CLIENT_ID", "").strip()
SECRET = os.environ.get("PAYPAL_SECRET", "").strip()
SANDBOX = os.environ.get("PAYPAL_ENV", "live").strip().lower() == "sandbox"
API = "https://api-m.sandbox.paypal.com" if SANDBOX else "https://api-m.paypal.com"
CURRENCY = os.environ.get("PAYPAL_CURRENCY", "USD").strip().upper() or "USD"
# para somar no total da caixinha (em reais) quando o PayPal não diz a cotação (a conta guarda o dólar sem converter)
try:
    BRL_RATE = float(os.environ.get("PAYPAL_BRL_RATE", "5.5"))
except ValueError:
    BRL_RATE = 5.5
BRAND = "Launcher do Rafa"
DESCRIPTION = "Caixinha de Natal - Launcher do Rafa"
MIN, MAX = 1, 500            # na moeda do PayPal (dólares)
PER_IP_HOUR = 8
SWEEP_EVERY = 600            # a ronda que cobra os pedidos aprovados que ninguém cobrou
SWEEP_DAYS = 3               # até quantos dias depois um pedido ainda é conferido

_lock = threading.Lock()
_by_ip = {}
_token = ("", 0.0)
_swept = 0.0
_sweeping = threading.Lock()
_ID = re.compile(r"^[A-Z0-9]{8,32}$")


def active():
    return bool(CLIENT_ID and SECRET)


# ------------------------------------------------------------------ a API

def _access_token():
    global _token
    with _lock:
        tok, until = _token
        if tok and time.time() < until - 60:
            return tok
    req = urllib.request.Request(API + "/v1/oauth2/token", method="POST", data=b"grant_type=client_credentials")
    req.add_header("Authorization", "Basic " + base64.b64encode(f"{CLIENT_ID}:{SECRET}".encode()).decode())
    req.add_header("Content-Type", "application/x-www-form-urlencoded")
    with urllib.request.urlopen(req, timeout=20) as r:
        d = json.loads(r.read())
    with _lock:
        _token = (d["access_token"], time.time() + float(d.get("expires_in", 3000)))
    return d["access_token"]


def _call(method, path, body=None, request_id=None):
    req = urllib.request.Request(API + path, method=method, data=json.dumps(body).encode() if body is not None else None)
    req.add_header("Authorization", "Bearer " + _access_token())
    req.add_header("Content-Type", "application/json")
    if request_id:
        req.add_header("PayPal-Request-Id", request_id)  # repetir o mesmo pedido não cobra duas vezes
    with urllib.request.urlopen(req, timeout=25) as r:
        raw = r.read()
    return json.loads(raw) if raw else {}


# ------------------------------------------------------------------ os pedidos (guardados no SQLite)

def _db():
    c = relatorios.db()
    c.execute("""CREATE TABLE IF NOT EXISTS paypal_pedidos (
        oid TEXT PRIMARY KEY, ts REAL, valor REAL, moeda TEXT, status TEXT DEFAULT 'criado')""")
    return c


def _oid(pid):
    """'pp-ABC123' (o id que o launcher vê) -> 'ABC123' (o do PayPal), ou None se não for um id de PayPal válido."""
    s = str(pid or "").strip()
    if s.lower().startswith("pp-"):
        s = s[3:]
    s = s.upper()[:32]
    return s if _ID.match(s) else None


def is_paypal(pid):
    return str(pid or "").lower().startswith("pp-")


def _ours(oid):
    with relatorios._db_lock:
        return _db().execute("SELECT status FROM paypal_pedidos WHERE oid=?", (oid,)).fetchone()


def _set_status(oid, status):
    with relatorios._db_lock:
        c = _db()
        c.execute("UPDATE paypal_pedidos SET status=? WHERE oid=?", (status, oid))
        c.commit()


def create(valor, ip, base_url):
    """Cria o pedido no PayPal. Devolve (código HTTP, resposta)."""
    if not active():
        return 503, {"erro": "PayPal desligado"}
    try:
        valor = round(float(valor), 2)
    except (TypeError, ValueError):
        return 400, {"erro": "valor inválido"}
    if not MIN <= valor <= MAX:
        return 400, {"erro": f"o valor vai de {MIN} a {MAX} {CURRENCY}"}
    now = time.time()
    with _lock:
        hits = [t for t in _by_ip.get(ip, []) if now - t < 3600]
        if len(hits) >= PER_IP_HOUR:
            return 429, {"erro": "muitos pedidos nesta hora"}
        hits.append(now)
        _by_ip[ip] = hits
    body = {
        "intent": "CAPTURE",
        "purchase_units": [{
            "amount": {"currency_code": CURRENCY, "value": f"{valor:.2f}"},
            "description": DESCRIPTION,
            "custom_id": "caixinha",
        }],
        "payment_source": {"paypal": {"experience_context": {
            "brand_name": BRAND,
            "shipping_preference": "NO_SHIPPING",
            "user_action": "PAY_NOW",
            "landing_page": "NO_PREFERENCE",
            "return_url": base_url + "/doar/paypal/volta",
            "cancel_url": base_url + "/doar/paypal/cancelou",
        }}},
    }
    try:
        r = _call("POST", "/v2/checkout/orders", body, request_id=str(uuid.uuid4()))
    except urllib.error.HTTPError as e:
        detail = e.read()[:400].decode("utf-8", "replace")
        print(f"[paypal] recusou ({e.code}): {detail}", flush=True)
        return 502, {"erro": "o PayPal não aceitou agora"}
    except Exception as e:
        print(f"[paypal] erro: {e}", flush=True)
        return 502, {"erro": "sem resposta do PayPal"}
    oid = str(r.get("id") or "")
    url = next((l.get("href") for l in r.get("links") or [] if l.get("rel") in ("payer-action", "approve")), None)
    if not _ID.match(oid) or not url:
        return 502, {"erro": "o PayPal não mandou o link"}
    with relatorios._db_lock:
        c = _db()
        c.execute("INSERT OR IGNORE INTO paypal_pedidos (oid, ts, valor, moeda) VALUES (?,?,?,?)", (oid, now, valor, CURRENCY))
        c.commit()
    return 200, {"id": "pp-" + oid, "url": url, "valor": valor, "moeda": CURRENCY}


def _capture_of(order):
    """A cobrança (capture) do pedido, se já tiver: dict ou None."""
    for pu in order.get("purchase_units") or []:
        for cap in ((pu.get("payments") or {}).get("captures") or []):
            return cap
    return None


def _record(oid, capture):
    """Guarda a doação paga no total da caixinha (em reais, como o Pix), uma vez por pedido."""
    import doacao  # aqui dentro: doacao.py importa este arquivo
    try:
        amount = capture.get("amount") or {}
        valor, moeda = float(amount.get("value") or 0), str(amount.get("currency_code") or CURRENCY)
        br = capture.get("seller_receivable_breakdown") or {}
        rate = float((br.get("exchange_rate") or {}).get("value") or 0)
        recv = br.get("receivable_amount") or {}
        net = br.get("net_amount") or {}
        if moeda == "BRL":
            valor_brl, liquido = valor, float(net.get("value") or 0) or None
        elif rate and recv.get("currency_code") == "BRL":
            valor_brl, liquido = valor * rate, float(recv.get("value") or 0) or None
        else:  # a conta guardou na moeda de fora: estima pela cotação do PAYPAL_BRL_RATE
            valor_brl = valor * BRL_RATE
            liquido = float(net.get("value") or 0) * BRL_RATE or None
        ts = doacao._approved_ts({"date_approved": capture.get("create_time")})
    except (TypeError, ValueError):
        return
    if valor <= 0:
        return
    with relatorios._db_lock:
        c = doacao._donations_db()
        c.execute("INSERT OR IGNORE INTO doacoes (pid, valor, ts, liquido, origem, moeda, valor_original) VALUES (?,?,?,?,?,?,?)",
                  ("pp-" + oid, round(valor_brl, 2), ts, round(liquido, 2) if liquido else None, "paypal", moeda, valor))
        c.commit()


def _settle(oid):
    """Confere o pedido no PayPal e, se a pessoa já aprovou, cobra. Devolve 'approved' (pago; o dinheiro pode ainda estar
    'pendente' no PayPal, mas a pessoa já pagou), 'pending' (ainda não pagou) ou 'cancelled'."""
    order = _call("GET", f"/v2/checkout/orders/{oid}")
    st = order.get("status")
    if st == "APPROVED":
        try:
            order = _call("POST", f"/v2/checkout/orders/{oid}/capture", {}, request_id="cap-" + oid)
        except urllib.error.HTTPError as e:
            detail = e.read()[:400].decode("utf-8", "replace")
            if "ORDER_ALREADY_CAPTURED" not in detail:
                print(f"[paypal] cobrança recusada ({e.code}): {detail}", flush=True)
                if "INSTRUMENT_DECLINED" in detail or "PAYER_ACTION_REQUIRED" in detail:
                    return "pending"
                raise
            order = _call("GET", f"/v2/checkout/orders/{oid}")
        st = order.get("status")
    cap = _capture_of(order)
    if st == "COMPLETED" and cap is not None:
        if cap.get("status") == "COMPLETED":
            _record(oid, cap)
            _set_status(oid, "pago")
        elif cap.get("status") in ("PENDING",):
            # pago, mas o PayPal segurou (ex.: a conta precisa aceitar pagamentos em dólar): a ronda confere de novo
            _set_status(oid, "pendente")
        else:  # DECLINED, REFUNDED...
            _set_status(oid, "cancelado")
            return "cancelled"
        return "approved"
    if st == "VOIDED":
        _set_status(oid, "cancelado")
        return "cancelled"
    return "pending"


def status(pid):
    if not active():
        return 503, {"erro": "PayPal desligado"}
    oid = _oid(pid)
    if not oid or not _ours(oid):
        return 404, {"erro": "não existe"}
    try:
        return 200, {"status": _settle(oid)}
    except Exception as e:
        print(f"[paypal] status: {e}", flush=True)
        return 502, {"erro": "sem resposta do PayPal"}


def paid(pid):
    """Se o pedido é desta caixinha e já foi pago (dá direito ao recado no mural)."""
    oid = _oid(pid)
    if not oid or not active():
        return False
    row = _ours(oid)
    if not row:
        return False
    if row["status"] in ("pago", "pendente"):
        return True
    try:
        return _settle(oid) == "approved"
    except Exception:
        return False


def sweep():
    """A ronda: confere os pedidos dos últimos dias que ainda não foram pagos (ou que estavam pendentes no PayPal) e
    cobra os aprovados. Chamada em segundo plano pelo total da caixinha (doacao.totals), no máximo a cada 10 minutos."""
    global _swept
    if not active() or time.time() - _swept < SWEEP_EVERY or not _sweeping.acquire(blocking=False):
        return
    try:
        _swept = time.time()
        with relatorios._db_lock:
            rows = _db().execute("SELECT oid FROM paypal_pedidos WHERE status IN ('criado', 'pendente') AND ts > ?",
                                 (time.time() - SWEEP_DAYS * 86400,)).fetchall()
        for r in rows:
            try:
                _settle(r["oid"])
            except Exception as e:
                print(f"[paypal] ronda {r['oid']}: {e}", flush=True)
    finally:
        _sweeping.release()


# ------------------------------------------------------------------ as páginas da volta (no navegador da pessoa)

_PAGE = """<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Launcher do Rafa</title></head>
<body style="margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;background:#0e0620;color:#fff;font-family:Segoe UI,system-ui,sans-serif;text-align:center">
<div style="max-width:440px;padding:32px 28px;border:1px solid #ff6b9d55;border-radius:16px;background:#160a2e">
<div style="font-size:12px;letter-spacing:3px;font-weight:900;color:#ff7aa2">LAUNCHER DO RAFA</div>
<h1 style="font-size:28px;font-style:italic;margin:14px 0 8px;color:{color}">{title}</h1>
<p style="color:#ffffffcc;line-height:1.5">{text}</p>
<p style="color:#ffffff80;font-size:13px;line-height:1.5">{text_pt}</p>
</div></body></html>"""


def return_page(query):
    """A volta do PayPal (?token=<pedido>): cobra na hora e agradece. Devolve o HTML."""
    oid = _oid((urllib.parse.parse_qs(query).get("token") or [""])[0])
    result = "pending"
    if oid and _ours(oid):
        try:
            result = _settle(oid)
        except Exception as e:
            print(f"[paypal] volta: {e}", flush=True)
    if result == "approved":
        return _PAGE.format(color="#3ddc97", title="Thank you so much!",
                            text="Your donation went through. You can close this tab and go back to the launcher to leave a message on the wall.",
                            text_pt="Recebido! Pode fechar esta aba e voltar ao launcher para deixar um recado no mural.")
    if result == "cancelled":
        return cancel_page()
    return _PAGE.format(color="#ffd166", title="Almost there",
                        text="PayPal is still processing the payment. You can close this tab: the launcher will show it once it's done.",
                        text_pt="O PayPal ainda está processando. Pode fechar esta aba: o launcher avisa quando cair.")


def cancel_page():
    return _PAGE.format(color="#ff7aa2", title="Payment cancelled",
                        text="No problem, nothing was charged. You can close this tab.",
                        text_pt="Tudo bem, nada foi cobrado. Pode fechar esta aba.")
