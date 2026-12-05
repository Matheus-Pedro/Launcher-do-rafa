"""Gera as telas do manual com um PC de exemplo (RTX 3060 12 GB, 16 GB de RAM), em ANSI. A do compat lê o painel
público de verdade (precisa de internet)."""
import io, os, sys, contextlib
from pathlib import Path
AQUI = Path(__file__).resolve().parent
sys.path.insert(0, str(AQUI.parents[1]))
(AQUI / "telas").mkdir(exist_ok=True)
os.environ.setdefault("LDR_HOME", str(AQUI / "telas" / "_home"))
os.environ.setdefault("LDR_DADOS", str(AQUI / "telas" / "_dados"))
os.environ.update(COLUMNS="96", LDR_COR="1", COLORTERM="truecolor", LDR_SPINNER="0")
from ldr import sistema, instalar, jogar, cli, pc, windows, tela, config, ui
P = {"nome": "NVIDIA GeForce RTX 3060", "vram_gb": 12.0, "driver": "32.0.15.6614", "tela": "1920x1080", "hz": 144}
sistema.WINDOWS = True
sistema.placa_principal = lambda: P
sistema.placas = lambda: [P]
sistema.ram_gb = lambda: 15.8
sistema.cpu = lambda: "AMD Ryzen 5 5600"
sistema.so = lambda: "Windows 11 Pro 24H2"
sistema.pagefile = lambda: {"automatico": False, "gerenciado": False, "atual_gb": 8.0, "maximo_gb": 8.0, "pico_gb": 5.1, "unidades": ["C:\\"], "limite_gb": 23.8}
sistema.achar_jogo = lambda cfg: "D:\\Jogos\\GTA VI\\game_scarlett_master.exe"
sistema.jogo_aqui = lambda: "D:\\Jogos\\GTA VI\\game_scarlett_master.exe"
sistema.espaco_livre_gb = lambda p: 212.0
instalar.atual = lambda p: ("0.2.1", "x") if p == "nvidia" else (None, None)
instalar.info_versao = lambda p, v: {"canal": "teste"}
fps = [41, 44, 39, 47, 45, 48, 46, 50, 49, 52]
jogar.historico = lambda: [{"quando": "2026-12-05 21:10", "versao": "0.2.1", "resultado": "ok", "minutos": 14, "fps_avg": f, "exp": "sync-fine", "enviado": True} for f in fps]
windows.integrado = lambda: False
cfg = config.carregar(); cfg.update(papel="tester", canal="teste", perfil="meu-pc")
config.carregar = lambda: cfg
ui.configurar() if hasattr(ui, "configurar") else None

def grava(nome, f):
    b = io.StringIO()
    with contextlib.redirect_stdout(b):
        f()
    (AQUI / "telas" / f"{nome}.ans").write_text(b.getvalue(), encoding="utf-8")

grava("tela", lambda: (print(ui.logo(cli.VERSION)), print(), print(tela.painel_estado(tela.estado(cfg)))))
grava("menu", lambda: print("\n".join(("  " + ui.pinta("❯ " + o[0].ljust(27), 'rosa', negrito=True) if i == 0 else "    " + o[0].ljust(27)) + "  " + ui.fraco(o[1]) for i, o in enumerate(x for x in tela.opcoes_menu('tester', False)[:8] if x))))
grava("pc", lambda: print(pc.texto(pc.perfil())))
d = windows.plano(windows.Path("C:/Users/voce/AppData/Local/Programs/LDR"), True, "C:/Users/voce/Downloads/ldr.exe", None, "")
d["ldr"] = "C:\\Users\\voce\\AppData\\Local\\Programs\\LDR\\ldr.exe"
grava("windows", lambda: print(windows.texto({**d, "feito": True})))
grava("ajuda", lambda: print(tela.ajuda_texto()))
grava("compat", lambda: cli.main(["compat"]))

# a rodada: uma partida que fechou para configurar e o resumo no fim
from ldr import jogar
s1 = {"resultado": "ok", "minutos": 1.7, "fps_avg": None, "vale": "configurando", "exp": "sync-fine",
      "f1_mudou": {"DONNIE_MENU_DLSS": (None, "performance"), "DONNIE_FRAMEGEN": ("1", "0")}, "marcas": [],
      "enviado": False, "arquivo": "C:\\Users\\voce\\AppData\\Local\\ldr\\sessoes\\20261205-211004-3f2a.json"}
def rodada_tela():
    print(jogar.texto(s1))
    print()
    print(ui.rodape("Enter reabre igual", "C muda uma chave e reabre", "L o log", "S sai"))
    print("  > ")
grava("rodada", rodada_tela)
rp = [dict(s1), {"resultado": "ok", "minutos": 16.2, "fps_avg": 47.5, "vale": "teste", "f1_mudou": {}, "marcas": [{"min": 9.4, "nota": "travada na ponte"}]},
      {"resultado": "caiu", "minutos": 6.1, "fps_avg": 44.0, "vale": "teste", "f1_mudou": {}, "marcas": []}]
grava("rodada_fim", lambda: print(jogar.texto({"ja_mostrada": True, "rodada_partidas": rp})))
grava("jogando", lambda: print("  " + ui.fraco("enquanto joga: M marca um momento (travada, bug)  ·  K fecha o jogo travado") + "\n  " + ui.pinta("●", "verde") + " jogando 09:24  ·  47.5 fps  ·  1 marca(s)"))
