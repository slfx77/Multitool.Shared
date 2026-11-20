# SPDX-License-Identifier: 0BSD
"""Scene for the Multitool Blender importer."""

import math
import bpy
from mathutils import Matrix

from .contract import PackageError, _construction_version
from .stored_rest import _verify_armature_evaluated_root
from .values import _matrix_from_row_major, _matrix_to_row_major, _set_prop


# ---------------------------------------------------------------------------
# Scene setup
# ---------------------------------------------------------------------------


def _clear_scene():
    """Delete the factory-startup objects and their orphaned datablocks (moved from NMT)."""
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for collection in (bpy.data.meshes, bpy.data.materials, bpy.data.lights,
                       bpy.data.cameras, bpy.data.images, bpy.data.node_groups):
        for block in list(collection):
            if block.users == 0:
                collection.remove(block)
    # The factory "Collection" is empty now; every object this script makes
    # is linked to the scene collection or to an mt_layer collection.
    for child in list(bpy.context.scene.collection.children):
        if len(child.all_objects) == 0:
            bpy.data.collections.remove(child)


def _apply_scene_settings(manifest):
    """Metric units at scale 1.0 and the Standard view transform (moved from NMT)."""
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.unit_settings.length_unit = "METERS"
    # Game colors are display-referred; AgX would tonemap them. The Standard
    # transform shows the stored values.
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    _set_prop(scene, "mt_name", str(manifest.get("name") or ""))
    _set_prop(scene, "mt_source_format", str(manifest.get("sourceFormat") or ""))
    identity = manifest.get("sourceIdentity")
    if identity is not None:
        _set_prop(scene, "mt_source_identity", str(identity))
    default_scene = manifest.get("defaultScene")
    if default_scene is not None:
        _set_prop(scene, "mt_default_scene", int(default_scene))
    scenes = manifest.get("scenes")
    if scenes:
        _set_prop(scene, "mt_scenes", scenes)


def _root_scale(manifest):
    """The scale baked into the root (meters per unit x export scale)."""
    root = manifest.get("root") or {}
    if root.get("scale") is not None:
        return float(root["scale"])
    units = manifest.get("units") or {}
    return float(units.get("metersPerUnit") or 1.0)


def _make_root(manifest):
    """Create the units/basis root empty carrying the root matrix and metadata."""
    root = manifest.get("root") or {}
    matrix = _matrix_from_row_major(root["matrix"]) if root.get("matrix") is not None else Matrix.Identity(4)
    obj = bpy.data.objects.new("mt_root", None)
    obj.empty_display_type = "PLAIN_AXES"
    obj.empty_display_size = 1.0
    bpy.context.scene.collection.objects.link(obj)
    # The root matrix may contain a non-uniform scale or rotation; storing it
    # through matrix_parent_inverse would hide it, so decompose it onto the
    # object (units/basis roots are scale x rotation, always decomposable).
    obj.rotation_mode = "QUATERNION"
    obj.matrix_world = matrix
    # The manifest contains stored matrix components, while Blender reconstructs its root through object TRS.
    # Certify this complete static value before any hierarchy bound can rely on the declared root envelope.
    # Keep this allowance synchronized with BlendRootPrecision.MaximumNormalizedError; identity is exact.
    bpy.context.view_layer.update()
    evaluated_root = obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).matrix_world
    root_values = _matrix_to_row_major(matrix)
    exact_identity = all(value == (1.0 if index % 5 == 0 else 0.0) for index, value in enumerate(root_values))
    root_allowance = 0.0 if exact_identity else math.nextafter(
        1e-6 * max(1.0, max(abs(value) for value in root_values)), math.inf)
    root_observed = 0.0
    for index, (expected, actual) in enumerate(zip(root_values, _matrix_to_row_major(evaluated_root))):
        difference = abs(actual - expected)
        error = math.nextafter(difference, math.inf) if difference > 0.0 else 0.0
        allowance = 0.0 if index % 4 == 3 else root_allowance
        if not math.isfinite(actual) or not math.isfinite(error) or error > allowance:
            raise PackageError("Evaluated output root component %d exceeds its declared bound (%r > %r)." %
                               (index, error, allowance))
        root_observed = max(root_observed, error)
    if _construction_version(manifest) in (16, 17):
        _verify_armature_evaluated_root(manifest, evaluated_root)
    _set_prop(obj, "mt_name", "mt_root")
    _set_prop(obj, "mt_root_matrix", _matrix_to_row_major(matrix))
    _set_prop(obj, "mt_root_component_error_bound", root_allowance)
    _set_prop(obj, "mt_root_component_error_observed", root_observed)
    _set_prop(obj, "mt_root_scale", _root_scale(manifest))
    if manifest.get("units") is not None:
        _set_prop(obj, "mt_units", manifest["units"])
    if manifest.get("basis") is not None:
        _set_prop(obj, "mt_basis", manifest["basis"])
    if manifest.get("reflectedFaces") is not None:
        _set_prop(obj, "mt_reflected_faces", manifest["reflectedFaces"])
    if manifest.get("fidelity") is not None:
        _set_prop(obj, "mt_fidelity", manifest["fidelity"])
    if manifest.get("sourceIdentity") is not None:
        _set_prop(obj, "mt_source_identity", str(manifest["sourceIdentity"]))
    _set_prop(obj, "mt_source_format", str(manifest.get("sourceFormat") or ""))
    if manifest.get("layerSelection") is not None:
        _set_prop(obj, "mt_layer_selection", manifest["layerSelection"])
    if manifest.get("extras") is not None:
        _set_prop(obj, "mt_extras", manifest["extras"])
    return obj


# ---------------------------------------------------------------------------
# Build context
# ---------------------------------------------------------------------------


class _BuildContext:
    """Every datablock one import creates, keyed by document identity.

    The context is created by main() and passed to every builder; the script
    keeps no module-level mutable state.
    """

    def __init__(self, manifest, package, directory):
        self.manifest = manifest
        self.package = package
        self.directory = directory
        self.root = None                 # the mt_root empty
        self.images = []                 # per document image: bpy image, or None when missing
        self.image_paths = {}            # package member -> one extracted payload
        self.image_variants = {}         # (document image index, alpha mode) -> bpy image
        self.missing = []                # image indices the material being built could not sample
        self.material_keys = []          # per material: vertex-color variant keys, first-use order
        self.materials = {}              # (material index, key) -> bpy material
        self.reverse_winding = []        # per material: whether its primitives' faces are reversed
        self.depth_bias = []             # per material: whether its geometry takes the normal offset
        self.geometry = {}               # (mesh index, primitive index) -> _PrimitiveGeometry
        self.nodes = []                  # per node: _NodeRecord
        self.primitive_objects = []      # (node index, mesh index, primitive index, object) in creation order
        self.armatures = {}              # skin index -> (armature object, bone names by joint)
        self.billboard_target = None     # the mt_billboard_target empty, created on first use
        self.billboard_lever = None      # per-import camera-axis helper distance, computed on first use
        self.weighted_meshes = set()     # mesh datablock names whose vertex weights are written
        self.bind_projections = {}       # skin index -> admitted static recipe and exact source matrices
        self.bind_projection_errors = [] # actual dependency-graph errors, populated only after all guards pass
        self.bind_projection_worlds = None # original double worlds shared by projected skins
        self.animations = []             # validated v4 channels, read before scene mutation
        self.property_targets = {}       # material ordinal -> exact (property kind, source layer ordinal)
        self.property_bindings = {}      # (material ordinal, variant) -> native socket paths and rest values
        self.visibility_enabled = False # separate geometry from controllers when visibility is animated
        self.reflected_face_group = None # one native normal-preserving face-reversal graph
