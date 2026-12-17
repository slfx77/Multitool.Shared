# SPDX-License-Identifier: 0BSD
"""Scene attachments for the Multitool Blender importer."""

import math
import bpy
from mathutils import Matrix, Vector

from .armatures import _bind_skin
from .contract import DEPTH_BIAS_OFFSET_METERS, PackageError
from .scene import _root_scale
from .shape_keys import _apply_shape_keys
from .transforms import _clip_name
from .values import _optional_float, _set_prop


def _camera_scalar(data, name, value):
    """Set one native scalar and reject RNA clamping beyond the declared 2^-22 relative carrier bound."""
    value = float(value)
    if not math.isfinite(value) or value <= 0:
        raise PackageError("Camera %s must be finite and positive." % name)
    limits = data.bl_rna.properties[name]
    allowance = abs(value) * 2.0 ** -22
    if value < limits.hard_min - allowance or value > limits.hard_max + allowance:
        raise PackageError("Blender's camera %s RNA range [%r, %r] cannot retain %r." %
                           (name, limits.hard_min, limits.hard_max, value))
    setattr(data, name, value)
    actual = float(getattr(data, name))
    if not math.isfinite(actual) or abs(actual - value) > allowance:
        raise PackageError("Blender's camera %s carrier cannot retain %r (stored %r)." % (name, value, actual))


def _make_cameras(ctx):
    """Preserve every camera declaration and instance admitted native lenses beneath original node controllers.

    Both formats use local -Z forward and +Y up. Lens distances are already in output meters, so node/root transforms
    move the camera without applying unit conversion to the lens twice. A source camera need not have an instance;
    its native data uses fake_user so saving still retains it. No source active camera exists in this contract.
    """
    cameras = ctx.manifest.get("cameras") or []
    _set_prop(bpy.context.scene, "mt_cameras", cameras)
    ctx.camera_data = []
    for index, entry in enumerate(cameras):
        native = entry.get("native")
        if native is None:
            ctx.camera_data.append(None)
            continue
        kind = native.get("type")
        if kind not in ("PERSP", "ORTHO"):
            raise PackageError("Camera %d has an unsupported native projection." % index)
        if (kind == "PERSP") != (entry.get("perspective") is not None):
            raise PackageError("Camera %d native projection disagrees with its source lens." % index)
        data = bpy.data.cameras.new(str(entry.get("name") or ("camera_%04d" % index)))
        data.use_fake_user = True
        data.type = kind
        data.sensor_fit = "VERTICAL"
        if kind == "PERSP":
            _camera_scalar(data, "sensor_height", 24.0)
            _camera_scalar(data, "lens", native["lensMillimeters"])
        else:
            _camera_scalar(data, "ortho_scale", native["orthographicScale"])
        _camera_scalar(data, "clip_start", native["nearPlane"])
        _camera_scalar(data, "clip_end", native["farPlane"])
        if data.clip_end <= data.clip_start:
            raise PackageError("Camera %d has no representable native clip interval." % index)
        _set_prop(data, "mt_camera_index", index)
        _set_prop(data, "mt_camera", entry)
        _set_prop(data, "mt_camera_aspect_ratio", native.get("aspectRatio"))
        ctx.camera_data.append(data)
    for record in ctx.nodes:
        index = record.entry.get("camera")
        if index is None:
            continue
        _set_prop(record.object, "mt_camera_index", index)
        _set_prop(record.object, "mt_camera", cameras[index])
        data = ctx.camera_data[index]
        if data is None:
            continue
        obj = bpy.data.objects.new(_clip_name(record.object.name + ".mt_camera"), data)
        bpy.context.scene.collection.objects.link(obj)
        obj.parent = record.attach
        obj.matrix_parent_inverse = record.child_inverse.copy()
        _set_prop(obj, "mt_node_index", record.index)
        _set_prop(obj, "mt_camera_index", index)
        record.owned.append(obj)


def _bind_all(ctx):
    """Skins, shape keys and depth-bias offsets on every primitive object, in creation order."""
    meters = DEPTH_BIAS_OFFSET_METERS * _optional_float((ctx.manifest.get("root") or {}).get("optionScale"), 1.0)
    for node_index, mesh_index, primitive_index, obj in ctx.primitive_objects:
        geometry = ctx.geometry[(mesh_index, primitive_index)]
        primitive = ctx.manifest["meshes"][mesh_index]["primitives"][primitive_index]
        skin = ctx.nodes[node_index].entry.get("skin")
        _apply_shape_keys(ctx, obj, geometry, mesh_index, primitive_index)
        if skin is not None:
            _bind_skin(ctx, obj, geometry, primitive, int(skin))
        material = primitive.get("material")
        if material is not None and ctx.depth_bias[int(material)]:
            world = Matrix.Identity(4) if skin is not None else ctx.nodes[node_index].world
            _apply_depth_offset(obj, meters, world, _root_scale(ctx.manifest))


def _apply_depth_offset(obj, meters, world, root_scale):
    """Displace along vertex normals by the admitted offset, converted to the object's local units."""
    axes = [Vector((world[0][column], world[1][column], world[2][column])).length for column in range(3)]
    scale = root_scale * (sum(axes) / 3.0)
    if scale <= 0.0 or not math.isfinite(scale):
        raise PackageError("Object '%s' has no usable scale for its depth-bias offset." % obj.name)
    modifier = obj.modifiers.new(name="mt_depth_bias", type="DISPLACE")
    modifier.direction = "NORMAL"
    modifier.space = "LOCAL"
    modifier.mid_level = 0.0
    modifier.strength = meters / scale
    _set_prop(obj, "mt_depth_bias_offset_meters", meters)
