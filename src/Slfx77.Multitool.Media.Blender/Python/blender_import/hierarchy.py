# SPDX-License-Identifier: 0BSD
"""Hierarchy for the Multitool Blender importer."""

import math
import numpy as np

from .animation_values import _animation_integer, _animation_matrix
from .contract import ANIMATION_MAXIMUM_KEYS, F32, PackageError, _construction_version, _evaluation_version
from .scene_nodes import _camera_facing


# Node world rows an explicit matrix-controller layout carries before the writer samples its saved file: reason ->
# outcome. Each states no observed error; the writer's own report receives the sampled measurement after the save.
def _animation_hierarchy_bounds(manifest, sampled_allowed=False):
    """Require uniquely indexed complete node bounds without selecting a local execution layout.

    An explicit layout (sampled_allowed) may instead carry, for every node at once, the rows the writer packages
    before it samples the saved file; proof bounds and those rows never mix.
    """
    declared = [row for row in manifest.get("fidelity") or []
                if row.get("featureId") == "transform/world-composition"]
    if not declared:
        return False
    # The world rows the writer packages before it samples the saved file, pending its sample or not measured
    # (Metadata); kept local so the function is self-contained for the importer's source harness.
    sampled_world_rows = {"native-world-composition-sample-pending": "Degraded",
                          "native-world-composition-unmeasured": "Metadata"}
    sampled = sampled_allowed and all(row.get("reasonCode") in sampled_world_rows for row in declared)
    # Unsupported plan rows are inspectable metadata, never authority for the new layout.
    if not sampled and not any(row.get("reasonCode") == "node-world-composition-bounded" for row in declared):
        return False
    nodes = manifest.get("nodes") or []
    if not nodes or any(node.get("worldComposition") not in (None, "Standard", "Granny1Pc53") for node in nodes):
        raise PackageError("A bounded native hierarchy requires known source node policies.")
    rows = {}
    for row in declared:
        target = row.get("target") or {}
        index = target.get("index")
        if target.get("kind") != "Node" or type(index) is not int or not 0 <= index < len(nodes) or index in rows:
            raise PackageError("A bounded native hierarchy requires unique original node identities.")
        if sampled:
            if (row.get("pending") is not False or row.get("outcome") != sampled_world_rows[row["reasonCode"]]
                    or row.get("observedError") is not None or row.get("maximumError") is not None):
                raise PackageError("A node world row before its saved-file sample cannot claim a measurement or bound.")
            rows[index] = row
            continue
        maximum, observed = row.get("maximumError"), row.get("observedError")
        if (row.get("pending") or row.get("outcome") != "Approximated"
                or row.get("reasonCode") != "node-world-composition-bounded"
                or row.get("boundsUnit") != "matrix-component"
                or type(maximum) not in (int, float) or not math.isfinite(maximum) or maximum < 0
                or type(observed) not in (int, float) or not math.isfinite(observed) or not 0 <= observed <= maximum):
            raise PackageError("A bounded native hierarchy requires complete finite node bounds.")
        rows[index] = row
    if len(rows) != len(nodes):
        raise PackageError("A bounded native hierarchy requires a report for every original node.")
    for node in nodes:
        if node.get("billboard") is not None or _camera_facing(node):
            raise PackageError("A bounded native hierarchy cannot substitute camera-facing transforms.")
    return True


def _animation_granny2_rest(source):
    """Validate a fixed-size source-only frame without executing or reconstructing its original native arithmetic."""
    fields = {"version", "policy", "execution", "matrixConvention", "scalarEncoding", "components", "precision", "frameBits"}
    if (not isinstance(source, dict) or set(source) != fields or type(source.get("version")) is not int
            or source["version"] != 1 or source.get("policy") != "GRANNY2_2_4_0_10_NATIVE_FRAME"
            or source.get("execution") != "sourceMetadataOnly" or source.get("matrixConvention") != "RowVector"
            or source.get("scalarEncoding") != "Float32Int32Bits" or source.get("precision") not in ("Pc24", "Pc53")
            or type(source.get("components")) is not int or not 0 <= source["components"] <= 7):
        raise PackageError("Raw Granny 2 rest metadata requires its exact source-frame schema and arithmetic declarations.")
    bits = source["frameBits"]
    if (not isinstance(bits, list) or len(bits) != 16 or any(type(value) is not int
            or not -(2 ** 31) <= value < 2 ** 31 or (value & 0x7f800000) == 0x7f800000 for value in bits)):
        raise PackageError("Raw Granny 2 rest metadata requires sixteen unchanged finite Float32 component encodings.")


def _animation_rigid_skin_binding(manifest, index, node):
    """Validate rigid palette provenance against its already lowered direct rest, without changing source metadata."""
    binding = node["rigidSkinBinding"]
    if not isinstance(binding, dict) or set(binding) != {"skinIndex", "jointIndex"}:
        raise PackageError("A rigid skin binding requires exactly its original skinIndex and jointIndex.")
    if (node.get("directMatrix") is not True or node.get("trs") is not None or node.get("skin") is not None
            or node.get("worldComposition") not in (None, "Standard") or "granny2Transform" in node):
        raise PackageError("A rigid skin binding requires an unskinned standard direct-matrix mesh node without TRS or native rest metadata.")
    mesh_index = _animation_integer(node.get("mesh"), "rigid skin binding mesh")
    meshes = manifest.get("meshes")
    if (not isinstance(meshes, list) and not getattr(meshes, "_package_rows", False)) or mesh_index >= len(meshes) or not isinstance(meshes[mesh_index], dict):
        raise PackageError("A rigid skin binding requires its original mesh.")
    skin_index = _animation_integer(binding["skinIndex"], "rigid skin binding skinIndex")
    joint_index = _animation_integer(binding["jointIndex"], "rigid skin binding jointIndex")
    skins = manifest.get("skins")
    if not isinstance(skins, list) or skin_index >= len(skins) or not isinstance(skins[skin_index], dict):
        raise PackageError("A rigid skin binding names an absent original skin.")
    skin = skins[skin_index]
    joints = skin.get("joints")
    if not isinstance(joints, list) or not 1 <= len(joints) <= 65_536 or joint_index >= len(joints):
        raise PackageError("A rigid skin binding names an absent original palette joint.")
    joint_node = _animation_integer(joints[joint_index], "rigid skin binding joint node")
    parent = _animation_integer(node.get("parent"), "rigid skin binding immediate parent")
    if joint_node >= len(manifest["nodes"]) or joint_node == index or parent != joint_node:
        raise PackageError("A rigid skin binding must remain the immediate child of its exact original palette joint.")
    mode = skin.get("bindMode", "InverseBind")
    if mode == "JointLocalIdentity":
        # Retained inverse binds do not participate in this binding mode. Existing palette validation still applies.
        expected = np.eye(4)
    elif mode == "InverseBind":
        binds = skin.get("inverseBinds")
        if not isinstance(binds, list) or len(binds) != len(joints):
            raise PackageError("A rigid skin binding requires the matching original inverse-bind palette.")
        expected = _animation_matrix(binds[joint_index], "rigid skin binding inverse bind")
    else:
        raise PackageError("A rigid skin binding has an unsupported bind interpretation.")
    actual = _animation_matrix(node.get("localMatrix"), "rigid skin binding direct rest")
    if actual.astype(F32).tobytes() != expected.astype(F32).tobytes():
        raise PackageError("A rigid skin binding direct rest must preserve its selected Float32 inverse bind or identity.")


def _animation_native_layout(manifest):
    """Validate explicit original-node matrix selection in versions thirteen through seventeen before scene mutation."""
    nodes = manifest.get("nodes") or []
    explicit = _construction_version(manifest) in (13, 14, 15, 16, 17)
    if not explicit:
        if any("directMatrix" in node or "granny2Transform" in node or "rigidSkinBinding" in node for node in nodes):
            raise PackageError("Explicit node matrix layouts require package version 13 through 17.")
        return frozenset()
    if (_evaluation_version(manifest) != 4 or not isinstance(nodes, list) or not 0 < len(nodes) <= 65_536
            or any(not isinstance(node, dict) for node in nodes)):
        raise PackageError("An explicit native layout requires evaluationVersion 4 and at most 65,536 nodes.")
    fidelity = manifest.get("fidelity") or []
    if (not isinstance(fidelity, list) and not getattr(fidelity, "_package_rows", False)) or len(fidelity) > 65_536 or any(not isinstance(row, dict) for row in fidelity):
        raise PackageError("Explicit native hierarchy evidence exceeds its bounded row domain.")
    if any(not isinstance(row.get("target"), dict) for row in fidelity
           if row.get("featureId") == "transform/world-composition"):
        raise PackageError("Explicit native hierarchy bounds require original node targets.")
    selected = set()
    for index, node in enumerate(nodes):
        if "rigidSkinBinding" in node:
            _animation_rigid_skin_binding(manifest, index, node)
        if "granny2Transform" in node:
            _animation_granny2_rest(node["granny2Transform"])
        if "directMatrix" in node:
            if node["directMatrix"] is not True:
                raise PackageError("A directMatrix declaration must be exactly true or absent.")
            selected.add(index)
        if (node.get("trs") is None or node.get("worldComposition") not in (None, "Standard")
                or "granny2Transform" in node) and index not in selected:
            raise PackageError("Every matrix-only or native-policy node requires an explicit directMatrix declaration.")
    if not selected or not _animation_hierarchy_bounds(manifest, sampled_allowed=True):
        raise PackageError("An explicit native layout requires selected nodes and complete hierarchy bounds.")
    visits = len(nodes)
    entries = manifest.get("animations") or []
    if not isinstance(entries, list) or len(entries) > ANIMATION_MAXIMUM_KEYS:
        raise PackageError("Explicit native layout clips exceed their bounded domain.")
    for clip in entries:
        if not isinstance(clip, dict):
            raise PackageError("An animation clip must be an object.")
        channels = clip.get("channels") or []
        if not isinstance(channels, list):
            raise PackageError("Animation channels must be an array.")
        visits += 1 + len(channels)
        if visits > ANIMATION_MAXIMUM_KEYS:
            raise PackageError("Explicit native layout exceeds 1,048,576 node, clip and channel visits.")
        for channel in channels:
            if not isinstance(channel, dict):
                raise PackageError("An animation channel must be an object.")
            prop = channel.get("property")
            if prop not in ("LocalMatrix", "Translation", "Rotation", "Scale", "EulerRotation", "PostTransform"):
                continue
            index = channel.get("node")
            if type(index) is not int or not 0 <= index < len(nodes):
                raise PackageError("A transform channel requires an exact original node index.")
            if "rigidSkinBinding" in nodes[index]:
                raise PackageError("A rigid skin binding cannot execute a transform channel on its bound node.")
            if (prop == "LocalMatrix") != (index in selected):
                raise PackageError("A direct matrix node cannot execute component, Euler or basis channels; every LocalMatrix target must be selected.")
    return frozenset(selected)


def _animation_native_hierarchy(manifest):
    """Preserve the legacy all-node matrix layout; versions thirteen through seventeen choose each node explicitly."""
    if _construction_version(manifest) in (13, 14, 15, 16, 17):
        _animation_native_layout(manifest)
        return False
    if not _animation_hierarchy_bounds(manifest):
        return False
    for clip in manifest.get("animations") or []:
        for channel in clip.get("channels") or []:
            if channel.get("property") in ("Translation", "Rotation", "Scale", "EulerRotation", "PostTransform"):
                raise PackageError("A bounded native hierarchy cannot execute component, Euler or basis transforms.")
    return True


def _static_native_hierarchy(manifest):
    """Admit empty direct-matrix payloads only with explicit source policies and complete bounded node reports."""
    if _construction_version(manifest) in (13, 14, 15, 16, 17):
        return not manifest.get("animations") and bool(_animation_native_layout(manifest))
    if manifest.get("animations") or (_construction_version(manifest) != 12 and manifest.get("animationCount", 0) != 0):
        return False
    nodes = manifest.get("nodes") or []
    if not any(node.get("worldComposition") == "Granny1Pc53" for node in nodes):
        return False
    try:
        return _animation_native_hierarchy(manifest)
    except PackageError:
        return False
