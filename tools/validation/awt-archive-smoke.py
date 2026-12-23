"""Check actual archive-browse executable JSON and original exports using independent fixtures."""
from __future__ import annotations

import argparse
import hashlib
import json
import struct
import subprocess
import wave
import zlib
from pathlib import Path


def fixture(root: Path) -> Path:
    """Write four IS5 records, including duplicate PNG paths, a WAVE and an unsupported preview."""
    root.mkdir(parents=True, exist_ok=False)

    def png(red: int) -> bytes:
        """Encode a one-pixel RGBA PNG without depending on application image code."""
        def chunk(kind: bytes, data: bytes) -> bytes:
            return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data))
        return b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', 1, 1, 8, 6, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(bytes([0, red, 32, 64, 255]))) + chunk(b'IEND', b'')

    # A short PCM tone makes actual GUI playback progression observable.
    import io
    import math
    buffer = io.BytesIO()
    with wave.open(buffer, 'wb') as stream:
        stream.setparams((1, 2, 22050, 44100, 'NONE', 'not compressed'))
        stream.writeframes(b''.join(struct.pack('<h', int(1000 * math.sin(index * 2 * math.pi * 440 / 22050))) for index in range(44100)))
    records = [('same.png', png(255)), ('same.png', png(128)), ('voice.wav', buffer.getvalue()), ('native.mesh', b'unimplemented native companion preview')]
    table = 0x80
    names = [name.encode('latin1') + b'\0' for name, _ in records]
    header = bytearray(table + len(records) * (4 + 0x2A) + sum(map(len, names)))
    struct.pack_into('<II', header, 0, 0x28635349, 0x01005201)
    struct.pack_into('<I', header, 0x0C, 0x20)
    struct.pack_into('<I', header, 0x20 + 0x0C, table - 0x20)
    struct.pack_into('<I', header, 0x20 + 0x28, len(records))
    next_name = table + len(records) * (4 + 0x2A)
    payload = bytearray()
    for index, ((_, data), name) in enumerate(zip(records, names)):
        position = table + len(records) * 4 + index * 0x2A
        struct.pack_into('<I', header, table + index * 4, position - table)
        struct.pack_into('<I', header, position, next_name - table)
        header[next_name:next_name + len(name)] = name
        next_name += len(name)
        struct.pack_into('<II', header, position + 0x0A, len(data), len(data))
        struct.pack_into('<I', header, position + 0x26, len(payload))
        payload.extend(data)
    (root / 'data1.hdr').write_bytes(header)
    (root / 'data1.cab').write_bytes(payload)
    (root / 'expected.json').write_text(json.dumps([{'id': f'records/{index:08d}', 'name': name, 'sha256': hashlib.sha256(data).hexdigest()} for index, (name, data) in enumerate(records)], indent=2))
    return root / 'data1.hdr'


def main() -> None:
    """Exercise the published command boundary, then compare independent byte identities."""
    parser = argparse.ArgumentParser()
    parser.add_argument('binary', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--corpus', type=Path)
    parser.add_argument('--fixture-only', action='store_true')
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=False)
    header = fixture(args.output / 'fixture')
    if args.fixture_only:
        print(header)
        return
    checks = []

    def run(name: str, arguments: list[str], exit_code: int = 0) -> dict | None:
        """Require an exact process exit and parse structured stdout when present."""
        process = subprocess.run([str(args.binary.resolve()), 'archive-browse', *arguments], capture_output=True, text=True, timeout=120)
        (args.output / f'{name}.stdout').write_text(process.stdout)
        (args.output / f'{name}.stderr').write_text(process.stderr)
        assert process.returncode == exit_code, (name, process.returncode, process.stderr)
        checks.append({'name': name, 'exit': process.returncode})
        return json.loads(process.stdout) if process.stdout.strip() else None

    catalog = run('catalog', [str(header)])
    assert catalog['totalEntries'] == 4 and len(catalog['entries']) == 4
    assert catalog['headerSha256'] == hashlib.sha256(header.read_bytes()).hexdigest()
    assert catalog['entries'][0]['originalPath'] == catalog['entries'][1]['originalPath'] == 'same.png'
    assert catalog['entries'][0]['id'] != catalog['entries'][1]['id']
    assert len({row['exportPath'].casefold() for row in catalog['entries']}) == 4
    out = args.output / 'export'
    entries = [row['id'] for row in catalog['entries']]
    assert run('implicit-selection', [str(header), '-o', str(out)], 2) is None
    assert not out.exists()
    assert run('invalid-selection', [str(header), '--entry', 'wrong', '-o', str(out)], 2) is None
    assert not out.exists()
    report = run('selected-export', [str(header), '--entry', *entries, '-o', str(out)])
    expected = json.loads((header.parent / 'expected.json').read_text())
    occupied = args.output / 'occupied'
    occupied.mkdir()
    sentinels = {}
    for actual, original in zip(report['exports'], expected, strict=True):
        assert not actual['error'] and actual['id'] == original['id'] and actual['sha256'] == original['sha256']
        path = Path(actual['path']).resolve()
        target = occupied / path.relative_to(out.resolve())
        assert target not in sentinels
        assert hashlib.sha256(path.read_bytes()).hexdigest() == original['sha256']
        # Distinct contents make an accidental rewrite with the same archive bytes detectable.
        target.parent.mkdir(parents=True, exist_ok=True)
        sentinels[target] = b'keep-' + original['id'].encode('ascii')
        target.write_bytes(sentinels[target])
    assert sum(p.is_file() for p in out.rglob('*')) == len(expected)
    refusal = run('overwrite-refused', [str(header), '--entry', *entries, '-o', str(occupied)], 1)
    assert [row['id'] for row in refusal['exports']] == entries
    assert all(row['error'] for row in refusal['exports'])
    assert {p: p.read_bytes() for p in occupied.rglob('*') if p.is_file()} == sentinels
    corpora = []
    if args.corpus:
        for directory in sorted(args.corpus.iterdir()):
            if not directory.is_dir():
                continue
            headers = [path for path in directory.iterdir() if path.name.casefold() == 'data1.hdr']
            if not headers:
                continue
            catalog = run(f'corpus-{len(corpora)}', [str(headers[0])])
            assert catalog['headerSha256'] == hashlib.sha256(headers[0].read_bytes()).hexdigest()
            assert catalog['totalEntries'] == len(catalog['entries']) > 0
            assert len({row['id'] for row in catalog['entries']}) == catalog['totalEntries']
            corpora.append({'build': directory.name, 'version': catalog['majorVersion'], 'records': catalog['totalEntries'],
                            'decodedBytes': sum(row['bytes'] for row in catalog['entries']), 'headerSha256': catalog['headerSha256']})
        assert {item['version'] for item in corpora} == {5, 7}
    print(json.dumps({'checks': checks, 'syntheticOriginals': 4, 'corpora': corpora,
                      'binarySha256': hashlib.sha256(args.binary.read_bytes()).hexdigest()}, indent=2))


if __name__ == '__main__':
    main()
