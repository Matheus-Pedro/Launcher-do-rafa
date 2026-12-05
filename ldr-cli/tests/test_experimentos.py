import random
import unittest

from ldr import experimentos
from tests.base import ComPasta, repo_donnie

BOM = {"id": "thin-order", "estado": "teste", "a": {"DONNIE_X": "0"}, "b": {"DONNIE_X": "1"}}


class Experimentos(ComPasta):
    def test_validar(self):
        self.assertEqual(experimentos.validar(BOM, "x", {"DONNIE_X"}), [])
        ruim = {"id": "Ruim!", "estado": "talvez", "a": {"DONNIE_X": "1"}, "b": {"DONNIE_X": "1", "OUTRA": 1}}
        p = experimentos.validar(ruim, "r", {"DONNIE_X"})
        self.assertTrue(any("id inválido" in x for x in p))
        self.assertTrue(any("estado" in x for x in p))
        self.assertTrue(any("OUTRA" in x for x in p))
        self.assertTrue(any("não existe no código" in x for x in experimentos.validar(BOM, "x", set())))

    def test_lado_equilibra(self):
        h = [{"exp": "e", "lado": "a", "resultado": "ok"}] * 3 + [{"exp": "e", "lado": "b", "resultado": "ok"}]
        self.assertEqual(experimentos.escolher_lado(h, "e"), "b")
        self.assertIn(experimentos.escolher_lado([], "e", sorteio=1), "b")
        # não abriu não conta como partida jogada
        h = [{"exp": "e", "lado": "a", "resultado": "nao_abriu"}]
        self.assertEqual(experimentos.escolher_lado(h, "e", sorteio=0), "a")

    def test_novo_e_carregar(self):
        repo = repo_donnie(self.tmp / "donnie")
        f = experimentos.novo(repo, "teste-um", {"DONNIE_OLD_OFF": "1"}, "Título", objetivo="fps")
        lst = experimentos.carregar_local(repo)
        self.assertEqual(lst[0]["id"], "teste-um")
        self.assertEqual(lst[0]["a"], {"DONNIE_OLD_OFF": "0"})
        self.assertEqual(experimentos.validar(lst[0], f, {"DONNIE_OLD_OFF"}), [])

    def test_resultado_pareado(self):
        rnd = random.Random(3)
        linhas = []
        for pc in range(12):
            base = 10 + pc  # PCs diferentes, FPS diferentes: o pareamento tira isso
            for lado in "ab":
                for _ in range(20):
                    linhas.append({"tester": f"pc{pc}", "lado": lado, "resultado": "ok", "minutos": 15 + rnd.random(),
                                   "fps_avg": base * (1.05 if lado == "b" else 1.0) + rnd.uniform(-0.1, 0.1), "nota": 4})
        linhas.append({"tester": "so-a", "lado": "a", "resultado": "caiu", "minutos": 1, "fps_avg": None})
        r = experimentos.resultado({"id": "x", "objetivo": "fps"}, linhas)
        self.assertEqual(r["pcs_pareados"], 12)
        self.assertEqual(r["a"]["sessoes"], 240)  # o PC que só jogou o A não entra
        self.assertAlmostEqual(r["metricas"]["fps"]["diff_rel"], 0.05, places=2)
        self.assertEqual(r["veredito"], "aprovar", r)


if __name__ == "__main__":
    unittest.main()
