"""As partidas de teste do LDR CLI (ldr jogar): uma tabela só delas, fora das contas públicas do launcher.

Ficam separadas de propósito: uma versão de teste ou um lado B de experimento não pode entrar no /recomenda (que
escolhe a versão mais estável para todo mundo) nem no "caiu" das versões do painel. O LDR lê com GET /api/testes e
decide o experimento juntando PC a PC quem jogou os dois lados.

POST /teste (público, com o mesmo limite por IP do /session):
  {"tester", "exp", "lado": "a"|"b"|"", "port", "versao", "canal", "ldr", "gpu", "vram", "ram", "cpu", "os",
   "result": "ok"|"caiu"|"nao_abriu", "minutes", "fps_avg", "fps_low", "samples", "nota": 1-5, "crash", "address",
   "settings": {"DONNIE_X": "1"}}
O código do tester vira hash (como o do PC no /session).
"""

import re
import threading
import time

import relatorios

EXP_RE = re.compile(r"^[a-z0-9][a-z0-9-]{1,40}$")
TESTER_RE = re.compile(r"^[0-9a-f]{16,64}$")
MAX_LINHAS = 20000

_pronta = False
_pronta_lock = threading.Lock()


def _db():
    global _pronta
    c = relatorios.db()
    if not _pronta:
        with _pronta_lock:
            if not _pronta:
                with relatorios._db_lock:
                    c.executescript("""
                        CREATE TABLE IF NOT EXISTS testes (
                            ts REAL, exp TEXT, lado TEXT, tester TEXT, port TEXT, versao TEXT, canal TEXT, ldr TEXT,
                            gpu TEXT, gpu_key TEXT, vram REAL, ram REAL, cpu TEXT, os TEXT, result TEXT, minutes REAL,
                            fps_avg REAL, fps_low REAL, samples INTEGER, nota INTEGER, crash TEXT, address TEXT, settings TEXT);
                        CREATE INDEX IF NOT EXISTS testes_exp ON testes(exp, ts);
                    """)
                    c.commit()
                _pronta = True
    return c


def add(d):
    """Guarda uma partida de teste. Devolve (código HTTP, resposta)."""
    if not isinstance(d, dict):
        return 400, {"erro": "pedido inválido"}
    tester = str(d.get("tester", ""))
    exp = str(d.get("exp") or "")
    if not TESTER_RE.match(tester):
        return 400, {"erro": "tester inválido"}
    if exp and not EXP_RE.match(exp):
        return 400, {"erro": "experimento inválido"}
    lado = d.get("lado") if d.get("lado") in ("a", "b") else ""
    if exp and not lado:
        return 400, {"erro": "experimento sem lado"}
    result = d.get("result") if d.get("result") in relatorios.RESULTS else "ok"
    nota = d.get("nota")
    nota = int(nota) if isinstance(nota, (int, float)) and 1 <= nota <= 5 else None
    s, f = relatorios._s, relatorios._f
    gpu = s(d.get("gpu"))
    c = _db()
    with relatorios._db_lock:
        c.execute("""INSERT INTO testes (ts, exp, lado, tester, port, versao, canal, ldr, gpu, gpu_key, vram, ram, cpu, os,
                     result, minutes, fps_avg, fps_low, samples, nota, crash, address, settings)
                     VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)""", (
            time.time(), exp, lado, relatorios.pc_hash(tester), relatorios.port_of(d.get("port")) if d.get("port") else "donnie",
            s(d.get("versao"), 60), s(d.get("canal"), 20), s(d.get("ldr"), 20), gpu, relatorios.gpu_key(gpu),
            f(d.get("vram"), 0, 512), f(d.get("ram"), 0, 4096), s(d.get("cpu"), 120), s(d.get("os"), 120), result,
            f(d.get("minutes"), 0, 100000), f(d.get("fps_avg"), 0, 1000), f(d.get("fps_low"), 0, 1000),
            int(f(d.get("samples"), 0, 1e6) or 0), nota, s(d.get("crash"), 300) or None,
            s(d.get("address"), 24) or None, relatorios._settings_json(d.get("settings"))))
        c.commit()
    return 200, {"ok": True}


def linhas(exp, days=60):
    """As partidas de um experimento (para o ldr experimento resultado)."""
    if not EXP_RE.match(exp or ""):
        return {"erro": "experimento inválido", "linhas": []}
    since = time.time() - max(1, min(365, days)) * 86400
    c = _db()
    with relatorios._db_lock:
        rows = c.execute("""SELECT ts, exp, lado, tester, port, versao, canal, ldr, gpu, gpu_key, vram, ram, result, minutes,
                                   fps_avg, fps_low, samples, nota, crash, address, settings
                            FROM testes WHERE exp=? AND ts>=? ORDER BY ts DESC LIMIT ?""", (exp, since, MAX_LINHAS)).fetchall()
    return {"exp": exp, "dias": days, "linhas": [dict(r) for r in rows]}


def lista(days=60):
    """Os experimentos com partidas: quantas, quantos testers, de cada lado, e a última."""
    since = time.time() - max(1, min(365, days)) * 86400
    c = _db()
    with relatorios._db_lock:
        rows = c.execute("""SELECT exp, COUNT(*) AS partidas, COUNT(DISTINCT tester) AS testers,
                                   SUM(CASE WHEN lado='a' THEN 1 ELSE 0 END) AS a, SUM(CASE WHEN lado='b' THEN 1 ELSE 0 END) AS b,
                                   SUM(CASE WHEN result='caiu' THEN 1 ELSE 0 END) AS caiu, MAX(ts) AS ultima
                            FROM testes WHERE ts>=? GROUP BY exp ORDER BY ultima DESC""", (since,)).fetchall()
    return {"dias": days, "experimentos": [dict(r) for r in rows]}
