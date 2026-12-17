# SPDX-License-Identifier: 0BSD
"""Billboards for the Multitool Blender importer."""

import math
import bpy
from mathutils import Matrix, Vector

from .contract import BONE_DISPLAY_METERS, _construction_version
from .render_state import _matrix_determinant_variables
from .scene import _root_scale
from .scene_nodes import BILLBOARD_AIMS, BILLBOARD_MODES, BILLBOARD_ROLLS, _display_size
from .transforms import _clip_name
from .values import _enum, _set_prop, _vec


# ---------------------------------------------------------------------------
# Billboards: constraints toward mt_billboard_target
# ---------------------------------------------------------------------------


def _billboard_target(ctx):
    """The shared facing target (cameras are cut 2): an empty the user may move or parent to a camera."""
    if ctx.billboard_target is None:
        target = bpy.data.objects.new("mt_billboard_target", None)
        target.empty_display_type = "SPHERE"
        target.empty_display_size = BONE_DISPLAY_METERS
        target.location = (0.0, -10.0, 0.0)
        bpy.context.scene.collection.objects.link(target)
        _set_prop(target, "mt_name", "mt_billboard_target")
        _set_prop(bpy.context.scene, "mt_billboard_target", target.name)
        ctx.billboard_target = target
    return ctx.billboard_target


def _axis(vector, tolerance=1e-6):
    """('X'|'Y'|'Z', sign) when a direction lies on one axis, else None."""
    if vector is None:
        return None
    direction = Vector(vector)
    if direction.length == 0.0:
        return None
    direction.normalize()
    for index, name in enumerate(("X", "Y", "Z")):
        others = [abs(direction[other]) for other in range(3) if other != index]
        if max(others) <= tolerance:
            return name, 1 if direction[index] > 0.0 else -1
    return None


def _track_axis(axis):
    """The constraint track-axis enum for an (axis, sign) pair."""
    return ("TRACK_" if axis[1] > 0 else "TRACK_NEGATIVE_") + axis[0]


def _constraint(obj, kind, name, target, **settings):
    """Add one constraint with its settings; returns a description row."""
    constraint = obj.constraints.new(kind)
    constraint.name = name
    constraint.target = target
    for setting, value in settings.items():
        setattr(constraint, setting, value)
    row = {"type": kind, "target": target.name}
    row.update(settings)
    return row


def _typed_facing_kind(billboard):
    """Version-six construction, matching BlendBillboardConstraints.ExtendedKind; provenance is not a behavior switch."""
    aim, rigid = billboard.get("aim"), billboard.get("rigid")
    front = _axis(billboard.get("front"))
    if aim not in BILLBOARD_AIMS or rigid is None or front is None:
        return "None"
    if billboard.get("reflection") is not None and _axis(billboard["reflection"]) is None:
        return "None"
    up = _axis(billboard.get("up"))
    if billboard.get("lockedAxis") is not None:
        frame = billboard.get("lockedAxisFrame")
        locked = _axis(billboard["lockedAxis"])
        if frame == "Node":
            return "NodeLocked" if locked is not None and locked[0] != front[0] else "None"
        return "DocumentLocked" if frame == "Document" and up is not None and up[0] != front[0] else "None"
    prefix = "Plane" if aim == "CameraPlane" else "Position"
    if not rigid:
        return prefix + "MinimumArc"
    if up is None or up[0] == front[0]:
        return "None"
    roll = billboard.get("roll")
    if roll in ("NodeUp", "FixedUp"):
        return prefix + roll
    if (prefix, roll) in (("Plane", "Camera"), ("Position", "CameraSwung")):
        return prefix + roll
    return "None"


def _facing_helper(ctx, record, suffix, parent):
    """Create a source-owned, unanimated helper with an identity local basis and parent inverse."""
    obj = bpy.data.objects.new(_clip_name(record.object.name + suffix), None)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = parent
    obj.matrix_parent_inverse = Matrix.Identity(4)
    obj.rotation_mode = "QUATERNION"
    obj.empty_display_size = _display_size(ctx)
    _set_prop(obj, "mt_billboard_helper_node_index", record.index)
    record.owned.append(obj)
    return obj


def _facing_insert(ctx, record, suffix):
    """Insert a local correction between facing and its existing children, preserving each child's stored local matrix."""
    parent = record.presentation
    children = list(parent.children)
    helper = _facing_helper(ctx, record, suffix, parent)
    for child in children:
        inverse = child.matrix_parent_inverse.copy()
        child.parent = helper
        child.matrix_parent_inverse = inverse
    if record.attach == parent:
        record.attach = helper
    return helper


def _facing_transform_variable(driver, name, obj, transform, space="WORLD_SPACE", quaternion=False):
    """Add a built-in transform driver variable; no executable text blocks or custom driver functions are installed."""
    variable = driver.variables.new()
    variable.name, variable.type = name, "TRANSFORMS"
    target = variable.targets[0]
    target.id, target.transform_type, target.transform_space = obj, transform, space
    if quaternion:
        target.rotation_mode = "QUATERNION"


def _facing_gate_driver(owner, path, index, expression, target, origin, root, arc=None):
    """Drive a binary facing/plane gate from distance and a camera-local minimum-arc quaternion."""
    curve = owner.driver_add(path) if index is None else owner.driver_add(path, index)
    driver = curve.driver
    driver.type = "SCRIPTED"
    variable = driver.variables.new()
    variable.name, variable.type = "d", "LOC_DIFF"
    for item, obj in zip(variable.targets, (target, origin)):
        item.id, item.transform_space = obj, "WORLD_SPACE"
    _facing_transform_variable(driver, "k", root, "SCALE_X")
    if arc is not None:
        _facing_transform_variable(driver, "qx", arc, "ROT_X", "LOCAL_SPACE", True)
        _facing_transform_variable(driver, "qy", arc, "ROT_Y", "LOCAL_SPACE", True)
    driver.expression = expression


def _facing_lever(ctx):
    """Use a power-of-two offset large enough to retain camera axes near the scene's rest anchors, in meters."""
    if ctx.billboard_lever is not None:
        return ctx.billboard_lever
    scale = _root_scale(ctx.manifest)
    extent = 1.0
    for record in ctx.nodes:
        offset = Vector(_vec((record.entry.get("billboard") or {}).get("anchor"), 3, (0, 0, 0)))
        extent = max(extent, 4.0 * scale * (record.world.translation + offset).length)
    ctx.billboard_lever = 2.0 ** math.ceil(math.log2(extent))
    return ctx.billboard_lever


def _typed_facing_constraints(ctx, record, billboard, kind):
    """Build native constraints and simple expression drivers for explicit axis-aligned typed facing.

    The action remains on the controller. Camera and distance helpers read an independent pre-facing anchor, never
    the constrained output, so nested facing and arbitrary seeks do not accumulate rotations or introduce cycles.
    Optional thresholds are literal source declarations, not engine-specific constants. Singular directions and
    floating-point threshold neighborhoods remain reported limitations; this is not an engine arithmetic certificate.
    """
    obj, target = record.presentation, _billboard_target(ctx)
    obj.rotation_mode = "QUATERNION"
    front, up = _axis(billboard["front"]), _axis(billboard.get("up"))
    origin = _facing_helper(ctx, record, ".mt_facing_origin", record.object)
    if record.anchor is not None:
        c = origin.constraints.new("COPY_LOCATION")
        c.target, c.space_object = record.anchor, ctx.root
        c.owner_space = c.target_space = "CUSTOM"
        c.use_offset = True
    lever = _facing_lever(ctx)
    camera = _facing_helper(ctx, record, ".mt_camera_frame", target)
    _constraint(camera, "COPY_LOCATION", "mt_anchor_position", origin, owner_space="WORLD", target_space="WORLD")
    plane = _facing_helper(ctx, record, ".mt_camera_front", camera)
    plane.location.z = lever
    camera_up = _facing_helper(ctx, record, ".mt_camera_up", camera)
    camera_up.location.y = lever
    _set_prop(obj, "mt_billboard_lever_meters", lever)
    radius = billboard.get("unfacedDistanceSquared")
    cosine = billboard.get("planeFallbackCosine") if billboard.get("aim") == "CameraPosition" else None
    near = "d*d < %.17g*k*k" % float(radius) if radius is not None and radius > 0 else "False"
    arc = None
    cone = "False"
    if cosine is not None:
        arc = _facing_helper(ctx, record, ".mt_camera_arc", target)
        _constraint(arc, "DAMPED_TRACK", "mt_camera_angle", origin, track_axis="TRACK_NEGATIVE_Z")
        cone = "qx*qx+qy*qy <= %.17g" % ((1.0 - float(cosine)) * .5)
    expressions = {"live": "0.0 if (%s) else 1.0" % near,
                   "face": "0.0 if ((%s) or (%s)) else 1.0" % (near, cone),
                   "plane": "0.0 if (%s) else (1.0 if (%s) else 0.0)" % (near, cone)}
    rows = []

    def gated(kind_name, aim, gate="live", **settings):
        """Append a stock constraint and its optional declared binary gate to the saved description."""
        row = _constraint(obj, kind_name, "mt_billboard_%02d" % len(rows), aim, **settings)
        rows.append(row)
        if near != "False" or gate != "live" and cosine is not None:
            _facing_gate_driver(obj.constraints[-1], "influence", None, expressions[gate], target, origin, ctx.root, arc)
        row["gate"] = gate

    def aim_stack(aim, gate):
        """Build the rule against one aim, after any rule-specific reference-frame construction."""
        if kind == "NodeLocked":
            locked = _axis(billboard["lockedAxis"])
            gated("LOCKED_TRACK", aim, gate, lock_axis="LOCK_" + locked[0], track_axis=_track_axis(front))
        elif kind == "DocumentLocked":
            gated("LOCKED_TRACK", aim, gate, lock_axis="LOCK_" + up[0], track_axis=_track_axis(front))
        elif kind.endswith("NodeUp") or kind.endswith("FixedUp"):
            gated("LOCKED_TRACK", aim, gate, lock_axis="LOCK_" + up[0], track_axis=_track_axis(front))
            gated("DAMPED_TRACK", aim, gate, track_axis=_track_axis(front))
        else:
            gated("DAMPED_TRACK", aim, gate, track_axis=_track_axis(front))

    if kind in ("PlaneCamera", "PositionCameraSwung"):
        gated("DAMPED_TRACK", plane, track_axis=_track_axis(front))
        gated("LOCKED_TRACK", camera_up, lock_axis="LOCK_" + front[0], track_axis=_track_axis(up))
        if kind == "PositionCameraSwung":
            gated("DAMPED_TRACK", target, "face", track_axis=_track_axis(front))
    else:
        if kind == "DocumentLocked" or kind.endswith("FixedUp"):
            reference = Vector(billboard["lockedAxis"] if kind == "DocumentLocked" else billboard["up"]).normalized()
            document = _facing_helper(ctx, record, ".mt_document_frame", ctx.root)
            _constraint(document, "COPY_LOCATION", "mt_anchor_position", origin, owner_space="WORLD", target_space="WORLD")
            document_up = _facing_helper(ctx, record, ".mt_document_up", document)
            document_up.location = reference * (lever / _root_scale(ctx.manifest))
            gated("DAMPED_TRACK", document_up, track_axis=_track_axis(up))
        if billboard["aim"] == "CameraPlane":
            aim_stack(plane, "live")
        else:
            aim_stack(target, "face")
            if cosine is not None:
                aim_stack(plane, "plane")

    if kind == "NodeLocked":
        # Locked Track completes a proper frame; restore the original determinant on the unused local axis.
        helper = _facing_insert(ctx, record, ".mt_lock_handedness")
        locked = _axis(billboard["lockedAxis"])
        axis = next(i for i, name in enumerate("XYZ") if name not in (front[0], locked[0]))
        curve = helper.driver_add("scale", axis)
        driver = curve.driver
        driver.type = "SCRIPTED"
        # WORLD_SPACE scale transform variables contain magnitudes, not the reflected determinant. Read the
        # evaluated controller matrix itself so actions, parent inverses and already-faced ancestry all contribute.
        determinant = _matrix_determinant_variables(driver, record.object)
        driver.expression = "-1.0 if (%s) < 0.0 else 1.0" % determinant
        if near != "False":
            # Outside the ball Locked Track erases handedness; inside it the original reflected basis already survives.
            variable = driver.variables.new()
            variable.name, variable.type = "d", "LOC_DIFF"
            for item, source in zip(variable.targets, (target, origin)):
                item.id, item.transform_space = source, "WORLD_SPACE"
            _facing_transform_variable(driver, "k", ctx.root, "SCALE_X")
            driver.expression = "1.0 if (%s) else (-1.0 if (%s) < 0.0 else 1.0)" % (near, determinant)
    if billboard.get("reflection") is not None:
        helper = _facing_insert(ctx, record, ".mt_reflection")
        axis = "XYZ".index(_axis(billboard["reflection"])[0])
        helper.scale[axis] = -1.0
        if near != "False":
            _facing_gate_driver(helper, "scale", axis, "1.0 if (%s) else -1.0" % near, target, origin, ctx.root)
    if near != "False":
        if record.anchor is not None:
            _facing_gate_driver(obj.constraints["mt_billboard_anchor"], "influence", None, expressions["live"],
                                target, origin, ctx.root)
        pivot = _vec(billboard.get("pivot"), 3, (0, 0, 0))
        if record.pivot is not None:
            for index, value in enumerate(pivot):
                if value != 0:
                    _facing_gate_driver(record.pivot, "location", index, "%.17g if (%s) else 0.0" % (value, near),
                                        target, origin, ctx.root)
    _set_prop(obj, "mt_billboard_typed_kind", kind)
    return rows, "native typed %s; stock constraints and simple drivers; source thresholds retained" % kind


def _typed_billboard_constraints(ctx, record, billboard):
    """Constraints on the presentation child for a SceneBillboard; ([rows], note) with no rows when unresolved.

    BlendBillboardConstraints.Typed restates which constraint this builds, for admission and the fidelity rows.
    """
    if ctx is not None and _construction_version(getattr(ctx, "manifest", {})) in (6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17):
        kind = _typed_facing_kind(billboard)
        if kind != "None":
            return _typed_facing_constraints(ctx, record, billboard, kind)
    obj = record.presentation
    if (billboard.get("lockedAxisFrame") is not None or billboard.get("reflection") is not None or
            billboard.get("planeFallbackCosine") is not None or billboard.get("unfacedDistanceSquared") is not None or
            str(billboard.get("roll") or "").lower() in ("nodeup", "cameraswung")):
        return [], "extended facing declaration retained; legacy constraints cannot reproduce it"
    aim = billboard.get("aim")
    rigid = billboard.get("rigid")
    if aim is None or rigid is None:
        return [], "unresolved aim or rotation policy; no constraint (raw mode kept in mt_billboard)"
    aim = _enum(aim, BILLBOARD_AIMS, what="billboard aim")
    if billboard.get("front") is None or billboard.get("up") is None:
        return [], "source front or up is unresolved; no inferred constraint"
    front = _axis(_vec(billboard["front"], 3))
    up = _axis(_vec(billboard["up"], 3))
    if front is None or up is None:
        return [], "front or up is not axis-aligned in node space; no constraint"
    target = _billboard_target(ctx)
    roll = billboard.get("roll")
    if billboard.get("lockedAxis") is not None:
        locked_document = Vector(_vec(billboard["lockedAxis"], 3))
        locked = _axis(record.world.to_3x3().inverted_safe() @ locked_document)
        if locked is None or locked[0] == front[0]:
            return [], "locked axis is not a node axis distinct from the front axis; no constraint"
        return [_constraint(obj, "LOCKED_TRACK", "mt_billboard", target, lock_axis="LOCK_" + locked[0],
                            track_axis=_track_axis(front))], "locked axis"
    if aim == "CameraPosition" and bool(rigid):
        if roll is None:
            return [], "non-minimized camera-position roll is unresolved; no inferred constraint"
        if up[1] < 0 or up[0] == front[0]:
            return [_constraint(obj, "DAMPED_TRACK", "mt_billboard", target, track_axis=_track_axis(front))], \
                "negative or parallel up axis: minimum-arc tracking approximates the roll"
        use_target_z = roll is not None and _enum(roll, BILLBOARD_ROLLS, what="billboard roll") == "Camera"
        return [_constraint(obj, "TRACK_TO", "mt_billboard", target, track_axis=_track_axis(front),
                            up_axis="UP_" + up[0], use_target_z=use_target_z)], "track to target position"
    if aim == "CameraPlane" and bool(rigid) and front == ("Z", 1) and up == ("Y", 1):
        return [_constraint(obj, "COPY_ROTATION", "mt_billboard", target, mix_mode="REPLACE",
                            target_space="WORLD", owner_space="WORLD")], "camera plane"
    note = "minimum-arc rotation" if not bool(rigid) else "camera plane with non-default axes approximated"
    return [_constraint(obj, "DAMPED_TRACK", "mt_billboard", target, track_axis=_track_axis(front))], note


def _legacy_billboard_constraints(ctx, record, mode):
    """Constraints on the presentation child for the legacy normalized +Y-up, +Z-front presentation billboard."""
    obj = record.presentation
    target = _billboard_target(ctx)
    if mode == "CameraPlane":
        return [_constraint(obj, "COPY_ROTATION", "mt_billboard", target, mix_mode="REPLACE",
                            target_space="WORLD", owner_space="WORLD")], "legacy camera plane"
    rows = [_constraint(obj, "COPY_ROTATION", "mt_billboard_reset", ctx.root, mix_mode="REPLACE",
                        target_space="WORLD", owner_space="WORLD"),
            _constraint(obj, "LOCKED_TRACK", "mt_billboard", target, lock_axis="LOCK_Y", track_axis="TRACK_Z")]
    return rows, "legacy axial Y"


def _apply_billboards(ctx):
    """Billboard constraints per node (plan section 1.14 item 11); axes stay in the source basis.

    The constraint, mt_billboard_constraint and mt_billboard_raw_mode go on the presentation child, after any anchor
    constraint; mt_billboard and mt_presentation stay on the controller. The lock-axis mapping uses the node's rest world:
    the presentation child's rest orientation is the controller's.
    """
    for record in ctx.nodes:
        billboard = record.entry.get("billboard")
        presentation = record.entry.get("presentation") or {}
        legacy = _enum(presentation.get("legacyBillboard"), BILLBOARD_MODES, "None", "billboard mode")
        if billboard is not None:
            rows, note = _typed_billboard_constraints(ctx, record, billboard)
        elif legacy != "None":
            rows, note = _legacy_billboard_constraints(ctx, record, legacy)
        else:
            continue
        _set_prop(record.presentation, "mt_billboard_constraint", {"constraints": rows, "note": note})
        if billboard is not None and billboard.get("rawMode") is not None:
            _set_prop(record.presentation, "mt_billboard_raw_mode", int(billboard["rawMode"]))
