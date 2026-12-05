import os
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

AQUI = Path(__file__).resolve().parent


class ComPasta(unittest.TestCase):
    """Cada teste com LDR_HOME e LDR_DADOS próprios (nunca a configuração de verdade)."""

    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp(prefix="ldr-teste-"))
        self._env = {k: os.environ.get(k) for k in ("LDR_HOME", "LDR_DADOS", "DONNIE_HOME", "LDR_PAINEL_CHAVE")}
        os.environ["LDR_HOME"] = str(self.tmp / "home")
        os.environ["LDR_DADOS"] = str(self.tmp / "dados")
        os.environ["DONNIE_HOME"] = str(self.tmp / "donnie-home")

    def tearDown(self):
        for k, v in self._env.items():
            if v is None:
                os.environ.pop(k, None)
            else:
                os.environ[k] = v
        shutil.rmtree(self.tmp, ignore_errors=True)


def git(repo, *args):
    r = subprocess.run(["git", "-C", str(repo), *args], capture_output=True, text=True)
    if r.returncode:
        raise RuntimeError(r.stderr)
    return r.stdout


def repo_donnie(pasta):
    """Um Donnie de mentira: as pastas que o LDR reconhece, um play.rs com a tabela SETTINGS e um menu.rs."""
    p = Path(pasta)
    (p / "crates/donnie-gpu/src/host").mkdir(parents=True)
    (p / "crates/donnie-loader/src").mkdir(parents=True)
    (p / "apps/donnie/src").mkdir(parents=True)
    (p / "apps/donnie/src/play.rs").write_text(
        'const SETTINGS: &[(&str, &str)] = &[\n    ("DONNIE_THIN", "1"),\n    // comentário\n    ("DONNIE_RELAY", "2"),\n];\n')
    (p / "crates/donnie-gpu/src/lib.rs").write_text(
        'fn a() -> bool { toggled!("DONNIE_OLD_ON") }\nfn b() -> bool { asked_for!("DONNIE_OLD_OFF") }\n'
        '// DONNIE_SO_COMENTARIO não é leitura\n')
    (p / "crates/donnie-gpu/src/host/menu.rs").write_text('const ITEMS: &[Item] = &[\n    Item { var: "DONNIE_MENU_DLSS", tab: 0 },\n];\n')
    (p / "crates/donnie-loader/src/crash.rs").write_text('fn report() { eprintln!("unhandled exception"); }\n')
    (p / "NOVIDADES.md").write_text("# Novidades\n\n## 0.1.0\n- primeira\n")
    git(p, "init", "-q")
    git(p, "config", "user.email", "t@t")
    git(p, "config", "user.name", "t")
    git(p, "add", "-A")
    git(p, "commit", "-qm", "base")
    git(p, "tag", "donnie-v0.1.0")
    return p
