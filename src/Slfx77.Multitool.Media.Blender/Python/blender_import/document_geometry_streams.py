# SPDX-License-Identifier: 0BSD
"""Connect the original document's geometry to the native importer's random-access stream API."""

import os
import sys

from .contract import PackageError, SOURCE_CARRIER_MAXIMUM_BYTES
from .document_geometry import iter_document_geometry


class DocumentStream(dict):
    """Only internally reconstructed descriptors may address the private worker scratch file."""

    __slots__ = ("offset",)

    def __init__(self, offset, name, kind, width, count):
        stride = 4 * width
        super().__init__(path=name, componentType=kind, components=width, count=count,
                         byteStride=stride, byteLength=count * stride)
        self.offset = offset


class _GeometryMeshes:
    """Keep exact byte extents per primitive. Only the most recently requested mesh is expanded."""

    _package_rows = True

    def __init__(self, rows, layouts):
        self.rows, self.layouts = rows, layouts
        self.cached_index = self.cached = None

    def __len__(self):
        return len(self.rows)

    def __iter__(self):
        for index in range(len(self)):
            yield self[index]

    def __getitem__(self, index):
        if self.cached_index != index:
            mesh = self.rows[index]
            primitives = [_project_primitive(p, layout, index, p_index) for p_index, (p, layout) in
                          enumerate(zip(mesh["primitives"], self.layouts[index]))]
            self.cached = dict(mesh, primitives=primitives)
            self.cached_index = index
        return self.cached


def _project_primitive(original, layout, mesh, primitive):
    offset, vertices, indices, face_count, corners, points, extra_uvs, has_tangent = layout
    prefix = "document/mesh%d/primitive%d/" % (mesh, primitive)
    projected = dict(original)

    def stream(name, kind, width, count):
        nonlocal offset
        entry = DocumentStream(offset, prefix + name, kind, width, count)
        offset += entry["byteLength"]
        return entry

    projected["position"] = stream("position", "Float32", 3, vertices)
    projected["normal"] = stream("normal", "Float32", 3, vertices)
    if original.get("primaryColorAttribute") is None:
        projected["color"] = stream("color", "Float32", 4, vertices)
    projected["uv"] = [stream("uv%d" % index, "Float32", 2, vertices) for index in range(extra_uvs + 1)]
    projected["uv"].extend(original["uv"])
    if has_tangent:
        projected["tangent"] = stream("tangent", "Float32", 4, vertices)
    projected["indices"] = stream("indices", "Int32", 1, indices)
    if face_count is not None:
        projected["faces"] = {"faceCount": face_count, "cornerCount": corners,
                              "sizes": stream("face-sizes", "Int32", 1, face_count),
                              "corners": stream("face-corners", "Int32", 1, corners)}
    if points is not None:
        projected["points"] = {"pointCount": points, "indices": stream("points", "Int32", 1, vertices)}
    return projected


def _store_primitive(output, row, lanes):
    vertices, indices = len(lanes["position"]) // 3, len(lanes["indices"])
    if (not vertices or not indices or indices % 3 or
            any(type(row.get(k)) is not int or row[k] != n for k, n in
                (("vertexCount", vertices), ("indexCount", indices), ("triangleCount", indices // 3)))):
        raise ValueError("Primitive counts do not match original geometry.")
    if max(lanes["indices"]) >= vertices:
        raise ValueError("Source triangle references an absent vertex.")
    if row.get("primaryColorAttribute") != lanes["primaryColorAttribute"]:
        raise ValueError("The projected color does not identify the original primary color attribute.")
    faces, points = lanes["faces"], lanes["points"]
    arrays = [lanes[k] for k in ("position", "normal", "color", "uv0") if k in lanes]
    arrays.extend(lanes["additionalUv"])
    if lanes["tangent"] is not None:
        arrays.append(lanes["tangent"])
    arrays.append(lanes["indices"])
    face_count = corners = point_count = None
    if faces is not None:
        sizes, elements = faces["sizes"], faces["corners"]
        face_count, corners = len(sizes), len(elements)
        if min(sizes, default=3) < 3 or sum(sizes) != corners or max(elements, default=-1) >= vertices:
            raise ValueError("Source face sizes or corner indices are inconsistent.")
        arrays.extend((sizes, elements))
    if points is not None:
        elements, point_count = points["indices"], points["count"]
        if len(elements) != vertices or max(elements) >= point_count:
            raise ValueError("Source points do not cover the primitive or exceed their domain.")
        arrays.append(elements)
    offset = output.tell()
    for values in arrays:
        if values.itemsize != 4 or output.tell() + len(values) * 4 > 2 * SOURCE_CARRIER_MAXIMUM_BYTES:
            raise ValueError("Original geometry exceeds its bounded native storage.")
        if sys.byteorder != "little":
            values.byteswap()
        output.write(memoryview(values).cast("B"))
    return offset, vertices, indices, face_count, corners, point_count, len(lanes["additionalUv"]), lanes["tangent"] is not None


def read_document_geometry(package, manifest, directory):
    """Read once before native preflight. Repeated placements and simultaneous readers reuse the same extents."""
    if "readDocumentGeometry" not in manifest:
        return
    version = manifest.get("sourceSnapshotSchemaVersion")
    if (manifest["readDocumentGeometry"] is not True or type(version) is not int or version not in (1, 2) or
            manifest.get("sourceSnapshotPath") != "source/model-document.json"):
        raise PackageError("Original geometry requires the canonical ModelDocument snapshot.")
    path = "source/model-document.structure.bin" if version == 2 else manifest["sourceSnapshotPath"]
    rows, layouts = manifest.get("meshes"), []
    if not isinstance(rows, list) and not getattr(rows, "_package_rows", False):
        raise PackageError("Missing source geometry mesh declarations.")

    def primitive_row(mesh, primitive):
        row = rows[mesh]["primitives"][primitive]
        if not isinstance(row, dict):
            raise ValueError("Missing native primitive declaration.")
        selected = row.get("primaryColorAttribute") is not None
        if (any(k in row for k in ("position", "normal", "indices", "faces", "points")) or
                not isinstance(row.get("uv"), list) or selected != ("color" in row) or
                selected and (type(row["primaryColorAttribute"]) is not int or not isinstance(row["color"], dict))):
            raise ValueError("Ambiguous native geometry declaration.")
        return row

    def mesh_end(mesh, count):
        if len(rows[mesh]["primitives"]) != count:
            raise ValueError("Mesh primitive count differs from the original ModelDocument.")
        if len(layouts) == mesh:
            layouts.append([])

    scratch = os.path.join(directory, "document-geometry.bin")
    try:
        with package._zip.open(path) as source, open(scratch, "xb") as output:
            for mesh, primitive, lanes in iter_document_geometry(source, primitive_row=primitive_row, mesh_end=mesh_end):
                if len(layouts) == mesh:
                    layouts.append([])
                layouts[mesh].append(_store_primitive(output, rows[mesh]["primitives"][primitive], lanes))
                del lanes
        if len(rows) != len(layouts):
            raise ValueError("Mesh count differs from the original ModelDocument.")
    except (ValueError, IndexError, KeyError, TypeError, OverflowError) as error:
        raise PackageError("Invalid original ModelDocument geometry: %s" % error) from error
    package.document_geometry_path = scratch
    manifest["meshes"] = _GeometryMeshes(rows, layouts)
