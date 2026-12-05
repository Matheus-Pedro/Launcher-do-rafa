"""O testes.py do servidor-online (as partidas do LDR numa tabela só delas)."""

import importlib
import os
import sys
import unittest
from pathlib import Path

from tests.base import ComPasta

SERVIDOR = Path(__file__).resolve().parents[2] / "servidor-online"


@unittest.skipUnless((SERVIDOR / "testes.py").is_file(), "fora do repositório do launcher")
class Servidor(ComPasta):
    def setUp(self):
        super().setUp()
        os.environ["DATA_DIR"] = str(self.tmp / "data")
        sys.path.insert(0, str(SERVIDOR))
        import relatorios
        import testes

        self.rel = importlib.reload(relatorios)
        self.rel._db = None
        self.t = importlib.reload(testes)

    def tearDown(self):
        sys.path.remove(str(SERVIDOR))
        os.environ.pop("DATA_DIR", None)
        super().tearDown()

    def test_guarda_e_le(self):
        ok = {"tester": "ab" * 12, "exp": "thin-order", "lado": "b", "result": "caiu", "minutes": 12, "nota": 4,
              "settings": {"DONNIE_X": "1", "MAL vai": "x"}}
        self.assertEqual(self.t.add(ok)[0], 200)
        self.assertEqual(self.t.add({**ok, "tester": "curto"})[0], 400)
        self.assertEqual(self.t.add({**ok, "exp": "Ruim!"})[0], 400)
        self.assertEqual(self.t.add({**ok, "lado": ""})[0], 400)
        ls = self.t.linhas("thin-order")["linhas"]
        self.assertEqual(len(ls), 1)
        self.assertNotEqual(ls[0]["tester"], "ab" * 12)  # guardado como hash
        self.assertEqual(ls[0]["settings"], '{"DONNIE_X":"1"}')
        self.assertEqual(self.t.lista()["experimentos"][0]["b"], 1)

    def test_fora_das_contas_publicas(self):
        self.t.add({"tester": "cd" * 12, "exp": "e1", "lado": "a", "result": "caiu", "port": "donnie", "versao": "v9.9.9"})
        n = self.rel.db().execute("SELECT COUNT(*) FROM sessions").fetchone()[0]
        self.assertEqual(n, 0)


if __name__ == "__main__":
    unittest.main()
