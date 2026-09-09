"""Run pinned PMD C# duplicate detection against an immutable source-only snapshot."""
from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import urllib.request
import zipfile


def install(cache: Path, pin: dict) -> Path:
    """Download the exact release, verify its published digest, and extract only contained paths."""
    cache.mkdir(parents=True, exist_ok=True)
    archive = cache / ("pmd-" + pin["version"] + ".zip")
    if not archive.exists():
        temporary = archive.with_suffix(".download")
        urllib.request.urlretrieve(pin["url"], temporary)
        if hashlib.sha256(temporary.read_bytes()).hexdigest() != pin["sha256"]:
            raise ValueError("PMD archive digest does not match its pinned release")
        temporary.replace(archive)
    if hashlib.sha256(archive.read_bytes()).hexdigest() != pin["sha256"]:
        raise ValueError("Cached PMD archive digest differs from the pin")
    destination = cache / ("pmd-bin-" + pin["version"])
    marker = destination / ".verified"
    if not marker.exists():
        destination.mkdir(exist_ok=True)
        with zipfile.ZipFile(archive) as content:
            for entry in content.infolist():
                target = (cache / entry.filename).resolve()
                if not target.is_relative_to(destination.resolve()):
                    raise ValueError("PMD archive entry leaves its versioned directory")
            content.extractall(cache)
        marker.write_text(pin["sha256"], encoding="ascii")
    return destination


def snapshot(roots: list[Path], output: Path) -> list[dict]:
    """Capture Git-cataloged C# source with hashes while excluding corpora, generated files, and known imports."""
    manifest = []
    omitted = {"sample", "corpus", "testoutput", "artifacts", ".worktrees", "obj", "bin", "vendor", "generated", "ddxconv"}
    for index, root in enumerate(roots):
        raw = subprocess.check_output(["git", "--no-optional-locks", "-C", str(root), "ls-files",
                                       "--cached", "--others", "--exclude-standard", "-z"])
        for relative in sorted({value.decode("utf-8") for value in raw.split(b"\0") if value}):
            path = Path(relative)
            if path.suffix.lower() != ".cs" or any(part.lower() in omitted for part in path.parts):
                continue
            source = root / path
            if not source.is_file() or source.is_symlink():
                continue
            payload = source.read_bytes()
            target = output / f"{index}-{root.name}" / path
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(payload)
            digest = hashlib.sha256(payload).hexdigest()
            if hashlib.sha256(source.read_bytes()).hexdigest() != digest:
                raise RuntimeError(f"Source changed while snapshotting: {source}")
            manifest.append({"root": str(root), "path": relative, "sha256": digest, "bytes": len(payload)})
    return manifest


def main() -> None:
    """Produce XML duplicates and a reproducible source/tool manifest; exit four means duplicates were found."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, action="append", required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--minimum-tokens", type=int, default=100)
    args = parser.parse_args()
    if args.minimum_tokens < 1:
        raise ValueError("Minimum token count must be positive")
    repository = Path(__file__).resolve().parents[2]
    pin = json.loads((Path(__file__).parent / "tool-versions.json").read_text())["pmd"]
    distribution = install(repository / "TestOutput/tool-cache", pin)
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    source = output / "source"
    source.mkdir()
    inputs = snapshot([root.resolve() for root in args.root], source)
    java = shutil.which("java")
    if java is None:
        raise RuntimeError("Java is required by the pinned PMD release")
    command = [java, "-Xmx2048m", "-cp", str(distribution / "lib" / "*"), "net.sourceforge.pmd.cli.PmdCli",
               "cpd", "--language", "cs", "--minimum-tokens", str(args.minimum_tokens), "--dir", str(source),
               "--format", "xml", "--encoding", "UTF-8"]
    with (output / "cpd.xml").open("w", encoding="utf-8") as stdout, (output / "cpd.log").open("w", encoding="utf-8") as stderr:
        result = subprocess.run(command, stdout=stdout, stderr=stderr, check=False)
    manifest = {"schemaVersion": 1, "tool": pin, "minimumTokens": args.minimum_tokens, "exitCode": result.returncode,
                "exclusions": "Corpus/output/vendor/generated directories and imported DDXConv; remaining source ownership is not inferred",
                "javaVersion": subprocess.run([java, "-version"], capture_output=True, text=True, check=False).stderr.strip(),
                "sources": inputs}
    (output / "manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(json.dumps({"files": len(inputs), "exitCode": result.returncode, "report": str(output / "cpd.xml")}))
    raise SystemExit(result.returncode)


if __name__ == "__main__":
    main()
