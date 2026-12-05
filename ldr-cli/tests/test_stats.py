import unittest

from ldr import stats


class Stats(unittest.TestCase):
    def test_wilson_conhecido(self):
        lo, hi = stats.wilson(10, 100)
        self.assertAlmostEqual(lo, 0.0552, places=3)
        self.assertAlmostEqual(hi, 0.1744, places=3)
        self.assertEqual(stats.wilson(0, 0), (None, None))

    def test_newcombe_contem_a_diferenca(self):
        d = stats.diferenca(20, 100, 38, 100)
        self.assertAlmostEqual(d["diff"], 0.18)
        self.assertLess(d["lo"], 0.18)
        self.assertGreater(d["lo"], 0)  # piora clara
        self.assertGreater(d["hi"], 0.18)

    def test_sinal(self):
        self.assertEqual(stats.sinal(5, 5), 1.0)
        self.assertLess(stats.sinal(10, 0), 0.01)

    def test_bootstrap_e_reproduzivel(self):
        v = [0.01, 0.03, -0.02, 0.05, 0.02, 0.04]
        self.assertEqual(stats.bootstrap_media(v), stats.bootstrap_media(v))

    def _lado(self, n, q, l, pcs=20):
        return {"sessoes": n, "quedas": q, "long10": l, "pcs": pcs}

    def test_reprova_quando_cai_mais(self):
        v = stats.veredito(self._lado(400, 80, 70), self._lado(400, 150, 55))
        self.assertEqual(v["veredito"], "reprovar")

    def test_medicao_mudou_ignora_o_caiu(self):
        v = stats.veredito(self._lado(400, 40, 70), self._lado(400, 120, 72), medicao_mudou=True)
        self.assertNotEqual(v["veredito"], "reprovar")
        self.assertTrue(any("contar a queda" in x for x in v["alertas"]))

    def test_faltam_dados(self):
        v = stats.veredito(self._lado(5, 1, 1, 2), self._lado(6, 0, 2, 2))
        self.assertEqual(v["veredito"], "faltam_dados")

    def test_aprova_quando_nada_piora(self):
        a = self._lado(2000, 200, 400)
        b = self._lado(2000, 150, 430)
        b["fps_rel"] = [0.02, 0.03, 0.01, 0.04, 0.02, 0.03]
        v = stats.veredito(a, b, objetivo="quedas")
        self.assertEqual(v["veredito"], "aprovar", v)

    def test_fps_menor_reprova(self):
        a = self._lado(300, 30, 60)
        b = self._lado(300, 30, 60)
        b["fps_rel"] = [-0.10, -0.12, -0.08, -0.11, -0.09, -0.10]
        self.assertEqual(stats.veredito(a, b)["veredito"], "reprovar")


if __name__ == "__main__":
    unittest.main()
