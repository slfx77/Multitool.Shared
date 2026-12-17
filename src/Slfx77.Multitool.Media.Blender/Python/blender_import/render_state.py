# SPDX-License-Identifier: 0BSD
"""Render state for the Multitool Blender importer."""

import bpy

from .contract import PackageError, _construction_version
from .shader_graph import BLEND_OPERATIONS, COLOR_SPACES, CULL_MODES, FACE_WINDINGS, STENCIL_DRAW_MODES
from .texture_layers import _blend_term
from .values import _enum, _set_prop


# ---------------------------------------------------------------------------
# Material variants, culling and blend compilation
# ---------------------------------------------------------------------------


COLOR_ENCODINGS = ("UnsignedByteNormalized", "UnsignedShortNormalized", "FloatingPoint")
_BLEND_SIGNS = {"Add": (1.0, 1.0), "Subtract": (1.0, -1.0), "ReverseSubtract": (-1.0, 1.0)}


def _vertex_color_key(primitive):
    """(domain, storage) of a primitive's vertex colors, which selects a material variant.

    Storage ``byte`` means the attribute is BYTE_COLOR, which Blender decodes
    from sRGB before the shader sees it, so the graph re-encodes it to reach
    the stored values; ``float`` is read raw. Domain ``gamma`` multiplies in
    the display-encoded space (declared Srgb, and Unknown, which legacy
    vertex colors always report and design D:621 assumes to be sRGB for the
    cut-1a NIF source); ``linear`` multiplies as declared. A primitive that
    names a primary color attribute (``primaryColorAttribute``) declares the
    space of that stream, whose normalized samples fill the color stream.
    """
    encoding = _enum(primitive.get("colorEncoding"), COLOR_ENCODINGS, what="color encoding")
    space = _enum(primitive.get("colorSpace"), COLOR_SPACES, "Unknown", "color space")
    return ("linear" if space == "Linear" else "gamma",
            "byte" if encoding == "UnsignedByteNormalized" else "float")


def _material_variant_keys(manifest):
    """Per material, the vertex-color keys of the primitives that use it, in first-use order."""
    materials = manifest.get("materials") or []
    keys = [[] for _ in materials]
    for mesh_index, mesh in enumerate(manifest.get("meshes") or []):
        for primitive_index, primitive in enumerate(mesh.get("primitives") or []):
            index = primitive.get("material")
            if index is None:
                continue
            index = int(index)
            if not 0 <= index < len(materials):
                raise PackageError("Mesh %d primitive %d names the absent material %d."
                                   % (mesh_index, primitive_index, index))
            key = _vertex_color_key(primitive)
            if key not in keys[index]:
                keys[index].append(key)
    return [entry if entry else [("gamma", "float")] for entry in keys]


def _culling(entry):
    """(use_backface_culling, reverse_winding, label) from cull mode, front face, stencil and doubleSided.

    Blender draws counterclockwise faces as front faces. Culling the faces
    Blender considers front is expressed by reversing the primitive's face
    winding at build time and culling back faces (the Converted rows).
    """
    state = entry.get("renderState") or {}
    front_clockwise = _enum(state.get("frontFace"), FACE_WINDINGS, "CounterClockwise",
                            "face winding") == "Clockwise"
    if state.get("cull") is not None:
        mode = _enum(state.get("cull"), CULL_MODES, what="cull mode")
        if mode == "None":
            return False, False, "none"
        if mode == "FrontAndBack":
            return True, False, "frontAndBack"
        reverse = (mode == "Front") != front_clockwise
        return True, reverse, "cull%s%s" % (mode, "-reversed" if reverse else "")
    stencil = state.get("stencil")
    if stencil is not None:
        draw = _enum(stencil.get("drawMode"), STENCIL_DRAW_MODES, what="stencil draw mode")
        if draw == "Both":
            return False, False, "stencilBoth"
        return True, draw == "Clockwise", "stencil%s" % draw
    if bool(entry.get("doubleSided", False)):
        return False, False, "doubleSided"
    return True, False, "singleSided"



def _reflection_rule(manifest):
    """Retain version-seven reflection construction when palette metadata selects version eight."""
    version = _construction_version(manifest)
    if version not in (7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17):
        return None
    declaration = manifest.get("reflectedFaces")
    if version in (8, 9, 10, 11, 12, 13, 14, 15, 16, 17) and declaration is None:
        return None
    if not isinstance(declaration, dict) or declaration.get("rule") not in ("AuthoredFront", "DrawnWinding"):
        raise PackageError("Package version %d requires an explicit AuthoredFront or DrawnWinding rule." % version)
    return declaration["rule"]


def _never_drawn(ctx, node, primitive):
    """Return source visibility exclusions without hiding the transform controller or its descendants."""
    index = primitive.get("material")
    material = {} if index is None else ctx.manifest["materials"][int(index)]
    return (node.get("role") == "NoDraw" or primitive.get("purpose") == "NoDraw"
            or (material.get("renderState") or {}).get("cull") == "FrontAndBack")


def _matrix_determinant_variables(driver, obj):
    """Read the evaluated final linear transform; Blender world-scale variables erase handedness."""
    for row in range(3):
        for column in range(3):
            variable = driver.variables.new()
            variable.name, variable.type = "m%d%d" % (row, column), "SINGLE_PROP"
            variable.targets[0].id = obj
            variable.targets[0].data_path = "matrix_world[%d][%d]" % (row, column)
    return "m00*(m11*m22-m12*m21)-m01*(m10*m22-m12*m20)+m02*(m10*m21-m11*m20)"



def _reflected_face_group():
    """Build one saved native graph that reverses winding without negating evaluated corner normals.

    Capture happens after earlier modifiers, so skins, morphs and flat normals retain their evaluated values.
    Anonymous corner data follows the same corners through Flip Faces; UVs and other source attributes stay on
    their original elements. No source mesh, material graph, action or playback callback is duplicated.
    """
    group = bpy.data.node_groups.new("mt_reflected_face_winding", "GeometryNodeTree")
    group.interface.new_socket(name="Geometry", in_out="INPUT", socket_type="NodeSocketGeometry")
    group.interface.new_socket(name="Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
    selection = group.interface.new_socket(name="Flip", in_out="INPUT", socket_type="NodeSocketBool")
    incoming = group.nodes.new("NodeGroupInput")
    outgoing = group.nodes.new("NodeGroupOutput")
    normal = group.nodes.new("GeometryNodeInputNormal")
    capture = group.nodes.new("GeometryNodeCaptureAttribute")
    capture.domain = "CORNER"
    capture.capture_items.clear()
    capture.capture_items.new("VECTOR", "Preserved Normal")
    flip = group.nodes.new("GeometryNodeFlipFaces")
    restore = group.nodes.new("GeometryNodeSetMeshNormal")
    restore.mode = "FREE"
    restore.domain = "CORNER"
    group.links.new(incoming.outputs["Geometry"], capture.inputs["Geometry"])
    group.links.new(normal.outputs["Normal"], capture.inputs["Preserved Normal"])
    group.links.new(capture.outputs["Geometry"], flip.inputs["Mesh"])
    group.links.new(incoming.outputs["Flip"], flip.inputs["Selection"])
    group.links.new(flip.outputs["Mesh"], restore.inputs["Mesh"])
    group.links.new(capture.outputs["Preserved Normal"], restore.inputs["Custom Normal"])
    group.links.new(restore.outputs["Mesh"], outgoing.inputs["Geometry"])
    return group, selection.identifier


def _reflected_face_modifier(ctx, obj):
    """Compensate Blender's object-handedness convention using a per-instance simple-expression driver."""
    if ctx.reflected_face_group is None:
        ctx.reflected_face_group = _reflected_face_group()
    group, selection = ctx.reflected_face_group
    modifier = obj.modifiers.new(name="mt_reflected_face_winding", type="NODES")
    modifier.node_group = group
    modifier[selection] = False
    driver = modifier.driver_add('["%s"]' % selection).driver
    driver.type = "SCRIPTED"
    determinant = _matrix_determinant_variables(driver, obj)
    driver.expression = "(%s) < 0.0" % determinant


def _apply_reflected_faces(ctx):
    """Lower source culling per geometry instance, without guessing a skin's per-face deformation orientation.

    EEVEE compensates object handedness. DrawnWinding cancels that compensation after deformation. The mesh
    datablock and authored attributes remain shared; only the evaluated instance receives a native modifier.
    AuthoredFront skins need per-triangle deformation analysis and remain explicitly unresolved.
    """
    rule = _reflection_rule(ctx.manifest)
    if rule is None:
        return
    for node_index, mesh_index, primitive_index, obj in ctx.primitive_objects:
        node = ctx.manifest["nodes"][node_index]
        primitive = ctx.manifest["meshes"][mesh_index]["primitives"][primitive_index]
        if _never_drawn(ctx, node, primitive):
            obj.hide_render = True
            obj.hide_viewport = True
            state = "notDrawn"
        elif primitive.get("material") is None:
            state = "unresolvedMissingMaterial"
        else:
            material = ctx.manifest["materials"][int(primitive["material"])]
            if not _culling(material)[0]:
                state = "bothSides"
            elif rule == "DrawnWinding":
                _reflected_face_modifier(ctx, obj)
                state = "drawnWinding"
            elif node.get("skin") is not None:
                state = "unresolvedSkinnedAuthoredFront"
            else:
                state = "nativeAuthoredFront"
        _set_prop(obj, "mt_reflected_face_policy", state)


def _has_depth_bias(entry):
    """Whether the material declares a nonzero depth bias (the normal-offset rows)."""
    depth = (entry.get("renderState") or {}).get("depth")
    if depth is None:
        return False
    return float(depth.get("constantBias") or 0.0) != 0.0 or float(depth.get("slopeBias") or 0.0) != 0.0


def _blend_component(equation, component):
    """One component of BlendGraphCompiler.CompileComponent: (status, E terms, T terms).

    Terms are [constant, S, Sa, S*S, S*Sa] coefficients of the drawn graph
    ``E + clamp(T) * Cd``, with S the source component and Sa the source
    alpha. The status is ``Affine``, ``NonAffine`` or ``DestinationAlpha``
    exactly as the C# admission classifies it.
    """
    operation = _enum(equation.get("operation"), BLEND_OPERATIONS, "Add", "blend operation")
    if operation not in _BLEND_SIGNS:
        return "NonAffine", None, None
    source_sign, destination_sign = _BLEND_SIGNS[operation]
    s_constant, s_scale, s_input = _blend_term(equation.get("sourceFactor") or {})
    d_constant, d_scale, d_input = _blend_term(equation.get("destinationFactor") or {})
    emission = [0.0, source_sign * s_constant[component], 0.0, 0.0, 0.0]
    transmission = [destination_sign * d_constant[component], 0.0, 0.0, 0.0, 0.0]
    if s_scale[component] != 0.0:
        value = source_sign * s_scale[component]
        if s_input == "SourceColor":
            emission[3] += value
        elif s_input == "SourceAlpha":
            emission[4] += value
        elif s_input == "DestinationColor":
            transmission[1] += value
        elif s_input == "SourceAlphaSaturate" and component == 3:
            emission[1] += value
        elif s_input != "Zero":
            return "DestinationAlpha", None, None
    if d_scale[component] != 0.0:
        value = destination_sign * d_scale[component]
        if d_input == "SourceColor":
            transmission[1] += value
        elif d_input == "SourceAlpha":
            transmission[2] += value
        elif d_input == "DestinationColor":
            return "NonAffine", None, None
        elif d_input == "SourceAlphaSaturate" and component == 3:
            transmission[0] += value
        elif d_input != "Zero":
            return "DestinationAlpha", None, None
    return "Affine", emission, transmission


def _compile_blend_state(blend):
    """The structural pass of BlendGraphCompiler.Compile: (class, E terms x4, T terms x4)."""
    worst = "Affine"
    emission = []
    transmission = []
    for component in range(4):
        equation = blend.get("alphaEquation" if component == 3 else "colorEquation") or {}
        status, e, t = _blend_component(equation, component)
        if status == "NonAffine":
            worst = "NonAffine"
        elif status == "DestinationAlpha" and worst != "NonAffine":
            worst = "DestinationAlpha"
        emission.append(e)
        transmission.append(t)
    return worst, emission, transmission


def _portable_blend_terms(alpha_mode):
    """E/T terms of the portable alpha modes: Blend E = Sa*S, T = 1 - Sa; Additive E = Sa*S, T = 1."""
    if alpha_mode == "Blend":
        return [[0.0, 0.0, 0.0, 0.0, 1.0]] * 4, [[1.0, 0.0, -1.0, 0.0, 0.0]] * 4
    if alpha_mode == "Additive":
        return [[0.0, 0.0, 0.0, 0.0, 1.0]] * 4, [[1.0, 0.0, 0.0, 0.0, 0.0]] * 4
    return None
