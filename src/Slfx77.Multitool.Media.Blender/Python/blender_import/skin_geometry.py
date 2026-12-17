# SPDX-License-Identifier: 0BSD
"""Skin geometry for the Multitool Blender importer."""

import math
from contextlib import ExitStack, closing
import numpy as np

from .animation_values import _animation_integer, _animation_matrix, _animation_rest_trs, _animation_skin_rest
from .contract import ANIMATION_MAXIMUM_BYTES, ANIMATION_MAXIMUM_KEYS, F32, PackageError, _construction_version
from .hierarchy import _animation_native_layout
from .stored_rest import _armature_static_manifest


def _animation_skin_groups(obj, names):
    """Reuse an exact shared native palette, or isolate and rebuild a different palette before writing its weights."""
    groups = obj.vertex_groups
    if len(groups) == len(names) and all(group.index == index and group.name == names[index]
                                         for index, group in enumerate(groups)):
        return False
    if len(groups):
        # Blender 5 stores group definitions on the mesh; altering linked data would change previously bound instances.
        obj.data = obj.data.copy()
        obj.vertex_groups.clear()
    for name in names:
        obj.vertex_groups.new(name=name)
    return True


def _animation_open_packed(package, declaration, component_type, components, count, what):
    """Require exact packed extents before opening a preflight stream, including malformed JSON fields."""
    if not isinstance(declaration, dict) or declaration.get("componentType") != component_type:
        raise PackageError("%s requires a %s stream manifest." % (what, component_type))
    for field, expected in (("components", components), ("count", count),
                            ("byteStride", components * 4), ("byteLength", count * components * 4)):
        if _animation_integer(declaration.get(field), what + " " + field) != expected:
            raise PackageError("%s has a mismatched packed stream extent." % what)
    return package.open_stream(declaration, component_type, components, count, what)


def _animation_point_representatives(package, points, count):
    """Build exact point representatives with 8 bytes per vertex, independent of the declared point range."""
    if not isinstance(points, dict):
        raise PackageError("Animated skin points require an explicit point domain.")
    point_count = _animation_integer(points.get("pointCount"), "animated skin point count")
    if point_count > np.iinfo(np.int32).max or count * 8 > ANIMATION_MAXIMUM_BYTES:
        raise PackageError("Animated skin point correspondence exceeds the bounded numeric domain.")
    # The packed pair array is at most 128 MiB. In-place heapsort needs no per-point
    # work array; all other sort/preparation scratch is a fixed 4096-vertex batch.
    storage = np.empty(count * 2, dtype=np.dtype("<i4"))
    pairs = storage.view(np.dtype([("point", "<i4"), ("vertex", "<i4")]))
    with closing(_animation_open_packed(package, points.get("indices"), "Int32", 1, count,
                                        "animated skin points")) as stream:
        for start in range(0, count, 4096):
            stop = min(start + 4096, count)
            payload = stream.read((stop - start) * 4)
            if len(payload) != (stop - start) * 4:
                raise PackageError("An animated skin point stream ended before its vertex domain.")
            values = np.frombuffer(payload, dtype=np.dtype("<i4"))
            if np.any(values < 0) or np.any(values >= point_count):
                raise PackageError("An animated skin point index lies outside its declared source point domain.")
            pairs["point"][start:stop] = values
            pairs["vertex"][start:stop] = np.arange(start, stop, dtype=np.int32)
        if stream.read(1):
            raise PackageError("An animated skin point stream extends beyond its vertex domain.")
    pairs.sort(order=("point", "vertex"), kind="heapsort")
    previous_point, previous_representative = -1, 0
    for start in range(0, count, 4096):
        stop = min(start + 4096, count)
        point_ids = pairs["point"][start:stop].copy()
        vertices = pairs["vertex"][start:stop]
        boundary = np.empty(stop - start, dtype=bool)
        boundary[0] = point_ids[0] != previous_point
        boundary[1:] = point_ids[1:] != point_ids[:-1]
        offsets = np.maximum.accumulate(np.where(boundary, np.arange(stop - start), -1))
        representatives = np.where(offsets >= 0, vertices[np.maximum(offsets, 0)], previous_representative)
        previous_point, previous_representative = int(point_ids[-1]), int(representatives[-1])
        pairs["point"][start:stop] = representatives
    pairs.sort(order="vertex", kind="heapsort")
    # Compact into the first half in forward batches. The second half is reusable
    # scalar-stream workspace, so the largest admitted domain still fits the cap.
    for start in range(0, count, 4096):
        stop = min(start + 4096, count)
        storage[start:stop] = pairs["point"][start:stop].copy()
    return storage


def _animation_point_correspondence(package, declaration, component_type, components, storage, what):
    """Compare original source components exactly; stream column slices when a whole input would exceed the cap."""
    count = len(storage) // 2
    if not count:
        with closing(_animation_open_packed(package, declaration, component_type, components, 0, what)) as stream:
            if stream.read(1):
                raise PackageError("%s extends beyond its vertex domain." % what)
        return
    dtype = F32 if component_type == "Float32" else np.dtype("<i4")
    available_columns = (ANIMATION_MAXIMUM_BYTES - storage.nbytes) // (count * 4)
    columns = min(components, max(1, available_columns))
    # At most 128 MiB of retained control/source arrays plus fixed encoded batches.
    # At the full vertex bound, use the already reclaimed half of the pair storage.
    values = (np.empty((count, columns), dtype=dtype) if available_columns else
              storage[count:].view(dtype).reshape(count, 1))
    batch_size = min(4096, max(1, (1024 * 1024) // (4 * components)))
    representatives = storage[:count]
    for first_column in range(0, components, columns):
        width = min(columns, components - first_column)
        with closing(_animation_open_packed(package, declaration, component_type, components, count, what)) as stream:
            for start in range(0, count, batch_size):
                stop = min(start + batch_size, count)
                payload = stream.read((stop - start) * components * 4)
                if len(payload) != (stop - start) * components * 4:
                    raise PackageError("%s ended before its vertex domain." % what)
                source = np.frombuffer(payload, dtype=dtype).reshape(stop - start, components)
                values[start:stop, :width] = source[:, first_column:first_column + width]
            if stream.read(1):
                raise PackageError("%s extends beyond its vertex domain." % what)
        for start in range(0, count, batch_size):
            stop = min(start + batch_size, count)
            original = values[start:stop, :width]
            if component_type == "Float32" and not np.all(np.isfinite(original)):
                raise PackageError("%s contains nonfinite values." % what)
            if not np.array_equal(original, values[representatives[start:stop], :width]):
                raise PackageError("Vertices sharing a source point have different %s; exact correspondence is required."
                                   % what)


def _animation_skin_points(package, primitive, count, lanes):
    """Certify welded positions, stored morphs and ordered skin lanes before any scene mutation."""
    points = primitive.get("points")
    if points is None:
        return
    storage = _animation_point_representatives(package, points, count)
    _animation_point_correspondence(package, primitive.get("position"), "Float32", 3, storage, "positions")
    for index, morph in enumerate(primitive.get("morphs") or []):
        if not isinstance(morph, dict) or morph.get("form") not in ("absolute", "relative"):
            raise PackageError("An animated skin morph requires an explicit absolute or relative form.")
        field = "absolutePositions" if morph["form"] == "absolute" else "positionDeltas"
        _animation_point_correspondence(package, morph.get(field), "Float32", 3, storage,
                                        "morph %d %s" % (index, field))
    influences = primitive["influences"]
    _animation_point_correspondence(package, influences.get("joints"), "Int32", lanes, storage, "skin joint lanes")
    _animation_point_correspondence(package, influences.get("weights"), "Float32", lanes, storage, "skin weight lanes")


# Matrix-controller rows the writer packages before it samples the saved file: feature -> {target kind: (reason,
# outcome, bounds)}. A clip position row pending its sample keeps the fixed position limit (no observed error); a
# row that is not measured is Metadata and declares no bounds (None).
ANIMATION_SAMPLED_PHASES = {
    "geometry/native-position": {"Document": ("native-geometry-rest-position-unmeasured", "Metadata", None),
                                 "Animation": ("native-geometry-position-sample-pending", "Degraded",
                                               ("position", "m"))},
    "geometry/native-normal": {"Document": ("native-geometry-normal-unmeasured", "Metadata", None),
                               "Animation": ("native-geometry-normal-unmeasured", "Metadata", None)},
    "geometry/native-normal-amplitude": {
        "Document": ("native-geometry-normal-amplitude-unmeasured", "Metadata", None),
        "Animation": ("native-geometry-normal-amplitude-unmeasured", "Metadata", None)},
    "geometry/native-zero-normals": {"Document": ("native-geometry-zero-normals-unmeasured", "Metadata", None),
                                     "Animation": ("native-geometry-zero-normals-unmeasured", "Metadata", None)},
}


def _animation_sampled_phase(fields, feature, rest_phase, position_maximum):
    """Accept one phase row in the form the writer packages before sampling the saved file, never a relaxed limit.

    Without a geometry proof the writer states each clip's position row as pending a sample of the saved file,
    which replaces it in the writer's own report after Blender saves, and the rest, normal, amplitude and
    zero-normal rows as not measured: Metadata without bounds. No such row claims an observed error, and the
    pending position row keeps the fixed position limit exactly.
    """
    reason_code, outcome, observed, description, bounds_domain, bounds_unit, maximum = fields
    reason, expected, bounds = ANIMATION_SAMPLED_PHASES[feature]["Document" if rest_phase else "Animation"]
    if (reason_code, outcome) != (reason, expected):
        raise PackageError("Native geometry phase evidence is unqualified.")
    if observed is not None or not isinstance(description, str) or not description:
        raise PackageError("A native geometry row pending its saved-file sample cannot claim a measurement.")
    if bounds is None:
        if bounds_domain is not None or bounds_unit is not None or maximum is not None:
            raise PackageError("A native geometry row that is not measured cannot declare bounds.")
        return
    domain, unit = bounds
    if bounds_domain != domain or bounds_unit != unit or maximum != position_maximum:
        raise PackageError("Native geometry cannot relax its position limit.")


def _animation_native_geometry(manifest):
    """Validate complete original-phase evidence before changing any ordinary skin or empty-clip admission rule.

    The evidence is either the writer's former proof (every phase bounded and measured) or, for every phase at once,
    the rows the writer packages before it samples the saved file (_animation_sampled_phase); the two never mix.
    """
    fidelity = manifest.get("fidelity") or []
    if (not isinstance(fidelity, list) and not getattr(fidelity, "_package_rows", False)) or any(not isinstance(row, dict) for row in fidelity):
        raise PackageError("Native geometry evidence requires bounded fidelity row objects.")
    specifications = {
        "geometry/native-position": ("native-geometry-position-bounded", "position", "m"),
        "geometry/native-normal": ("native-geometry-normal-bounded", "angle", "deg"),
        "geometry/native-normal-amplitude": ("native-geometry-normal-amplitude",
                                             "stored raw normal length versus emitted unit length", "normal-length"),
        "geometry/native-zero-normals": ("native-geometry-zero-normals", "undefined stored-zero normal pairs", "count"),
    }
    if not any(row.get("featureId") in specifications or row.get("reasonCode") == "native-geometry-raw-weights"
               for row in fidelity):
        return False, frozenset()
    if _construction_version(manifest) not in (13, 14, 15, 16, 17) or not _animation_native_layout(manifest):
        raise PackageError("Completed native geometry requires its explicit bounded hierarchy layout.")
    count = _animation_integer(manifest.get("animationCount"), "native geometry original clip count")
    if count > ANIMATION_MAXIMUM_KEYS or (count + 1) * len(specifications) > len(fidelity):
        raise PackageError("Native geometry requires complete rest and every original clip within the bounded report.")
    root = manifest.get("root")
    scale = root.get("optionScale") if isinstance(root, dict) else None
    if type(scale) not in (int, float) or not math.isfinite(scale) or scale <= 0:
        raise PackageError("Native geometry requires the exact finite positive output option scale.")
    position_maximum = .0005 * scale
    if not math.isfinite(position_maximum) or position_maximum <= 0:
        raise PackageError("Native geometry position allowance is outside its finite domain.")
    phases, raw_primitives, binds, forms = set(), set(), set(), set()
    meshes, skins = manifest.get("meshes") or [], manifest.get("skins") or []
    for row in fidelity:
        feature = row.get("featureId")
        target = row.get("target") or {}
        if not isinstance(target, dict):
            raise PackageError("Native geometry evidence requires explicit original element targets.")
        if isinstance(feature, str) and feature.startswith("geometry/native-") and feature not in specifications:
            raise PackageError("Native geometry evidence contains an unknown phase qualification.")
        if feature in specifications:
            index = target.get("index")
            if (target.get("primitiveIndex") is not None or target.get("morphTargetIndex") is not None
                    or not ((target.get("kind") == "Document" and index is None)
                            or (target.get("kind") == "Animation" and type(index) is int and 0 <= index < count))):
                raise PackageError("Native geometry phases require exact original rest and animation identities.")
            key = (index, feature)
            reason, domain, unit = specifications[feature]
            if key in phases or row.get("pending") is not False:
                raise PackageError("Native geometry phase evidence is duplicated or pending.")
            if row.get("reasonCode") != reason:
                rest_phase = target.get("kind") == "Document"
                # Scalar fields only: passing the row itself would end the target alias the kind checks below rely on.
                fields = (row.get("reasonCode"), row.get("outcome"), row.get("observedError"), row.get("description"),
                          row.get("boundsDomain"), row.get("boundsUnit"), row.get("maximumError"))
                _animation_sampled_phase(fields, feature, rest_phase, position_maximum)
                forms.add("sampled")
                phases.add(key)
                continue
            forms.add("bounded")
            maximum, observed = row.get("maximumError"), row.get("observedError")
            if (row.get("boundsDomain") != domain or row.get("boundsUnit") != unit
                    or type(maximum) not in (int, float) or not math.isfinite(maximum)
                    or type(observed) not in (int, float) or not math.isfinite(observed)
                    or not 0 <= observed <= maximum or not isinstance(row.get("description"), str)
                    or not row["description"]):
                raise PackageError("Native geometry requires complete finite original-phase measurements.")
            if unit == "normal-length":
                allowed, outcome = observed, "Degraded" if observed > 0 else "Exact"
            elif unit == "count":
                allowed, outcome = 0, "Metadata"
            else:
                allowed, outcome = (position_maximum if domain == "position" else .1), "Approximated"
            if maximum != allowed or row.get("outcome") != outcome:
                raise PackageError("Native geometry cannot relax position, angle or zero-normal admission, or hide amplitude changes.")
            phases.add(key)
        elif feature == "skin/weightSum" and row.get("reasonCode") == "native-geometry-raw-weights":
            mesh, primitive = target.get("index"), target.get("primitiveIndex")
            if (target.get("kind") != "Primitive" or type(mesh) is not int or not 0 <= mesh < len(meshes)
                    or type(primitive) is not int or not 0 <= primitive < len(meshes[mesh].get("primitives") or [])
                    or target.get("morphTargetIndex") is not None or (mesh, primitive) in raw_primitives
                    or row.get("pending") is not False or row.get("outcome") != "Converted"):
                raise PackageError("Native raw skin rows require unique original primitive identities and completed measured handling.")
            raw_primitives.add((mesh, primitive))
        elif feature == "bind" and target.get("kind") == "Skin":
            index = target.get("index")
            if (type(index) is not int or not 0 <= index < len(skins) or index in binds
                    or target.get("primitiveIndex") is not None or target.get("morphTargetIndex") is not None
                    or row.get("pending") is not False or row.get("outcome") != "Converted"
                    or row.get("reasonCode") != "bind-native-measured"):
                raise PackageError("Native geometry requires every original skin's measured bind evidence.")
            binds.add(index)
    if len(phases) != (count + 1) * len(specifications) or len(binds) != len(skins):
        raise PackageError("Native geometry evidence must cover rest, every original clip and every skin.")
    if len(forms) != 1:
        raise PackageError("Native geometry evidence cannot mix proof bounds with rows pending a saved-file sample.")
    if skins:
        _armature_static_manifest(manifest)
    for node in manifest.get("nodes") or []:
        if node.get("skin") is None:
            continue
        mesh = _animation_integer(node.get("mesh"), "native skinned mesh")
        if mesh >= len(meshes):
            raise PackageError("Native geometry references an absent original mesh.")
        for primitive in range(len(meshes[mesh].get("primitives") or [])):
            if (mesh, primitive) not in raw_primitives:
                raise PackageError("Native geometry requires measured raw-lane handling for every skinned primitive.")
    return True, frozenset(raw_primitives)


def _animation_skin_weights(package, primitive, joint_count, native_raw=False):
    """Stream every original influence before scene mutation, refusing duplicate-group rounding and any weight sum
    Blender's armature normalization would change by more than the writer's Float32 storage tolerance.

    Blender divides each vertex's deformation by its weight sum s; the writer admits |s - 1| up to 2^-17 (64 Float32
    ulps of 1.0) per positive lane, counting at most 32 lanes, and reports the relative change |1 - 1/s|. The sum is
    the sequential float64 sum of the stored float32 lanes, exactly as BlendAnimationSkinAdmission computes it over the
    lanes the writer packages (BlendSkinLaneLowering). Those are the source lanes except where the writer lowered them
    explicitly: a signed lane admitted because the source lanes, signed lane included, sum to one within the same
    tolerance is written as 0 with the positive lanes rescaled, and a welded copy may carry its point's first copy's
    lanes. This check applies the unchanged tolerance to the packaged lanes; it never widens it for a lowered vertex.
    """
    tolerance_per_lane = 2.0 ** -17
    maximum_tolerance_lanes = 32
    influences = primitive.get("influences")
    if not isinstance(influences, dict):
        raise PackageError("An animated skin primitive requires explicit source influences.")
    lanes = _animation_integer(influences.get("influencesPerVertex"), "skin influence lanes", 1)
    count = _animation_integer(primitive.get("vertexCount"), "skin vertex count")
    original = primitive.get("normalInfluences")
    if native_raw and (lanes != 4 or not isinstance(original, dict) or "granny2FourWeightBytes" not in original
                       or original.get("influencesPerVertex") != 4 or primitive.get("points") is not None
                       or primitive.get("morphs") or primitive.get("normalMode", "Vertex") != "Vertex"):
        raise PackageError("Measured native skin groups require original four-byte slots without morphs or point remapping.")
    if lanes > 65_536 or count * lanes > ANIMATION_MAXIMUM_BYTES // 4:
        raise PackageError("Posed skin influence streams exceed the bounded numeric domain.")
    # At most 1 MiB per encoded batch; scratch remains bounded even for large source palettes.
    batch_size = min(4096, max(1, (1024 * 1024) // (4 * lanes)))
    with ExitStack() as stack:
        joints_stream = stack.enter_context(closing(package.open_stream(influences.get("joints"), "Int32", lanes, count, "animated skin joints")))
        weights_stream = stack.enter_context(closing(package.open_stream(influences.get("weights"), "Float32", lanes, count, "animated skin weights")))
        originals = [stack.enter_context(closing(package.open_stream(original[key], kind, 4, count, "native original skin " + key)))
                     for key, kind in (("joints", "Int32"), ("weights", "Float32"))] if native_raw else []
        for start in range(0, count, batch_size):
            length = min(batch_size, count - start)
            joint_bytes, weight_bytes = joints_stream.read(length * lanes * 4), weights_stream.read(length * lanes * 4)
            if len(joint_bytes) != length * lanes * 4 or len(weight_bytes) != length * lanes * 4:
                raise PackageError("A posed skin influence stream ended before its vertex domain.")
            joints = np.frombuffer(joint_bytes, dtype=np.dtype("<i4")).reshape(length, lanes)
            weights = np.frombuffer(weight_bytes, dtype=F32).reshape(length, lanes)
            if (np.any(joints < 0) or np.any(joints >= joint_count) or not np.all(np.isfinite(weights))
                    or np.any(weights < 0) or np.any(weights > 1)):
                raise PackageError("Posed skin influences require finite unclamped weights and valid joint indices.")
            if native_raw:
                # Completed geometry models the existing _write_weights group sum/store/clamp and armature divide.
                # Raw four-byte sources cannot use signed-lane or welded lowering, so these package inputs must
                # retain the exact original slots already checked against their byte stream by normal preflight.
                if originals[0].read(length * lanes * 4) != joint_bytes or originals[1].read(length * lanes * 4) != weight_bytes:
                    raise PackageError("Measured native skin inputs differ from their exact original raw slots.")
                continue
            sums = np.add.accumulate(weights, axis=1, dtype=np.float64)[:, -1]
            lanes_counted = np.minimum(np.count_nonzero(weights > 0, axis=1), maximum_tolerance_lanes)
            if not np.all(np.abs(sums - 1.0) <= lanes_counted * tolerance_per_lane):
                raise PackageError("Posed skin weights must sum to one within 2^-17 per positive lane (at most 2^-12); "
                                   "larger deviations are never normalized.")
            positive = np.sort(np.where(weights > 0, joints, -1), axis=1)
            if np.any((positive[:, 1:] >= 0) & (positive[:, 1:] == positive[:, :-1])):
                raise PackageError("Posed skins cannot merge repeated positive weights for one source joint.")
        if joints_stream.read(1) or weights_stream.read(1) or any(stream.read(1) for stream in originals):
            raise PackageError("A posed skin stream extends beyond its declared vertex domain.")
    _animation_skin_points(package, primitive, count, lanes)


def _animation_skin_preflight(manifest, package, native_raw_primitives=frozenset()):
    """Validate finite affine binds, unmodified source weights and authored joint ancestry before scene mutation."""
    skins = manifest.get("skins") or []
    nodes = manifest.get("nodes") or []
    meshes = manifest.get("meshes") or []
    ancestors = set()
    for skin_index, skin in enumerate(skins):
        if skin.get("bindProjection") is not None:
            raise PackageError("Static near-rigid bind projection does not establish animated skin fidelity.")
        joints = skin.get("joints")
        if not isinstance(joints, list) or not 1 <= len(joints) <= 65_536:
            raise PackageError("An animated skin requires a bounded nonempty joint palette.")
        joints = [_animation_integer(joint, "skin joint node") for joint in joints]
        if len(set(joints)) != len(joints) or any(joint >= len(nodes) for joint in joints):
            raise PackageError("Animated skin joint identities must be unique and present in the source document.")
        mode = skin.get("bindMode", "InverseBind")
        binds = skin.get("inverseBinds") or []
        if mode not in ("InverseBind", "JointLocalIdentity") or not isinstance(binds, list):
            raise PackageError("An animated skin has an unsupported bind interpretation.")
        if len(binds) != len(joints) and not (mode == "JointLocalIdentity" and not binds):
            raise PackageError("Animated inverse binds must match the exact joint palette.")
        for values in binds:
            inverse_bind = _animation_matrix(values, "animated inverse bind")
            if mode == "JointLocalIdentity":
                if not np.array_equal(inverse_bind, np.eye(4)):
                    raise PackageError("Joint-local identity animation cannot retain a nonidentity inverse bind.")
            else:
                _animation_skin_rest(inverse_bind)
        for joint in joints:
            chain = set()
            current = joint
            while current is not None:
                if current in chain or current >= len(nodes):
                    raise PackageError("Animated skin joint ancestry is cyclic or references an absent node.")
                if current in ancestors:
                    break
                chain.add(current)
                node = nodes[current]
                trs = node.get("trs")
                if node.get("billboard") is not None or node.get("presentation") is not None:
                    raise PackageError("Posed skin ancestry cannot contain camera-dependent transforms.")
                if isinstance(trs, dict):
                    _animation_rest_trs(trs)
                elif trs is None:
                    _animation_matrix(node.get("localMatrix"), "skin ancestor matrix")
                else:
                    raise PackageError("A posed skin ancestor has malformed authored TRS.")
                ancestors.add(current)
                current = node.get("parent")
                if current is not None:
                    current = _animation_integer(current, "skin joint ancestor")
    checked = set()
    for node in nodes:
        if node.get("skin") is None:
            continue
        skin_index = _animation_integer(node["skin"], "skinned node palette")
        mesh_index = _animation_integer(node.get("mesh"), "skinned node mesh")
        if skin_index >= len(skins) or mesh_index >= len(meshes):
            raise PackageError("A skinned node references an absent skin or mesh.")
        if (skin_index, mesh_index) in checked:
            continue
        checked.add((skin_index, mesh_index))
        for primitive_index, primitive in enumerate(meshes[mesh_index].get("primitives") or []):
            _animation_skin_weights(package, primitive, len(skins[skin_index]["joints"]),
                                    (mesh_index, primitive_index) in native_raw_primitives)
    return ancestors
