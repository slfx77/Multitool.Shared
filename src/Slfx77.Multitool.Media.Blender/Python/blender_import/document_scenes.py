# SPDX-License-Identifier: 0BSD
"""Read scene identity and definitions from the original ModelDocument before its geometry."""

import base64
import io
import json

from .contract import PackageError, RawJson


def _scene_header(source):
    """Consume only the schema-1 compact JSON prefix through its ordered scenes."""
    decoder = json.JSONDecoder()
    buffer = source.read(4096)

    def consume(token):
        nonlocal buffer
        if len(buffer) < len(token):
            buffer += source.read(4096)
        if not buffer.startswith(token):
            raise ValueError("unexpected ModelDocument header")
        buffer = buffer[len(token):]

    def value():
        nonlocal buffer
        while True:
            try:
                item, end = decoder.raw_decode(buffer)
            except json.JSONDecodeError:
                more = source.read(max(4096, len(buffer)))
                if not more:
                    raise
                buffer += more
            else:
                buffer = buffer[end:]
                return item

    consume('{"schemaVersion":1,"document":{')
    fields = {}
    while "scenes" not in fields:
        key = value()
        if key not in ("name", "sourceFormat", "sourceIdentity", "sourceProvenance", "scenes") or key in fields:
            raise ValueError("unexpected or duplicate ModelDocument header field")
        consume(":")
        fields[key] = value()
        consume(",")
    return fields


def _display_text(value):
    if type(value) is str:
        return value
    if isinstance(value, dict) and value.get("encoding") == "utf16le":
        # The original code units stay in the source snapshot. Match the historical JSON display string.
        return base64.b64decode(value["codeUnits"], validate=True).decode("utf-16-le", errors="replace")
    raise ValueError("expected a ModelDocument string")


def _read_document_scenes(package, manifest):
    if "readDocumentSceneHeader" not in manifest:
        return
    if (manifest["readDocumentSceneHeader"] is not True or manifest.get("scenes") != []
            or any(key in manifest for key in ("name", "sourceFormat", "sourceIdentity"))
            or manifest.get("sourceSnapshotSchemaVersion") not in (1, 2)):
        raise PackageError("The worker requires a single original ModelDocument scene header.")
    # The factored snapshot substitutes only image payloads, all after the scene definitions.
    path = ("source/model-document.structure.bin" if manifest["sourceSnapshotSchemaVersion"] == 2
            else "source/model-document.json")
    try:
        with package._zip.open(path) as raw, io.TextIOWrapper(raw, encoding="utf-8") as source:
            fields = _scene_header(source)
        name, source_format = _display_text(fields["name"]), _display_text(fields["sourceFormat"])
        identity = fields["sourceIdentity"]
        if identity is not None:
            identity = _display_text(identity)
        scenes = fields["scenes"]
        if not isinstance(scenes, list):
            raise ValueError("expected an ordered scene list")
        for index, scene in enumerate(scenes):
            roots = scene["rootNodeIndices"]
            if not isinstance(roots, list) or any(type(root) is not int for root in roots):
                raise ValueError("expected source root node indices")
            row = {"name": _display_text(scene["name"]), "rootNodes": roots}
            if scene["extrasJson"] is not None:
                extras = _display_text(scene["extrasJson"])
                if not isinstance(json.loads(extras), dict):
                    raise ValueError("scene extras must be a JSON object")
                row["extras"] = RawJson(extras)
            scenes[index] = row
    except (KeyError, TypeError, ValueError, RecursionError) as error:
        raise PackageError("Invalid original ModelDocument scene header: %s" % error) from error
    manifest.update(name=name, sourceFormat=source_format, scenes=scenes)
    if identity is not None:
        manifest["sourceIdentity"] = identity
