"""Exercise the actual Bethesda CLI binary with synthetic, portable workflow fixtures."""
from __future__ import annotations

import argparse
import hashlib
import json
import struct
import subprocess
import wave
import zipfile
from pathlib import Path


def main() -> None:
    """Create a fresh fixture directory and verify command results and exported bytes."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("binary", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--no-gui", action="store_true", help="Explicitly select CLI routing from a Windows GUI bundle")
    args = parser.parse_args()
    binary = args.binary.resolve(strict=True)
    command = [str(binary), *(["--no-gui"] if args.no_gui else [])]
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=False)
    source = root / "source"
    source.mkdir()
    checks: list[dict] = []

    def run(name: str, *arguments: object, code: int = 0, machine: bool = False):
        """Capture a bounded subprocess run and require its documented exit status."""
        result = subprocess.run([*command, *map(str, arguments)], capture_output=True,
                                text=True, encoding="utf-8", timeout=120, check=False)
        (root / f"{name}.stdout").write_text(result.stdout, encoding="utf-8")
        (root / f"{name}.stderr").write_text(result.stderr, encoding="utf-8")
        assert result.returncode == code, (name, result.returncode, result.stdout, result.stderr)
        if code != 0:
            assert "Unhandled exception" not in result.stderr and "   at " not in result.stderr, name
        value = json.loads(result.stdout) if machine else result.stdout
        checks.append({"name": name, "exitCode": result.returncode})
        return value

    run("help", "--help")
    for relative, data in {"first/item.bin": b"first", "second/item.bin": b"second",
                           "first/excluded.bin": b"excluded"}.items():
        target = source / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
    entries = run("folder-list", "assets", "list", source, "--json", machine=True)
    assert {entry["path"] for entry in entries} == {
        "first/item.bin", "second/item.bin", "first/excluded.bin"}
    archive = root / "assets.zip"
    with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_DEFLATED) as output:
        for file in sorted(source.rglob("*.bin")):
            output.write(file, file.relative_to(source).as_posix())
    archived = run("archive-list", "assets", "list", archive, "--json", machine=True)
    assert {(entry["path"], entry["size"]) for entry in archived} == {
        (entry["path"], entry["size"]) for entry in entries}
    exported = root / "exported"
    result = run("selection-export", "assets", "export", archive, "--directory", ".",
                 "--path", "first/item.bin", "--exclude", "first/excluded.bin", "-o", exported)
    assert len(result.splitlines()) == 2, result
    assert (exported / "first/item.bin").read_bytes() == b"first"
    assert (exported / "second/item.bin").read_bytes() == b"second"
    assert not (exported / "first/excluded.bin").exists()
    run("overwrite-refused", "assets", "export", source, "--path", "first/item.bin",
        "-o", exported, code=1)
    assert (exported / "first/item.bin").read_bytes() == b"first"
    partial = root / "partial"
    run("partial-export", "assets", "export", source, "--path", "absent.bin", "first/item.bin",
        "-o", partial, code=1)
    assert (partial / "first/item.bin").read_bytes() == b"first"
    run("traversal-refused", "assets", "export", source, "--path", "../escaped.bin",
        "-o", root / "unsafe", code=1)
    assert not (root / "escaped.bin").exists()

    # A byte-level fixture whose 17-byte zero run ends partway through a float.
    lip = bytes([1, 0, 0, 0, 156, 0, 0, 0, 1, 0, 0, 0, 1, 0, 3, 0,
                 255, 255, 255, 255, 0, 17, 0, 176, 217, 59, 0, 112, 0])
    lip_path = root / "sample.lip"
    lip_path.write_bytes(lip)
    timeline = run("lip-samples", "lip", "inspect", lip_path, "--samples", machine=True)
    assert timeline["frameCount"] == 1 and timeline["startingFrame"] == -1
    assert timeline["framesPerSecond"] == 30 and len(timeline["tracks"]) == 33
    assert struct.pack("<f", timeline["samples"][0]["values"][4]) == bytes.fromhex("00b0d93b")
    for name, data in {"lip-truncated": lip[:-1], "lip-revision": b"\x02" + lip[1:],
                       "lip-trailing": lip + b"\x01"}.items():
        path = root / f"{name}.lip"
        path.write_bytes(data)
        assert not run(name, "lip", "inspect", path, "--json", code=1).strip()

    voice_relative = "sound/voice/example.esm/voicea/quest_topic_00123456_1.wav"
    voice = source / voice_relative
    voice.parent.mkdir(parents=True)
    with wave.open(str(voice), "wb") as output:
        output.setnchannels(1)
        output.setsampwidth(2)
        output.setframerate(8000)
        output.writeframes(b"\0\0" * 8000)
    voice.with_suffix(".lip").write_bytes(lip)
    identity = ("dialogue", "audio", source, "--plugin", "example.esm", "--info", "00123456",
                "--response", "1", "--json")
    resolved = run("voice-resolved", *identity, "-o", root / "voice-export", machine=True)
    assert resolved["state"] == "resolved" and len(resolved["candidates"]) == 1
    assert len(resolved["candidates"][0]["lipCompanions"]) == 1
    assert (root / "voice-export" / voice_relative).read_bytes() == voice.read_bytes()
    missing = run("voice-missing", *identity, "--voice", "absent", code=3, machine=True)
    assert missing["state"] == "missing" and not missing["candidates"]
    second_voice = source / voice_relative.replace("/voicea/", "/voiceb/")
    second_voice.parent.mkdir(parents=True)
    second_voice.write_bytes(voice.read_bytes())
    ambiguous = run("voice-ambiguous", *identity, code=4, machine=True)
    assert ambiguous["state"] == "ambiguous" and len(ambiguous["candidates"]) == 2
    selected = run("voice-selected", *identity, "--voice", "voicea", machine=True)
    assert selected["state"] == "resolved" and len(selected["candidates"]) == 1

    diagram = ('<Diagram Version="12"><Nodes><Node Id="a"><Bounds>-10,20,240,180</Bounds>'
               '<Text>Authored label</Text><ToolTip>00ABCDEF</ToolTip></Node></Nodes>'
               '<Links><Link Id="edge"><Origin Id="a"/><Destination Id="missing"/>'
               '<Text>Route label</Text><Points><Point>-10,20</Point><Point>300,400</Point>'
               '</Points></Link></Links><Unknown>retained</Unknown></Diagram>')
    sidecars = root / "sidecars.zip"
    with zipfile.ZipFile(sidecars, "w") as output:
        output.writestr("Data/DialogueViews/00000001.xml", diagram)
        output.writestr("Data/Scripts/ignored.xml", "<unrelated/>")
    viewed = run("dialogue-views", "dialogue", "views", sidecars, "--json", machine=True)
    assert len(viewed["diagrams"]) == 1
    view = viewed["diagrams"][0]
    assert len(view["nodes"]) == 1 and len(view["links"]) == 1
    assert view["nodes"][0]["id"] == "a" and "retained" in view["xml"]
    assert view["nodes"][0]["bounds"] == {"x": -10, "y": 20, "width": 240, "height": 180}
    assert view["links"][0]["destinationId"] == "missing"
    invalid_xml = root / "invalid.xml"
    invalid_xml.write_text("<root/>", encoding="utf-8")
    assert not run("invalid-diagram", "dialogue", "views", invalid_xml, "--json", code=1).strip()
    with binary.open("rb") as stream:
        binary_hash = hashlib.file_digest(stream, "sha256").hexdigest()
    summary = {"binary": str(binary), "sha256": binary_hash,
               "checks": checks, "privateCorpusUsed": False}
    (root / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
