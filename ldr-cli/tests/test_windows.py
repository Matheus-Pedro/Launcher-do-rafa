"""ldr windows (o plano, sem mexer no registro) e o jogo achado pela pasta em que o ldr foi aberto."""

import os
import tempfile
import unittest
from pathlib import Path

from ldr import sistema, windows


class Windows(unittest.TestCase):
    def test_path(self):
        self.assertEqual(windows.path_com(Path("C:/x/LDR"), ""), str(Path("C:/x/LDR")))
        self.assertEqual(windows.path_com(Path("C:/x/LDR"), "C:/a;"), "C:/a;" + str(Path("C:/x/LDR")))
        ja = "C:/a;" + str(Path("C:/x/LDR"))
        self.assertEqual(windows.path_com(Path("C:/x/LDR"), ja), ja)
        self.assertEqual(windows.path_sem(Path("C:/x/LDR"), ja), "C:/a")

    def test_comando_menu(self):
        self.assertEqual(windows.comando_menu("C:\\L\\ldr.exe"), 'cmd.exe /k cd /d "%V" & "C:\\L\\ldr.exe"')
        c = windows.comando_menu("C:\\L\\ldr.exe", "C:\\W\\wt.exe", "%1")
        self.assertEqual(c, '"C:\\W\\wt.exe" -d "%1." cmd.exe /k "C:\\L\\ldr.exe"')

    def test_plano(self):
        with tempfile.TemporaryDirectory() as t:
            b = Path(t) / "LDR"
            exe = Path(t) / "Downloads" / "ldr.exe"
            p = windows.plano(b, True, exe, None, "C:/a")
            tipos = [a[0] for a in p["acoes"]]
            self.assertEqual(tipos, ["copiar", "path", "menu", "menu"])
            self.assertFalse(p["path_ja_tinha"])
            # rodando o próprio ldr.exe da pasta: nada a copiar; PATH já tem: nada a gravar
            b.mkdir()
            (b / "ldr.exe").write_bytes(b"x")
            p = windows.plano(b, True, b / "ldr.exe", None, str(b), menu=False)
            self.assertEqual(p["acoes"], [])
            p = windows.plano(b, False, "C:/py/python.exe", None, "")
            self.assertEqual(p["acoes"][0][0], "escrever")
            self.assertIn("ldr_exe.py", p["acoes"][0][2])
        self.assertIn("simulado", windows.texto({**p, "feito": False}))
        self.assertIn(windows.ROTULO, windows.texto({**p, "feito": True}))
        self.assertIn("saiu do PATH", windows.texto({"desfeito": True, "arquivos": []}))


class JogoAqui(unittest.TestCase):
    def test_pasta_atual_vem_primeiro(self):
        antes = os.getcwd()
        with tempfile.TemporaryDirectory() as t:
            (Path(t) / sistema.JOGO_EXES[0]).write_bytes(b"")
            try:
                os.chdir(t)
                self.assertEqual(sistema.achar_jogo({"jogo": "/nao/existe"}).parent.resolve(), Path(t).resolve())
            finally:
                os.chdir(antes)


if __name__ == "__main__":
    unittest.main()
