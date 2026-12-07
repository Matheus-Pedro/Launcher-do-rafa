"""Exercise the backup workflow's actual Bash routing without network or uploads."""
from pathlib import Path
import os
import hashlib
import re
import shutil
import subprocess
import tempfile
import unittest
import zipfile


WORKFLOW = Path(__file__).parents[1] / 'workflows' / 'backup-larp.yml'
BASH = (r'C:\Program Files\Git\bin\bash.exe' if os.name == 'nt'
        else shutil.which('bash'))


class LarpBackupTests(unittest.TestCase):
    def route(self, tag, name):
        workflow = WORKFLOW.read_text(encoding='utf-8')
        match = re.search(r'^          route_asset\(\) \{\n(.*?)^          \}', workflow, re.M | re.S)
        if match:
            body = match[1]
        else:
            # Run the previous inline routing too, so the new filename regression
            # fails for the actual skipped asset rather than a missing helper.
            old = re.search(r'            case "\$name" in\n(.*?)            esac', workflow, re.S)
            self.assertIsNotNone(old)
            body = 'mirror_name=$name\ncase "$name" in\n' + old[1].replace('continue;;', 'return 1;;') + 'esac'
        function = 'route_asset() {\n' + body + '\n}'
        script = function + '\ntag=$1; name=$2; route_asset || exit 3\nprintf "%s|%s|%s" "$mine" "$kind" "$mirror_name"'
        return subprocess.run([BASH, '-c', script, '_', tag, name], capture_output=True, text=True)

    def test_old_and_new_nvidia_names_keep_legacy_client_compatible(self):
        for name in ('larp-v1.2.0-windows-FULL.zip', 'larp-v1.2.0-windows-nvidia-FULL.zip'):
            with self.subTest(name=name):
                result = self.route('v1.2.0', name)
                self.assertEqual(result.returncode, 0, result.stderr)
                self.assertEqual(result.stdout, 'larp-v1.2.0|NVIDIA|larp-v1.2.0-windows-nvidia-FULL.zip')

    def test_amd_tags_and_packages_remain_separate(self):
        for tag, expected in [('v1.2.0', 'v1.2.0'), ('v1.1.12-amd', 'v1.1.12'),
                              ('v1.1.12-amd.2', 'v1.1.12-amd.2')]:
            name = 'larp-v1.2.0-windows-amd-FULL.zip'
            result = self.route(tag, name)
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertEqual(result.stdout, f'larpamd-{expected}|AMD|{name}')

    def test_update_linux_and_source_archives_are_not_installable_packages(self):
        for name in ('larp-v1.2.0-windows-UPDATE.zip', 'larp-v1.2.0-windows-amd-UPDATE.zip',
                     'larp-v1.2.0-linux-FULL.zip', 'larp-v1.1.12-linux-proton-FULL.zip',
                     'larp-v1.2.0-source.zip', 'larp.exe'):
            self.assertEqual(self.route('v1.2.0', name).returncode, 3)

    def test_backup_renames_only_asset_and_hashes_the_published_filename(self):
        workflow = WORKFLOW.read_text(encoding='utf-8')
        match = re.search(r'^          backup_one\(\) \{\n(.*?)^          \}', workflow, re.M | re.S)
        self.assertIsNotNone(match)
        function = 'backup_one() {\n' + match[1] + '\n}'
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            package = root / 'package.zip'
            with zipfile.ZipFile(package, 'w') as archive:
                archive.writestr('Larp/bin/larp.exe', 'test fixture, not an executable')
            original = package.read_bytes()
            result_dir = root / 'published'
            result_dir.mkdir()
            env = dict(os.environ, FIXTURE_PACKAGE=package.as_posix(),
                       FIXTURE_RESULT=result_dir.as_posix(), GITHUB_REPOSITORY='test/mirror',
                       UPSTREAM='test/upstream')
            # Replace network/publication boundaries; exercise the real download
            # validation, rename, checksums, notes and release arguments.
            stubs = '''
make_bundle() { printf fixture > "$root/larp-repositorio.bundle"; }
gh() {
  case "$1 $2" in
    'release view') return 1;;
    'release download') cp "$FIXTURE_PACKAGE" "$work/$name";;
    'api '*zipball*) cat "$FIXTURE_PACKAGE";;
    'api '*) printf 'upstream notes';;
    'release create') cp -R "$work/." "$FIXTURE_RESULT/";;
    *) return 90;;
  esac
}
'''
            script = 'set -euo pipefail\n' + function + stubs + '''
root=$(mktemp -d)
trap 'rm -rf "$root"' EXIT
SOURCE=github
backup_one v1.2.0 false larp-v1.2.0-windows-FULL.zip unused larp-v1.2.0 NVIDIA "$1" larp-v1.2.0-windows-nvidia-FULL.zip
'''
            result = subprocess.run([BASH, '-c', script, '_', str(len(original))],
                                    capture_output=True, text=True, env=env)
            self.assertEqual(result.returncode, 0, result.stderr)
            name = 'larp-v1.2.0-windows-nvidia-FULL.zip'
            self.assertEqual((result_dir / name).read_bytes(), original)
            self.assertFalse((result_dir / 'larp-v1.2.0-windows-FULL.zip').exists())
            checksums = (result_dir / 'SHA256SUMS.txt').read_text()
            entries = {line[66:]: line[:64] for line in checksums.splitlines()}
            self.assertEqual(entries[name], hashlib.sha256(original).hexdigest())
            notes = (result_dir / 'notes.md').read_text()
            self.assertIn('larp-v1.2.0-windows-FULL.zip', notes)
            self.assertIn(name, notes)


if __name__ == '__main__':
    unittest.main()
