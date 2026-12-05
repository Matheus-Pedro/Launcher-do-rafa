import unittest

from ldr import logs


def quadro(t, fps, draws):
    return f"2026-12-05T10:{t // 60:02d}:{t % 60:02d}.000Z  INFO donnie_gpu::host: {fps} fps, {1000 / fps:.1f} ms/frame (3.0 preparing: copies 1.0 ms 2.0 MB), {draws} draws/frame, dropped 0 draws"


class Logs(unittest.TestCase):
    def test_fps_sem_aquecimento_e_sem_menu(self):
        linhas = ["2026-12-05T10:00:00.000Z INFO donnie: DONNIE_THIN=1 DONNIE_LEAN=low"]
        linhas += [quadro(t, 300.0, 50) for t in range(5, 60, 5)]           # menu: poucos desenhos
        linhas += [quadro(t, 9.0, 900) for t in range(60, 240, 5)]          # 3 primeiros minutos no mundo: fora
        linhas += [quadro(t, 15.0, 900) for t in range(240, 1500, 5)]       # jogando
        a = logs.analisar("\n".join(linhas))
        self.assertEqual(a["resultado"], "ok")
        self.assertEqual(a["fps_avg"], 15.0)
        self.assertGreater(a["minutos"], 20)
        self.assertEqual(a["chaves"]["DONNIE_LEAN"], "low")

    def test_queda_e_endereco(self):
        txt = "\n".join([quadro(t, 12.0, 800) for t in range(0, 600, 5)] +
                        ["donnie: unhandled exception 0x80000003 at donnie-image-b99f876b74d4a77f.dll+0x2219650"])
        a = logs.analisar(txt)
        self.assertEqual(a["resultado"], "caiu")
        self.assertEqual(a["endereco"], "0x2219650")

    def test_first_chance_nao_e_queda(self):
        a = logs.analisar(quadro(0, 12.0, 800) + "\nfirst-chance exception 0xc0000005\n" + quadro(700, 12.0, 800))
        self.assertEqual(a["resultado"], "ok")

    def test_saida_zero_tira_erro_tratado(self):
        txt = quadro(0, 12.0, 800) + "\nthread panicked at src/x.rs\n" + quadro(700, 12.0, 800)
        self.assertEqual(logs.analisar(txt, codigo_saida=0)["resultado"], "ok")
        self.assertEqual(logs.analisar(txt)["resultado"], "caiu")

    def test_device_removed_conta_mesmo_com_saida_zero(self):
        txt = quadro(0, 12.0, 800) + "\nERROR device removed (0x887a0006)\n"
        self.assertEqual(logs.analisar(txt, codigo_saida=0)["resultado"], "caiu")

    def test_codigo_de_queda_sem_linha(self):
        a = logs.analisar(quadro(0, 12.0, 800) + "\n" + quadro(400, 12.0, 800), codigo_saida=-1073741819)
        self.assertEqual(a["resultado"], "caiu")
        self.assertIn("C0000005", a["queda"])

    def test_nao_abriu(self):
        self.assertEqual(logs.analisar("", minutos_processo=0.2)["resultado"], "nao_abriu")

    def test_enderecos_conhecidos(self):
        md = "# x\n\n## `+0x2219650`: Series S with DLAA\n\n- **What:** stops\n\n## `+0x10`: outro\ntexto\n"
        k = logs.enderecos_conhecidos(md)
        self.assertEqual(k["0x2219650"]["titulo"], "Series S with DLAA")
        self.assertIn("stops", k["0x2219650"]["texto"])
        self.assertIn("0x10", k)


if __name__ == "__main__":
    unittest.main()
