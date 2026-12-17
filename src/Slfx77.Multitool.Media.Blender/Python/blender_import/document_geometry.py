# SPDX-License-Identifier: 0BSD
"""Read the original ModelDocument's typed geometry, one primitive at a time."""

import json
import re
from array import array


_CHUNK = 65536
_LIMIT = 128 * 1024 * 1024  # ModelDocument snapshot budget
_SPECIAL = re.compile(br'[][{}"]')
_STRING_END = re.compile(br'["\\]')
_INTEGER = re.compile(br'-?(?:0|[1-9][0-9]*)\Z')
_WIDTHS = {"position": 3, "normal": 3, "color": 4, "texCoord": 2}
_FLOAT_OVERFLOW = float.fromhex("0x1.ffffffp+127")


def _number(token):
    # Utf8JsonWriter emits -0 for the float whose sign bit alone is set.
    return -0.0 if token == "-0" else int(token)


def _unique(pairs):
    fields = dict(pairs)
    if len(fields) != len(pairs):
        raise ValueError("Duplicate source vertex field.")
    return fields


_VERTEX = json.JSONDecoder(parse_int=_number, object_pairs_hook=_unique)


class _Reader:
    """A forward-only byte cursor. Only field names and individual fixed-size vertices are decoded."""

    def __init__(self, source):
        self.source = source
        self.block = b""
        self.index = self.total = 0

    def ready(self):
        if self.index == len(self.block):
            self.block = self.source.read(_CHUNK)
            self.total += len(self.block)
            self.index = 0
            if self.total > _LIMIT:
                raise ValueError("Source geometry exceeds the ModelDocument byte limit.")
        return bool(self.block)

    def peek(self):
        while self.ready():
            value = self.block[self.index]
            if value not in b' \t\r\n':
                return value
            self.index += 1
        return None

    def take(self, token):
        if self.peek() == token:
            self.index += 1
            return True
        return False

    def require(self, token):
        if not self.take(token):
            raise ValueError("Expected %s in the source ModelDocument." % chr(token))

    def through(self, delimiter, maximum):
        result = bytearray()
        while self.ready():
            end = self.block.find(delimiter, self.index)
            stop = len(self.block) if end < 0 else end + 1
            if len(result) + stop - self.index > maximum:
                raise ValueError("Oversized source geometry value.")
            result.extend(self.block[self.index:stop])
            self.index = stop
            if end >= 0:
                return result
        raise ValueError("Truncated source geometry value.")

    def members(self):
        self.require(123)
        if self.take(125):
            return
        while True:
            self.require(34)
            key = self.through(b'"', 128)[:-1].decode("ascii")
            self.require(58)
            yield key
            if self.take(125):
                return
            self.require(44)

    def items(self):
        self.require(91)
        if self.take(93):
            return
        while True:
            yield
            if self.take(93):
                return
            self.require(44)

    def scalar(self):
        self.peek()
        result = bytearray()
        while self.ready():
            start = self.index
            while self.index < len(self.block) and self.block[self.index] not in b',]} \t\r\n':
                self.index += 1
                if self.index - start + len(result) > 64:
                    raise ValueError("Oversized scalar in source geometry.")
            result.extend(self.block[start:self.index])
            if self.index < len(self.block):
                break
        if not result:
            raise ValueError("Missing source geometry value.")
        return result

    def integer(self):
        token = self.scalar()
        if not _INTEGER.fullmatch(token):
            raise ValueError("Expected a source geometry integer.")
        value = int(token)
        if not 0 <= value <= 2147483647:
            raise ValueError("Source geometry integer is outside the index domain.")
        return value

    def skip_string(self):
        while self.ready():
            match = _STRING_END.search(self.block, self.index)
            if not match:
                self.index = len(self.block)
                continue
            self.index = match.end()
            if match[0] == b'"':
                return
            if self.ready():
                self.index += 1
        raise ValueError("Unterminated source string.")

    def skip(self):
        token = self.peek()
        if token == 34:
            self.index += 1
            self.skip_string()
            return
        if token not in (91, 123):
            self.scalar()
            return
        ends = []
        while self.ready():
            match = _SPECIAL.search(self.block, self.index)
            if not match:
                self.index = len(self.block)
                continue
            self.index = match.end()
            char = match[0]
            if char == b'"':
                self.skip_string()
            elif char in (b'[', b'{'):
                ends.append(b']' if char == b'[' else b'}')
                if len(ends) > 64:
                    raise ValueError("Source ModelDocument exceeds the nesting limit.")
            elif not ends or ends.pop() != char:
                raise ValueError("Mismatched source ModelDocument delimiters.")
            elif not ends:
                return
        raise ValueError("Truncated source ModelDocument.")


def _indices(reader):
    return array("i", (reader.integer() for _ in reader.items()))


def _optional_topology(reader, points):
    if reader.peek() == 110:
        if reader.scalar() != b"null":
            raise ValueError("Invalid optional source topology.")
        return None
    names = {"pointCount": "count", "values": "indices"} if points else {"faceSizes": "sizes", "cornerIndices": "corners"}
    result = {}
    for key in reader.members():
        if key not in names:
            reader.skip()
            continue
        field = names[key]
        if field in result:
            raise ValueError("Duplicate source topology field.")
        result[field] = reader.integer() if field == "count" else _indices(reader)
    if len(result) != len(names):
        raise ValueError("Missing source topology field.")
    return result


def _float_tuple(values, width):
    if not isinstance(values, list) or len(values) != width or any(
            type(v) not in (int, float) or not abs(v) < _FLOAT_OVERFLOW for v in values):
        raise ValueError("Invalid source Float32 tuple.")
    return values


def _vectors(reader, width, count):
    result = None
    for key in reader.members():
        if key != "values":
            reader.skip()
            continue
        if result is not None:
            raise ValueError("Duplicate source vector values.")
        result = array("f")
        for _ in reader.items():
            if reader.peek() != 91 or count is not None and len(result) >= count * width:
                raise ValueError("Invalid source vector array.")
            values = _VERTEX.decode(reader.through(b']', 512).decode("ascii"))
            result.extend(_float_tuple(values, width))
    if not result or count is not None and len(result) != count * width:
        raise ValueError("Source vector values do not cover the vertex domain.")
    return result


def _vertices(reader, lanes, color):
    columns = {name: array("f") for name in _WIDTHS if color or name != "color"}
    for _ in reader.items():
        if reader.peek() != 123:
            raise ValueError("Expected a source vertex.")
        # SceneVertex contains four fixed-width numeric arrays and no nested object or string value.
        vertex = _VERTEX.decode(reader.through(b'}', 1024).decode("ascii"))
        if vertex.keys() != _WIDTHS.keys():
            raise ValueError("Invalid source vertex fields.")
        for name, width in _WIDTHS.items():
            values = _float_tuple(vertex[name], width)
            if name in columns:
                columns[name].extend(values)
    lanes.update(columns)
    lanes["uv0"] = lanes.pop("texCoord")


def _primitive(reader, row):
    lanes = {"faces": None, "points": None, "primaryColorAttribute": None, "additionalUv": [], "tangent": None}
    seen = set()
    for key in reader.members():
        if key not in ("vertices", "indices", "faces", "pointIndices", "primaryColorAttributeIndex",
                       "additionalTextureCoordinates", "tangents"):
            reader.skip()
            continue
        if key in seen:
            raise ValueError("Duplicate source primitive geometry field.")
        seen.add(key)
        if key == "vertices":
            _vertices(reader, lanes, row.get("primaryColorAttribute") is None)
        elif key == "indices":
            lanes["indices"] = _indices(reader)
        elif key == "faces":
            lanes["faces"] = _optional_topology(reader, False)
        elif key == "pointIndices":
            lanes["points"] = _optional_topology(reader, True)
        elif key == "additionalTextureCoordinates":
            if row.get("uv"):  # Earlier worker jobs supplied UV1+ as explicit streams.
                reader.skip()
            else:
                lanes["additionalUv"] = [_vectors(reader, 2, row.get("vertexCount")) for _ in reader.items()]
        elif key == "tangents":
            if row.get("tangent") is not None:
                reader.skip()
            elif reader.peek() != 110:
                lanes["tangent"] = _vectors(reader, 4, row.get("vertexCount"))
            elif reader.scalar() != b"null":
                raise ValueError("Invalid source tangent basis.")
        elif reader.peek() != 110:
            lanes["primaryColorAttribute"] = reader.integer()
        elif reader.scalar() != b"null":
            raise ValueError("Invalid source primary color attribute.")
    if not {"vertices", "indices"} <= seen:
        raise ValueError("Missing source primitive geometry.")
    count = len(lanes["position"]) // 3
    if (any(len(values) != 2 * count for values in lanes["additionalUv"]) or
            lanes["tangent"] is not None and len(lanes["tangent"]) != 4 * count):
        raise ValueError("Source UVs or tangents do not cover the vertex domain.")
    return lanes


def iter_document_geometry(source, *, primitive_row=None, mesh_end=None):
    """Yield (mesh ordinal, primitive ordinal, native-endian float32/int32 lanes) from binary UTF-8.

    primitive_row(mesh, primitive) identifies colors, UVs or tangents supplied as explicit native streams.
    mesh_end(mesh, count) also reports empty meshes. Image payloads following meshes are never opened.
    """
    reader = _Reader(source)
    root = reader.members()
    if next(root, None) != "schemaVersion" or reader.integer() != 1 or next(root, None) != "document":
        raise ValueError("Expected canonical ModelDocument schema 1.")
    for key in reader.members():
        if key != "meshes":
            reader.skip()
            continue
        for mesh, _ in enumerate(reader.items()):
            count = None
            for member in reader.members():
                if member != "primitives":
                    reader.skip()
                    continue
                if count is not None:
                    raise ValueError("Duplicate source mesh primitive list.")
                count = 0
                for _ in reader.items():
                    yield mesh, count, _primitive(reader, {} if primitive_row is None else primitive_row(mesh, count))
                    count += 1
            if count is None:
                raise ValueError("Missing source mesh primitive list.")
            if mesh_end is not None:
                mesh_end(mesh, count)
        return
    raise ValueError("Missing source ModelDocument meshes.")
