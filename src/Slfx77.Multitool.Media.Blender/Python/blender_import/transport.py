# SPDX-License-Identifier: 0BSD
"""Transport for the Multitool Blender importer."""

import json
import io
import zipfile
import numpy as np

from .contract import (
    ANIMATION_SOURCE_MAXIMUM_DEPTH, ANIMATION_SOURCE_MAXIMUM_VISITS, PackageError,
    SOURCE_CARRIER_MAXIMUM_BYTES, SOURCE_CARRIER_MAXIMUM_ENTRIES, SOURCE_CARRIER_MAXIMUM_JSON_BYTES,
)
from .manifest_json import _RAW_MEMBERS
from .values import _json


# ---------------------------------------------------------------------------
# Package reading
# ---------------------------------------------------------------------------


# numpy little-endian dtypes by SceneAttributeComponentType member name.
COMPONENT_DTYPES = {
    "Int8": np.dtype("<i1"), "UInt8": np.dtype("<u1"), "Int16": np.dtype("<i2"),
    "UInt16": np.dtype("<u2"), "Int32": np.dtype("<i4"), "UInt32": np.dtype("<u4"),
    "Int64": np.dtype("<i8"), "UInt64": np.dtype("<u8"), "Float32": np.dtype("<f4"),
    "Float64": np.dtype("<f8"),
}


# ---------------------------------------------------------------------------
# Bounded package transport (construction semantics remain versions 2 through 18)
# ---------------------------------------------------------------------------


class _PagedRows:
    """Read exact ordered semantic pages with one parsed page cached per section.

    References cannot alias pages, repeat ranges or expand one page repeatedly in
    the logical array. The physical 128 MiB budget therefore also bounds the
    logical metadata bytes before any page is parsed. Fidelity updates are sparse
    serialized rows with a separate unchanged 4 MiB retained-text ceiling.
    """

    class _FidelityRow(dict):
        """Carry an internal row identity without adding any serialized metadata member."""

    _package_rows = True

    def __init__(self, package, section, references, occupied):
        self._package = package
        self._section = section
        self._references = references
        self._count = 0
        self._cached_index = None
        self._cached_rows = None
        self._updates = {}
        self._update_bytes = 0
        if not isinstance(references, list) or len(references) > SOURCE_CARRIER_MAXIMUM_ENTRIES:
            raise PackageError("Invalid transport page references.")
        for ordinal, reference in enumerate(references):
            if not isinstance(reference, dict) or set(reference) != {"path", "first", "count", "byteLength"}:
                raise PackageError("Invalid transport page declaration.")
            path = reference["path"]
            if (path != "metadata/%s-%04d.json" % (section, ordinal) or path in occupied
                    or type(reference["first"]) is not int or reference["first"] != self._count
                    or type(reference["count"]) is not int or reference["count"] < 1
                    or type(reference["byteLength"]) is not int
                    or not 1 <= reference["byteLength"] <= SOURCE_CARRIER_MAXIMUM_JSON_BYTES
                    or reference["count"] > reference["byteLength"] // 2
                    or package._physical_length(path) != reference["byteLength"]):
                raise PackageError("Transport pages must be unique, exact-length and contiguous.")
            occupied.add(path)
            self._count += reference["count"]
            if self._count > ANIMATION_SOURCE_MAXIMUM_VISITS:
                raise PackageError("Transport row count exceeds the existing metadata work domain.")

    def __len__(self):
        return self._count

    def _load(self, page_index):
        if self._cached_index != page_index:
            reference = self._references[page_index]
            parsed = self._package._read_transport_json(reference["path"])
            if set(parsed) != {self._section}:
                raise PackageError("Transport page has unexpected sections.")
            values = parsed[self._section]
            if (not isinstance(values, list) or len(values) != reference["count"]
                    or any(not isinstance(row, dict) for row in values)):
                raise PackageError("Transport page row count/type does not match its declaration.")
            self._cached_index, self._cached_rows = page_index, values
        return self._cached_rows

    def _row(self, index, row):
        changed = self._updates.get(index)
        result = json.loads(changed) if changed is not None else row
        if self._section == "fidelity":
            result = self._FidelityRow(result)
            result._transport_row_index = index
        return result

    def __iter__(self):
        for page_index, reference in enumerate(self._references):
            for ordinal, row in enumerate(self._load(page_index)):
                yield self._row(reference["first"] + ordinal, row)

    def __getitem__(self, index):
        if type(index) is not int or not 0 <= index < self._count:
            raise IndexError("Transport row index is outside its declared section.")
        low, high = 0, len(self._references)
        while low + 1 < high:
            middle = (low + high) // 2
            if self._references[middle]["first"] <= index:
                low = middle
            else:
                high = middle
        reference = self._references[low]
        return self._row(index, self._load(low)[index - reference["first"]])

    def replace(self, index, row):
        """Retain the existing bind verifier's measured fidelity update after its source page is evicted."""
        if self._section != "fidelity" or type(index) is not int or not 0 <= index < self._count or not isinstance(row, dict):
            raise PackageError("Invalid sparse fidelity update.")
        text = _json(row)
        total = self._update_bytes - len(self._updates.get(index, "").encode("utf-8")) + len(text.encode("utf-8"))
        if total > SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
            raise PackageError("Sparse fidelity updates exceed the unchanged 4 MiB metadata allowance.")
        self._updates[index], self._update_bytes = text, total

    def json_text(self, indices=None):
        """Serialize one bounded native property, optionally selecting original ordinals for its owner."""
        result = io.StringIO()
        result.write("[")
        length = 2
        selected = self if indices is None else (self[index] for index in indices)
        for index, row in enumerate(selected):
            text = _json(row)
            length += (1 if index else 0) + len(text.encode("utf-8"))
            if length > SOURCE_CARRIER_MAXIMUM_BYTES:
                raise PackageError("Reconstructed metadata text exceeds the unchanged 128 MiB source domain.")
            if index:
                result.write(",")
            result.write(text)
        result.write("]")
        return result.getvalue()


class _PackedRangeReader:
    """Own a ZIP_STORED member handle while exposing only one checked logical stream range."""

    def __init__(self, source, offset, length):
        self._source, self._remaining = source, length
        try:
            source.seek(offset)
        except Exception:
            source.close()
            raise

    def read(self, size=-1):
        if size is None or size < 0:
            size = self._remaining
        data = self._source.read(min(size, self._remaining))
        if not data and self._remaining:
            raise PackageError("Packed source range ended before its declared length.")
        self._remaining -= len(data)
        return data

    def close(self):
        self._source.close()

    def __enter__(self):
        return self

    def __exit__(self, _kind, _value, _traceback):
        self.close()


def _transport_json_guard(text):
    """Bound nesting/work before decoding a page; escaped strings do not contribute structural tokens."""
    depth = visits = 0
    in_string = escaped = False
    for character in text:
        if in_string:
            if escaped:
                escaped = False
            elif character == "\\":
                escaped = True
            elif character == '"':
                in_string = False
            continue
        if character == '"':
            in_string = True
            visits += 1
        elif character in "[{":
            depth += 1
            visits += 1
            if depth > ANIMATION_SOURCE_MAXIMUM_DEPTH:
                raise PackageError("Transport metadata exceeds the existing nesting limit.")
        elif character in "]}":
            depth -= 1
        elif character in ",:":
            visits += 1
        if visits > ANIMATION_SOURCE_MAXIMUM_VISITS:
            raise PackageError("Transport metadata exceeds the existing per-page work limit.")


def _transport_validate_descriptors(value, ranges):
    """Check only executable descriptors, never interpreting opaque extras/payload JSON as stream bindings."""
    pending = [value]
    visits = 0
    while pending:
        item = pending.pop()
        visits += 1
        if visits > ANIMATION_SOURCE_MAXIMUM_VISITS:
            raise PackageError("Transport descriptor traversal exceeds its bounded metadata work domain.")
        if isinstance(item, dict):
            if "path" in item and "componentType" in item:
                if set(item) != {"path", "componentType", "components", "count", "byteStride", "byteLength"}:
                    raise PackageError("Invalid executable stream descriptor in bounded transport.")
                declared = item.get("byteLength")
                span = ranges.get(item.get("path"))
                if type(declared) is not int or span is None or declared != span[1]:
                    raise PackageError("Executable stream length differs from its retained packed range.")
            else:
                pending.extend(child for key, child in item.items() if key not in _RAW_MEMBERS and key != "metadata")
        elif isinstance(item, list):
            pending.extend(item)


def _read_transport_manifest(package, wrapper):
    """Unwrap only a fully bounded v19 transport; preserve every original semantic-version check."""
    if set(wrapper) != {"packageVersion", "transportVersion", "manifest", "sections", "streamRanges"} or type(wrapper.get("transportVersion")) is not int or wrapper["transportVersion"] != 1:
        raise PackageError("Unsupported bounded package transport envelope.")
    manifest = wrapper["manifest"]
    sections = wrapper["sections"]
    if (not isinstance(manifest, dict) or type(manifest.get("packageVersion")) is not int
            or not (2 <= manifest["packageVersion"] <= 18 or
                    (manifest["packageVersion"] == 20 and manifest.get("packageType") == "multitool.blender-direct-rig/1"))
            or not isinstance(sections, dict)
            or not {"meshes", "fidelity"} <= set(sections) <= {
                "meshes", "fidelity", "materials", "images", "nativeStates", "scenes", "layerSets", "samplers", "cameras"}
            or any(manifest.get(section) != [] for section in sections)
            or wrapper["streamRanges"] != "streams/ranges.json"):
        raise PackageError("Transport must retain the original construction schema and page only its declared row arrays.")
    table = package._read_transport_json(wrapper["streamRanges"])
    if (set(table) != {"schemaVersion", "path", "byteLength", "ranges"}
            or type(table.get("schemaVersion")) is not int or table["schemaVersion"] != 1
            or table.get("path") != "streams/packed.bin" or type(table.get("byteLength")) is not int
            or table["byteLength"] != package._physical_length(table["path"])
            or package._zip.getinfo(table["path"]).compress_type != zipfile.ZIP_STORED
            or not isinstance(table.get("ranges"), list)):
        raise PackageError("Invalid packed stream table or physical member.")
    ranges, end = {}, 0
    for row in table["ranges"]:
        if (not isinstance(row, list) or len(row) != 3 or not isinstance(row[0], str)
                or not row[0].startswith("streams/") or len(row[0]) > 1024 or row[0] in ranges
                or row[0] in package._names or type(row[1]) is not int or row[1] != end
                or type(row[2]) is not int or row[2] < 0 or row[2] > table["byteLength"] - end):
            raise PackageError("Packed ranges must have unique identities and exact contiguous coverage.")
        ranges[row[0]] = (end, row[2])
        end += row[2]
    if end != table["byteLength"]:
        raise PackageError("Packed ranges do not cover the complete original stream member.")
    occupied = {"manifest.json", "source/model-document.json", table["path"], wrapper["streamRanges"]}
    paged = {section: _PagedRows(package, section, references, occupied)
             for section, references in sections.items()}
    # Read every metadata page once and validate every executable range before native construction.
    _transport_validate_descriptors(manifest, ranges)
    for section, rows in paged.items():
        for row in rows:
            if section == "meshes":
                _transport_validate_descriptors(row, ranges)
    package._ranges = ranges
    manifest.update(paged)
    return manifest
