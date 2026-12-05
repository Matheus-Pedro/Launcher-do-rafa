"""ldr compat: como cada port e cada versão do Donnie rodam em PCs com a SUA placa (os números públicos do painel).

/compat?gpu=     por port: PCs que rodaram, que não rodaram, partidas, quedas, FPS, horas
/recomenda?gpu=  por versão do port: partidas, PCs, taxa de falha (e o limite de cima dela), a melhor versão e a
                 configuração que mais rendeu nesses PCs
"""

import urllib.parse

from ldr import net, pc, sistema
from ldr.stats import wilson
from ldr.util import LdrErro

NOMES_PORT = {"donnie": "Donnie", "donnieamd": "Donnie AMD", "nvidia": "Victory NVIDIA", "amd": "Victory AMD / XEN",
              "darner": "Darner", "foxhound": "Foxhound", "coolfox": "Coolfox", "oldwolf": "Old Wolf", "sixmoon": "Sixmoon",
              "vamd": "VAMD", "sandbar": "SandBar", "revictory": "ReVIctory", "xmem": "VIctory xmem", "jaxenv": "Jaxe NVIDIA",
              "jaxe": "Jaxe", "leila": "Leila", "whipnv": "Whiplash NVIDIA", "whipamd": "Whiplash AMD", "mandy": "Mandy",
              "minivi": "MiniVI", "scarlett": "Scarlett", "turing": "Turing"}


def consultar(cfg, gpu=None, port="donnie"):
    gpu = gpu or sistema.placa_principal()["nome"]
    if not gpu:
        raise LdrErro("não sei a sua placa", dica="ldr compat --gpu \"NVIDIA GeForce RTX 3060\"")
    base = cfg["painel"].rstrip("/")
    c = net.json_de(f"{base}/compat?" + urllib.parse.urlencode({"gpu": gpu}), tentativas=2)
    r = net.json_de(f"{base}/recomenda?" + urllib.parse.urlencode({"gpu": gpu, "port": port}), tentativas=2)
    ports = []
    for k, v in (c.get("ports") or {}).items():
        if not v.get("sessions"):
            continue
        pcs = (v.get("pcs_ok") or 0) + (v.get("pcs_fail") or 0)
        lo, hi = wilson(v.get("crashes") or 0, v["sessions"])
        ports.append({"port": k, "nome": NOMES_PORT.get(k, k.title()), "pcs": pcs, "pcs_ok": v.get("pcs_ok"),
                      "abre": (v.get("pcs_ok") or 0) / pcs if pcs else None, "partidas": v["sessions"],
                      "quedas": (v.get("crashes") or 0) / v["sessions"], "quedas_hi": hi, "fps": v.get("fps"),
                      "fps_low": v.get("fps_low"), "horas": v.get("hours")})
    ports.sort(key=lambda p: (-(p["pcs"] >= 5), -(p["fps"] or 0)))
    versoes = []
    for v in r.get("versions") or []:
        versoes.append({"versao": v["version"].lstrip("v"), "partidas": v["sessions"], "pcs": v["pcs"],
                        "falha": v["fail_rate"], "falha_hi": v.get("fail_upper"),
                        "mod_10min": (v.get("mod") or {}).get("started_rate")})
    versoes.sort(key=lambda v: tuple(int(x) for x in v["versao"].split(".") if x.isdigit()), reverse=True)
    placa = pc.entender_placa(gpu)
    return {"gpu": gpu, "familia": placa["rotulo"], "mesh": placa["mesh"], "port": port, "pcs_port": r.get("pcs"),
            "ports": ports, "versoes": versoes, "melhor_versao": (r.get("best_version") or "").lstrip("v") or None,
            "config": r.get("config")}


def texto(d):
    from ldr import ui

    out = [ui.secao(f"compatibilidade: {d['gpu']}", sub=d["familia"])]
    if d["mesh"] is False:
        out.append("  " + ui.aviso("placa sem mesh shaders: só os ports que emulam (Old Wolf) abrem o jogo nela"))
    if d["ports"]:
        fps_max = max((p["fps"] or 0) for p in d["ports"]) or 1
        linhas = []
        for p in d["ports"]:
            linhas.append({
                "port": ui.pinta(p["nome"], "rosa" if p["port"] == d["port"] else "branco", negrito=p["port"] == d["port"]),
                "pcs": p["pcs"], "abre": ui.pct_cor(p["abre"], bom_alto=True),
                "quedas": ui.pct_cor(p["quedas"], bom_alto=False, limites=(0.1, 0.25)),
                "fps": ui.medidor(p["fps"], fps_max, 14, rotulo=f"{p['fps']:.1f}" if p["fps"] else "-"),
                "fps_low": p["fps_low"], "horas": p["horas"]})
        out.append(ui.tabela(linhas, ["port", "pcs", "abre", "quedas", "fps", "fps_low", "horas"],
                             ["port", "PCs", "abre", "caiu", "FPS médio", "FPS 1%", "horas"],
                             alinhar={"fps": "<", "abre": ">", "quedas": ">"}))
        out.append(ui.fraco("  \"abre\": PCs em que o port abriu o jogo; \"caiu\": partidas com queda (cada port mede do seu jeito)"))
    else:
        out.append("  " + ui.info("o painel ainda não tem partidas com essa placa"))
    if d["versoes"]:
        out.append("")
        out.append(ui.secao(f"versões do {NOMES_PORT.get(d['port'], d['port'])} nesta placa", "laranja",
                            sub=f"{d['pcs_port'] or 0} PCs"))
        linhas = []
        for v in d["versoes"][:10]:
            melhor = v["versao"] == d["melhor_versao"]
            linhas.append({"versao": ui.pinta(v["versao"] + (" ★" if melhor and ui.E.uni else " *" if melhor else ""),
                                              "verde" if melhor else "branco", negrito=melhor),
                           "pcs": v["pcs"], "partidas": v["partidas"],
                           "falha": ui.barra(v["falha"], 12, "verde" if v["falha"] < 0.12 else "amarelo" if v["falha"] < 0.22 else "vermelho")
                           + f" {v['falha'] * 100:4.1f}%", "hi": f"{v['falha_hi'] * 100:.1f}%" if v.get("falha_hi") else "-"})
        out.append(ui.tabela(linhas, ["versao", "pcs", "partidas", "falha", "hi"],
                             ["versão", "PCs", "partidas", "falha", "pior caso (95%)"], alinhar={"falha": "<"}))
    cfgr = d.get("config") or {}
    if cfgr.get("settings"):
        out.append("")
        out.append("  " + ui.info(f"o que mais rendeu nesses PCs: {ui.negrito(cfgr.get('label') or '')} "
                                  f"({cfgr.get('fps')} FPS, {cfgr.get('pcs')} PCs)"))
        out.append(ui.fraco("      " + "  ".join(f"{k}={v}" for k, v in cfgr["settings"].items())))
        out.append("      " + ui.dica("ldr perfil sugerir --aplicar  (põe no perfil deste PC)"))
    return "\n".join(out)
