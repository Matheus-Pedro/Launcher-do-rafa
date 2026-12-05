import hashlib
import io
import json
import os
import unittest
import zipfile
from pathlib import Path
from unittest import mock

from ldr import forks, instalar, jogar, mcp
from tests.base import AQUI, ComPasta


class Forks(unittest.TestCase):
    def test_lista_da_secao(self):
        lst = forks.da_lista((AQUI / "fixtures/awesome.md").read_text())
        repos = [f["repo"] for f in lst]
        self.assertEqual(repos, ["readmet3xt-lab/foxhound", "TrustNo1/Darner", "bymsec/victory-rx580", "Linox-IDK/LNX-victory"])
        self.assertNotIn("fxceless/blackbebec", repos)  # só citado no aviso de derrubados
        self.assertEqual(lst[1]["host"], "git.gtahub.st")

    def test_classificar(self):
        temas, chaves, nota = forks.classificar("Fix VRAM leak in heap pool (JAXE_SMALL_BUFFER_POOL)")
        self.assertIn("memória", temas)
        self.assertEqual(chaves, ["JAXE_SMALL_BUFFER_POOL"])
        self.assertGreater(nota, forks.classificar("docs: typo")[2])


class ForksStatus(ComPasta):
    def test_um_recusado_nao_derruba(self):
        from ldr.util import LdrErro

        def gh_existe(caminho):
            if "ruim" in caminho:
                raise LdrErro("HTTP 403")
            return None if "sumiu" in caminho else {"archived": False, "pushed_at": "2026-12-05T00:00:00Z"}

        def achar(repo, host="github.com"):  # o gtahub: só o Darner e a cópia do "copiado"
            if repo == "T/Darner":
                return "T/Darner", {"updated_at": "2026-12-05T00:00:00Z", "description": "", "owner": {"login": "T"},
                                    "html_url": "u", "name": "Darner"}
            if repo == "x/copiado":
                return "github/x--copiado", {"updated_at": "2026-12-04T00:00:00Z", "owner": {"login": "github"}, "name": "x",
                                             "description": "frozen 2026-12-03, gone from GitHub · y", "html_url": "u"}
            return None, None

        lst = [{"nome": n, "repo": f"x/{n}", "host": "github.com"} for n in ("bom", "ruim", "sumiu", "copiado")]
        lst.append({"nome": "darner", "repo": "T/Darner", "host": "git.gtahub.st"})
        with mock.patch("ldr.net.gh_existe", side_effect=lambda c: None if "copiado" in c else gh_existe(c)), \
                mock.patch("ldr.net.gh", return_value=[]), mock.patch("ldr.gtahub.achar", side_effect=achar), \
                mock.patch("ldr.gtahub.ultima_release", return_value=None):
            d = forks.status(lst)
        estados = {f["nome"]: f["estado"] for f in d["forks"]}
        self.assertEqual(estados, {"bom": "no ar", "ruim": "sem resposta", "sumiu": "fora do ar", "copiado": "no gtahub",
                                   "darner": "no gtahub"})
        cop = next(f for f in d["forks"] if f["nome"] == "copiado")
        self.assertEqual((cop["gtahub"], cop["saiu_em"]), ("github/x--copiado", "2026-12-03"))
        # a segunda vez nota quem saiu do GitHub
        with mock.patch("ldr.net.gh_existe", return_value=None), mock.patch("ldr.net.gh", return_value=[]), \
                mock.patch("ldr.gtahub.achar", return_value=(None, None)):
            d = forks.status(lst[:1])
        self.assertEqual(d["forks"][0]["mudou"], "saiu do GitHub")


class Jogar(ComPasta):
    def test_montar_nvidia_limpa_as_outras_chaves(self):
        argv, env, cwd, logs_ = jogar.montar("nvidia", "/v/donnie-0.2.1", "/jogo/game_scarlett_master.exe",
                                             {"DONNIE_X": "1"}, {"PATH": "p", "VICTORY_A": "1", "DONNIE_Y": "2"})
        self.assertEqual(argv[1:4], ["play", "/jogo/game_scarlett_master.exe", "--set"])
        self.assertEqual(argv[4], "DONNIE_X=1")
        self.assertEqual(env["LAUNCHERDORAFA_DONNIE"], "1")
        self.assertNotIn("VICTORY_A", env)
        self.assertNotIn("DONNIE_Y", env)  # o play limpa; as do teste vão por --set
        self.assertEqual(Path(logs_).name, "logs")

    def test_montar_amd_vai_pelo_ambiente(self):
        argv, env, _, logs_ = jogar.montar("amd", "/v/donnie-amd-0.2.0", "/jogo/x.exe", {"DONNIE_X": "1"}, {})
        self.assertIn("-NoGui", argv)
        self.assertEqual(env["DONNIE_X"], "1")
        self.assertEqual(Path(logs_), Path("/v/donnie-amd-0.2.0/logs"))

    def test_backup_dos_saves(self):
        saves = Path(os.environ["DONNIE_HOME"]) / "data" / "7952987A" / "saves"
        saves.mkdir(parents=True)
        (saves / "slot0.sav").write_text("progresso")
        destino = jogar.backup_saves("nvidia", "/nao/importa")
        self.assertTrue((Path(destino) / "nvidia" / "7952987A" / "saves" / "slot0.sav").is_file())

    def test_carga_do_teste(self):
        s = {"placa": "nvidia", "versao": "0.2.1", "exp": "e", "lado": "b", "resultado": "caiu", "queda": "x" * 999, "chaves": {"DONNIE_X": "1"}}
        c = jogar.carga({"tester_id": "ab" * 12}, s)
        self.assertEqual(c["port"], "donnie")
        self.assertEqual(len(c["crash"]), 300)
        self.assertEqual(c["result"], "caiu")


def _zip_com(nome_exe="donnie.exe"):
    b = io.BytesIO()
    with zipfile.ZipFile(b, "w") as z:
        z.writestr(nome_exe, b"MZ")
        z.writestr("pipelines/known-pipelines.bin", b"x")
    return b.getvalue()


class Instalar(ComPasta):
    def test_prefixos(self):
        self.assertEqual(instalar._tag_prefixo("donnie-v0.2.1"), ("nvidia", "estavel"))
        self.assertEqual(instalar._tag_prefixo("donnieteste-v0.2.2.1"), ("nvidia", "teste"))
        self.assertEqual(instalar._tag_prefixo("donnieamd-v0.2.0"), ("amd", "estavel"))
        self.assertEqual(instalar._tag_prefixo("donnieamdteste-v0.3.0"), ("amd", "teste"))
        self.assertIsNone(instalar._tag_prefixo("codigo-donnie"))

    def _rels(self, dados):
        sha = hashlib.sha256(dados).hexdigest()
        rels = [{"tag_name": t, "published_at": "2026-12-05T00:00:00Z", "assets": [
            {"name": f"donnie-{t.split('-v')[1]}-windows.zip", "browser_download_url": f"https://x/{t}.zip"},
            {"name": "SHA256SUMS.txt", "browser_download_url": f"https://x/{t}.sums"}]}
            for t in ("donnie-v0.2.0", "donnie-v0.2.1", "donnieteste-v0.2.2")]
        somas = {f"https://x/{t}.sums": f"{sha}  donnie-{t.split('-v')[1]}-windows.zip\n" for t in
                 ("donnie-v0.2.0", "donnie-v0.2.1", "donnieteste-v0.2.2")}

        def baixar(url, destino, soma=None, mostrar=True):
            Path(destino).write_bytes(dados)
            if soma and soma != sha:
                raise AssertionError("soma")
            return sha

        return rels, somas, baixar

    def test_instalar_usar_e_limpar(self):
        dados = _zip_com()
        rels, somas, baixar = self._rels(dados)
        cfg = {"donnie_repo": "R/D", "manter_versoes": 2}
        with mock.patch("ldr.net.releases", return_value=rels), mock.patch("ldr.net.texto_de", side_effect=somas.get), \
                mock.patch("ldr.net.baixar", side_effect=baixar):
            r = instalar.instalar(cfg, "nvidia", "estavel", mostrar=False)
            self.assertEqual(r["versao"], "0.2.1")
            self.assertTrue((Path(r["pasta"]) / "donnie.exe").is_file())
            t = instalar.instalar(cfg, "nvidia", "teste", mostrar=False)
            self.assertEqual(t["versao"], "0.2.2")
            self.assertEqual(instalar.atual("nvidia")[0], "0.2.2")
            instalar.usar("nvidia", "0.2.1")  # voltar é instantâneo
            self.assertEqual(instalar.atual("nvidia")[0], "0.2.1")
            instalar.instalar(cfg, "nvidia", versao="0.2.0", mostrar=False)
            vs = {x["versao"] for x in instalar.instaladas()}
            self.assertEqual(len(vs), 2)  # manter_versoes = 2
            self.assertIn("0.2.0", vs)

    def test_teste_vazio_cai_na_estavel(self):
        dados = _zip_com()
        rels, somas, baixar = self._rels(dados)
        rels = [r for r in rels if not r["tag_name"].startswith("donnieteste")]
        with mock.patch("ldr.net.releases", return_value=rels), mock.patch("ldr.net.texto_de", side_effect=somas.get), \
                mock.patch("ldr.net.baixar", side_effect=baixar):
            r = instalar.instalar({"donnie_repo": "R/D"}, "nvidia", "teste", mostrar=False)
        self.assertEqual((r["versao"], r["canal"]), ("0.2.1", "estavel"))

    def test_sem_somas_nao_instala(self):
        rels = [{"tag_name": "donnie-v0.2.1", "assets": [{"name": "donnie-0.2.1-windows.zip", "browser_download_url": "u"}]}]
        with mock.patch("ldr.net.releases", return_value=rels):
            with self.assertRaises(Exception) as ctx:
                instalar.instalar({"donnie_repo": "R/D"}, "nvidia", mostrar=False)
            self.assertIn("SHA256SUMS", str(ctx.exception))


class Mcp(ComPasta):
    def test_handshake_e_lista(self):
        entrada = io.StringIO("\n".join(json.dumps(m) for m in [
            {"jsonrpc": "2.0", "id": 1, "method": "initialize", "params": {"protocolVersion": "2025-06-18"}},
            {"jsonrpc": "2.0", "method": "notifications/initialized"},
            {"jsonrpc": "2.0", "id": 2, "method": "tools/list"},
            {"jsonrpc": "2.0", "id": 3, "method": "tools/call", "params": {"name": "nao-existe", "arguments": {}}},
            {"jsonrpc": "2.0", "id": 4, "method": "foo"},
        ]) + "\n")
        saida = io.StringIO()
        mcp.servir(entrada, saida)
        rs = [json.loads(l) for l in saida.getvalue().splitlines()]
        self.assertEqual([r["id"] for r in rs], [1, 2, 3, 4])
        self.assertEqual(rs[0]["result"]["serverInfo"]["name"], "ldr")
        nomes = {t["name"] for t in rs[1]["result"]["tools"]}
        self.assertIn("release_checar", nomes)
        self.assertNotIn("jogar", nomes)  # nada que mude coisas fora da máquina
        self.assertTrue(rs[2]["result"]["isError"])
        self.assertEqual(rs[3]["error"]["code"], -32601)


if __name__ == "__main__":
    unittest.main()
