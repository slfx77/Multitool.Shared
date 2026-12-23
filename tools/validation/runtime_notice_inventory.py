"""Read .NET runtime-pack identities from actual delivery programs.

Assemble from the exact local NuGet archives. Recheck coverage from the programs
and the supplied texts offline, independently of source dependency lockfiles.
"""
from __future__ import annotations

import base64
from contextlib import contextmanager
import hashlib
import json
import mmap
from pathlib import Path
import re
import struct
import xml.etree.ElementTree as ET
from zipfile import ZipFile

MARKER = bytes.fromhex("8B1202B96A612038727B930214D7A03213F5B9E6EFAE3318EE3B2DCE24B36AAE")
PACK = re.compile(r"runtimepack\.([a-zA-Z0-9][a-zA-Z0-9_.-]*)/([0-9][a-zA-Z0-9.+-]*)")


def embedded_documents(data):
    """Read the two uncompressed metadata spans from a .NET v6.0 bundle header."""
    offset = data.find(MARKER)
    if offset < 8:
        raise ValueError("missing .NET bundle marker")
    header, = struct.unpack_from("<q", data, offset - 8)
    if not offset + len(MARKER) <= header <= len(data) - 13:
        raise ValueError("invalid bundle header offset")
    major, minor, count, size = struct.unpack_from("<IIIb", data, header)
    if (major, minor) != (6, 0) or count == 0 or size <= 0:
        raise ValueError("expected a version 6.0 bundle with a short bundle ID")
    start = header + 13 + size
    if start + 40 > len(data):
        raise ValueError("truncated bundle header")
    docs = []
    for pos in (start, start + 16):
        at, length = struct.unpack_from("<qq", data, pos)
        if at < offset + len(MARKER) or length <= 0 or at + length > header:
            raise ValueError("invalid bundle metadata span")
        docs.append(json.loads(data[at:at + length]))
    return docs


def runtime_packs(deps, config, rid):
    """Require agreement between the named target, resolved packs and included frameworks."""
    target = deps["runtimeTarget"]["name"]
    if target.rsplit("/", 1)[-1] != rid:
        raise ValueError(f"wrong platform {target} for {rid}")
    packs = set()
    for name, entry in deps["libraries"].items():
        if entry["type"] != "runtimepack":
            continue
        match = PACK.fullmatch(name)
        if not match or name not in deps["targets"][target]:
            raise ValueError(f"invalid or inactive runtime pack {name}")
        packs.add(match.groups())
    expected = {(f"{f['name']}.Runtime.{rid}", f["version"])
                for f in config["runtimeOptions"]["includedFrameworks"]}
    actual = {(p, v) for p, v in packs if ".Runtime." in p}
    if not expected or actual != expected:
        raise ValueError(f"runtime metadata mismatch for {rid}: {sorted(actual)} vs {sorted(expected)}")
    return sorted(packs)


def required_texts(package: str) -> tuple[str, ...]:
    """Names at the root of the reviewed runtime and Windows projection packages."""
    if package in ("Microsoft.NETCore.App.Runtime.linux-x64", "Microsoft.NETCore.App.Runtime.win-x64"):
        return "LICENSE.TXT", "THIRD-PARTY-NOTICES.TXT"
    if package == "Microsoft.WindowsDesktop.App.Runtime.win-x64":
        return ("LICENSE",)
    if package == "Microsoft.Windows.SDK.NET.Ref":
        return ()
    raise ValueError(f"unreviewed runtime pack {package}")


@contextmanager
def checked_package(cache: Path, package: str, version: str):
    """Read a cached archive after checking the adjacent file digest and embedded identity."""
    folder = cache / package.lower() / version.lower()
    path = folder / f"{package.lower()}.{version.lower()}.nupkg"
    expected = path.with_suffix(".nupkg.sha512").read_text(encoding="ascii").strip()
    with path.open("rb") as stream:
        digest = hashlib.sha512()
        for chunk in iter(lambda: stream.read(1 << 20), b""):
            digest.update(chunk)
        if base64.b64encode(digest.digest()).decode() != expected:
            raise ValueError(f"NuGet file hash mismatch for {path.name}")
        with ZipFile(stream) as archive:
            spec, = [n for n in archive.namelist() if n.lower().endswith(".nuspec")]
            meta = ET.fromstring(archive.read(spec)).find("{*}metadata")
            if (meta is None or meta.findtext("{*}id", "").lower() != package.lower()
                    or meta.findtext("{*}version") != version):
                raise ValueError(f"package identity mismatch for {path.name}")
            yield archive, meta


def package_texts(cache: Path, package: str, version: str) -> dict[str, bytes]:
    """Read the reviewed redistribution texts from the exact runtime package."""
    with checked_package(cache, package, version) as (archive, meta):
        names = required_texts(package)
        actual = sorted(n for n in archive.namelist()
                        if re.fullmatch(r"(?:LICENSE|THIRD-PARTY-NOTICES)(?:\.TXT)?", n, re.I))
        if actual != sorted(names):
            raise ValueError(f"unexpected runtime texts in {package}/{version}: {actual}")
        if not names and meta.findtext("{*}licenseUrl") != SDK_LICENSE:
            raise ValueError(f"review the license declaration in {package}/{version}")
        return {name: archive.read(name) for name in names}


SDK_LICENSE = "https://aka.ms/WinSDKLicenseURL"
INDEX = "notices/runtime/README.md"


def materials(root: Path, programs: list[dict], cache: Path | None = None) -> dict[str, bytes]:
    """Produce an index and the exact texts once per pack for this application."""
    rows = ["# Runtime packs in the delivered programs", "",
            "Each row comes from the program's dependency manifest and runtime configuration. "
            "The text links point to unmodified files from the matching NuGet archive. "
            "The Windows SDK projection package supplies a license link. "
            "Separately installed prerequisites are outside this list.", "",
            "| Program | Platform | Runtime pack | Version | Package texts |",
            "| --- | --- | --- | --- | --- |"]
    result, seen = {}, set()
    for program in programs:
        rid = program["platform"]
        exe = root / program["folder"] / rid / program["exe"]
        if program["id"] in ("cli", "linux"):
            with exe.open("rb") as file, mmap.mmap(file.fileno(), 0, access=mmap.ACCESS_READ) as data:
                deps, config = embedded_documents(data)
        else:
            deps, config = (json.loads(exe.with_suffix(suffix).read_bytes())
                            for suffix in (".deps.json", ".runtimeconfig.json"))
        for package, version in runtime_packs(deps, config, rid):
            prefix = f"{package}/{version}"
            names = required_texts(package)
            if prefix not in seen:
                payload = package_texts(cache, package, version) if cache is not None else None
                for name in names:
                    path = f"notices/runtime/{prefix}/{name}"
                    result[path] = payload[name] if payload is not None else (root / path).read_bytes()
                    if not result[path].strip():
                        raise ValueError(f"empty runtime text {path}")
                seen.add(prefix)
            links = [f"[{name}]({prefix}/{name})" for name in names] or [f"[SDK license]({SDK_LICENSE})"]
            rows.append(f"| {program['folder']} | {rid} | {package} | {version} | {', '.join(links)} |")
    result[INDEX] = ("\n".join(rows) + "\n").encode("utf-8")
    return result


def findings(root: Path, programs: list[dict]) -> list[str]:
    """Recompute the version-to-text links. The delivery manifest checks individual file hashes."""
    try:
        expected = materials(root, programs)
        present = {p.relative_to(root).as_posix() for p in (root / "notices/runtime").rglob("*") if p.is_file()}
        if present != set(expected) or (root / INDEX).read_bytes() != expected[INDEX]:
            return ["runtime pack index or text paths differ from the delivered programs"]
    except (OSError, ValueError, TypeError, KeyError, struct.error) as error:
        return [f"runtime pack inventory: {error}"]
    return []
