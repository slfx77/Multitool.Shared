# SPDX-License-Identifier: 0BSD
"""Build a .blend file from a Multitool Blender package (v2 static, v3 bind projection, v4 numeric animation).

Provenance
----------
Generic sections of this file were moved from NeversoftMultitool
``src/NeversoftMultitool/BlenderExporter/import_package.py`` at commit
``83b7ec3d`` (LF-normalized SHA-256
``5bfb95d7db101610f506949e6c7e6b9f24e87bf36ce861fe3023447a8125ae50``),
authored by the repository owner and relicensed under 0BSD; see NOTICE.md
for the donor table. Moved ranges (NMT line numbers at that commit):
1-63 constants, 119-122 scene clear, 295-318 setters, 377-402 node helpers,
1388-1500 per-axis wrap sampler group, 1729-1734 enabled-socket lookup,
1977-2021 RGBA constants and mixes, 2155-2176 math helpers, 2246-2270
FLOAT_COLOR corners, 2273-2290 and 2513-2523 matrix transposes, 2729-2760
rigid-bind gate, 2763-2882 armature building, 3186-3192 float buffers,
3602-3619 scene view transform. Native animation uses the donor's slotted
action/channelbag and fake-user/muted-NLA pattern, rewritten for exact
document node/clip identities and strict failure handling. Everything else
here is a rewrite against the Multitool ModelDocument
package contract. No platform recipe (PSX, PS2, PSP, RenderWare) was moved
and no Blender source is copied; only the bpy API is used.

Command line
------------
``blender --background --factory-startup --python-exit-code 1
--python import_model.py -- --package <zip> --output <staged .blend>``

Exit codes: 0 after the .blend is saved; 2 for a Blender older than 5.0 or
a malformed command line (checked before any bpy data call); 1 for a
package that violates this contract (one ``import_model:`` line on stderr)
or any other failure (Blender's ``--python-exit-code 1``). One compact JSON
summary line is written to stdout on success; progress goes to stderr.
The package contract is documented in docs/blender-import-package.md.
"""

import os
import sys
import tempfile
import bpy

# Blender executes --python scripts outside the ordinary module search path.
sys.dont_write_bytecode = True
_script_directory = os.path.dirname(os.path.abspath(__file__))
if _script_directory not in sys.path:
    sys.path.insert(0, _script_directory)

from blender_import.actions import (
    _animation_action, _animation_driver, _animation_fcurve, _animation_material_actions,
    _animation_morph_owners, _animation_parent_inverse_rest, _animation_rest_curve, _animation_stash,
    _animation_visibility_owners, _animation_visibility_rest, _make_animations,
)
from blender_import.animation_keys import (
    _animation_coordinates, _animation_morph_defaults, _animation_polynomial_rotation, _animation_stream,
)
from blender_import.animation_preparation import _animation_prepare
from blender_import.animation_sources import (
    _animation_sources_equal, _animation_sources_json_bytes, _animation_sources_json_values,
    _animation_sources_original_json, _animation_sources_string_bytes, _animation_sources_validate,
)
from blender_import.animation_targets import (
    _animation_changes_basis, _animation_channel_target, _animation_declared_channels,
    _animation_owner_reserve, _animation_parents, _animation_presentation_check,
    _animation_presentation_qualification, _specular_reaches_output,
)
from blender_import.animation_values import (
    _animation_integer, _animation_matrix, _animation_number, _animation_rest_trs, _animation_skin_helper,
    _animation_skin_rest,
)
from blender_import.armatures import (
    _bind_skin, _create_armature_helper, _create_armature_rest, _make_armature, _make_armatures,
    _write_weights,
)
from blender_import.billboards import (
    _apply_billboards, _axis, _billboard_target, _constraint, _facing_gate_driver, _facing_helper,
    _facing_insert, _facing_lever, _facing_transform_variable, _legacy_billboard_constraints, _track_axis,
    _typed_billboard_constraints, _typed_facing_constraints, _typed_facing_kind,
)
from blender_import.bind_pose import (
    SKIN_BIND_MODES, _bone_names, _joint_parent, _projection_fidelity_row, _projection_matrix,
    _projection_number, _projection_source_worlds, _read_bind_projection, _skin_joint_plan,
)
from blender_import.bind_projection import (
    _measure_bind_projection, _projection_expected_positions, _projection_read_batch,
    _projection_residual, _projection_vertex_batches, _verify_bind_projections,
)
from blender_import.closures import (
    _add_closures, _alpha_test_closure, _blend_closure, _compare, _emission_closure, _float32_neighbors,
    _mix_closures, _poly_rgb, _principled_closure, _set_if_exposed, _transparent_closure,
    _uniform_source_scale,
)
from blender_import.collections import (
    _enclosing_set, _layer_visibility, _make_layer_collections, _nearest_membership,
)
from blender_import.contract import (
    ANIMATION_COLOR_PROPERTIES, ANIMATION_FPS, ANIMATION_LAYER_PROPERTIES, ANIMATION_MAXIMUM_BYTES,
    ANIMATION_MAXIMUM_FRAME, ANIMATION_MAXIMUM_KEYS, ANIMATION_MAXIMUM_QUATERNION_PROOF_DEPTH,
    ANIMATION_MAXIMUM_QUATERNION_PROOF_NODES, ANIMATION_NORMAL_MAXIMUM_BYTES,
    ANIMATION_NORMAL_MAXIMUM_JOINTS, ANIMATION_NORMAL_MAXIMUM_VISITS, ANIMATION_PROPERTY_KINDS,
    ANIMATION_SOURCE_MAXIMUM_BYTES, ANIMATION_SOURCE_MAXIMUM_DEPTH,
    ANIMATION_SOURCE_MAXIMUM_METADATA_BYTES, ANIMATION_SOURCE_MAXIMUM_VISITS, AnimationMetadataJson,
    BIND_PROJECTION_BATCH_BYTES, BIND_PROJECTION_BATCH_VERTICES, BIND_PROJECTION_MAXIMUM_JOINTS,
    BIND_PROJECTION_PACKAGE_VERSION, BIND_PROJECTION_TOLERANCE, BONE_DISPLAY_METERS,
    CUSTOM_NORMAL_ATTRIBUTE, DEPTH_BIAS_OFFSET_METERS, F32, I32, MINIMUM_BLENDER, PACKAGE_VERSION,
    PackageError, RIGID_BIND_TOLERANCE, RawJson, SOURCE_CARRIER_CHUNK_BYTES, SOURCE_CARRIER_MAXIMUM_BYTES,
    SOURCE_CARRIER_MAXIMUM_CHUNKS, SOURCE_CARRIER_MAXIMUM_ENTRIES, SOURCE_CARRIER_MAXIMUM_JSON_BYTES,
    SOURCE_CARRIER_SCHEMA, SOURCE_NORMAL_ATTRIBUTE, SOURCE_TANGENT_ATTRIBUTE, UV_LAYER_LIMIT,
    VERTEX_COLOR_LAYER, V_FLIP_CONTAINERS, _construction_version, _evaluation_version,
)
from blender_import.display_blend import (
    _clamp_range_f, _display_blend_closure, _display_blend_route, _display_color, _display_fit_channel,
    _display_lit_factors, _display_number, _display_record, _div_f, _nonzero, _poly_f, _pow_f,
    _scaled_closure, _separate_color, _srgb_decode_f, _srgb_encode_f, _value_node,
)
from blender_import.hierarchy import (
    _animation_granny2_rest, _animation_hierarchy_bounds, _animation_native_hierarchy,
    _animation_native_layout, _animation_rigid_skin_binding, _static_native_hierarchy,
)
from blender_import.images import (
    COLOR_ROLES, _image_alpha_mode, _image_color_space, _image_variant, _load_image_variant, _load_images,
    _material_layers, _validate_image_buffer,
)
from blender_import.manifest_json import _FAST_MEMBERS, _RAW_MEMBERS, _WHITESPACE, _parse_manifest_text
from blender_import.material_channels import (
    _animation_material_default, _clearcoat_declared, _clearcoat_layer_projection, _clearcoat_limitation,
    _ordinary_transmission_limitation, _source_transmission_declared, _transmission_layer_projection,
)
from blender_import.materials import _build_material, _make_materials, _material_blend, _material_surface
from blender_import.mesh_geometry import (
    ATTRIBUTE_COMPONENT_TYPES, ATTRIBUTE_DOMAINS, NORMAL_MODES, PRIMITIVE_PURPOSES, _PrimitiveGeometry,
    _activate_primary_color, _attribute_elements, _attribute_layout, _build_primitive_mesh,
    _faces_without_repeated_vertices, _make_meshes, _read_topology, _reversed_corner_order,
    _set_face_sizes, _weld, _write_attributes, _write_colors, _write_normals, _write_tangents,
    _write_uv_sets,
)
from blender_import.metadata import (
    ELEMENT_KINDS, _apply_document_metadata, _attach_native_states, _native_owners, _summary,
)
from blender_import.package import Package, _stream_path
from blender_import.render_state import (
    COLOR_ENCODINGS, _BLEND_SIGNS, _apply_reflected_faces, _blend_component, _compile_blend_state,
    _culling, _has_depth_bias, _material_variant_keys, _matrix_determinant_variables, _never_drawn,
    _portable_blend_terms, _reflected_face_group, _reflected_face_modifier, _reflection_rule,
    _vertex_color_key,
)
from blender_import.runtime import _parse_arguments, _require_blender_version, _require_granny_srt_runtime
from blender_import.sampler_groups import (
    _apply_group, _binding_uv_set, _channel_function_group, _flip_v, _new_rgba_mix, _sample_binding,
    _sampler_settings, _srgb_curve_group, _srgb_decode_channel, _srgb_decode_value, _srgb_encode_channel,
    _srgb_encode_value, _uv_map_socket, _uv_socket, _wrap_sampler_group,
)
from blender_import.scene import _BuildContext, _apply_scene_settings, _clear_scene, _make_root, _root_scale
from blender_import.scene_attachments import _apply_depth_offset, _bind_all, _camera_scalar, _make_cameras
from blender_import.scene_nodes import (
    BILLBOARD_AIMS, BILLBOARD_MODES, BILLBOARD_ROLLS, LAYER_SELECTION_MODES, NODE_ROLES, _NodeRecord,
    _billboard_offset, _camera_facing, _create_node_object, _create_presentation_objects,
    _create_primitive_objects, _display_size, _make_objects, _matrix_keys_location, _node_local,
    _node_worlds, _place_billboard_anchor,
)
from blender_import.shader_graph import (
    ALPHA_MODES, BLENDER_EXTENSION, BLEND_INPUTS, BLEND_OPERATIONS, COLOR_SPACES, COMPARE_FUNCTIONS,
    CULL_MODES, DISPLAY_FAMILIES, DISPLAY_FIT_KINDS, DISPLAY_LIT_FACTOR_MAXIMUM, DISPLAY_LIT_FORMS,
    FACE_WINDINGS, LAYER_ROLES, LIGHTING_MODELS, NORMAL_GREENS, ROLE_CHAIN, STENCIL_DRAW_MODES,
    TEXTURE_CHANNELS, TEXTURE_FILTERS, VERTEX_COLOR_SOURCES, VERTEX_LIGHTING_MODES, WRAP_MODES, _Graph,
    _add_f, _add_rgb, _as_components, _broadcast, _clamp_f, _clamp_rgb, _component, _enabled_socket,
    _is_socket, _max_f, _max_rgb, _min_f, _min_rgb, _mul_f, _mul_rgb, _scale_rgb, _sub_f, _sub_rgb,
)
from blender_import.shape_keys import _apply_shape_keys
from blender_import.skin_geometry import (
    _animation_native_geometry, _animation_open_packed, _animation_point_correspondence,
    _animation_point_representatives, _animation_skin_groups, _animation_skin_points,
    _animation_skin_preflight, _animation_skin_weights,
)
from blender_import.skin_normal_transport import (
    _animation_normal_install, _animation_normal_manifest, _animation_normal_module,
    _animation_normal_preflight, _animation_normal_read, _animation_normal_stream,
    _animation_normal_write,
)
from blender_import.source_snapshot import (
    _check_source_carrier_budget, _check_source_snapshot, _retain_source_carrier, _snapshot_null_tokens,
)
from blender_import.document_scenes import _read_document_scenes
from blender_import.document_geometry_streams import read_document_geometry
from blender_import.stored_rest import (
    _armature_static_bounds, _armature_static_channel, _armature_static_manifest, _armature_static_number,
    _armature_static_palette, _armature_static_root, _verify_armature_evaluated_root,
    _verify_armature_rest_channels, _verify_armature_static_matrix,
)
from blender_import.surface import (
    _Surface, _apply_lighting_model, _apply_occlusion, _apply_vertex_color, _clearcoat_surface,
    _first_chain_uv_set, _layered_surface, _material_property, _normal_map, _portable_surface, _rgba,
    _run_chain, _sample, _signed_normal_chain_color, _signed_normal_color, _signed_normal_rule, _srgb,
    _unwired_layer_nodes, _vertex_color_use, _view_angle_factor,
)
from blender_import.texture_layers import (
    _MODULATE_EQUATION, _apply_layer, _apply_operation_alpha, _apply_operation_rgb, _blend_term,
    _equation_alpha, _equation_rgb, _swizzled, _term_alpha, _term_rgb,
)
from blender_import.transforms import (
    _clip_name, _from_matrix, _has_shear, _is_identity, _is_rigid, _rigid_part, _row_major_array,
    _to_matrix,
)
from blender_import.transport import (
    COMPONENT_DTYPES, _PackedRangeReader, _PagedRows, _read_transport_manifest, _transport_json_guard,
    _transport_validate_descriptors,
)
from blender_import.values import (
    _enum, _is_number_list, _json, _json_write, _matrix_from_row_major, _matrix_to_row_major,
    _optional_float, _optional_int, _progress, _set_prop, _trs_from_manifest, _vec,
)


def _armature_actions_module():
    """Load the distinct direct-rig consumer beside this deployed script, without bytecode artifacts."""
    module = globals().get("_ARMATURE_ACTIONS_MODULE")
    if module is None:
        import importlib.util
        sys.dont_write_bytecode = True
        path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "armature_actions.py")
        spec = importlib.util.spec_from_file_location("_multitool_armature_actions", path)
        if spec is None or spec.loader is None:
            raise PackageError("The sibling direct armature-action module is unavailable.")
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        globals()["_ARMATURE_ACTIONS_MODULE"] = module
    return module


def _check_manifest(manifest):
    """Gate static/bind-projection/numeric-animation protocols before any scene data is touched."""
    if manifest.get("packageVersion") == 20 or "packageType" in manifest:
        _armature_actions_module().check_manifest(sys.modules[__name__], manifest)
        return
    version = _construction_version(manifest)
    clearcoat = any(_clearcoat_declared(entry) for entry in manifest.get("materials") or [])
    if clearcoat != (manifest.get("packageVersion") == 18):
        raise PackageError("Clearcoat requires package version 18, and version 18 requires clearcoat.")
    for entry in manifest.get("materials") or []:
        limitation = _clearcoat_limitation(entry)
        if limitation is not None:
            raise PackageError(limitation)
    if (isinstance(version, bool) or version in (15, 16, 17) and type(version) is not int
            or version not in (PACKAGE_VERSION, BIND_PROJECTION_PACKAGE_VERSION, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17)):
        raise PackageError("Package version 2 through 17 is required; the package declares %r." % version)
    cameras = manifest.get("cameras") or []
    if bool(cameras) and version not in (10, 11, 12, 13, 14, 15, 16, 17) or version == 10 and not cameras:
        raise PackageError("Camera declarations require package version 10 through 17, and version 10 requires cameras.")
    source_transmission = any(_source_transmission_declared(entry) for entry in manifest.get("materials") or [])
    if source_transmission and version not in (11, 12, 13, 14, 15, 16, 17) or version == 11 and not source_transmission:
        raise PackageError("Source transmission requires package version 11 through 17, and version 11 requires source transmission.")
    for index, camera in enumerate(cameras):
        if not isinstance(camera, dict) or (camera.get("perspective") is None) == (camera.get("orthographic") is None):
            raise PackageError("Camera %d requires exactly one authored projection." % index)
    for node in manifest.get("nodes") or []:
        index = node.get("camera")
        if index is not None and (isinstance(index, bool) or not isinstance(index, int) or not 0 <= index < len(cameras)):
            raise PackageError("Node camera index names an absent camera.")
    palette_native = any(str((row.get("target") or {}).get("kind") or "").replace("_", "").replace("-", "").lower()
                         == "palette" for row in manifest.get("nativeStates") or [])
    if palette_native and version not in (8, 9, 10, 11, 12, 13, 14, 15, 16, 17) or version == 8 and not palette_native:
        raise PackageError("Palette native-state targets require package version 8 through 17; version 8 requires a palette native-state target.")
    hidden_rest = any(_animation_visibility_rest(node) == 0 for node in manifest.get("nodes") or [])
    if hidden_rest and version not in (9, 10, 11, 12, 13, 14, 15, 16, 17) or version == 9 and not hidden_rest:
        raise PackageError("Hidden node rest requires package version 9 through 17, and version 9 requires hidden node rest.")
    extended = manifest.get("reflectedFaces") is not None or any(
        billboard.get("lockedAxisFrame") is not None or billboard.get("reflection") is not None or
        billboard.get("planeFallbackCosine") is not None or billboard.get("unfacedDistanceSquared") is not None or
        str(billboard.get("roll") or "").lower() in ("nodeup", "cameraswung")
        for node in manifest.get("nodes") or [] for billboard in [node.get("billboard") or {}])
    if extended and version not in (5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17):
        raise PackageError("Extended facing declarations require package version 5 through 17.")
    _reflection_rule(manifest)
    _animation_sources_validate(manifest)
    _animation_native_layout(manifest)
    version = _evaluation_version(manifest)
    if _construction_version(manifest) in (14, 15, 16, 17) or any(skin.get("staticBounds") is not None for skin in manifest.get("skins") or []):
        _armature_static_manifest(manifest)
    _animation_normal_manifest(manifest)
    projected = any(skin.get("bindProjection") is not None for skin in manifest.get("skins") or [])
    if projected != (version == BIND_PROJECTION_PACKAGE_VERSION):
        raise PackageError("Bind projection requires package version 3, and version 3 requires a bind projection.")
    if bool(manifest.get("animations")) != (version == 4) and not (version == 4 and _static_native_hierarchy(manifest)):
        raise PackageError("Version 4 requires numeric clips or a complete bounded native static hierarchy; ordinary static packages remain version 2 or 3.")
    count = _optional_int(manifest.get("animationCount"), 0)
    if count and version != 4:
        if _construction_version(manifest) in (12, 13, 14, 15, 16, 17):
            _progress("import_model: retaining %d source animation(s) as metadata without numeric actions" % count)
        else:
            _progress("import_model: %d animation(s) are counted but not packaged (Dropped later-cut(1b)); "
                      "importing the static scene" % count)
    pending = sum(1 for row in manifest.get("fidelity") or [] if row.get("pending"))
    if pending:
        _progress("import_model: warning: %d fidelity row(s) are still pending" % pending)


def _build(ctx):
    """Create the whole scene in document index order (plan section 1.14 item 2)."""
    if ctx.manifest.get("packageVersion") == 20:
        _armature_actions_module().build(sys.modules[__name__], ctx)
        return
    if _construction_version(ctx.manifest) in (15, 16, 17) and tuple(bpy.app.version) != (5, 1, 1):
        raise PackageError("Package versions 15 through 17 require Blender 5.1.1.")
    ctx.animations = _animation_prepare(ctx.manifest, ctx.package)
    ctx.direct_matrix_nodes = _animation_native_layout(ctx.manifest)
    ctx.native_hierarchy = (_evaluation_version(ctx.manifest) == 4
                            and _animation_native_hierarchy(ctx.manifest))
    ctx.visibility_enabled = any(_animation_visibility_rest(node) == 0 for node in ctx.manifest.get("nodes") or [])
    for clip in ctx.animations:
        for channel in clip["channels"]:
            target = channel["target"]
            if target is not None:
                kind, index, layer = target
                if kind == "NodeVisibility":
                    ctx.visibility_enabled = True
                else:
                    ctx.property_targets.setdefault(index, set()).add((kind, layer))
    _clear_scene()
    _apply_scene_settings(ctx.manifest)
    ctx.root = _make_root(ctx.manifest)
    ctx.images = _load_images(ctx)
    _progress("import_model: %d images" % len(ctx.images))
    _make_materials(ctx)
    _make_meshes(ctx)
    _make_objects(ctx)
    if ctx.manifest.get("cameras"):
        _make_cameras(ctx)
    _make_armatures(ctx)
    _bind_all(ctx)
    _apply_billboards(ctx)
    _apply_reflected_faces(ctx)
    _make_layer_collections(ctx)
    _progress("import_model: binding and presentation complete; attaching native states")
    _attach_native_states(ctx)
    _progress("import_model: native states attached; applying document metadata")
    _apply_document_metadata(ctx)
    _progress("import_model: document metadata applied")
    if _construction_version(ctx.manifest) == 17:
        _verify_armature_rest_channels(ctx)
    _make_animations(ctx)
    _verify_bind_projections(ctx)


def _save(output_path):
    """Save the staged .blend (zstd-compressed) and confirm a non-empty file exists."""
    path = os.path.abspath(output_path)
    _progress("import_model: saving blend file")
    result = bpy.ops.wm.save_as_mainfile(filepath=path, compress=True, check_existing=False)
    if "FINISHED" not in result:
        raise PackageError("Blender did not save '%s' (%s)." % (path, ", ".join(sorted(result))))
    if not os.path.isfile(path) or os.path.getsize(path) == 0:
        raise PackageError("Blender reported a save but '%s' is missing or empty." % path)
    _progress("import_model: saved non-empty blend file")


def _import(package_path, output_path):
    """Read, check and build the package, then save; returns the summary."""
    package = Package(package_path)
    try:
        _check_source_carrier_budget(package)
        manifest = package.read_manifest()
        _check_manifest(manifest)
        _check_source_snapshot(package, manifest)
        _read_document_scenes(package, manifest)
        _require_granny_srt_runtime(manifest)
        with tempfile.TemporaryDirectory(prefix="mt-import-", ignore_cleanup_errors=True) as directory:
            read_document_geometry(package, manifest, directory)
            ctx = _BuildContext(manifest, package, directory)
            _build(ctx)
            _progress("import_model: scene construction complete; retaining source carrier")
            _retain_source_carrier(ctx)
            _progress("import_model: source carrier retained")
        _save(output_path)
        return _summary(ctx, output_path)
    finally:
        package.close()


def main():
    """Entry point: version gate, arguments, import; exit 0 only after a saved, non-empty .blend."""
    _require_blender_version()
    package_path, output_path = _parse_arguments(sys.argv)
    try:
        summary = _import(package_path, output_path)
    except PackageError as error:
        sys.stderr.write("import_model: %s\n" % error)
        sys.stderr.flush()
        sys.exit(1)
    sys.stdout.write(_json(summary) + "\n")
    sys.stdout.flush()


if __name__ == "__main__":
    main()
