"""Contas para decidir com segurança: intervalos de Wilson, diferença de proporções (Newcombe), teste do sinal e
bootstrap com semente fixa (o mesmo resultado a cada execução), e o veredito A contra B.

O veredito segue a regra combinada depois da 0.1.6: as partidas de 10 min ou mais (long10) e o FPS não dependem de
como cada versão registra a queda; o "caiu" só vale quando os dois lados medem igual.
"""

import math
import random
import statistics

Z = 1.959964  # 95%


def wilson(k, n, z=Z):
    if not n:
        return (None, None)
    p = k / n
    d = 1 + z * z / n
    c = p + z * z / (2 * n)
    m = z * math.sqrt(p * (1 - p) / n + z * z / (4 * n * n))
    return (max(0.0, (c - m) / d), min(1.0, (c + m) / d))


def diferenca(k_a, n_a, k_b, n_b, z=Z):
    """Diferença B - A de duas proporções com o intervalo de Newcombe (método 10, a partir dos de Wilson)."""
    if not n_a or not n_b:
        return {"diff": None, "lo": None, "hi": None}
    pa, pb = k_a / n_a, k_b / n_b
    la, ua = wilson(k_a, n_a, z)
    lb, ub = wilson(k_b, n_b, z)
    d = pb - pa
    lo = d - math.sqrt((pb - lb) ** 2 + (ua - pa) ** 2)
    hi = d + math.sqrt((ub - pb) ** 2 + (pa - la) ** 2)
    return {"diff": round(d, 4), "lo": round(lo, 4), "hi": round(hi, 4)}


def sinal(positivos, negativos):
    """Teste do sinal (binomial exato, bilateral): p-valor de tantos PCs melhorarem e tantos piorarem por acaso."""
    n = positivos + negativos
    if not n:
        return None
    k = min(positivos, negativos)
    p = sum(math.comb(n, i) for i in range(k + 1)) / 2 ** n
    return round(min(1.0, 2 * p), 4)


def bootstrap_media(valores, n=4000, semente=20261205):
    """Intervalo de 95% da média por bootstrap (semente fixa: o mesmo número em toda execução)."""
    if len(valores) < 2:
        return (None, None)
    rnd = random.Random(semente)
    medias = sorted(statistics.fmean(rnd.choices(valores, k=len(valores))) for _ in range(n))
    return (medias[int(0.025 * n)], medias[int(0.975 * n) - 1])


def percentil(valores, p):
    if not valores:
        return None
    v = sorted(valores)
    i = (len(v) - 1) * p
    a, b = math.floor(i), math.ceil(i)
    return v[a] + (v[b] - v[a]) * (i - a)


CRITERIOS = {
    "min_sessoes": 20,      # por lado
    "min_pcs": 5,           # PCs que jogaram os dois lados
    "margem_quedas": 0.03,  # piora aceitável no "caiu" (pontos percentuais)
    "margem_long10": 0.03,  # piora aceitável nas partidas de 10 min ou mais
    "margem_fps": 0.03,     # piora aceitável no FPS (3%)
}


def veredito(a, b, criterios=None, medicao_mudou=False, objetivo=None):
    """
    a e b: {"sessoes", "quedas", "long10", "pcs"?, "fps"?, "fps_rel"? (lista de razões b/a - 1 por PC)}.
    quedas e long10 são contagens. Devolve {"veredito": aprovar|reprovar|atencao|faltam_dados, "motivos": [...],
    "metricas": {...}}.
    """
    c = dict(CRITERIOS)
    c.update({k: v for k, v in (criterios or {}).items() if v is not None})
    motivos, alertas = [], []
    m = {
        "quedas": diferenca(a["quedas"], a["sessoes"], b["quedas"], b["sessoes"]),
        "long10": diferenca(a["long10"], a["sessoes"], b["long10"], b["sessoes"]),
        "taxa_quedas": [round(a["quedas"] / a["sessoes"], 4) if a["sessoes"] else None,
                        round(b["quedas"] / b["sessoes"], 4) if b["sessoes"] else None],
        "taxa_long10": [round(a["long10"] / a["sessoes"], 4) if a["sessoes"] else None,
                        round(b["long10"] / b["sessoes"], 4) if b["sessoes"] else None],
    }
    fps_rel = b.get("fps_rel")
    if fps_rel:
        lo, hi = bootstrap_media(fps_rel)
        m["fps"] = {"diff_rel": round(statistics.fmean(fps_rel), 4), "lo": None if lo is None else round(lo, 4),
                    "hi": None if hi is None else round(hi, 4), "pcs": len(fps_rel),
                    "sinal_p": sinal(sum(1 for x in fps_rel if x > 0), sum(1 for x in fps_rel if x < 0))}
    elif a.get("fps") and b.get("fps"):
        m["fps"] = {"diff_rel": round(b["fps"] / a["fps"] - 1, 4), "lo": None, "hi": None, "pcs": None}

    pcs = b.get("pcs", a.get("pcs"))
    poucos = a["sessoes"] < c["min_sessoes"] or b["sessoes"] < c["min_sessoes"] or (pcs is not None and pcs < c["min_pcs"])

    q, l, f = m["quedas"], m["long10"], m.get("fps")
    if medicao_mudou:
        alertas.append("a forma de contar a queda mudou entre os dois lados: o \"caiu\" não entra na decisão")
    elif q["lo"] is not None and q["lo"] > 0:
        motivos.append(f"cai mais: +{q['diff'] * 100:.1f} pontos (intervalo {q['lo'] * 100:.1f} a {q['hi'] * 100:.1f})")
    if l["hi"] is not None and l["hi"] < 0:
        motivos.append(f"menos partidas de 10 min ou mais: {l['diff'] * 100:.1f} pontos")
    if f and f.get("hi") is not None and f["hi"] < -c["margem_fps"]:
        motivos.append(f"FPS menor: {f['diff_rel'] * 100:.1f}%")
    elif f and f.get("hi") is None and f["diff_rel"] < -2 * c["margem_fps"]:
        alertas.append(f"FPS {f['diff_rel'] * 100:.1f}% (sem intervalo: só a mediana por PC do painel)")

    if motivos:
        v = "reprovar" if not poucos else "atencao"
        if poucos:
            alertas.append("já piora com poucos dados: vale olhar antes de seguir")
    elif poucos:
        v = "faltam_dados"
        motivos.append(f"precisa de {c['min_sessoes']} partidas por lado" + (f" e {c['min_pcs']} PCs nos dois lados" if pcs is not None else "")
                       + f" (tem {a['sessoes']}/{b['sessoes']}" + (f", {pcs} PCs" if pcs is not None else "") + ")")
    else:
        ok_q = medicao_mudou or (q["hi"] is not None and q["hi"] <= c["margem_quedas"])
        ok_l = l["lo"] is not None and l["lo"] >= -c["margem_long10"]
        ok_f = not f or f.get("lo") is None or f["lo"] >= -c["margem_fps"]
        if ok_q and ok_l and ok_f:
            v = "aprovar"
            ganhos = []
            if not medicao_mudou and q["hi"] is not None and q["hi"] < 0:
                ganhos.append("cai menos")
            if l["lo"] is not None and l["lo"] > 0:
                ganhos.append("mais partidas longas")
            if f and f.get("lo") is not None and f["lo"] > 0:
                ganhos.append("mais FPS")
            motivos.append("não piora nada além das margens" + (": " + ", ".join(ganhos) if ganhos else ""))
            if objetivo == "fps" and not (f and f.get("lo") is not None and f["lo"] > 0):
                alertas.append("o objetivo era FPS e o ganho ainda não é claro")
            if objetivo == "quedas" and "cai menos" not in ganhos and "mais partidas longas" not in ganhos:
                alertas.append("o objetivo era cair menos e o ganho ainda não é claro")
        else:
            v = "atencao"
            if not ok_q:
                motivos.append("o \"caiu\" pode estar pior que a margem: mais partidas para ter certeza")
            if not ok_l:
                motivos.append("as partidas longas podem ter piorado: mais partidas para ter certeza")
            if not ok_f:
                motivos.append("o FPS pode ter piorado: mais PCs para ter certeza")
    return {"veredito": v, "motivos": motivos, "alertas": alertas, "metricas": m, "criterios": c}
