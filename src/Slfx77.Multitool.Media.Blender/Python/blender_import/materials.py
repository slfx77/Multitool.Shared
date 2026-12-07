# SPDX-License-Identifier: 0BSD
"""Materials for the Multitool Blender importer."""

import bpy

from .closures import (
    _alpha_test_closure, _blend_closure, _emission_closure, _principled_closure, _set_if_exposed,
)
from .contract import PackageError
from .display_blend import _display_blend_closure, _display_record
from .material_channels import _clearcoat_declared, _clearcoat_limitation, _ordinary_transmission_limitation
from .render_state import (
    _compile_blend_state, _culling, _has_depth_bias, _material_variant_keys, _portable_blend_terms,
)
from .shader_graph import ALPHA_MODES, COMPARE_FUNCTIONS, _Graph, _add_rgb, _mul_f
from .surface import (
    _Surface, _apply_lighting_model, _apply_vertex_color, _clearcoat_surface, _layered_surface,
    _portable_surface, _rgba, _view_angle_factor,
)
from .values import _enum, _optional_float, _progress, _set_prop


SUBTRACTIVE_REFUSAL = ("Portable Subtractive alpha needs a negative emission term, which the portable blend graph "
                       "cannot draw.")


# ---------------------------------------------------------------------------
# Material assembly
# ---------------------------------------------------------------------------


def _subtractive_limitation(entry):
    """SUBTRACTIVE_REFUSAL for a Subtractive material the portable blend graph would draw, otherwise None.

    Mirrors ``BlendSubtractive.Limitation`` in the C# writer, whose ``Message`` is the same text: a disabled render-state
    blend draws opaque and an affine one draws its own display graph, so neither is refused.
    """
    if _enum(entry.get("alphaMode"), ALPHA_MODES, "Opaque", "alpha mode") != "Subtractive":
        return None
    blend = (entry.get("renderState") or {}).get("blend")
    if blend is not None and (not bool(blend.get("enabled", True)) or _compile_blend_state(blend)[0] == "Affine"):
        return None
    return SUBTRACTIVE_REFUSAL


def _material_surface(g, ctx, entry, key):
    """Compute the surface values of one material variant, in the order the source applies them."""
    surface = _Surface()
    source = entry.get("source")
    state = entry.get("renderState") or {}
    if source is not None:
        _layered_surface(g, ctx, entry, source, surface)
    else:
        _portable_surface(g, ctx, entry, surface)
    if _clearcoat_declared(entry):
        _clearcoat_surface(g, ctx, entry, surface)
    surface.lit = not bool(entry.get("unlit", False))
    model = _apply_lighting_model(source, entry, surface)
    _apply_vertex_color(g, surface, state, key)
    surface.alpha = _mul_f(g, surface.alpha, _view_angle_factor(g, state.get("viewAngleOpacity")))
    return surface, model


def _material_blend(entry):
    """(E terms, T terms, record) of the drawn blend, or (None, None, record) for an opaque surface.

    An enabled affine render-state blend must carry its display record (``renderState.blend.display``, validated here
    so a package without one fails before any node exists); the record keeps it verbatim under ``display``, which
    selects the display-space graph. A Subtractive material that falls back to the portable graph is refused with
    SUBTRACTIVE_REFUSAL: that graph has no negative emission term. ``_build_material`` checks
    ``_subtractive_limitation`` first, so an import names the material.
    """
    state = entry.get("renderState") or {}
    alpha_mode = _enum(entry.get("alphaMode"), ALPHA_MODES, "Opaque", "alpha mode")
    blend = state.get("blend")
    record = {"alphaMode": alpha_mode}
    if blend is not None and not bool(blend.get("enabled", True)):
        record["source"] = "renderState"
        record["class"] = "Disabled"
        return None, None, record
    if blend is not None:
        klass, emission, transmission = _compile_blend_state(blend)
        record["class"] = klass
        if klass == "Affine":
            _display_record(blend.get("display"), entry.get("name"))
            record["source"] = "renderState"
            record["emission"] = emission
            record["transmission"] = transmission
            record["display"] = blend.get("display")
            return emission, transmission, record
        record["fallback"] = "alphaMode"
    if alpha_mode == "Subtractive":
        raise PackageError(SUBTRACTIVE_REFUSAL)
    portable = _portable_blend_terms(alpha_mode)
    record["source"] = record.get("source", "alphaMode")
    if portable is None:
        return None, None, record
    record["emission"], record["transmission"] = portable
    return portable[0], portable[1], record


def _build_material(ctx, index, key, culling):
    """Create one material variant: surface values, lighting, blend graph, alpha test and settings."""
    entry = ctx.manifest["materials"][index]
    limitation = (_ordinary_transmission_limitation(entry) or _clearcoat_limitation(entry)
                  or _subtractive_limitation(entry))
    if limitation is not None:
        raise PackageError("Material %d: %s" % (index, limitation))
    name = str(entry.get("name") or ("material_%04d" % index))
    material = bpy.data.materials.new(name)
    # Blender 5 materials may always carry a node tree; set use_nodes only where it still gates one.
    if material.node_tree is None or ("use_nodes" in material.bl_rna.properties and not material.use_nodes):
        material.use_nodes = True
    tree = material.node_tree
    for node in list(tree.nodes):
        tree.nodes.remove(node)
    g = _Graph(tree, "mt")
    g.material_entry = entry
    g.material_index = index
    g.animation_properties = ctx.property_targets.get(index, set())
    ctx.property_bindings[index, key] = g.property_bindings
    ctx.missing = []
    state = entry.get("renderState") or {}

    surface, model = _material_surface(g, ctx, entry, key)
    unlit_color = _add_rgb(g, surface.base_rgb, surface.emission)
    emission_terms, transmission_terms, blend_record = _material_blend(entry)
    blended = emission_terms is not None
    if blended and blend_record.get("display") is not None:
        closure = _display_blend_closure(g, surface, unlit_color, emission_terms, transmission_terms,
                                         _display_record(blend_record["display"], name), blend_record)
    elif blended:
        closure = _blend_closure(g, surface, unlit_color, emission_terms, transmission_terms, blend_record)
    elif surface.lit:
        closure = _principled_closure(g, surface)
    else:
        closure = _emission_closure(g, unlit_color, "unlit")

    tested = False
    alpha_test = state.get("alphaTest")
    if alpha_test is not None:
        if bool(alpha_test.get("enabled", True)):
            function = _enum(alpha_test.get("compare"), COMPARE_FUNCTIONS, what="alpha compare function")
            closure = _alpha_test_closure(g, closure, surface.alpha, function, float(alpha_test.get("reference")))
            tested = True
    elif blend_record.get("source") == "alphaMode" and blend_record["alphaMode"] == "Mask":
        closure = _alpha_test_closure(g, closure, surface.alpha, "GreaterEqual",
                                      _optional_float(entry.get("alphaCutoff"), 0.5))
        tested = True

    output = g.node("ShaderNodeOutputMaterial", "output")
    output.target = "ALL"
    g.link(closure, output.inputs["Surface"])

    use_culling, _reverse, culling_label = culling
    material.surface_render_method = "BLENDED" if blended else "DITHERED"
    material.use_backface_culling = use_culling
    if blended or tested:
        _set_if_exposed(material, "use_transparent_shadow", True)
    base, alpha = _rgba(entry.get("baseColor"), (1.0, 1.0, 1.0, 1.0))
    material.diffuse_color = tuple(min(1.0, max(0.0, component)) for component in base + (alpha,))

    _set_prop(material, "mt_name", name)
    _set_prop(material, "mt_material_index", index)
    _set_prop(material, "mt_vertex_color_variant", {"domain": key[0], "storage": key[1]})
    _set_prop(material, "mt_lighting_model", model)
    _set_prop(material, "mt_blend_graph", blend_record)
    _set_prop(material, "mt_culling", culling_label)
    portable = {member: value for member, value in entry.items()
                if member not in ("source", "renderState", "extras")}
    _set_prop(material, "mt_portable", portable)
    _set_prop(material, "mt_render_state", entry.get("renderState"))
    _set_prop(material, "mt_material_source", entry.get("source"))
    if _has_depth_bias(entry):
        _set_prop(material, "mt_depth_bias", state.get("depth"))
    _set_prop(material, "mt_draw_order", state.get("drawOrder"))
    if ctx.missing:
        _set_prop(material, "mt_missing_images", sorted(set(ctx.missing)))
    _set_prop(material, "mt_extras", entry.get("extras"))
    return material


def _make_materials(ctx):
    """Build every material in index order, one datablock per vertex-color variant in first-use order."""
    ctx.material_keys = _material_variant_keys(ctx.manifest)
    for index, entry in enumerate(ctx.manifest.get("materials") or []):
        culling = _culling(entry)
        ctx.reverse_winding.append(culling[1])
        ctx.depth_bias.append(_has_depth_bias(entry))
        for key in ctx.material_keys[index]:
            ctx.materials[(index, key)] = _build_material(ctx, index, key, culling)
            ctx.materials[(index, key)].use_fake_user = True
    _progress("import_model: %d materials" % len(ctx.materials))
