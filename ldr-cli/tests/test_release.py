import unittest

from ldr import donnie_src, release
from tests.base import ComPasta, git, repo_donnie


class Release(ComPasta):
    def setUp(self):
        super().setUp()
        self.repo = repo_donnie(self.tmp / "donnie")

    def _commit(self, arquivo, texto, msg="mudança"):
        (self.repo / arquivo).write_text(texto)
        git(self.repo, "add", "-A")
        git(self.repo, "commit", "-qm", msg)

    def test_chaves_e_padroes(self):
        cs = donnie_src.chaves(self.repo)
        self.assertEqual(cs["DONNIE_OLD_ON"]["padrao"], "ligada")
        self.assertEqual(cs["DONNIE_OLD_OFF"]["padrao"], "desligada")
        self.assertEqual(cs["DONNIE_THIN"]["play"], "1")
        self.assertTrue(cs["DONNIE_MENU_DLSS"]["menu"])
        self.assertNotIn("DONNIE_SO_COMENTARIO", cs)

    def test_padrao_pelas_comparacoes(self):
        self._commit("crates/donnie-gpu/src/v.rs",
                     'fn a() { if std::env::var_os("DONNIE_SO_COM_ZERO").is_some_and(|v| v == "0") { return; } }\n'
                     'fn b() -> bool { std::env::var_os("DONNIE_SO_COM_UM").is_some_and(|v| v == "1") }\n'
                     'fn c() -> bool { saved("DONNIE_SALVA") != Some("1") }\n'
                     'fn d() -> u32 { std::env::var("DONNIE_NUMERO").ok().and_then(|v| v.parse().ok()).unwrap_or(4) }\n'
                     'fn e() -> String { std::env::var("DONNIE_TEXTO").unwrap_or_default() }\n')
        cs = donnie_src.chaves(self.repo)
        self.assertEqual(cs["DONNIE_SO_COM_ZERO"]["padrao"], "ligada")  # como a DONNIE_CLOSE_RECOVER da 0.2.1
        self.assertEqual(cs["DONNIE_SO_COM_UM"]["padrao"], "desligada")
        self.assertEqual(cs["DONNIE_SALVA"]["padrao"], "desligada")
        self.assertEqual(cs["DONNIE_NUMERO"]["padrao"], "valor")
        d = release.checar(self.repo, online=False)
        incerto = next(i for i in d["itens"] if i["id"] == "padrao_incerto")
        self.assertIn("DONNIE_TEXTO", incerto["chaves"])
        comp = next(i for i in d["itens"] if i["id"] == "comportamento")
        self.assertEqual([m["chave"] for m in comp["mudancas"]], ["DONNIE_SO_COM_ZERO"])

    def test_uma_chave_desligada_passa(self):
        self._commit("crates/donnie-gpu/src/novo.rs", 'fn c() -> bool { asked_for!("DONNIE_NOVA") }\n')
        self._commit("NOVIDADES.md", "# Novidades\n\n## 0.1.1\n- DONNIE_NOVA em teste\n\n## 0.1.0\n")
        d = release.checar(self.repo, versao="0.1.1", online=False)
        self.assertEqual(d["resultado"], "passou", d["itens"])

    def test_duas_ligadas_falham_como_a_016(self):
        self._commit("crates/donnie-gpu/src/novo.rs",
                     'fn c() -> bool { toggled!("DONNIE_A") }\nfn d() -> bool { toggled!("DONNIE_B") }\n')
        d = release.checar(self.repo, online=False)
        self.assertEqual(d["resultado"], "falhou")
        item = next(i for i in d["itens"] if i["id"] == "comportamento")
        self.assertEqual(item["nivel"], "erro")
        self.assertEqual(len(item["mudancas"]), 2)

    def test_permitir_com_motivo(self):
        self._commit("crates/donnie-gpu/src/novo.rs",
                     'fn c() -> bool { toggled!("DONNIE_A") }\nfn d() -> bool { toggled!("DONNIE_B") }\n')
        d = release.checar(self.repo, online=False, permitir=2, motivo="hotfix combinado")
        self.assertEqual(next(i for i in d["itens"] if i["id"] == "comportamento")["nivel"], "aviso")

    def test_desligar_varias_e_uma_reversao(self):
        self._commit("crates/donnie-gpu/src/lib.rs",
                     'fn a() -> bool { asked_for!("DONNIE_OLD_ON") }\nfn b() -> bool { asked_for!("DONNIE_OLD_OFF") }\n')
        self._commit("apps/donnie/src/play.rs", 'const SETTINGS: &[(&str, &str)] = &[\n    ("DONNIE_RELAY", "2"),\n];\n')
        d = release.checar(self.repo, online=False)
        comp = next(i for i in d["itens"] if i["id"] == "comportamento")
        self.assertEqual(comp["nivel"], "ok", comp)
        self.assertEqual(comp["mudancas"][0]["tipo"], "reversão (chaves desligadas)")

    def test_medicao_junto_falha(self):
        self._commit("crates/donnie-gpu/src/novo.rs", 'fn c() -> bool { toggled!("DONNIE_A") }\n')
        self._commit("crates/donnie-loader/src/crash.rs", 'fn report() { eprintln!("unhandled exception at {x}"); }\n')
        d = release.checar(self.repo, online=False)
        self.assertEqual(next(i for i in d["itens"] if i["id"] == "medicao")["nivel"], "erro")

    def test_medicao_sozinha_avisa(self):
        self._commit("crates/donnie-loader/src/crash.rs", 'fn report() { eprintln!("unhandled exception at {x}"); }\n')
        d = release.checar(self.repo, online=False)
        self.assertEqual(next(i for i in d["itens"] if i["id"] == "medicao")["nivel"], "aviso")
        self.assertEqual(d["resultado"], "passou")

    def test_versao_sem_novidades_falha(self):
        d = release.checar(self.repo, versao="9.9.9", online=False)
        self.assertEqual(next(i for i in d["itens"] if i["id"] == "novidades")["nivel"], "erro")

    def test_modo_do_f1_conta(self):
        self._commit("crates/donnie-gpu/src/host/menu.rs",
                     'const ITEMS: &[Item] = &[\n    Item { var: "DONNIE_MENU_DLSS", tab: 0 },\n];\nfn p() { ("quality", mode(["series-x", "1440", "dlaa", f, "0"])); }\n')
        self._commit("crates/donnie-gpu/src/novo.rs", 'fn c() -> bool { toggled!("DONNIE_A") }\n')
        d = release.checar(self.repo, online=False)
        tipos = [m["tipo"] for m in d["comportamento"]]
        self.assertIn("modos ou recomendação do F1", tipos)
        self.assertEqual(d["resultado"], "falhou")


if __name__ == "__main__":
    unittest.main()
