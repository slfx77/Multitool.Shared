# SPDX-License-Identifier: 0BSD
"""Blender API probe: the Blender API names each importer, preparation and sampling route uses.

Any Blender at or above MINIMUM_BLENDER is accepted. A route is refused only when the running Blender lacks an
RNA type, property, function or enum item listed for it below, and the refusal names every missing entry. The
probe reads class-level RNA descriptions only (bpy.types.<Struct>.bl_rna), so it creates no data block, object or
scene change and can run before any scene data exists.

Entry spellings:
  "Struct"                    the RNA type exists in bpy.types (node, socket, modifier and constraint types too)
  "Struct.property"           the type declares that property (bl_rna.properties)
  "Struct.property=ITEM"      that enum property offers the item (static items, no dynamic item callback)
  "Struct.function()"         the type declares that function (bl_rna.functions)

Every entry is used by the named route's code; the files are listed beside each route. The version and build of
the running Blender are reported by the importer summary and the saved-pose receipt, never used to admit it.
"""

import re

from .contract import MINIMUM_BLENDER


RUNTIME_API_ROUTES = {
    # Every package (import_model, armature_actions): layered actions (actions.py), meshes (mesh_geometry.py),
    # materials (materials.py, closures.py, surface.py, sampler_groups.py, display_blend.py, shader_graph.py),
    # skins and billboards (armatures.py, billboards.py, scene_nodes.py), images (images.py), depth bias
    # (scene_attachments.py).
    "ordinary": (
        "Action.slots", "Action.layers", "ActionLayer.strips", "ActionKeyframeStrip.channelbag()",
        "AnimData.action", "AnimData.action_slot", "AnimData.nla_tracks", "NlaStrip.action_slot",
        "FCurve.keyframe_points", "Keyframe.interpolation", "Keyframe.handle_left_type",
        "Keyframe.handle_right_type",
        "Mesh.attributes", "Mesh.color_attributes", "Mesh.uv_layers",
        "Object.matrix_parent_inverse", "Bone.inherit_scale",
        "Constraint.owner_space", "Constraint.target_space",
        "CopyTransformsConstraint.mix_mode", "CopyTransformsConstraint.remove_target_shear",
        "CopyLocationConstraint", "CopyRotationConstraint.mix_mode", "DampedTrackConstraint",
        "LockedTrackConstraint", "TrackToConstraint",
        "ArmatureModifier.use_deform_preserve_volume", "DisplaceModifier",
        "Material.surface_render_method", "Image.colorspace_settings", "Image.alpha_mode", "Image.pack()",
        "NodeTree.interface", "NodeTreeInterface.new_socket()", "ShaderNodeTree",
        "NodeGroupInput", "NodeGroupOutput", "NodeSocketColor", "NodeSocketFloat", "NodeSocketVector",
        "ShaderNodeAddShader", "ShaderNodeAttribute", "ShaderNodeBsdfPrincipled", "ShaderNodeBsdfTransparent",
        "ShaderNodeClamp", "ShaderNodeCombineColor", "ShaderNodeCombineXYZ", "ShaderNodeEmission",
        "ShaderNodeGroup", "ShaderNodeLayerWeight", "ShaderNodeMapping", "ShaderNodeMath", "ShaderNodeMix",
        "ShaderNodeMixShader", "ShaderNodeNewGeometry", "ShaderNodeNormalMap", "ShaderNodeOutputMaterial",
        "ShaderNodeSeparateColor", "ShaderNodeSeparateXYZ", "ShaderNodeTexImage", "ShaderNodeUVMap",
        "ShaderNodeValue", "ShaderNodeVectorMath", "ShaderNodeVertexColor",
    ),
    # Reflected-face winding graph (render_state.py), when the package declares reflectedFaces.
    "reflectedFaces": (
        "GeometryNodeTree", "NodesModifier.node_group", "NodeSocketGeometry", "NodeSocketBool",
        "GeometryNodeInputNormal", "GeometryNodeCaptureAttribute.capture_items",
        "GeometryNodeCaptureAttribute.domain", "GeometryNodeFlipFaces",
        "GeometryNodeSetMeshNormal.mode=FREE", "GeometryNodeSetMeshNormal.domain",
    ),
    # Node objects driven through animated matrix_parent_inverse and bones following them through Copy
    # Transforms (actions.py, armatures.py, hierarchy.py, stored_rest.py): native layouts and typed SRT tracks.
    "matrixControllers": (
        "Object.matrix_parent_inverse", "CopyTransformsConstraint.mix_mode",
        "CopyTransformsConstraint.remove_target_shear", "PoseBone.matrix_channel", "ID.evaluated_get()",
    ),
    # Editable pose-bone actions (armature_actions.py, direct_rig_native.py, direct_rig_hierarchy.py).
    "directActions": (
        "Action.slots", "ActionKeyframeStrip.channelbag()", "AnimData.action_slot",
        "PoseBone.rotation_mode", "PoseBone.rotation_quaternion", "Bone.inherit_scale",
        "Bone.use_inherit_rotation", "Bone.use_local_location", "Bone.use_connect", "Bone.bbone_segments",
        "Bone.matrix_local", "Keyframe.handle_left_type", "Keyframe.handle_right_type",
    ),
    # Saved forward normal transport (skin_normals.py), when a primitive declares normalInfluences.
    "normalTransport": (
        "Action.is_empty", "Action.is_action_layered", "Action.layers", "ActionLayer.strips",
        "ActionKeyframeStrip.channelbags", "AnimData.drivers", "AnimData.nla_tracks", "NlaStrip.action",
        "PoseBone.matrix_channel", "Bone.use_deform", "Bone.bbone_segments", "Armature.pose_position",
        "ArmatureModifier.use_vertex_groups", "ArmatureModifier.use_bone_envelopes",
        "ArmatureModifier.use_deform_preserve_volume", "GeometryNodeTree", "NodesModifier.node_group",
        "NodeTree.interface", "NodeTreeInterface.new_socket()", "NodeSocketGeometry", "NodeGroupInput",
        "NodeGroupOutput", "GeometryNodeInputNamedAttribute.data_type", "FunctionNodeCombineMatrix",
        "GeometryNodeIndexSwitch.data_type=MATRIX", "GeometryNodeIndexSwitch.index_switch_items",
        "FunctionNodeTransformDirection", "ShaderNodeVectorMath", "ShaderNodeMath",
        "GeometryNodeStoreNamedAttribute.data_type", "GeometryNodeStoreNamedAttribute.domain",
        "GeometryNodeSwitch.input_type", "GeometryNodeSetMeshNormal.mode=FREE",
        "GeometryNodeSetMeshNormal.domain", "Driver.variables", "DriverVariable.targets",
    ),
    # Static and direct rest measurement (prepare_armatures.py, direct_rig_native.py).
    "armaturePreparation": (
        "PoseBone.matrix_channel", "Bone.matrix_local", "Bone.inherit_scale", "Bone.use_connect",
        "Bone.bbone_segments", "Object.matrix_parent_inverse", "CopyTransformsConstraint.remove_target_shear",
        "ID.evaluated_get()",
    ),
    # Saved-pose sampling of the written file (sample_saved_pose.py).
    "savedPoseSampler": (
        "Action.is_empty", "Action.is_action_layered", "Action.layers", "Action.slots", "ActionLayer.strips",
        "ActionKeyframeStrip.channelbags", "AnimData.action", "AnimData.action_slot", "AnimData.nla_tracks",
        "AnimData.drivers", "NlaTrack.mute", "NlaStrip.action_slot", "Mesh.corner_normals", "Mesh.loops",
        "Mesh.attributes", "ID.evaluated_get()", "Object.to_mesh()", "Object.to_mesh_clear()",
        "Object.hide_viewport", "Collection.hide_viewport", "Modifier.show_viewport", "Scene.frame_set()",
        "RenderSettings.fps", "RenderSettings.fps_base", "RenderSettings.frame_map_old",
        "RenderSettings.frame_map_new",
    ),
}

_RUNTIME_API_BUILD_HASH = re.compile(r"[0-9A-Za-z]{1,64}")


def _runtime_api_lookup(collection, key):
    """Return a named member of a native or plain mapping collection, or None when it is absent."""
    try:
        return collection.get(key)
    except (AttributeError, KeyError, TypeError):
        return None


def _runtime_api_has(rna, member):
    """Whether an existing RNA description declares one property, enum item or function spelling."""
    if member.endswith("()"):
        return _runtime_api_lookup(rna.functions, member[:-2]) is not None
    name, _, item = member.partition("=")
    prop = _runtime_api_lookup(rna.properties, name)
    if prop is None:
        return False
    if not item:
        return True
    # Static items never call an optional dynamic item callback without an owning instance.
    items = getattr(prop, "enum_items_static", None)
    if items is None:
        items = getattr(prop, "enum_items", None)
    return items is not None and _runtime_api_lookup(items, item) is not None


def _runtime_api_missing(bpy, routes):
    """Return the entries of the named routes this Blender lacks, in listed order; a missing type is named once."""
    missing, absent_types, seen = [], set(), set()
    for route in routes:
        for entry in RUNTIME_API_ROUTES[route]:
            if entry in seen:
                continue
            seen.add(entry)
            struct, _, member = entry.partition(".")
            if struct in absent_types:
                continue
            rna = getattr(getattr(bpy.types, struct, None), "bl_rna", None)
            if rna is None:
                absent_types.add(struct)
                missing.append(struct)
            elif member and not _runtime_api_has(rna, member):
                missing.append(entry)
    return missing


def _runtime_api_build_hash(bpy):
    """The running build's bpy.app.build_hash as plain text, or "unknown" when it reports none or another shape."""
    build = getattr(bpy.app, "build_hash", b"")
    if isinstance(build, bytes):
        build = build.decode("ascii", errors="replace")
    return build if isinstance(build, str) and _RUNTIME_API_BUILD_HASH.fullmatch(build) else "unknown"


def _runtime_api_identity(bpy):
    """Return (version tuple, version text, build hash) of the running Blender, for reports only."""
    version = tuple(bpy.app.version)
    text = getattr(bpy.app, "version_string", None) or ".".join(str(part) for part in version)
    return version, text, _runtime_api_build_hash(bpy)


def _runtime_api_require(bpy, routes, error):
    """Refuse with ``error`` before any scene data when Blender is below the floor or lacks a route's API.

    Returns the running Blender's identity. A version at or above MINIMUM_BLENDER is never refused for itself.
    """
    version, text, build = _runtime_api_identity(bpy)
    if version < MINIMUM_BLENDER:
        raise error("Blender %d.%d.%d or newer is required; running %s (build %s). No scene data has been created."
                    % (MINIMUM_BLENDER + (text, build)))
    missing = _runtime_api_missing(bpy, routes)
    if missing:
        raise error("Blender %s (build %s) lacks the Blender API this export uses: %s. No scene data has been "
                    "created." % (text, build, ", ".join(missing)))
    return version, text, build
