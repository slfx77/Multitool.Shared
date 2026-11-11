"""Bind existing native-image materials to selected local outputs; never copy or rebuild payloads."""
from __future__ import annotations

import argparse
import copy
import hashlib
import json
import os
from pathlib import Path, PurePosixPath, PureWindowsPath
import re
import stat
import sys
import tempfile
from urllib.parse import quote


MATERIALS = "native-image-source"
INVENTORY = "inventory-provenance.json"
SIDECAR = "IMAGE-NATIVE-SOURCE.md"
MARKER = "<!-- Multitool native-image delivery v1 -->\n"
PACKAGE = {"id": "Magick.NET-Q16-AnyCPU", "version": "15.0.0"}
STOCK = {
    "win-x64": ("Magick.Native-Q16-x64.dll", 24785072,
                "b38daca46aa374944116d8da9f6a16a5c09c2fcaabd9eed8f8e080b8f01e0a36"),
    "linux-x64": ("Magick.Native-Q16-x64.dll.so", 38638192,
                  "698904771e316fb34b2991c0055189088e773e143934f4385bd29eef1bb06d90"),
}
NOTICE = (428101, "a08ce0f18e36f83c971ab35a7504523fa25a797e99eec57e67c96ab4648b1409")
SOURCE_FAMILIES = {
    "build-source": {"Magick.Native", "ImageMagick", "Dependencies", "Configure"},
    "covered-source": {"cairo", "croco", "de265", "fribidi", "gdk-pixbuf", "glib",
                       "heif", "lqr", "pango", "raw", "rsvg"},
}
REQUIRED_PATHS = {
    "windows-x64-static-noOpenMP-linked-runtime.zip", "linux-x64-static.zip",
    "tools/Configure.Release.x64.exe", "notices/Magick.NET/Notice.txt",
    "image-native-relink.md", "receiver-windows-x64.md",
}
SCOPE = ("File identities and local relative links only. No application, codec, Linux relink, "
         "whole-license, published-output or distribution qualification is established by this binding.")


class DeliveryError(ValueError):
    """Reject an incomplete identity or a layout outside the selected recipient root."""


def relative_name(value: object) -> str:
    """Accept one unambiguous portable path, with no absolute, drive, parent or alias syntax."""
    if (not isinstance(value, str) or not value or len(value) > 1024 or
            any(ord(c) < 32 for c in value) or "\\" in value or ":" in value or
            PureWindowsPath(value).drive or value.startswith("/")):
        raise DeliveryError(f"Not a portable relative path: {value!r}")
    if any(part in ("", ".", "..") or part.endswith((".", " ")) for part in value.split("/")):
        raise DeliveryError(f"Ambiguous or escaping relative path: {value!r}")
    return value


def reparse(path: Path) -> bool:
    """Recognize symbolic links and Windows reparse points without following them."""
    info = path.lstat()
    return stat.S_ISLNK(info.st_mode) or bool(getattr(info, "st_file_attributes", 0) & 0x400)


def cache_roots() -> list[Path]:
    """Locate only the standard and explicitly configured package caches."""
    roots = [Path.home() / ".nuget" / "packages"]
    if os.environ.get("NUGET_PACKAGES"):
        roots.append(Path(os.environ["NUGET_PACKAGES"]))
    return [path.resolve() for path in roots]


def delivery_root(value: Path) -> Path:
    """Require an ordinary, existing root outside Git checkouts and the active NuGet cache."""
    original = value.absolute()
    for path in (original, *original.parents):
        if path.exists() and reparse(path):
            raise DeliveryError(f"Delivery root traverses a link/reparse point: {path}")
    root = original.resolve(strict=True)
    if not root.is_dir():
        raise DeliveryError("The delivery root must already be a directory.")
    for path in (root, *root.parents):
        if (path / ".git").exists() or path.name.casefold() == ".nuget":
            raise DeliveryError("A recipient delivery must be outside checkouts and package caches.")
    if any(root.is_relative_to(cache) for cache in cache_roots()):
        raise DeliveryError("A recipient delivery cannot live in the NuGet package cache.")
    return root


def checked_path(root: Path, name: str, *, missing_file: bool = False) -> Path:
    """Resolve an in-root regular file, refusing links even when their target remains in-root."""
    parts = relative_name(name).split("/")
    path = root
    for index, part in enumerate(parts):
        path = path / part
        if not path.exists() and not path.is_symlink():
            if missing_file and index == len(parts) - 1:
                return path
            raise DeliveryError(f"Required delivery file is missing: {name}")
        if reparse(path):
            raise DeliveryError(f"Delivery path traverses a link/reparse point: {name}")
        if path.is_dir() and ((path / ".git").exists() or path.name.casefold() == ".nuget"):
            raise DeliveryError(f"Delivery path enters a checkout or package cache: {name}")
    if not path.resolve().is_relative_to(root) or not path.is_file():
        raise DeliveryError(f"Expected an in-root regular file: {name}")
    if any(path.resolve().is_relative_to(cache) for cache in cache_roots()):
        raise DeliveryError(f"Delivery path enters the configured package cache: {name}")
    return path


def file_identity(root: Path, name: str) -> dict:
    """Hash an existing file in fixed-size chunks and reject an observed concurrent change."""
    path = checked_path(root, name)
    before = path.stat()
    digest = hashlib.sha256()
    size = 0
    with path.open("rb") as source:
        for block in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(block)
            size += len(block)
    after = path.stat()
    if (before.st_size, before.st_mtime_ns, before.st_ino) != (after.st_size, after.st_mtime_ns, after.st_ino) or size != before.st_size:
        raise DeliveryError(f"File changed while its identity was read: {name}")
    return {"path": name, "bytes": size, "sha256": digest.hexdigest()}


def require_identity(root: Path, expected: dict) -> dict:
    """Verify an inventory's exact size/hash without treating its description as evidence."""
    if (not isinstance(expected, dict) or type(expected.get("bytes")) is not int or expected["bytes"] <= 0 or
            not isinstance(expected.get("sha256"), str) or not re.fullmatch(r"[0-9a-f]{64}", expected["sha256"])):
        raise DeliveryError("An inventory file requires a positive size and lowercase SHA-256.")
    actual = file_identity(root, expected.get("path"))
    if actual["bytes"] != expected["bytes"] or actual["sha256"] != expected["sha256"]:
        raise DeliveryError(f"File identity differs from the inventory: {actual['path']}")
    return actual


def limited_bytes(path: Path, limit: int) -> bytes:
    """Read bounded text metadata without staging an arbitrarily large file."""
    with path.open("rb") as source:
        data = source.read(limit + 1)
    if len(data) > limit:
        raise DeliveryError(f"Text metadata exceeds {limit} bytes: {path.name}")
    return data


def unique_object(pairs: list[tuple[str, object]]) -> dict:
    """Reject duplicate JSON keys rather than silently losing historical inventory entries."""
    result = {}
    for key, value in pairs:
        if key in result:
            raise DeliveryError(f"Duplicate inventory key: {key}")
        result[key] = value
    return result


def load_inventory(root: Path, expected_sha256: str | None) -> tuple[dict, bytes]:
    """Read schema 1 and optionally compare an independently supplied trusted manifest digest."""
    payload = limited_bytes(checked_path(root, f"{MATERIALS}/{INVENTORY}"), 4 * 1024 * 1024)
    if expected_sha256 is not None and (
            not re.fullmatch(r"[0-9a-fA-F]{64}", expected_sha256) or
            hashlib.sha256(payload).hexdigest() != expected_sha256.lower()):
        raise DeliveryError("Inventory SHA-256 differs from the selected trusted manifest.")
    inventory = json.loads(payload, object_pairs_hook=unique_object)
    if not isinstance(inventory, dict) or type(inventory.get("schemaVersion")) is not int or inventory["schemaVersion"] != 1:
        raise DeliveryError("Only the retained schemaVersion 1 inventory is supported.")
    return inventory, payload


def verify_materials(root: Path, inventory: dict) -> None:
    """Check the existing required source/input set and the guide's selected stock-native policy."""
    inputs = inventory.get("inputs")
    if not isinstance(inputs, list) or not 21 <= len(inputs) <= 64:
        raise DeliveryError("The complete retained material-input list is required.")
    material_root = root / MATERIALS
    names = set()
    portable_names = set()
    families = {key: set() for key in SOURCE_FAMILIES}
    for entry in inputs:
        actual = require_identity(material_root, entry)
        name = actual["path"]
        if name.casefold() in portable_names or name == INVENTORY:
            raise DeliveryError(f"Duplicate or self-referencing material input: {name}")
        portable_names.add(name.casefold())
        names.add(name)
        if entry.get("role") in families:
            family = entry.get("family")
            if not isinstance(family, str) or family in families[entry["role"]]:
                raise DeliveryError(f"Duplicate source family: {family}")
            families[entry["role"]].add(family)
        if name == "notices/Magick.NET/Notice.txt" and (actual["bytes"], actual["sha256"]) != NOTICE:
            raise DeliveryError("The original Magick.NET package notice must remain byte-exact.")
    if families != SOURCE_FAMILIES or not REQUIRED_PATHS.issubset(names):
        raise DeliveryError("Required covered/build sources, inputs, tool, notices or receiver guides are absent.")
    declarations = inventory.get("retainedCacheProvenanceOnly", [])
    if not isinstance(declarations, list) or not all(isinstance(row, dict) for row in declarations):
        raise DeliveryError("The retained native provenance declarations are malformed.")
    for platform, (filename, size, digest) in STOCK.items():
        relative = f"runtimes/{platform}/native/{filename}"
        matches = [row for row in declarations if row.get("role") == "selected-stock-native" and row.get("packageRelativePath") == relative]
        if len(matches) != 1 or any(matches[0].get(key) != value for key, value in {
                "packageId": PACKAGE["id"], "packageVersion": PACKAGE["version"], "bytes": size, "sha256": digest}.items()):
            raise DeliveryError(f"The retained stock-native declaration differs from the selected policy: {platform}")


def binding(root: Path, spec: list[str] | tuple[str, ...]) -> dict:
    """Bind caller-declared application/checkpoint metadata to actual stock files in one layout."""
    application, platform, checkpoint, executable, native = spec
    if (not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9._-]{0,79}", application) or application.casefold() == MATERIALS or
            platform not in STOCK or not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9._+-]{0,127}", checkpoint)):
        raise DeliveryError("Application, platform or checkpoint is not a bounded portable identifier.")
    directory = f"{application}/{platform}"
    if PurePosixPath(relative_name(executable)).parent.as_posix() != directory:
        raise DeliveryError("The executable must be directly under <application>/<platform>/.")
    native_path = PurePosixPath(relative_name(native))
    if not native_path.is_relative_to(directory) or native_path.name != STOCK[platform][0]:
        raise DeliveryError("The selected native file must use its stock name within the application's platform directory.")
    executable_record = file_identity(root, executable)
    if executable_record["bytes"] == 0:
        raise DeliveryError("The selected application executable is empty.")
    native_record = require_identity(root, {"path": native, "bytes": STOCK[platform][1], "sha256": STOCK[platform][2]})
    notice_record = require_identity(root, {"path": f"{directory}/notices/Magick.NET/Notice.txt", "bytes": NOTICE[0], "sha256": NOTICE[1]})
    sidecar = f"{directory}/{SIDECAR}"
    checked_path(root, sidecar, missing_file=True)
    return {"application": application, "platform": platform, "checkpoint": checkpoint,
            "package": PACKAGE.copy(), "executable": executable_record, "native": native_record,
            "notice": notice_record, "sidecar": sidecar}


def binding_spec(row: dict) -> tuple[str, ...]:
    """Recover only the established declaration fields from a previous current binding."""
    try:
        result = (row["application"], row["platform"], row["checkpoint"], row["executable"]["path"], row["native"]["path"])
    except (KeyError, TypeError) as error:
        raise DeliveryError("A previous application binding is malformed.") from error
    if any(not isinstance(value, str) for value in result):
        raise DeliveryError("Application binding declaration fields must be strings.")
    return result


def current_bindings(inventory: dict) -> list[dict]:
    """Retain bounded, unique prior bindings without merging distinct application/platform identities."""
    rows = inventory.get("deliveryBindings", [])
    if not isinstance(rows, list) or len(rows) > 32:
        raise DeliveryError("The current delivery-binding list is invalid or oversized.")
    keys = [tuple(value.casefold() for value in binding_spec(row)[:2]) for row in rows]
    if len(set(keys)) != len(keys):
        raise DeliveryError("Duplicate application/platform delivery binding.")
    return rows


def sidecar_bytes(row: dict, inventory_sha256: str) -> bytes:
    """Render only portable links to files already validated within the one delivery root."""
    directory = PurePosixPath(row["sidecar"]).parent.as_posix()
    def link(label: str, path: str) -> str:
        """Encode a known in-root file as a link relative to this application's sidecar."""
        relative = os.path.relpath(path, directory).replace("\\", "/")
        return f"[{label}]({quote(relative, safe='/.-_')})"
    lines = [MARKER.rstrip(), "# Native image source and relink materials", "",
             f"Application: `{row['application']}`; checkpoint/version: `{row['checkpoint']}`; platform: `{row['platform']}`.",
             f"Package: `{PACKAGE['id']}` `{PACKAGE['version']}` (selected stock native payload).", "",
             "| Selected file | Bytes | SHA-256 |", "| --- | ---: | --- |"]
    for key, label in (("executable", "Application executable"), ("native", "Native image library"), ("notice", "Original package notice")):
        item = row[key]
        lines.append(f"| {link(label, item['path'])} | {item['bytes']} | `{item['sha256']}` |")
    lines += ["", link("Source and relink guide", f"{MATERIALS}/image-native-relink.md"),
              link("Receiver instructions and qualification limits", f"{MATERIALS}/receiver-windows-x64.md"),
              link("Exact material inventory", f"{MATERIALS}/{INVENTORY}"),
              f"Inventory SHA-256: `{inventory_sha256}`.", "", SCOPE,
              "Application checkpoint/version is a caller declaration; file hashes identify the actual selected bytes.",
              "Historical provenance paths in the inventory are not recipient access links. Preserve its recorded qualification limits, including the unverified reconstructed Linux commands.",
              "Other component/platform terms, final publication and any external handoff remain separate requirements.", ""]
    return "\n".join(lines).encode("utf-8")


def require_unchanged_inventory(root: Path, original: bytes) -> None:
    """Refuse observed provenance drift without claiming concurrent-writer serialization."""
    current = limited_bytes(checked_path(root, f"{MATERIALS}/{INVENTORY}"), 4 * 1024 * 1024)
    if current != original:
        raise DeliveryError("The selected inventory changed during binding; preserve the newer provenance and review before retrying.")


def publish_texts(root: Path, writes: list[tuple[str, bytes]], original_inventory: bytes) -> None:
    """Stage only text, then replace manifest before sidecars; a partial commit is detectable by check."""
    require_unchanged_inventory(root, original_inventory)
    staged = []
    try:
        for name, payload in writes:
            target = checked_path(root, name, missing_file=True)
            descriptor, temporary = tempfile.mkstemp(prefix=".multitool-native-image-", dir=target.parent)
            staged.append((Path(temporary), target))
            with os.fdopen(descriptor, "wb") as stream:
                stream.write(payload)
        require_unchanged_inventory(root, original_inventory)
        for temporary, target in staged:
            os.replace(temporary, target)
    finally:
        for temporary, _ in staged:
            temporary.unlink(missing_ok=True)


def bind_delivery(root: Path, inventory_sha256: str, applications: list[list[str]]) -> dict:
    """Bind under exclusive caller ownership, retaining history and hashing the finalized manifest."""
    root = delivery_root(root)
    inventory, original = load_inventory(root, inventory_sha256)
    verify_materials(root, inventory)
    previous = current_bindings(inventory)
    selected = {}
    for spec in applications:
        row = binding(root, spec)
        key = row["application"].casefold(), row["platform"]
        if key in selected:
            raise DeliveryError("An application/platform was selected twice.")
        selected[key] = row
    if not selected:
        raise DeliveryError("Bind requires at least one explicitly selected application.")
    for old in previous:
        spec = binding_spec(old)
        key = spec[0].casefold(), spec[1]
        if key not in selected:
            if binding(root, spec) != old:
                raise DeliveryError("A previously bound application changed without an explicit replacement selection.")
            selected[key] = old
    rows = [selected[key] for key in sorted(selected)]
    if len(rows) > 32:
        raise DeliveryError("Too many application/platform bindings.")
    updated = copy.deepcopy(inventory)
    if previous != rows:
        history = updated.setdefault("deliveryBindingHistory", [])
        if not isinstance(history, list) or len(history) >= 64:
            raise DeliveryError("The preserved delivery history is invalid or full.")
        if previous:
            history.append({"inventorySha256": hashlib.sha256(original).hexdigest(), "applications": previous})
    updated["deliveryBindings"] = rows
    updated["deliveryBindingScope"] = SCOPE
    payload = (json.dumps(updated, ensure_ascii=False, indent=2, allow_nan=False) + "\n").encode("utf-8")
    if len(payload) > 4 * 1024 * 1024:
        raise DeliveryError("The finalized inventory exceeds its metadata bound.")
    digest = hashlib.sha256(payload).hexdigest()
    writes = [(f"{MATERIALS}/{INVENTORY}", payload)]
    for row in rows:
        path = checked_path(root, row["sidecar"], missing_file=True)
        if path.exists() and not limited_bytes(path, 65536).startswith(MARKER.encode()):
            raise DeliveryError(f"Refusing to replace an unowned historical sidecar: {row['sidecar']}")
        writes.append((row["sidecar"], sidecar_bytes(row, digest)))
    publish_texts(root, writes, original)
    return {"applications": len(rows), "materialInputs": len(inventory["inputs"]), "inventorySha256": digest, "scope": SCOPE}


def check_delivery(root: Path, inventory_sha256: str | None = None) -> dict:
    """Read-only verification of current material/application identities and every exact sidecar."""
    root = delivery_root(root)
    inventory, payload = load_inventory(root, inventory_sha256)
    verify_materials(root, inventory)
    rows = current_bindings(inventory)
    if not rows or inventory.get("deliveryBindingScope") != SCOPE:
        raise DeliveryError("No recognized current delivery binding is present.")
    digest = hashlib.sha256(payload).hexdigest()
    for row in rows:
        if binding(root, binding_spec(row)) != row:
            raise DeliveryError("A bound application identity or recorded sidecar path changed.")
        actual = limited_bytes(checked_path(root, row["sidecar"]), 65536)
        if actual != sidecar_bytes(row, digest):
            raise DeliveryError(f"Sidecar is stale or edited: {row['sidecar']}")
    return {"applications": len(rows), "materialInputs": len(inventory["inputs"]), "inventorySha256": digest, "scope": SCOPE}


def main() -> int:
    """Expose explicit text binding and observational checking; no external tools are launched."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=("bind", "check"))
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--inventory-sha256", help="Required trusted pre-bind hash; optional trusted final hash for check.")
    parser.add_argument("--application", action="append", nargs=5,
                        metavar=("NAME", "PLATFORM", "CHECKPOINT", "EXECUTABLE", "NATIVE"))
    args = parser.parse_args()
    if args.action == "bind" and (not args.inventory_sha256 or not args.application):
        parser.error("bind requires --inventory-sha256 and at least one --application")
    if args.action == "check" and args.application:
        parser.error("check reads the selected bindings; it does not accept --application")
    try:
        result = (bind_delivery(args.root, args.inventory_sha256, args.application) if args.action == "bind"
                  else check_delivery(args.root, args.inventory_sha256))
    except (DeliveryError, OSError, ValueError, TypeError, KeyError) as error:
        print(f"Native-image delivery refused: {error}", file=sys.stderr)
        return 1
    print(json.dumps(result))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
