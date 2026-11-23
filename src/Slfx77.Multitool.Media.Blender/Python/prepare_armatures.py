# SPDX-License-Identifier: 0BSD
"""Measure static native armature storage without producing or admitting an exported scene."""

import hashlib
import json
import sys
from pathlib import Path
from types import SimpleNamespace

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import bpy
import numpy as np
from mathutils import Matrix, Vector
import import_model as model
import direct_rig_native

MAXIMUM_BYTES = 64 * 1024 * 1024
MAXIMUM_ITEMS = 65536


def _object(pairs):
    """Reject repeated properties before any scene mutation or source identity is interpreted."""
    result = {}
    for key, value in pairs:
        if key in result:
            raise model.PackageError("A static preparation property is repeated: %s." % key)
        result[key] = value
    return result


def _index(value, count, label):
    """Require an original nonnegative integer identity inside its declared source domain."""
    if isinstance(value, bool) or not isinstance(value, int) or not 0 <= value < count:
        raise model.PackageError("Invalid static preparation %s." % label)
    return value


def _validate(request):
    """Bound complete input, validate parent topology and preserve exact original skin/slot identities."""
    if not isinstance(request, dict) or type(request.get("version")) is not int or request["version"] not in (1, 2, 3):
        raise model.PackageError("Unknown armature preparation request version.")
    scale = model._animation_number(request.get("rootScale"), "static preparation root scale")
    if scale <= 0:
        raise model.PackageError("Static preparation requires a finite positive root scale.")
    model._armature_static_root(request.get("rootMatrix"), "static preparation root matrix")
    nodes, skins = request.get("nodes"), request.get("skins")
    if not isinstance(nodes, list) or not 1 <= len(nodes) <= MAXIMUM_ITEMS:
        raise model.PackageError("Static preparation node count is outside its bounded domain.")
    if not isinstance(skins, list) or not 1 <= len(skins) <= MAXIMUM_ITEMS:
        raise model.PackageError("Static preparation skin count is outside its bounded domain.")
    for node in nodes:
        if not isinstance(node, dict) or (node.get("name") is not None and not isinstance(node["name"], str)):
            raise model.PackageError("Invalid static preparation node.")
        if node.get("parent") is not None:
            _index(node["parent"], len(nodes), "node parent")
        if request["version"] == 2:
            _validate_local(node)
    # Each edge is visited once across the complete forest, including unused nodes.
    done = set()
    for node_index in range(len(nodes)):
        path = set()
        while node_index is not None and node_index not in done:
            if node_index in path:
                raise model.PackageError("Static preparation node parents contain a cycle.")
            path.add(node_index)
            node_index = nodes[node_index].get("parent")
        done.update(path)
    total = 0
    for index, skin in enumerate(skins):
        if not isinstance(skin, dict) or type(skin.get("skinIndex")) is not int or skin["skinIndex"] != index:
            raise model.PackageError("Static preparation skins must retain original order.")
        if not isinstance(skin.get("name"), str):
            raise model.PackageError("Static preparation requires a skin name.")
        joints = skin.get("joints")
        if not isinstance(joints, list) or not 1 <= len(joints) <= MAXIMUM_ITEMS:
            raise model.PackageError("Static preparation requires a bounded complete joint palette.")
        for joint in joints:
            _index(joint, len(nodes), "joint")
        if len(set(joints)) != len(joints):
            raise model.PackageError("Static preparation joints are repeated.")
        total += len(joints)
        if total > MAXIMUM_ITEMS:
            raise model.PackageError("Static preparation exceeds its aggregate joint allowance.")
        mode, binds = skin.get("bindMode"), skin.get("inverseBinds")
        if mode not in ("InverseBind", "JointLocalIdentity") or not isinstance(binds, list):
            raise model.PackageError("Invalid static preparation bind mode.")
        if request["version"] == 3 and mode != "InverseBind":
            raise model.PackageError("Direct pose bones require an original inverse-bind palette.")
        if len(binds) != len(joints) and not (mode == "JointLocalIdentity" and len(binds) == 0):
            raise model.PackageError("Static preparation inverse binds are incomplete.")
        for bind in binds:
            matrix = model._animation_matrix(bind, "static inverse bind")
            if mode == "JointLocalIdentity" and not np.array_equal(matrix, np.eye(4)):
                raise model.PackageError("Joint-local identity binds must retain exact identity.")
    return nodes, skins, scale


def _validate_local(node):
    """Require exact source storage and explicit execution selection before constructing production nodes."""
    model._armature_static_root(node.get("localMatrix"), "static preparation node matrix")
    if type(node.get("directMatrix")) is not bool or "trs" not in node:
        raise model.PackageError("Static preparation requires an explicit node layout and TRS declaration.")
    trs = node["trs"]
    if trs is None:
        if not node["directMatrix"]:
            raise model.PackageError("A component-layout preparation node requires authored TRS.")
        return
    if not isinstance(trs, dict):
        raise model.PackageError("Static preparation node TRS must be an object or null.")
    for name, count in (("translation", 3), ("rotation", 4), ("scale", 3)):
        values = trs.get(name)
        if not isinstance(values, list) or len(values) != count:
            raise model.PackageError("Static preparation requires complete authored TRS components.")
        for value in values:
            value = model._armature_static_number(value, "static preparation TRS component")
            if abs(value) > float(np.finfo(np.float32).max) or float(np.float32(value)) != value:
                raise model.PackageError("Static preparation TRS components require exact Float32 storage.")


def _parents(nodes, joints):
    """Resolve nearest palette ancestors once per traversed source node, without recursion."""
    positions = {node: index for index, node in enumerate(joints)}
    nearest = dict(positions)
    result = []
    for joint in joints:
        node = nodes[joint].get("parent")
        path = []
        while node is not None and node not in nearest:
            path.append(node)
            node = nodes[node].get("parent")
        parent = nearest.get(node)
        for visited in path:
            nearest[visited] = parent
        result.append(parent)
    return result


def _lanes(matrix):
    """Return exact stored Float32 values in the host's row-vector matrix order."""
    return [float(matrix[row][column]) for column in range(4) for row in range(4)]


def prepare(request):
    """Use production bone/helper construction and retire each completed skin's native objects."""
    nodes, skins, scale = _validate(request)
    if tuple(bpy.app.version) != (5, 1, 1):
        raise model.PackageError("Static armature preparation currently requires Blender 5.1.1.")
    model._require_granny_srt_runtime({"packageVersion": 16})
    model._clear_scene()
    try:
        root = model._make_root({"root": {"matrix": request["rootMatrix"], "scale": scale}})
        bpy.context.view_layer.update()
        evaluated = root.evaluated_get(bpy.context.evaluated_depsgraph_get()).matrix_world
        evaluated_root = model._armature_static_root(_lanes(evaluated))
        if request["version"] == 3:
            return _prepare_direct(nodes, skins, scale, root, evaluated_root)
        if request["version"] == 2:
            return _prepare_channels(nodes, skins, scale, evaluated_root, root)
        return _prepare_skins(nodes, skins, scale, evaluated_root)
    finally:
        model._clear_scene()


def _direct_edit_bones(binds, parents, default_length):
    """Orient bone Y toward a child, preserving bind roll and using chain lengths in source units."""
    rests = []
    for bind in binds:
        try:
            pose = np.linalg.inv(bind)
        except np.linalg.LinAlgError as error:
            raise model.PackageError("A direct pose bone has a singular inverse bind.") from error
        if not np.all(np.isfinite(pose)) or np.max(np.abs(pose)) >= np.finfo(np.float32).max / 16:
            raise model.PackageError("A direct pose bone bind does not fit Blender storage.")
        rests.append(model._to_matrix(model._rigid_part(pose)))
    children = [[] for _ in rests]
    spans = []
    for joint, parent in enumerate(parents):
        if parent is not None:
            span = rests[joint].translation - rests[parent].translation
            if span.length > 0:
                spans.append(span.length)
                children[parent].append(span)
    typical = float(np.median(spans)) if spans else default_length
    lengths = []
    requested = []
    for index, rest in enumerate(rests):
        head = rest.translation
        rotation = rest.to_quaternion()
        axis = rotation @ Vector((0, 1, 0))
        candidates = [span for span in children[index] if span.length > typical * 0.02]
        if candidates:
            direction = max(candidates, key=lambda span: axis.dot(span.normalized()))
            length = direction.length
        else:
            parent = parents[index]
            direction = head - rests[parent].translation if parent is not None else axis
            length = min(typical * 0.65, max(typical * 0.15, direction.length * 0.45))
        if direction.length > 0:
            rotation = axis.rotation_difference(direction.normalized()) @ rotation
        matrix = rotation.to_matrix().to_4x4()
        matrix.translation = head
        requested.append(model._from_matrix(matrix))
        lengths.append(float(np.float32(length)))
    return requested, lengths


def _prepare_direct(nodes, skins, scale, root, evaluated_root):
    """Measure the finalized FULL-inheritance native edit bones used by direct Action reconstruction."""
    result = []
    ctx = SimpleNamespace(manifest={"nodes": nodes})
    for skin in skins:
        joints = skin["joints"]
        parents = _parents(nodes, joints)
        binds = [model._animation_matrix(value, "direct bone inverse bind") for value in skin["inverseBinds"]]
        default_length = model.BONE_DISPLAY_METERS / scale
        requested, lengths = _direct_edit_bones(binds, parents, default_length)
        names = model._bone_names(ctx, joints)
        obj, names = model._create_armature_rest(skin["name"], names, parents, requested, default_length,
                                                root, False, lengths)
        data = obj.data
        try:
            bones = [data.bones[name] for name in names]
            for joint, bone in enumerate(bones):
                parent = parents[joint]
                if bone.inherit_scale != "FULL" or bone.parent != (None if parent is None else bones[parent]):
                    raise model.PackageError("Blender changed a direct pose bone's requested hierarchy.")
            result.append({"skinIndex": skin["skinIndex"], "joints": joints, "parents": parents,
                           "requested": [_lanes(value) for value in requested],
                           "stored": [_lanes(bone.matrix_local) for bone in bones],
                           "lengths": lengths, "evaluatedRoot": list(evaluated_root),
                           "nativeParenting": direct_rig_native.capture(model, bones)})
        finally:
            bpy.data.objects.remove(obj, do_unlink=True)
            bpy.data.armatures.remove(data)
    return result


def _prepare_channels(nodes, skins, scale, evaluated_root, root):
    """Measure the evaluated production REST graph, before any action or frame-zero clip is installed."""
    source_nodes = [{key: node.get(key) for key in ("name", "parent", "localMatrix", "trs")}
                    for node in nodes]
    source_skins = [{key: skin[key] for key in ("name", "joints", "bindMode", "inverseBinds")}
                    for skin in skins]
    manifest = {"packageVersion": 13, "evaluationVersion": 4, "nodes": source_nodes, "skins": source_skins,
                "root": {"scale": scale}}
    ctx = model._BuildContext(manifest, None, None)
    ctx.root = root
    ctx.direct_matrix_nodes = frozenset(index for index, node in enumerate(nodes) if node["directMatrix"])
    ctx.native_hierarchy = False
    model._make_objects(ctx)
    model._make_armatures(ctx)
    bpy.context.view_layer.update()
    graph = bpy.context.evaluated_depsgraph_get()
    result = []
    for skin_index, skin in enumerate(skins):
        obj, names = ctx.armatures[skin_index]
        evaluated = obj.evaluated_get(graph)
        row = {"skinIndex": skin_index, "joints": list(skin["joints"]), "rest": [], "helper": [],
               "evaluatedRoot": list(evaluated_root), "restChannels": []}
        for name in names:
            row["rest"].append(_lanes(obj.data.bones[name].matrix_local))
            target = obj.pose.bones[name].constraints["mt_joint"].target
            row["helper"].append(_lanes(target.matrix_parent_inverse))
            row["restChannels"].append(model._armature_static_channel(
                _lanes(evaluated.pose.bones[name].matrix_channel)))
        result.append(row)
    return result


def _prepare_skins(nodes, skins, scale, evaluated_root):
    """Retain the original local bone/helper construction alongside the measured production root."""
    length = model.BONE_DISPLAY_METERS / max(scale, 1e-30)
    result = []
    for skin in skins:
        joints = skin["joints"]
        binds = ([np.eye(4) for _ in joints] if skin["bindMode"] == "JointLocalIdentity" else
                 [model._animation_matrix(value, "static inverse bind") for value in skin["inverseBinds"]])
        rests = [model._animation_skin_rest(bind) for bind in binds]
        names = model._bone_names(SimpleNamespace(manifest={"nodes": nodes}), joints)
        obj, names = model._create_armature_rest(skin.get("name") or "static skin", names,
                                                _parents(nodes, joints), rests, length, None, True)
        data = obj.data
        row = {"skinIndex": skin["skinIndex"], "joints": joints, "rest": [], "helper": [],
               "evaluatedRoot": list(evaluated_root)}
        try:
            for index, name in enumerate(names):
                stored_rest = data.bones[name].matrix_local
                helper = model._animation_skin_helper(binds[index], model._from_matrix(stored_rest))
                target = model._create_armature_helper(name, None, Matrix.Identity(4), helper, length)
                try:
                    row["rest"].append(_lanes(stored_rest))
                    row["helper"].append(_lanes(target.matrix_parent_inverse))
                finally:
                    bpy.data.objects.remove(target, do_unlink=True)
        finally:
            bpy.data.objects.remove(obj, do_unlink=True)
            bpy.data.armatures.remove(data)
        result.append(row)
    return result


def main():
    """Read one bounded request and write one hash-associated receipt; no blend file is produced."""
    arguments = sys.argv[sys.argv.index("--") + 1:]
    if len(arguments) != 2:
        raise model.PackageError("Static preparation requires request and receipt paths.")
    with open(arguments[0], "rb") as stream:
        raw = stream.read(MAXIMUM_BYTES + 1)
    if len(raw) > MAXIMUM_BYTES:
        raise model.PackageError("Static preparation request exceeds its byte allowance.")
    request = json.loads(raw, object_pairs_hook=_object)
    skins = prepare(request)
    response = {"version": request["version"], "requestHash": hashlib.sha256(raw).hexdigest(),
                "blenderVersion": list(bpy.app.version), "skins": skins}
    encoded = json.dumps(response, allow_nan=False, separators=(",", ":")).encode("utf-8")
    if len(encoded) > MAXIMUM_BYTES:
        raise model.PackageError("Static preparation receipt exceeds its byte allowance.")
    with open(arguments[1], "xb") as stream:
        stream.write(encoded)


if __name__ == "__main__":
    main()
