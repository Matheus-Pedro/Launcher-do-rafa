import importlib.util
import json
from pathlib import Path
import tempfile
import unittest
import zipfile

spec = importlib.util.spec_from_file_location('whiplash_v2', Path(__file__).with_name('whiplash_v2.py'))
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)


class SourceTests(unittest.TestCase):
    def archive(self, root, extra=None):
        path = root / 'input.zip'
        with zipfile.ZipFile(path, 'w') as z:
            for prefix in module.SOURCE_PREFIXES.values():
                z.writestr('Bundle/' + prefix + '/Cargo.toml', '[workspace]')
                z.writestr('Bundle/' + prefix + '/Cargo.lock', 'version = 4')
                z.writestr('Bundle/' + prefix + '/LICENSE', 'GPL-3.0')
                z.writestr('Bundle/' + prefix + '/target/release/not-source.exe', b'MZ')
            z.writestr('Bundle/Whiplash-AMD/scripts/play-amd.ps1', "$envMap = [ordered]@{\n WHIPLASH_SLOT_COUNTS = '1'\n WHIPLASH_FULLSCREEN = $(if ($Fullscreen) { '1' } else { '0' })\n}\n")
            z.writestr('Bundle/Whiplash-NVIDIA-PCMM/whiplash-nvidia.exe', b'MZ')
            if extra:
                z.writestr(*extra)
        return path

    def test_selects_only_complete_sources_and_keeps_required_files(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            module.extract_sources(self.archive(root), root / 'src')
            for port in ('amd', 'nvidia'):
                self.assertTrue((root / 'src' / port / 'Cargo.lock').is_file())
                self.assertFalse((root / 'src' / port / 'target').exists())
            self.assertFalse((root / 'src' / 'Whiplash-NVIDIA-PCMM').exists())

    def test_rejects_traversal_and_duplicate_source_roots(self):
        for bad in [('Bundle/Whiplash-AMD/../../escape.txt', 'bad'),
                    ('Other/Whiplash-AMD/Cargo.toml', 'duplicate')]:
            with self.subTest(bad=bad), tempfile.TemporaryDirectory() as tmp:
                root = Path(tmp)
                with self.assertRaises(ValueError):
                    module.extract_sources(self.archive(root, bad), root / 'src')
                self.assertFalse((root / 'escape.txt').exists())

    def test_extracts_literal_defaults_without_evaluating_script(self):
        defaults = module.amd_defaults("$envMap = [ordered]@{\n WHIPLASH_SLOT_COUNTS = '1'\n WHIPLASH_DLSS = $null\n WHIPLASH_FULLSCREEN = $(if ($Fullscreen) { '1' } else { '0' })\n}\n")
        self.assertEqual(defaults, {'WHIPLASH_SLOT_COUNTS': '1'})

    def test_manifest_records_generation_and_new_runtime_names(self):
        for port, exe in [('amd', 'whiplash.exe'), ('nvidia', 'whiplash-nvidia.exe')]:
            data = module.runtime_manifest(port, {'WHIPLASH_SLOT_COUNTS': '1'} if port == 'amd' else {})
            self.assertEqual(data['generation'], 2)
            self.assertEqual(data['port'], port)
            self.assertEqual(data['executable'], exe)
            self.assertIn('v2', module.asset_name(port))
            self.assertFalse(module.asset_name(port).startswith('whiplash-' + port + '-win64'))


if __name__ == '__main__':
    unittest.main()
