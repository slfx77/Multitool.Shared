# SPDX-License-Identifier: 0BSD
"""Source snapshot for the Multitool Blender importer."""

import json
import base64
import hashlib
import re
import tempfile
import zipfile
from pathlib import Path
import bpy

from .contract import (
    PackageError, SOURCE_CARRIER_CHUNK_BYTES, SOURCE_CARRIER_MAXIMUM_BYTES, SOURCE_CARRIER_MAXIMUM_CHUNKS,
    SOURCE_CARRIER_MAXIMUM_ENTRIES, SOURCE_CARRIER_MAXIMUM_JSON_BYTES, SOURCE_CARRIER_SCHEMA,
)
from .values import _set_prop


def _check_source_carrier_budget(package):
    """Admit bounded aggregate source storage before constructing native Blender data or carrier texts."""
    entries = package._zip.infolist()
    names = [entry.filename for entry in entries]
    if len(names) != len(set(names)) or len(names) > SOURCE_CARRIER_MAXIMUM_ENTRIES:
        raise PackageError("Source carrier member identities are duplicate or exceed the 16384-member limit.")
    if any(len(name) > 1024 for name in names):
        raise PackageError("Source carrier member identity exceeds 1024 characters.")
    total = sum(entry.file_size for entry in entries)
    chunks = sum((entry.file_size + SOURCE_CARRIER_CHUNK_BYTES - 1) // SOURCE_CARRIER_CHUNK_BYTES
                 for entry in entries)
    if total > SOURCE_CARRIER_MAXIMUM_BYTES or chunks > SOURCE_CARRIER_MAXIMUM_CHUNKS:
        raise PackageError("Source carrier exceeds 128 MiB of original bytes or 16384 persistent chunks.")
    index_bound = sum(len(json.dumps(name, ensure_ascii=True)) + 180 for name in names) + chunks * 48 + 128
    if index_bound > SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
        raise PackageError("Source carrier index bound exceeds 4 MiB.")
    if package._zip.getinfo("manifest.json").file_size > SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
        raise PackageError("Source carrier manifest exceeds 4 MiB.")


def _write_internal_source_text(name, encoded, scratch):
    """Store exact ASCII in a fake-user Text without long interactive line insertion."""
    if len(encoded) <= 4096:
        text = bpy.data.texts.new(name)
        text.write(encoded.decode("ascii"))
    else:
        scratch.write_bytes(encoded)
        text = bpy.data.texts.load(str(scratch), internal=True)
        text.name = name
    text.use_fake_user = True
    return text.name


def _retain_source_carrier(ctx):
    """Retain original package members, not reconstructed native geometry, in persistent versioned texts.

    Each text holds at most 64 KiB of original bytes encoded as ASCII base64. The index records exact
    member identity/order, length and digest; the original ModelDocument snapshot supplies all retained
    source values independently of native package projection. No resource gains an invented mesh binding.
    """
    names = ctx.package._zip.namelist()
    entries = []
    with tempfile.TemporaryDirectory(prefix="multitool-carrier-") as directory:
        scratch = Path(directory) / "source.txt"
        for entry_index, path in enumerate(sorted(names)):
            if ctx.package._zip.getinfo(path).is_dir():
                continue
            digest = hashlib.sha256()
            length = 0
            chunks = []
            with ctx.package._zip.open(path, "r") as source:
                while True:
                    data = source.read(SOURCE_CARRIER_CHUNK_BYTES)
                    if not data:
                        break
                    name = "mt_source_%06d_%06d" % (entry_index, len(chunks))
                    chunks.append(_write_internal_source_text(name, base64.b64encode(data), scratch))
                    digest.update(data)
                    length += len(data)
            entries.append({"path": path, "byteLength": length, "sha256": digest.hexdigest(), "chunks": chunks})
        encoded = json.dumps({"schema": SOURCE_CARRIER_SCHEMA, "entries": entries},
                             ensure_ascii=True, separators=(",", ":")).encode("ascii")
        if len(encoded) > SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
            raise PackageError("Source carrier index exceeds 4 MiB.")
        index_name = _write_internal_source_text("mt_source_carrier_v1", encoded, scratch)
    _set_prop(bpy.context.scene, "mt_source_carrier", index_name)

def _snapshot_null_tokens(chunks, references):
    """Validate actual value tokens in one bounded pass, never accepting a null substring inside source text."""
    position = ordinal = remaining = 0
    quoted = escaped = need_delimiter = False
    previous = None
    for chunk in chunks:
        for byte in chunk:
            if ordinal < len(references) and position == references[ordinal][0]:
                if quoted or previous not in (ord("["), ord(":"), ord(",")):
                    raise PackageError("Source snapshot reference is not an unquoted JSON value token.")
                remaining = 4
                ordinal += 1
            if remaining:
                if byte != b"null"[4 - remaining]:
                    raise PackageError("Source snapshot reference is not the exact null token.")
                remaining -= 1
                if remaining == 0:
                    need_delimiter = True
            elif need_delimiter and byte not in b" \t\r\n":
                if byte not in b",]}":
                    raise PackageError("Source snapshot null token lacks its value delimiter.")
                need_delimiter = False
            if quoted:
                if escaped:
                    escaped = False
                elif byte == 92:
                    escaped = True
                elif byte == 34:
                    quoted = False
            elif byte == 34:
                quoted = True
            if not quoted and byte not in b" \t\r\n":
                previous = byte
            position += 1
        yield chunk
    if ordinal != len(references) or remaining or need_delimiter or quoted:
        raise PackageError("Source snapshot structure ended before its declared value tokens.")


def _check_source_snapshot(package, manifest):
    """Admit only an ordinary source dump or a bounded exact replay of its identity-factored values."""
    version, path = manifest.get("sourceSnapshotSchemaVersion"), manifest.get("sourceSnapshotPath")
    if version is None and path is None:
        return
    if (type(version) is not int or version not in (1, 2) or path != "source/model-document.json"
            or path not in package._names):
        raise PackageError("Invalid original ModelDocument snapshot declaration.")
    if version == 1:
        return
    index = package._read_transport_json(path)
    if (not isinstance(index, dict) or set(index) != {"schemaVersion", "encoding", "logicalSchemaVersion",
            "logicalByteLength", "structure", "payloads", "references"}
            or type(index.get("schemaVersion")) is not int or index["schemaVersion"] != 2
            or index.get("encoding") != "image-payload-null-spans/1"
            or type(index.get("logicalSchemaVersion")) is not int or index["logicalSchemaVersion"] != 1
            or type(index.get("logicalByteLength")) is not int
            or not 1 <= index["logicalByteLength"] <= SOURCE_CARRIER_MAXIMUM_BYTES
            or not isinstance(index.get("payloads"), list) or len(index["payloads"]) > SOURCE_CARRIER_MAXIMUM_ENTRIES
            or not isinstance(index.get("references"), list) or len(index["references"]) > SOURCE_CARRIER_MAXIMUM_ENTRIES):
        raise PackageError("Invalid or oversized source snapshot replay index.")
    parts = [index["structure"]] + index["payloads"]
    paths, physical = set(), package._physical_length(path)
    for ordinal, part in enumerate(parts):
        expected = ("source/model-document.structure.bin" if ordinal == 0
                    else "source/model-document.payload-%05d.bin" % (ordinal - 1))
        if (not isinstance(part, dict) or set(part) != {"path", "byteLength", "sha256"}
                or part.get("path") != expected or part["path"] in paths
                or type(part.get("byteLength")) is not int or not 1 <= part["byteLength"] <= SOURCE_CARRIER_MAXIMUM_BYTES
                or package._physical_length(expected) != part["byteLength"]
                or package._zip.getinfo(expected).compress_type != zipfile.ZIP_STORED
                or not isinstance(part.get("sha256"), str) or re.fullmatch(r"[0-9a-f]{64}", part["sha256"]) is None):
            raise PackageError("Source snapshot part identity, length or hash is invalid.")
        paths.add(expected)
        physical += part["byteLength"]
    if physical > SOURCE_CARRIER_MAXIMUM_BYTES:
        raise PackageError("Source snapshot physical parts exceed 128 MiB.")
    structure, payloads, refs = index["structure"], index["payloads"], index["references"]
    end, logical, used = 0, structure["byteLength"], set()
    for ref in refs:
        if (not isinstance(ref, list) or len(ref) != 2 or any(type(value) is not int for value in ref)
                or ref[0] < end or ref[0] > structure["byteLength"] - 4 or not 0 <= ref[1] < len(payloads)):
            raise PackageError("Source snapshot references overlap, cycle or exceed their source bounds.")
        end = ref[0] + 4
        used.add(ref[1])
        logical += payloads[ref[1]]["byteLength"] - 4
        if logical > SOURCE_CARRIER_MAXIMUM_BYTES:
            raise PackageError("Source snapshot logical replay exceeds 128 MiB.")
    if logical != index["logicalByteLength"] or used != set(range(len(payloads))):
        raise PackageError("Source snapshot logical count or payload reference coverage is inconsistent.")
    # All declared work bounds are established before reading/hash work or native construction.
    for part in parts:
        digest, length = hashlib.sha256(), 0
        with package._zip.open(part["path"], "r") as source:
            chunks = iter(lambda: source.read(SOURCE_CARRIER_CHUNK_BYTES), b"")
            if part is structure:
                chunks = _snapshot_null_tokens(chunks, refs)
            for data in chunks:
                length += len(data)
                if length > part["byteLength"]:
                    raise PackageError("Source snapshot part exceeds its declared bytes.")
                digest.update(data)
        if length != part["byteLength"] or digest.hexdigest() != part["sha256"]:
            raise PackageError("Source snapshot part bytes do not match their measured identity.")
