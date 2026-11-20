# SPDX-License-Identifier: 0BSD
"""Animation targets for the Multitool Blender importer."""

import numpy as np

from .animation_keys import _animation_morph_defaults
from .animation_values import _animation_integer
from .closures import _uniform_source_scale
from .contract import (
    ANIMATION_COLOR_PROPERTIES, ANIMATION_LAYER_PROPERTIES, ANIMATION_MAXIMUM_BYTES,
    ANIMATION_PROPERTY_KINDS, F32, PackageError,
)
from .display_blend import _display_blend_route, _display_record
from .images import _material_layers
from .material_channels import _ordinary_transmission_limitation
from .materials import _material_blend
from .render_state import _material_variant_keys
from .scene_nodes import _camera_facing
from .shader_graph import LIGHTING_MODELS, ROLE_CHAIN
from .values import _enum


def _animation_parents(nodes):
    """Each node's parent index, checked in range and acyclic before any ancestry walk."""
    parents = []
    for node in nodes:
        parent = node.get("parent")
        if parent is not None:
            parent = _animation_integer(parent, "node parent")
            if parent >= len(nodes):
                raise PackageError("An animated transform has an absent or cyclic ancestor.")
        parents.append(parent)
    state = [0] * len(nodes)  # 0 unvisited, 1 on the current walk, 2 finished
    for start in range(len(nodes)):
        walk = []
        current = start
        while current is not None and state[current] == 0:
            state[current] = 1
            walk.append(current)
            current = parents[current]
        if current is not None and state[current] == 1:
            raise PackageError("An animated transform has an absent or cyclic ancestor.")
        for index in walk:
            state[index] = 2
    return parents


def _animation_presentation_qualification(nodes):
    """The camera-facing node indices, after checking every parent index is in range and acyclic.

    Mirrors BlendAnimationPresentationAdmission.Create for the one refusal it keeps (_animation_presentation_check).
    """
    _animation_parents(nodes)
    return {index for index, node in enumerate(nodes) if _camera_facing(node)}


def _animation_changes_basis(node, property_name, values, interpolation):
    """Whether a packaged complete-matrix or post-transform channel can change its node's linear basis.

    Mirrors the C# ChangesBasis: a complete-matrix channel whose every key keeps the rest local matrix's lanes other
    than M41..M43 (SceneBillboardAnimationAdmission.PreservesBasis), and a post-transform that only translates, do not.
    A cubic matrix channel must also carry zero derivatives on those lanes. The writer pins those lanes of an admitted
    camera-facing matrix channel to the rest bits (BlendAnimationPresentationAdmission.Pin), so exact equality here
    agrees with its source-key test by construction.
    """
    if property_name not in ("LocalMatrix", "PostTransform"):
        return True
    lanes = list(range(12)) + [15]
    if property_name == "PostTransform":
        rest = np.eye(4, dtype=F32).ravel()
    else:
        rest = np.asarray([float(value) for value in node.get("localMatrix") or []], dtype=F32)
        if rest.size != 16:
            return True
    cubic = interpolation == "CubicSpline"
    matrices = np.asarray(values, dtype=F32).reshape(-1, 3 if cubic else 1, 16)
    if np.any(matrices[:, 1 if cubic else 0][:, lanes] != rest[lanes]):
        return True
    return bool(cubic and (np.any(matrices[:, 0][:, lanes] != 0) or np.any(matrices[:, 2][:, lanes] != 0)))


def _animation_presentation_check(facing, nodes, node_index, property_name, values, interpolation):
    """Refuse the one typed case BlendAnimationPresentationAdmission refuses; everything else composes exactly.

    The controller keeps the exact animated transform, the presentation child's anchor and facing constraints evaluate
    after it, and a pivot or residual lives on a never-animated pivot empty, so only a basis-changing complete matrix or
    post-transform on a camera-facing node itself remains (its controller is decomposed or TRS, and the constraint needs a
    rigid, unsheared basis). The message is the C# constant verbatim. Rotation or a non-uniform ancestor scale reaching a
    constrained camera-facing node is published; the writer reports it per clip.
    """
    if property_name not in ("LocalMatrix", "PostTransform") or node_index not in facing:
        return
    if _animation_changes_basis(nodes[node_index], property_name, values, interpolation):
        raise PackageError("A complete-matrix track that changes a camera-facing node's linear basis needs a per-key rigid-basis qualification that is not implemented; keys that keep the rest basis are admitted.")


def _specular_reaches_output(material):
    """Whether a lit material's blend draws the lit closure, so an animated specular color reaches the output.

    Mirrors C# BlendAnimationPropertyAdmission (BlendAdmission.DrawsLitClosure: the recipe has a lit curve). An enabled
    affine render-state blend carries its display record and draws the lit closure exactly when that record carries a lit
    curve (_display_blend_route gives ``display-lit``; a tabulated curve, replace, or the generic linear curve with any m
    in [0, 2]); without one it draws the unlit color (``display-lit-fallback``). A portable Blend or Additive alpha mode
    (_blend_closure) keeps the lit closure when its emission is the lit color scaled by one factor in [0, 1]. A
    material with no blend draws the lit closure itself.
    """
    emission_terms, _, record = _material_blend(material)
    display = record.get("display")
    if display is not None:
        return _display_blend_route(True, _display_record(display, material.get("name"))) == "display-lit"
    if emission_terms is None:
        return True
    scale = _uniform_source_scale(emission_terms)
    return scale is not None and 0.0 <= min(scale[0], scale[0] + scale[1]) and max(scale[0], scale[0] + scale[1]) <= 1.0


def _animation_channel_target(manifest, raw):
    """Validate original typed property ordinals independently of labels or Blender datablock names."""
    kind = raw.get("property")
    target = raw.get("target")
    if kind not in ANIMATION_PROPERTY_KINDS:
        if target is not None:
            raise PackageError("Only source property channels may declare a typed property target.")
        node_index = _animation_integer(raw.get("node"), "animation node")
        if node_index >= len(manifest.get("nodes") or []):
            raise PackageError("A numeric channel references an absent node.")
        return node_index, None
    if (not isinstance(target, dict) or raw.get("sourceDomain") != "property-tracks"
            or _enum(target.get("kind"), ANIMATION_PROPERTY_KINDS, what="property target kind") != kind):
        raise PackageError("A property channel requires its matching original typed target and source domain.")
    index = _animation_integer(target.get("index"), "property target index")
    layer = _animation_integer(target.get("layerIndex"), "property layer index", -1)
    node_index = _animation_integer(raw.get("node"), "property animation node", -1)
    if kind == "NodeVisibility":
        if node_index != index or index >= len(manifest.get("nodes") or []) or layer != -1:
            raise PackageError("Node visibility requires its exact source node target.")
    else:
        materials = manifest.get("materials") or []
        if node_index != -1 or index >= len(materials):
            raise PackageError("A material property requires an existing material ordinal and node -1.")
        material = materials[index]
        source = material.get("source") or {}
        if kind == "MaterialAmbientColor":
            raise PackageError("Animated ambient color has no native lighting binding.")
        if kind == "MaterialSpecularColor" and (bool(material.get("unlit", False))
                or _enum(source.get("lightingModel", material.get("lightingModel")), LIGHTING_MODELS,
                         "Lambert", "lighting model") == "Lambert"):
            raise PackageError("Animated specular color requires a lit specular material.")
        if kind == "MaterialSpecularColor" and not _specular_reaches_output(material):
            raise PackageError("Animated specular color requires a blend drawn through the lit closure.")
        if kind in ANIMATION_LAYER_PROPERTIES:
            layers = _material_layers(material)
            if layer < 0 or layer >= len(layers):
                raise PackageError("A layer property requires its exact original layer occurrence.")
            if layers[layer].get("role") not in ROLE_CHAIN:
                raise PackageError("Animated layer transforms require an executable shader layer binding.")
            if layers[layer].get("role") == "Transmission":
                limitation = _ordinary_transmission_limitation(material)
                if limitation is not None:
                    raise PackageError(limitation)
        elif layer != -1:
            raise PackageError("A non-layer material property must retain layer index -1.")
    return node_index, (kind, index, layer)


def _animation_declared_channels(entry, native_geometry):
    """Share numeric and certified-empty clip admission before owner reservation or stream preparation."""
    if not isinstance(entry, dict):
        raise PackageError("An animation clip must be an object.")
    declared = entry.get("channels")
    if not isinstance(declared, list) or (not declared and not native_geometry):
        raise PackageError("A packaged animation must contain numeric channels.")
    if not declared:
        metadata = entry.get("metadata")
        source_channels = metadata.get("channels") if isinstance(metadata, dict) else None
        if (not isinstance(source_channels, list) or any(not isinstance(channel, dict)
                or channel.get("state") != "NotDriven" for channel in source_channels)):
            raise PackageError("An empty native clip must retain only original undriven channels and its complete phase evidence.")
    return declared


def _animation_owner_reserve(manifest, entries, native_geometry=False):
    """Bound the complete owner-by-clip rest reset before allocating any animation stream or native action."""
    owners = {}
    rest_points = 0
    if not entries:
        return owners, 0  # A qualified static hierarchy has no animation owners or rest-action allocations.
    per_clip_limit = ANIMATION_MAXIMUM_BYTES // 80 // len(entries)
    variants = None
    properties = set()
    for entry in entries:
        for raw in _animation_declared_channels(entry, native_geometry):
            if not isinstance(raw, dict):
                raise PackageError("An animation channel must be an object.")
            node_index, target = _animation_channel_target(manifest, raw)
            if target is not None:
                if target in properties:
                    continue
                properties.add(target)
                kind, index, _ = target
                if kind == "NodeVisibility":
                    fanout = 1
                else:
                    if variants is None:
                        variants = _material_variant_keys(manifest)
                    fanout = len(variants[index])
                    owners["material", index] = None, fanout
                rest_points += (3 if kind in ANIMATION_COLOR_PROPERTIES else 1) * fanout
                if rest_points > per_clip_limit:
                    raise PackageError("Complete clip switching rest actions exceed the 128 MiB animation budget.")
                continue
            morph = raw.get("property") == "MorphWeights"
            owner = node_index, morph
            if owner in owners:
                continue
            defaults, fanout = _animation_morph_defaults(manifest, node_index) if morph else (None, 1)
            owners[owner] = defaults, fanout
            rest_points += len(defaults) * fanout if morph else 26
            if rest_points > per_clip_limit:
                raise PackageError("Complete clip switching rest actions exceed the 128 MiB animation budget.")
    reserve = rest_points * len(entries) * 80
    if any(target[0] == "NodeVisibility" for target in properties):
        nodes, meshes = manifest.get("nodes") or [], manifest.get("meshes") or []
        primitive_instances = 0
        for node in nodes:
            if node.get("mesh") is not None:
                mesh_index = _animation_integer(node["mesh"], "visibility mesh")
                if mesh_index >= len(meshes):
                    raise PackageError("A visibility-controlled node names an absent mesh.")
                primitive_instances += len(meshes[mesh_index].get("primitives") or [])
        # Effective-value drivers retain at most two variables; each geometry
        # instance has two hide drivers. Bound this fanout before scene mutation.
        reserve += (3 * len(nodes) + 4 * primitive_instances) * 80
        if reserve > ANIMATION_MAXIMUM_BYTES:
            raise PackageError("Inherited visibility drivers and clip rest actions exceed the 128 MiB animation budget.")
    return owners, reserve
