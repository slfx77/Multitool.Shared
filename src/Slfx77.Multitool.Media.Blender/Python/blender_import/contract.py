# SPDX-License-Identifier: 0BSD
"""Contract for the Multitool Blender importer."""

import numpy as np


PACKAGE_VERSION = 2
SOURCE_CARRIER_SCHEMA = "multitool.blender-source-carrier/1"
SOURCE_CARRIER_CHUNK_BYTES = 64 * 1024
SOURCE_CARRIER_MAXIMUM_BYTES = 128 * 1024 * 1024
SOURCE_CARRIER_MAXIMUM_JSON_BYTES = 4 * 1024 * 1024
SOURCE_CARRIER_MAXIMUM_ENTRIES = 16384
SOURCE_CARRIER_MAXIMUM_CHUNKS = 16384
BIND_PROJECTION_PACKAGE_VERSION = 3
MINIMUM_BLENDER = (5, 0, 0)
ANIMATION_FPS = 32
ANIMATION_MAXIMUM_FRAME = 1_048_574
ANIMATION_MAXIMUM_KEYS = 1_048_576
ANIMATION_MAXIMUM_BYTES = 128 * 1024 * 1024
ANIMATION_NORMAL_MAXIMUM_BYTES = 64 * 1024 * 1024
ANIMATION_NORMAL_MAXIMUM_JOINTS = 1024
ANIMATION_NORMAL_MAXIMUM_VISITS = 65536
ANIMATION_SOURCE_MAXIMUM_BYTES = 128 * 1024 * 1024
ANIMATION_SOURCE_MAXIMUM_METADATA_BYTES = 4 * 1024 * 1024
ANIMATION_SOURCE_MAXIMUM_VISITS = 1_048_576
ANIMATION_SOURCE_MAXIMUM_DEPTH = 64
ANIMATION_MAXIMUM_QUATERNION_PROOF_NODES = 4_194_304
ANIMATION_MAXIMUM_QUATERNION_PROOF_DEPTH = 32
ANIMATION_COLOR_PROPERTIES = ("MaterialBaseColor", "MaterialSpecularColor", "MaterialAmbientColor", "MaterialEmissiveColor")
ANIMATION_LAYER_PROPERTIES = {"LayerOffsetU": ("Location", 0), "LayerOffsetV": ("Location", 1),
                              "LayerScaleU": ("Scale", 0), "LayerScaleV": ("Scale", 1),
                              "LayerRotation": ("Rotation", 2)}
ANIMATION_PROPERTY_KINDS = ANIMATION_COLOR_PROPERTIES + ("MaterialAlpha", "MaterialEmissiveStrength", "NodeVisibility") + tuple(ANIMATION_LAYER_PROPERTIES)

F32 = np.dtype("<f4")
I32 = np.dtype("<i4")

# Blender's per-mesh UV map limit for uv_layers.new(). Sets at or beyond it
# are written as FLOAT2 corner attributes with the same uv{k} name and are
# sampled through an Attribute node, so materials never depend on the limit.
UV_LAYER_LIMIT = 8

# Bone and empty display length in output meters; cosmetic, never used for deformation.
BONE_DISPLAY_METERS = 0.1

# Normal offset applied to geometry whose material declares a depth bias,
# in output meters at output scale 1 (plan section 1.9: 0.0005 x output scale, inclusive).
DEPTH_BIAS_OFFSET_METERS = 0.0005

# DDS V-flip switch per image container class (design D:629). Off by
# default: no container is flipped until the owner-run probe says so.
V_FLIP_CONTAINERS = frozenset()

# Rigid-bind gate: the largest deviation of an inverse bind's linear Gram
# matrix from identity still treated as a rotation. Equal to the C#
# BlendBindAnalysis.RigidTolerance so admission and import agree; a larger
# deviation takes the helper-empty path. (The NMT gate this replaces
# rejected such binds outright.)
RIGID_BIND_TOLERANCE = 0.0

# The explicit static approximation recipe is separate from the exact rigid gate.
BIND_PROJECTION_TOLERANCE = 1e-5
BIND_PROJECTION_BATCH_VERTICES = 4096
BIND_PROJECTION_BATCH_BYTES = 1024 * 1024
BIND_PROJECTION_MAXIMUM_JOINTS = 65536

# Node-graph property names shared by materials and meshes.
VERTEX_COLOR_LAYER = "Color"
SOURCE_NORMAL_ATTRIBUTE = "mt_source_normal"
CUSTOM_NORMAL_ATTRIBUTE = "custom_normal"  # Blender's own corner custom-normal attribute name
SOURCE_TANGENT_ATTRIBUTE = "mt_source_tangent"


class PackageError(RuntimeError):
    """A package, manifest or stream did not match its declared contract."""


class RawJson(str):
    """The exact text of one JSON value from the manifest, kept verbatim."""

    __slots__ = ()


class AnimationMetadataJson(dict):
    """Keep decoded metadata available to native admission alongside its original bounded JSON spelling."""

    __slots__ = ("_animation_source_json",)

    def __init__(self, decoded, original):
        """Own the top-level object and original text; validation rejects later changes anywhere in its tree."""
        super().__init__(decoded)
        self._animation_source_json = original


# ---------------------------------------------------------------------------
# Import, save and entry point
# ---------------------------------------------------------------------------


def _construction_version(manifest):
    """Version 18 adds coat materials while retaining every gate of its explicit prior construction protocol."""
    version = manifest.get("packageVersion")
    construction = manifest.get("constructionVersion")
    if version == 18 and type(version) is int:
        if type(construction) is not int or not 2 <= construction <= 17:
            raise PackageError("Clearcoat package version 18 requires constructionVersion 2 through 17.")
        return construction
    if construction is not None:
        raise PackageError("constructionVersion is only valid on package version 18.")
    return version


def _evaluation_version(manifest):
    """Resolve the established evaluation layout without letting an older importer ignore new facing semantics."""
    version = _construction_version(manifest)
    evaluation = manifest.get("evaluationVersion")
    if version == 20:
        if (type(version) is not int or manifest.get("packageType") != "multitool.blender-direct-rig/1"
                or type(evaluation) is not int or evaluation != 4):
            raise PackageError("Direct-rig package version 20 requires its exact package type and evaluationVersion 4.")
        return evaluation
    if version in (14, 15, 16, 17):
        if type(evaluation) is not int or evaluation != 4:
            raise PackageError("Package versions 14 through 17 require evaluationVersion 4.")
        return evaluation
    if version in (5, 6, 7, 8, 9, 10, 11, 12, 13) and not isinstance(version, bool):
        if isinstance(evaluation, bool) or not isinstance(evaluation, int) or evaluation not in (2, 3, 4):
            raise PackageError("Package version 5 through 13 requires evaluationVersion 2, 3 or 4.")
        return evaluation
    if evaluation is not None:
        raise PackageError("evaluationVersion requires package version 5 through 17.")
    return version
