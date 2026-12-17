# SPDX-License-Identifier: 0BSD
"""Mesh geometry for the Multitool Blender importer."""

import numpy as np
import bpy

from .closures import _set_if_exposed
from .contract import (
    CUSTOM_NORMAL_ATTRIBUTE, F32, I32, PackageError, SOURCE_NORMAL_ATTRIBUTE, SOURCE_TANGENT_ATTRIBUTE,
    UV_LAYER_LIMIT, VERTEX_COLOR_LAYER,
)
from .render_state import COLOR_ENCODINGS, _vertex_color_key
from .skin_normal_transport import _animation_normal_write
from .transport import COMPONENT_DTYPES
from .values import _enum, _optional_int, _progress, _set_prop


# ---------------------------------------------------------------------------
# Geometry: one mesh datablock per primitive, n-gons welded over point indices
# ---------------------------------------------------------------------------


NORMAL_MODES = ("Vertex", "Flat")
PRIMITIVE_PURPOSES = ("Render", "Collision", "Shadow", "Occluder", "Helper", "NoDraw")
ATTRIBUTE_DOMAINS = ("Vertex", "Point", "Face", "FaceCorner")
ATTRIBUTE_COMPONENT_TYPES = tuple(COMPONENT_DTYPES)


def _attribute_layout(component_type, components, normalized):
    """(Blender data type, RNA value property) per BlendAdmission.ClassifyAttribute, or None.

    None is the admission's ``attribute-unrepresentable`` row: the stream
    stays in the package only and is listed in ``mt_attributes``.
    """
    if component_type == "Float32":
        return {1: ("FLOAT", "value"), 2: ("FLOAT2", "vector"), 3: ("FLOAT_VECTOR", "vector"),
                4: ("FLOAT_COLOR", "color")}.get(components)
    if component_type == "Int32":
        return {1: ("INT", "value"), 2: ("INT32_2D", "value")}.get(components)
    if component_type == "Int8" and components == 1:
        return "INT8", "value"
    if component_type == "UInt8" and components == 4 and normalized:
        return "BYTE_COLOR", "color_srgb"
    if component_type in ("UInt8", "Int16", "UInt16") and components == 1:
        return "INT", "value"
    if component_type in ("Int16", "UInt16") and components == 2:
        return "INT32_2D", "value"
    return None


class _PrimitiveGeometry:
    """A built primitive mesh and the index maps the skin and morph steps need."""

    __slots__ = ("mesh", "label", "vertex_count", "vertex_to_blender", "representatives", "welded",
                 "positions", "shape_keys_done")

    def __init__(self, mesh, label, vertex_count, vertex_to_blender, representatives, welded, positions):
        self.mesh = mesh
        self.label = label
        self.vertex_count = vertex_count
        self.vertex_to_blender = vertex_to_blender      # per primitive vertex: Blender vertex index
        self.representatives = representatives          # per Blender vertex: first primitive vertex
        self.welded = welded
        self.positions = positions                      # primitive positions, float32 (n, 3)
        self.shape_keys_done = False

    def to_blender(self, per_vertex, what):
        """Reduce a per-primitive-vertex array to Blender vertices, requiring welded vertices to agree."""
        if not self.welded:
            return per_vertex
        reduced = per_vertex[self.representatives]
        if not np.array_equal(reduced[self.vertex_to_blender], per_vertex):
            mismatch = int(np.nonzero(np.any((reduced[self.vertex_to_blender] != per_vertex)
                                             .reshape(len(per_vertex), -1), axis=1))[0][0])
            raise PackageError("%s: vertex %d shares a source point with vertex %d but has different %s."
                               % (self.label, mismatch, int(self.representatives[self.vertex_to_blender[mismatch]]),
                                  what))
        return reduced


def _reversed_corner_order(sizes):
    """Corner permutation reversing each face's winding while keeping its first corner."""
    total = int(sizes.sum())
    start = np.repeat(np.cumsum(sizes) - sizes, sizes)
    size = np.repeat(sizes, sizes)
    offset = np.arange(total, dtype=np.int64) - start
    return start + (size - offset) % size


def _read_topology(ctx, primitive, vertex_count, label):
    """(face sizes, corner vertex indices in source order, whether faces were declared) for one primitive."""
    faces = primitive.get("faces")
    if faces is not None:
        face_count = _optional_int(faces.get("faceCount"), -1)
        corner_count = _optional_int(faces.get("cornerCount"), -1)
        sizes = ctx.package.read_stream(faces.get("sizes"), "Int32", 1, face_count, label + " face sizes")
        corners = ctx.package.read_stream(faces.get("corners"), "Int32", 1, corner_count,
                                          label + " face corners")
        if face_count and int(sizes.min()) < 3:
            raise PackageError("%s declares a face with fewer than three corners." % label)
        if int(sizes.sum(dtype=np.int64)) != corner_count:
            raise PackageError("%s face sizes sum to %d; %d corners are declared."
                               % (label, int(sizes.sum(dtype=np.int64)), corner_count))
    else:
        index_count = _optional_int(primitive.get("indexCount"), -1)
        corners = ctx.package.read_stream(primitive.get("indices"), "Int32", 1, index_count, label + " indices")
        if index_count % 3 != 0:
            raise PackageError("%s has %d triangle indices, not a multiple of three." % (label, index_count))
        sizes = np.full(index_count // 3, 3, dtype=np.int32)
    if len(corners) and (int(corners.min()) < 0 or int(corners.max()) >= vertex_count):
        raise PackageError("%s references a vertex outside its %d vertices." % (label, vertex_count))
    return sizes.astype(np.int32), corners.astype(np.int64), faces is not None


def _weld(ctx, primitive, positions, vertex_count, label):
    """(vertex_to_blender, representatives, point ids, welded) from the primitive's point indices."""
    points = primitive.get("points")
    if points is None:
        identity = np.arange(vertex_count, dtype=np.int64)
        return identity, identity, None, False
    point_count = _optional_int(points.get("pointCount"), -1)
    point_of_vertex = ctx.package.read_stream(points.get("indices"), "Int32", 1, vertex_count, label + " points")
    if vertex_count and (int(point_of_vertex.min()) < 0 or int(point_of_vertex.max()) >= point_count):
        raise PackageError("%s maps a vertex outside its %d source points." % (label, point_count))
    used, first, inverse = np.unique(point_of_vertex, return_index=True, return_inverse=True)
    geometry = _PrimitiveGeometry(None, label, vertex_count, inverse.astype(np.int64),
                                  first.astype(np.int64), True, positions)
    geometry.to_blender(positions, "positions")
    return inverse.astype(np.int64), first.astype(np.int64), used, True


def _faces_without_repeated_vertices(sizes, blender_corners):
    """Per-face mask of faces whose corners name distinct Blender vertices.

    Blender cannot store a face that repeats a vertex. For a triangle such a
    face covers no area (strip degenerates are the common case), but its
    topology and corner data are lost; admission explicitly reports Dropped.
    """
    face_count = len(sizes)
    if face_count == 0:
        return np.ones(0, dtype=bool)
    if int(sizes.min()) == 3 and int(sizes.max()) == 3:
        tri = blender_corners.reshape(-1, 3)
        return (tri[:, 0] != tri[:, 1]) & (tri[:, 1] != tri[:, 2]) & (tri[:, 0] != tri[:, 2])
    keep = np.ones(face_count, dtype=bool)
    start = 0
    for face, size in enumerate(sizes.tolist()):
        block = blender_corners[start:start + size].tolist()
        if len(set(block)) != size:
            keep[face] = False
        start += size
    return keep


def _set_face_sizes(mesh, sizes, label):
    """Write polygon starts (and sizes where this Blender stores them separately), then verify sizes."""
    mesh.polygons.foreach_set("loop_start", (np.cumsum(sizes) - sizes).astype(np.int32))
    totals = np.empty(len(sizes), dtype=np.int32)
    if len(sizes):
        mesh.polygons.foreach_get("loop_total", totals)
        if not np.array_equal(totals, sizes):
            mesh.polygons.foreach_set("loop_total", sizes)
            mesh.polygons.foreach_get("loop_total", totals)
    if not np.array_equal(totals, sizes):
        raise PackageError("%s: Blender did not accept the face sizes." % label)


def _write_uv_sets(ctx, mesh, primitive, corners, vertex_count, label):
    """UV maps uv{k} per corner with (u, 1 - v); sets past the layer limit become FLOAT2 corner attributes."""
    for set_index, stream in enumerate(primitive.get("uv") or []):
        values = ctx.package.read_stream(stream, "Float32", 2, vertex_count, "%s uv%d" % (label, set_index))
        corner = values[corners].astype(F32)
        corner[:, 1] = np.float32(1.0) - corner[:, 1]
        name = "uv%d" % set_index
        if set_index < UV_LAYER_LIMIT:
            layer = mesh.uv_layers.new(name=name, do_init=False)
            if layer is None or layer.name != name:
                raise PackageError("%s: Blender refused UV map %s." % (label, name))
            layer.uv.foreach_set("vector", corner.ravel())
        else:
            attribute = mesh.attributes.new(name, "FLOAT2", "CORNER")
            attribute.data.foreach_set("vector", corner.ravel())


def _write_colors(ctx, mesh, primitive, corners, vertex_count, welded, label):
    """The primary Color attribute: BYTE_COLOR raw bytes or FLOAT_COLOR raw floats, POINT or CORNER."""
    colors = ctx.package.read_stream(primitive.get("color"), "Float32", 4, vertex_count, label + " colors")
    encoding = _enum(primitive.get("colorEncoding"), COLOR_ENCODINGS, what="color encoding")
    byte = encoding == "UnsignedByteNormalized"
    values = colors[corners] if welded else colors
    attribute = mesh.color_attributes.new(VERTEX_COLOR_LAYER, "BYTE_COLOR" if byte else "FLOAT_COLOR",
                                          "CORNER" if welded else "POINT")
    # BYTE_COLOR stores sRGB-encoded bytes: color_srgb writes the stored byte
    # values exactly, where .color would re-encode them from linear. The bulk
    # float path keeps FLOAT_COLOR's signed and HDR values (moved from NMT).
    attribute.data.foreach_set("color_srgb" if byte else "color", np.ascontiguousarray(values, dtype=F32).ravel())
    return encoding


def _write_normals(ctx, mesh, primitive, corners, vertex_count, face_count, label):
    """Exact corner attribute mt_source_normal, smooth flags, and custom normals for Vertex mode.

    The custom normals are written as a CORNER FLOAT_VECTOR attribute named custom_normal, which Blender's
    corner_normals returns verbatim (measured on 5.1.1: 0.0000 degrees, largest component difference 1e-8), rather
    than through normals_split_custom_set, whose INT16_2D encoding snaps a normal within 0.81 degrees of its fan's
    reference edge onto that edge (measured 0.171 degrees off for a 0.5-degree tilt; up to 0.635 degrees on the
    gate-1a corpus) and cannot encode a corner at all on a zero-length edge or in a fan of back-to-back faces
    (it stores a short stub there). The stored direction is the source normal's, normalized in float32 so console
    half-precision normals (lengths 0.99965..1.00034) do not reach the renderer non-unit; a zero or nonfinite source
    normal keeps its stored value, exactly as the source has it.
    """
    normals = ctx.package.read_stream(primitive.get("normal"), "Float32", 3, vertex_count, label + " normals")
    corner = np.ascontiguousarray(normals[corners], dtype=F32)
    attribute = mesh.attributes.new(SOURCE_NORMAL_ATTRIBUTE, "FLOAT_VECTOR", "CORNER")
    attribute.data.foreach_set("vector", corner.ravel())
    mode = _enum(primitive.get("normalMode"), NORMAL_MODES, "Vertex", "normal mode")
    smooth = mode == "Vertex"
    if face_count:
        mesh.polygons.foreach_set("use_smooth", np.full(face_count, smooth, dtype=bool))
    if smooth and len(corner):
        lengths = np.sqrt(np.sum(corner.astype(F32) * corner.astype(F32), axis=1, dtype=F32), dtype=F32)
        unit = np.array(corner, dtype=F32, copy=True)
        positive = np.isfinite(lengths) & (lengths > 0)
        unit[positive] = (corner[positive] / lengths[positive, None]).astype(F32)
        existing = mesh.attributes.get(CUSTOM_NORMAL_ATTRIBUTE)
        if existing is not None:
            mesh.attributes.remove(existing)
        custom = mesh.attributes.new(CUSTOM_NORMAL_ATTRIBUTE, "FLOAT_VECTOR", "CORNER")
        custom.data.foreach_set("vector", np.ascontiguousarray(unit, dtype=F32).ravel())
    return mode


def _write_tangents(ctx, mesh, primitive, corners, vertex_count, welded, label):
    """Authored tangents (xyz plus handedness) as the FLOAT_COLOR attribute mt_source_tangent (Metadata)."""
    stream = primitive.get("tangent")
    if stream is None:
        return
    tangents = ctx.package.read_stream(stream, "Float32", 4, vertex_count, label + " tangents")
    values = tangents[corners] if welded else tangents
    attribute = mesh.attributes.new(SOURCE_TANGENT_ATTRIBUTE, "FLOAT_COLOR", "CORNER" if welded else "POINT")
    attribute.data.foreach_set("color", np.ascontiguousarray(values, dtype=F32).ravel())


def _attribute_elements(domain, values, context):
    """(Blender domain, per-element values) of one attribute stream, or raise on a count mismatch."""
    count = len(values)
    if domain == "Vertex":
        expected = context["vertex_count"]
        result = ("CORNER", values[context["corners"]]) if context["welded"] else ("POINT", values)
    elif domain == "Point":
        if context["points"] is None:
            raise PackageError("%s declares a Point attribute without point indices." % context["label"])
        expected = context["point_count"]
        result = ("POINT", values[context["points"]])
    elif domain == "Face":
        expected = context["source_face_count"]
        kept = context["kept_faces"]
        result = ("FACE", values if kept is None else values[kept])
    else:
        expected = context["source_corner_count"]
        result = ("CORNER", values[context["corner_order"]])
    if count != expected:
        raise PackageError("%s: a %s attribute has %d tuples; %d are required."
                           % (context["label"], domain, count, expected))
    return result


def _write_attributes(ctx, mesh, primitive, context):
    """Every typed attribute stream as a named attribute mt_attr_<name>; returns the mt_attributes rows."""
    rows = []
    for index, declared in enumerate(primitive.get("attributes") or []):
        component_type = _enum(declared.get("componentType"), ATTRIBUTE_COMPONENT_TYPES, what="component type")
        components = _optional_int(declared.get("components"), 0)
        normalized = bool(declared.get("normalized", False))
        domain = _enum(declared.get("domain"), ATTRIBUTE_DOMAINS, what="attribute domain")
        row = {"index": index, "name": declared.get("name"), "semantic": declared.get("semantic"),
               "domain": domain, "componentType": component_type, "components": components,
               "normalized": normalized, "count": declared.get("count"),
               "colorSpace": declared.get("colorSpace"), "colorSpaceProvenance": declared.get("colorSpaceProvenance")}
        layout = _attribute_layout(component_type, components, normalized)
        if layout is None:
            row["blenderName"] = None
            rows.append(row)
            continue
        values = ctx.package.read_tuples(declared.get("stream"), "%s attribute %d" % (context["label"], index))
        blender_domain, elements = _attribute_elements(domain, values, context)
        data_type, rna_property = layout
        if data_type in ("FLOAT", "FLOAT2", "FLOAT_VECTOR", "FLOAT_COLOR"):
            flat = np.ascontiguousarray(elements, dtype=F32).ravel()
        elif data_type == "BYTE_COLOR":
            flat = (np.ascontiguousarray(elements, dtype=F32) / np.float32(255.0)).ravel()
        else:
            flat = np.ascontiguousarray(elements, dtype=I32).ravel()
        requested = "mt_attr_%s" % declared.get("name")
        attribute = mesh.attributes.new(requested, data_type, blender_domain)
        if attribute.name != requested:
            mesh.attributes.remove(attribute)
            attribute = mesh.attributes.new("mt_attr_%04d" % index, data_type, blender_domain)
        attribute.data.foreach_set(rna_property, flat)
        row["blenderName"] = attribute.name
        row["blenderType"] = data_type
        row["blenderDomain"] = blender_domain
        rows.append(row)
    return rows


def _activate_primary_color(mesh):
    """Make the Color attribute the active and render color (FLOAT_COLOR metadata attributes also count)."""
    colors = mesh.color_attributes
    for index, attribute in enumerate(colors):
        if attribute.name == VERTEX_COLOR_LAYER:
            _set_if_exposed(colors, "active_color_index", index)
            _set_if_exposed(colors, "render_color_index", index)
            return


def _build_primitive_mesh(ctx, mesh_index, primitive_index):
    """Create one primitive's mesh datablock from faces (or triangles) and every per-element stream."""
    mesh_entry = ctx.manifest["meshes"][mesh_index]
    primitive = mesh_entry["primitives"][primitive_index]
    label = "mesh %d primitive %d" % (mesh_index, primitive_index)
    vertex_count = _optional_int(primitive.get("vertexCount"), -1)
    if vertex_count < 1:
        raise PackageError("%s declares no vertices." % label)
    positions = ctx.package.read_stream(primitive.get("position"), "Float32", 3, vertex_count, label + " positions")
    sizes, source_corners, from_faces = _read_topology(ctx, primitive, vertex_count, label)
    material_index = primitive.get("material")
    reverse = material_index is not None and ctx.reverse_winding[int(material_index)]
    corner_order = (_reversed_corner_order(sizes) if reverse
                    else np.arange(len(source_corners), dtype=np.int64))
    corners = source_corners[corner_order]
    vertex_to_blender, representatives, points, welded = _weld(ctx, primitive, positions, vertex_count, label)
    source_face_count = len(sizes)
    source_corner_count = len(corners)
    keep = _faces_without_repeated_vertices(sizes, vertex_to_blender[corners])
    degenerate = int(len(keep) - int(keep.sum()))
    kept_faces = None
    if degenerate:
        corner_keep = np.repeat(keep, sizes)
        sizes = sizes[keep]
        corners = corners[corner_keep]
        corner_order = corner_order[corner_keep]
        kept_faces = np.nonzero(keep)[0]
        _progress("%s: %d face(s) repeat a vertex and are omitted (Blender cannot store them)." % (label, degenerate))

    name = str(mesh_entry.get("name") or ("mesh_%04d" % mesh_index))
    if len(mesh_entry.get("primitives") or []) > 1:
        name = "%s.%03d" % (name, primitive_index)
    mesh = bpy.data.meshes.new(name)
    mesh.vertices.add(len(representatives))
    mesh.vertices.foreach_set("co", np.ascontiguousarray(positions[representatives], dtype=F32).ravel())
    mesh.loops.add(len(corners))
    mesh.loops.foreach_set("vertex_index", vertex_to_blender[corners].astype(np.int32))
    mesh.polygons.add(len(sizes))
    _set_face_sizes(mesh, sizes, label)
    mesh.update(calc_edges=True)

    _write_uv_sets(ctx, mesh, primitive, corners, vertex_count, label)
    encoding = _write_colors(ctx, mesh, primitive, corners, vertex_count, welded, label)
    normal_mode = _write_normals(ctx, mesh, primitive, corners, vertex_count, len(sizes), label)
    if "normalInfluences" in primitive:
        _animation_normal_write(ctx, mesh, primitive, corners, vertex_count, label)
    _write_tangents(ctx, mesh, primitive, corners, vertex_count, welded, label)
    context = {"label": label, "vertex_count": vertex_count, "corners": corners, "welded": welded,
               "points": points, "point_count": _optional_int((primitive.get("points") or {}).get("pointCount")),
               "face_count": len(sizes), "corner_count": len(corners), "corner_order": corner_order,
               "source_face_count": source_face_count, "kept_faces": kept_faces,
               "source_corner_count": source_corner_count}
    attributes = _write_attributes(ctx, mesh, primitive, context)
    if welded:
        identity = mesh.attributes.new("mt_point_index", "INT", "POINT")
        identity.data.foreach_set("value", points.astype(np.int32))
    _activate_primary_color(mesh)
    if material_index is not None:
        mesh.materials.append(ctx.materials[(int(material_index), _vertex_color_key(primitive))])
    mesh.update()

    _set_prop(mesh, "mt_name", str(mesh_entry.get("name") or ""))
    _set_prop(mesh, "mt_primitive_name", str(primitive.get("name") or ""))
    _set_prop(mesh, "mt_mesh_index", mesh_index)
    _set_prop(mesh, "mt_primitive_index", primitive_index)
    _set_prop(mesh, "mt_purpose", _enum(primitive.get("purpose"), PRIMITIVE_PURPOSES, "Render", "purpose"))
    _set_prop(mesh, "mt_normal_mode", normal_mode)
    _set_prop(mesh, "mt_normal_provenance", primitive.get("normalProvenance"))
    _set_prop(mesh, "mt_color_encoding", encoding)
    _set_prop(mesh, "mt_color_space", {"colorSpace": primitive.get("colorSpace"),
                                       "provenance": primitive.get("colorSpaceProvenance"),
                                       "attribute": primitive.get("primaryColorAttribute")})
    _set_prop(mesh, "mt_topology", "faces" if from_faces else "triangles")
    if degenerate:
        _set_prop(mesh, "mt_degenerate_faces_omitted", degenerate)
    _set_prop(mesh, "mt_winding_reversed", bool(reverse))
    if welded:
        _set_prop(mesh, "mt_point_count", context["point_count"])
    if attributes:
        _set_prop(mesh, "mt_attributes", attributes)
    _set_prop(mesh, "mt_mesh_extras", mesh_entry.get("extras"))
    _set_prop(mesh, "mt_extras", primitive.get("extras"))
    return _PrimitiveGeometry(mesh, label, vertex_count, vertex_to_blender, representatives, welded, positions)


def _make_meshes(ctx):
    """Build every primitive's mesh datablock in document order (shared by every instancing node)."""
    for mesh_index, mesh_entry in enumerate(ctx.manifest.get("meshes") or []):
        for primitive_index in range(len(mesh_entry.get("primitives") or [])):
            ctx.geometry[(mesh_index, primitive_index)] = _build_primitive_mesh(ctx, mesh_index, primitive_index)
    _progress("import_model: %d primitive meshes" % len(ctx.geometry))
