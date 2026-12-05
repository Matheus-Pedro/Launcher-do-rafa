"""Cada PC é um PC (classe, perfil, compat por família), a proteção das mudanças (patch, instalar --local) e a IA."""

import io
import json
import os
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest import mock

from tests.base import ComPasta, git, repo_donnie
from ldr import cli, config, experimentos, ia, instalar, jogar, mcp, patch, pc, perfil, ui


class Placas(unittest.TestCase):
    def test_familias(self):
        casos = {
            "NVIDIA GeForce RTX 3060 Ti": ("nvidia-rtx30", True, True, False),
            "NVIDIA GeForce RTX 4060 Laptop GPU": ("nvidia-rtx40", True, True, True),
            "NVIDIA GeForce RTX 5090": ("nvidia-rtx50", True, True, True),
            "NVIDIA GeForce GTX 1660 SUPER": ("nvidia-gtx16", True, False, False),
            "NVIDIA GeForce GTX 1060 6GB": ("nvidia-gtx10", False, False, False),
            "Radeon RX 580 Series": ("amd-polaris", False, False, False),
            "AMD Radeon RX 5700 XT": ("amd-rdna1", False, False, False),
            "AMD Radeon RX 6700 XT": ("amd-rdna2", True, False, False),
            "AMD Radeon RX 7900 XTX": ("amd-rdna3", True, False, False),
            "AMD Radeon RX 9070": ("amd-rdna4", True, False, False),
            "Intel(R) Arc(TM) A770 Graphics": ("intel-arc", True, False, False),
            "Intel(R) UHD Graphics 630": ("intel-integrada", False, False, False),
            "AMD Radeon(TM) Graphics": ("amd-integrada", False, False, False),
        }
        for nome, (fam, mesh, dlss, fg) in casos.items():
            p = pc.entender_placa(nome)
            self.assertEqual((p["familia"], p["mesh"], p["dlss"], p["fg"]), (fam, mesh, dlss, fg), nome)
        self.assertIsNone(pc.entender_placa("Placa Misteriosa")["familia"])

    def test_classe(self):
        self.assertEqual(pc.classe("NVIDIA GeForce RTX 3060", 12, 31.9), "nvidia-rtx30-12g-32r")
        self.assertEqual(pc.classe("Radeon RX 580 Series", 8, 16), "amd-polaris-8g-16r")
        self.assertEqual(pc.classe("", None, None), "outra-outra-?g-?r")

    def test_conselhos(self):
        d = {"placa": pc.entender_placa("Radeon RX 580"), "ram_gb": 16, "vram_gb": 8}
        c = " ".join(pc.conselhos(d))
        self.assertIn("Old Wolf", c)
        self.assertIn("Leve", c)


class Perfil(ComPasta):
    def setUp(self):
        super().setUp()
        self.cfg = config.carregar()

    def test_definir_tirar_e_historico(self):
        r = perfil.definir(self.cfg, ["donnie_menu_dlss=performance"], "fps baixo")
        self.assertEqual(r["chaves"], {"DONNIE_MENU_DLSS": "performance"})
        perfil.definir(self.cfg, ["DONNIE_MENU_DLSS=quality"])
        p = perfil.ativo(self.cfg)
        self.assertEqual(p["chaves"]["DONNIE_MENU_DLSS"], "quality")
        self.assertEqual([h["para"] for h in p["historico"]], ["performance", "quality"])
        self.assertEqual(p["motivos"]["DONNIE_MENU_DLSS"], "fps baixo")
        perfil.tirar(self.cfg, ["DONNIE_MENU_DLSS"])
        self.assertEqual(perfil.chaves_ativas(self.cfg), {})

    def test_so_chaves_donnie(self):
        with self.assertRaises(Exception):
            perfil.definir(self.cfg, ["PATH=C:\\"])
        with self.assertRaises(Exception):
            perfil.definir(self.cfg, ["VICTORY_X=1"])

    def test_ordem_perfil_experimento_set(self):
        ch, sobre = perfil.mesclar({"DONNIE_A": "1", "DONNIE_B": "x"}, {"DONNIE_A": "0"}, {"DONNIE_C": "2"})
        self.assertEqual(ch, {"DONNIE_A": "0", "DONNIE_B": "x", "DONNIE_C": "2"})
        self.assertEqual(sobre, ["DONNIE_A"])

    def test_conflito_com_o_f1(self):
        home = Path(os.environ["DONNIE_HOME"])
        home.mkdir(parents=True)
        (home / "donnie-settings.txt").write_text("DONNIE_MENU_DLSS=quality\nDONNIE_MENU_FPS=60\n", encoding="utf-8")
        r = perfil.definir(self.cfg, ["DONNIE_MENU_DLSS=performance", "DONNIE_MENU_FPS=60"])
        self.assertEqual([c["chave"] for c in r["conflitos"]], ["DONNIE_MENU_DLSS"])

    def test_exportar_importar(self):
        perfil.definir(self.cfg, ["DONNIE_LEAN=1"], "pouca VRAM")
        f = self.tmp / "p.json"
        f.write_text(json.dumps(perfil.exportar(self.cfg)), encoding="utf-8")
        r = perfil.importar(self.cfg, f, "do-amigo")
        self.assertEqual(r["chaves"], {"DONNIE_LEAN": "1"})
        self.assertIn("do-amigo", [x["nome"] for x in perfil.lista()])
        ruim = self.tmp / "ruim.json"
        ruim.write_text(json.dumps({"ldr_perfil": 1, "chaves": {"PATH": "x"}}), encoding="utf-8")
        with self.assertRaises(Exception):
            perfil.importar(self.cfg, ruim)

    def test_opcoes_do_menu(self):
        txt = '''
const PRESET: &str = "DONNIE_PRESET";
const ON: L3 = L3("Ligado", "On", "Activado");
const OFF: L3 = L3("Desligado", "Off", "Desactivado");
const UNSET_ON: &[(&str, L3)] = &[("", OFF), ("1", ON)];
const CONTROLS_TAB: usize = 3;
    // ---- Imagem ----
    Item { var: PRESET, tab: 0, label: L3("Modo", "Mode", "Modo"), values: &[("", L3("Personalizado", "Custom", "x")), ("lite", L3("Leve", "Lite", "x"))], live: false,
        about: L3("Seis degraus", "Six", "Seis") },
    // ---- Luz ----
    Item { var: "DONNIE_BVH_BUILDER", tab: 1, label: L3("Ray tracing", "RT", "RT"), values: UNSET_ON, live: false,
        about: L3("Experimental", "x", "x") },
    Item { var: "DONNIE_KEYS", tab: CONTROLS_TAB, label: L3("Teclas", "Keys", "x"), values: &[("a", same("A"))], live: true,
        about: L3("Teclado", "x", "x") },
'''
        o = perfil.opcoes_de(txt)
        self.assertEqual([x["var"] for x in o], ["DONNIE_PRESET", "DONNIE_BVH_BUILDER", "DONNIE_KEYS"])
        self.assertEqual(o[0]["valores"], [("", "Personalizado"), ("lite", "Leve")])
        self.assertEqual(o[1]["valores"], [("", "Desligado"), ("1", "Ligado")])
        self.assertEqual([x["aba_nome"] for x in o], ["Imagem", "Luz", "Controles"])
        self.assertTrue(o[2]["ao_vivo"])


class PerfilNaPartida(ComPasta):
    def test_preparar_leva_o_perfil_e_o_set_manda(self):
        cfg = config.carregar()
        jogo = self.tmp / "jogo"
        jogo.mkdir()
        (jogo / "game_scarlett_master.exe").write_bytes(b"MZ")
        cfg["jogo"] = str(jogo)
        local = self.tmp / "build"
        local.mkdir()
        (local / "donnie.exe").write_bytes(b"MZ local")
        r = instalar.instalar_local(cfg, "nvidia", local, "meu-fix")
        self.assertEqual(r["canal"], "local")
        self.assertTrue(r["versao"].endswith("+local.meu-fix"))
        perfil.definir(cfg, ["DONNIE_MENU_DLSS=performance", "DONNIE_LEAN=1"])
        p = jogar.preparar(cfg, "nvidia", extras=["DONNIE_LEAN=0"])
        self.assertEqual(p["chaves"], {"DONNIE_MENU_DLSS": "performance", "DONNIE_LEAN": "0"})
        self.assertEqual(p["sobrepostas"], ["DONNIE_LEAN"])
        self.assertEqual(p["canal"], "local")
        argv, _, _, _ = jogar.montar("nvidia", p["pasta"], p["exe"], p["chaves"])
        self.assertIn("DONNIE_MENU_DLSS=performance", argv)
        self.assertEqual(jogar.preparar(cfg, "nvidia", sem_perfil=True)["chaves"], {})

    def test_local_so_exe_precisa_de_base(self):
        cfg = config.carregar()
        exe = self.tmp / "donnie.exe"
        exe.write_bytes(b"MZ")
        with self.assertRaises(Exception):
            instalar.instalar_local(cfg, "nvidia", exe)


class Patches(ComPasta):
    def setUp(self):
        super().setUp()
        self.repo = repo_donnie(self.tmp / "Donnie")

    def _upstream(self, conteudo, tag):
        """Uma versão nova saindo no main (em outro ramo, como a atualização faria)."""
        git(self.repo, "stash", "-u", "-q") if git(self.repo, "status", "--porcelain").strip() else None
        git(self.repo, "checkout", "-q", "-b", "up", "donnie-v0.1.0")
        (self.repo / "NOVIDADES.md").write_text(conteudo)
        git(self.repo, "commit", "-qam", "nova")
        git(self.repo, "tag", tag)
        git(self.repo, "checkout", "-q", "-")

    def test_salvar_checar_aplicar(self):
        (self.repo / "crates/donnie-gpu/src/lib.rs").write_text("fn a() -> bool { false } // meu ajuste\n")
        (self.repo / "crates/donnie-gpu/src/novo.rs").write_text("// arquivo novo\n")
        r = patch.salvar(self.repo, "meu-ajuste", descricao="teste")
        self.assertEqual(r["base"], "donnie-v0.1.0")
        self.assertEqual(sorted(r["arquivos"]), ["crates/donnie-gpu/src/lib.rs", "crates/donnie-gpu/src/novo.rs"])
        self.assertTrue(patch.salvar(self.repo, "meu-ajuste")["igual"])
        # o checkout continua igual (nada de stash, reset ou checkout)
        self.assertIn("meu ajuste", (self.repo / "crates/donnie-gpu/src/lib.rs").read_text())
        # sai a 0.1.1 mexendo em outro arquivo: o patch entra limpo
        git(self.repo, "add", "-A")
        git(self.repo, "commit", "-qm", "meu trabalho")
        self._upstream("# Novidades\n\n## 0.1.1\n- nova\n", "donnie-v0.1.1")
        c = patch.checar(self.repo, "meu-ajuste")
        self.assertEqual(c["alvo"], "donnie-v0.1.1")
        self.assertTrue(c["entra"], c)
        self.assertEqual(git(self.repo, "worktree", "list").count("\n"), 1)  # a cópia temporária saiu
        a = patch.aplicar(self.repo, "meu-ajuste")
        self.assertTrue(a["entra"], a)
        wt = Path(a["pasta"])
        self.assertIn("meu ajuste", (wt / "crates/donnie-gpu/src/lib.rs").read_text())
        self.assertTrue((wt / "crates/donnie-gpu/src/novo.rs").is_file())
        self.assertIn("0.1.1", (wt / "NOVIDADES.md").read_text())
        self.assertEqual(a["ramo"], "ldr/meu-ajuste-0.1.1")
        self.assertEqual([p["nome"] for p in patch.pendentes(self.repo)], ["meu-ajuste"])

    def test_conflito_fica_marcado(self):
        (self.repo / "NOVIDADES.md").write_text("# Novidades\n\n## 0.1.0\n- primeira, do meu jeito\n")
        patch.salvar(self.repo, "texto")
        git(self.repo, "commit", "-qam", "meu")
        self._upstream("# Novidades\n\n## 0.1.0\n- primeira, do jeito deles\n", "donnie-v0.1.1")
        c = patch.checar(self.repo, "texto")
        self.assertFalse(c["entra"])
        self.assertEqual(c["conflitos"], ["NOVIDADES.md"])

    def test_nada_mudou(self):
        with self.assertRaises(Exception):
            patch.salvar(self.repo, "vazio")


class Ia(ComPasta):
    def test_preparar_escreve_e_preserva(self):
        cfg = config.carregar()
        pasta = self.tmp / "ia"
        pasta.mkdir()
        (pasta / "AGENTS.md").write_text("# minhas notas\nnão apague\n", encoding="utf-8")
        (pasta / "opencode.json").write_text(json.dumps({"model": "x/y"}), encoding="utf-8")
        r = ia.preparar(cfg, pasta, online=False)
        ag = (pasta / "AGENTS.md").read_text(encoding="utf-8")
        self.assertIn("não apague", ag)
        self.assertIn("Regras para mexer sem perder nada", ag)
        self.assertIn("ldr perfil set", ag)
        oc = json.loads((pasta / "opencode.json").read_text(encoding="utf-8"))
        self.assertEqual(oc["model"], "x/y")
        self.assertEqual(oc["mcp"]["ldr"]["type"], "local")
        self.assertEqual(oc["mcp"]["ldr"]["command"][-1], "mcp")
        mj = json.loads((pasta / ".mcp.json").read_text(encoding="utf-8"))
        self.assertEqual(mj["mcpServers"]["ldr"]["args"][-1], "mcp")
        self.assertEqual((pasta / "CLAUDE.md").read_text(encoding="utf-8"), "@AGENTS.md\n")
        # de novo: troca só o trecho do LDR
        ia.preparar(cfg, pasta, online=False)
        ag2 = (pasta / "AGENTS.md").read_text(encoding="utf-8")
        self.assertEqual(ag2.count(ia.INICIO), 1)
        self.assertIn("não apague", ag2)
        self.assertEqual(len(r["arquivos"]), 4)


class Familias(unittest.TestCase):
    def test_resultado_por_familia_e_cobertura(self):
        linhas = []
        for i in range(4):
            for lado, res in (("a", "caiu"), ("b", "ok")):
                linhas.append({"tester": f"n{i}", "lado": lado, "resultado": res, "minutos": 20, "fps_avg": 10 if lado == "a" else 11,
                               "gpu": "NVIDIA GeForce RTX 3060"})
        linhas.append({"tester": "amd1", "lado": "a", "resultado": "ok", "minutos": 20, "gpu": "Radeon RX 580 Series"})
        d = experimentos.resultado({"id": "x"}, linhas)
        self.assertEqual(d["familias"][0]["familia"], "nvidia-rtx30")
        self.assertEqual(d["familias"][0]["pcs"], 4)
        self.assertAlmostEqual(d["familias"][0]["fps_rel"], 0.1)
        faltam = {f["familia"]: f for f in d["faltam_familias"]}
        self.assertIn("amd-rdna2", faltam)
        self.assertTrue(faltam["amd-polaris"]["so_um_lado"])
        self.assertIn("família", experimentos.texto_resultado(d))


class Visual(unittest.TestCase):
    def test_largura_ignora_cores_e_tabela_alinha(self):
        with mock.patch.object(ui.E, "cor", 3), mock.patch.object(ui.E, "uni", True):
            s = ui.pinta("abc", "rosa")
            self.assertEqual(ui.largura(s), 3)
            self.assertEqual(ui.largura(ui.ajustar(s, 6)), 6)
            t = ui.tabela([{"a": ui.pinta("x", "verde"), "b": "1"}, {"a": "yyyy", "b": "22"}], ["a", "b"])
            linhas = [ui.ANSI.sub("", l) for l in t.split("\n")]
            self.assertEqual(len({len(l) for l in linhas}), 1)
            self.assertTrue(linhas[2].endswith(" 1"))  # números à direita
            self.assertEqual(ui.largura(ui.cortar(ui.pinta("abcdefghij", "rosa"), 5)), 5)

    def test_sem_cor_e_ascii(self):
        with mock.patch.object(ui.E, "cor", 0), mock.patch.object(ui.E, "uni", False):
            self.assertEqual(ui.pinta("x", "rosa"), "x")
            self.assertEqual(ui.barra(0.5, 4), "##..")
            self.assertEqual(ui.selo("aprovar"), "[APROVAR]")
            self.assertIn("|_____|", ui.logo("1"))
            self.assertTrue(all(ord(c) < 128 for c in ui.caixa("oi", titulo="t")))

    def test_ldr_sozinho_fora_do_terminal(self):
        out = io.StringIO()
        with redirect_stdout(out), mock.patch.object(ui, "interativo", return_value=False):
            self.assertEqual(cli.main([]), 0)
        self.assertIn("ldr ia preparar", out.getvalue())
        self.assertIn("cada PC é um PC", out.getvalue())


class McpNovas(ComPasta):
    def test_ferramentas_novas(self):
        for n in ("pc_perfil", "pastas", "compat", "perfil_definir", "perfil_tirar", "patch_checar", "ia_briefing"):
            self.assertIn(n, mcp.FERRAMENTAS)
        mcp.chamar("perfil_definir", {"pares": ["DONNIE_LEAN=1"], "motivo": "teste"})
        r = mcp.chamar("perfil_mostrar", {})
        self.assertEqual(r["chaves"], {"DONNIE_LEAN": "1"})
        d = mcp.chamar("pastas", {})
        self.assertTrue(any(i["regra"] == "sobrescreve" for i in d["itens"]) or d["itens"])


if __name__ == "__main__":
    unittest.main()
