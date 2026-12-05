"""gtahub (sem rede), o backup lendo o matrix com as cópias, e o arquivo de paginação."""

import unittest
from pathlib import Path
from unittest import mock

from tests.base import ComPasta

from ldr import backup, experimentos, forks, gtahub, pc, sistema


def repo(dono, nome, desc="", fork=False, size=2048):
    return {"owner": {"login": dono}, "name": nome, "full_name": f"{dono}/{nome}", "description": desc, "fork": fork,
            "size": size, "updated_at": "2026-12-04T10:00:00Z", "html_url": f"{gtahub.BASE}/{dono}/{nome}",
            "clone_url": f"{gtahub.BASE}/{dono}/{nome}.git"}


class Gtahub(ComPasta):
    def test_tipos(self):
        self.assertEqual(gtahub.tipo(repo("github", "a--b", "frozen 2026-12-01, gone from GitHub · x")), "saiu do GitHub")
        self.assertEqual(gtahub.tipo(repo("github", "a--b", "Read-only copy of github.com/a/b")), "cópia")
        self.assertEqual(gtahub.tipo(repo("fulano", "Darner", fork=True)), "fork do Darner")
        self.assertEqual(gtahub.tipo(repo("MrEikka", "jaxe")), "próprio")
        r = gtahub.resumo(repo("github", "a--b", "frozen 2026-11-27, gone from GitHub · o port", size=2 * 1024 * 1024))
        self.assertEqual((r["saiu_em"], r["descricao"], r["grande"]), ("2026-11-27", "o port", True))
        self.assertEqual(gtahub.copia_de("ProjectLeonida/mandy"), "github/ProjectLeonida--mandy")
        self.assertEqual(gtahub.copia_de("leonida/mandy", "git.leonida.now"), "github/git.leonida.now--leonida--mandy")

    def test_lista_marca_os_novos(self):
        lote = [repo("github", "a--b", "frozen 2026-12-01, gone from GitHub"), repo("MrEikka", "jaxe")]
        with mock.patch.object(gtahub, "api", side_effect=lambda c, **p: {"data": lote if p.get("page") == 1 else []}):
            d1 = forks.gtahub_lista()
            lote.append(repo("fulano", "novo"))
            d2 = forks.gtahub_lista()
            d3 = forks.gtahub_lista(tipo="saiu do GitHub")
        self.assertEqual(len(d1["repos"]), 2)
        self.assertEqual([r["nome"] for r in d2["repos"] if r.get("novo")], ["fulano/novo"])
        self.assertEqual([r["nome"] for r in d3["repos"]], ["github/a--b"])
        self.assertIn("gtahub", forks.texto_gtahub(d2))


class Backup(unittest.TestCase):
    def test_matrix_tem_donnie_e_as_copias(self):
        yml = Path(__file__).resolve().parents[2] / backup.WORKFLOW
        itens = {i["port"]: i for i in backup.lista(yml.read_text(encoding="utf-8"))}
        self.assertIn("donnie", itens)
        for p in ("victory-nvidia", "jaxe", "razda4a-xen", "mandy"):
            self.assertIn("git.gtahub.st", itens[p]["alt"] or "", p)
        self.assertIn("mandy-leonida", itens)
        self.assertIsNone(itens["sixmoon"]["alt"])


class Pagefile(unittest.TestCase):
    def test_ler(self):
        d = sistema.ler_pagefile({"auto": False, "uso": {"Name": "C:\\pagefile.sys", "AllocatedBaseSize": 8192,
                                                       "PeakUsage": 3000},
                                  "conf": [{"Name": "C:\\pagefile.sys", "InitialSize": 8192, "MaximumSize": 8192}]}, 24.0)
        self.assertEqual((d["gerenciado"], d["maximo_gb"], d["atual_gb"], d["unidades"]), (False, 8.0, 8.0, ["C:\\"]))
        auto = sistema.ler_pagefile({"auto": True, "uso": [{"Name": "C:\\pagefile.sys", "AllocatedBaseSize": 4096}], "conf": None})
        self.assertTrue(auto["gerenciado"])
        self.assertIsNone(auto["maximo_gb"])

    def test_avaliar(self):
        fixo = lambda gb: {"gerenciado": False, "maximo_gb": gb, "atual_gb": gb, "unidades": ["C:\\"]}
        self.assertFalse(pc.avaliar_pagefile(fixo(8), 15.8)[0])
        self.assertTrue(pc.avaliar_pagefile(fixo(32), 15.8)[0])
        self.assertTrue(pc.avaliar_pagefile(fixo(8), 32)[0] is False)  # menos de 16 GB é pouco em qualquer PC
        self.assertTrue(pc.avaliar_pagefile(fixo(16), 32)[0])
        ger = {"gerenciado": True, "maximo_gb": None, "atual_gb": 4, "unidades": ["C:\\"]}
        ok, _, dica = pc.avaliar_pagefile(ger, 15.8)
        self.assertTrue(ok)
        self.assertIn("40 GB", dica)
        self.assertFalse(pc.avaliar_pagefile({"gerenciado": False, "maximo_gb": 0, "atual_gb": 0, "unidades": []}, 16)[0])
        self.assertIsNone(pc.avaliar_pagefile(None, 16)[0])

    def test_conselho_em_16gb(self):
        p = {"placa": pc.entender_placa("NVIDIA GeForce RTX 3060"), "ram_gb": 15.8, "vram_gb": 12,
             "pagefile": {"gerenciado": False, "maximo_gb": 4, "atual_gb": 4, "unidades": ["C:\\"]}}
        self.assertTrue(any("memória virtual" in c for c in pc.conselhos(p)))


class Alvo(unittest.TestCase):
    def test_para(self):
        e = {"id": "x", "estado": "teste", "b": {"DONNIE_X": "1"}, "para": {"familias": ["nvidia-rtx30"], "vram_max_gb": 6}}
        self.assertTrue(experimentos.serve(e, {"familia": "nvidia-rtx30", "vram_gb": 6}))
        self.assertTrue(experimentos.serve(e, {"familia": "nvidia-rtx30", "vram_gb": 4}))
        self.assertFalse(experimentos.serve(e, {"familia": "nvidia-rtx30", "vram_gb": 12}))
        self.assertFalse(experimentos.serve(e, {"familia": "amd-rdna3", "vram_gb": 4}))
        self.assertFalse(experimentos.serve(e, None))
        self.assertTrue(experimentos.serve({"id": "y"}, None))
        self.assertEqual(experimentos.ativos([e], maquina={"familia": "nvidia-rtx30", "vram_gb": 12}), [])
        ruim = {**e, "para": {"familias": ["nvidia-rtx99"]}}
        self.assertTrue(any("família desconhecida" in p for p in experimentos.validar(ruim)))


if __name__ == "__main__":
    unittest.main()
