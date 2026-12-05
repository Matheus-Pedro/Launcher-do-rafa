"""ldr jogar em rodada: reabrir mantém o lado, partida curta é "configurando", o F1 por cima do experimento tira a
partida do teste, o que mudou no F1 fica na partida. Sem Windows: o processo e o relógio são de mentira."""

import itertools
import os
import time
from pathlib import Path
from unittest import mock

from tests.base import ComPasta

from ldr import config, experimentos, instalar, jogar, sistema

EXP = {"id": "e1", "estado": "teste", "port": "donnie", "a": {"DONNIE_X": "0"}, "b": {"DONNIE_X": "1"}}


class Proc:
    pid = 1

    def poll(self):
        return 0

    def wait(self):
        return 0


class Rodada(ComPasta):
    def preparar_pc(self):
        cfg = config.carregar()
        jogo = self.tmp / "jogo"
        jogo.mkdir()
        (jogo / "game_scarlett_master.exe").write_bytes(b"MZ")
        cfg.update(jogo=str(jogo), enviar=False)
        build = self.tmp / "build"
        build.mkdir()
        (build / "donnie.exe").write_bytes(b"MZ")
        instalar.instalar_local(cfg, "nvidia", build, "t")
        self.f1 = Path(os.environ["DONNIE_HOME"]) / "donnie-settings.txt"
        self.f1.parent.mkdir(parents=True, exist_ok=True)
        return cfg

    def rodar(self, cfg, duracoes, respostas, mudar_f1=None):
        """duracoes: minutos de cada partida; respostas: o que o tester digita, na ordem."""
        relogio = {"t": 1_000_000.0}
        fila = list(duracoes)

        def esperar(proc, pasta, inicio, teclas=True):
            if mudar_f1:
                self.f1.write_text(mudar_f1.pop(0) if mudar_f1 else "", encoding="utf-8")
            relogio["t"] += fila.pop(0) * 60
            return 0, [{"min": 1.0, "nota": "travadinha"}], False

        with mock.patch.object(sistema, "WINDOWS", True), mock.patch.object(sistema, "jogo_aberto", return_value=False), \
                mock.patch.object(jogar, "_interativo", return_value=True), \
                mock.patch.object(jogar.subprocess, "Popen", return_value=Proc()), \
                mock.patch.object(jogar, "esperar", side_effect=esperar), \
                mock.patch.object(jogar.time, "time", side_effect=lambda: relogio["t"]), \
                mock.patch.object(jogar.time, "sleep"), \
                mock.patch.object(experimentos, "carregar", return_value=[EXP]), \
                mock.patch.object(sistema, "placa_principal", return_value={"nome": "NVIDIA GeForce RTX 3060", "vram_gb": 12}), \
                mock.patch.object(sistema, "cpu", return_value="cpu"), mock.patch.object(sistema, "so", return_value="so"), \
                mock.patch("builtins.input", side_effect=respostas), mock.patch("builtins.print"):
            return jogar.jogar(cfg, "nvidia", exp_id="e1")

    def test_reabrir_mantem_o_lado_e_curta_e_configurando(self):
        cfg = self.preparar_pc()
        # 1ª: 1 min (configurando) → Enter reabre; 2ª: 15 min → nota 4 → sai
        s = self.rodar(cfg, [1.8, 15], ["", "4", "s"],
                       mudar_f1=["DONNIE_MENU_DLSS=performance\n", "DONNIE_MENU_DLSS=performance\n"])
        hs = jogar.historico()
        self.assertEqual(len(hs), 2)
        self.assertEqual(hs[0]["lado"], hs[1]["lado"])  # reabrir não sorteia de novo
        self.assertEqual(hs[0]["rodada"], hs[1]["rodada"])
        self.assertEqual([h["vale"] for h in hs], ["configurando", "teste"])
        self.assertIsNone(hs[0]["nota"])
        self.assertEqual(hs[1]["nota"], 4)
        self.assertEqual(hs[0]["f1_mudou"], {"DONNIE_MENU_DLSS": [None, "performance"]})
        self.assertEqual(hs[1]["f1_mudou"], {})
        self.assertEqual(hs[1]["marcas"][0]["nota"], "travadinha")
        self.assertTrue(hs[0]["primeira_da_versao"])
        self.assertFalse(hs[1]["primeira_da_versao"])
        self.assertEqual(len(s["rodada_partidas"]), 2)
        self.assertIn("rodada: 2 partidas", jogar.texto(s))

    def test_f1_por_cima_do_experimento_fica_fora(self):
        cfg = self.preparar_pc()
        self.f1.write_text("DONNIE_X=1\n", encoding="utf-8")
        self.rodar(cfg, [12], ["s"])  # sem nota: fora do teste
        h = jogar.historico()[-1]
        self.assertEqual(h["vale"], "fora")
        self.assertEqual(h["f1_sobre_exp"], ["DONNIE_X"])
        self.assertEqual(jogar.reenviar(cfg)["enviadas"], 0)

    def test_mudar_uma_chave_e_reabrir(self):
        cfg = self.preparar_pc()
        self.rodar(cfg, [1.8, 1.8], ["DONNIE_MENU_DLSS=quality", "s"])
        hs = jogar.historico()
        self.assertNotIn("DONNIE_MENU_DLSS", hs[0]["chaves"])
        self.assertEqual(hs[1]["chaves"]["DONNIE_MENU_DLSS"], "quality")
        self.assertEqual(hs[0]["lado"], hs[1]["lado"])
        self.assertEqual(hs[1]["pedido"]["extras"], ["DONNIE_MENU_DLSS=quality"])

    def test_classificar_travou(self):
        a = {"resultado": "ok"}
        self.assertEqual(jogar.classificar(a, 0.5, travou=True), "teste")
        self.assertEqual(a["resultado"], "caiu")
        self.assertEqual(jogar.diff_f1({"A": "1", "B": "2"}, {"A": "1", "B": "3", "C": "x"}),
                         {"B": ("2", "3"), "C": (None, "x")})
