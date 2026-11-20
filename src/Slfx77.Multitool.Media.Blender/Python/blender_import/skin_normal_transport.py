# SPDX-License-Identifier: 0BSD
"""Skin normal transport for the Multitool Blender importer."""

import os
import sys
from contextlib import ExitStack, closing
import numpy as np

from .animation_values import _animation_integer
from .contract import (
    ANIMATION_NORMAL_MAXIMUM_BYTES, ANIMATION_NORMAL_MAXIMUM_JOINTS, ANIMATION_NORMAL_MAXIMUM_VISITS, F32,
    PackageError, _construction_version,
)
from .package import _stream_path
from .values import _enum


def _animation_normal_stream(stream, component_type, components, count, what):
    """Require the complete exact new packed-stream schema before any source bytes or scene data are touched."""
    fields = {"path", "componentType", "components", "count", "byteStride", "byteLength"}
    size = 1 if component_type == "UInt8" else 4
    if not isinstance(stream, dict) or set(stream) != fields or stream.get("componentType") != component_type:
        raise PackageError("%s requires an exact %s packed stream declaration." % (what, component_type))
    _stream_path(stream, what)
    for field, expected in (("components", components), ("count", count),
                            ("byteStride", components * size), ("byteLength", count * components * size)):
        if _animation_integer(stream[field], what + " " + field) != expected:
            raise PackageError("%s has an inconsistent packed extent." % what)


def _animation_normal_manifest(manifest):
    """Bind every declared original normal palette to every mesh instance, without inspecting native scene state."""
    version = _construction_version(manifest)
    meshes, nodes, skins = (manifest.get(key) or [] for key in ("meshes", "nodes", "skins"))
    if version not in (15, 16, 17, 20):
        for mesh in meshes:
            if isinstance(mesh, dict):
                for primitive in mesh.get("primitives") or []:
                    if isinstance(primitive, dict) and "normalInfluences" in primitive:
                        raise PackageError("Original normal influences require package version 15, 16 or 17.")
        return []
    if version in (16, 17, 20) and not any(isinstance(primitive, dict) and "normalInfluences" in primitive
                                 for mesh in meshes if isinstance(mesh, dict)
                                 for primitive in mesh.get("primitives") or []):
        return []
    if ((not isinstance(meshes, list) and not getattr(meshes, "_package_rows", False)) or not isinstance(nodes, list) or not isinstance(skins, list)
            or len(meshes) + len(nodes) + len(skins) > ANIMATION_NORMAL_MAXIMUM_VISITS):
        raise PackageError("Original normal transport exceeds its bounded manifest domain.")
    palettes = {}
    for node in nodes:
        if not isinstance(node, dict):
            raise PackageError("Original normal transport requires node objects.")
        if node.get("mesh") is None:
            continue
        mesh_index = _animation_integer(node["mesh"], "normal transport mesh index")
        if mesh_index >= len(meshes):
            raise PackageError("Normal transport references an absent mesh.")
        skin_index = node.get("skin")
        if skin_index is not None:
            skin_index = _animation_integer(skin_index, "normal transport skin index")
            if skin_index >= len(skins) or not isinstance(skins[skin_index], dict):
                raise PackageError("Normal transport references an absent skin.")
        palettes.setdefault(mesh_index, set()).add(skin_index)
    result = []
    visits = len(meshes) + len(nodes) + len(skins)
    for mesh_index, mesh in enumerate(meshes):
        if not isinstance(mesh, dict) or not isinstance(mesh.get("primitives"), list):
            raise PackageError("Original normal transport requires explicit primitive arrays.")
        visits += len(mesh["primitives"])
        if visits > ANIMATION_NORMAL_MAXIMUM_VISITS:
            raise PackageError("Original normal transport exceeds its bounded primitive domain.")
        instances = palettes.get(mesh_index, set())
        for primitive in mesh["primitives"]:
            if not isinstance(primitive, dict):
                raise PackageError("Original normal transport requires primitive objects.")
            vertex_mode = _enum(primitive.get("normalMode"), ("Vertex", "Flat"), "Vertex", "normal mode") == "Vertex"
            declared = "normalInfluences" in primitive
            required = vertex_mode and primitive.get("influences") is not None and any(index is not None for index in instances)
            if required and not declared:
                raise PackageError("Every bound Vertex-normal primitive requires original normal influences in version 15, 16 or 17.")
            if not declared:
                continue
            if not required:
                raise PackageError("Original normal influences require a skinned Vertex-normal instance.")
            source = primitive["normalInfluences"]
            if (not isinstance(source, dict) or not {"influencesPerVertex", "joints", "weights"}.issubset(source)
                    or set(source) - {"influencesPerVertex", "joints", "weights", "granny2FourWeightBytes"}):
                raise PackageError("Original normal influences have an unknown or incomplete declaration.")
            slots = _animation_integer(source["influencesPerVertex"], "original normal slots", 1)
            count = _animation_integer(primitive.get("vertexCount"), "original normal vertex count", 1)
            if slots > 4:
                raise PackageError("Original normal transport supports one through four ordered slots.")
            joint_count = ANIMATION_NORMAL_MAXIMUM_JOINTS
            for skin_index in instances:
                if skin_index is None:
                    continue
                joints = skins[skin_index].get("joints")
                if not isinstance(joints, list) or not 1 <= len(joints) <= ANIMATION_NORMAL_MAXIMUM_JOINTS:
                    raise PackageError("Every normal-transport instance requires one through 1,024 original joints.")
                joint_count = min(joint_count, len(joints))
            morphs = primitive.get("morphs") or []
            if (not isinstance(morphs, list) or any(not isinstance(morph, dict) or
                    morph.get("normalDeltas") is not None or morph.get("absoluteNormals") is not None for morph in morphs)):
                raise PackageError("Original normal transport cannot substitute animated morph normals.")
            faces = primitive.get("faces")
            if faces is not None:
                if not isinstance(faces, dict):
                    raise PackageError("Original normal transport requires a complete face declaration.")
                corners = _animation_integer(faces.get("cornerCount"), "normal transport corner count")
                face_count = _animation_integer(faces.get("faceCount"), "normal transport face count")
                if face_count > corners // 3:
                    raise PackageError("Normal transport faces exceed their complete corner domain.")
                _animation_normal_stream(faces.get("sizes"), "Int32", 1, face_count, "normal transport face sizes")
                _animation_normal_stream(faces.get("corners"), "Int32", 1, corners, "normal transport face corners")
            else:
                corners = _animation_integer(primitive.get("indexCount"), "normal transport index count")
                if corners % 3:
                    raise PackageError("Normal transport triangle indices must contain complete triangles.")
                _animation_normal_stream(primitive.get("indices"), "Int32", 1, corners, "normal transport indices")
            raw = "granny2FourWeightBytes" in source
            if raw and slots != 4:
                raise PackageError("Raw normal weight bytes require exactly four original slots.")
            # Include bounded source reads, retained slot fields, installer copies and both evaluated normal outputs.
            reserved = count * slots * (9 if raw else 8) + corners * (slots * 16 + 40)
            if reserved > ANIMATION_NORMAL_MAXIMUM_BYTES:
                raise PackageError("Original normal transport exceeds its per-primitive 64 MiB allowance.")
            for key, kind, width in (("joints", "Int32", slots), ("weights", "Float32", slots)):
                _animation_normal_stream(source[key], kind, width, count, "original normal " + key)
            _animation_normal_stream(primitive.get("normal"), "Float32", 3, count, "original source normals")
            if raw:
                _animation_normal_stream(source["granny2FourWeightBytes"], "UInt8", 4, count, "original normal weight bytes")
            result.append((primitive, count, slots, joint_count, corners))
    if not result:
        raise PackageError("The original-normal protocol requires at least one original normal-influence declaration.")
    return result


def _animation_normal_read(stream, dtype, count, components):
    """Read a bounded complete batch without scalar coercions or hidden trailing-byte admission."""
    payload = stream.read(count * components * dtype.itemsize)
    if len(payload) != count * components * dtype.itemsize:
        raise PackageError("An original normal-transport stream ended early.")
    return np.frombuffer(payload, dtype=dtype).reshape(count, components)


def _animation_normal_preflight(manifest, package, require_nonzero=False):
    """Verify every original slot, finite normal and topology index before the importer clears any scene data."""
    for primitive, count, slots, joint_count, corners in _animation_normal_manifest(manifest):
        source = primitive["normalInfluences"]
        declarations = [(source["joints"], "Int32", slots), (source["weights"], "Float32", slots),
                        (primitive["normal"], "Float32", 3)]
        if "granny2FourWeightBytes" in source:
            declarations.append((source["granny2FourWeightBytes"], "UInt8", 4))
        with ExitStack() as stack:
            streams = [stack.enter_context(closing(package.open_stream(value, kind, width, count, "original normal transport")))
                       for value, kind, width in declarations]
            for start in range(0, count, 4096):
                length = min(4096, count - start)
                joints = _animation_normal_read(streams[0], np.dtype("<i4"), length, slots)
                weights = _animation_normal_read(streams[1], F32, length, slots)
                normals = _animation_normal_read(streams[2], F32, length, 3)
                if (np.any(joints < 0) or np.any(joints >= joint_count) or not np.all(np.isfinite(weights))
                        or np.any(weights < 0) or np.any(weights > 1) or not np.all(np.isfinite(normals))):
                    raise PackageError("Original normal transport requires finite source values and valid unmerged slots.")
                if require_nonzero and np.any(np.all(normals == 0, axis=1)):
                    raise PackageError("Completed native geometry cannot publish undefined source zero normals.")
                if len(streams) == 4:
                    raw = _animation_normal_read(streams[3], np.dtype("u1"), length, 4)
                    if require_nonzero and np.any(np.all(raw == 0, axis=1)):
                        raise PackageError("Completed native geometry cannot publish all-zero raw normal weights.")
                    scale = float(np.array([0x3b808081], dtype="<u4").view(F32)[0])
                    decoded = (raw.astype(np.float64) * scale).astype(F32)
                    if not np.array_equal(decoded.view("<u4"), weights.view("<u4")):
                        raise PackageError("Original normal weight bytes disagree with their exact Float32 decoding.")
            if any(stream.read(1) for stream in streams):
                raise PackageError("An original normal-transport stream has trailing values.")
        faces = primitive.get("faces")
        if faces is not None:
            total = 0
            with closing(package.open_stream(faces["sizes"], "Int32", 1, faces["faceCount"], "normal face sizes")) as stream:
                for start in range(0, faces["faceCount"], 4096):
                    values = _animation_normal_read(stream, np.dtype("<i4"), min(4096, faces["faceCount"] - start), 1)
                    if np.any(values < 3):
                        raise PackageError("Normal transport faces require at least three corners.")
                    total += int(values.sum(dtype=np.int64))
                if stream.read(1) or total != corners:
                    raise PackageError("Normal transport face sizes disagree with their corner domain.")
        declaration = faces["corners"] if faces is not None else primitive["indices"]
        with closing(package.open_stream(declaration, "Int32", 1, corners, "normal source corners")) as stream:
            for start in range(0, corners, 4096):
                values = _animation_normal_read(stream, np.dtype("<i4"), min(4096, corners - start), 1)
                if np.any(values < 0) or np.any(values >= count):
                    raise PackageError("Normal transport corners reference an absent original vertex.")
            if stream.read(1):
                raise PackageError("Normal transport corner stream has trailing values.")


def _animation_normal_module():
    """Import the sibling by its explicit script directory under Blender --python, without writing bytecode."""
    module = globals().get("_SKIN_NORMALS_MODULE")
    if module is None:
        import importlib.util
        sys.dont_write_bytecode = True
        path = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "skin_normals.py")
        spec = importlib.util.spec_from_file_location("_multitool_skin_normals", path)
        if spec is None or spec.loader is None:
            raise PackageError("The sibling native normal-transport module is unavailable.")
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        globals()["_SKIN_NORMALS_MODULE"] = module
    return module


def _animation_normal_write(ctx, mesh, primitive, corners, vertex_count, label):
    """Write original vertex slots in final corner order after reversal/filtering, independently of point welding."""
    module = _animation_normal_module()
    source = primitive["normalInfluences"]
    slots = source["influencesPerVertex"]
    for key, kind, prefix, native_type in (("joints", "Int32", module.JOINT_PREFIX, "INT"),
                                           ("weights", "Float32", module.WEIGHT_PREFIX, "FLOAT")):
        values = ctx.package.read_stream(source[key], kind, slots, vertex_count, label + " original normal " + key)
        values = values.reshape(vertex_count, slots)
        for slot in range(slots):
            name = prefix + str(slot)
            attribute = mesh.attributes.new(name, native_type, "CORNER")
            if attribute.name != name:
                raise PackageError("Blender did not retain the exact original normal-slot attribute name.")
            attribute.data.foreach_set("value", np.ascontiguousarray(values[corners, slot]))


def _animation_normal_install(obj, armature, names, primitive):
    """Read this instance's retained corner fields and append the tested native graph before later modifiers."""
    module = _animation_normal_module()
    slots, corners = primitive["normalInfluences"]["influencesPerVertex"], len(obj.data.loops)
    arrays = []
    for prefix, kind, dtype in ((module.JOINT_PREFIX, "INT", np.dtype("<i4")), (module.WEIGHT_PREFIX, "FLOAT", F32)):
        values = np.empty((corners, slots), dtype=dtype)
        scratch = np.empty(corners, dtype=dtype)
        for slot in range(slots):
            attribute = obj.data.attributes.get(prefix + str(slot))
            if attribute is None or attribute.domain != "CORNER" or attribute.data_type != kind or len(attribute.data) != corners:
                raise PackageError("A normal-transport instance lost its original corner-slot correspondence.")
            attribute.data.foreach_get("value", scratch)
            values[:, slot] = scratch
        arrays.append(values)
    try:
        module.install(obj, armature, names, arrays[0], arrays[1])
    except module.SkinNormalError as error:
        raise PackageError(str(error)) from error
