"""Cada PC é um PC: o perfil do hardware e a CLASSE do PC, que alinha testes e desenvolvimento entre máquinas.

A classe junta PCs que se comportam parecido com o Donnie: marca + família da placa (a arquitetura decide mesh shaders,
DLSS e geração de quadros) + faixa de memória da placa + faixa de RAM. Ex.: nvidia-rtx30-12g-32r, amd-polaris-8g-16r.
Ela vai nos resultados dos experimentos (ldr experimento resultado mostra o veredito por família e quais famílias ainda
não têm tester) e no briefing da IA (ldr ia preparar), para a IA saber em que máquina está mexendo.
"""

import re

from ldr import sistema

# família → (nome para gente, mesh shaders, DLSS, geração de quadros DLSS, ray tracing)
FAMILIAS = {
    "nvidia-gtx9": ("NVIDIA GTX 900", False, False, False, False),
    "nvidia-gtx10": ("NVIDIA GTX 10", False, False, False, False),
    "nvidia-gtx16": ("NVIDIA GTX 16", True, False, False, False),
    "nvidia-rtx20": ("NVIDIA RTX 20", True, True, False, True),
    "nvidia-rtx30": ("NVIDIA RTX 30", True, True, False, True),
    "nvidia-rtx40": ("NVIDIA RTX 40", True, True, True, True),
    "nvidia-rtx50": ("NVIDIA RTX 50", True, True, True, True),
    "amd-polaris": ("AMD RX 400/500 (Polaris)", False, False, False, False),
    "amd-vega": ("AMD Vega", False, False, False, False),
    "amd-rdna1": ("AMD RX 5000 (RDNA 1)", False, False, False, False),
    "amd-rdna2": ("AMD RX 6000 (RDNA 2)", True, False, False, True),
    "amd-rdna3": ("AMD RX 7000 (RDNA 3)", True, False, False, True),
    "amd-rdna4": ("AMD RX 9000 (RDNA 4)", True, False, False, True),
    "intel-arc": ("Intel Arc", True, False, False, True),
    "intel-integrada": ("Intel integrada", False, False, False, False),
    "amd-integrada": ("AMD integrada (Radeon Graphics)", False, False, False, False),
}

# as famílias que mais aparecem na comunidade: um experimento sem nenhum PC delas tem um buraco de cobertura
FAMILIAS_CHAVE = ["nvidia-gtx16", "nvidia-rtx20", "nvidia-rtx30", "nvidia-rtx40", "nvidia-rtx50", "amd-polaris",
                  "amd-rdna2", "amd-rdna3"]


def entender_placa(nome):
    """O nome da placa → {marca, familia, rotulo, numero, mesh, dlss, fg, rt}. Desconhecida: familia None."""
    n = (nome or "").upper()
    out = {"nome": nome or "", "marca": None, "familia": None, "numero": None}
    m = re.search(r"\b(RTX|GTX)\s*-?\s*(\d{3,4})\b", n)
    if "NVIDIA" in n or "GEFORCE" in n or m:
        out["marca"] = "nvidia"
        if m:
            num = int(m[2])
            out["numero"] = num
            if m[1] == "GTX":
                out["familia"] = "nvidia-gtx16" if 1600 <= num < 1700 else "nvidia-gtx10" if 1000 <= num < 1100 else \
                    "nvidia-gtx9" if 900 <= num < 1000 else None
            else:
                serie = num // 1000 if num >= 1000 else num // 100
                out["familia"] = {2: "nvidia-rtx20", 3: "nvidia-rtx30", 4: "nvidia-rtx40", 5: "nvidia-rtx50"}.get(serie)
    elif "RADEON" in n or "AMD" in n or re.search(r"\bRX\s*\d", n):
        out["marca"] = "amd"
        m = re.search(r"\bRX\s*-?\s*(\d{3,4})", n)
        if "VEGA" in n and not m:
            out["familia"] = "amd-vega"
        elif m:
            num = int(m[1])
            out["numero"] = num
            out["familia"] = ("amd-polaris" if 400 <= num < 600 else "amd-rdna1" if 5000 <= num < 6000 else
                              "amd-rdna2" if 6000 <= num < 7000 else "amd-rdna3" if 7000 <= num < 8000 else
                              "amd-rdna4" if 9000 <= num < 10000 else "amd-vega" if num in (56, 64) else None)
        elif re.search(r"RADEON\(TM\)? GRAPHICS|RADEON GRAPHICS|VEGA \d+ GRAPHICS", n):
            out["familia"] = "amd-integrada"
    elif "INTEL" in n or "ARC" in n:
        out["marca"] = "intel"
        out["familia"] = "intel-arc" if re.search(r"\bARC\b", n) else "intel-integrada"
    f = FAMILIAS.get(out["familia"])
    out.update({"rotulo": f[0] if f else (nome or "placa desconhecida"), "mesh": f[1] if f else None,
                "dlss": f[2] if f else None, "fg": f[3] if f else None, "rt": f[4] if f else None})
    return out


def faixa_vram(gb):
    if not gb:
        return "?"
    return "4" if gb <= 4.5 else "6" if gb <= 6.5 else "8" if gb <= 8.5 else "12" if gb <= 12.5 else "16" if gb <= 16.5 else "24"


def faixa_ram(gb):
    if not gb:
        return "?"
    return "8" if gb < 12 else "16" if gb < 24 else "32" if gb < 48 else "64"


def classe(gpu, vram=None, ram=None):
    """'nvidia-rtx30-12g-32r' (a família desconhecida vira 'outra')."""
    p = entender_placa(gpu)
    return f"{p['familia'] or (p['marca'] or 'outra') + '-outra'}-{faixa_vram(vram)}g-{faixa_ram(ram)}r"


def familia_de(gpu):
    return entender_placa(gpu)["familia"] or "outra"


PAGEFILE_MIN_GB = 32  # o que os forks de pouca memória pedem para 16 GB de RAM (victory-lowmem, VIctory-LITE)


def avaliar_pagefile(pf, ram):
    """(ok, texto, dica) do arquivo de paginação; ok None quando não deu para ler (fora do Windows)."""
    if not pf:
        return None, "não deu para ler (só no Windows)", None
    onde = ", ".join(u for u in pf["unidades"] if u) or "-"
    if not pf["unidades"] and not pf["gerenciado"]:
        return False, "desligado", ("sem arquivo de paginação o jogo fecha sozinho quando a RAM enche: Configurações > "
                                    "Sistema > Sobre > Configurações avançadas > Desempenho > Memória virtual")
    if pf["gerenciado"]:
        txt = f"o Windows decide (agora {pf['atual_gb']:g} GB em {onde})"
        if ram and ram < 24:
            return True, txt, ("com 16 GB de RAM ele precisa crescer: deixe uns 40 GB livres nesse disco, ou fixe "
                               f"{PAGEFILE_MIN_GB} GB (inicial = máximo)")
        return True, txt, None
    txt = f"fixo, até {pf['maximo_gb']:g} GB em {onde}"
    if ram and ram < 24 and pf["maximo_gb"] < PAGEFILE_MIN_GB:
        return False, txt, (f"com {ram:g} GB de RAM, os forks de pouca memória mediram que {PAGEFILE_MIN_GB} GB de "
                            "paginação é o que mais evita o jogo fechar sozinho (inicial = máximo, num SSD)")
    if pf["maximo_gb"] < 16:
        return False, txt, "menos de 16 GB de paginação: o cache de shaders e o jogo enchem a memória; suba para 16 GB ou mais"
    return True, txt, None


def conselhos(p):
    """O que já se sabe para essa máquina (curto, para gente e para a IA)."""
    c = []
    pl, ram, vram = p["placa"], p.get("ram_gb"), p.get("vram_gb")
    if pl["familia"] is None:
        c.append("não reconheci a placa: diga o modelo para a IA ou rode ldr pc no Windows")
    elif pl["mesh"] is False:
        c.append("a placa não tem mesh shaders: os ports que pedem mesh shaders não abrem nela; no launcher, o Old Wolf "
                 "(feito para a RX 580) emula os mesh shaders")
    if pl["marca"] == "amd" and pl["mesh"]:
        c.append("AMD com mesh shaders: compare o Donnie AMD com os outros ports AMD do launcher (ldr compat)")
    if pl["marca"] == "nvidia" and pl["dlss"] and not pl["fg"]:
        c.append("RTX 20/30: DLSS sim, geração de quadros DLSS não (no F1: FSR 3 ou o MFG Unlocker, que é de terceiros)")
    if vram and vram <= 8.5:
        c.append(f"{vram:g} GB na placa: o modo Leve do F1 (DONNIE_PRESET=lite) tira a geração de quadros, que ocupa 1,5 "
                 "a 2 GB")
    if ram and ram < 14.5:  # 16 GB aparecem como 15,7 a 15,9 no Windows
        c.append(f"{ram:g} GB de RAM: o jogo pede 16 GB (32 recomendados); feche o navegador antes de jogar")
    elif ram and ram < 24:
        c.append("16 GB de RAM: dá, mas o Old Wolf e o cache de shaders pedem 32 GB")
    if "pagefile" in p:
        ok, _, dica = avaliar_pagefile(p["pagefile"], ram)
        if ok is False or (dica and ram and ram < 24):
            c.append("memória virtual: " + dica)
    return c


def perfil():
    """Tudo o que um teste ou uma IA precisa saber da máquina."""
    pl = sistema.placa_principal()
    todas = sistema.placas()
    placa = entender_placa(pl["nome"])
    ram = sistema.ram_gb()
    d = {"placa": placa, "gpu": pl["nome"], "vram_gb": pl.get("vram_gb"), "driver": pl.get("driver"),
         "tela": pl.get("tela"), "hz": pl.get("hz"), "outras_placas": [x["nome"] for x in todas if x["nome"] != pl["nome"]],
         "ram_gb": ram, "cpu": sistema.cpu(), "so": sistema.so(), "pacote": sistema.tipo_placa(pl["nome"]),
         "classe": classe(pl["nome"], pl.get("vram_gb"), ram), "pagefile": sistema.pagefile()}
    d["conselhos"] = conselhos(d)
    return d


def texto(d):
    from ldr import ui

    pl = d["placa"]
    sim_nao = lambda v: ui.pinta(ui.sim("ok"), "verde") if v else (ui.pinta(ui.sim("erro"), "vermelho") if v is False
                                                                   else ui.pinta("?", "cinza"))
    esq = ui.kv([("placa", ui.negrito(d["gpu"] or "não detectada")), ("família", pl["rotulo"]),
                 ("memória da placa", f"{d['vram_gb']:g} GB" if d.get("vram_gb") else None),
                 ("driver", d.get("driver")), ("tela", f"{d['tela']} {d['hz']} Hz" if d.get("tela") else None),
                 ("RAM", f"{d['ram_gb']:g} GB" if d.get("ram_gb") else None),
                 ("memória virtual", avaliar_pagefile(d["pagefile"], d.get("ram_gb"))[1] if d.get("pagefile") else None),
                 ("processador", d.get("cpu")),
                 ("sistema", (d.get("so") or "")[:48])], recuo=0)
    dir_ = ui.kv([("mesh shaders", sim_nao(pl["mesh"])), ("DLSS", sim_nao(pl["dlss"])),
                  ("geração DLSS", sim_nao(pl["fg"])), ("ray tracing", sim_nao(pl["rt"]))], recuo=0)
    out = [ui.caixa(ui.colunas([esq, dir_], 4), titulo="este PC", rodape=f"classe {d['classe']}")]
    if d.get("outras_placas"):
        out.append(ui.fraco(f"  outras placas: {', '.join(d['outras_placas'])}"))
    if d["conselhos"]:
        out.append("")
        out.append(ui.secao("o que já se sabe para esta máquina", "laranja"))
        out += ["  " + ui.info(c) for c in d["conselhos"]]
    out.append("")
    out.append(ui.rodape("ldr compat (como cada port roda nesta placa)", "ldr perfil sugerir", "ldr ia preparar"))
    return "\n".join(out)
