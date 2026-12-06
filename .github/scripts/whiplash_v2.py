"""Inspect/extract Whiplash v2 sources as data; never execute the supplied launchers."""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import zipfile

SOURCE_PREFIXES = {'amd': 'Whiplash-AMD', 'nvidia': 'Whiplash-NVIDIA-best/src'}
ORIGINAL_SHA256 = '57376ad6cee13e8119cc3b02121cb4934ec024d95686e184251ce80d64f5bd81'


def asset_name(port):
    if port not in SOURCE_PREFIXES:
        raise ValueError('unknown port')
    return f'whiplash-v2-{port}-win64.zip'


def amd_defaults(script):
    block = re.search(r'\$envMap\s*=\s*\[ordered\]@\{(.*?)^\}', script, re.S | re.M)
    if not block:
        raise ValueError('AMD default profile not found')
    return dict(re.findall(r"^\s*(WHIPLASH_[A-Z0-9_]+)\s*=\s*'([^']*)'", block[1], re.M))


def runtime_manifest(port, defaults):
    return {'generation': 2, 'port': port, 'version': '2.0.0',
            'executable': 'whiplash.exe' if port == 'amd' else 'whiplash-nvidia.exe',
            'defaults': defaults}


def extract_sources(archive, destination):
    destination = Path(destination)
    with zipfile.ZipFile(archive) as z:
        entries = []
        for info in z.infolist():
            name = info.filename.replace('\\', '/')
            path = PurePosixPath(name)
            if path.is_absolute() or '..' in path.parts or ':' in name or (info.external_attr >> 16) & 0o170000 == 0o120000:
                raise ValueError('unsafe archive path: ' + name)
            entries.append((info, path))
        roots = {}
        for port, prefix in SOURCE_PREFIXES.items():
            suffix = '/' + prefix + '/Cargo.toml'
            candidates = [str(p)[:-len('Cargo.toml')] for _, p in entries
                          if ('/' + str(p)).endswith(suffix)]
            if len(candidates) != 1:
                raise ValueError(f'expected one source root for {port}, got {len(candidates)}')
            roots[port] = candidates[0]
        # Validate all paths before writing any file. Keep complete source trees, not their build outputs.
        for port, root in roots.items():
            seen = set()
            for info, path in entries:
                name = str(path)
                if not name.startswith(root) or info.is_dir():
                    continue
                rel = PurePosixPath(name[len(root):])
                if any(part in ('target', '.git', '__pycache__') for part in rel.parts):
                    continue
                if rel.suffix.lower() in ('.exe', '.dll', '.pdb'):
                    continue
                key = str(rel).casefold()
                if key in seen:
                    raise ValueError('duplicate source file: ' + name)
                seen.add(key)
                target = destination / port / str(rel)
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(z.read(info))
            for required in ('Cargo.toml', 'Cargo.lock', 'LICENSE'):
                if not (destination / port / required).is_file():
                    raise ValueError(f'missing {required} for {port}')
        script = (destination / 'amd/scripts/play-amd.ps1').read_text(encoding='utf-8-sig')
        for port in SOURCE_PREFIXES:
            manifest = runtime_manifest(port, amd_defaults(script) if port == 'amd' else {})
            (destination / port / 'whiplash-runtime.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
        # Only runtime dependencies are copied, never upstream .exe/.ps1 launchers or caches/saves.
        nvroot = roots['nvidia'].removesuffix('src/')
        runtime_prefix = nvroot + 'bin/'
        for info, path in entries:
            name = str(path)
            if not name.startswith(runtime_prefix) or info.is_dir():
                continue
            rel = PurePosixPath(name[len(runtime_prefix):])
            if rel.parts[0] not in ('D3D12', 'fsr', 'shader-replace') and str(rel) not in ('SDL3.dll', 'msvcp140.dll', 'vcruntime140.dll', 'vcruntime140_1.dll'):
                continue
            target = destination / 'runtime' / str(rel)
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(z.read(info))
        for notice in ('THIRD-PARTY-NOTICES.txt', 'README.txt', 'VERSION.txt'):
            name = nvroot + notice
            if name in z.namelist():
                (destination / 'runtime').mkdir(parents=True, exist_ok=True)
                (destination / 'runtime' / notice).write_bytes(z.read(name))


def source_archive(source, output):
    with zipfile.ZipFile(output, 'w', zipfile.ZIP_DEFLATED) as z:
        for file in sorted(Path(source).rglob('*')):
            if file.is_file():
                z.write(file, file.relative_to(source).as_posix())


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('archive', type=Path)
    parser.add_argument('destination', type=Path)
    parser.add_argument('--sha256', default=ORIGINAL_SHA256)
    parser.add_argument('--source-zip', type=Path)
    args = parser.parse_args()
    with args.archive.open('rb') as stream:
        actual = hashlib.file_digest(stream, 'sha256').hexdigest()
    if actual.lower() != args.sha256.lower():
        raise ValueError('source ZIP SHA-256 mismatch')
    extract_sources(args.archive, args.destination)
    if args.source_zip:
        source_archive(args.destination, args.source_zip)
    print('Verified sources: AMD + NVIDIA best; original SHA-256 ' + actual)


if __name__ == '__main__':
    main()
