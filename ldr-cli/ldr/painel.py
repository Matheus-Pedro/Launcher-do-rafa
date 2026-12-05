"""O painel do Launcher do Rafa (servidor-online): versões, comparação nos mesmos PCs, erros e os testes A/B.

As leituras pedem a chave só de leitura do painel (LDR_PAINEL_CHAVE, Authorization: Bearer). O envio de uma partida de
teste (POST /teste) é público, como o /session do launcher.
"""

import urllib.parse

from ldr import ui
from ldr import net, regras, stats
from ldr.config import chave_painel
from ldr.util import LdrErro, cor, pct, tabela, titulo, veredito_cor, versao_tupla


def _url(cfg, caminho, **q):
    base = (cfg.get("painel") or "").rstrip("/")
    q = {k: v for k, v in q.items() if v not in (None, "")}
    return f"{base}{caminho}" + ("?" + urllib.parse.urlencode(q) if q else "")


def ler(cfg, caminho, **q):
    h = {}
    chave = chave_painel()
    if chave:
        h["Authorization"] = f"Bearer {chave}"
    try:
        return net.json_de(_url(cfg, caminho, **q), headers=h)
    except LdrErro as e:
        if "HTTP 403" in str(e):
            raise LdrErro("o painel recusou a leitura", codigo=3,
                          dica="defina LDR_PAINEL_CHAVE com a chave só de leitura do painel (READ_KEY do servidor)") from e
        raise


def enviar_teste(cfg, dados):
    return net.json_de(_url(cfg, "/teste"), dados=dados, tentativas=2)


def _v(port, versao):
    """O painel guarda 'v0.2.0'; aceita '0.2.0', 'v0.2.0' e 'donnie-v0.2.0'."""
    s = str(versao)
    for pre in ("donnieamd-", "donnie-"):
        if s.startswith(pre):
            s = s[len(pre):]
    return s if s.startswith("v") else "v" + s


def versoes(cfg, port="donnie", dias=14):
    d = ler(cfg, "/api/resumo", dias=dias)
    out = []
    for v in d.get("versions", []):
        if v.get("port") != port:
            continue
        n = v.get("sessions") or 0
        out.append({"versao": v["version"], "pcs": v.get("pcs"), "partidas": n,
                    "caiu": round(v["crashed"] / n, 4) if n else None,
                    "nao_abriu": round(v.get("failed", 0) / n, 4) if n else None,
                    "long10": round(v["long10"] / n, 4) if n else None,
                    "fps": v.get("fps"), "fps_fg": v.get("fps_fg"), "minutos": v.get("minutes"),
                    "ram_jogo": v.get("ram_game"), "vram_jogo": v.get("vram_game")})
    out.sort(key=lambda x: versao_tupla(x["versao"]), reverse=True)
    return {"port": port, "dias": dias, "versoes": out}


def texto_versoes(d):
    t = titulo(f"{d['port']}: versões nos últimos {d['dias']} dias") + "\n"
    fps_max = max([v.get("fps") or 0 for v in d["versoes"]] + [1])
    linhas = [{**v, "caiu": ui.barra(v["caiu"], 8, "verde" if (v["caiu"] or 0) < 0.15 else "amarelo" if (v["caiu"] or 0) < 0.25 else "vermelho")
               + " " + ui.pct_cor(v["caiu"], bom_alto=False, limites=(0.15, 0.25)),
               "long10": ui.pct_cor(v["long10"], bom_alto=True, limites=(0.5, 0.7)), "nao_abriu": pct(v["nao_abriu"]),
               "fps": ui.medidor(v.get("fps"), fps_max, 8, rotulo=f"{v['fps']:.1f}" if v.get("fps") else "-")} for v in d["versoes"]]
    t += tabela(linhas, ["versao", "pcs", "partidas", "caiu", "nao_abriu", "long10", "fps", "fps_fg", "ram_jogo", "vram_jogo"],
                ["versão", "PCs", "partidas", "caiu", "não abriu", "10 min+", "FPS", "FPS c/ FG", "RAM", "VRAM"],
                alinhar={"caiu": "<", "fps": "<"})
    return t + "\n" + ui.fraco("  \"caiu\" depende de como cada versão registra a queda; compare por \"10 min+\" e FPS (ldr avaliar)")


def comparar(cfg, port, a, b, dias=30):
    return ler(cfg, "/api/comparar", port=port, a=_v(port, a), b=_v(port, b), dias=dias)


def avaliar(cfg, port, b, a=None, dias=30, repo=None, criterios=None):
    """A versão b contra a (a anterior com dados, se não dada), nos mesmos PCs, com o veredito."""
    if a is None:
        vs = [v["versao"] for v in versoes(cfg, port, dias)["versoes"]]
        menores = [v for v in vs if versao_tupla(v) < versao_tupla(_v(port, b))]
        if not menores:
            raise LdrErro(f"não há versão anterior à {b} com dados no painel")
        a = max(menores, key=versao_tupla)
    c = comparar(cfg, port, a, b, dias)
    va, vb = c["va"], c["vb"]

    def lado(x):
        n = x.get("sessions") or 0
        return {"sessoes": n, "quedas": round((x.get("crashed") or 0) * n), "long10": round((x.get("long10") or 0) * n),
                "pcs": c.get("pcs"), "fps": x.get("fps")}

    mud = regras.medicao_entre(regras.mudancas_de_medicao(repo), port, a, b)
    v = stats.veredito(lado(va), lado(vb), criterios, medicao_mudou=bool(mud))
    v["alertas"] += [f"medição mudou na {m['versao']}: {m['o_que']}" for m in mud]
    return {"port": port, "a": _v(port, a), "b": _v(port, b), "dias": dias, "pcs": c.get("pcs"), "va": va, "vb": vb, **v}


def texto_avaliar(d):
    m = d["metricas"]
    out = [titulo(f"{d['port']}: {d['b']} contra {d['a']} nos mesmos {d['pcs']} PCs ({d['dias']} dias)")]
    linhas = []
    for nome, x in (("caiu", "crashed"), ("não abriu", "failed"), ("10 min+", "long10")):
        linhas.append({"métrica": nome, "a": pct(d["va"].get(x)), "b": pct(d["vb"].get(x))})
    for nome, x in (("FPS", "fps"), ("FPS c/ FG", "fps_fg"), ("minutos", "minutes"), ("RAM do jogo", "ram_game"), ("VRAM do jogo", "vram_game")):
        linhas.append({"métrica": nome, "a": d["va"].get(x), "b": d["vb"].get(x)})
    linhas.insert(0, {"métrica": "partidas", "a": d["va"].get("sessions"), "b": d["vb"].get("sessions")})
    out.append(tabela(linhas, ["métrica", "a", "b"], ["", d["a"], d["b"]]))
    q, l = m["quedas"], m["long10"]
    if q["diff"] is not None:
        out.append(f"caiu: {q['diff'] * 100:+.1f} pontos (95%: {q['lo'] * 100:+.1f} a {q['hi'] * 100:+.1f})")
        out.append(f"10 min+: {l['diff'] * 100:+.1f} pontos (95%: {l['lo'] * 100:+.1f} a {l['hi'] * 100:+.1f})")
    out.append(ui.veredito(d["veredito"], d["motivos"], d["alertas"]))
    return "\n".join(out)


def erros(cfg, port="donnie", dias=7, limite=20):
    d = ler(cfg, "/api/resumo", dias=dias)
    out = []
    for e in d.get("errors", []):
        portos = e.get("ports") or e.get("port")
        if port and portos and port not in (portos if isinstance(portos, (list, dict)) else [portos]):
            continue
        out.append(e)
    return {"port": port, "dias": dias, "erros": out[:limite], "total": len(out)}


def placas(cfg, port="donnie", dias=30, minimo=5):
    d = ler(cfg, "/api/resumo", dias=dias)
    out = [{"placa": c["gpu"], "pcs": c["pcs"], "partidas": c["sessions"],
            "caiu": round(c["crashes"] / c["sessions"], 4) if c.get("sessions") else None,
            "nao_abriram": c.get("pcs_fail"), "fps": c.get("fps"), "fps_low": c.get("fps_low"), "vram": c.get("vram"),
            "vram_jogo": c.get("vram_game")}
           for c in d.get("compat", []) if c.get("port") == port and (c.get("pcs") or 0) >= minimo]
    out.sort(key=lambda x: -x["pcs"])
    return {"port": port, "dias": dias, "placas": out}


def testes(cfg, exp, dias=60):
    return ler(cfg, "/api/testes", exp=exp, dias=dias)


def lista_testes(cfg, dias=60):
    return ler(cfg, "/api/testes/lista", dias=dias)
