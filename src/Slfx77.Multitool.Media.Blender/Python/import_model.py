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

Package contract (manifest.json member names read by this script)
------------------------------------------------------------------
The C# records in ``Slfx77.Multitool.Media.Blender/Package`` are the
authority; the names below are their camelCase JSON names, nulls omitted.

Top level: ``packageVersion`` (2 static; 3 bind projection; 4 native numeric animation;
5 retained extended facing; 6 native typed facing; 7 reflected faces; 8 palette native targets;
9 hidden node rest; 10 cameras; 11 source transmission; 12 all-original-animation metadata;
13 explicit per-node direct matrix hierarchy layout with complete indexed bounds;
14 mandatory complete actual stored rest/helper bounds for every skin;
15 original normal-influence corner transport through saved native skin graphs;
16 exact measured evaluated output root shared by every guarded skin;
17 measured true-rest channels; 18 independent clearcoat with constructionVersion naming its unchanged 2-17 protocol;
versions 5Ã¢â‚¬â€œ16 have required ``evaluationVersion`` 2/3/4, with 13Ã¢â‚¬â€œ16 requiring 4), ``name``, ``sourceFormat``,
``sourceIdentity``, ``units{metersPerUnit, provenance, evidence,
declared}``, ``basis{up, forward, right, handedness, normalizedByReader,
provenance, evidence, declared}``, ``root{matrix[16], scale,
metersPerUnit, optionScale, rotation}``, ``layerSelection{mode, ids}``,
``defaultScene``, ``scenes[]{name, rootNodes, extras}``, ``nodes[]``,
``meshes[]``, ``materials[]``, ``images[]``, ``samplers[]``, ``skins[]``,
``layerSets[]``, ``nativeStates[]``, ``animationCount``, ``fidelity[]``,
``extras``. Versions 2 and 3 count animations but carry none. Version 4
requires ``animations[]{sourceIndex,name,durationSeconds,channels,extras,metadata}``.
Version 12 carries every original clip in ``animationSources[]{sourceIndex,name,
outputAnimationIndex,metadata,extras}``, ordered by source index, including clips without numeric
playback. A nonnull output index addresses the executable ``animations`` array exactly. These
records persist once on the scene as ``mt_animation_sources``; absent numeric clips create no action.
Each channel retains ``sourceDomain,sourceTrack,node,property,componentOffset,
width,interpolation,times,values`` and optional ``segmentInterpolations``
(one STEP/LINEAR/CUBICSPLINE policy per key interval). Times and values are
scalar f32 streams; cubic values are key-major incoming/value/outgoing triples.
Rotation channels may declare ``rotationCurve: ComponentPolynomial`` to retain
raw spline amplitudes and signs; the native control curve must remain safely
nonzero before Blender normalizes it. Ordinary quaternion channels retain
their separately certified component-LINEAR/STEP policy. The writer keeps key
signs continuous across adjacent-Float32 LINEAR bridges (each Loop wrap from -q
back to q reverses the sign of the later key and every key after it, so
successive wraps alternate), so neither check exempts a bridge; the writer's
BlendAnimationQuaternionDomain repeats both checks on the same keys before it
publishes a package, and a C# test binds its proof budget, depth limit and
refusal messages to the constants and PackageError literals in this file.

Every buffer is a stream manifest ``{path, componentType, components,
count, byteStride, byteLength}`` naming a little-endian zip entry
``streams/mesh_MMMM_prim_PPPP.<name>.bin``; the names are ``position``
f32x3, ``normal`` f32x3, ``color`` f32x4, ``uv{k}`` f32x2, ``tangent``
f32x4, ``indices`` i32, ``faces.sizes`` and ``faces.corners`` i32,
``points`` i32, ``skin.joints`` i32xN and ``skin.weights`` f32xN,
``morph_TTTT.positions|deltas|normals|tangents`` f32x3 and ``attr_AAAA``
(the attribute's own component type and stride). Images are entries
``images/<sha256>.<ext>`` named by ``images[].path``.

Every enabled affine render-state blend carries
``materials[].renderState.blend.display{family, fit{kind, x1, x2, xa, tmax,
frac, guard}, bound, lit{form, p, s, mmax, tmax, q, r, m, tau, mAlpha,
tauAlpha, bound}}``
(members a form does not use are omitted; ``bound`` is the display error
bound per channel in [0, 1] units, the planned row's observed error).

The members ``payload``, ``extras`` and ``details`` hold verbatim JSON; the
manifest parser keeps their exact text (member order, escaping and number
spelling) and the custom properties store that text unchanged.

Enum values are the shared contract's member names and are matched
case-insensitively. Matrices are 16 numbers in System.Numerics row-major
(row-vector) order and are transposed into mathutils' column-vector
convention.

Blender representation
----------------------
* One empty ``mt_root`` carries the units/basis root matrix; every scene
  object descends from it. The scene stays metric at unit scale 1.0.
* Every node is an object with real parenting under ``mt_root``. A node
  whose mesh has exactly one primitive, no skin and no shear becomes that
  primitive's mesh object; any other node is an empty with one child object
  per primitive. Static v2/v3 shear uses the children's
  ``matrix_parent_inverse`` residual. V4 plain matrix-only nodes instead
  retain their complete local matrix on their own ``matrix_parent_inverse``
  with identity TRS, including when the node owns a single mesh primitive.
  Skinned primitive objects are parented to the
  root with an identity transform, because the skin ignores the node's own
  transform.
* Meshes: one datablock per document primitive, shared by every node that
  instances the mesh. Blender vertices are the used source points when the
  primitive declares point indices (n-gons welded), else the primitive
  vertices. UV maps ``uv{k}``, the ``Color`` attribute (BYTE_COLOR for
  eight-bit sources, FLOAT_COLOR otherwise), custom normals plus the exact
  ``mt_source_normal`` corner attribute, ``mt_source_tangent`` and every
  attribute stream as ``mt_attr_<name>`` are written with ``foreach_set``.
* Skins: one armature per skin under the root; each bone's rest is the
  rigid part of the bind pose, and each pose bone copies its joint node
  object's world transform (or that of a helper empty carrying the
  non-rigid remainder) through a world-space COPY_TRANSFORMS constraint, so
  the deformation is joint_world x inverse_bind as the source defines it.
  Influences become vertex groups with N weights per vertex. Version 3
  bindProjection records supply Float32 bone rests and double source joint
  worlds; they omit the bind remainder deliberately. Every affected static
  instance must pass a measured output-space dependency-graph check before
  save. This does not establish posed fidelity or saved-file readback.
  V4 full affine helpers use ``H = inverse_bind x R`` from the actual stored
  bone rest ``R``; COPY_TRANSFORMS retains shear, and singular binds use a
  finite identity display rest. Native Float32 storage still rounds these
  matrices. Identical shared group palettes are reused; different palettes
  receive isolated mesh data before their original weights are written.
  V4 source-point welding requires exact agreement in base positions,
  stored POSITION morphs and original ordered joint/weight lanes, including
  zero-weight lanes; coincident positions with different point IDs stay distinct.
* V4 numeric actions use 32 frames per source second, independent scalar
  channels and free cubic handles only on cubic intervals. Matrix channels
  address ``matrix_parent_inverse``; each clip has actions for every globally
  animated object and shape-key owner, with explicit rest keys for absent
  channels. The first clip is active; all clips persist as fake-user actions
  on muted NLA tracks.
* Materials are node graphs compiled from the exact render state and the
  ordered texture layers. Blender composites a blended surface as
  ``E + T * Cd`` (an emission or scaled lit term plus a Transparent BSDF) in
  scene-linear light and cannot read the destination (measured on the
  2026-09-25 hop F render), while a render-state blend is the source
  framebuffer's equation on display-encoded values (reverse-engineered for the
  Fallout: New Vegas PC runtime: no sRGB write or read; an 8-bit target
  clamping each blend with HDR off, an FP16 target clamped once for display
  with HDR on; not established for Xbox 360 or PS3 framebuffers). So an enabled
  affine render-state blend draws the display-space fit its
  ``renderState.blend.display`` record declares: per channel, E and T are
  display-space fits of the source's result, computed from the same compiled
  terms evaluated on the display-encoded source (exact where that result is
  affine in the linear destination, otherwise a one-node, two-node or
  saturation-anchored two-node interpolation, the transmission up to the
  record's tmax), and a lit surface whose record carries a lit curve draws
  ``m(As)`` times the lit closure (two Mix Shader factors, so m reaches 2)
  plus a Transparent BSDF of ``tau(As)``, blind to the lit color: a tabulated
  curve, or the generic ``linear`` one (``(m + mAlpha As)^p``, ``(tau +
  tauAlpha As)^p``: the equation's own source scale and transmission raised
  to the exponent the writer chose by its grid-measured lit bound). A color
  component above 1 always arrives through Value nodes, never as a socket
  default. The writer chooses the fit and reports its display error bound in
  the fidelity rows; a package whose enabled affine render-state blend lacks
  the record is refused. Portable Blend and Additive alpha modes (no render
  state) keep glTF's own linear ``E + T * Cd``. Alpha tests mix toward a
  transparent branch, and culling follows cull mode, front face and stencil
  draw mode (culling Blender's front faces reverses the primitive's
  winding). A material gets one datablock per vertex-color variant its
  primitives need (BYTE_COLOR versus FLOAT_COLOR storage, gamma versus
  linear multiplication); ``mt_vertex_color_variant`` names it.
* Images retain a canonical ``CHANNEL_PACKED`` datablock. A separate cached
  ``PREMUL`` interpretation is used only for declared premultiplied color
  samples whose own alpha feeds a portable Blend/Additive base-color path,
  without an active alpha test or affine render-state blend. Disabled
  render-state blends, explicit source layers, opaque materials, data and
  non-base color samples
  retain stored channels. The payload descriptor takes precedence over
  the source descriptor. Each document image can serve both interpretations
  without mutating other materials; payload extraction is shared, source
  identity and metadata are retained on both datablocks, and bytes and
  shader blend equations remain unchanged. PREMUL fidelity rows remain
  Degraded with a 1/255 color allowance and unknown observed error until
  rendered texel and filtering measurements establish a bound.
* Billboards are constraints toward the ``mt_billboard_target`` empty. A camera-facing node (a typed
  billboard, or a legacy presentation billboard) is a controller object that keeps the node identity
  (``mt_node_index``), its exact source transform (decomposed for a node without authored TRS, in every
  package version) and every action, and never a constraint or geometry; its presentation child
  ``<name>.mt_facing`` (``mt_facing_node_index``) holds the facing constraint, preceded by a
  ``COPY_LOCATION`` offset constraint in ``mt_root``'s custom space toward the empty ``<name>.mt_anchor``
  (``mt_anchor_node_index``, under ``mt_root`` at the document-space anchor) when the billboard declares
  a nonzero anchor, and a constant pivot empty ``<name>.mt_pivot`` (``mt_pivot_node_index``) under that
  child carries a nonidentity pivot or shear residual in its never-animated ``matrix_parent_inverse``.
  The node's children and primitives hang below. Blender evaluates the animated basis, then the
  constraints, and descendants read the constrained world, so native actions compose with camera-facing
  presentation without replacing either.
* Layer sets are collections ``mt_layer:<id>`` nested by node ancestry;
  visibility follows the manifest's layer selection.
* Every datablock carries ``mt_name``; native state is ``mt_native``
  (verbatim rows) on the element it describes.

Requires Blender 5.0 or newer (checked before any bpy data call).
"""

import json
import io
import base64
import hashlib
import math
import os
import re
import sys
import tempfile
import zipfile
from contextlib import ExitStack, closing

import numpy as np

import bpy
from mathutils import Matrix, Quaternion, Vector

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
# Startup checks and arguments
# ---------------------------------------------------------------------------


def _require_blender_version():
    """Stop with exit code 2 before any data call when Blender is too old."""
    if tuple(bpy.app.version) < MINIMUM_BLENDER:
        sys.stderr.write(
            "Blender %d.%d.%d or newer is required; running %s\n"
            % (MINIMUM_BLENDER[0], MINIMUM_BLENDER[1], MINIMUM_BLENDER[2],
               bpy.app.version_string))
        sys.stderr.flush()
        sys.exit(2)


def _require_granny_srt_runtime(manifest):
    """Qualify native layout, raw geometry and typed SRT arithmetic before any scene mutation."""
    native = _construction_version(manifest) in (16, 17) or any(isinstance(node, dict) and (node.get("directMatrix") is True
                 or "granny2Transform" in node
                 or node.get("worldComposition") not in (None, "Standard"))
                 for node in manifest.get("nodes") or [])
    native = native or any(isinstance(primitive, dict)
                           and isinstance(primitive.get("normalInfluences"), dict)
                           and "granny2FourWeightBytes" in primitive["normalInfluences"]
                           for mesh in manifest.get("meshes") or [] if isinstance(mesh, dict)
                           for primitive in mesh.get("primitives") or [])
    for clip in manifest.get("animations") or []:
        if not isinstance(clip, dict):
            continue  # Structural validation reports malformed animation declarations.
        metadata = clip.get("metadata")
        if not isinstance(metadata, dict):
            continue
        for channel in metadata.get("channels") or []:
            if not isinstance(channel, dict):
                continue
            if ("grannySrt" in channel or "granny2Srt" in channel
                    or channel.get("interpolation") in ("Granny1Srt", "Granny2Srt")):
                native = True
    if not native:
        return
    build_hash = getattr(bpy.app, "build_hash", b"")
    if isinstance(build_hash, bytes):
        build_hash = build_hash.decode("ascii", errors="replace")
    if tuple(bpy.app.version) != (5, 1, 1) or build_hash != "b70da489d7f4":
        raise PackageError(
            "Qualified Granny SRT export requires Blender 5.1.1 (build b70da489d7f4); "
            "running %s (build %s). No scene data has been created."
            % (bpy.app.version_string, build_hash or "unknown"))


def _parse_arguments(argv):
    """Return (package_path, output_path) from the arguments after ``--``."""
    if "--" in argv:
        args = argv[argv.index("--") + 1:]
    else:
        args = []
    package = None
    output = None
    index = 0
    while index < len(args):
        flag = args[index]
        value = args[index + 1] if index + 1 < len(args) else None
        if flag == "--package" and value is not None:
            package = value
        elif flag == "--output" and value is not None:
            output = value
        else:
            sys.stderr.write("Unrecognized or incomplete argument: %s\n" % flag)
            sys.exit(2)
        index += 2
    if not package or not output:
        sys.stderr.write("Usage: -- --package <zip> --output <staged .blend>\n")
        sys.exit(2)
    return package, output


# ---------------------------------------------------------------------------
# Manifest parsing with verbatim payloads
# ---------------------------------------------------------------------------


# Members whose values are stored verbatim (C# BlenderPackageRawJsonConverter).
_RAW_MEMBERS = frozenset(("payload", "extras", "details"))
# Members parsed in one C-level call because nothing inside them is kept raw
# (raw_decode parses whole objects and arrays, so a raw member's end is
# found at C speed too).
_FAST_MEMBERS = frozenset(("fidelity",))
_WHITESPACE = re.compile(r"[ \t\n\r]*")


def _parse_manifest_text(text, strict_fast_members=False):
    """Parse manifest JSON, keeping the exact text of payload/extras/details values.

    Objects keep member order. A duplicate member name is refused: the C#
    writer never emits one and a last-wins reading could hide a defect.
    """
    decoder = json.JSONDecoder()
    length = len(text)

    def skip(index):
        return _WHITESPACE.match(text, index).end()

    def fail(index, what):
        raise PackageError("manifest.json is malformed at offset %d: %s." % (index, what))

    def leaf(index):
        try:
            return decoder.raw_decode(text, index)
        except json.JSONDecodeError as error:
            fail(index, error.msg)

    def value(index):
        index = skip(index)
        if index >= length:
            fail(index, "unexpected end")
        if text[index] == "{":
            return parse_object(index + 1)
        if text[index] == "[":
            return parse_array(index + 1)
        return leaf(index)

    def parse_object(index):
        result = {}
        index = skip(index)
        if text.startswith("}", index):
            return result, index + 1
        while True:
            index = skip(index)
            if not text.startswith('"', index):
                fail(index, "a member name was expected")
            key, index = leaf(index)
            index = skip(index)
            if not text.startswith(":", index):
                fail(index, "':' was expected")
            index = skip(index + 1)
            if key in result:
                fail(index, "duplicate member '%s'" % key)
            if key in _RAW_MEMBERS:
                _, end = leaf(index)
                result[key] = RawJson(text[index:end])
                index = end
            elif key in _FAST_MEMBERS and not strict_fast_members:
                result[key], index = leaf(index)
            else:
                start = index
                result[key], index = value(index)
                if key == "metadata" and isinstance(result[key], dict):
                    result[key] = AnimationMetadataJson(result[key], text[start:index])
            index = skip(index)
            if text.startswith(",", index):
                index += 1
                continue
            if text.startswith("}", index):
                return result, index + 1
            fail(index, "',' or '}' was expected")

    def parse_array(index):
        result = []
        index = skip(index)
        if text.startswith("]", index):
            return result, index + 1
        while True:
            item, index = value(index)
            result.append(item)
            index = skip(index)
            if text.startswith(",", index):
                index += 1
                continue
            if text.startswith("]", index):
                return result, index + 1
            fail(index, "',' or ']' was expected")

    parsed, end = value(0)
    if skip(end) != length:
        fail(end, "trailing content")
    if not isinstance(parsed, dict):
        fail(0, "the root is not an object")
    return parsed


# ---------------------------------------------------------------------------
# Package reading
# ---------------------------------------------------------------------------


# numpy little-endian dtypes by SceneAttributeComponentType member name.
COMPONENT_DTYPES = {
    "Int8": np.dtype("<i1"), "UInt8": np.dtype("<u1"), "Int16": np.dtype("<i2"),
    "UInt16": np.dtype("<u2"), "Int32": np.dtype("<i4"), "UInt32": np.dtype("<u4"),
    "Int64": np.dtype("<i8"), "UInt64": np.dtype("<u8"), "Float32": np.dtype("<f4"),
    "Float64": np.dtype("<f8"),
}


# ---------------------------------------------------------------------------
# Bounded package transport (construction semantics remain versions 2 through 18)
# ---------------------------------------------------------------------------


class _PagedRows:
    """Read exact ordered semantic pages with one parsed page cached per section.

    References cannot alias pages, repeat ranges or expand one page repeatedly in
    the logical array. The physical 128 MiB budget therefore also bounds the
    logical metadata bytes before any page is parsed. Fidelity updates are sparse
    serialized rows with a separate unchanged 4 MiB retained-text ceiling.
    """

    class _FidelityRow(dict):
        """Carry an internal row identity without adding any serialized metadata member."""

    _package_rows = True

    def __init__(self, package, section, references, occupied):
        self._package = package
        self._section = section
        self._references = references
        self._count = 0
        self._cached_index = None
        self._cached_rows = None
        self._updates = {}
        self._update_bytes = 0
        if not isinstance(references, list) or len(references) > SOURCE_CARRIER_MAXIMUM_ENTRIES:
            raise PackageError("Invalid transport page references.")
        for ordinal, reference in enumerate(references):
            if not isinstance(reference, dict) or set(reference) != {"path", "first", "count", "byteLength"}:
                raise PackageError("Invalid transport page declaration.")
            path = reference["path"]
            if (path != "metadata/%s-%04d.json" % (section, ordinal) or path in occupied
                    or type(reference["first"]) is not int or reference["first"] != self._count
                    or type(reference["count"]) is not int or reference["count"] < 1
                    or type(reference["byteLength"]) is not int
                    or not 1 <= reference["byteLength"] <= SOURCE_CARRIER_MAXIMUM_JSON_BYTES
                    or reference["count"] > reference["byteLength"] // 2
                    or package._physical_length(path) != reference["byteLength"]):
                raise PackageError("Transport pages must be unique, exact-length and contiguous.")
            occupied.add(path)
            self._count += reference["count"]
            if self._count > ANIMATION_SOURCE_MAXIMUM_VISITS:
                raise PackageError("Transport row count exceeds the existing metadata work domain.")

    def __len__(self):
        return self._count

    def _load(self, page_index):
        if self._cached_index != page_index:
            reference = self._references[page_index]
            parsed = self._package._read_transport_json(reference["path"])
            if set(parsed) != {self._section}:
                raise PackageError("Transport page has unexpected sections.")
            values = parsed[self._section]
            if (not isinstance(values, list) or len(values) != reference["count"]
                    or any(not isinstance(row, dict) for row in values)):
                raise PackageError("Transport page row count/type does not match its declaration.")
            self._cached_index, self._cached_rows = page_index, values
        return self._cached_rows

    def _row(self, index, row):
        changed = self._updates.get(index)
        result = json.loads(changed) if changed is not None else row
        if self._section == "fidelity":
            result = self._FidelityRow(result)
            result._transport_row_index = index
        return result

    def __iter__(self):
        for page_index, reference in enumerate(self._references):
            for ordinal, row in enumerate(self._load(page_index)):
                yield self._row(reference["first"] + ordinal, row)

    def __getitem__(self, index):
        if type(index) is not int or not 0 <= index < self._count:
            raise IndexError("Transport row index is outside its declared section.")
        low, high = 0, len(self._references)
        while low + 1 < high:
            middle = (low + high) // 2
            if self._references[middle]["first"] <= index:
                low = middle
            else:
                high = middle
        reference = self._references[low]
        return self._row(index, self._load(low)[index - reference["first"]])

    def replace(self, index, row):
        """Retain the existing bind verifier's measured fidelity update after its source page is evicted."""
        if self._section != "fidelity" or type(index) is not int or not 0 <= index < self._count or not isinstance(row, dict):
            raise PackageError("Invalid sparse fidelity update.")
        text = _json(row)
        total = self._update_bytes - len(self._updates.get(index, "").encode("utf-8")) + len(text.encode("utf-8"))
        if total > SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
            raise PackageError("Sparse fidelity updates exceed the unchanged 4 MiB metadata allowance.")
        self._updates[index], self._update_bytes = text, total

    def json_text(self, indices=None):
        """Serialize one bounded native property, optionally selecting original ordinals for its owner."""
        result = io.StringIO()
        result.write("[")
        length = 2
        selected = self if indices is None else (self[index] for index in indices)
        for index, row in enumerate(selected):
            text = _json(row)
            length += (1 if index else 0) + len(text.encode("utf-8"))
            if length > SOURCE_CARRIER_MAXIMUM_BYTES:
                raise PackageError("Reconstructed metadata text exceeds the unchanged 128 MiB source domain.")
            if index:
                result.write(",")
            result.write(text)
        result.write("]")
        return result.getvalue()


class _PackedRangeReader:
    """Own a ZIP_STORED member handle while exposing only one checked logical stream range."""

    def __init__(self, source, offset, length):
        self._source, self._remaining = source, length
        try:
            source.seek(offset)
        except Exception:
            source.close()
            raise

    def read(self, size=-1):
        if size is None or size < 0:
            size = self._remaining
        data = self._source.read(min(size, self._remaining))
        if not data and self._remaining:
            raise PackageError("Packed source range ended before its declared length.")
        self._remaining -= len(data)
        return data

    def close(self):
        self._source.close()

    def __enter__(self):
        return self

    def __exit__(self, _kind, _value, _traceback):
        self.close()


def _transport_json_guard(text):
    """Bound nesting/work before decoding a page; escaped strings do not contribute structural tokens."""
    depth = visits = 0
    in_string = escaped = False
    for character in text:
        if in_string:
            if escaped:
                escaped = False
            elif character == "\\":
                escaped = True
            elif character == '"':
                in_string = False
            continue
        if character == '"':
            in_string = True
            visits += 1
        elif character in "[{":
            depth += 1
            visits += 1
            if depth > ANIMATION_SOURCE_MAXIMUM_DEPTH:
                raise PackageError("Transport metadata exceeds the existing nesting limit.")
        elif character in "]}":
            depth -= 1
        elif character in ",:":
            visits += 1
        if visits > ANIMATION_SOURCE_MAXIMUM_VISITS:
            raise PackageError("Transport metadata exceeds the existing per-page work limit.")


def _transport_validate_descriptors(value, ranges):
    """Check only executable descriptors, never interpreting opaque extras/payload JSON as stream bindings."""
    pending = [value]
    visits = 0
    while pending:
        item = pending.pop()
        visits += 1
        if visits > ANIMATION_SOURCE_MAXIMUM_VISITS:
            raise PackageError("Transport descriptor traversal exceeds its bounded metadata work domain.")
        if isinstance(item, dict):
            if "path" in item and "componentType" in item:
                if set(item) != {"path", "componentType", "components", "count", "byteStride", "byteLength"}:
                    raise PackageError("Invalid executable stream descriptor in bounded transport.")
                declared = item.get("byteLength")
                span = ranges.get(item.get("path"))
                if type(declared) is not int or span is None or declared != span[1]:
                    raise PackageError("Executable stream length differs from its retained packed range.")
            else:
                pending.extend(child for key, child in item.items() if key not in _RAW_MEMBERS and key != "metadata")
        elif isinstance(item, list):
            pending.extend(item)


def _read_transport_manifest(package, wrapper):
    """Unwrap only a fully bounded v19 transport; preserve every original semantic-version check."""
    if set(wrapper) != {"packageVersion", "transportVersion", "manifest", "sections", "streamRanges"} or type(wrapper.get("transportVersion")) is not int or wrapper["transportVersion"] != 1:
        raise PackageError("Unsupported bounded package transport envelope.")
    manifest = wrapper["manifest"]
    sections = wrapper["sections"]
    if (not isinstance(manifest, dict) or type(manifest.get("packageVersion")) is not int
            or not 2 <= manifest["packageVersion"] <= 18 or not isinstance(sections, dict)
            or not {"meshes", "fidelity"} <= set(sections) <= {
                "meshes", "fidelity", "materials", "images", "nativeStates", "scenes", "layerSets", "samplers", "cameras"}
            or any(manifest.get(section) != [] for section in sections)
            or wrapper["streamRanges"] != "streams/ranges.json"):
        raise PackageError("Transport must retain the original construction schema and page only its declared row arrays.")
    table = package._read_transport_json(wrapper["streamRanges"])
    if (set(table) != {"schemaVersion", "path", "byteLength", "ranges"}
            or type(table.get("schemaVersion")) is not int or table["schemaVersion"] != 1
            or table.get("path") != "streams/packed.bin" or type(table.get("byteLength")) is not int
            or table["byteLength"] != package._physical_length(table["path"])
            or package._zip.getinfo(table["path"]).compress_type != zipfile.ZIP_STORED
            or not isinstance(table.get("ranges"), list)):
        raise PackageError("Invalid packed stream table or physical member.")
    ranges, end = {}, 0
    for row in table["ranges"]:
        if (not isinstance(row, list) or len(row) != 3 or not isinstance(row[0], str)
                or not row[0].startswith("streams/") or len(row[0]) > 1024 or row[0] in ranges
                or row[0] in package._names or type(row[1]) is not int or row[1] != end
                or type(row[2]) is not int or row[2] < 0 or row[2] > table["byteLength"] - end):
            raise PackageError("Packed ranges must have unique identities and exact contiguous coverage.")
        ranges[row[0]] = (end, row[2])
        end += row[2]
    if end != table["byteLength"]:
        raise PackageError("Packed ranges do not cover the complete original stream member.")
    occupied = {"manifest.json", "source/model-document.json", table["path"], wrapper["streamRanges"]}
    paged = {section: _PagedRows(package, section, references, occupied)
             for section, references in sections.items()}
    # Read every metadata page once and validate every executable range before native construction.
    _transport_validate_descriptors(manifest, ranges)
    for section, rows in paged.items():
        for row in rows:
            if section == "meshes":
                _transport_validate_descriptors(row, ranges)
    package._ranges = ranges
    manifest.update(paged)
    return manifest


class Package:
    """Reads manifest and streams from the package zip by entry path."""

    def __init__(self, path):
        try:
            self._zip = zipfile.ZipFile(path, "r")
        except (OSError, zipfile.BadZipFile) as error:
            raise PackageError("The package '%s' cannot be opened: %s" % (path, error))
        self._names = frozenset(self._zip.namelist())
        self._ranges = {}

    def close(self):
        """Close the underlying archive."""
        self._zip.close()

    def has(self, name):
        """Whether an entry exists under exactly this path."""
        return name in self._names or name in self._ranges

    def read(self, name):
        """Return an entry's bytes or raise a PackageError naming the entry."""
        if name in self._ranges:
            offset, length = self._ranges[name]
            with _PackedRangeReader(self._zip.open("streams/packed.bin", "r"), offset, length) as source:
                return source.read()
        if name not in self._names:
            raise PackageError("The package has no entry '%s'." % name)
        return self._zip.read(name)

    def _physical_length(self, name):
        """Inspect physical entry length without loading data or accepting logical aliases."""
        return self._zip.getinfo(name).file_size if name in self._names else -1

    def _read_transport_json(self, name):
        """Validate the unchanged per-JSON allocation/work bounds before decoding one physical member."""
        if not 0 <= self._physical_length(name) <= SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
            raise PackageError("Missing or oversized transport JSON member: " + name)
        try:
            text = self._zip.read(name).decode("utf-8")
        except UnicodeDecodeError as error:
            raise PackageError("Transport JSON is not UTF-8: %s" % error)
        _transport_json_guard(text)
        return _parse_manifest_text(text, strict_fast_members=True)

    def read_manifest(self):
        """Parse ordinary semantic JSON or a completely bounded lossless transport wrapper."""
        _check_source_carrier_budget(self)
        try:
            text = self.read("manifest.json").decode("utf-8")
        except UnicodeDecodeError as error:
            raise PackageError("manifest.json is not UTF-8: %s" % error)
        _transport_json_guard(text)
        manifest = _parse_manifest_text(text)
        if manifest.get("packageVersion") == 19:
            return _read_transport_manifest(self, manifest)
        return manifest

    def open_stream(self, stream, component_type, components, count, what):
        """Open a checked packed stream for bounded sequential reads; the caller owns its lifetime."""
        path = _stream_path(stream, what)
        dtype = COMPONENT_DTYPES[component_type]
        stride = components * dtype.itemsize
        if (str(stream.get("componentType")) != component_type
                or _optional_int(stream.get("components")) != components
                or _optional_int(stream.get("count")) != count
                or _optional_int(stream.get("byteStride")) != stride
                or _optional_int(stream.get("byteLength")) != count * stride):
            raise PackageError("%s has a mismatched packed stream declaration." % what)
        if path in self._ranges:
            offset, length = self._ranges[path]
            if length != count * stride:
                raise PackageError("%s has mismatched packed range bytes." % what)
            return _PackedRangeReader(self._zip.open("streams/packed.bin", "r"), offset, length)
        if path not in self._names or self._zip.getinfo(path).file_size != count * stride:
            raise PackageError("%s has missing or mismatched encoded bytes." % what)
        return self._zip.open(path, "r")

    def read_stream(self, stream, component_type, components, count, what):
        """Read one packed stream as an (count, components) array after checking its manifest.

        The declared component type, components, count, stride and byte
        length must all agree with what the caller requires; the entry's
        size must equal the declared byte length.
        """
        path = _stream_path(stream, what)
        declared_type = str(stream.get("componentType"))
        if declared_type != component_type:
            raise PackageError("%s is %s; %s is required." % (what, declared_type, component_type))
        dtype = COMPONENT_DTYPES[component_type]
        if _optional_int(stream.get("components")) != components:
            raise PackageError("%s declares %s components; %d are required."
                               % (what, stream.get("components"), components))
        if _optional_int(stream.get("count")) != count:
            raise PackageError("%s declares %s tuples; %d are required." % (what, stream.get("count"), count))
        stride = components * dtype.itemsize
        if _optional_int(stream.get("byteStride")) != stride:
            raise PackageError("%s declares stride %s; %d is required." % (what, stream.get("byteStride"), stride))
        data = self.read(path)
        if len(data) != count * stride or _optional_int(stream.get("byteLength")) != len(data):
            raise PackageError("%s has %d bytes; %d are declared and %d required."
                               % (what, len(data), _optional_int(stream.get("byteLength"), -1), count * stride))
        values = np.frombuffer(data, dtype=dtype)
        return values.reshape((count, components)) if components != 1 else values

    def read_tuples(self, stream, what):
        """Read a possibly padded attribute stream as (count, components) values of its own type."""
        path = _stream_path(stream, what)
        component_type = str(stream.get("componentType"))
        dtype = COMPONENT_DTYPES.get(component_type)
        if dtype is None:
            raise PackageError("%s has the unknown component type '%s'." % (what, component_type))
        components = _optional_int(stream.get("components"), 0)
        count = _optional_int(stream.get("count"), -1)
        stride = _optional_int(stream.get("byteStride"), 0)
        if not 1 <= components <= 16 or count < 0 or stride < components * dtype.itemsize:
            raise PackageError("%s declares an impossible layout (%s x %d, stride %d)."
                               % (what, component_type, components, stride))
        data = self.read(path)
        if len(data) != count * stride or _optional_int(stream.get("byteLength")) != len(data):
            raise PackageError("%s has %d bytes; %d are declared." % (what, len(data), count * stride))
        rows = np.frombuffer(data, dtype=np.uint8).reshape((count, stride))
        packed = np.ascontiguousarray(rows[:, :components * dtype.itemsize])
        return packed.view(dtype).reshape((count, components))

    def extract(self, name, directory):
        """Write one entry into a directory (flat file name) and return its path."""
        data = self.read(name)
        target = os.path.join(directory, os.path.basename(name.replace("\\", "/")))
        with open(target, "wb") as handle:
            handle.write(data)
        return target


def _stream_path(stream, what):
    """The entry path of a stream manifest; refuses a missing or non-relative path."""
    if not isinstance(stream, dict):
        raise PackageError("%s has no stream manifest." % what)
    path = stream.get("path")
    if not isinstance(path, str) or not path or path.startswith("/") or "\\" in path or ".." in path.split("/"):
        raise PackageError("%s names the invalid entry %r." % (what, path))
    return path


# ---------------------------------------------------------------------------
# Manifest value helpers
# ---------------------------------------------------------------------------


def _json(value):
    """Compact JSON text for a custom property; RawJson values are embedded verbatim."""
    if getattr(value, "_package_rows", False):
        return value.json_text()
    parts = []
    _json_write(value, parts)
    return "".join(parts)


def _json_write(value, out):
    """Append one value's compact JSON text, preserving dict order."""
    if isinstance(value, RawJson):
        out.append(str(value))
    elif isinstance(value, dict):
        if getattr(value, "_animation_source_json", None) is not None:
            out.append(_animation_sources_original_json(value))
            return
        out.append("{")
        for position, (key, item) in enumerate(value.items()):
            if position:
                out.append(",")
            out.append(json.dumps(str(key), ensure_ascii=False))
            out.append(":")
            _json_write(item, out)
        out.append("}")
    elif isinstance(value, (list, tuple)) or getattr(value, "_package_rows", False):
        out.append("[")
        for position, item in enumerate(value):
            if position:
                out.append(",")
            _json_write(item, out)
        out.append("]")
    else:
        out.append(json.dumps(value, ensure_ascii=False, allow_nan=False))


def _enum(value, allowed, default=None, what="value"):
    """Match an enum spelled by name (any case) against the allowed names."""
    if value is None:
        if default is not None:
            return default
        raise PackageError("A required %s enum is missing." % what)
    text = str(value).replace("_", "").replace("-", "").lower()
    for candidate in allowed:
        if candidate.lower() == text:
            return candidate
    raise PackageError("Unknown %s '%s'; expected one of %s." % (what, value, ", ".join(allowed)))


def _vec(value, count, default=None):
    """Return a tuple of ``count`` floats from a list or an x/y/z/w object."""
    if value is None:
        if default is not None:
            return tuple(float(component) for component in default)
        raise PackageError("A required %d-component vector is missing." % count)
    if isinstance(value, dict):
        lowered = {str(key).lower(): component for key, component in value.items()}
        keys = ("x", "y", "z", "w")[:count]
        missing = [key for key in keys if key not in lowered]
        if missing:
            raise PackageError("Vector object lacks component(s) %s." % ", ".join(missing))
        return tuple(float(lowered[key]) for key in keys)
    values = [float(component) for component in value]
    if len(values) != count:
        raise PackageError("Expected a %d-component vector, found %d values." % (count, len(values)))
    return tuple(values)


def _matrix_from_row_major(values):
    """Transpose 16 System.Numerics row-vector values into a mathutils Matrix.

    Moved from NMT (_flat_matrix): the manifest stores M11..M44 in row-major
    order with translation in M41..M43, so Blender receives translation in
    the final column.
    """
    values = [float(component) for component in (values or [])]
    if len(values) != 16:
        raise PackageError("A matrix requires exactly 16 components; found %d." % len(values))
    return Matrix((
        (values[0], values[4], values[8], values[12]),
        (values[1], values[5], values[9], values[13]),
        (values[2], values[6], values[10], values[14]),
        (values[3], values[7], values[11], values[15]),
    ))


def _matrix_to_row_major(matrix):
    """Inverse of _matrix_from_row_major, for storing exact values as properties."""
    return [float(matrix[row][column]) for column in range(4) for row in range(4)]


def _trs_from_manifest(trs):
    """Return (translation Vector, rotation Quaternion, scale Vector) from a trs object."""
    translation = Vector(_vec(trs.get("translation"), 3, (0.0, 0.0, 0.0)))
    x, y, z, w = _vec(trs.get("rotation"), 4, (0.0, 0.0, 0.0, 1.0))
    rotation = Quaternion((w, x, y, z))
    scale = Vector(_vec(trs.get("scale"), 3, (1.0, 1.0, 1.0)))
    return translation, rotation, scale


def _optional_float(value, default):
    """Read an optional finite number."""
    return default if value is None else float(value)


def _optional_int(value, default=None):
    """Read an optional integer, accepting JSON numbers spelled as floats."""
    if value is None:
        return default
    return int(value)


def _set_prop(owner, name, value):
    """Store a custom property; dictionaries and lists are stored as JSON text, None is skipped."""
    if value is None:
        return
    if getattr(value, "_package_rows", False):
        owner[name] = value.json_text()
    elif isinstance(value, (dict, list, tuple)) and not _is_number_list(value):
        owner[name] = _json(value)
    elif isinstance(value, tuple):
        owner[name] = list(value)
    else:
        owner[name] = value


def _is_number_list(value):
    """Whether a list/tuple holds only numbers (storable as an ID property array)."""
    if isinstance(value, dict) or len(value) == 0:
        return False
    return all(isinstance(item, (int, float)) and not isinstance(item, bool) for item in value)


def _progress(message):
    """Write one progress line to stderr (stdout carries the JSON summary)."""
    sys.stderr.write(message + "\n")
    sys.stderr.flush()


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
# Images
# ---------------------------------------------------------------------------


# Layer roles whose samples are colors (sRGB images); every other role reads
# data (Non-Color). Mirrors BlenderPackageImageMapper.IsColorRole.
COLOR_ROLES = ("BaseColor", "Glow", "Detail", "Dark", "Decal", "LightMap",
               "SpecularColor", "Environment")


def _image_color_space(entry, image_index):
    """Blender color space for one image from the manifest's role-derived value.

    ``sRGB`` and ``Non-Color`` are used as declared. ``Mixed`` (bound by
    both color and data roles) loads as sRGB; data bindings then re-encode
    the sample in the node graph. Alpha-mode variants retain that same
    color space. An unbound image (no value) follows its descriptor's declared color space.
    """
    original = entry.get("descriptor") or {}
    selected = entry.get("payloadDescriptor") or {}
    if (entry.get("packing") == "Derivation" and
            (original.get("pixelFormatNamespace"), original.get("pixelFormatCode")) in (("DXGI", "84"), ("FourCC", "BC5S")) and
            selected.get("pixelFormatNamespace") == "OpenEXR" and selected.get("pixelFormatCode") == "FLOAT"):
        # Signed numeric lanes cannot round-trip through a color transform, including on a mixed-role image.
        return "Non-Color"
    declared = entry.get("colorSpace")
    if declared is not None:
        text = str(declared).replace("-", "").replace("_", "").replace(" ", "").lower()
        if text in ("srgb", "mixed"):
            return "sRGB"
        if text == "noncolor":
            return "Non-Color"
        raise PackageError("Image %d declares the unknown color space '%s'." % (image_index, declared))
    descriptor = entry.get("payloadDescriptor") or entry.get("descriptor") or {}
    if str(descriptor.get("colorSpace") or "").lower() == "linear":
        return "Non-Color"
    return "sRGB"


def _image_alpha_mode(entry, material=None, portable_base=False):
    """Select the image interpretation for a specific sample, without changing its payload.

    PREMUL requires declared premultiplied bytes, a color base sample whose alpha
    feeds portable Blend/Additive, and no active alpha test or affine render-state
    blend. Explicit source layers, data, non-base, opaque and unbound samples
    use CHANNEL_PACKED: layer swizzles/equations need not preserve sample alpha. The
    payload descriptor takes precedence over the source descriptor. This selects
    an interpretation; it does not certify Blender's rendered color accuracy.
    """
    descriptor = entry.get("payloadDescriptor") or entry.get("descriptor") or {}
    if (not portable_base or material is None or material.get("source") is not None or
            str(descriptor.get("alphaMeaning") or "").lower() != "premultiplied" or
            _image_color_space(entry, -1) == "Non-Color"):
        return "CHANNEL_PACKED"
    state = material.get("renderState") or {}
    alpha_test = state.get("alphaTest")
    if alpha_test is not None and bool(alpha_test.get("enabled", True)):
        return "CHANNEL_PACKED"
    mode = _enum(material.get("alphaMode"), ALPHA_MODES, "Opaque", "alpha mode")
    if mode not in ("Blend", "Additive"):
        return "CHANNEL_PACKED"
    blend = state.get("blend")
    if blend is not None and (not bool(blend.get("enabled", True)) or _compile_blend_state(blend)[0] == "Affine"):
        return "CHANNEL_PACKED"
    return "PREMUL"


def _material_layers(material):
    """The material's ordered source layers (only a source declaration carries layers)."""
    return (material.get("source") or {}).get("layers") or []


def _load_images(ctx):
    """Load canonical packed-texel images by document index; material-specific variants are lazy.

    A missing image (manifest entry with ``missing``) yields None and no
    datablock. Two document images sharing one payload become two Blender
    images (one per document image) loaded from the same extracted file.
    The source payload is extracted once even when several document images or
    alpha modes use it. Canonical images remain CHANNEL_PACKED for metadata and
    unbound/data sampling. Additional modes never mutate these datablocks.
    """
    images = []
    ctx.image_paths = {}
    ctx.image_variants = {}
    for index, entry in enumerate(ctx.manifest.get("images") or []):
        if entry.get("missing") is not None or not entry.get("path"):
            if entry.get("missing") is None:
                raise PackageError("Image %d has neither a stored payload nor a missing reason." % index)
            images.append(None)
            continue
        image = _load_image_variant(ctx, index, entry, "CHANNEL_PACKED")
        image.use_fake_user = True
        ctx.image_variants[index, "CHANNEL_PACKED"] = image
        images.append(image)
    return images


def _validate_image_buffer(image, entry, index):
    """Require a usable bounded RGBA buffer without copying it or claiming numerical fidelity.

    The 32-Mpixel allowance bounds Blender's four float32 lanes to 512 MiB.
    Original and selected descriptors stay distinct; an empty selected descriptor
    never silently borrows the original container's dimensions.
    """
    dimensions = image.size
    if len(dimensions) != 2:
        raise PackageError("Image %d has an invalid native dimension vector." % index)
    width, height = dimensions
    maximum_pixels = 32 * 1024 * 1024
    if (type(width) is not int or type(height) is not int or width <= 0 or height <= 0
            or width > 32768 or height > 32768 or width * height > maximum_pixels):
        raise PackageError("Image %d has empty or oversized native dimensions." % index)
    if len(image.pixels) != width * height * 4:
        raise PackageError("Image %d has an empty or inconsistent native RGBA buffer." % index)
    selected = entry.get("payloadDescriptor")
    if entry.get("packing") in ("StandardPayload", "Derivation") and selected is None:
        raise PackageError("Image %d has no selected payload descriptor." % index)
    descriptor = selected if selected is not None else entry.get("descriptor")
    if descriptor is not None:
        if not isinstance(descriptor, dict):
            raise PackageError("Image %d has an invalid selected descriptor." % index)
        for name, actual in (("width", width), ("height", height)):
            declared = descriptor.get(name)
            if declared is not None and (type(declared) is not int or declared <= 0 or declared != actual):
                raise PackageError("Image %d native %s differs from its selected descriptor." % (index, name))


def _load_image_variant(ctx, index, entry, alpha_mode):
    """Load and pack one privately owned interpretation, retaining source identity and metadata."""
    name = str(entry.get("name") or ("image_%04d" % index))
    entry_path = _stream_path({"path": entry.get("path")}, "image %d" % index)
    path = ctx.image_paths.get(entry_path)
    if path is None:
        path = ctx.package.extract(entry_path, ctx.directory)
        ctx.image_paths[entry_path] = path
    if entry.get("byteLength") is not None and os.path.getsize(path) != int(entry["byteLength"]):
        raise PackageError("Image %d ('%s') holds %d bytes; %s are declared."
                           % (index, name, os.path.getsize(path), entry["byteLength"]))
    image = bpy.data.images.load(path, check_existing=False)
    try:
        _validate_image_buffer(image, entry, index)
    except Exception:
        bpy.data.images.remove(image, do_unlink=True)
        raise
    image.name = name if alpha_mode == "CHANNEL_PACKED" else name + " [" + alpha_mode + "]"
    color_space = _image_color_space(entry, index)
    image.colorspace_settings.name = color_space
    image.alpha_mode = alpha_mode
    image.pack()
    image.filepath_raw = "//mt_images/" + os.path.basename(entry_path)
    _set_prop(image, "mt_name", name)
    _set_prop(image, "mt_image_index", index)
    _set_prop(image, "mt_sha256", str(entry.get("sha256") or "").lower())
    _set_prop(image, "mt_source_container", str(entry.get("container") or ""))
    _set_prop(image, "mt_color_space", color_space)
    _set_prop(image, "mt_role_color_space", entry.get("colorSpace"))
    _set_prop(image, "mt_alpha_mode", alpha_mode)
    for key, prop in (("packing", "mt_packing"), ("originalContainer", "mt_original_container"),
                      ("descriptor", "mt_descriptor"), ("payloadDescriptor", "mt_payload_descriptor"),
                      ("origin", "mt_origin"), ("location", "mt_source_location"),
                      ("standardPayloadNote", "mt_standard_payload_note"),
                      ("standardPayloadEvidence", "mt_standard_payload_evidence"),
                      ("derivation", "mt_derivation"), ("displayTransforms", "mt_display_transforms"),
                      ("legacyMipLevelCount", "mt_legacy_mip_level_count"), ("extras", "mt_extras")):
        value = entry.get(key)
        if value is not None and value != []:
            _set_prop(image, prop, value)
    return image


def _image_variant(ctx, image_index, alpha_mode):
    """Return the cached interpretation for one document image; missing images never create a variant."""
    image = ctx.images[image_index]
    if image is None or alpha_mode == "CHANNEL_PACKED":
        return image
    if alpha_mode != "PREMUL":
        raise PackageError("Unsupported image alpha interpretation '%s'." % alpha_mode)
    key = (image_index, alpha_mode)
    if key not in ctx.image_variants:
        entry = ctx.manifest["images"][image_index]
        ctx.image_variants[key] = _load_image_variant(ctx, image_index, entry, alpha_mode)
    return ctx.image_variants[key]


# ---------------------------------------------------------------------------
# Material enums (names match the Core enums; matching is case-insensitive)
# ---------------------------------------------------------------------------


LAYER_ROLES = ("BaseColor", "Normal", "Specular", "SpecularColor", "Glow", "Parallax",
               "Environment", "EnvironmentMask", "Detail", "Dark", "Decal", "LightMap",
               "Occlusion", "MetallicRoughness", "Transmission", "Clearcoat", "ClearcoatRoughness", "ClearcoatNormal")
BLEND_INPUTS = ("Zero", "SourceColor", "DestinationColor", "SourceAlpha",
                "DestinationAlpha", "SourceAlphaSaturate")
BLEND_OPERATIONS = ("Add", "Subtract", "ReverseSubtract", "Min", "Max")
COMPARE_FUNCTIONS = ("Never", "Less", "Equal", "LessEqual", "Greater", "NotEqual",
                     "GreaterEqual", "Always")
TEXTURE_CHANNELS = ("Red", "Green", "Blue", "Alpha", "Zero", "One")
WRAP_MODES = ("Repeat", "ClampToEdge", "MirroredRepeat")
TEXTURE_FILTERS = ("Automatic", "Nearest", "Linear", "NearestMipmapNearest",
                   "LinearMipmapNearest", "NearestMipmapLinear", "LinearMipmapLinear")
ALPHA_MODES = ("Opaque", "Mask", "Blend", "Additive")
LIGHTING_MODELS = ("Lambert", "MetallicRoughness", "Phong", "BlinnPhong")
CULL_MODES = ("None", "Front", "Back", "FrontAndBack")
FACE_WINDINGS = ("CounterClockwise", "Clockwise")
STENCIL_DRAW_MODES = ("CounterClockwise", "Clockwise", "Both")
VERTEX_COLOR_SOURCES = ("Ignore", "Emissive", "AmbientDiffuse")
VERTEX_LIGHTING_MODES = ("Emissive", "EmissiveAmbientDiffuse")
NORMAL_GREENS = ("Up", "Down")
COLOR_SPACES = ("Unknown", "Srgb", "Linear")
# Display-space blend records (renderState.blend.display): the writer's tokens, matched like every other manifest enum
# (so "scaled-power" reads as "scaledPower").
DISPLAY_FAMILIES = ("exact", "additive", "multiplicative", "over", "other")
DISPLAY_FIT_KINDS = ("exact", "one", "two", "anchored")
DISPLAY_LIT_FORMS = ("power", "scaledPower", "constant", "linear")
# Two Mix Shader factors, min(m, 1) and clamp(m - 1, 0, 1), realize a lit factor m up to this value.
DISPLAY_LIT_FACTOR_MAXIMUM = 2.0

# Which accumulator chain each layer role feeds; roles absent here are
# packed but left unwired (Degraded rows in the admission).
ROLE_CHAIN = {
    "BaseColor": "base", "Detail": "base", "Dark": "base", "Decal": "base", "LightMap": "base",
    "Glow": "glow", "Normal": "normal", "Specular": "specular",
    "SpecularColor": "specularColor", "MetallicRoughness": "metallicRoughness",
    "Occlusion": "occlusion", "Transmission": "transmission",
    "Clearcoat": "clearcoat", "ClearcoatRoughness": "clearcoatRoughness", "ClearcoatNormal": "clearcoatNormal",
}
BLENDER_EXTENSION = {"Repeat": "REPEAT", "ClampToEdge": "EXTEND", "MirroredRepeat": "MIRROR"}


# ---------------------------------------------------------------------------
# Node graph helpers
# ---------------------------------------------------------------------------


def _is_socket(value):
    """Whether a pipeline value is a live node socket rather than a constant."""
    return isinstance(value, bpy.types.NodeSocket)


def _enabled_socket(sockets, name):
    """Return the enabled socket with a repeated UI name (Mix has several). Moved from NMT."""
    for socket in sockets:
        if socket.name == name and socket.enabled:
            return socket
    return None


class _Graph:
    """Creates deterministically named nodes in one node tree and plugs values into inputs."""

    def __init__(self, tree, prefix):
        self.tree = tree
        self.prefix = prefix
        self._count = 0
        self.material_entry = None
        self.material_index = None
        self.animation_properties = set()
        self.property_bindings = {}

    def node(self, kind, name):
        """Create a node with a stable name and a cosmetic grid location."""
        node = self.tree.nodes.new(kind)
        self._count += 1
        node.name = node.label = "%s_%03d_%s" % (self.prefix, self._count, name)
        node.location = ((self._count % 10) * 240.0, -(self._count // 10) * 200.0)
        return node

    def link(self, output, input_socket):
        """Connect an output socket to an input socket."""
        self.tree.links.new(output, input_socket)

    def plug(self, value, input_socket):
        """Link a socket, or assign a constant scalar/tuple to the input's default."""
        if _is_socket(value):
            self.link(value, input_socket)
            return
        kind = input_socket.type
        if kind == "VALUE":
            input_socket.default_value = float(value)
        elif kind == "VECTOR":
            components = _as_components(value, 3)
            input_socket.default_value = components
        elif kind == "RGBA":
            components = _as_components(value, 4)
            input_socket.default_value = components
        else:
            raise PackageError("Cannot assign a constant to a %s socket." % kind)

    def math(self, operation, a, b=None, clamp=False, name=None):
        """A Math node; returns its Value output."""
        node = self.node("ShaderNodeMath", name or operation.lower())
        node.operation = operation
        node.use_clamp = clamp
        self.plug(a, node.inputs[0])
        if b is not None:
            self.plug(b, node.inputs[1])
        return node.outputs["Value"]

    def vmath(self, operation, a, b=None, name=None):
        """A Vector Math node; returns its Vector output."""
        node = self.node("ShaderNodeVectorMath", name or operation.lower())
        node.operation = operation
        self.plug(a, node.inputs[0])
        if b is not None:
            self.plug(b, node.inputs[1])
        return node.outputs["Vector"]

    def vscale(self, vector, scalar):
        """Vector Math SCALE: vector times a scalar socket or constant."""
        node = self.node("ShaderNodeVectorMath", "scale")
        node.operation = "SCALE"
        self.plug(vector, node.inputs[0])
        self.plug(scalar, node.inputs["Scale"])
        return node.outputs["Vector"]

    def combine(self, x, y, z):
        """Combine XYZ from three scalar values."""
        node = self.node("ShaderNodeCombineXYZ", "combine")
        self.plug(x, node.inputs["X"])
        self.plug(y, node.inputs["Y"])
        self.plug(z, node.inputs["Z"])
        return node.outputs["Vector"]

    def separate(self, vector):
        """Separate a color/vector value into (x, y, z) sockets."""
        node = self.node("ShaderNodeSeparateXYZ", "separate")
        self.plug(vector, node.inputs["Vector"])
        return node.outputs["X"], node.outputs["Y"], node.outputs["Z"]


def _as_components(value, count):
    """Expand a scalar or tuple into ``count`` float components (alpha defaults to 1)."""
    if isinstance(value, (int, float)):
        return tuple([float(value)] * 3 + [1.0])[:count] if count == 4 else tuple([float(value)] * count)
    values = [float(component) for component in value]
    if len(values) == count:
        return tuple(values)
    if len(values) == 3 and count == 4:
        return tuple(values + [1.0])
    if len(values) == 4 and count == 3:
        return tuple(values[:3])
    raise PackageError("Cannot expand %d components into %d." % (len(values), count))


# Value algebra: a value is a NodeSocket, a float (scalar), or a 3-tuple (RGB).
# Constant inputs fold in Python doubles; sockets create nodes.


def _mul_rgb(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return tuple(x * y for x, y in zip(_as_components(a, 3), _as_components(b, 3)))
    if not _is_socket(b) and _as_components(b, 3) == (1.0, 1.0, 1.0):
        return a
    if not _is_socket(a) and _as_components(a, 3) == (1.0, 1.0, 1.0):
        return b
    return g.vmath("MULTIPLY", a, b)


def _add_rgb(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return tuple(x + y for x, y in zip(_as_components(a, 3), _as_components(b, 3)))
    if not _is_socket(b) and _as_components(b, 3) == (0.0, 0.0, 0.0):
        return a
    if not _is_socket(a) and _as_components(a, 3) == (0.0, 0.0, 0.0):
        return b
    return g.vmath("ADD", a, b)


def _sub_rgb(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return tuple(x - y for x, y in zip(_as_components(a, 3), _as_components(b, 3)))
    if not _is_socket(b) and _as_components(b, 3) == (0.0, 0.0, 0.0):
        return a
    return g.vmath("SUBTRACT", a, b)


def _min_rgb(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return tuple(min(x, y) for x, y in zip(_as_components(a, 3), _as_components(b, 3)))
    return g.vmath("MINIMUM", a, b)


def _max_rgb(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return tuple(max(x, y) for x, y in zip(_as_components(a, 3), _as_components(b, 3)))
    return g.vmath("MAXIMUM", a, b)


def _scale_rgb(g, rgb, scalar):
    """RGB value times a scalar value."""
    if not _is_socket(rgb) and not _is_socket(scalar):
        return tuple(x * float(scalar) for x in _as_components(rgb, 3))
    if not _is_socket(scalar) and float(scalar) == 1.0:
        return rgb
    return g.vscale(rgb, scalar)


def _clamp_rgb(g, rgb):
    if not _is_socket(rgb):
        return tuple(min(1.0, max(0.0, x)) for x in _as_components(rgb, 3))
    return _min_rgb(g, _max_rgb(g, rgb, (0.0, 0.0, 0.0)), (1.0, 1.0, 1.0))


def _broadcast(g, scalar):
    """A scalar value as an RGB value."""
    if not _is_socket(scalar):
        value = float(scalar)
        return (value, value, value)
    return g.combine(scalar, scalar, scalar)


def _component(g, rgb, index):
    """One RGB component as a scalar value."""
    if not _is_socket(rgb):
        return _as_components(rgb, 3)[index]
    return g.separate(rgb)[index]


def _mul_f(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return float(a) * float(b)
    if not _is_socket(b) and float(b) == 1.0:
        return a
    if not _is_socket(a) and float(a) == 1.0:
        return b
    return g.math("MULTIPLY", a, b)


def _add_f(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return float(a) + float(b)
    if not _is_socket(b) and float(b) == 0.0:
        return a
    if not _is_socket(a) and float(a) == 0.0:
        return b
    return g.math("ADD", a, b)


def _sub_f(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return float(a) - float(b)
    if not _is_socket(b) and float(b) == 0.0:
        return a
    return g.math("SUBTRACT", a, b)


def _min_f(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return min(float(a), float(b))
    return g.math("MINIMUM", a, b)


def _max_f(g, a, b):
    if not _is_socket(a) and not _is_socket(b):
        return max(float(a), float(b))
    return g.math("MAXIMUM", a, b)


def _clamp_f(g, value):
    if not _is_socket(value):
        return min(1.0, max(0.0, float(value)))
    node = g.node("ShaderNodeClamp", "clamp")
    node.clamp_type = "MINMAX"
    g.link(value, node.inputs["Value"])
    node.inputs["Min"].default_value = 0.0
    node.inputs["Max"].default_value = 1.0
    return node.outputs["Result"]


# ---------------------------------------------------------------------------
# Shared node groups: sRGB curves and the per-axis wrap sampler
# ---------------------------------------------------------------------------


def _channel_function_group(name, build_channel):
    """Create (once) a group applying one scalar function to each RGB channel."""
    group = bpy.data.node_groups.get(name)
    if group is not None:
        return group
    group = bpy.data.node_groups.new(name, "ShaderNodeTree")
    group.interface.new_socket(name="Color", in_out="INPUT", socket_type="NodeSocketColor")
    group.interface.new_socket(name="Color", in_out="OUTPUT", socket_type="NodeSocketColor")
    g = _Graph(group, name)
    inputs = g.node("NodeGroupInput", "input")
    outputs = g.node("NodeGroupOutput", "output")
    channels = g.separate(inputs.outputs["Color"])
    results = [build_channel(g, channel) for channel in channels]
    g.link(g.combine(results[0], results[1], results[2]), outputs.inputs["Color"])
    return group


def _srgb_encode_channel(g, x):
    """Linear to sRGB-encoded: x <= 0.0031308 ? 12.92 x : 1.055 x^(1/2.4) - 0.055."""
    positive = g.math("MAXIMUM", x, 0.0)
    linear_part = g.math("MULTIPLY", positive, 12.92)
    powered = g.math("POWER", positive, 1.0 / 2.4)
    curve_part = g.math("SUBTRACT", g.math("MULTIPLY", powered, 1.055), 0.055)
    mask = g.math("LESS_THAN", positive, 0.0031308)
    return _add_f(g, _mul_f(g, mask, linear_part),
                  _mul_f(g, g.math("SUBTRACT", 1.0, mask), curve_part))


def _srgb_decode_channel(g, x):
    """sRGB-encoded to linear: x <= 0.04045 ? x / 12.92 : ((x + 0.055) / 1.055)^2.4."""
    positive = g.math("MAXIMUM", x, 0.0)
    linear_part = g.math("DIVIDE", positive, 12.92)
    curve_part = g.math("POWER", g.math("DIVIDE", g.math("ADD", positive, 0.055), 1.055), 2.4)
    mask = g.math("LESS_THAN", positive, 0.04045)
    return _add_f(g, _mul_f(g, mask, linear_part),
                  _mul_f(g, g.math("SUBTRACT", 1.0, mask), curve_part))


def _srgb_curve_group(encode):
    """The shared sRGB encode or decode node group (design D:622)."""
    if encode:
        return _channel_function_group("mt_srgb_encode", _srgb_encode_channel)
    return _channel_function_group("mt_srgb_decode", _srgb_decode_channel)


def _apply_group(g, group, rgb):
    """Run an RGB value through a Color -> Color node group."""
    node = g.node("ShaderNodeGroup", group.name)
    node.node_tree = group
    g.plug(rgb, node.inputs["Color"])
    return node.outputs["Color"]


def _new_rgba_mix(tree, factor, color_a, color_b, prefix):
    """RGBA Mix node with socket or constant operands (moved from NMT, both operands may be sockets)."""
    node = tree.nodes.new("ShaderNodeMix")
    node.data_type = "RGBA"
    node.name = node.label = prefix
    factor_input = _enabled_socket(node.inputs, "Factor")
    a_input = _enabled_socket(node.inputs, "A")
    b_input = _enabled_socket(node.inputs, "B")
    result = _enabled_socket(node.outputs, "Result")
    if factor_input is None or a_input is None or b_input is None or result is None:
        raise RuntimeError("Blender RGBA Mix sockets are unavailable")
    for value, target in ((factor, factor_input), (color_a, a_input), (color_b, b_input)):
        if _is_socket(value):
            tree.links.new(value, target)
        elif target.type == "VALUE":
            target.default_value = float(value)
        else:
            target.default_value = _as_components(value, 4)
    return result


def _wrap_sampler_group(image, wrap_u, wrap_v, nearest):
    """Portable sampling with independent axes; mixed linear uses base-level taps.

    Moved from NMT (_new_standard_unlit_image_node). Folding UVs before a single
    linear lookup loses repeat seam taps. Address each integer texel instead,
    then interpolate the decoded RGB and alpha. Native LOD, quantized filtering
    and authored mip selection are separate.
    """
    name = "mt_sampler %s %s/%s %s" % (image.name, wrap_u, wrap_v, "nearest" if nearest else "bilinear")
    existing = bpy.data.node_groups.get(name)
    if existing is not None:
        return existing
    width, height = image.size
    if width < 1 or height < 1:
        raise PackageError("Image '%s' has no pixels to sample." % image.name)
    group = bpy.data.node_groups.new(name, "ShaderNodeTree")
    group.interface.new_socket(name="Vector", in_out="INPUT", socket_type="NodeSocketVector")
    group.interface.new_socket(name="Color", in_out="OUTPUT", socket_type="NodeSocketColor")
    group.interface.new_socket(name="Alpha", in_out="OUTPUT", socket_type="NodeSocketFloat")

    def node(kind, label):
        result = group.nodes.new(kind)
        result.name = result.label = "mt_sampler_" + label
        return result

    def math_node(operation, label, *values):
        result = node("ShaderNodeMath", label)
        result.operation = operation
        for index, value in enumerate(values):
            if isinstance(value, (int, float)):
                result.inputs[index].default_value = value
            else:
                group.links.new(value, result.inputs[index])
        return result.outputs[0]

    inputs = node("NodeGroupInput", "INPUT")
    split = node("ShaderNodeSeparateXYZ", "UV")
    group.links.new(inputs.outputs["Vector"], split.inputs["Vector"])

    def axis(component, size, wrap):
        scaled = math_node("MULTIPLY", component + "_SCALED", split.outputs[component], size)
        texel = scaled if nearest else math_node("SUBTRACT", component + "_TEXEL", scaled, 0.5)
        lower = math_node("FLOOR", component + "_LOWER", texel)
        fraction = math_node("SUBTRACT", component + "_FRACTION", texel, lower)
        taps = (lower,) if nearest else (lower, math_node("ADD", component + "_UPPER", lower, 1.0))
        centers = []
        for index, tap in enumerate(taps):
            label = component + "_" + str(index)
            if wrap == "ClampToEdge":
                positive = math_node("MAXIMUM", label + "_POSITIVE", tap, 0.0)
                addressed = math_node("MINIMUM", label + "_CLAMPED", positive, size - 1)
            else:
                period_size = size * (2 if wrap == "MirroredRepeat" else 1)
                quotient = math_node("DIVIDE", label + "_QUOTIENT", tap, period_size)
                period = math_node("FLOOR", label + "_PERIOD", quotient)
                cycles = math_node("MULTIPLY", label + "_CYCLES", period, period_size)
                addressed = math_node("SUBTRACT", label + "_WRAPPED", tap, cycles)
                if wrap == "MirroredRepeat":
                    reflected = math_node("SUBTRACT", label + "_REFLECTED", 2 * size - 1, addressed)
                    addressed = math_node("MINIMUM", label + "_MIRRORED", addressed, reflected)
            center = math_node("ADD", label + "_CENTER", addressed, 0.5)
            centers.append(math_node("DIVIDE", label + "_UV", center, size))
        return centers, fraction

    u, fu = axis("X", width, wrap_u)
    v, fv = axis("Y", height, wrap_v)
    samples = {}
    for y, v_coord in enumerate(v):
        for x, u_coord in enumerate(u):
            suffix = str(x) + str(y)
            coord = node("ShaderNodeCombineXYZ", "TAP_UV_" + suffix)
            group.links.new(u_coord, coord.inputs["X"])
            group.links.new(v_coord, coord.inputs["Y"])
            tap = node("ShaderNodeTexImage", "TEXTURE_" + suffix)
            tap.image = image
            tap.interpolation = "Closest"
            tap.extension = "EXTEND"
            group.links.new(coord.outputs["Vector"], tap.inputs["Vector"])
            samples[x, y] = (tap.outputs["Color"], tap.outputs["Alpha"])

    def mix(label, factor, low, high):
        color = _new_rgba_mix(group, factor, low[0], high[0], "mt_sampler_" + label + "_COLOR")
        delta = math_node("SUBTRACT", label + "_ALPHA_DELTA", high[1], low[1])
        weighted = math_node("MULTIPLY", label + "_ALPHA_WEIGHT", delta, factor)
        alpha = math_node("ADD", label + "_ALPHA", low[1], weighted)
        return color, alpha

    color, alpha = samples[0, 0] if nearest else mix(
        "BILINEAR", fv, mix("ROW_0", fu, samples[0, 0], samples[1, 0]),
        mix("ROW_1", fu, samples[0, 1], samples[1, 1]))
    output = node("NodeGroupOutput", "OUTPUT")
    group.links.new(color, output.inputs["Color"])
    group.links.new(alpha, output.inputs["Alpha"])
    return group


# ---------------------------------------------------------------------------
# Texture sampling: UV routing and image nodes
# ---------------------------------------------------------------------------


def _flip_v(g, uv):
    """Mapping node computing (u, 1 - v): the Blender/source UV origin flip."""
    node = g.node("ShaderNodeMapping", "flip_v")
    node.vector_type = "POINT"
    g.link(uv, node.inputs["Vector"])
    node.inputs["Location"].default_value = (0.0, 1.0, 0.0)
    node.inputs["Rotation"].default_value = (0.0, 0.0, 0.0)
    node.inputs["Scale"].default_value = (1.0, -1.0, 1.0)
    return node.outputs["Vector"]


def _binding_uv_set(binding):
    """The coordinate set a binding samples: the effective set (after any override)."""
    effective = binding.get("effectiveTextureCoordinateSet")
    if effective is not None:
        return int(effective)
    transform = binding.get("transform") or {}
    if transform.get("textureCoordinateOverride") is not None:
        return int(transform["textureCoordinateOverride"])
    return _optional_int(binding.get("textureCoordinateSet"), 0)


def _uv_map_socket(g, set_index):
    """The corner UV vector of set ``uv{k}``: a UV Map node, or an Attribute node past the layer limit."""
    name = "uv%d" % set_index
    if set_index < UV_LAYER_LIMIT:
        node = g.node("ShaderNodeUVMap", name)
        node.uv_map = name
        return node.outputs["UV"]
    node = g.node("ShaderNodeAttribute", name)
    node.attribute_type = "GEOMETRY"
    node.attribute_name = name
    return node.outputs["Vector"]


def _uv_socket(g, binding, container, layer_index=None):
    """The UV vector for a binding: its UV map, optional transform and image-class flip."""
    transform = binding.get("transform")
    animated = layer_index is not None and any((kind, layer_index) in g.animation_properties
                                               for kind in ANIMATION_LAYER_PROPERTIES)
    if animated and transform is None:
        transform = {}
    uv = _uv_map_socket(g, _binding_uv_set(binding))
    flip_image = container.lower() in V_FLIP_CONTAINERS
    if transform is None and not flip_image:
        return uv
    # Transforms are authored in source UV space (V down); the mesh stores
    # Blender-space UVs, so flip into source space, transform, flip back.
    uv = _flip_v(g, uv)
    if transform is not None:
        offset = _vec(transform.get("offset"), 2, (0.0, 0.0))
        scale = _vec(transform.get("scale"), 2, (1.0, 1.0))
        rotation = _optional_float(transform.get("rotation"), 0.0)
        node = g.node("ShaderNodeMapping", "uv_transform")
        node.vector_type = "POINT"
        g.link(uv, node.inputs["Vector"])
        node.inputs["Location"].default_value = (offset[0], offset[1], 0.0)
        node.inputs["Rotation"].default_value = (0.0, 0.0, rotation)
        node.inputs["Scale"].default_value = (scale[0], scale[1], 1.0)
        if layer_index is not None and g.animation_properties:
            _set_prop(node, "mt_material_index", g.material_index)
            _set_prop(node, "mt_layer_index", layer_index)
        if animated:
            for kind, (socket_name, component) in ANIMATION_LAYER_PROPERTIES.items():
                if (kind, layer_index) in g.animation_properties:
                    socket = node.inputs[socket_name]
                    g.property_bindings[kind, layer_index] = [(socket.path_from_id("default_value"), component,
                                                              float(socket.default_value[component]))]
        uv = node.outputs["Vector"]
    if flip_image:
        uv = _flip_v(g, uv)
    return _flip_v(g, uv)


def _sampler_settings(ctx, binding):
    """(wrapU, wrapV, nearest) for a binding's sampler index; the index must exist."""
    index = _optional_int(binding.get("sampler"), -1)
    samplers = ctx.manifest.get("samplers") or []
    if not 0 <= index < len(samplers):
        raise PackageError("A texture binding names the absent sampler %d." % index)
    sampler = samplers[index]
    wrap_u = _enum(sampler.get("wrapU"), WRAP_MODES, "Repeat", "wrap mode")
    wrap_v = _enum(sampler.get("wrapV"), WRAP_MODES, "Repeat", "wrap mode")
    mag = _enum(sampler.get("magFilter"), TEXTURE_FILTERS, "Automatic", "texture filter")
    minification = _enum(sampler.get("minFilter"), TEXTURE_FILTERS, "Automatic", "texture filter")
    if mag == "Automatic":
        nearest = minification.startswith("Nearest")
    else:
        nearest = mag == "Nearest"
    return wrap_u, wrap_v, nearest


def _sample_binding(g, ctx, binding, layer_index=None, alpha_mode="CHANNEL_PACKED"):
    """Sample a binding's image; returns (rgb socket, alpha socket, image entry) or None when missing."""
    image_index = _optional_int(binding.get("image"), -1)
    if not 0 <= image_index < len(ctx.images):
        raise PackageError("A texture binding names the absent image %d." % image_index)
    if ctx.images[image_index] is None:
        ctx.missing.append(image_index)
        return None
    image = _image_variant(ctx, image_index, alpha_mode)
    entry = (ctx.manifest.get("images") or [])[image_index]
    container = str(entry.get("container") or "")
    wrap_u, wrap_v, nearest = _sampler_settings(ctx, binding)
    uv = _uv_socket(g, binding, container, layer_index)
    if wrap_u == wrap_v:
        texture = g.node("ShaderNodeTexImage", "image%d" % image_index)
        texture.image = image
        _set_prop(texture, "mt_source_binding", binding)
        texture.extension = BLENDER_EXTENSION[wrap_u]
        texture.interpolation = "Closest" if nearest else "Linear"
        g.link(uv, texture.inputs["Vector"])
        _set_prop(texture, "mt_sampler", "closest" if nearest else "linear")
        return texture.outputs["Color"], texture.outputs["Alpha"], entry
    group = _wrap_sampler_group(image, wrap_u, wrap_v, nearest)
    texture = g.node("ShaderNodeGroup", "sampler%d" % image_index)
    texture.node_tree = group
    _set_prop(texture, "mt_source_binding", binding)
    g.link(uv, texture.inputs["Vector"])
    _set_prop(texture, "mt_sampler", "base_level_nearest" if nearest else "base_level_bilinear")
    return texture.outputs["Color"], texture.outputs["Alpha"], entry


# ---------------------------------------------------------------------------
# Layer algebra (SceneTextureLayer.Evaluate): swizzle, constant, equations, scale, clamp
# ---------------------------------------------------------------------------


def _swizzled(g, rgb, alpha, swizzle):
    """Apply the channel selection (four SceneTextureChannel names); identity returns the inputs."""
    names = list(swizzle or ("Red", "Green", "Blue", "Alpha"))
    if len(names) != 4:
        raise PackageError("A texture swizzle needs four channel names; found %d." % len(names))
    selectors = tuple(_enum(name, TEXTURE_CHANNELS, what="texture channel") for name in names)
    if selectors == ("Red", "Green", "Blue", "Alpha"):
        return rgb, alpha
    channels = None

    def select(selector):
        nonlocal channels
        if selector == "Zero":
            return 0.0
        if selector == "One":
            return 1.0
        if selector == "Alpha":
            return alpha
        if channels is None:
            channels = g.separate(rgb)
        return channels[("Red", "Green", "Blue").index(selector)]

    values = [select(selector) for selector in selectors]
    if selectors[:3] == ("Red", "Green", "Blue"):
        out_rgb = rgb
    else:
        out_rgb = g.combine(values[0], values[1], values[2])
    return out_rgb, values[3]


def _blend_term(term):
    """Parse a blend term into (constant4, scale4, input)."""
    constant = _vec(term.get("constant"), 4, (0.0, 0.0, 0.0, 0.0))
    scale = _vec(term.get("scale"), 4, (0.0, 0.0, 0.0, 0.0))
    selector = _enum(term.get("input"), BLEND_INPUTS, "Zero", "blend input")
    return constant, scale, selector


def _term_rgb(g, term, s_rgb, s_a, d_rgb, d_a):
    """RGB value of Constant + Scale x Input for the color channels."""
    constant, scale, selector = _blend_term(term)
    k = constant[:3]
    s = scale[:3]
    if selector == "Zero" or s == (0.0, 0.0, 0.0):
        return k
    if selector == "SourceColor":
        value = s_rgb
    elif selector == "DestinationColor":
        value = d_rgb
    elif selector == "SourceAlpha":
        value = _broadcast(g, s_a)
    elif selector == "DestinationAlpha":
        value = _broadcast(g, d_a)
    else:  # SourceAlphaSaturate: min(Sa, 1 - Da) replicated
        value = _broadcast(g, _min_f(g, s_a, _sub_f(g, 1.0, d_a)))
    return _add_rgb(g, k, _mul_rgb(g, s, value))


def _term_alpha(g, term, s_a, d_a):
    """Scalar value of Constant + Scale x Input for the alpha channel."""
    constant, scale, selector = _blend_term(term)
    k = constant[3]
    s = scale[3]
    if selector == "Zero" or s == 0.0:
        return k
    if selector in ("SourceColor", "SourceAlpha"):
        value = s_a
    elif selector in ("DestinationColor", "DestinationAlpha"):
        value = d_a
    else:  # SourceAlphaSaturate: alpha is one
        value = 1.0
    return _add_f(g, k, _mul_f(g, s, value))


def _apply_operation_rgb(g, operation, src, dst):
    if operation == "Add":
        return _add_rgb(g, src, dst)
    if operation == "Subtract":
        return _sub_rgb(g, src, dst)
    if operation == "ReverseSubtract":
        return _sub_rgb(g, dst, src)
    if operation == "Min":
        return _min_rgb(g, src, dst)
    return _max_rgb(g, src, dst)


def _apply_operation_alpha(g, operation, src, dst):
    if operation == "Add":
        return _add_f(g, src, dst)
    if operation == "Subtract":
        return _sub_f(g, src, dst)
    if operation == "ReverseSubtract":
        return _sub_f(g, dst, src)
    if operation == "Min":
        return _min_f(g, src, dst)
    return _max_f(g, src, dst)


def _equation_rgb(g, equation, s_rgb, s_a, d_rgb, d_a):
    """Evaluate a SceneBlendEquation for RGB with both colors known in the shader."""
    operation = _enum(equation.get("operation"), BLEND_OPERATIONS, "Add", "blend operation")
    source = _mul_rgb(g, s_rgb, _term_rgb(g, equation.get("sourceFactor") or {}, s_rgb, s_a, d_rgb, d_a))
    destination = _mul_rgb(g, d_rgb, _term_rgb(g, equation.get("destinationFactor") or {}, s_rgb, s_a, d_rgb, d_a))
    result = _apply_operation_rgb(g, operation, source, destination)
    if bool(equation.get("clamp", True)):
        result = _clamp_rgb(g, result)
    return result


def _equation_alpha(g, equation, s_a, d_a):
    """Evaluate a SceneBlendEquation for alpha with both values known in the shader."""
    operation = _enum(equation.get("operation"), BLEND_OPERATIONS, "Add", "blend operation")
    source = _mul_f(g, s_a, _term_alpha(g, equation.get("sourceFactor") or {}, s_a, d_a))
    destination = _mul_f(g, d_a, _term_alpha(g, equation.get("destinationFactor") or {}, s_a, d_a))
    result = _apply_operation_alpha(g, operation, source, destination)
    if bool(equation.get("clamp", True)):
        result = _clamp_f(g, result)
    return result


def _apply_layer(g, layer, sample_rgb, sample_a, acc_rgb, acc_a):
    """One layer of the shared algebra: swizzle, constant, ops, result scale, clamp."""
    s_rgb, s_a = _swizzled(g, sample_rgb, sample_a, layer.get("swizzle"))
    constant = _vec(layer.get("constant"), 4, (1.0, 1.0, 1.0, 1.0))
    s_rgb = _mul_rgb(g, s_rgb, constant[:3])
    s_a = _mul_f(g, s_a, constant[3])
    color_op = layer.get("colorOp") or _MODULATE_EQUATION
    alpha_op = layer.get("alphaOp") or _MODULATE_EQUATION
    out_rgb = _equation_rgb(g, color_op, s_rgb, s_a, acc_rgb, acc_a)
    out_a = _equation_alpha(g, alpha_op, s_a, acc_a)
    result_scale = _vec(layer.get("resultScale"), 4, (1.0, 1.0, 1.0, 1.0))
    out_rgb = _mul_rgb(g, out_rgb, result_scale[:3])
    out_a = _mul_f(g, out_a, result_scale[3])
    if bool(layer.get("clampResult", False)):
        out_rgb = _clamp_rgb(g, out_rgb)
        out_a = _clamp_f(g, out_a)
    return out_rgb, out_a


# Sample x accumulator, unclamped: the equation a portable binding implies.
_MODULATE_EQUATION = {
    "sourceFactor": {"constant": [0.0, 0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0, 1.0],
                     "input": "DestinationColor"},
    "destinationFactor": {"constant": [0.0, 0.0, 0.0, 0.0], "scale": [0.0, 0.0, 0.0, 0.0],
                          "input": "Zero"},
    "operation": "Add",
    "clamp": False,
}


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


# ---------------------------------------------------------------------------
# Surface values: layers, portable slots, vertex color, occlusion, view angle
# ---------------------------------------------------------------------------


class _Surface:
    """Per-material shading values (node sockets or constants) in Blender's linear space."""

    __slots__ = ("base_rgb", "alpha", "emission", "normal", "roughness", "metallic",
                 "specular_level", "specular_tint", "ior", "lit", "transmission_weight",
                 "has_clearcoat", "coat_weight", "coat_roughness", "coat_normal")

    def __init__(self):
        self.base_rgb = (1.0, 1.0, 1.0)
        self.alpha = 1.0
        self.emission = (0.0, 0.0, 0.0)
        self.normal = None
        self.roughness = 1.0
        self.metallic = 0.0
        self.specular_level = 0.5
        self.specular_tint = (1.0, 1.0, 1.0)
        self.ior = 1.5
        self.lit = True
        self.transmission_weight = 0.0
        self.has_clearcoat = False
        self.coat_weight = 0.0
        self.coat_roughness = 0.0
        self.coat_normal = None


def _srgb_encode_value(x):
    """Python mirror of the mt_srgb_encode group for one constant channel."""
    x = max(float(x), 0.0)
    return 12.92 * x if x < 0.0031308 else 1.055 * math.pow(x, 1.0 / 2.4) - 0.055


def _srgb_decode_value(x):
    """Python mirror of the mt_srgb_decode group for one constant channel."""
    x = max(float(x), 0.0)
    return x / 12.92 if x < 0.04045 else math.pow((x + 0.055) / 1.055, 2.4)


def _srgb(g, rgb, encode):
    """Encode (linear to sRGB) or decode an RGB value; constants fold in Python."""
    if not _is_socket(rgb):
        function = _srgb_encode_value if encode else _srgb_decode_value
        return tuple(function(component) for component in _as_components(rgb, 3))
    return _apply_group(g, _srgb_curve_group(encode), rgb)


def _sample(g, ctx, binding, want_color, layer_index=None, portable_base=False):
    """Sample a binding in the domain its role reads; None when the image is missing.

    Color roles read linear values, data roles the stored values. An image
    whose Blender color space differs from the role (a ``Mixed`` image, or
    an unbound-by-role declaration) is converted here with the sRGB groups.
    """
    image_index = _optional_int(binding.get("image"), -1)
    entries = ctx.manifest.get("images") or []
    if not 0 <= image_index < len(entries):
        raise PackageError("A texture binding names the absent image %d." % image_index)
    alpha_mode = _image_alpha_mode(entries[image_index], getattr(g, "material_entry", None),
                                   portable_base=portable_base and want_color)
    sampled = _sample_binding(g, ctx, binding, layer_index, alpha_mode)
    if sampled is None:
        return None
    rgb, alpha, _entry = sampled
    space = ctx.images[int(binding.get("image"))].colorspace_settings.name
    if want_color and space == "Non-Color":
        rgb = _srgb(g, rgb, False)
    elif not want_color and space != "Non-Color":
        rgb = _srgb(g, rgb, True)
    return rgb, alpha


def _run_chain(g, ctx, layers, chain, rgb, alpha):
    """Apply every layer of one role chain in source order; returns (rgb, alpha, layers applied)."""
    applied = 0
    for layer_index, layer in enumerate(layers):
        role = _enum(layer.get("role"), LAYER_ROLES, what="layer role")
        if ROLE_CHAIN.get(role) != chain:
            continue
        # Explicit layer equations consume stored channels, even on the base chain.
        sampled = _sample(g, ctx, layer.get("binding") or {}, role in COLOR_ROLES, layer_index)
        if sampled is None:
            continue
        rgb, alpha = _apply_layer(g, layer, sampled[0], sampled[1], rgb, alpha)
        applied += 1
    return rgb, alpha, applied


def _first_chain_uv_set(layers, chain):
    """The UV set of the first layer feeding a chain (the normal map's tangent space)."""
    for layer in layers:
        if ROLE_CHAIN.get(_enum(layer.get("role"), LAYER_ROLES, what="layer role")) == chain:
            return _binding_uv_set(layer.get("binding") or {})
    return 0


def _unwired_layer_nodes(g, ctx, layers):
    """Parallax, Environment and EnvironmentMask layers: the image is packed and shown, not wired."""
    for index, layer in enumerate(layers):
        role = _enum(layer.get("role"), LAYER_ROLES, what="layer role")
        if role in ROLE_CHAIN:
            continue
        image_index = _optional_int((layer.get("binding") or {}).get("image"), -1)
        if not 0 <= image_index < len(ctx.images):
            raise PackageError("Layer %d names the absent image %d." % (index, image_index))
        if ctx.images[image_index] is None:
            ctx.missing.append(image_index)
            continue
        node = g.node("ShaderNodeTexImage", "unwired_%s" % role)
        node.image = ctx.images[image_index]
        _set_prop(node, "mt_source_binding", layer.get("binding"))
        _set_prop(node, "mt_layer_index", index)
        _set_prop(node, "mt_role", role)


def _rgba(value, default):
    """(rgb tuple, alpha float) from a manifest RGBA list."""
    components = _vec(value, 4, default)
    return components[:3], components[3]


def _material_property(g, kind, original):
    """Bind source factors before layer/texture algebra, keeping static graphs unchanged.

    Value outputs are unbounded scalar RNA properties. Separate RGB scalars avoid
    color socket clamping and retain HDR/negative source factors verbatim.
    """
    if (kind, -1) not in g.animation_properties:
        return original
    defaults = _animation_material_default(g.material_entry, kind, -1)
    sockets, bindings = [], []
    for component, value in enumerate(defaults):
        node = g.node("ShaderNodeValue", "source_%s_%d" % (kind, component))
        socket = node.outputs[0]
        socket.default_value = value
        _set_prop(node, "mt_material_index", g.material_index)
        _set_prop(node, "mt_property_kind", kind)
        _set_prop(node, "mt_property_component", component)
        sockets.append(socket)
        bindings.append((socket.path_from_id("default_value"), 0, value))
    g.property_bindings[kind, -1] = bindings
    return g.combine(*sockets) if len(sockets) == 3 else sockets[0]


def _signed_normal_rule(ctx, binding):
    """Identify the admitted signed numeric projection; unrelated bindings retain their original sample domain."""
    if ctx is None:
        return None
    entries = ctx.manifest.get("images") or []
    index = _optional_int((binding or {}).get("image"), -1)
    if not 0 <= index < len(entries):
        raise PackageError("A normal binding names an absent image.")
    image = entries[index]
    descriptor = image.get("descriptor") or {}
    selected = image.get("payloadDescriptor") or {}
    identity = (descriptor.get("pixelFormatNamespace"), descriptor.get("pixelFormatCode"))
    if (image.get("packing") != "Derivation" or identity not in (("DXGI", "84"), ("FourCC", "BC5S"))
            or selected.get("pixelFormatNamespace") != "OpenEXR" or selected.get("pixelFormatCode") != "FLOAT"):
        return None
    transforms = image.get("displayTransforms") or []
    if (len(transforms) != 1 or transforms[0].get("type") != "SceneNormalZReconstruction"
            or transforms[0].get("inputSigned") is not True or type(transforms[0].get("positiveZ")) is not bool):
        raise PackageError("Signed BC5 normals require their explicit signed NormalZ declaration.")
    return transforms[0]


def _signed_normal_color(g, ctx, binding, sampled):
    """Reconstruct Z after filtering signed XY, then encode for Blender's ordinary tangent normal node."""
    rule = _signed_normal_rule(ctx, binding)
    if rule is None:
        return sampled
    x, y, _ = g.separate(sampled)
    length2 = _add_f(g, _mul_f(g, x, x), _mul_f(g, y, y))
    z = g.math("SQRT", g.math("MAXIMUM", _sub_f(g, 1.0, length2), 0.0))
    if not rule["positiveZ"]:
        z = _mul_f(g, z, -1.0)
    return g.combine(_mul_f(g, _add_f(g, x, 1.0), 0.5),
                     _mul_f(g, _add_f(g, y, 1.0), 0.5),
                     _mul_f(g, _add_f(g, z, 1.0), 0.5))


def _signed_normal_chain_color(g, ctx, layers, chain, sampled):
    """Only a single identity normal occurrence can preserve this signed image's declared interpretation."""
    if ctx is None:
        return sampled
    occurrences = [layer for layer in layers if ROLE_CHAIN.get(_enum(layer.get("role"), LAYER_ROLES,
                  what="layer role")) == chain]
    signed = [layer for layer in occurrences if _signed_normal_rule(ctx, layer.get("binding")) is not None]
    if not signed:
        return sampled
    layer = signed[0]
    if (len(occurrences) != 1 or layer.get("coordinateGenerator") is not None or layer.get("vertexFactor") is not None
            or layer.get("clampSample", False) or any(
                (projection := _clearcoat_layer_projection(layer, channel)) is None or projection[1] != 1.0
                for channel in range(3))):
        raise PackageError("Signed BC5 normals require one unscaled identity-channel normal layer.")
    return _signed_normal_color(g, ctx, layer.get("binding"), sampled)


def _layered_surface(g, ctx, entry, source, surface):
    """Fill the surface from the ordered source layers with Shared's per-role accumulators."""
    layers = _material_layers(entry)
    surface.base_rgb, surface.alpha = _rgba(source.get("baseColor"), (1.0, 1.0, 1.0, 1.0))
    surface.base_rgb = _material_property(g, "MaterialBaseColor", surface.base_rgb)
    surface.alpha = _material_property(g, "MaterialAlpha", surface.alpha)
    surface.base_rgb, surface.alpha, _ = _run_chain(g, ctx, layers, "base", surface.base_rgb, surface.alpha)

    emissive = _vec(source.get("emissiveColor"), 3, (0.0, 0.0, 0.0))
    emissive = _material_property(g, "MaterialEmissiveColor", emissive)
    glow, _, _ = _run_chain(g, ctx, layers, "glow", emissive, 1.0)
    multiplier = _material_property(g, "MaterialEmissiveStrength", _optional_float(source.get("emissiveMultiplier"), 1.0))
    surface.emission = _mul_rgb(g, glow, _broadcast(g, multiplier))

    normal, _, normal_layers = _run_chain(g, ctx, layers, "normal", (1.0, 1.0, 1.0), 1.0)
    if normal_layers:
        normal = _signed_normal_chain_color(g, ctx, layers, "normal", normal)
        green = ((source.get("normalGreen") or {}).get("green"))
        scale = _optional_float(source.get("normalScale"), _optional_float(entry.get("normalScale"), 1.0))
        surface.normal = _normal_map(g, normal, _first_chain_uv_set(layers, "normal"),
                                     _enum(green, NORMAL_GREENS, "Up", "normal green") == "Down", scale)

    strength = _optional_float(source.get("specularFactor"), 1.0)
    _, specular, _ = _run_chain(g, ctx, layers, "specular", (strength, strength, strength), strength)
    surface.specular_level = _mul_f(g, specular, 0.5)
    tint = _vec(source.get("specularColor"), 3, (1.0, 1.0, 1.0))
    tint = _material_property(g, "MaterialSpecularColor", tint)
    surface.specular_tint, _, _ = _run_chain(g, ctx, layers, "specularColor", tint, 1.0)

    roughness = _optional_float(source.get("roughnessFactor"), 1.0)
    metallic = _optional_float(source.get("metallicFactor"), 0.0)
    packed, _, _ = _run_chain(g, ctx, layers, "metallicRoughness", (1.0, roughness, metallic), 1.0)
    surface.roughness = _component(g, packed, 1)
    surface.metallic = _component(g, packed, 2)

    occlusion, _, occlusion_layers = _run_chain(g, ctx, layers, "occlusion", (1.0, 1.0, 1.0), 1.0)
    if occlusion_layers:
        _apply_occlusion(g, surface, _component(g, occlusion, 0),
                         _optional_float(source.get("occlusionStrength"), 1.0))
    surface.ior = _optional_float(source.get("indexOfRefraction"),
                                  _optional_float(entry.get("indexOfRefraction"), 1.5))
    weight = _optional_float(source.get("transmissionFactor"), 0.0)
    transmitted, _, _ = _run_chain(g, ctx, layers, "transmission", (weight, weight, weight), 1.0)
    surface.transmission_weight = _component(g, transmitted, 0)
    _unwired_layer_nodes(g, ctx, layers)


def _portable_surface(g, ctx, entry, surface):
    """Fill the surface from the portable slots (a material with no source declaration)."""
    surface.base_rgb, surface.alpha = _rgba(entry.get("baseColor"), (1.0, 1.0, 1.0, 1.0))
    surface.base_rgb = _material_property(g, "MaterialBaseColor", surface.base_rgb)
    surface.alpha = _material_property(g, "MaterialAlpha", surface.alpha)
    sampled = _sample(g, ctx, entry["texture"], True, portable_base=True) if entry.get("texture") else None
    if sampled is not None:
        surface.base_rgb = _mul_rgb(g, surface.base_rgb, sampled[0])
        surface.alpha = _mul_f(g, surface.alpha, sampled[1])

    emission = _vec(entry.get("emissiveFactor"), 3, (0.0, 0.0, 0.0))
    emission = _material_property(g, "MaterialEmissiveColor", emission)
    multiplier = _material_property(g, "MaterialEmissiveStrength", _optional_float(entry.get("emissiveStrength"), 1.0))
    surface.emission = _mul_rgb(g, emission, _broadcast(g, multiplier))
    sampled = _sample(g, ctx, entry["emissiveTexture"], True) if entry.get("emissiveTexture") else None
    if sampled is not None:
        surface.emission = _mul_rgb(g, surface.emission, sampled[0])

    sampled = _sample(g, ctx, entry["normalTexture"], False) if entry.get("normalTexture") else None
    if sampled is not None:
        normal = _signed_normal_color(g, ctx, entry["normalTexture"], sampled[0])
        surface.normal = _normal_map(g, normal, _binding_uv_set(entry["normalTexture"]), False,
                                     _optional_float(entry.get("normalScale"), 1.0))

    surface.roughness = _optional_float(entry.get("roughnessFactor"), 1.0)
    surface.metallic = _optional_float(entry.get("metallicFactor"), 0.0)
    sampled = (_sample(g, ctx, entry["metallicRoughnessTexture"], False)
               if entry.get("metallicRoughnessTexture") else None)
    if sampled is not None:
        _, green, blue = g.separate(sampled[0])
        surface.roughness = _mul_f(g, green, surface.roughness)
        surface.metallic = _mul_f(g, blue, surface.metallic)

    strength = _optional_float(entry.get("specularFactor"), 1.0)
    sampled = _sample(g, ctx, entry["specularTexture"], False) if entry.get("specularTexture") else None
    if sampled is not None:
        strength = _mul_f(g, sampled[1], strength)
    surface.specular_level = _mul_f(g, strength, 0.5)
    surface.specular_tint = _vec(entry.get("specularColorFactor"), 3, (1.0, 1.0, 1.0))
    surface.specular_tint = _material_property(g, "MaterialSpecularColor", surface.specular_tint)
    sampled = _sample(g, ctx, entry["specularColorTexture"], True) if entry.get("specularColorTexture") else None
    if sampled is not None:
        surface.specular_tint = _mul_rgb(g, surface.specular_tint, sampled[0])

    sampled = _sample(g, ctx, entry["occlusionTexture"], False) if entry.get("occlusionTexture") else None
    if sampled is not None:
        _apply_occlusion(g, surface, _component(g, sampled[0], 0),
                         _optional_float(entry.get("occlusionStrength"), 1.0))
    surface.ior = _optional_float(entry.get("indexOfRefraction"), 1.5)
    surface.transmission_weight = _optional_float(entry.get("transmissionFactor"), 0.0)
    sampled = _sample(g, ctx, entry["transmissionTexture"], False) if entry.get("transmissionTexture") else None
    if sampled is not None:
        surface.transmission_weight = _mul_f(g, surface.transmission_weight, _component(g, sampled[0], 0))


def _clearcoat_surface(g, ctx, entry, surface):
    """Convert independent linear R/G coat factors and its own normal to Principled inputs; no renderer parity claim."""
    surface.has_clearcoat = True
    source = entry.get("source")
    if source is not None:
        layers = _material_layers(entry)
        weight = _optional_float(source.get("clearcoatFactor"), 0.0)
        roughness = _optional_float(source.get("clearcoatRoughnessFactor"), 0.0)
        coat, _, _ = _run_chain(g, ctx, layers, "clearcoat", (weight, weight, weight), 1.0)
        rough, _, _ = _run_chain(g, ctx, layers, "clearcoatRoughness", (roughness, roughness, roughness), 1.0)
        surface.coat_weight, surface.coat_roughness = _component(g, coat, 0), _component(g, rough, 1)
        normal, _, occurrences = _run_chain(g, ctx, layers, "clearcoatNormal", (1.0, 1.0, 1.0), 1.0)
        if occurrences:
            normal = _signed_normal_chain_color(g, ctx, layers, "clearcoatNormal", normal)
            surface.coat_normal = _normal_map(g, normal, _first_chain_uv_set(layers, "clearcoatNormal"), False,
                                             _optional_float(source.get("clearcoatNormalScale"), 1.0))
        return
    surface.coat_weight = _optional_float(entry.get("clearcoatFactor"), 0.0)
    surface.coat_roughness = _optional_float(entry.get("clearcoatRoughnessFactor"), 0.0)
    sampled = _sample(g, ctx, entry["clearcoatTexture"], False) if entry.get("clearcoatTexture") else None
    if sampled is not None:
        surface.coat_weight = _mul_f(g, surface.coat_weight, _component(g, sampled[0], 0))
    sampled = (_sample(g, ctx, entry["clearcoatRoughnessTexture"], False)
               if entry.get("clearcoatRoughnessTexture") else None)
    if sampled is not None:
        surface.coat_roughness = _mul_f(g, surface.coat_roughness, _component(g, sampled[0], 1))
    binding = entry.get("clearcoatNormalTexture")
    sampled = _sample(g, ctx, binding, False) if binding else None
    if sampled is not None:
        normal = _signed_normal_color(g, ctx, binding, sampled[0])
        surface.coat_normal = _normal_map(g, normal, _binding_uv_set(binding), False,
                                         _optional_float(entry.get("clearcoatNormalScale"), 1.0))
    # Unlinked Coat Normal uses the surface normal, never the base's independently perturbed normal.


def _apply_occlusion(g, surface, occlusion, strength):
    """Ambient-occlusion multiply: base *= 1 + strength * (occlusion - 1)."""
    factor = _add_f(g, 1.0 - strength, _mul_f(g, occlusion, strength))
    surface.base_rgb = _mul_rgb(g, surface.base_rgb, _broadcast(g, factor))


def _normal_map(g, color, set_index, green_down, scale):
    """A tangent-space Normal Map node; the green convention and normal scale are handled in nodes."""
    if green_down:
        red, green, blue = g.separate(color)
        color = g.combine(red, _sub_f(g, 1.0, green), blue)
    if scale != 1.0:
        centered = _sub_rgb(g, _scale_rgb(g, color, 2.0), (1.0, 1.0, 1.0))
        scaled = _mul_rgb(g, centered, (scale, scale, 1.0))
        color = _scale_rgb(g, _add_rgb(g, scaled, (1.0, 1.0, 1.0)), 0.5)
    node = g.node("ShaderNodeNormalMap", "normal_map")
    node.space = "TANGENT"
    if set_index < UV_LAYER_LIMIT:
        node.uv_map = "uv%d" % set_index
    node.inputs["Strength"].default_value = 1.0
    g.plug(color, node.inputs["Color"])
    return node.outputs["Normal"]


def _apply_lighting_model(source, entry, surface):
    """Principled inputs per lighting model (the document-level lighting row)."""
    declared = (source or {}).get("lightingModel", entry.get("lightingModel"))
    model = _enum(declared, LIGHTING_MODELS, "Lambert", "lighting model")
    if model == "Lambert":
        surface.roughness = 1.0
        surface.metallic = 0.0
        surface.specular_level = 0.0
    elif model in ("Phong", "BlinnPhong"):
        glossiness = (source or {}).get("glossiness")
        if glossiness is not None and float(glossiness) > -2.0:
            surface.roughness = math.sqrt(2.0 / (float(glossiness) + 2.0))
    return model


def _vertex_color_use(state):
    """(source, neutral scale RGBA, alpha affects opacity); undeclared state multiplies base color."""
    use = state.get("vertexColorUse")
    if use is None:
        return "AmbientDiffuse", (1.0, 1.0, 1.0, 1.0), True
    # The lighting mode is validated and kept in mt_render_state; lit versus
    # unlit shading follows the material's own unlit declaration.
    _enum(use.get("lighting"), VERTEX_LIGHTING_MODES, what="vertex lighting mode")
    return (_enum(use.get("source"), VERTEX_COLOR_SOURCES, what="vertex color source"),
            _vec(use.get("neutralScale"), 4, (1.0, 1.0, 1.0, 1.0)),
            bool(use.get("useAlphaForOpacity", True)))


def _apply_vertex_color(g, surface, state, key):
    """Route the Color attribute into base color or emission per the declared source (D:578, D:621)."""
    source, neutral, use_alpha = _vertex_color_use(state)
    if source == "Ignore" and not use_alpha:
        return
    node = g.node("ShaderNodeVertexColor", "vertex_color")
    node.layer_name = VERTEX_COLOR_LAYER
    domain, storage = key
    raw = node.outputs["Color"]
    if storage == "byte":
        raw = _srgb(g, raw, True)
    raw = _mul_rgb(g, raw, neutral[:3])
    if source == "AmbientDiffuse":
        if domain == "gamma":
            surface.base_rgb = _srgb(g, _mul_rgb(g, _srgb(g, surface.base_rgb, True), raw), False)
        else:
            surface.base_rgb = _mul_rgb(g, surface.base_rgb, raw)
    elif source == "Emissive":
        surface.emission = _add_rgb(g, surface.emission, _srgb(g, raw, False) if domain == "gamma" else raw)
    if use_alpha:
        surface.alpha = _mul_f(g, surface.alpha, _mul_f(g, node.outputs["Alpha"], neutral[3]))


def _view_angle_factor(g, ramp):
    """The clamped linear opacity ramp over the normal/view dot product (SceneViewAngleOpacity)."""
    if ramp is None or not bool(ramp.get("enabled", True)):
        return 1.0
    start = float(ramp.get("startCosine"))
    stop = float(ramp.get("stopCosine"))
    start_opacity = float(ramp.get("startOpacity"))
    stop_opacity = float(ramp.get("stopOpacity"))
    span = stop - start
    if span == 0.0 or abs(span) < float(ramp.get("degenerateSpanTolerance") or 0.0):
        weight = float(ramp.get("degenerateWeight", 0.5))
    else:
        if bool(ramp.get("absoluteDot", True)):
            layer = g.node("ShaderNodeLayerWeight", "view_angle")
            layer.inputs["Blend"].default_value = 0.5
            dot = _sub_f(g, 1.0, layer.outputs["Facing"])
        else:
            geometry = g.node("ShaderNodeNewGeometry", "view_angle")
            product = g.node("ShaderNodeVectorMath", "view_dot")
            product.operation = "DOT_PRODUCT"
            g.link(geometry.outputs["Normal"], product.inputs[0])
            g.link(geometry.outputs["Incoming"], product.inputs[1])
            # Blender flips the shading normal toward the viewer; undo it on back faces.
            sign = _sub_f(g, 1.0, _mul_f(g, geometry.outputs["Backfacing"], 2.0))
            dot = _mul_f(g, product.outputs["Value"], sign)
        weight = _clamp_f(g, g.math("DIVIDE", _sub_f(g, dot, start), span))
    return _add_f(g, start_opacity, _mul_f(g, weight, stop_opacity - start_opacity))


# ---------------------------------------------------------------------------
# Closures: Principled, emission, blend graph, alpha test
# ---------------------------------------------------------------------------


def _principled_closure(g, surface):
    """A Principled BSDF carrying the lit surface; alpha is handled by the blend graph."""
    node = g.node("ShaderNodeBsdfPrincipled", "principled")
    g.plug(surface.base_rgb, node.inputs["Base Color"])
    g.plug(surface.metallic, node.inputs["Metallic"])
    g.plug(surface.roughness, node.inputs["Roughness"])
    g.plug(surface.transmission_weight, node.inputs["Transmission Weight"])
    if surface.has_clearcoat:
        g.plug(surface.coat_weight, node.inputs["Coat Weight"])
        g.plug(surface.coat_roughness, node.inputs["Coat Roughness"])
        node.inputs["Coat IOR"].default_value = 1.5
        node.inputs["Coat Tint"].default_value = (1.0, 1.0, 1.0, 1.0)
        if surface.coat_normal is not None:
            g.link(surface.coat_normal, node.inputs["Coat Normal"])
    # IndexOfRefraction 0 is the glTF effective-infinity convention.
    node.inputs["IOR"].default_value = 1000.0 if surface.ior == 0.0 else max(1.0, surface.ior)
    g.plug(surface.specular_level, node.inputs["Specular IOR Level"])
    g.plug(surface.specular_tint, node.inputs["Specular Tint"])
    node.inputs["Alpha"].default_value = 1.0
    g.plug(surface.emission, node.inputs["Emission Color"])
    node.inputs["Emission Strength"].default_value = 1.0
    if surface.normal is not None:
        g.link(surface.normal, node.inputs["Normal"])
    return node.outputs["BSDF"]


def _emission_closure(g, color, name):
    """An Emission shader of strength 1 carrying an exact linear color."""
    node = g.node("ShaderNodeEmission", name)
    g.plug(color, node.inputs["Color"])
    node.inputs["Strength"].default_value = 1.0
    return node.outputs["Emission"]


def _transparent_closure(g, color):
    """A Transparent BSDF passing the destination through ``color``."""
    node = g.node("ShaderNodeBsdfTransparent", "transparent")
    g.plug(color, node.inputs["Color"])
    return node.outputs["BSDF"]


def _add_closures(g, first, second):
    """Add Shader of two optional closures."""
    if first is None:
        return second
    if second is None:
        return first
    node = g.node("ShaderNodeAddShader", "add")
    g.link(first, node.inputs[0])
    g.link(second, node.inputs[1])
    return node.outputs["Shader"]


def _mix_closures(g, factor, first, second):
    """Mix Shader: (1 - factor) * first + factor * second; an absent closure contributes nothing."""
    node = g.node("ShaderNodeMixShader", "mix")
    g.plug(factor, node.inputs["Fac"])
    if first is not None:
        g.link(first, node.inputs[1])
    if second is not None:
        g.link(second, node.inputs[2])
    return node.outputs["Shader"]


def _poly_rgb(g, terms, s_rgb, s_a):
    """c0 + c1*S + c2*Sa + c3*S*S + c4*S*Sa per RGB channel; ``terms`` holds three 5-term lists."""
    c0, c1, c2, c3, c4 = (tuple(terms[channel][power] for channel in range(3)) for power in range(5))
    result = c0
    if any(c1):
        result = _add_rgb(g, result, _mul_rgb(g, c1, s_rgb))
    if any(c2):
        result = _add_rgb(g, result, _mul_rgb(g, c2, _broadcast(g, s_a)))
    if any(c3):
        result = _add_rgb(g, result, _mul_rgb(g, c3, _mul_rgb(g, s_rgb, s_rgb)))
    if any(c4):
        result = _add_rgb(g, result, _mul_rgb(g, c4, _scale_rgb(g, s_rgb, s_a)))
    return result


def _uniform_source_scale(terms):
    """(k0, k1) when E = S * (k0 + k1 * Sa) with one k for R, G and B, else None."""
    rgb = terms[:3]
    if any(term[0] != 0.0 or term[2] != 0.0 or term[3] != 0.0 for term in rgb):
        return None
    if len({term[1] for term in rgb}) != 1 or len({term[4] for term in rgb}) != 1:
        return None
    return rgb[0][1], rgb[0][4]


def _blend_closure(g, surface, unlit_color, emission_terms, transmission_terms, record):
    """Draw a PORTABLE alpha mode (Blend or Additive, glTF semantics) as E + clamp(T) * Cd in linear light.

    Only a material without an enabled affine render-state blend comes here: glTF defines its Blend and Additive modes
    on linear values, so the emission term plus a Transparent BSDF is their own semantics (a render-state blend is the
    source framebuffer's display-encoded equation and goes through _display_blend_closure instead). An unlit surface's
    source color is a value, so E is an exact Emission. A lit surface keeps its lighting when E is the lit closure scaled
    by k(Sa) within [0, 1] (Mix Shader); otherwise E falls back to the unlit color and the record says so. T reads the
    unlit color when it depends on the source color.
    """
    alpha = surface.alpha
    emission = None
    route = "unlit-emission"
    scale = _uniform_source_scale(emission_terms) if surface.lit else None
    if surface.lit and scale is not None and 0.0 <= min(scale[0], scale[0] + scale[1]) \
            and max(scale[0], scale[0] + scale[1]) <= 1.0:
        route = "lit-scaled"
        factor = _add_f(g, scale[0], _mul_f(g, alpha, scale[1]))
        if _is_socket(factor) or float(factor) != 0.0:
            lit = _principled_closure(g, surface)
            emission = lit if not _is_socket(factor) and float(factor) == 1.0 else _mix_closures(g, factor, None, lit)
    else:
        if surface.lit:
            route = "lit-emission-fallback"
        value = _max_rgb(g, _poly_rgb(g, emission_terms[:3], unlit_color, alpha), (0.0, 0.0, 0.0))
        if _is_socket(value) or any(component != 0.0 for component in _as_components(value, 3)):
            emission = _emission_closure(g, value, "blend_emission")
    transmission = _clamp_rgb(g, _poly_rgb(g, transmission_terms[:3], unlit_color, alpha))
    record["route"] = route
    record["transmissionReadsSourceColor"] = any(
        term[1] != 0.0 or term[3] != 0.0 or term[4] != 0.0 for term in transmission_terms[:3])
    transparent = None
    if _is_socket(transmission) or any(component != 0.0 for component in transmission):
        transparent = _transparent_closure(g, transmission)
    closure = _add_closures(g, emission, transparent)
    return closure if closure is not None else _emission_closure(g, (0.0, 0.0, 0.0), "blend_black")


# ---------------------------------------------------------------------------
# Display-space blend: a render-state equation drawn as a fit of the source's display-encoded result
# ---------------------------------------------------------------------------
#
# Gamebryo writes clamp(k0 + k1 * Cd) per channel on display-encoded values (k0 the source term, k1 the destination
# factor: the compiled polynomials evaluated on the display source); Blender composites E + T * lin(Cd) in scene-linear
# light and cannot read Cd. The writer chooses a fit of E and T from display-space k0 and k1 and states it in
# renderState.blend.display (C# BlendDisplayApproximation); this section draws it exactly, per channel, the way the
# display-blend probe's variant drew it in Blender 5.1 (both engines within 1/255 of display_blend_math). Constants fold
# in Python; sockets become Math nodes; the sRGB curves are the mt_srgb_encode / mt_srgb_decode channel chains.


def _display_number(entry, member, what, minimum=None, maximum=None, above=None):
    """A required finite number of a display record, range-checked."""
    value = entry.get(member)
    if value is None or isinstance(value, bool) or not isinstance(value, (int, float)):
        raise PackageError("The blend display %s lacks the number '%s'." % (what, member))
    number = float(value)
    if (not math.isfinite(number) or (minimum is not None and number < minimum)
            or (maximum is not None and number > maximum) or (above is not None and number <= above)):
        raise PackageError("The blend display %s's '%s' is out of range: %r." % (what, member, value))
    return number


def _display_record(display, material_name):
    """Validate renderState.blend.display and return it normalized: {family, fit, bound, lit}.

    Every enabled affine render-state blend carries one (the writer decides, the importer draws); a missing or
    malformed record is a PackageError, never a silent fallback to another graph.
    """
    if not isinstance(display, dict):
        raise PackageError("Material '%s': an enabled affine render-state blend has no display record." % material_name)
    family = _enum(display.get("family"), DISPLAY_FAMILIES, what="blend display family")
    fit_entry = display.get("fit")
    if not isinstance(fit_entry, dict):
        raise PackageError("Material '%s': the blend display record has no fit." % material_name)
    form = _enum(fit_entry.get("kind"), DISPLAY_FIT_KINDS, what="blend display fit")
    fit = {"kind": form}
    if form == "one":
        fit["xa"] = _display_number(fit_entry, "xa", "fit", 0.0, 1.0)
    elif form in ("two", "anchored"):
        fit["x1"] = _display_number(fit_entry, "x1", "fit", 0.0, 1.0)
        fit["x2"] = _display_number(fit_entry, "x2", "fit", maximum=1.0, above=fit["x1"])
        fit["tmax"] = _display_number(fit_entry, "tmax", "fit", above=0.0)
        if form == "anchored":
            fit["frac"] = _display_number(fit_entry, "frac", "fit", 0.0)
            fit["guard"] = _display_number(fit_entry, "guard", "fit", above=0.0)
    lit = None
    lit_entry = display.get("lit")
    if lit_entry is not None:
        if not isinstance(lit_entry, dict):
            raise PackageError("Material '%s': the blend display lit curve is not an object." % material_name)
        shape = _enum(lit_entry.get("form"), DISPLAY_LIT_FORMS, what="blend display lit form")
        lit = {"form": shape}
        if shape == "power":
            lit["p"] = _display_number(lit_entry, "p", "lit curve", above=0.0)
        elif shape == "scaledPower":
            lit["s"] = _display_number(lit_entry, "s", "lit curve", 0.0)
            lit["p"] = _display_number(lit_entry, "p", "lit curve", above=0.0)
            lit["mmax"] = _display_number(lit_entry, "mmax", "lit curve", 0.0, DISPLAY_LIT_FACTOR_MAXIMUM)
            lit["q"] = _display_number(lit_entry, "q", "lit curve", 0.0)
            lit["r"] = _display_number(lit_entry, "r", "lit curve", above=0.0)
            lit["tmax"] = _display_number(lit_entry, "tmax", "lit curve", 0.0)
        elif shape == "constant":
            lit["m"] = _display_number(lit_entry, "m", "lit curve", 0.0, DISPLAY_LIT_FACTOR_MAXIMUM)
            lit["tau"] = _display_number(lit_entry, "tau", "lit curve", 0.0)
        else:
            # linear: m(As) = (m + mAlpha As)^p within [0, 2] and tau(As) = (tau + tauAlpha As)^p over As in [0, 1], both
            # bases at least 0; the bases are affine in As and p is positive, so the endpoints bound them
            for member in ("m", "mAlpha", "tau", "tauAlpha"):
                lit[member] = _display_number(lit_entry, member, "lit curve")
            lit["p"] = _display_number(lit_entry, "p", "lit curve", above=0.0)
            ends = (lit["m"], lit["m"] + lit["mAlpha"])
            # max(ends)^p > 2 compared through logarithms, so a huge exponent is refused rather than overflowing
            if min(ends) < 0.0 or (max(ends) > 0.0 and lit["p"] * math.log(max(ends)) > math.log(DISPLAY_LIT_FACTOR_MAXIMUM)):
                raise PackageError("Material '%s': the linear lit curve's m leaves [0, %g]: bases %r, exponent %r." % (
                    material_name, DISPLAY_LIT_FACTOR_MAXIMUM, ends, lit["p"]))
            if min(lit["tau"], lit["tau"] + lit["tauAlpha"]) < 0.0:
                raise PackageError("Material '%s': the linear lit curve's tau is negative." % material_name)
        lit["bound"] = _display_number(lit_entry, "bound", "lit curve", 0.0)
    return {"family": family, "fit": fit, "bound": _display_number(display, "bound", "record", 0.0), "lit": lit}


def _nonzero(value):
    """Whether a pipeline scalar can be nonzero: a socket, or a nonzero constant."""
    return _is_socket(value) or float(value) != 0.0


def _div_f(g, a, b):
    """Blender's DIVIDE, a / b and 0 where b is 0; constants fold."""
    if not _is_socket(a) and not _is_socket(b):
        return float(a) / float(b) if float(b) != 0.0 else 0.0
    if not _is_socket(b) and float(b) == 1.0:
        return a
    return g.math("DIVIDE", a, b)


def _pow_f(g, base, exponent):
    """POWER on a nonnegative base; constants fold, an exponent of one is the base."""
    if not _is_socket(base) and not _is_socket(exponent):
        return math.pow(max(float(base), 0.0), float(exponent))
    if not _is_socket(exponent) and float(exponent) == 1.0:
        return base
    return g.math("POWER", base, exponent)


def _clamp_range_f(g, value, low, high):
    """Clamp to [low, high] (a MINMAX Clamp node for a socket; its bounds are plain float inputs)."""
    if not _is_socket(value):
        return min(float(high), max(float(low), float(value)))
    node = g.node("ShaderNodeClamp", "clamp")
    node.clamp_type = "MINMAX"
    g.link(value, node.inputs["Value"])
    node.inputs["Min"].default_value = float(low)
    node.inputs["Max"].default_value = float(high)
    return node.outputs["Result"]


def _srgb_encode_f(g, x):
    """One channel of mt_srgb_encode: the Math-node chain for a socket, the Python mirror for a constant."""
    return _srgb_encode_channel(g, x) if _is_socket(x) else _srgb_encode_value(x)


def _srgb_decode_f(g, x):
    """One channel of mt_srgb_decode: the Math-node chain for a socket, the Python mirror for a constant."""
    return _srgb_decode_channel(g, x) if _is_socket(x) else _srgb_decode_value(x)


def _poly_f(g, terms, s, s_a):
    """c0 + c1*S + c2*Sa + c3*S*S + c4*S*Sa for one channel; zero coefficients add no node."""
    c0, c1, c2, c3, c4 = (float(term) for term in terms)
    result = c0
    if c1:
        result = _add_f(g, result, _mul_f(g, c1, s))
    if c2:
        result = _add_f(g, result, _mul_f(g, c2, s_a))
    if c3:
        result = _add_f(g, result, _mul_f(g, c3, _mul_f(g, s, s)))
    if c4:
        result = _add_f(g, result, _mul_f(g, c4, _mul_f(g, s, s_a)))
    return result


def _value_node(g, value):
    """A Value node carrying a constant (how a color component outside [0, 1] reaches a color input)."""
    node = g.node("ShaderNodeValue", "value")
    node.outputs[0].default_value = float(value)
    return node.outputs[0]


def _separate_color(g, rgb):
    """(R, G, B) scalars of an RGB value: constants fold, a socket goes through a Separate Color node."""
    if not _is_socket(rgb):
        return _as_components(rgb, 3)
    node = g.node("ShaderNodeSeparateColor", "separate_color")
    node.mode = "RGB"
    g.link(rgb, node.inputs["Color"])
    return node.outputs["Red"], node.outputs["Green"], node.outputs["Blue"]


def _display_color(g, values):
    """An RGB value for an Emission or Transparent BSDF color from three scalars.

    THE RULE (display_blend_constants.json importerRules; probe 2026-09-27): a color component above 1 (or below 0) is
    never a socket default, because whether Blender stores and composites one is not established; such a constant
    arrives through a Value node into a Combine Color, the path the probe's linked sentinels measured unclamped in both
    engines. A color of constants within [0, 1] stays a default.
    """
    values = [value if _is_socket(value) or 0.0 <= float(value) <= 1.0 else _value_node(g, value) for value in values]
    if not any(_is_socket(value) for value in values):
        return tuple(float(value) for value in values)
    node = g.node("ShaderNodeCombineColor", "combine_color")
    node.mode = "RGB"
    for value, name in zip(values, ("Red", "Green", "Blue")):
        g.plug(value, node.inputs[name])
    return node.outputs["Color"]


def _display_fit_channel(g, fit, emission_terms, transmission_terms, s_linear, alpha):
    """(E, T) of one channel: the display fit on the compiled terms (display_blend_math.fit_terms, node for node).

    Sd = clamp(encode(S)) and a = clamp(Sa) (the UNORM target saturates the source), k0 = poly(E terms, Sd, a),
    k1 = poly(T terms, Sd, a);
      exact     E = decode(clamp(k0)) (E = clamp(S) when k0 is Sd itself), T = k1
      one       E = max(decode(clamp(k0 + xa)) - lin(xa), 0), T = 1
      two       Y_i = decode(clamp(k0 + k1 x_i)), T = clamp((Y2 - Y1) / (lin(x2) - lin(x1)), 0, tmax), E = max(Y1 - T lin(x1), 0)
      anchored  as two with x2 -> max(min(x2, x1 + frac max((1 - k0) / k1 - x1, 0)), x1 + guard), the saturation point a
                safe divide (0 where k1 is 0) and the node decoded in the graph.
    """
    form = fit["kind"]
    exact_source = form == "exact" and [float(term) for term in emission_terms] == [0.0, 1.0, 0.0, 0.0, 0.0]
    read = (transmission_terms,) if exact_source else (emission_terms, transmission_terms)
    # the encoded source and the clamped alpha only where a term reads them, so no unused node is built
    sd = _clamp_f(g, _srgb_encode_f(g, s_linear)) if any(float(terms[i]) != 0.0 for terms in read for i in (1, 3, 4)) else 0.0
    a = _clamp_f(g, alpha) if any(float(terms[i]) != 0.0 for terms in read for i in (2, 4)) else 0.0
    k1 = _poly_f(g, transmission_terms, sd, a)
    if exact_source:
        return _clamp_f(g, s_linear), k1
    k0 = _poly_f(g, emission_terms, sd, a)
    if form == "exact":
        return _srgb_decode_f(g, _clamp_f(g, k0)), k1
    if form == "one":
        xa = fit["xa"]
        return _max_f(g, _sub_f(g, _srgb_decode_f(g, _clamp_f(g, _add_f(g, k0, xa))), _srgb_decode_value(xa)), 0.0), 1.0
    x1, x2, tmax = fit["x1"], fit["x2"], fit["tmax"]
    node1 = _srgb_decode_value(x1)
    y1 = _srgb_decode_f(g, _clamp_f(g, _add_f(g, k0, _mul_f(g, k1, x1))))
    if form == "two":
        y2 = _srgb_decode_f(g, _clamp_f(g, _add_f(g, k0, _mul_f(g, k1, x2))))
        transmission = _clamp_range_f(g, _mul_f(g, _sub_f(g, y2, y1), 1.0 / (_srgb_decode_value(x2) - node1)), 0.0, tmax)
    else:
        saturation = _div_f(g, _sub_f(g, 1.0, k0), k1)
        node2 = _max_f(g, _min_f(g, x2, _add_f(g, x1, _mul_f(g, fit["frac"], _max_f(g, _sub_f(g, saturation, x1), 0.0)))),
                       x1 + fit["guard"])
        y2 = _srgb_decode_f(g, _clamp_f(g, _add_f(g, k0, _mul_f(g, k1, node2))))
        transmission = _clamp_range_f(g, _div_f(g, _sub_f(g, y2, y1), _sub_f(g, _srgb_decode_f(g, node2), node1)), 0.0, tmax)
    emission = _max_f(g, _sub_f(g, y1, _mul_f(g, transmission, node1)), 0.0)
    return emission, transmission


def _display_lit_factors(g, lit, alpha):
    """(m, tau) of a lit curve at the clamped source alpha (display_blend_math.lit_terms); the linear form is
    (m + mAlpha a)^p, (tau + tauAlpha a)^p, a zero coefficient adding no node and an exponent of 1 no POWER node."""
    a = _clamp_f(g, alpha)
    shape = lit["form"]
    if shape == "power":
        return _pow_f(g, a, lit["p"]), _pow_f(g, _sub_f(g, 1.0, a), lit["p"])
    if shape == "scaledPower":
        factor = _min_f(g, lit["mmax"], _mul_f(g, lit["s"], _pow_f(g, a, lit["p"])))
        transmission = _min_f(g, lit["tmax"], _add_f(g, 1.0, _mul_f(g, lit["q"], _pow_f(g, a, lit["r"]))))
        return factor, transmission
    if shape == "linear":
        factor = _add_f(g, lit["m"], _mul_f(g, lit["mAlpha"], a)) if lit["mAlpha"] else lit["m"]
        transmission = _add_f(g, lit["tau"], _mul_f(g, lit["tauAlpha"], a)) if lit["tauAlpha"] else lit["tau"]
        return _pow_f(g, factor, lit["p"]), _pow_f(g, transmission, lit["p"])
    return lit["m"], lit["tau"]


def _scaled_closure(g, factor, closure):
    """factor * closure for a factor in [0, 1] (Mix Shader against no closure); None when the factor is the constant 0."""
    if not _is_socket(factor):
        if float(factor) == 0.0:
            return None
        if float(factor) == 1.0:
            return closure
    return _mix_closures(g, factor, None, closure)


def _display_blend_route(lit, display):
    """The route _display_blend_closure draws: ``display-lit`` for a lit surface whose record carries a lit curve,
    ``display-lit-fallback`` for a lit surface without one, ``display`` for an unlit surface (the harness reads it too)."""
    if not lit:
        return "display"
    return "display-lit" if display.get("lit") is not None else "display-lit-fallback"


def _display_blend_closure(g, surface, unlit_color, emission_terms, transmission_terms, display, record):
    """Draw an enabled affine render-state blend as the display fit its package record declares (design 4.4, set B).

    A lit surface whose record carries a lit curve (a tabulated one, or the generic linear curve of any other lit-scaled
    equation, raised to its exponent) draws E = m(As) times the lit closure, through two Mix Shader factors min(m, 1) and clamp(m - 1, 0, 1)
    (so m reaches 2), plus a Transparent BSDF of tau(As); the curve is blind to the lit color (route ``display-lit``).
    Every other surface draws the fit per channel from the unlit color (route
    ``display``, or ``display-lit-fallback`` for a lit surface without a curve, whose lighting the admission reports
    lost unless the source term is identically zero). A transmission above 1 reaches the Transparent BSDF through Value
    nodes or Math-node outputs, never as a socket default. The record gains the route; ``display`` already holds the
    package's display record verbatim.
    """
    alpha = surface.alpha
    lit = display["lit"]
    route = _display_blend_route(surface.lit, display)
    if route == "display-lit":
        factor, tau = _display_lit_factors(g, lit, alpha)
        emission = None
        if _nonzero(factor):
            principled = _principled_closure(g, surface)
            emission = _add_closures(g, _scaled_closure(g, _clamp_f(g, factor), principled),
                                     _scaled_closure(g, _clamp_f(g, _sub_f(g, factor, 1.0)), principled))
        transmission = [tau, tau, tau]
    else:
        reads_color = any(float(terms[channel][i]) != 0.0 for terms in (emission_terms, transmission_terms)
                          for channel in range(3) for i in (1, 3, 4))
        channels = _separate_color(g, unlit_color) if reads_color else (0.0, 0.0, 0.0)
        emissions, transmission = [], []
        for channel in range(3):
            value, weight = _display_fit_channel(g, display["fit"], emission_terms[channel], transmission_terms[channel],
                                                 channels[channel], alpha)
            emissions.append(value)
            transmission.append(weight)
        emission = None
        if any(_nonzero(value) for value in emissions):
            emission = _emission_closure(g, _display_color(g, emissions), "blend_emission")
    transparent = None
    if any(_nonzero(weight) for weight in transmission):
        transparent = _transparent_closure(g, _display_color(g, transmission))
    record["route"] = route
    record["transmissionReadsSourceColor"] = any(
        term[1] != 0.0 or term[3] != 0.0 or term[4] != 0.0 for term in transmission_terms[:3])
    closure = _add_closures(g, emission, transparent)
    return closure if closure is not None else _emission_closure(g, (0.0, 0.0, 0.0), "blend_black")


def _float32_neighbors(value):
    """(largest float32 <= value, smallest float32 >= value); equal when value is a float32."""
    rounded = np.float32(value)
    if float(rounded) == value:
        return float(rounded), float(rounded)
    if float(rounded) < value:
        return float(rounded), float(np.nextafter(rounded, np.float32(np.inf)))
    return float(np.nextafter(rounded, np.float32(-np.inf))), float(rounded)


def _compare(g, value, reference, function):
    """1 where ``value (function) reference`` holds, else 0, exactly for float32 inputs.

    The double reference is replaced by its float32 neighbors so the GPU's
    single-precision comparison selects the same values the double one does.
    """
    lower, upper = _float32_neighbors(float(reference))
    exact = lower == upper

    def less(a, b):
        return float(a < b) if not _is_socket(a) else g.math("LESS_THAN", a, b)

    def greater(a, b):
        return float(a > b) if not _is_socket(a) else g.math("GREATER_THAN", a, b)

    if function == "Never":
        return 0.0
    if function == "Always":
        return 1.0
    if function == "Less":
        return less(value, upper)
    if function == "LessEqual":
        return _sub_f(g, 1.0, greater(value, lower))
    if function == "Greater":
        return greater(value, lower)
    if function == "GreaterEqual":
        return _sub_f(g, 1.0, less(value, upper))
    if function == "Equal":
        return _mul_f(g, _sub_f(g, 1.0, less(value, upper)), _sub_f(g, 1.0, greater(value, lower))) if exact else 0.0
    return _add_f(g, less(value, upper), greater(value, lower)) if exact else 1.0


def _alpha_test_closure(g, closure, alpha, function, reference):
    """Mix toward a fully transparent branch where the alpha comparison fails."""
    passed = _compare(g, alpha, reference, function)
    if not _is_socket(passed):
        return closure if float(passed) == 1.0 else _transparent_closure(g, (1.0, 1.0, 1.0))
    return _mix_closures(g, passed, _transparent_closure(g, (1.0, 1.0, 1.0)), closure)


def _set_if_exposed(owner, name, value):
    """Set an optional setting only when this Blender exposes it (an RNA property lookup, not a version switch).

    Used only where the value is cosmetic or an optional refinement, never
    for data the fidelity report depends on.
    """
    if name in owner.bl_rna.properties:
        setattr(owner, name, value)


# ---------------------------------------------------------------------------
# Material assembly
# ---------------------------------------------------------------------------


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
    selects the display-space graph.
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
    portable = _portable_blend_terms(alpha_mode)
    record["source"] = record.get("source", "alphaMode")
    if portable is None:
        return None, None, record
    record["emission"], record["transmission"] = portable
    return portable[0], portable[1], record


def _clearcoat_declared(entry):
    """Mirror the portable material's HasClearcoat predicate, retaining zero-factor texture declarations."""
    source = entry.get("source")
    if source is not None and (any(source.get(name) is not None for name in
                                  ("clearcoatFactor", "clearcoatRoughnessFactor", "clearcoatNormalScale"))
            or any(layer.get("role") in ("Clearcoat", "ClearcoatRoughness", "ClearcoatNormal")
                   for layer in source.get("layers") or [])):
        return True
    return (entry.get("clearcoatFactor", 0.0) != 0.0 or entry.get("clearcoatRoughnessFactor", 0.0) != 0.0
            or entry.get("clearcoatNormalScale", 1.0) != 1.0
            or any(entry.get(slot) is not None for slot in
                   ("clearcoatTexture", "clearcoatRoughnessTexture", "clearcoatNormalTexture")))


def _clearcoat_limitation(entry):
    """Refuse unimplemented compositions and malformed factors before allocating Blender material data."""
    source = entry.get("source")
    values = source if source is not None else entry
    for name, default, unit_range in (("clearcoatFactor", 0.0, True),
                                      ("clearcoatRoughnessFactor", 0.0, True),
                                      ("clearcoatNormalScale", 1.0, False)):
        value = values.get(name)
        value = default if value is None and source is not None else values.get(name, default)
        if isinstance(value, bool) or not isinstance(value, (int, float)) or not float("-inf") < value < float("inf"):
            return "Clearcoat factors must be finite numbers."
        if unit_range and not 0.0 <= value <= 1.0:
            return "Clearcoat weight and roughness must be between zero and one."
    if not _clearcoat_declared(entry):
        return None
    if source is not None:
        if not _clearcoat_declared({"source": source}):
            return "Clearcoat requires its factors and layers in the authoritative source declaration."
        for role, channels, factor in (("Clearcoat", (0,), _optional_float(source.get("clearcoatFactor"), 0.0)),
                ("ClearcoatRoughness", (1,), _optional_float(source.get("clearcoatRoughnessFactor"), 0.0)),
                ("ClearcoatNormal", (0, 1, 2), 1.0)):
            layers = [layer for layer in source.get("layers") or [] if layer.get("role") == role]
            if len(layers) > 1:
                return "Clearcoat requires at most one layer per role."
            for layer in layers:
                for channel in channels:
                    projection = _clearcoat_layer_projection(layer, channel)
                    if projection is None:
                        return "Clearcoat requires independent unclamped identity-channel layers."
                    uses_source, multiplier = projection
                    maximum = (factor if uses_source else 1.0) * multiplier
                    if (not float("-inf") < maximum < float("inf") or not 0.0 <= maximum <= 1.0
                            or role == "ClearcoatNormal" and multiplier != 1.0):
                        return "Clearcoat requires bounded factors and an unscaled RGB normal sample."
    if bool(values.get("unlit", False)) or values.get("lightingModel", "Lambert") != "MetallicRoughness":
        return "Clearcoat requires a lit metallic-roughness Principled surface."
    blend = (entry.get("renderState") or {}).get("blend")
    if (blend is not None and bool(blend.get("enabled", True))) or entry.get("alphaMode") in ("Blend", "Additive"):
        return "Clearcoat combined with framebuffer blending is not implemented."
    return None


def _clearcoat_layer_projection(layer, channel):
    """Reuse the existing scalar layer proof after moving exactly the consumed channel into its red slot."""
    # No authored value is mutated; the same red proof validates each required identity swizzle/equation.
    swizzle = layer.get("swizzle") or ("Red", "Green", "Blue", "Alpha")
    if len(swizzle) != 4 or swizzle[channel] != ("Red", "Green", "Blue", "Alpha")[channel]:
        return None
    def project(values, default):
        result = list(_vec(values, 4, default))
        result[0] = result[channel]
        return result
    equation = dict(layer.get("colorOp") or {})
    for key in ("sourceFactor", "destinationFactor"):
        term = dict(equation.get(key) or {})
        term["constant"] = project(term.get("constant"), (0, 0, 0, 0))
        term["scale"] = project(term.get("scale"), (0, 0, 0, 0))
        equation[key] = term
    projected = dict(layer, swizzle=("Red", "Green", "Blue", "Alpha"), colorOp=equation,
                     constant=project(layer.get("constant"), (1, 1, 1, 1)),
                     resultScale=project(layer.get("resultScale"), (1, 1, 1, 1)))
    return _transmission_layer_projection(projected)


def _source_transmission_declared(entry):
    """Preserve absent versus explicit zero and exact transmission source-layer identity."""
    source = entry.get("source")
    return source is not None and (source.get("transmissionFactor") is not None or any(
        _enum(layer.get("role"), LAYER_ROLES, what="layer role") == "Transmission"
        for layer in source.get("layers") or []))


def _ordinary_transmission_limitation(entry):
    """Reject unsupported ordinary transmission combinations without interpreting source framebuffer blending as a weight."""
    source = entry.get("source")
    declared = _source_transmission_declared(entry)
    weight = _optional_float((source if source is not None else entry).get("transmissionFactor"), 0.0)
    if not math.isfinite(weight) or not 0.0 <= weight <= 1.0:
        return "Ordinary transmission factor must be finite and between zero and one."
    if not declared and _optional_float(entry.get("transmissionFactor"), 0.0) == 0.0 and entry.get("transmissionTexture") is None:
        return None
    if source is not None and not declared:
        return "Ordinary transmission requires its factor and layers in the authoritative source material declaration."
    maximum = weight
    for layer in (source or {}).get("layers") or []:
        if _enum(layer.get("role"), LAYER_ROLES, what="layer role") != "Transmission":
            continue
        projection = _transmission_layer_projection(layer)
        if projection is None:
            return "Transmission layers require independent unclamped red-channel replacement or modulation."
        uses_source, multiplier = projection
        maximum = (maximum if uses_source else 1.0) * multiplier
        if not math.isfinite(maximum) or multiplier < 0.0 or not 0.0 <= maximum <= 1.0:
            return "Transmission layer output must remain within [0, 1] for every normalized red sample."
    if bool((source if source is not None else entry).get("unlit", False)):
        return "Ordinary transmission requires a lit Principled surface; the unlit emission-only path cannot retain it."
    if _enum((source if source is not None else entry).get("lightingModel"), LIGHTING_MODELS, "Lambert", "lighting model") != "MetallicRoughness":
        return "Ordinary transmission currently requires metallic-roughness lighting; another lighting model would change its Principled factors."
    state = entry.get("renderState") or {}
    blend = state.get("blend")
    if blend is not None and bool(blend.get("enabled", True)):
        return "Ordinary transmission cannot also apply an enabled source blend equation; their combined closure is not implemented."
    if _enum(entry.get("alphaMode"), ALPHA_MODES, "Opaque", "alpha mode") in ("Blend", "Additive"):
        return "Ordinary transmission with portable Blend/Additive alpha requires a combined closure that is not implemented."
    return None


def _transmission_layer_projection(layer):
    """Mirror Core's consumed-red projection proof; arbitrary layer algebra is not admitted as a bounded weight."""
    equation = layer.get("colorOp") or {}
    swizzle = layer.get("swizzle") or ("Red", "Green", "Blue", "Alpha")
    if (bool(layer.get("clampResult", False)) or bool(equation.get("clamp", True)) or len(swizzle) != 4
            or _enum(swizzle[0], TEXTURE_CHANNELS, what="texture channel") != "Red"
            or _enum(equation.get("operation"), BLEND_OPERATIONS, "Add", "blend operation") != "Add"):
        return None

    def matches(term, constant, scale, selector):
        """Compare only the consumed channel, ignoring inactive selectors exactly as Core does."""
        term = term or {}
        return (_vec(term.get("constant"), 4, (0, 0, 0, 0))[0] == constant
                and _vec(term.get("scale"), 4, (0, 0, 0, 0))[0] == scale
                and (scale == 0 or _enum(term.get("input"), BLEND_INPUTS, "Zero", "blend input") == selector))

    source, destination = equation.get("sourceFactor"), equation.get("destinationFactor")
    replacement = matches(source, 1, 0, "Zero") and matches(destination, 0, 0, "Zero")
    modulates = (matches(source, 0, 1, "DestinationColor") and matches(destination, 0, 0, "Zero")
                 or matches(source, 0, 0, "Zero") and matches(destination, 0, 1, "SourceColor"))
    if not replacement and not modulates:
        return None
    multiplier = (_vec(layer.get("constant"), 4, (1, 1, 1, 1))[0]
                  * _vec(layer.get("resultScale"), 4, (1, 1, 1, 1))[0])
    return not replacement, multiplier


def _build_material(ctx, index, key, culling):
    """Create one material variant: surface values, lighting, blend graph, alpha test and settings."""
    entry = ctx.manifest["materials"][index]
    limitation = _ordinary_transmission_limitation(entry) or _clearcoat_limitation(entry)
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


# ---------------------------------------------------------------------------
# Geometry: one mesh datablock per primitive, n-gons welded over point indices
# ---------------------------------------------------------------------------


NORMAL_MODES = ("Vertex", "Flat")
PRIMITIVE_PURPOSES = ("Render", "Collision", "Shadow", "Occluder", "Helper", "NoDraw")
ATTRIBUTE_DOMAINS = ("Vertex", "Point", "Face", "FaceCorner")
ATTRIBUTE_COMPONENT_TYPES = tuple(COMPONENT_DTYPES)


def _attribute_layout(component_type, components, normalized):
    """(Blender data type, RNA value property) per BlendAdmission.ClassifyAttribute, or None.

    None is the admission's ``attribute-unrepresentable`` row: the stream
    stays in the package only and is listed in ``mt_attributes``.
    """
    if component_type == "Float32":
        return {1: ("FLOAT", "value"), 2: ("FLOAT2", "vector"), 3: ("FLOAT_VECTOR", "vector"),
                4: ("FLOAT_COLOR", "color")}.get(components)
    if component_type == "Int32":
        return {1: ("INT", "value"), 2: ("INT32_2D", "value")}.get(components)
    if component_type == "Int8" and components == 1:
        return "INT8", "value"
    if component_type == "UInt8" and components == 4 and normalized:
        return "BYTE_COLOR", "color_srgb"
    if component_type in ("UInt8", "Int16", "UInt16") and components == 1:
        return "INT", "value"
    if component_type in ("Int16", "UInt16") and components == 2:
        return "INT32_2D", "value"
    return None


class _PrimitiveGeometry:
    """A built primitive mesh and the index maps the skin and morph steps need."""

    __slots__ = ("mesh", "label", "vertex_count", "vertex_to_blender", "representatives", "welded",
                 "positions", "shape_keys_done")

    def __init__(self, mesh, label, vertex_count, vertex_to_blender, representatives, welded, positions):
        self.mesh = mesh
        self.label = label
        self.vertex_count = vertex_count
        self.vertex_to_blender = vertex_to_blender      # per primitive vertex: Blender vertex index
        self.representatives = representatives          # per Blender vertex: first primitive vertex
        self.welded = welded
        self.positions = positions                      # primitive positions, float32 (n, 3)
        self.shape_keys_done = False

    def to_blender(self, per_vertex, what):
        """Reduce a per-primitive-vertex array to Blender vertices, requiring welded vertices to agree."""
        if not self.welded:
            return per_vertex
        reduced = per_vertex[self.representatives]
        if not np.array_equal(reduced[self.vertex_to_blender], per_vertex):
            mismatch = int(np.nonzero(np.any((reduced[self.vertex_to_blender] != per_vertex)
                                             .reshape(len(per_vertex), -1), axis=1))[0][0])
            raise PackageError("%s: vertex %d shares a source point with vertex %d but has different %s."
                               % (self.label, mismatch, int(self.representatives[self.vertex_to_blender[mismatch]]),
                                  what))
        return reduced


def _reversed_corner_order(sizes):
    """Corner permutation reversing each face's winding while keeping its first corner."""
    total = int(sizes.sum())
    start = np.repeat(np.cumsum(sizes) - sizes, sizes)
    size = np.repeat(sizes, sizes)
    offset = np.arange(total, dtype=np.int64) - start
    return start + (size - offset) % size


def _read_topology(ctx, primitive, vertex_count, label):
    """(face sizes, corner vertex indices in source order, whether faces were declared) for one primitive."""
    faces = primitive.get("faces")
    if faces is not None:
        face_count = _optional_int(faces.get("faceCount"), -1)
        corner_count = _optional_int(faces.get("cornerCount"), -1)
        sizes = ctx.package.read_stream(faces.get("sizes"), "Int32", 1, face_count, label + " face sizes")
        corners = ctx.package.read_stream(faces.get("corners"), "Int32", 1, corner_count,
                                          label + " face corners")
        if face_count and int(sizes.min()) < 3:
            raise PackageError("%s declares a face with fewer than three corners." % label)
        if int(sizes.sum(dtype=np.int64)) != corner_count:
            raise PackageError("%s face sizes sum to %d; %d corners are declared."
                               % (label, int(sizes.sum(dtype=np.int64)), corner_count))
    else:
        index_count = _optional_int(primitive.get("indexCount"), -1)
        corners = ctx.package.read_stream(primitive.get("indices"), "Int32", 1, index_count, label + " indices")
        if index_count % 3 != 0:
            raise PackageError("%s has %d triangle indices, not a multiple of three." % (label, index_count))
        sizes = np.full(index_count // 3, 3, dtype=np.int32)
    if len(corners) and (int(corners.min()) < 0 or int(corners.max()) >= vertex_count):
        raise PackageError("%s references a vertex outside its %d vertices." % (label, vertex_count))
    return sizes.astype(np.int32), corners.astype(np.int64), faces is not None


def _weld(ctx, primitive, positions, vertex_count, label):
    """(vertex_to_blender, representatives, point ids, welded) from the primitive's point indices."""
    points = primitive.get("points")
    if points is None:
        identity = np.arange(vertex_count, dtype=np.int64)
        return identity, identity, None, False
    point_count = _optional_int(points.get("pointCount"), -1)
    point_of_vertex = ctx.package.read_stream(points.get("indices"), "Int32", 1, vertex_count, label + " points")
    if vertex_count and (int(point_of_vertex.min()) < 0 or int(point_of_vertex.max()) >= point_count):
        raise PackageError("%s maps a vertex outside its %d source points." % (label, point_count))
    used, first, inverse = np.unique(point_of_vertex, return_index=True, return_inverse=True)
    geometry = _PrimitiveGeometry(None, label, vertex_count, inverse.astype(np.int64),
                                  first.astype(np.int64), True, positions)
    geometry.to_blender(positions, "positions")
    return inverse.astype(np.int64), first.astype(np.int64), used, True


def _faces_without_repeated_vertices(sizes, blender_corners):
    """Per-face mask of faces whose corners name distinct Blender vertices.

    Blender cannot store a face that repeats a vertex. For a triangle such a
    face covers no area (strip degenerates are the common case), but its
    topology and corner data are lost; admission explicitly reports Dropped.
    """
    face_count = len(sizes)
    if face_count == 0:
        return np.ones(0, dtype=bool)
    if int(sizes.min()) == 3 and int(sizes.max()) == 3:
        tri = blender_corners.reshape(-1, 3)
        return (tri[:, 0] != tri[:, 1]) & (tri[:, 1] != tri[:, 2]) & (tri[:, 0] != tri[:, 2])
    keep = np.ones(face_count, dtype=bool)
    start = 0
    for face, size in enumerate(sizes.tolist()):
        block = blender_corners[start:start + size].tolist()
        if len(set(block)) != size:
            keep[face] = False
        start += size
    return keep


def _set_face_sizes(mesh, sizes, label):
    """Write polygon starts (and sizes where this Blender stores them separately), then verify sizes."""
    mesh.polygons.foreach_set("loop_start", (np.cumsum(sizes) - sizes).astype(np.int32))
    totals = np.empty(len(sizes), dtype=np.int32)
    if len(sizes):
        mesh.polygons.foreach_get("loop_total", totals)
        if not np.array_equal(totals, sizes):
            mesh.polygons.foreach_set("loop_total", sizes)
            mesh.polygons.foreach_get("loop_total", totals)
    if not np.array_equal(totals, sizes):
        raise PackageError("%s: Blender did not accept the face sizes." % label)


def _write_uv_sets(ctx, mesh, primitive, corners, vertex_count, label):
    """UV maps uv{k} per corner with (u, 1 - v); sets past the layer limit become FLOAT2 corner attributes."""
    for set_index, stream in enumerate(primitive.get("uv") or []):
        values = ctx.package.read_stream(stream, "Float32", 2, vertex_count, "%s uv%d" % (label, set_index))
        corner = values[corners].astype(F32)
        corner[:, 1] = np.float32(1.0) - corner[:, 1]
        name = "uv%d" % set_index
        if set_index < UV_LAYER_LIMIT:
            layer = mesh.uv_layers.new(name=name, do_init=False)
            if layer is None or layer.name != name:
                raise PackageError("%s: Blender refused UV map %s." % (label, name))
            layer.uv.foreach_set("vector", corner.ravel())
        else:
            attribute = mesh.attributes.new(name, "FLOAT2", "CORNER")
            attribute.data.foreach_set("vector", corner.ravel())


def _write_colors(ctx, mesh, primitive, corners, vertex_count, welded, label):
    """The primary Color attribute: BYTE_COLOR raw bytes or FLOAT_COLOR raw floats, POINT or CORNER."""
    colors = ctx.package.read_stream(primitive.get("color"), "Float32", 4, vertex_count, label + " colors")
    encoding = _enum(primitive.get("colorEncoding"), COLOR_ENCODINGS, what="color encoding")
    byte = encoding == "UnsignedByteNormalized"
    values = colors[corners] if welded else colors
    attribute = mesh.color_attributes.new(VERTEX_COLOR_LAYER, "BYTE_COLOR" if byte else "FLOAT_COLOR",
                                          "CORNER" if welded else "POINT")
    # BYTE_COLOR stores sRGB-encoded bytes: color_srgb writes the stored byte
    # values exactly, where .color would re-encode them from linear. The bulk
    # float path keeps FLOAT_COLOR's signed and HDR values (moved from NMT).
    attribute.data.foreach_set("color_srgb" if byte else "color", np.ascontiguousarray(values, dtype=F32).ravel())
    return encoding


def _write_normals(ctx, mesh, primitive, corners, vertex_count, face_count, label):
    """Exact corner attribute mt_source_normal, smooth flags, and custom normals for Vertex mode.

    The custom normals are written as a CORNER FLOAT_VECTOR attribute named custom_normal, which Blender's
    corner_normals returns verbatim (measured on 5.1.1: 0.0000 degrees, largest component difference 1e-8), rather
    than through normals_split_custom_set, whose INT16_2D encoding snaps a normal within 0.81 degrees of its fan's
    reference edge onto that edge (measured 0.171 degrees off for a 0.5-degree tilt; up to 0.635 degrees on the
    gate-1a corpus) and cannot encode a corner at all on a zero-length edge or in a fan of back-to-back faces
    (it stores a short stub there). The stored direction is the source normal's, normalized in float32 so console
    half-precision normals (lengths 0.99965..1.00034) do not reach the renderer non-unit; a zero or nonfinite source
    normal keeps its stored value, exactly as the source has it.
    """
    normals = ctx.package.read_stream(primitive.get("normal"), "Float32", 3, vertex_count, label + " normals")
    corner = np.ascontiguousarray(normals[corners], dtype=F32)
    attribute = mesh.attributes.new(SOURCE_NORMAL_ATTRIBUTE, "FLOAT_VECTOR", "CORNER")
    attribute.data.foreach_set("vector", corner.ravel())
    mode = _enum(primitive.get("normalMode"), NORMAL_MODES, "Vertex", "normal mode")
    smooth = mode == "Vertex"
    if face_count:
        mesh.polygons.foreach_set("use_smooth", np.full(face_count, smooth, dtype=bool))
    if smooth and len(corner):
        lengths = np.sqrt(np.sum(corner.astype(F32) * corner.astype(F32), axis=1, dtype=F32), dtype=F32)
        unit = np.array(corner, dtype=F32, copy=True)
        positive = np.isfinite(lengths) & (lengths > 0)
        unit[positive] = (corner[positive] / lengths[positive, None]).astype(F32)
        existing = mesh.attributes.get(CUSTOM_NORMAL_ATTRIBUTE)
        if existing is not None:
            mesh.attributes.remove(existing)
        custom = mesh.attributes.new(CUSTOM_NORMAL_ATTRIBUTE, "FLOAT_VECTOR", "CORNER")
        custom.data.foreach_set("vector", np.ascontiguousarray(unit, dtype=F32).ravel())
    return mode


def _write_tangents(ctx, mesh, primitive, corners, vertex_count, welded, label):
    """Authored tangents (xyz plus handedness) as the FLOAT_COLOR attribute mt_source_tangent (Metadata)."""
    stream = primitive.get("tangent")
    if stream is None:
        return
    tangents = ctx.package.read_stream(stream, "Float32", 4, vertex_count, label + " tangents")
    values = tangents[corners] if welded else tangents
    attribute = mesh.attributes.new(SOURCE_TANGENT_ATTRIBUTE, "FLOAT_COLOR", "CORNER" if welded else "POINT")
    attribute.data.foreach_set("color", np.ascontiguousarray(values, dtype=F32).ravel())


def _attribute_elements(domain, values, context):
    """(Blender domain, per-element values) of one attribute stream, or raise on a count mismatch."""
    count = len(values)
    if domain == "Vertex":
        expected = context["vertex_count"]
        result = ("CORNER", values[context["corners"]]) if context["welded"] else ("POINT", values)
    elif domain == "Point":
        if context["points"] is None:
            raise PackageError("%s declares a Point attribute without point indices." % context["label"])
        expected = context["point_count"]
        result = ("POINT", values[context["points"]])
    elif domain == "Face":
        expected = context["source_face_count"]
        kept = context["kept_faces"]
        result = ("FACE", values if kept is None else values[kept])
    else:
        expected = context["source_corner_count"]
        result = ("CORNER", values[context["corner_order"]])
    if count != expected:
        raise PackageError("%s: a %s attribute has %d tuples; %d are required."
                           % (context["label"], domain, count, expected))
    return result


def _write_attributes(ctx, mesh, primitive, context):
    """Every typed attribute stream as a named attribute mt_attr_<name>; returns the mt_attributes rows."""
    rows = []
    for index, declared in enumerate(primitive.get("attributes") or []):
        component_type = _enum(declared.get("componentType"), ATTRIBUTE_COMPONENT_TYPES, what="component type")
        components = _optional_int(declared.get("components"), 0)
        normalized = bool(declared.get("normalized", False))
        domain = _enum(declared.get("domain"), ATTRIBUTE_DOMAINS, what="attribute domain")
        row = {"index": index, "name": declared.get("name"), "semantic": declared.get("semantic"),
               "domain": domain, "componentType": component_type, "components": components,
               "normalized": normalized, "count": declared.get("count"),
               "colorSpace": declared.get("colorSpace"), "colorSpaceProvenance": declared.get("colorSpaceProvenance")}
        layout = _attribute_layout(component_type, components, normalized)
        if layout is None:
            row["blenderName"] = None
            rows.append(row)
            continue
        values = ctx.package.read_tuples(declared.get("stream"), "%s attribute %d" % (context["label"], index))
        blender_domain, elements = _attribute_elements(domain, values, context)
        data_type, rna_property = layout
        if data_type in ("FLOAT", "FLOAT2", "FLOAT_VECTOR", "FLOAT_COLOR"):
            flat = np.ascontiguousarray(elements, dtype=F32).ravel()
        elif data_type == "BYTE_COLOR":
            flat = (np.ascontiguousarray(elements, dtype=F32) / np.float32(255.0)).ravel()
        else:
            flat = np.ascontiguousarray(elements, dtype=I32).ravel()
        requested = "mt_attr_%s" % declared.get("name")
        attribute = mesh.attributes.new(requested, data_type, blender_domain)
        if attribute.name != requested:
            mesh.attributes.remove(attribute)
            attribute = mesh.attributes.new("mt_attr_%04d" % index, data_type, blender_domain)
        attribute.data.foreach_set(rna_property, flat)
        row["blenderName"] = attribute.name
        row["blenderType"] = data_type
        row["blenderDomain"] = blender_domain
        rows.append(row)
    return rows


def _activate_primary_color(mesh):
    """Make the Color attribute the active and render color (FLOAT_COLOR metadata attributes also count)."""
    colors = mesh.color_attributes
    for index, attribute in enumerate(colors):
        if attribute.name == VERTEX_COLOR_LAYER:
            _set_if_exposed(colors, "active_color_index", index)
            _set_if_exposed(colors, "render_color_index", index)
            return


def _build_primitive_mesh(ctx, mesh_index, primitive_index):
    """Create one primitive's mesh datablock from faces (or triangles) and every per-element stream."""
    mesh_entry = ctx.manifest["meshes"][mesh_index]
    primitive = mesh_entry["primitives"][primitive_index]
    label = "mesh %d primitive %d" % (mesh_index, primitive_index)
    vertex_count = _optional_int(primitive.get("vertexCount"), -1)
    if vertex_count < 1:
        raise PackageError("%s declares no vertices." % label)
    positions = ctx.package.read_stream(primitive.get("position"), "Float32", 3, vertex_count, label + " positions")
    sizes, source_corners, from_faces = _read_topology(ctx, primitive, vertex_count, label)
    material_index = primitive.get("material")
    reverse = material_index is not None and ctx.reverse_winding[int(material_index)]
    corner_order = (_reversed_corner_order(sizes) if reverse
                    else np.arange(len(source_corners), dtype=np.int64))
    corners = source_corners[corner_order]
    vertex_to_blender, representatives, points, welded = _weld(ctx, primitive, positions, vertex_count, label)
    source_face_count = len(sizes)
    source_corner_count = len(corners)
    keep = _faces_without_repeated_vertices(sizes, vertex_to_blender[corners])
    degenerate = int(len(keep) - int(keep.sum()))
    kept_faces = None
    if degenerate:
        corner_keep = np.repeat(keep, sizes)
        sizes = sizes[keep]
        corners = corners[corner_keep]
        corner_order = corner_order[corner_keep]
        kept_faces = np.nonzero(keep)[0]
        _progress("%s: %d face(s) repeat a vertex and are omitted (Blender cannot store them)." % (label, degenerate))

    name = str(mesh_entry.get("name") or ("mesh_%04d" % mesh_index))
    if len(mesh_entry.get("primitives") or []) > 1:
        name = "%s.%03d" % (name, primitive_index)
    mesh = bpy.data.meshes.new(name)
    mesh.vertices.add(len(representatives))
    mesh.vertices.foreach_set("co", np.ascontiguousarray(positions[representatives], dtype=F32).ravel())
    mesh.loops.add(len(corners))
    mesh.loops.foreach_set("vertex_index", vertex_to_blender[corners].astype(np.int32))
    mesh.polygons.add(len(sizes))
    _set_face_sizes(mesh, sizes, label)
    mesh.update(calc_edges=True)

    _write_uv_sets(ctx, mesh, primitive, corners, vertex_count, label)
    encoding = _write_colors(ctx, mesh, primitive, corners, vertex_count, welded, label)
    normal_mode = _write_normals(ctx, mesh, primitive, corners, vertex_count, len(sizes), label)
    if "normalInfluences" in primitive:
        _animation_normal_write(ctx, mesh, primitive, corners, vertex_count, label)
    _write_tangents(ctx, mesh, primitive, corners, vertex_count, welded, label)
    context = {"label": label, "vertex_count": vertex_count, "corners": corners, "welded": welded,
               "points": points, "point_count": _optional_int((primitive.get("points") or {}).get("pointCount")),
               "face_count": len(sizes), "corner_count": len(corners), "corner_order": corner_order,
               "source_face_count": source_face_count, "kept_faces": kept_faces,
               "source_corner_count": source_corner_count}
    attributes = _write_attributes(ctx, mesh, primitive, context)
    if welded:
        identity = mesh.attributes.new("mt_point_index", "INT", "POINT")
        identity.data.foreach_set("value", points.astype(np.int32))
    _activate_primary_color(mesh)
    if material_index is not None:
        mesh.materials.append(ctx.materials[(int(material_index), _vertex_color_key(primitive))])
    mesh.update()

    _set_prop(mesh, "mt_name", str(mesh_entry.get("name") or ""))
    _set_prop(mesh, "mt_primitive_name", str(primitive.get("name") or ""))
    _set_prop(mesh, "mt_mesh_index", mesh_index)
    _set_prop(mesh, "mt_primitive_index", primitive_index)
    _set_prop(mesh, "mt_purpose", _enum(primitive.get("purpose"), PRIMITIVE_PURPOSES, "Render", "purpose"))
    _set_prop(mesh, "mt_normal_mode", normal_mode)
    _set_prop(mesh, "mt_normal_provenance", primitive.get("normalProvenance"))
    _set_prop(mesh, "mt_color_encoding", encoding)
    _set_prop(mesh, "mt_color_space", {"colorSpace": primitive.get("colorSpace"),
                                       "provenance": primitive.get("colorSpaceProvenance"),
                                       "attribute": primitive.get("primaryColorAttribute")})
    _set_prop(mesh, "mt_topology", "faces" if from_faces else "triangles")
    if degenerate:
        _set_prop(mesh, "mt_degenerate_faces_omitted", degenerate)
    _set_prop(mesh, "mt_winding_reversed", bool(reverse))
    if welded:
        _set_prop(mesh, "mt_point_count", context["point_count"])
    if attributes:
        _set_prop(mesh, "mt_attributes", attributes)
    _set_prop(mesh, "mt_mesh_extras", mesh_entry.get("extras"))
    _set_prop(mesh, "mt_extras", primitive.get("extras"))
    return _PrimitiveGeometry(mesh, label, vertex_count, vertex_to_blender, representatives, welded, positions)


def _make_meshes(ctx):
    """Build every primitive's mesh datablock in document order (shared by every instancing node)."""
    for mesh_index, mesh_entry in enumerate(ctx.manifest.get("meshes") or []):
        for primitive_index in range(len(mesh_entry.get("primitives") or [])):
            ctx.geometry[(mesh_index, primitive_index)] = _build_primitive_mesh(ctx, mesh_index, primitive_index)
    _progress("import_model: %d primitive meshes" % len(ctx.geometry))


# ---------------------------------------------------------------------------
# Skins: armatures, helper empties, vertex groups
# ---------------------------------------------------------------------------


SKIN_BIND_MODES = ("InverseBind", "JointLocalIdentity")


def _clip_name(text, limit=63):
    """Truncate a datablock or bone name to Blender's byte limit without splitting a character."""
    encoded = text.encode("utf-8")
    if len(encoded) <= limit:
        return text
    return encoded[:limit].decode("utf-8", errors="ignore")


def _row_major_array(values, what):
    """16 row-major manifest values as a float64 numpy 4x4 in column-vector convention."""
    values = [float(component) for component in (values or [])]
    if len(values) != 16:
        raise PackageError("%s needs 16 matrix components; found %d." % (what, len(values)))
    return np.array(values, dtype=np.float64).reshape((4, 4)).T


def _to_matrix(array):
    """A float64 numpy 4x4 as a mathutils Matrix."""
    return Matrix([[float(array[row, column]) for column in range(4)] for row in range(4)])


def _from_matrix(matrix):
    """A mathutils Matrix as a float64 numpy 4x4."""
    return np.array([[matrix[row][column] for column in range(4)] for row in range(4)], dtype=np.float64)


def _is_rigid(array):
    """Mirror of BlendBindAnalysis.IsRigid: an orthonormal linear part (Gram within tolerance), det > 0."""
    linear = array[:3, :3]
    gram = linear.T @ linear
    if np.max(np.abs(gram - np.eye(3))) > RIGID_BIND_TOLERANCE:
        return False
    return float(np.linalg.det(linear)) > 0.0


def _rigid_part(array):
    """The rotation-plus-translation part of an affine matrix by Gram-Schmidt on its axes.

    Follows BlendBindAnalysis.DecompositionDifference (first axis kept,
    second orthogonalized, third their cross product) but always returns a
    proper rotation: a reflection stays in the helper's remainder, because a
    bone rest cannot hold one.
    """
    x = array[:3, 0]
    y = array[:3, 1]
    x_length = float(np.linalg.norm(x))
    if x_length == 0.0:
        return np.eye(4)
    u1 = x / x_length
    y = y - float(u1 @ y) * u1
    y_length = float(np.linalg.norm(y))
    if y_length == 0.0:
        return np.eye(4)
    u2 = y / y_length
    result = np.eye(4)
    result[:3, 0] = u1
    result[:3, 1] = u2
    result[:3, 2] = np.cross(u1, u2)
    result[:3, 3] = array[:3, 3]
    return result


def _projection_number(value, what):
    """Require a finite nonnegative numeric recipe value, excluding JSON booleans and numeric strings."""
    if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value) or value < 0:
        raise PackageError("%s must be a finite nonnegative number." % what)
    return float(value)


def _projection_matrix(values, what, single=False):
    """Decode a finite affine recipe/source matrix, rounding declared Float32 fields before double arithmetic."""
    if (not isinstance(values, list) or len(values) != 16
            or any(isinstance(value, bool) or not isinstance(value, (int, float))
                   or not math.isfinite(value) for value in values)):
        raise PackageError("%s must contain sixteen finite numeric matrix values." % what)
    matrix = np.asarray(values, dtype=np.float64).reshape(4, 4).T
    if single:
        if np.max(np.abs(matrix)) > np.finfo(np.float32).max:
            raise PackageError("%s exceeds its Float32 matrix domain." % what)
        matrix = matrix.astype(F32).astype(np.float64)
    if not np.array_equal(matrix[3], np.array([0.0, 0.0, 0.0, 1.0])):
        raise PackageError("%s is not affine." % what)
    return matrix


def _projection_source_worlds(manifest):
    """Compose original packed Float32 local matrices in double, independently of Blender object decomposition."""
    nodes = manifest.get("nodes") or []
    worlds = [None] * len(nodes)
    for start in range(len(nodes)):
        chain, seen = [], set()
        index = start
        while index is not None and worlds[index] is None:
            if index in seen:
                raise PackageError("A bind projection source hierarchy contains a cycle.")
            seen.add(index)
            chain.append(index)
            parent = nodes[index].get("parent")
            if parent is not None and (isinstance(parent, bool) or not isinstance(parent, int)
                                       or not 0 <= parent < len(nodes)):
                raise PackageError("A bind projection source hierarchy has an invalid parent.")
            index = parent
        for index in reversed(chain):
            local = _projection_matrix(nodes[index].get("localMatrix"), "projection node %d" % index, single=True)
            parent = nodes[index].get("parent")
            worlds[index] = local if parent is None else worlds[parent] @ local
            if not np.all(np.isfinite(worlds[index])):
                raise PackageError("A bind projection source world matrix is nonfinite.")
    return worlds


def _projection_fidelity_row(ctx, skin_index, allowed, analytic_error):
    """Require the single planned approximation row matching this recipe and its accepted output-space bound."""
    rows = [row for row in ctx.manifest.get("fidelity") or []
            if (row.get("target") or {}).get("kind") == "Skin"
            and (row.get("target") or {}).get("index") == skin_index and row.get("featureId") == "bind"]
    if (len(rows) != 1 or rows[0].get("pending") or rows[0].get("outcome") != "Approximated"
            or rows[0].get("reasonCode") != "bind-rigid-projected"
            or rows[0].get("boundsDomain") != "position" or rows[0].get("boundsUnit") != "m"
            or _projection_number(rows[0].get("maximumError"), "bind fidelity maximumError") != allowed
            or _projection_number(rows[0].get("observedError"), "bind fidelity observedError") != analytic_error):
        raise PackageError("Skin %d has no matching bounded bind-projection fidelity row." % skin_index)
    return rows[0]


def _read_bind_projection(ctx, skin_index, skin, joints, binds):
    """Validate an explicit C# rest recipe and source worlds without deriving another rest projection in Python."""
    projection = skin.get("bindProjection")
    if projection is None:
        return None
    if not isinstance(projection, dict) or not 1 <= len(joints) <= BIND_PROJECTION_MAXIMUM_JOINTS:
        raise PackageError("Skin %d has an invalid bind projection." % skin_index)
    rest_values = projection.get("restMatrices")
    world_values = projection.get("jointWorldMatrices")
    if (not isinstance(rest_values, list) or not isinstance(world_values, list)
            or len(rest_values) != len(joints) or len(world_values) != len(joints) or len(binds) != len(joints)):
        raise PackageError("Skin %d bind-projection matrix counts do not match its palette." % skin_index)
    error = _projection_number(projection.get("maximumErrorMeters"), "bind projection maximumErrorMeters")
    allowed = _projection_number(projection.get("maximumAllowedErrorMeters"), "bind projection maximumAllowedErrorMeters")
    option_scale = _projection_number((ctx.manifest.get("root") or {}).get("optionScale"), "root optionScale")
    if option_scale <= 0 or allowed <= 0 or allowed > 0.0005 * option_scale or error > allowed:
        raise PackageError("Skin %d bind projection exceeds its accepted position budget." % skin_index)
    row = _projection_fidelity_row(ctx, skin_index, allowed, error)
    for node in ctx.manifest.get("nodes") or []:
        if node.get("billboard") is not None or node.get("presentation") is not None:
            raise PackageError("Bind projection does not admit camera-dependent node presentation.")
    if ctx.bind_projection_worlds is None:
        ctx.bind_projection_worlds = _projection_source_worlds(ctx.manifest)
    source_worlds = ctx.bind_projection_worlds
    rests, worlds, inverse_binds = [], [], []
    for ordinal, joint in enumerate(joints):
        if not 0 <= joint < len(source_worlds):
            raise PackageError("Skin %d bind projection references an absent joint." % skin_index)
        rest = _projection_matrix(rest_values[ordinal], "projected rest %d" % ordinal, single=True)
        world = _projection_matrix(world_values[ordinal], "projected joint world %d" % ordinal)
        inverse_bind = _projection_matrix(binds[ordinal], "original inverse bind %d" % ordinal, single=True)
        for matrix, label in ((rest, "rest"), (inverse_bind, "inverse bind")):
            linear = matrix[:3, :3]
            if (np.max(np.abs(linear.T @ linear - np.eye(3))) > BIND_PROJECTION_TOLERANCE
                    or float(np.linalg.det(linear)) <= 0):
                raise PackageError("Skin %d projected %s is not a proper near-rigid matrix." % (skin_index, label))
        bind = np.linalg.inv(inverse_bind)
        if (np.max(np.abs(rest[:3, :3] - bind[:3, :3])) > 4 * BIND_PROJECTION_TOLERANCE
                or not np.allclose(rest[:3, 3], bind[:3, 3], rtol=4 * np.finfo(np.float32).eps,
                                   atol=4 * np.finfo(np.float32).eps)):
            raise PackageError("Skin %d projected rest does not match its original inverse bind." % skin_index)
        if not np.allclose(world, source_worlds[joint], rtol=1e-10, atol=1e-12):
            raise PackageError("Skin %d bind projection has a stale or mismatched joint world." % skin_index)
        rests.append(rest)
        worlds.append(world)
        inverse_binds.append(inverse_bind)
    result = {"rests": rests, "worlds": worlds, "inverseBinds": inverse_binds,
              "maximumErrorMeters": error, "allowed": allowed, "row": row}
    ctx.bind_projections[skin_index] = result
    return result


def _skin_joint_plan(ctx, skin_index, skin):
    """Per joint: (rest matrix, helper local matrix or None, method), with the exact deformation math.

    The deformation is P_j * R_j^-1 with P_j the pose bone's armature-space
    matrix and R_j its rest. Pose bones copy a world transform, so P_j is
    the joint node's document-world matrix J_j, or J_j * H_j through a helper
    empty. Choosing H_j = IB_j * R_j makes P_j * R_j^-1 = J_j * IB_j exactly
    for any rest R_j; the rest is the rigid part of the bind pose, and a
    helper is needed only when that part differs from the bind pose.
    """
    mode = _enum(skin.get("bindMode"), SKIN_BIND_MODES, "InverseBind", "skin bind mode")
    joints = [int(joint) for joint in (skin.get("joints") or [])]
    binds = skin.get("inverseBinds") or []
    if not joints:
        raise PackageError("Skin %d has no joints." % skin_index)
    if binds and len(binds) != len(joints):
        raise PackageError("Skin %d has %d joints and %d inverse binds." % (skin_index, len(joints), len(binds)))
    if not binds and mode != "JointLocalIdentity":
        raise PackageError("Skin %d has no inverse binds but is not a joint-local identity skin." % skin_index)
    projection = _read_bind_projection(ctx, skin_index, skin, joints, binds)
    if projection is not None and mode != "InverseBind":
        raise PackageError("Only inverse-bind skins support a bind projection.")
    plan = []
    for joint_index, node_index in enumerate(joints):
        if not 0 <= node_index < len(ctx.nodes):
            raise PackageError("Skin %d names the absent joint node %d." % (skin_index, node_index))
        record = ctx.nodes[node_index]
        if _evaluation_version(ctx.manifest) == 4:
            inverse_bind = (np.eye(4) if mode == "JointLocalIdentity" else
                            _animation_matrix(binds[joint_index], "animated inverse bind"))
            rest = _animation_skin_rest(inverse_bind)
            # The helper is finalized after edit mode from the actual native bone rest, not this request.
            method = "jointLocalIdentityAffineHelper" if mode == "JointLocalIdentity" else "animatedAffineHelper"
            plan.append((rest, None, method))
            continue
        if projection is not None:
            rest = projection["rests"][joint_index]
            helper = None if _is_identity(record.child_inverse) else np.eye(4)
            plan.append((rest, helper, "approximatedRigid"))
            continue
        inverse_bind = (_row_major_array(binds[joint_index], "skin %d inverse bind %d" % (skin_index, joint_index))
                        if binds else np.eye(4))
        if mode == "JointLocalIdentity":
            rest = _rigid_part(_from_matrix(record.world))
            method = "jointLocalIdentity"
        else:
            determinant = float(np.linalg.det(inverse_bind[:3, :3]))
            if determinant == 0.0 or not math.isfinite(determinant):
                plan.append((np.eye(4), None, "singular"))
                continue
            rest = _rigid_part(np.linalg.inv(inverse_bind))
            method = "rigid" if _is_rigid(inverse_bind) else "helper"
        helper = inverse_bind @ rest
        if method == "rigid" and np.array_equal(helper, np.eye(4)) and _is_identity(record.child_inverse):
            helper = None
        elif method == "rigid":
            method = "rigidHelper"
        plan.append((rest, helper, method))
    return mode, joints, binds, plan


def _bone_names(ctx, joints):
    """Unique bone names from the joint nodes' names, each within Blender's name limit."""
    names = []
    used = set()
    for joint_index, node_index in enumerate(joints):
        base = str(ctx.manifest["nodes"][node_index].get("name") or "")
        candidate = _clip_name(base) if base else "joint_%04d" % joint_index
        if candidate in used:
            suffix = ".j%04d" % joint_index
            candidate = _clip_name(base, 63 - len(suffix)) + suffix
        used.add(candidate)
        names.append(candidate)
    return names


def _joint_parent(ctx, joints, joint_index):
    """The joint index of the nearest ancestor node that is also a joint of this skin, or None."""
    positions = {node_index: index for index, node_index in enumerate(joints)}
    parent = ctx.manifest["nodes"][joints[joint_index]].get("parent")
    seen = set()
    while parent is not None and parent not in seen:
        seen.add(parent)
        if parent in positions:
            return positions[parent]
        parent = ctx.manifest["nodes"][int(parent)].get("parent")
    return None


def _create_armature_rest(name, names, parents, rests, length, root, numeric):
    """Use the same native edit-bone construction for preparation and final import, including parent finalization."""
    data = bpy.data.armatures.new(name)
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    obj.parent = root
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    try:
        created = []
        for index, bone_name in enumerate(names):
            bone = data.edit_bones.new(bone_name)
            bone.head = (0.0, 0.0, 0.0)
            bone.tail = (0.0, length, 0.0)
            bone.matrix = _to_matrix(rests[index])
            created.append(bone)
        for index, bone in enumerate(created):
            if parents[index] is not None:
                bone.parent = created[parents[index]]
            if numeric:
                bone.use_connect = False
                bone.inherit_scale = "NONE"
        names = [bone.name for bone in created]
    finally:
        bpy.ops.object.mode_set(mode="OBJECT")
    return obj, names


def _create_armature_helper(bone_name, parent, child_inverse, helper_matrix, length):
    """Store the actual helper parent inverse through native RNA in both preparation and final import."""
    target = bpy.data.objects.new(_clip_name("%s mt_bind" % bone_name), None)
    target.empty_display_type = "PLAIN_AXES"
    target.empty_display_size = length
    bpy.context.scene.collection.objects.link(target)
    target.parent = parent
    target.matrix_parent_inverse = child_inverse @ _to_matrix(helper_matrix)
    return target


def _make_armature(ctx, skin_index, skin):
    """One armature per skin under mt_root; bones rest at the rigid bind pose and copy their joints."""
    static_bounds = _armature_static_bounds(ctx.manifest, skin_index, skin) if skin.get("staticBounds") is not None else None
    mode, joints, binds, plan = _skin_joint_plan(ctx, skin_index, skin)
    name = str(skin.get("name") or ("skin_%04d" % skin_index))
    names = _bone_names(ctx, joints)
    length = BONE_DISPLAY_METERS / max(_root_scale(ctx.manifest), 1e-30)
    parents = [_joint_parent(ctx, joints, index) for index in range(len(joints))]
    obj, names = _create_armature_rest(name, names, parents, [row[0] for row in plan], length, ctx.root,
                                     _evaluation_version(ctx.manifest) == 4)
    data = obj.data

    joint_rows = []
    for joint_index, bone_name in enumerate(names):
        node_index = joints[joint_index]
        record = ctx.nodes[node_index]
        _rest, helper_matrix, method = plan[joint_index]
        if _evaluation_version(ctx.manifest) == 4:
            inverse_bind = (np.eye(4) if mode == "JointLocalIdentity" else
                            _animation_matrix(binds[joint_index], "animated inverse bind"))
            if static_bounds is not None:
                _verify_armature_static_matrix(static_bounds, joint_index, data.bones[bone_name].matrix_local, False)
            helper_matrix = _animation_skin_helper(inverse_bind, _from_matrix(data.bones[bone_name].matrix_local))
        # A joint follows the node's attach object: the controller of an ordinary node; for a camera-facing node the
        # presentation child (which carried the node's constraint before the controller split), or the pivot empty
        # under it, whose world already composes the residual that record.child_inverse (now identity) used to add.
        target = record.attach
        if helper_matrix is not None:
            target = _create_armature_helper(bone_name, record.attach, record.child_inverse, helper_matrix, length)
            if static_bounds is not None:
                _verify_armature_static_matrix(static_bounds, joint_index, target.matrix_parent_inverse, True)
            _set_prop(target, "mt_name", bone_name)
            _set_prop(target, "mt_bind", "helper")
            _set_prop(target, "mt_skin_index", skin_index)
            _set_prop(target, "mt_joint_index", joint_index)
            record.owned.append(target)
        pose_bone = obj.pose.bones[bone_name]
        pose_bone.rotation_mode = "QUATERNION"
        if method != "singular":
            constraint = pose_bone.constraints.new("COPY_TRANSFORMS")
            constraint.name = "mt_joint"
            constraint.target = target
            constraint.target_space = "WORLD"
            constraint.owner_space = "WORLD"
            constraint.mix_mode = "REPLACE"
            if _evaluation_version(ctx.manifest) == 4:
                constraint.influence = 1.0
                constraint.remove_target_shear = False
        _set_prop(pose_bone, "mt_joint_index", joint_index)
        bone = data.bones[bone_name]
        _set_prop(bone, "mt_name", str(ctx.manifest["nodes"][node_index].get("name") or ""))
        _set_prop(bone, "mt_joint_index", joint_index)
        _set_prop(bone, "mt_node_index", node_index)
        joint_rows.append({"joint": joint_index, "node": node_index, "bone": bone_name, "method": method})

    _set_prop(obj, "mt_name", name)
    _set_prop(obj, "mt_skin_index", skin_index)
    _set_prop(obj, "mt_bind", "jointLocalIdentity" if mode == "JointLocalIdentity" else "inverseBind")
    _set_prop(obj, "mt_bind_matrices", binds)
    _set_prop(obj, "mt_bind_projection", skin.get("bindProjection"))
    _set_prop(obj, "mt_bind_joints", joint_rows)
    _set_prop(obj, "mt_skeleton_root", skin.get("skeletonRoot"))
    _set_prop(obj, "mt_extras", skin.get("extras"))
    _set_prop(data, "mt_name", name)
    _set_prop(data, "mt_skin_index", skin_index)
    owner = skin.get("skeletonRoot")
    ctx.nodes[int(owner if owner is not None else joints[0])].owned.append(obj)
    ctx.armatures[skin_index] = (obj, names)


def _make_armatures(ctx):
    """Build every skin's armature in index order."""
    for skin_index, skin in enumerate(ctx.manifest.get("skins") or []):
        _make_armature(ctx, skin_index, skin)


def _write_weights(ctx, obj, geometry, influences, joint_count):
    """N influence lanes per vertex as vertex-group weights; duplicate joints in one vertex are summed.

    Zero sums add no membership. Blender stores weights in [0, 1]; the count
    of sums it had to clamp is returned so the object can record it. The writer
    lowers an admitted signed lane (BlendSkinLaneLowering: a negative weight on a
    joint none of the vertex's positive lanes uses, whose lanes sum to one within
    the unchanged tolerance, is written as 0 and the vertex's positive lanes are
    rescaled, reported with a measured row), so this clamp never meets such a
    lane. It still meets the negative lanes the writer does not admit: a negative
    weight on a joint that also carries a positive lane, or a signed vertex whose
    lanes miss one. An animated package refuses those primitives, but a static
    package writes their lanes as stored, and the clamp records them here.
    """
    lanes = _optional_int(influences.get("influencesPerVertex"), 0)
    if lanes < 1:
        raise PackageError("%s declares %d influences per vertex." % (geometry.label, lanes))
    count = geometry.vertex_count
    joints = ctx.package.read_stream(influences.get("joints"), "Int32", lanes, count, geometry.label + " skin joints")
    weights = ctx.package.read_stream(influences.get("weights"), "Float32", lanes, count,
                                      geometry.label + " skin weights")
    joints = joints.reshape((count, lanes))
    weights = weights.reshape((count, lanes))
    if count and (int(joints.min()) < 0 or int(joints.max()) >= joint_count):
        raise PackageError("%s references a joint outside its skin's %d joints." % (geometry.label, joint_count))
    joints = geometry.to_blender(joints, "skin joints")
    weights = geometry.to_blender(weights, "skin weights")
    vertices = np.repeat(np.arange(len(joints), dtype=np.int64), lanes)
    keys = vertices * joint_count + joints.ravel().astype(np.int64)
    unique, inverse = np.unique(keys, return_inverse=True)
    sums = np.zeros(len(unique), dtype=np.float64)
    np.add.at(sums, inverse, weights.ravel().astype(np.float64))
    keep = sums != 0.0
    unique = unique[keep]
    sums = sums[keep]
    clamped = int(np.count_nonzero((sums < 0.0) | (sums > 1.0)))
    groups = obj.vertex_groups
    member_vertices = unique // joint_count
    member_joints = unique % joint_count
    for joint in np.unique(member_joints):
        mask = member_joints == joint
        joint_vertices = member_vertices[mask]
        joint_weights = sums[mask].astype(np.float32)
        for weight in np.unique(joint_weights):
            groups[int(joint)].add(joint_vertices[joint_weights == weight].tolist(), float(weight), "REPLACE")
    return clamped


def _bind_skin(ctx, obj, geometry, primitive, skin_index):
    """Vertex groups named after the bones (group index = joint index) and an Armature modifier."""
    if skin_index not in ctx.armatures:
        raise PackageError("A node names the absent skin %d." % skin_index)
    armature, names = ctx.armatures[skin_index]
    influences = primitive.get("influences")
    _set_prop(obj, "mt_skin_index", skin_index)
    if influences is None:
        _set_prop(obj, "mt_bind", "noInfluences")
        return
    if _evaluation_version(ctx.manifest) == 4:
        write_weights = _animation_skin_groups(obj, names)
    else:
        for bone_name in names:
            obj.vertex_groups.new(name=bone_name)
        write_weights = geometry.label not in ctx.weighted_meshes
    if write_weights:
        clamped = _write_weights(ctx, obj, geometry, influences, len(names))
        ctx.weighted_meshes.add(geometry.label)
        if clamped:
            _set_prop(obj.data if _evaluation_version(ctx.manifest) == 4 else geometry.mesh, "mt_skin_weights_clamped", clamped)
    modifier = obj.modifiers.new(name="Armature", type="ARMATURE")
    modifier.object = armature
    modifier.use_vertex_groups = True
    modifier.use_bone_envelopes = False
    if _evaluation_version(ctx.manifest) == 4:
        modifier.use_deform_preserve_volume = False
    if "normalInfluences" in primitive:
        _animation_normal_install(obj, armature, names, primitive)


def _projection_read_batch(stream, dtype, count, components, what):
    """Read exactly one bounded source batch, retaining its original scalar bits until explicit promotion."""
    length = count * components * dtype.itemsize
    data = stream.read(length)
    if len(data) != length:
        raise PackageError("%s ended before its declared source vertex domain." % what)
    return np.frombuffer(data, dtype=dtype).reshape(count, components)


def _projection_vertex_batches(ctx, primitive, geometry):
    """Stream original skin lanes once in bounded vertex batches; the initial recipe excludes morphs and point welding."""
    influences = primitive.get("influences")
    if primitive.get("points") is not None or primitive.get("morphs"):
        raise PackageError("%s bind projection does not support point welding or morph deformation." % geometry.label)
    if not isinstance(influences, dict):
        raise PackageError("%s bind projection has no original influences." % geometry.label)
    lanes = _optional_int(influences.get("influencesPerVertex"), 0)
    if not 1 <= lanes <= BIND_PROJECTION_MAXIMUM_JOINTS:
        raise PackageError("%s bind projection exceeds its bounded influence domain." % geometry.label)
    count = geometry.vertex_count
    size = min(BIND_PROJECTION_BATCH_VERTICES, max(1, BIND_PROJECTION_BATCH_BYTES // (4 * lanes)))
    with ctx.package.open_stream(influences.get("joints"), "Int32", lanes, count,
                                 geometry.label + " projection joints") as joints_stream:
        with ctx.package.open_stream(influences.get("weights"), "Float32", lanes, count,
                                     geometry.label + " projection weights") as weights_stream:
            for start in range(0, count, size):
                length = min(size, count - start)
                joints = _projection_read_batch(joints_stream, I32, length, lanes, geometry.label + " joints")
                weights = _projection_read_batch(weights_stream, F32, length, lanes, geometry.label + " weights")
                yield start, joints, weights
            if joints_stream.read(1) or weights_stream.read(1):
                raise PackageError("%s has trailing skin samples outside its declared domain." % geometry.label)


def _projection_expected_positions(positions, joints, weights, transforms, root):
    """Evaluate the original complete weighted skin in double; no group merging, clamping or renormalization changes the reference."""
    positions = np.asarray(positions, dtype=np.float64)
    weights = weights.astype(np.float64)
    if (not np.all(np.isfinite(positions)) or not np.all(np.isfinite(weights))
            or np.any(joints < 0) or np.any(joints >= len(transforms))):
        raise PackageError("Bind projection has invalid source positions, weights or joint indices.")
    count, lanes = joints.shape
    # Admission requires every merged group to be representable and a nonzero normalized Blender row.
    keys = np.repeat(np.arange(count, dtype=np.int64), lanes) * len(transforms) + joints.ravel()
    unique, inverse = np.unique(keys, return_inverse=True)
    groups = np.zeros(len(unique), dtype=np.float64)
    np.add.at(groups, inverse, weights.ravel())
    if np.any(groups < 0) or np.any(groups > 1):
        raise PackageError("Bind projection would clamp an authored vertex-group weight.")
    sums = np.zeros(count, dtype=np.float64)
    np.add.at(sums, unique // len(transforms), groups.astype(F32).astype(np.float64))
    if np.any(sums <= 0) or not np.all(np.isfinite(sums)):
        raise PackageError("Bind projection has a vertex without representable nonzero influences.")
    result = np.zeros((count, 3), dtype=np.float64)
    for lane in range(lanes):
        transform = transforms[joints[:, lane]]
        moved = np.einsum("bij,bj->bi", transform[:, :3, :3], positions) + transform[:, :3, 3]
        result += weights[:, lane, None] * moved
    result = result @ root[:3, :3].T + root[:3, 3]
    if not np.all(np.isfinite(result)):
        raise PackageError("Bind projection source evaluation produced nonfinite world positions.")
    return result


def _projection_residual(expected, actual, allowed, what):
    """Reject changed domains and any nonfinite or out-of-budget measured world-space position error."""
    actual = np.asarray(actual, dtype=np.float64)
    if actual.shape != expected.shape or not np.all(np.isfinite(actual)) or not np.all(np.isfinite(expected)):
        raise PackageError("%s has a changed or nonfinite evaluated vertex domain." % what)
    differences = actual - expected
    # Scaling the norm avoids squaring otherwise representable large finite residuals.
    scale = np.max(np.abs(differences), axis=1) if len(differences) else np.empty(0)
    nonzero = scale != 0
    lengths = np.zeros(len(scale), dtype=np.float64)
    lengths[nonzero] = scale[nonzero] * np.sqrt(np.sum((differences[nonzero] / scale[nonzero, None]) ** 2, axis=1))
    error = float(np.max(lengths)) if len(lengths) else 0.0
    if not math.isfinite(error) or error > allowed:
        raise PackageError("%s measured bind-projection error %.17g m exceeds %.17g m." % (what, error, allowed))
    return error


def _measure_bind_projection(ctx, node_index, mesh_index, primitive_index, obj, skin_index, recipe, depsgraph, root):
    """Measure one actual evaluated skin instance while releasing Blender's temporary mesh on every exit."""
    node = ctx.manifest["nodes"][node_index]
    mesh_entry = ctx.manifest["meshes"][mesh_index]
    primitive = mesh_entry["primitives"][primitive_index]
    geometry = ctx.geometry[(mesh_index, primitive_index)]
    if node.get("morphWeights") or mesh_entry.get("morphWeights") or primitive.get("morphs"):
        raise PackageError("%s bind projection does not support rest morph weights." % geometry.label)
    modifiers = list(obj.modifiers)
    reflection = (len(modifiers) == 2 and modifiers[1].type == "NODES"
                  and ctx.reflected_face_group is not None
                  and modifiers[1].node_group == ctx.reflected_face_group[0])
    if ((len(modifiers) != 1 and not reflection) or modifiers[0].type != "ARMATURE"
            or modifiers[0].object != ctx.armatures[skin_index][0]):
        raise PackageError("%s bind projection has an unsupported modifier stack." % geometry.label)
    evaluated = obj.evaluated_get(depsgraph)
    evaluated_mesh = evaluated.to_mesh()
    try:
        if evaluated_mesh is None or len(evaluated_mesh.vertices) != len(geometry.representatives):
            raise PackageError("%s bind projection changed the evaluated vertex count." % geometry.label)
        if len(geometry.vertex_to_blender) != geometry.vertex_count:
            raise PackageError("%s bind projection has an incomplete representative map." % geometry.label)
        actual_world = _from_matrix(evaluated.matrix_world)
        transforms = np.asarray([world @ inverse_bind for world, inverse_bind
                                 in zip(recipe["worlds"], recipe["inverseBinds"], strict=True)])
        maximum = 0.0
        with closing(_projection_vertex_batches(ctx, primitive, geometry)) as batches:
            for start, joints, weights in batches:
                stop = start + len(joints)
                mapped = geometry.vertex_to_blender[start:stop]
                if np.any(mapped < 0) or np.any(mapped >= len(evaluated_mesh.vertices)):
                    raise PackageError("%s bind projection has an invalid representative map." % geometry.label)
                expected = _projection_expected_positions(geometry.positions[start:stop], joints, weights, transforms, root)
                actual = np.asarray([tuple(evaluated_mesh.vertices[int(index)].co) for index in mapped], dtype=np.float64)
                actual = actual @ actual_world[:3, :3].T + actual_world[:3, 3]
                maximum = max(maximum, _projection_residual(expected, actual, recipe["allowed"], geometry.label))
        return maximum
    finally:
        evaluated.to_mesh_clear()


def _verify_bind_projections(ctx):
    """Verify every projected skin against actual dependency-graph output before updating fidelity or permitting a save."""
    if not ctx.bind_projections:
        return
    root = _projection_matrix((ctx.manifest.get("root") or {}).get("matrix"), "projection output root", single=True)
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    errors = {index: 0.0 for index in ctx.bind_projections}
    instances = {index: 0 for index in ctx.bind_projections}
    for node_index, mesh_index, primitive_index, obj in ctx.primitive_objects:
        skin_index = ctx.manifest["nodes"][node_index].get("skin")
        recipe = ctx.bind_projections.get(skin_index)
        if recipe is None:
            continue
        error = _measure_bind_projection(ctx, node_index, mesh_index, primitive_index, obj, skin_index,
                                         recipe, depsgraph, root)
        errors[skin_index] = max(errors[skin_index], error)
        instances[skin_index] += 1
    if any(count == 0 for count in instances.values()):
        raise PackageError("A bind projection has no evaluated skin instance; its runtime error cannot be established.")
    description = (" Blender's static dependency-graph world positions were compared with the original skin after import; "
                   "the reported maximum is the measured output error in meters. Posed error is not established.")
    for skin_index, error in errors.items():
        row = ctx.bind_projections[skin_index]["row"]
        row["observedError"] = error
        row["description"] = row.get("description", "") + description
        fidelity = ctx.manifest.get("fidelity")
        if getattr(fidelity, "_package_rows", False):
            fidelity.replace(row._transport_row_index, row)
        _set_prop(ctx.armatures[skin_index][0], "mt_bind_projection_error_meters", error)
    _set_prop(ctx.root, "mt_fidelity", ctx.manifest.get("fidelity"))
    ctx.bind_projection_errors = [{"skinIndex": index, "maximumErrorMeters": error} for index, error in errors.items()]


# ---------------------------------------------------------------------------
# Shape keys: stored-form morph targets
# ---------------------------------------------------------------------------


def _apply_shape_keys(ctx, obj, geometry, mesh_index, primitive_index):
    """Basis plus one shape key per target, absolute or base + delta in float32; all or nothing.

    Shape keys belong to the mesh datablock, so the first object that uses
    the primitive creates them for every instance. Values come from the
    mesh's rest weights; per-node overrides stay in the node's
    ``mt_morph_weights``.
    """
    if geometry.shape_keys_done:
        return
    mesh_entry = ctx.manifest["meshes"][mesh_index]
    targets = mesh_entry["primitives"][primitive_index].get("morphs") or []
    geometry.shape_keys_done = True
    if not targets:
        return
    weights = mesh_entry.get("morphWeights")
    if weights is None:
        weights = [0.0] * len(targets)
    if len(weights) != len(targets):
        raise PackageError("%s has %d morph targets and %d rest weights."
                           % (geometry.label, len(targets), len(weights)))
    coordinates = []
    rows = []
    for target_index, target in enumerate(targets):
        what = "%s morph %d" % (geometry.label, target_index)
        form = str(target.get("form"))
        if form == "absolute":
            values = ctx.package.read_stream(target.get("absolutePositions"), "Float32", 3, geometry.vertex_count,
                                             what + " positions")
        elif form == "relative":
            deltas = ctx.package.read_stream(target.get("positionDeltas"), "Float32", 3, geometry.vertex_count,
                                             what + " deltas")
            values = np.add(geometry.positions, deltas, dtype=F32)
        else:
            raise PackageError("%s has the unknown form '%s'." % (what, form))
        coordinates.append(np.ascontiguousarray(geometry.to_blender(values, "morph %d positions" % target_index),
                                                dtype=F32))
        rows.append({"name": target.get("name"), "form": form,
                     "normalDeltas": target.get("normalDeltas") is not None,
                     "tangentDeltas": target.get("tangentDeltas") is not None})
    obj.shape_key_add(name="Basis", from_mix=False)
    for target_index, target in enumerate(targets):
        block = obj.shape_key_add(name=_clip_name(str(target.get("name") or ("morph_%04d" % target_index))),
                                  from_mix=False)
        block.data.foreach_set("co", coordinates[target_index].ravel())
        weight = float(weights[target_index])
        block.slider_min = max(-10.0, min(0.0, weight))
        block.slider_max = min(10.0, max(1.0, weight))
        block.value = weight
    key = geometry.mesh.shape_keys
    _set_prop(key, "mt_name", str(mesh_entry.get("name") or ""))
    _set_prop(key, "mt_morph_targets", rows)
    _set_prop(key, "mt_morph_weights", [float(weight) for weight in weights])
    _set_prop(geometry.mesh, "mt_morph_weights", [float(weight) for weight in weights])


# ---------------------------------------------------------------------------
# Objects: one per node, real parenting under mt_root
# ---------------------------------------------------------------------------


NODE_ROLES = ("Transform", "Joint", "Helper", "Marker", "Collision", "NoDraw")
BILLBOARD_AIMS = ("CameraPlane", "CameraPosition")
BILLBOARD_ROLLS = ("Camera", "FixedUp")
BILLBOARD_MODES = ("None", "AxialY", "CameraPlane")
LAYER_SELECTION_MODES = ("Default", "All", "Explicit")


class _NodeRecord:
    """A node's objects, its exact document-world matrix and what its children compose with."""

    __slots__ = ("index", "entry", "object", "world", "child_inverse", "owned", "presentation", "pivot", "anchor",
                 "attach")

    def __init__(self, index, entry, obj, world, child_inverse):
        self.index = index
        self.entry = entry
        self.object = obj                   # the controller: node identity, exact source transform, every action
        self.world = world                  # document-space world matrix W (without the root)
        self.child_inverse = child_inverse  # matrix_parent_inverse every object parented to ``attach`` uses
        self.owned = [obj]                  # Blender objects that belong to this node (layer sets)
        self.presentation = None            # a camera-facing node's <name>.mt_facing child: anchor and constraint
        self.pivot = None                   # its constant <name>.mt_pivot empty, when the child inverse is not identity
        self.anchor = None                  # its <name>.mt_anchor empty under mt_root, for a nonzero document anchor
        self.attach = obj                   # what the node's children and primitives parent to


def _is_identity(matrix):
    """Whether a mathutils matrix is exactly the identity."""
    return all(matrix[row][column] == (1.0 if row == column else 0.0) for row in range(4) for column in range(4))


def _has_shear(matrix):
    """Whether two axes of the linear part are not orthogonal (the C# NodeShearParentInverse test)."""
    axes = [Vector((matrix[0][column], matrix[1][column], matrix[2][column])) for column in range(3)]
    for first, second in ((0, 1), (0, 2), (1, 2)):
        scale = math.sqrt(axes[first].length_squared * axes[second].length_squared)
        if scale > 0.0 and abs(axes[first].dot(axes[second])) > 1e-6 * scale:
            return True
    return False


def _node_local(entry, index):
    """(local matrix L, translation, rotation, scale, residual) for one node.

    Authored TRS is used as stored. A matrix node is decomposed into
    location, rotation and scale (a reflection becomes negative scale); a
    shear the decomposition cannot hold is the residual X = D^-1 * L, which
    the node's children apply through matrix_parent_inverse (D:580).
    """
    local = _matrix_from_row_major(entry.get("localMatrix"))
    if entry.get("trs") is not None:
        translation, rotation, scale = _trs_from_manifest(entry["trs"])
        return local, translation, rotation, scale, Matrix.Identity(4)
    translation, rotation, scale = local.decompose()
    if not _has_shear(local):
        return local, translation, rotation, scale, Matrix.Identity(4)
    basis = Matrix.LocRotScale(translation, rotation, scale)
    try:
        residual = basis.inverted() @ local
    except ValueError:
        raise PackageError("Node %d has a singular local matrix." % index)
    return local, translation, rotation, scale, residual


def _node_worlds(ctx):
    """Document-world matrices W_i = W_parent * L_i for every node (no root), cycle-checked."""
    nodes = ctx.manifest.get("nodes") or []
    worlds = [None] * len(nodes)
    for start in range(len(nodes)):
        chain = []
        index = start
        while index is not None and worlds[index] is None:
            if index in chain:
                raise PackageError("Node %d is its own ancestor." % index)
            chain.append(index)
            parent = nodes[index].get("parent")
            if parent is not None and not 0 <= int(parent) < len(nodes):
                raise PackageError("Node %d names the absent parent %s." % (index, parent))
            index = None if parent is None else int(parent)
        for index in reversed(chain):
            parent = nodes[index].get("parent")
            local = _matrix_from_row_major(nodes[index].get("localMatrix"))
            worlds[index] = local if parent is None else worlds[int(parent)] @ local
    return worlds


def _camera_facing(entry):
    """Whether a node is camera-facing: a typed billboard, or a legacy presentation billboard other than None.

    Mirrors BlendBillboardConstraints.IsCameraFacing. Such a node is split into its controller and a presentation child.
    """
    if entry.get("billboard") is not None:
        return True
    presentation = entry.get("presentation") or {}
    return _enum(presentation.get("legacyBillboard"), BILLBOARD_MODES, "None", "billboard mode") != "None"


def _matrix_keys_location(entry):
    """Whether a node's complete-matrix channels key its controller's location: a camera-facing node without authored TRS.

    Its controller holds the decomposition of its local matrix in every package version (the facing constraint on its
    presentation child must see an unsheared basis; a shear residual lives on the pivot empty below it), so an admitted
    complete-matrix track, whose every key keeps the rest basis (_animation_presentation_check), is its translation lanes
    M41..M43 and nothing else. Mirrors the C# AnimationMatrixLocation row.
    """
    return entry.get("trs") is None and _camera_facing(entry)


def _billboard_offset(entry):
    """(pivot, anchor) vectors when a typed billboard declares a nonzero one, else None."""
    billboard = entry.get("billboard")
    if billboard is None:
        return None
    pivot = Vector(_vec(billboard.get("pivot"), 3, (0.0, 0.0, 0.0)))
    anchor = Vector(_vec(billboard.get("anchor"), 3, (0.0, 0.0, 0.0)))
    if pivot.length_squared == 0.0 and anchor.length_squared == 0.0:
        return None
    return pivot, anchor


def _display_size(ctx):
    """Empty display size: BONE_DISPLAY_METERS in document units under the root."""
    return BONE_DISPLAY_METERS / max(_root_scale(ctx.manifest), 1e-30)


def _create_node_object(ctx, index, entry, world):
    """Create a node's controller, and for a camera-facing node its presentation child and pivot empty.

    v4 static affine matrices live on the controller's parent inverse without TRS decomposition. A completely
    certified native hierarchy uses this layout even when original TRS is retained as metadata; its all-clip
    admission prohibits component/Euler/basis animation. Ordinary authored TRS keeps its original layout. Except on a
    camera-facing node: its facing constraint on the presentation child must see the decomposed, unsheared basis (Blender's
    COPY_ROTATION and TRACK_TO rebuild from location, rotation and size and would discard a shear, and DAMPED_TRACK and
    LOCKED_TRACK would read their axes from it), so it keeps the v2/v3 decomposition in every version, its shear residual on
    the pivot empty below the constraint, and its complete-matrix channels key the controller's location
    (_matrix_keys_location). A camera-facing controller is never the single mesh object; its primitives are separate
    children of the presentation child (or of the pivot empty), so geometry never carries mt_primitive_index without the
    node's own mt_node_index.
    """
    name = str(entry.get("name") or ("node_%04d" % index))
    mesh_index = entry.get("mesh")
    primitives = []
    if mesh_index is not None:
        if not 0 <= int(mesh_index) < len(ctx.manifest.get("meshes") or []):
            raise PackageError("Node %d names the absent mesh %s." % (index, mesh_index))
        primitives = ctx.manifest["meshes"][int(mesh_index)].get("primitives") or []
    facing = _camera_facing(entry)
    if _construction_version(ctx.manifest) in (13, 14, 15, 16, 17):
        direct_matrix = index in ctx.direct_matrix_nodes
    else:
        direct_matrix = (_evaluation_version(ctx.manifest) == 4 and not facing
                         and (entry.get("trs") is None or getattr(ctx, "native_hierarchy", False)))
    if direct_matrix:
        _local = _to_matrix(_animation_matrix(entry.get("localMatrix"), "native matrix node %d" % index))
        translation, rotation, scale, residual = (0, 0, 0), (1, 0, 0, 0), (1, 1, 1), Matrix.Identity(4)
    else:
        _local, translation, rotation, scale, residual = _node_local(entry, index)
    offset = _billboard_offset(entry)
    single = (len(primitives) == 1 and entry.get("skin") is None and _is_identity(residual) and offset is None
              and not ctx.visibility_enabled and not facing
              and not (_construction_version(ctx.manifest) in (7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17) and ctx.manifest.get("reflectedFaces") is not None
                       and _never_drawn(ctx, entry, primitives[0])))
    data = ctx.geometry[(int(mesh_index), 0)].mesh if single else None
    obj = bpy.data.objects.new(name, data)
    if data is None:
        obj.empty_display_type = "PLAIN_AXES"
        obj.empty_display_size = _display_size(ctx)
    bpy.context.scene.collection.objects.link(obj)
    obj.rotation_mode = "QUATERNION"
    obj.location = translation
    obj.rotation_quaternion = rotation
    obj.scale = scale
    if direct_matrix:
        obj.matrix_parent_inverse = _local
    child_inverse = residual
    if offset is not None:
        child_inverse = residual @ Matrix.Translation(-offset[0])
    record = _NodeRecord(index, entry, obj, world, child_inverse)

    _set_prop(obj, "mt_name", name)
    _set_prop(obj, "mt_node_index", index)
    _set_prop(obj, "mt_local_matrix", [float(value) for value in entry.get("localMatrix") or []])
    if direct_matrix and entry.get("trs") is not None:
        _set_prop(obj, "mt_source_trs", entry["trs"])
    _set_prop(obj, "mt_world_composition", entry.get("worldComposition"))
    _set_prop(obj, "mt_granny2_transform", entry.get("granny2Transform"))
    _set_prop(obj, "mt_rigid_skin_binding", entry.get("rigidSkinBinding"))
    if entry.get("role") is not None:
        _set_prop(obj, "mt_role", _enum(entry.get("role"), NODE_ROLES, what="node role"))
    _set_prop(obj, "mt_presentation", entry.get("presentation"))
    _set_prop(obj, "mt_billboard", entry.get("billboard"))
    if entry.get("morphWeights") is not None:
        _set_prop(obj, "mt_morph_weights", [float(weight) for weight in entry["morphWeights"]])
    if mesh_index is not None:
        _set_prop(obj, "mt_mesh_index", int(mesh_index))
    if entry.get("skin") is not None:
        _set_prop(obj, "mt_skin_index", int(entry["skin"]))
    if not _is_identity(residual):
        _set_prop(obj, "mt_shear_residual", _matrix_to_row_major(residual))
    _set_prop(obj, "mt_extras", entry.get("extras"))
    if facing:
        _create_presentation_objects(ctx, record, name)
    if single:
        _set_prop(obj, "mt_primitive_index", 0)
        ctx.primitive_objects.append((index, int(mesh_index), 0, obj))
    return record, primitives


def _create_presentation_objects(ctx, record, name):
    """The presentation child <name>.mt_facing of a camera-facing controller, and its pivot empty when needed.

    The presentation child has an identity parent inverse and an identity location, rotation and scale; a nonzero anchor
    is its first constraint (_place_billboard_anchor) and the facing constraint follows (_apply_billboards). When the
    node's children must compose with a pivot or shear residual, the constant empty <name>.mt_pivot under it carries
    ``residual @ Translation(-pivot)`` as its own matrix_parent_inverse, which no action ever keys, so a child's
    matrix_parent_inverse stays free for its own LocalMatrix F-curves and the node's children and primitives then use an
    identity parent inverse.
    """
    label = str(record.entry.get("name") or "")
    facing = bpy.data.objects.new(_clip_name(name + ".mt_facing"), None)
    facing.empty_display_type = "PLAIN_AXES"
    facing.empty_display_size = _display_size(ctx)
    bpy.context.scene.collection.objects.link(facing)
    facing.parent = record.object
    facing.matrix_parent_inverse = Matrix.Identity(4)
    _set_prop(facing, "mt_name", label)
    _set_prop(facing, "mt_facing_node_index", record.index)
    record.presentation = facing
    record.attach = facing
    record.owned.append(facing)
    if _is_identity(record.child_inverse):
        return
    pivot = bpy.data.objects.new(_clip_name(name + ".mt_pivot"), None)
    pivot.empty_display_type = "PLAIN_AXES"
    pivot.empty_display_size = _display_size(ctx)
    bpy.context.scene.collection.objects.link(pivot)
    pivot.parent = facing
    pivot.matrix_parent_inverse = record.child_inverse
    _set_prop(pivot, "mt_name", label)
    _set_prop(pivot, "mt_pivot_node_index", record.index)
    record.pivot = pivot
    record.attach = pivot
    record.owned.append(pivot)
    record.child_inverse = Matrix.Identity(4)


def _create_primitive_objects(ctx, record, primitives):
    """One child object per primitive, under the node's attach object; skinned primitives sit under mt_root.

    The single-mesh test reads the attach object, the object that would hold the mesh: a camera-facing node's attach
    object is its presentation child or pivot empty, which never holds one, so its primitives are always separate.
    """
    entry = record.entry
    if not primitives or record.attach.data is not None:
        return
    mesh_index = int(entry["mesh"])
    name = record.object.name
    skinned = entry.get("skin") is not None
    for primitive_index in range(len(primitives)):
        geometry = ctx.geometry[(mesh_index, primitive_index)]
        obj = bpy.data.objects.new(_clip_name("%s.%03d" % (name, primitive_index)), geometry.mesh)
        bpy.context.scene.collection.objects.link(obj)
        if skinned:
            obj.parent = ctx.root
        else:
            obj.parent = record.attach
            obj.matrix_parent_inverse = record.child_inverse
        _set_prop(obj, "mt_name", str(entry.get("name") or ""))
        _set_prop(obj, "mt_node_index", record.index)
        _set_prop(obj, "mt_mesh_index", mesh_index)
        _set_prop(obj, "mt_primitive_index", primitive_index)
        record.owned.append(obj)
        ctx.primitive_objects.append((record.index, mesh_index, primitive_index, obj))


def _make_objects(ctx):
    """Create every node object in index order, then parent them, then their primitive objects."""
    nodes = ctx.manifest.get("nodes") or []
    worlds = _node_worlds(ctx)
    pending = []
    for index, entry in enumerate(nodes):
        record, primitives = _create_node_object(ctx, index, entry, worlds[index])
        ctx.nodes.append(record)
        pending.append(primitives)
    for record in ctx.nodes:
        parent = record.entry.get("parent")
        local_parent_inverse = record.object.matrix_parent_inverse.copy() if _evaluation_version(ctx.manifest) == 4 else None
        if parent is None:
            record.object.parent = ctx.root
            if local_parent_inverse is not None:
                record.object.matrix_parent_inverse = local_parent_inverse
        else:
            record.object.parent = ctx.nodes[int(parent)].attach
            parent_inverse = ctx.nodes[int(parent)].child_inverse
            # An identity parent inverse (every v4 parent: a pivot or residual lives on the parent's pivot empty) is not
            # multiplied in, so the stored matrix keeps the local matrix's exact bits, negative zeros included; the
            # animation rest keys read this stored value (_animation_parent_inverse_rest).
            if local_parent_inverse is None:
                record.object.matrix_parent_inverse = parent_inverse
            elif _is_identity(parent_inverse):
                record.object.matrix_parent_inverse = local_parent_inverse
            else:
                record.object.matrix_parent_inverse = parent_inverse @ local_parent_inverse
    for record, primitives in zip(ctx.nodes, pending):
        _place_billboard_anchor(ctx, record)
        _create_primitive_objects(ctx, record, primitives)
    _progress("import_model: %d nodes, %d primitive objects" % (len(ctx.nodes), len(ctx.primitive_objects)))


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


def _place_billboard_anchor(ctx, record):
    """Make a billboard's document-space anchor the presentation child's first constraint, never a stored offset.

    SceneBillboard.Anchor is the document-coordinate offset from the sampled node origin to the facing anchor. The empty
    <name>.mt_anchor sits under mt_root at that offset, and the presentation child's COPY_LOCATION ``mt_billboard_anchor``
    (use_offset, owner and target space CUSTOM with mt_root as the space object) adds it to the child's own document
    position: in mt_root's space the child lands at (node origin + anchor) whatever the node's or its ancestors' animated
    rotation, scale or shear, or an ancestor's facing constraint, while its orientation is untouched. The controller keeps
    the exact source transform, the facing constraint that follows turns about the anchor, and the pivot empty maps the
    node-local pivot onto it.
    """
    billboard = record.entry.get("billboard")
    if billboard is None or record.presentation is None:
        return
    anchor = _vec(billboard.get("anchor"), 3, (0.0, 0.0, 0.0))
    if not any(anchor):
        return
    empty = bpy.data.objects.new(_clip_name(record.object.name + ".mt_anchor"), None)
    empty.empty_display_type = "PLAIN_AXES"
    empty.empty_display_size = _display_size(ctx)
    bpy.context.scene.collection.objects.link(empty)
    empty.parent = ctx.root
    empty.matrix_parent_inverse = Matrix.Identity(4)
    empty.location = anchor
    _set_prop(empty, "mt_name", str(record.entry.get("name") or ""))
    _set_prop(empty, "mt_anchor_node_index", record.index)
    record.anchor = empty
    record.owned.append(empty)
    constraint = record.presentation.constraints.new("COPY_LOCATION")
    constraint.name = "mt_billboard_anchor"
    constraint.target = empty
    constraint.space_object = ctx.root
    constraint.owner_space = "CUSTOM"
    constraint.target_space = "CUSTOM"
    constraint.use_offset = True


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


# ---------------------------------------------------------------------------
# Layer sets: collections mt_layer:<id>, hidden unless selected
# ---------------------------------------------------------------------------


def _layer_visibility(layer_sets, selection):
    """Visible flag per set: Default and All show default-on sets, Explicit exactly the selected ids."""
    mode = _enum(selection.get("mode"), LAYER_SELECTION_MODES, "Default", "layer selection mode")
    selected = [str(identity) for identity in (selection.get("ids") or [])]
    known = {str(layer.get("id")) for layer in layer_sets}
    for identity in selected:
        if identity not in known:
            raise PackageError("The selected layer '%s' is not in this model." % identity)
    if mode == "Explicit":
        return mode, [str(layer.get("id")) in selected for layer in layer_sets]
    return mode, [bool(layer.get("defaultOn", False)) for layer in layer_sets]


def _enclosing_set(ctx, membership, layer_index, members):
    """The set enclosing a set: the one listing the nearest proper ancestor of its first member."""
    if not members:
        return None
    parent = ctx.manifest["nodes"][members[0]].get("parent")
    seen = set()
    while parent is not None and parent not in seen:
        seen.add(parent)
        owners = [index for index in membership.get(int(parent), []) if index != layer_index]
        if owners:
            return owners[0]
        parent = ctx.manifest["nodes"][int(parent)].get("parent")
    return None


def _make_layer_collections(ctx):
    """One collection per layer set, nested by node ancestry; every owned object moves into its sets."""
    layer_sets = ctx.manifest.get("layerSets") or []
    if not layer_sets:
        return
    mode, visible = _layer_visibility(layer_sets, ctx.manifest.get("layerSelection") or {})
    membership = {}
    members_by_set = []
    for layer_index, layer in enumerate(layer_sets):
        members = [int(member) for member in (layer.get("members") or [])]
        for member in members:
            if not 0 <= member < len(ctx.nodes):
                raise PackageError("Layer set '%s' names the absent node %d." % (layer.get("id"), member))
            if layer_index not in membership.setdefault(member, []):
                membership[member].append(layer_index)
        members_by_set.append(members)

    collections = []
    for layer_index, layer in enumerate(layer_sets):
        identity = str(layer.get("id"))
        collection = bpy.data.collections.new(_clip_name("mt_layer:" + identity))
        collection.hide_viewport = not visible[layer_index]
        collection.hide_render = not visible[layer_index]
        _set_prop(collection, "mt_name", str(layer.get("label") or ""))
        _set_prop(collection, "mt_layer_id", identity)
        _set_prop(collection, "mt_default_on", bool(layer.get("defaultOn", False)))
        _set_prop(collection, "mt_exclusive_group", layer.get("exclusiveGroup"))
        _set_prop(collection, "mt_source_kind", str(layer.get("sourceKind") or ""))
        _set_prop(collection, "mt_members", members_by_set[layer_index])
        _set_prop(collection, "mt_visible", visible[layer_index])
        _set_prop(collection, "mt_layer_selection_mode", mode)
        collections.append(collection)

    parents = [_enclosing_set(ctx, membership, index, members_by_set[index]) for index in range(len(layer_sets))]
    for layer_index, collection in enumerate(collections):
        parent, seen = parents[layer_index], {layer_index}
        while parent is not None and parent not in seen:
            seen.add(parent)
            parent = parents[parent]
        owner = collections[parents[layer_index]] if parents[layer_index] is not None and parent is None \
            else bpy.context.scene.collection
        owner.children.link(collection)

    scene_collection = bpy.context.scene.collection
    for record in ctx.nodes:
        owners = _nearest_membership(ctx, membership, record.index)
        if not owners:
            continue
        for obj in record.owned:
            for layer_index in owners:
                collections[layer_index].objects.link(obj)
            if scene_collection.objects.get(obj.name) is not None:
                scene_collection.objects.unlink(obj)


def _nearest_membership(ctx, membership, node_index):
    """Sets listing the node itself or its nearest ancestor that any set lists."""
    index = node_index
    seen = set()
    while index is not None and index not in seen:
        seen.add(index)
        if index in membership:
            return membership[index]
        parent = ctx.manifest["nodes"][index].get("parent")
        index = None if parent is None else int(parent)
    return []


# ---------------------------------------------------------------------------
# Native state and document metadata
# ---------------------------------------------------------------------------


ELEMENT_KINDS = ("Document", "Scene", "Node", "Mesh", "Primitive", "Material", "Image", "Sampler", "Skin",
                 "Animation", "MorphTarget", "Palette", "Camera")


def _native_owners(ctx, target):
    """The Blender datablocks that carry one native-state row's element (never dispatched on its kind)."""
    kind = _enum(target.get("kind"), ELEMENT_KINDS, what="element kind")
    index = _optional_int(target.get("index"))
    primitive = _optional_int(target.get("primitiveIndex"))

    def require(count, what):
        if index is None or not 0 <= index < count:
            raise PackageError("A native-state row names the absent %s %s." % (what, index))

    if kind == "Document":
        return [ctx.root]
    if kind == "Palette":
        if _construction_version(ctx.manifest) not in (8, 9, 10, 11, 12, 13, 14, 15, 16, 17):
            raise PackageError("Palette native-state targets require package version 8 through 17.")
        if (isinstance(target.get("index"), bool) or not isinstance(target.get("index"), int) or index < 0
                or primitive is not None or target.get("morphTargetIndex") is not None):
            raise PackageError("A palette native-state row requires its original nonnegative palette index.")
        # Palette declarations are explicitly omitted by fidelity rows; preserve the complete native target as metadata.
        return [bpy.context.scene]
    if kind in ("Scene", "Sampler", "Animation"):
        return [bpy.context.scene]
    if kind == "Node":
        require(len(ctx.nodes), "node")
        return [ctx.nodes[index].object]
    if kind == "Camera":
        require(len(ctx.manifest.get("cameras") or []), "camera")
        data = ctx.camera_data[index]
        return [data if data is not None else bpy.context.scene]
    if kind == "Material":
        require(len(ctx.material_keys), "material")
        return [ctx.materials[(index, key)] for key in ctx.material_keys[index]]
    if kind == "Image":
        require(len(ctx.images), "image")
        variants = getattr(ctx, "image_variants", {})
        owners = [variants[index, mode] for mode in ("CHANNEL_PACKED", "PREMUL") if (index, mode) in variants]
        return owners or [ctx.images[index] if ctx.images[index] is not None else bpy.context.scene]
    if kind == "Skin":
        if index not in ctx.armatures:
            raise PackageError("A native-state row names the absent skin %s." % index)
        return [ctx.armatures[index][0]]
    require(len(ctx.manifest.get("meshes") or []), "mesh")
    primitives = ctx.manifest["meshes"][index].get("primitives") or []
    if kind == "Mesh":
        return [ctx.geometry[(index, position)].mesh for position in range(len(primitives))]
    if primitive is None or not 0 <= primitive < len(primitives):
        raise PackageError("A native-state row names the absent primitive %s of mesh %d." % (primitive, index))
    mesh = ctx.geometry[(index, primitive)].mesh
    if kind == "MorphTarget" and mesh.shape_keys is not None:
        return [mesh.shape_keys]
    return [mesh]


def _attach_native_states(ctx):
    """``mt_native`` on every element with native states: the rows verbatim, in source order."""
    rows_by_owner = {}
    owners = {}
    source_rows = ctx.manifest.get("nativeStates") or []
    paged = isinstance(source_rows, _PagedRows)
    for ordinal, row in enumerate(source_rows):
        for owner in _native_owners(ctx, row.get("target") or {}):
            key = owner.as_pointer()
            owners[key] = owner
            # Retain only ordinals for paged metadata, not all parsed native payloads.
            rows_by_owner.setdefault(key, []).append(ordinal if paged else row)
    for key, rows in rows_by_owner.items():
        if paged:
            owners[key]["mt_native"] = source_rows.json_text(rows)
        else:
            _set_prop(owners[key], "mt_native", rows)


def _apply_document_metadata(ctx):
    """Store document metadata and every v12Ã¢â‚¬â€œv15 source clip once on the scene, independently of executable actions."""
    scene = bpy.context.scene
    manifest = ctx.manifest
    _set_prop(scene, "mt_package_version", int(manifest.get("packageVersion")))
    _set_prop(scene, "mt_construction_version", manifest.get("constructionVersion"))
    _set_prop(scene, "mt_samplers", manifest.get("samplers") or None)
    missing = [{"index": index, "image": entry} for index, entry in enumerate(manifest.get("images") or [])
               if entry.get("missing") is not None]
    _set_prop(scene, "mt_missing_images", missing or None)
    count = _optional_int(manifest.get("animationCount"), 0)
    _set_prop(scene, "mt_animation_count", count)
    _set_prop(ctx.root, "mt_animation_count", count)
    if _construction_version(manifest) in (12, 13, 14, 15, 16, 17):
        _set_prop(scene, "mt_animation_sources", manifest.get("animationSources"))


def _summary(ctx, output_path):
    """The one-line JSON result for stdout."""
    result = {
        "schema": "multitool.blender-import/1",
        "output": os.path.basename(output_path),
        "blender": bpy.app.version_string,
        "packageVersion": ctx.manifest["packageVersion"],
        "nodes": len(ctx.nodes),
        "presentationObjects": sum(1 for record in ctx.nodes if record.presentation is not None),
        "pivotObjects": sum(1 for record in ctx.nodes if record.pivot is not None),
        "anchorObjects": sum(1 for record in ctx.nodes if record.anchor is not None),
        "primitiveMeshes": len(ctx.geometry),
        "primitiveObjects": len(ctx.primitive_objects),
        "materials": len(ctx.materials),
        "images": sum(1 for image in ctx.images if image is not None),
        "missingImages": sum(1 for image in ctx.images if image is None),
        "armatures": len(ctx.armatures),
        "layerSets": len(ctx.manifest.get("layerSets") or []),
        "animationCount": _optional_int(ctx.manifest.get("animationCount"), 0),
    }
    if ctx.bind_projection_errors:
        result["bindProjectionErrors"] = ctx.bind_projection_errors
    return result


# ---------------------------------------------------------------------------
# Native numeric animation: strict preflight, scalar FCurves and persistent clips
# ---------------------------------------------------------------------------


def _animation_sources_string_bytes(value, maximum, quoted=True):
    """Count exact persisted UTF-8 text with bounded chunks, rejecting unmatched Unicode before serialization."""
    if not isinstance(value, str) or len(value) > maximum:
        raise PackageError("Animation source text is malformed or exceeds its bounded UTF-8 budget.")
    size = 2 if quoted else 0
    try:
        for first in range(0, len(value), 4096):
            part = value[first:first + 4096]
            if quoted:
                part = json.dumps(part, ensure_ascii=False)[1:-1]
            size += len(part.encode("utf-8", errors="strict"))
            if size > maximum:
                raise PackageError("Animation source text exceeds its bounded UTF-8 budget.")
    except UnicodeError as error:
        raise PackageError("Animation source text contains invalid Unicode.") from error
    return size


def _animation_sources_json_bytes(value, maximum, visits, depth=0):
    """Preflight JSON sizes and finite scalars without materializing a second complete metadata string."""
    original = getattr(value, "_animation_source_json", None) if isinstance(value, dict) else None
    if original is not None:
        size = _animation_sources_string_bytes(original, maximum, quoted=False)
        _animation_sources_json_values(value, visits, depth)
        _animation_sources_original_json(value)
        return size
    visits[0] -= 1
    if visits[0] < 0 or depth > ANIMATION_SOURCE_MAXIMUM_DEPTH:
        raise PackageError("Animation source metadata exceeds its bounded visit or nesting allowance.")
    if isinstance(value, RawJson):
        return _animation_sources_string_bytes(value, maximum, quoted=False)
    if isinstance(value, str):
        return _animation_sources_string_bytes(value, maximum)
    if isinstance(value, (dict, list)):
        if len(value) > visits[0]:
            raise PackageError("Animation source metadata exceeds its bounded visit allowance.")
        size = 2 + max(0, len(value) - 1)
        if isinstance(value, dict):
            for key, item in value.items():
                size += _animation_sources_string_bytes(key, maximum - size) + 1
                size += _animation_sources_json_bytes(item, maximum - size, visits, depth + 1)
        else:
            for item in value:
                size += _animation_sources_json_bytes(item, maximum - size, visits, depth + 1)
    elif value is None or type(value) in (int, float, bool):
        try:
            size = len(json.dumps(value, allow_nan=False))
        except (ValueError, OverflowError) as error:
            raise PackageError("Animation source metadata contains an unsupported numeric value.") from error
    else:
        raise PackageError("Animation source metadata contains a value that JSON cannot preserve.")
    if size > maximum:
        raise PackageError("Animation source metadata exceeds its bounded UTF-8 budget.")
    return size


def _animation_sources_json_values(value, visits, depth):
    """Validate decoded original metadata without charging a different serializer's numeric spelling as input bytes."""
    visits[0] -= 1
    if visits[0] < 0 or depth > ANIMATION_SOURCE_MAXIMUM_DEPTH:
        raise PackageError("Animation source metadata exceeds its bounded visit or nesting allowance.")
    if isinstance(value, (dict, list)):
        if len(value) > visits[0]:
            raise PackageError("Animation source metadata exceeds its bounded visit allowance.")
        if isinstance(value, dict):
            for key, item in value.items():
                _animation_sources_string_bytes(key, ANIMATION_SOURCE_MAXIMUM_BYTES, quoted=False)
                _animation_sources_json_values(item, visits, depth + 1)
        else:
            for item in value:
                _animation_sources_json_values(item, visits, depth + 1)
    elif isinstance(value, str):
        _animation_sources_string_bytes(value, ANIMATION_SOURCE_MAXIMUM_BYTES, quoted=False)
    elif type(value) is float:
        if not math.isfinite(value):
            raise PackageError("Animation source metadata contains an unsupported numeric value.")
    elif value is not None and type(value) not in (int, bool):
        raise PackageError("Animation source metadata contains a value that JSON cannot preserve.")


def _animation_sources_original_json(value):
    """Reject stale retained spelling after decoded mutation, using one temporary bounded original object at a time."""
    original = value._animation_source_json
    if not _animation_sources_equal(dict(value), _parse_manifest_text(original)):
        raise PackageError("Decoded animation metadata no longer matches its retained original JSON.")
    return original


def _animation_sources_equal(left, right):
    """Compare already bounded JSON trees without equating booleans, number types or opposite signed zeros."""
    if type(left) is not type(right):
        return False
    if isinstance(left, dict):
        return left.keys() == right.keys() and all(_animation_sources_equal(item, right[key])
                                                 for key, item in left.items())
    if isinstance(left, list):
        return len(left) == len(right) and all(_animation_sources_equal(a, b) for a, b in zip(left, right))
    if isinstance(left, float) and left == 0 and right == 0:
        return math.copysign(1, left) == math.copysign(1, right)
    return left == right


def _animation_sources_validate(manifest):
    """Admit every v12Ã¢â‚¬â€œv15 original identity and its exact playable correspondence before scene mutation."""
    if _construction_version(manifest) not in (12, 13, 14, 15, 16, 17):
        if "animationSources" in manifest:
            raise PackageError("All-original-animation metadata requires package version 12 through 17.")
        return
    _evaluation_version(manifest)
    if _construction_version(manifest) in (13, 14, 15, 16, 17) and manifest.get("animationCount") == 0:
        if type(manifest.get("animationCount")) is not int or "animationSources" in manifest or manifest.get("animations"):
            raise PackageError("A static version 13 through 17 hierarchy has no animation source carrier or executable clips.")
        return
    count = _animation_integer(manifest.get("animationCount"), "animationCount", minimum=1)
    sources = manifest.get("animationSources")
    outputs = manifest.get("animations")
    if outputs is None:
        outputs = []
    if (count > ANIMATION_SOURCE_MAXIMUM_VISITS or not isinstance(sources, list) or len(sources) != count
            or not isinstance(outputs, list) or len(outputs) > count):
        raise PackageError("Versions 12 through 17 require one ordered source record per original animation within its bounded domain.")
    visits = [ANIMATION_SOURCE_MAXIMUM_VISITS - count]
    total_bytes = 0
    seen_outputs = set()
    for source_index, source in enumerate(sources):
        if not isinstance(source, dict) or type(source.get("sourceIndex")) is not int or source["sourceIndex"] != source_index:
            raise PackageError("Animation source identities must be exactly ordered from zero through animationCount minus one.")
        if any(key not in ("sourceIndex", "name", "outputAnimationIndex", "metadata", "extras") for key in source):
            raise PackageError("An animation source record contains an unknown unbounded field.")
        metadata = source.get("metadata")
        extras = source.get("extras")
        if not isinstance(metadata, dict):
            raise PackageError("Every animation source requires an object-shaped metadata record.")
        if extras is not None and not isinstance(extras, dict) and not (isinstance(extras, RawJson)
                and extras.lstrip().startswith("{") and extras.rstrip().endswith("}")):
            raise PackageError("Animation source extras must be an object or null.")
        remaining = ANIMATION_SOURCE_MAXIMUM_BYTES - total_bytes
        size = _animation_sources_string_bytes(source.get("name"), remaining, quoted=False)
        size += _animation_sources_json_bytes(metadata, min(remaining - size,
                                                          ANIMATION_SOURCE_MAXIMUM_METADATA_BYTES), visits)
        if extras is not None:
            size += _animation_sources_json_bytes(extras, remaining - size, visits)
        output_index = source.get("outputAnimationIndex")
        if output_index is not None:
            if type(output_index) is not int or not 0 <= output_index < len(outputs) or output_index in seen_outputs:
                raise PackageError("Animation source output indices must identify unique executable clips.")
            output = outputs[output_index]
            if (not isinstance(output, dict) or type(output.get("sourceIndex")) is not int
                    or output["sourceIndex"] != source_index or source.get("name") != output.get("name")
                    or not _animation_sources_equal(metadata, output.get("metadata"))
                    or not _animation_sources_equal(extras, output.get("extras"))):
                raise PackageError("An executable animation does not match its retained original source record.")
            seen_outputs.add(output_index)
            size *= 2  # Both source metadata and executable metadata are serialized in the package.
        total_bytes += size
        if total_bytes > ANIMATION_SOURCE_MAXIMUM_BYTES:
            raise PackageError("Aggregate animation source text exceeds its 128 MiB UTF-8 budget.")
    if len(seen_outputs) != len(outputs):
        raise PackageError("Every executable animation requires its exact retained source mapping.")


def _animation_integer(value, what, minimum=0):
    """Require an exact nonnegative source index or bounded extent, never a coerced JSON boolean/fraction."""
    if isinstance(value, bool) or not isinstance(value, int) or value < minimum:
        raise PackageError("%s requires an integer at least %d." % (what, minimum))
    return value


def _animation_number(value, what):
    """Read one finite authored scalar without normalization or clamping."""
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        raise PackageError("%s requires a finite number." % what)
    try:
        number = float(value)
    except OverflowError as error:
        raise PackageError("%s requires a finite number." % what) from error
    if not math.isfinite(number):
        raise PackageError("%s requires a finite number." % what)
    return number


def _animation_rest_trs(trs):
    """Validate rest components needed by an animated owner before Blender object creation can mutate the scene."""
    for field, default in (("translation", (0, 0, 0)), ("rotation", (0, 0, 0, 1)), ("scale", (1, 1, 1))):
        value = trs.get(field, default)
        if isinstance(value, dict):
            lowered = {str(key).lower(): component for key, component in value.items()}
            value = [lowered.get(key) for key in ("x", "y", "z", "w")[:len(default)]]
        if not isinstance(value, (list, tuple)) or len(value) != len(default):
            raise PackageError("An animated node has malformed rest %s components." % field)
        numbers = [_animation_number(component, "rest " + field) for component in value]
        if any(abs(component) > np.finfo(np.float32).max for component in numbers):
            raise PackageError("An animated node's rest components exceed Float32 representation.")
        if field == "rotation" and abs(sum(component * component for component in numbers) - 1) > 1e-5:
            raise PackageError("An animated node's rest rotation is not a unit quaternion.")


def _animation_matrix(values, what):
    """Read a finite affine source Float32 matrix without using Blender data or a decomposition fallback."""
    if not isinstance(values, list) or len(values) != 16:
        raise PackageError("%s requires sixteen source matrix values." % what)
    scalars = [_animation_number(value, what) for value in values]
    if any(abs(value) > float(np.finfo(np.float32).max) for value in scalars):
        raise PackageError("%s exceeds Float32 representation." % what)
    matrix = np.asarray(scalars, dtype=F32).astype(np.float64).reshape(4, 4).T
    if not np.array_equal(matrix[3], np.array([0, 0, 0, 1])):
        raise PackageError("%s must be affine." % what)
    return matrix


def _animation_skin_rest(inverse_bind):
    """Choose a useful proper bone rest; singular or unsafe bind inverses use identity without losing the bind."""
    try:
        bind_pose = np.linalg.inv(inverse_bind)
    except np.linalg.LinAlgError:
        return np.eye(4)
    bound = np.finfo(np.float32).max / 16
    if not np.all(np.isfinite(bind_pose)) or np.any(np.abs(bind_pose) > bound):
        return np.eye(4)
    rest = _rigid_part(bind_pose)
    # Leave ample storage headroom for edit-bone rounding and avoid relying on large cancelling products.
    with np.errstate(over="ignore", invalid="ignore"):
        extent = np.abs(inverse_bind) @ np.abs(rest)
    if not np.all(np.isfinite(rest)) or np.any(np.abs(rest) > bound) or np.any(extent > bound):
        return np.eye(4)
    return rest


def _animation_skin_helper(inverse_bind, stored_rest):
    """Form H=IB*R from the actual stored bone rest, so the armature's P*inverse(R) retains J*IB algebraically."""
    helper = inverse_bind @ stored_rest
    if not np.all(np.isfinite(helper)) or np.any(np.abs(helper) > np.finfo(np.float32).max):
        raise PackageError("An animated bind helper exceeds native Float32 matrix storage.")
    return helper


def _armature_static_number(value, what):
    """Read an exact finite binary64 recipe endpoint or scale without accepting JSON booleans or strings."""
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        raise PackageError("%s must be a finite number." % what)
    try:
        number = float(value)
    except (OverflowError, ValueError):
        raise PackageError("%s must be a finite number." % what) from None
    if not math.isfinite(number):
        raise PackageError("%s must be a finite number." % what)
    return number


def _armature_static_palette(bounds, low_name, high_name, count):
    """Validate every exact affine endpoint and nonempty Float32 image before any scene data is changed."""
    lows, highs = bounds.get(low_name), bounds.get(high_name)
    if not isinstance(lows, list) or not isinstance(highs, list) or len(lows) != count or len(highs) != count:
        raise PackageError("Static armature bounds require complete original-joint palettes.")
    maximum = float(np.finfo(np.float32).max)
    for minimum, maximum_values in zip(lows, highs):
        if not isinstance(minimum, list) or not isinstance(maximum_values, list) or len(minimum) != 16 or len(maximum_values) != 16:
            raise PackageError("Every static armature matrix bound requires sixteen endpoints.")
        for lane, (low, high) in enumerate(zip(minimum, maximum_values)):
            low = _armature_static_number(low, "static armature minimum")
            high = _armature_static_number(high, "static armature maximum")
            if low > high or low < -maximum or high > maximum:
                raise PackageError("Static armature endpoints must be ordered inside finite Float32 storage.")
            if lane % 4 == 3 and (low != (1.0 if lane == 15 else 0.0) or high != low):
                raise PackageError("Static armature bounds require an exact affine border.")
            first, last = np.float32(low), np.float32(high)
            if float(first) < low:
                first = np.nextafter(first, np.float32(math.inf))
            if float(last) > high:
                last = np.nextafter(last, np.float32(-math.inf))
            if first > last:
                raise PackageError("A static armature lane %d contains no stored Float32 value: "
                                   "[%.17g, %.17g], stored [%.17g, %.17g]." %
                                   (lane, low, high, float(first), float(last)))


def _armature_static_channel(values, what="evaluated rest channel"):
    """Require every full runtime lane as exact finite Float32, without assuming an affine border."""
    if not isinstance(values, list) or len(values) != 16:
        raise PackageError("%s requires sixteen exact Float32 matrix values." % what)
    result = []
    maximum = float(np.finfo(np.float32).max)
    for lane, value in enumerate(values):
        value = _armature_static_number(value, what)
        if abs(value) > maximum or float(np.float32(value)) != value:
            raise PackageError("%s requires exact Float32 storage." % what)
        result.append(value)
    return result


def _armature_static_root(values, what="evaluated output root"):
    """Require sixteen exact finite Float32 affine lanes without rounding a claimed measurement."""
    result = _armature_static_channel(values, what)
    if any(value != (1.0 if lane == 15 else 0.0) for lane, value in enumerate(result) if lane % 4 == 3):
        raise PackageError("%s must be affine." % what)
    return result


def _verify_armature_evaluated_root(manifest, matrix):
    """Check the actual evaluated production root before any hierarchy can use its measured lanes."""
    skins = manifest.get("skins")
    if not isinstance(skins, list) or not skins or not isinstance(skins[0], dict):
        raise PackageError("A measured output root requires complete guarded skins.")
    bounds = skins[0].get("staticBounds")
    if not isinstance(bounds, dict):
        raise PackageError("A measured output root requires static armature bounds.")
    expected = _armature_static_root(bounds.get("evaluatedRoot"))
    if len(matrix) != 4 or any(len(row) != 4 for row in matrix):
        raise PackageError("An actual evaluated output root requires sixteen stored components.")
    actual = _armature_static_root([float(matrix[lane % 4][lane // 4]) for lane in range(16)])
    if np.asarray(actual, dtype="<f4").tobytes() != np.asarray(expected, dtype="<f4").tobytes():
        raise PackageError("The actual evaluated output root differs from its exact static measurement.")


def _armature_static_bounds(manifest, skin_index, skin):
    """Admit guarded static factors and measured roots without changing historical unguarded skin construction."""
    bounds = skin.get("staticBounds")
    if bounds is None:
        if _construction_version(manifest) in (14, 15, 16, 17):
            raise PackageError("Package versions 14 through 17 require complete static armature bounds for every skin.")
        return None
    if _construction_version(manifest) not in (14, 15, 16, 17):
        raise PackageError("Static armature bounds require package version 14, 15, 16 or 17.")
    if not isinstance(bounds, dict) or _evaluation_version(manifest) != 4:
        raise PackageError("Static armature bounds require an evaluation-version-four skin.")
    skins, nodes = manifest.get("skins"), manifest.get("nodes")
    if (isinstance(skin_index, bool) or not isinstance(skin_index, int) or not isinstance(skins, list)
            or not 0 <= skin_index < len(skins) or skins[skin_index] is not skin or not isinstance(nodes, list)):
        raise PackageError("Static armature bounds require their exact original skin and node domain.")
    claimed_index = bounds.get("skinIndex")
    if isinstance(claimed_index, bool) or not isinstance(claimed_index, int) or claimed_index != skin_index:
        raise PackageError("Static armature bounds name a different original skin.")
    root = manifest.get("root")
    if not isinstance(root, dict):
        raise PackageError("Static armature bounds require the exact package output scale.")
    scale = _armature_static_number(bounds.get("optionScale"), "static armature optionScale")
    output_scale = _armature_static_number(root.get("optionScale"), "root optionScale")
    if scale <= 0 or scale != output_scale:
        raise PackageError("Static armature bounds name a different package output scale.")
    joints, claimed = skin.get("joints"), bounds.get("jointNodeIndices")
    if (not isinstance(joints, list) or not 1 <= len(joints) <= 65_536
            or not isinstance(claimed, list) or len(claimed) != len(joints)):
        raise PackageError("Static armature bounds require one through 65,536 original joints.")
    seen = set()
    for joint, expected in zip(joints, claimed):
        if (isinstance(joint, bool) or not isinstance(joint, int) or not 0 <= joint < len(nodes)
                or isinstance(expected, bool) or not isinstance(expected, int) or joint != expected or joint in seen):
            raise PackageError("Static armature bounds must match unique present original joint nodes in order.")
        seen.add(joint)
    _armature_static_palette(bounds, "restMinimum", "restMaximum", len(joints))
    _armature_static_palette(bounds, "helperMinimum", "helperMaximum", len(joints))
    if _construction_version(manifest) in (16, 17):
        _armature_static_root(bounds.get("evaluatedRoot"))
    elif "evaluatedRoot" in bounds:
        raise PackageError("An evaluated output root requires package version 16 or 17.")
    if _construction_version(manifest) == 17:
        channels = bounds.get("restChannels")
        if not isinstance(channels, list) or len(channels) != len(joints):
            raise PackageError("Measured rest channels require the complete original-joint palette.")
        for channel in channels:
            _armature_static_channel(channel)
    elif "restChannels" in bounds:
        raise PackageError("Measured rest channels require package version 17.")
    return bounds


def _verify_armature_rest_channels(ctx):
    """Check exact evaluated REST channels before actions exist; never substitute a clip's first frame."""
    if _construction_version(ctx.manifest) != 17:
        return
    skins = ctx.manifest.get("skins") or []
    if len(ctx.armatures) != len(skins):
        raise PackageError("Measured rest channels require every original armature.")
    bpy.context.view_layer.update()
    graph = bpy.context.evaluated_depsgraph_get()
    for skin_index, skin in enumerate(skins):
        bounds = _armature_static_bounds(ctx.manifest, skin_index, skin)
        if skin_index not in ctx.armatures:
            raise PackageError("Measured rest channels name an absent original armature.")
        obj, names = ctx.armatures[skin_index]
        if len(names) != len(skin["joints"]):
            raise PackageError("Measured rest channels require the original joint order.")
        evaluated = obj.evaluated_get(graph)
        for joint_index, name in enumerate(names):
            matrix = evaluated.pose.bones[name].matrix_channel
            if len(matrix) != 4 or any(len(row) != 4 for row in matrix):
                raise PackageError("An evaluated rest channel requires sixteen stored components.")
            actual = _armature_static_channel([float(matrix[lane % 4][lane // 4]) for lane in range(16)])
            expected = bounds["restChannels"][joint_index]
            if np.asarray(actual, dtype="<f4").tobytes() != np.asarray(expected, dtype="<f4").tobytes():
                raise PackageError("Evaluated rest channel differs from its exact static measurement "
                                   "for skin %d joint %d." % (skin_index, joint_index))


def _armature_static_manifest(manifest):
    """Require a bounded nonempty complete skin declaration, with no optional guard under an older protocol."""
    skins = manifest.get("skins")
    if _construction_version(manifest) in (14, 15, 16, 17):
        if (not isinstance(skins, list) or not 1 <= len(skins) <= 65_536
                or any(not isinstance(skin, dict) for skin in skins)):
            raise PackageError("Package versions 14 through 17 require one through 65,536 complete guarded skins.")
        if _evaluation_version(manifest) != 4:
            raise PackageError("Package versions 14 through 17 require evaluationVersion 4.")
    root_bits = None
    for skin_index, skin in enumerate(skins or []):
        bounds = _armature_static_bounds(manifest, skin_index, skin)
        if _construction_version(manifest) in (16, 17):
            bits = np.asarray(bounds["evaluatedRoot"], dtype="<f4").tobytes()
            if root_bits is not None and root_bits != bits:
                raise PackageError("Every skin must retain the identical exact evaluated output root.")
            root_bits = bits


def _verify_armature_static_matrix(bounds, joint_index, matrix, helper):
    """Check the complete actual stored static value; these bounds are not sampled animation evidence."""
    prefix = "helper" if helper else "rest"
    minimum, maximum = bounds[prefix + "Minimum"][joint_index], bounds[prefix + "Maximum"][joint_index]
    if len(matrix) != 4 or any(len(row) != 4 for row in matrix):
        raise PackageError("An actual static armature matrix must contain sixteen stored components.")
    storage_maximum = float(np.finfo(np.float32).max)
    for lane in range(16):
        # Package matrices are row-vector/row-major; Blender exposes column-vector rows.
        value = float(matrix[lane % 4][lane // 4])
        if (not math.isfinite(value) or abs(value) > storage_maximum or float(np.float32(value)) != value
                or value < minimum[lane] or value > maximum[lane]):
            raise PackageError("Skin %d joint %d actual %s component %d (%.17g) exceeds its declared static bound [%.17g, %.17g]." %
                               (bounds["skinIndex"], joint_index, prefix, lane, value, minimum[lane], maximum[lane]))


def _animation_normal_stream(stream, component_type, components, count, what):
    """Require the complete exact new packed-stream schema before any source bytes or scene data are touched."""
    fields = {"path", "componentType", "components", "count", "byteStride", "byteLength"}
    size = 1 if component_type == "UInt8" else 4
    if not isinstance(stream, dict) or set(stream) != fields or stream.get("componentType") != component_type:
        raise PackageError("%s requires an exact %s packed stream declaration." % (what, component_type))
    _stream_path(stream, what)
    for field, expected in (("components", components), ("count", count),
                            ("byteStride", components * size), ("byteLength", count * components * size)):
        if _animation_integer(stream[field], what + " " + field) != expected:
            raise PackageError("%s has an inconsistent packed extent." % what)


def _animation_normal_manifest(manifest):
    """Bind every declared original normal palette to every mesh instance, without inspecting native scene state."""
    version = _construction_version(manifest)
    meshes, nodes, skins = (manifest.get(key) or [] for key in ("meshes", "nodes", "skins"))
    if version not in (15, 16, 17):
        for mesh in meshes:
            if isinstance(mesh, dict):
                for primitive in mesh.get("primitives") or []:
                    if isinstance(primitive, dict) and "normalInfluences" in primitive:
                        raise PackageError("Original normal influences require package version 15, 16 or 17.")
        return []
    if version in (16, 17) and not any(isinstance(primitive, dict) and "normalInfluences" in primitive
                                 for mesh in meshes if isinstance(mesh, dict)
                                 for primitive in mesh.get("primitives") or []):
        return []
    if ((not isinstance(meshes, list) and not getattr(meshes, "_package_rows", False)) or not isinstance(nodes, list) or not isinstance(skins, list)
            or len(meshes) + len(nodes) + len(skins) > ANIMATION_NORMAL_MAXIMUM_VISITS):
        raise PackageError("Original normal transport exceeds its bounded manifest domain.")
    palettes = {}
    for node in nodes:
        if not isinstance(node, dict):
            raise PackageError("Original normal transport requires node objects.")
        if node.get("mesh") is None:
            continue
        mesh_index = _animation_integer(node["mesh"], "normal transport mesh index")
        if mesh_index >= len(meshes):
            raise PackageError("Normal transport references an absent mesh.")
        skin_index = node.get("skin")
        if skin_index is not None:
            skin_index = _animation_integer(skin_index, "normal transport skin index")
            if skin_index >= len(skins) or not isinstance(skins[skin_index], dict):
                raise PackageError("Normal transport references an absent skin.")
        palettes.setdefault(mesh_index, set()).add(skin_index)
    result = []
    visits = len(meshes) + len(nodes) + len(skins)
    for mesh_index, mesh in enumerate(meshes):
        if not isinstance(mesh, dict) or not isinstance(mesh.get("primitives"), list):
            raise PackageError("Original normal transport requires explicit primitive arrays.")
        visits += len(mesh["primitives"])
        if visits > ANIMATION_NORMAL_MAXIMUM_VISITS:
            raise PackageError("Original normal transport exceeds its bounded primitive domain.")
        instances = palettes.get(mesh_index, set())
        for primitive in mesh["primitives"]:
            if not isinstance(primitive, dict):
                raise PackageError("Original normal transport requires primitive objects.")
            vertex_mode = _enum(primitive.get("normalMode"), ("Vertex", "Flat"), "Vertex", "normal mode") == "Vertex"
            declared = "normalInfluences" in primitive
            required = vertex_mode and primitive.get("influences") is not None and any(index is not None for index in instances)
            if required and not declared:
                raise PackageError("Every bound Vertex-normal primitive requires original normal influences in version 15, 16 or 17.")
            if not declared:
                continue
            if not required:
                raise PackageError("Original normal influences require a skinned Vertex-normal instance.")
            source = primitive["normalInfluences"]
            if (not isinstance(source, dict) or not {"influencesPerVertex", "joints", "weights"}.issubset(source)
                    or set(source) - {"influencesPerVertex", "joints", "weights", "granny2FourWeightBytes"}):
                raise PackageError("Original normal influences have an unknown or incomplete declaration.")
            slots = _animation_integer(source["influencesPerVertex"], "original normal slots", 1)
            count = _animation_integer(primitive.get("vertexCount"), "original normal vertex count", 1)
            if slots > 4:
                raise PackageError("Original normal transport supports one through four ordered slots.")
            joint_count = ANIMATION_NORMAL_MAXIMUM_JOINTS
            for skin_index in instances:
                if skin_index is None:
                    continue
                joints = skins[skin_index].get("joints")
                if not isinstance(joints, list) or not 1 <= len(joints) <= ANIMATION_NORMAL_MAXIMUM_JOINTS:
                    raise PackageError("Every normal-transport instance requires one through 1,024 original joints.")
                joint_count = min(joint_count, len(joints))
            morphs = primitive.get("morphs") or []
            if (not isinstance(morphs, list) or any(not isinstance(morph, dict) or
                    morph.get("normalDeltas") is not None or morph.get("absoluteNormals") is not None for morph in morphs)):
                raise PackageError("Original normal transport cannot substitute animated morph normals.")
            faces = primitive.get("faces")
            if faces is not None:
                if not isinstance(faces, dict):
                    raise PackageError("Original normal transport requires a complete face declaration.")
                corners = _animation_integer(faces.get("cornerCount"), "normal transport corner count")
                face_count = _animation_integer(faces.get("faceCount"), "normal transport face count")
                if face_count > corners // 3:
                    raise PackageError("Normal transport faces exceed their complete corner domain.")
                _animation_normal_stream(faces.get("sizes"), "Int32", 1, face_count, "normal transport face sizes")
                _animation_normal_stream(faces.get("corners"), "Int32", 1, corners, "normal transport face corners")
            else:
                corners = _animation_integer(primitive.get("indexCount"), "normal transport index count")
                if corners % 3:
                    raise PackageError("Normal transport triangle indices must contain complete triangles.")
                _animation_normal_stream(primitive.get("indices"), "Int32", 1, corners, "normal transport indices")
            raw = "granny2FourWeightBytes" in source
            if raw and slots != 4:
                raise PackageError("Raw normal weight bytes require exactly four original slots.")
            # Include bounded source reads, retained slot fields, installer copies and both evaluated normal outputs.
            reserved = count * slots * (9 if raw else 8) + corners * (slots * 16 + 40)
            if reserved > ANIMATION_NORMAL_MAXIMUM_BYTES:
                raise PackageError("Original normal transport exceeds its per-primitive 64 MiB allowance.")
            for key, kind, width in (("joints", "Int32", slots), ("weights", "Float32", slots)):
                _animation_normal_stream(source[key], kind, width, count, "original normal " + key)
            _animation_normal_stream(primitive.get("normal"), "Float32", 3, count, "original source normals")
            if raw:
                _animation_normal_stream(source["granny2FourWeightBytes"], "UInt8", 4, count, "original normal weight bytes")
            result.append((primitive, count, slots, joint_count, corners))
    if not result:
        raise PackageError("The original-normal protocol requires at least one original normal-influence declaration.")
    return result


def _animation_normal_read(stream, dtype, count, components):
    """Read a bounded complete batch without scalar coercions or hidden trailing-byte admission."""
    payload = stream.read(count * components * dtype.itemsize)
    if len(payload) != count * components * dtype.itemsize:
        raise PackageError("An original normal-transport stream ended early.")
    return np.frombuffer(payload, dtype=dtype).reshape(count, components)


def _animation_normal_preflight(manifest, package, require_nonzero=False):
    """Verify every original slot, finite normal and topology index before the importer clears any scene data."""
    for primitive, count, slots, joint_count, corners in _animation_normal_manifest(manifest):
        source = primitive["normalInfluences"]
        declarations = [(source["joints"], "Int32", slots), (source["weights"], "Float32", slots),
                        (primitive["normal"], "Float32", 3)]
        if "granny2FourWeightBytes" in source:
            declarations.append((source["granny2FourWeightBytes"], "UInt8", 4))
        with ExitStack() as stack:
            streams = [stack.enter_context(closing(package.open_stream(value, kind, width, count, "original normal transport")))
                       for value, kind, width in declarations]
            for start in range(0, count, 4096):
                length = min(4096, count - start)
                joints = _animation_normal_read(streams[0], np.dtype("<i4"), length, slots)
                weights = _animation_normal_read(streams[1], F32, length, slots)
                normals = _animation_normal_read(streams[2], F32, length, 3)
                if (np.any(joints < 0) or np.any(joints >= joint_count) or not np.all(np.isfinite(weights))
                        or np.any(weights < 0) or np.any(weights > 1) or not np.all(np.isfinite(normals))):
                    raise PackageError("Original normal transport requires finite source values and valid unmerged slots.")
                if require_nonzero and np.any(np.all(normals == 0, axis=1)):
                    raise PackageError("Completed native geometry cannot publish undefined source zero normals.")
                if len(streams) == 4:
                    raw = _animation_normal_read(streams[3], np.dtype("u1"), length, 4)
                    if require_nonzero and np.any(np.all(raw == 0, axis=1)):
                        raise PackageError("Completed native geometry cannot publish all-zero raw normal weights.")
                    scale = float(np.array([0x3b808081], dtype="<u4").view(F32)[0])
                    decoded = (raw.astype(np.float64) * scale).astype(F32)
                    if not np.array_equal(decoded.view("<u4"), weights.view("<u4")):
                        raise PackageError("Original normal weight bytes disagree with their exact Float32 decoding.")
            if any(stream.read(1) for stream in streams):
                raise PackageError("An original normal-transport stream has trailing values.")
        faces = primitive.get("faces")
        if faces is not None:
            total = 0
            with closing(package.open_stream(faces["sizes"], "Int32", 1, faces["faceCount"], "normal face sizes")) as stream:
                for start in range(0, faces["faceCount"], 4096):
                    values = _animation_normal_read(stream, np.dtype("<i4"), min(4096, faces["faceCount"] - start), 1)
                    if np.any(values < 3):
                        raise PackageError("Normal transport faces require at least three corners.")
                    total += int(values.sum(dtype=np.int64))
                if stream.read(1) or total != corners:
                    raise PackageError("Normal transport face sizes disagree with their corner domain.")
        declaration = faces["corners"] if faces is not None else primitive["indices"]
        with closing(package.open_stream(declaration, "Int32", 1, corners, "normal source corners")) as stream:
            for start in range(0, corners, 4096):
                values = _animation_normal_read(stream, np.dtype("<i4"), min(4096, corners - start), 1)
                if np.any(values < 0) or np.any(values >= count):
                    raise PackageError("Normal transport corners reference an absent original vertex.")
            if stream.read(1):
                raise PackageError("Normal transport corner stream has trailing values.")


def _animation_normal_module():
    """Import the sibling by its explicit script directory under Blender --python, without writing bytecode."""
    module = globals().get("_SKIN_NORMALS_MODULE")
    if module is None:
        import importlib.util
        sys.dont_write_bytecode = True
        path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "skin_normals.py")
        spec = importlib.util.spec_from_file_location("_multitool_skin_normals", path)
        if spec is None or spec.loader is None:
            raise PackageError("The sibling native normal-transport module is unavailable.")
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        globals()["_SKIN_NORMALS_MODULE"] = module
    return module


def _animation_normal_write(ctx, mesh, primitive, corners, vertex_count, label):
    """Write original vertex slots in final corner order after reversal/filtering, independently of point welding."""
    module = _animation_normal_module()
    source = primitive["normalInfluences"]
    slots = source["influencesPerVertex"]
    for key, kind, prefix, native_type in (("joints", "Int32", module.JOINT_PREFIX, "INT"),
                                           ("weights", "Float32", module.WEIGHT_PREFIX, "FLOAT")):
        values = ctx.package.read_stream(source[key], kind, slots, vertex_count, label + " original normal " + key)
        values = values.reshape(vertex_count, slots)
        for slot in range(slots):
            name = prefix + str(slot)
            attribute = mesh.attributes.new(name, native_type, "CORNER")
            if attribute.name != name:
                raise PackageError("Blender did not retain the exact original normal-slot attribute name.")
            attribute.data.foreach_set("value", np.ascontiguousarray(values[corners, slot]))


def _animation_normal_install(obj, armature, names, primitive):
    """Read this instance's retained corner fields and append the tested native graph before later modifiers."""
    module = _animation_normal_module()
    slots, corners = primitive["normalInfluences"]["influencesPerVertex"], len(obj.data.loops)
    arrays = []
    for prefix, kind, dtype in ((module.JOINT_PREFIX, "INT", np.dtype("<i4")), (module.WEIGHT_PREFIX, "FLOAT", F32)):
        values = np.empty((corners, slots), dtype=dtype)
        scratch = np.empty(corners, dtype=dtype)
        for slot in range(slots):
            attribute = obj.data.attributes.get(prefix + str(slot))
            if attribute is None or attribute.domain != "CORNER" or attribute.data_type != kind or len(attribute.data) != corners:
                raise PackageError("A normal-transport instance lost its original corner-slot correspondence.")
            attribute.data.foreach_get("value", scratch)
            values[:, slot] = scratch
        arrays.append(values)
    try:
        module.install(obj, armature, names, arrays[0], arrays[1])
    except module.SkinNormalError as error:
        raise PackageError(str(error)) from error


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


def _animation_native_geometry(manifest):
    """Validate complete original-phase evidence before changing any ordinary skin or empty-clip admission rule."""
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
    phases, raw_primitives, binds = set(), set(), set()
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
            if key in phases or row.get("pending") is not False or row.get("reasonCode") != reason:
                raise PackageError("Native geometry phase evidence is duplicated, pending or unqualified.")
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


def _animation_stream(package, declaration, count, what):
    """Read only a prebounded packed scalar stream after checking the zip entry's uncompressed size."""
    if not isinstance(declaration, dict):
        raise PackageError("%s requires a stream manifest." % what)
    for field, expected in (("components", 1), ("count", count), ("byteStride", 4), ("byteLength", count * 4)):
        if _animation_integer(declaration.get(field), what + " " + field) != expected:
            raise PackageError("%s has a mismatched scalar stream extent." % what)
    with closing(package.open_stream(declaration, "Float32", 1, count, what)) as stream:
        payload = stream.read(count * 4)
        if len(payload) != count * 4 or stream.read(1):
            raise PackageError("%s has a mismatched encoded extent." % what)
    result = np.frombuffer(payload, dtype=F32)
    if not np.all(np.isfinite(result)):
        raise PackageError("%s contains nonfinite values." % what)
    return result


def _animation_morph_defaults(manifest, node_index):
    """Resolve exact node overrides or mesh defaults across every primitive of the addressed source node."""
    node = manifest["nodes"][node_index]
    meshes = manifest.get("meshes") or []
    mesh_index = _animation_integer(node.get("mesh"), "animated morph mesh")
    if mesh_index >= len(meshes):
        raise PackageError("An animated morph node references an absent mesh.")
    mesh = meshes[mesh_index]
    primitives = mesh.get("primitives") or []
    counts = [len(primitive.get("morphs") or []) for primitive in primitives]
    if not counts or not counts[0] or any(count != counts[0] for count in counts):
        raise PackageError("An animated morph mesh requires matching targets on every primitive.")
    weights = node.get("morphWeights")
    if weights is None:
        weights = mesh.get("morphWeights")
    if weights is None:
        weights = [0.0] * counts[0]
    if not isinstance(weights, list) or len(weights) != counts[0]:
        raise PackageError("Animated morph rest weights do not match their exact target domain.")
    result = [_animation_number(value, "morph rest weight") for value in weights]
    if any(value < -10 or value > 10 for value in result):
        raise PackageError("Morph rest weights exceed Blender's [-10,10] shape-key domain.")
    return result, len(primitives)


def _animation_coordinates(channel, component):
    """Convert scalar knots to Float32 frame/value coordinates and exact requested free cubic handles."""
    frames = channel["times"].astype(np.float64) * ANIMATION_FPS
    cubic = channel["interpolation"] == "CubicSpline"
    values = channel["values"].reshape((len(frames), 3 if cubic else 1, channel["width"]))
    scalar = values[:, 1 if cubic else 0, component].astype(np.float64)
    points = np.column_stack((frames, scalar)).astype(F32)
    if not np.all(np.isfinite(points)) or not np.array_equal(points[:, 0].astype(np.float64), frames):
        raise PackageError("Animation keys cannot retain their exact power-of-two Float32 frame times.")
    if not cubic:
        return points, None, None
    segments = channel.get("segmentInterpolations")
    active = (np.arange(len(frames) - 1) if segments is None else
              np.flatnonzero(np.fromiter((mode == "CubicSpline" for mode in segments), dtype=bool)))
    if not len(active):
        return points, None, None
    left = points.astype(np.float64)
    right = points.astype(np.float64)
    after = active + 1
    delta = (frames[after] - frames[active]) / 3.0
    left[after, 0] -= delta
    right[active, 0] += delta
    left[after, 1] -= delta * (values[after, 0, component].astype(np.float64) / ANIMATION_FPS)
    right[active, 1] += delta * (values[active, 2, component].astype(np.float64) / ANIMATION_FPS)
    with np.errstate(over="ignore", invalid="ignore"):
        rounded_left, rounded_right = left.astype(F32), right.astype(F32)
    if not np.all(np.isfinite(rounded_left)) or not np.all(np.isfinite(rounded_right)):
        raise PackageError("Cubic animation handles exceed Blender Float32 representation.")
    if (np.any(rounded_right[active, 0] <= points[active, 0]) or np.any(rounded_right[active, 0] >= points[after, 0])
            or np.any(rounded_left[after, 0] <= points[active, 0]) or np.any(rounded_left[after, 0] >= points[after, 0])):
        raise PackageError("Cubic animation handle times collapse at Float32 precision.")
    # The writer (BlendAnimationNativeOrdinates) writes a zero derivative, with a native-ordinates fidelity row, wherever
    # the Float32 handle ordinate rounds onto its key; a package still carrying such a derivative broke that contract and
    # is refused rather than silently approximated. The predicate is the C# validator's own (derivative != 0 and the
    # Float32 handle equals the key), so both sides refuse the identical set. That equality rests on ANIMATION_FPS being a
    # power of two: frames = seconds * 32 and delta * (derivative / 32) then round exactly as C#'s
    # derivative * ((t1 - t0) / 3) does, bit for bit. A frame rate that is not a power of two would desynchronize them.
    if (np.any((values[after, 0, component] != 0) & (rounded_left[after, 1] == points[after, 1]))
            or np.any((values[active, 2, component] != 0) & (rounded_right[active, 1] == points[active, 1]))):
        raise PackageError("A nonzero cubic derivative whose Float32 handle rounds onto its key was not zeroed and "
                           "reported by the writer.")
    return points, rounded_left, rounded_right


def _animation_polynomial_rotation(channel):
    """Check destination conditioning from rounded native controls; source/angular admission belongs to the package writer.

    BlendAnimationQuaternionDomain.RequirePolynomial repeats this proof operation for operation in C#; keep them in step
    (BlendQuaternionSignContinuityTests reads this file's budget, depth and messages).
    """
    coordinates = [_animation_coordinates(channel, component) for component in range(4)]
    points = np.column_stack([item[0][:, 1] for item in coordinates]).astype(np.float64)
    squared = np.sum(points * points, axis=1)
    if np.any(squared < 1 / 64) or np.any(squared > 64):
        raise PackageError("Polynomial quaternion knots exceed the native amplitude domain [1/8,8].")
    segments = channel.get("segmentInterpolations")
    work = 0
    for key in range(len(points) - 1):
        mode = segments[key] if segments is not None else channel["interpolation"]
        if mode == "Step":
            continue
        if mode == "CubicSpline":
            controls = np.stack((points[key], [item[2][key, 1] for item in coordinates],
                                 [item[1][key + 1, 1] for item in coordinates], points[key + 1]))
        else:
            controls = np.stack((points[key], points[key + 1]))
        pending = [(controls, controls, 0)]
        while pending:
            lower, upper, depth = pending.pop()
            work += 1
            if work > ANIMATION_MAXIMUM_QUATERNION_PROOF_NODES:
                raise PackageError("Polynomial quaternion conditioning exceeds its bounded proof work.")
            minimum, maximum = lower.min(axis=0), upper.max(axis=0)
            nearest = np.where(minimum > 0, minimum, np.where(maximum < 0, -maximum, 0))
            farthest = np.maximum(np.abs(minimum), np.abs(maximum))
            low_squared, high_squared = 0.0, 0.0
            for low, high in zip(nearest, farthest, strict=True):
                low_squared = np.nextafter(low_squared + np.nextafter(low * low, -np.inf), -np.inf)
                high_squared = np.nextafter(high_squared + np.nextafter(high * high, np.inf), np.inf)
            if low_squared >= 1 / 64 and high_squared <= 64:
                continue
            if depth >= ANIMATION_MAXIMUM_QUATERNION_PROOF_DEPTH:
                raise PackageError("Polynomial quaternion conditioning cannot retain the native amplitude domain.")
            count = len(lower)
            left_lower, left_upper = np.empty_like(lower), np.empty_like(upper)
            right_lower, right_upper = np.empty_like(lower), np.empty_like(upper)
            lo, hi = lower.copy(), upper.copy()
            left_lower[0], left_upper[0] = lo[0], hi[0]
            right_lower[-1], right_upper[-1] = lo[-1], hi[-1]
            for level in range(1, count):
                lo = np.nextafter(np.nextafter(lo[:-1] + lo[1:], -np.inf) / 2, -np.inf)
                hi = np.nextafter(np.nextafter(hi[:-1] + hi[1:], np.inf) / 2, np.inf)
                left_lower[level], left_upper[level] = lo[0], hi[0]
                right_lower[-1 - level], right_upper[-1 - level] = lo[-1], hi[-1]
            pending.append((right_lower, right_upper, depth + 1))
            pending.append((left_lower, left_upper, depth + 1))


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


def _animation_material_default(entry, kind, layer):
    """The same authored-source-first rest factors and identity UV fallback as ScenePropertyPoseState."""
    source = entry.get("source") or {}
    if kind in ANIMATION_LAYER_PROPERTIES:
        transform = ((_material_layers(entry)[layer].get("binding") or {}).get("transform") or {})
        if kind == "LayerRotation":
            return (_optional_float(transform.get("rotation"), 0.0),)
        member, fallback = ("offset", (0, 0)) if kind.startswith("LayerOffset") else ("scale", (1, 1))
        return (_vec(transform.get(member), 2, fallback)[0 if kind.endswith("U") else 1],)
    if kind in ("MaterialBaseColor", "MaterialAlpha"):
        value = source.get("baseColor")
        values = _vec(entry.get("baseColor") if value is None else value, 4, (1, 1, 1, 1))
        return values[:3] if kind == "MaterialBaseColor" else (values[3],)
    if kind == "MaterialEmissiveStrength":
        value = source.get("emissiveMultiplier")
        return (_optional_float(entry.get("emissiveStrength") if value is None else value, 1.0),)
    source_member, portable_member, fallback = {
        "MaterialSpecularColor": ("specularColor", "specularColorFactor", (1, 1, 1)),
        "MaterialEmissiveColor": ("emissiveColor", "emissiveFactor", (0, 0, 0))}[kind]
    value = source.get(source_member)
    return _vec(entry.get(portable_member) if value is None else value, 3, fallback)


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


def _animation_hierarchy_bounds(manifest):
    """Require uniquely indexed complete node bounds without selecting a local execution layout."""
    declared = [row for row in manifest.get("fidelity") or []
                if row.get("featureId") == "transform/world-composition"]
    if not declared:
        return False
    # Unsupported plan rows are inspectable metadata, never authority for the new layout.
    if not any(row.get("reasonCode") == "node-world-composition-bounded" for row in declared):
        return False
    nodes = manifest.get("nodes") or []
    if not nodes or any(node.get("worldComposition") not in (None, "Standard", "Granny1Pc53") for node in nodes):
        raise PackageError("A bounded native hierarchy requires known source node policies.")
    rows = {}
    for row in declared:
        target = row.get("target") or {}
        index = target.get("index")
        if target.get("kind") != "Node" or type(index) is not int or not 0 <= index < len(nodes) or index in rows:
            raise PackageError("A bounded native hierarchy requires unique original node identities.")
        maximum, observed = row.get("maximumError"), row.get("observedError")
        if (row.get("pending") or row.get("outcome") != "Approximated"
                or row.get("reasonCode") != "node-world-composition-bounded"
                or row.get("boundsUnit") != "matrix-component"
                or type(maximum) not in (int, float) or not math.isfinite(maximum) or maximum < 0
                or type(observed) not in (int, float) or not math.isfinite(observed) or not 0 <= observed <= maximum):
            raise PackageError("A bounded native hierarchy requires complete finite node bounds.")
        rows[index] = row
    if len(rows) != len(nodes):
        raise PackageError("A bounded native hierarchy requires a report for every original node.")
    for node in nodes:
        if node.get("billboard") is not None or _camera_facing(node):
            raise PackageError("A bounded native hierarchy cannot substitute camera-facing transforms.")
    return True


def _animation_granny2_rest(source):
    """Validate a fixed-size source-only frame without executing or reconstructing its original native arithmetic."""
    fields = {"version", "policy", "execution", "matrixConvention", "scalarEncoding", "components", "precision", "frameBits"}
    if (not isinstance(source, dict) or set(source) != fields or type(source.get("version")) is not int
            or source["version"] != 1 or source.get("policy") != "GRANNY2_2_4_0_10_NATIVE_FRAME"
            or source.get("execution") != "sourceMetadataOnly" or source.get("matrixConvention") != "RowVector"
            or source.get("scalarEncoding") != "Float32Int32Bits" or source.get("precision") not in ("Pc24", "Pc53")
            or type(source.get("components")) is not int or not 0 <= source["components"] <= 7):
        raise PackageError("Raw Granny 2 rest metadata requires its exact source-frame schema and arithmetic declarations.")
    bits = source["frameBits"]
    if (not isinstance(bits, list) or len(bits) != 16 or any(type(value) is not int
            or not -(2 ** 31) <= value < 2 ** 31 or (value & 0x7f800000) == 0x7f800000 for value in bits)):
        raise PackageError("Raw Granny 2 rest metadata requires sixteen unchanged finite Float32 component encodings.")


def _animation_rigid_skin_binding(manifest, index, node):
    """Validate rigid palette provenance against its already lowered direct rest, without changing source metadata."""
    binding = node["rigidSkinBinding"]
    if not isinstance(binding, dict) or set(binding) != {"skinIndex", "jointIndex"}:
        raise PackageError("A rigid skin binding requires exactly its original skinIndex and jointIndex.")
    if (node.get("directMatrix") is not True or node.get("trs") is not None or node.get("skin") is not None
            or node.get("worldComposition") not in (None, "Standard") or "granny2Transform" in node):
        raise PackageError("A rigid skin binding requires an unskinned standard direct-matrix mesh node without TRS or native rest metadata.")
    mesh_index = _animation_integer(node.get("mesh"), "rigid skin binding mesh")
    meshes = manifest.get("meshes")
    if (not isinstance(meshes, list) and not getattr(meshes, "_package_rows", False)) or mesh_index >= len(meshes) or not isinstance(meshes[mesh_index], dict):
        raise PackageError("A rigid skin binding requires its original mesh.")
    skin_index = _animation_integer(binding["skinIndex"], "rigid skin binding skinIndex")
    joint_index = _animation_integer(binding["jointIndex"], "rigid skin binding jointIndex")
    skins = manifest.get("skins")
    if not isinstance(skins, list) or skin_index >= len(skins) or not isinstance(skins[skin_index], dict):
        raise PackageError("A rigid skin binding names an absent original skin.")
    skin = skins[skin_index]
    joints = skin.get("joints")
    if not isinstance(joints, list) or not 1 <= len(joints) <= 65_536 or joint_index >= len(joints):
        raise PackageError("A rigid skin binding names an absent original palette joint.")
    joint_node = _animation_integer(joints[joint_index], "rigid skin binding joint node")
    parent = _animation_integer(node.get("parent"), "rigid skin binding immediate parent")
    if joint_node >= len(manifest["nodes"]) or joint_node == index or parent != joint_node:
        raise PackageError("A rigid skin binding must remain the immediate child of its exact original palette joint.")
    mode = skin.get("bindMode", "InverseBind")
    if mode == "JointLocalIdentity":
        # Retained inverse binds do not participate in this binding mode. Existing palette validation still applies.
        expected = np.eye(4)
    elif mode == "InverseBind":
        binds = skin.get("inverseBinds")
        if not isinstance(binds, list) or len(binds) != len(joints):
            raise PackageError("A rigid skin binding requires the matching original inverse-bind palette.")
        expected = _animation_matrix(binds[joint_index], "rigid skin binding inverse bind")
    else:
        raise PackageError("A rigid skin binding has an unsupported bind interpretation.")
    actual = _animation_matrix(node.get("localMatrix"), "rigid skin binding direct rest")
    if actual.astype(F32).tobytes() != expected.astype(F32).tobytes():
        raise PackageError("A rigid skin binding direct rest must preserve its selected Float32 inverse bind or identity.")


def _animation_native_layout(manifest):
    """Validate explicit original-node matrix selection in versions thirteen through seventeen before scene mutation."""
    nodes = manifest.get("nodes") or []
    explicit = _construction_version(manifest) in (13, 14, 15, 16, 17)
    if not explicit:
        if any("directMatrix" in node or "granny2Transform" in node or "rigidSkinBinding" in node for node in nodes):
            raise PackageError("Explicit node matrix layouts require package version 13 through 17.")
        return frozenset()
    if (_evaluation_version(manifest) != 4 or not isinstance(nodes, list) or not 0 < len(nodes) <= 65_536
            or any(not isinstance(node, dict) for node in nodes)):
        raise PackageError("An explicit native layout requires evaluationVersion 4 and at most 65,536 nodes.")
    fidelity = manifest.get("fidelity") or []
    if (not isinstance(fidelity, list) and not getattr(fidelity, "_package_rows", False)) or len(fidelity) > 65_536 or any(not isinstance(row, dict) for row in fidelity):
        raise PackageError("Explicit native hierarchy evidence exceeds its bounded row domain.")
    if any(not isinstance(row.get("target"), dict) for row in fidelity
           if row.get("featureId") == "transform/world-composition"):
        raise PackageError("Explicit native hierarchy bounds require original node targets.")
    selected = set()
    for index, node in enumerate(nodes):
        if "rigidSkinBinding" in node:
            _animation_rigid_skin_binding(manifest, index, node)
        if "granny2Transform" in node:
            _animation_granny2_rest(node["granny2Transform"])
        if "directMatrix" in node:
            if node["directMatrix"] is not True:
                raise PackageError("A directMatrix declaration must be exactly true or absent.")
            selected.add(index)
        if (node.get("trs") is None or node.get("worldComposition") not in (None, "Standard")
                or "granny2Transform" in node) and index not in selected:
            raise PackageError("Every matrix-only or native-policy node requires an explicit directMatrix declaration.")
    if not selected or not _animation_hierarchy_bounds(manifest):
        raise PackageError("An explicit native layout requires selected nodes and complete hierarchy bounds.")
    visits = len(nodes)
    entries = manifest.get("animations") or []
    if not isinstance(entries, list) or len(entries) > ANIMATION_MAXIMUM_KEYS:
        raise PackageError("Explicit native layout clips exceed their bounded domain.")
    for clip in entries:
        if not isinstance(clip, dict):
            raise PackageError("An animation clip must be an object.")
        channels = clip.get("channels") or []
        if not isinstance(channels, list):
            raise PackageError("Animation channels must be an array.")
        visits += 1 + len(channels)
        if visits > ANIMATION_MAXIMUM_KEYS:
            raise PackageError("Explicit native layout exceeds 1,048,576 node, clip and channel visits.")
        for channel in channels:
            if not isinstance(channel, dict):
                raise PackageError("An animation channel must be an object.")
            prop = channel.get("property")
            if prop not in ("LocalMatrix", "Translation", "Rotation", "Scale", "EulerRotation", "PostTransform"):
                continue
            index = channel.get("node")
            if type(index) is not int or not 0 <= index < len(nodes):
                raise PackageError("A transform channel requires an exact original node index.")
            if "rigidSkinBinding" in nodes[index]:
                raise PackageError("A rigid skin binding cannot execute a transform channel on its bound node.")
            if (prop == "LocalMatrix") != (index in selected):
                raise PackageError("A direct matrix node cannot execute component, Euler or basis channels; every LocalMatrix target must be selected.")
    return frozenset(selected)


def _animation_native_hierarchy(manifest):
    """Preserve the legacy all-node matrix layout; versions thirteen through seventeen choose each node explicitly."""
    if _construction_version(manifest) in (13, 14, 15, 16, 17):
        _animation_native_layout(manifest)
        return False
    if not _animation_hierarchy_bounds(manifest):
        return False
    for clip in manifest.get("animations") or []:
        for channel in clip.get("channels") or []:
            if channel.get("property") in ("Translation", "Rotation", "Scale", "EulerRotation", "PostTransform"):
                raise PackageError("A bounded native hierarchy cannot execute component, Euler or basis transforms.")
    return True


def _static_native_hierarchy(manifest):
    """Admit empty direct-matrix payloads only with explicit source policies and complete bounded node reports."""
    if _construction_version(manifest) in (13, 14, 15, 16, 17):
        return not manifest.get("animations") and bool(_animation_native_layout(manifest))
    if manifest.get("animations") or (_construction_version(manifest) != 12 and manifest.get("animationCount", 0) != 0):
        return False
    nodes = manifest.get("nodes") or []
    if not any(node.get("worldComposition") == "Granny1Pc53" for node in nodes):
        return False
    try:
        return _animation_native_hierarchy(manifest)
    except PackageError:
        return False


def _animation_prepare(manifest, package):
    """Validate all v4 identities, streams, coordinates and budgets before touching any Blender scene data."""
    _animation_sources_validate(manifest)
    direct_nodes = _animation_native_layout(manifest)
    native_geometry, native_raw_primitives = _animation_native_geometry(manifest)
    _animation_normal_preflight(manifest, package, native_geometry)
    if _evaluation_version(manifest) != 4:
        return []
    entries = manifest.get("animations")
    if not entries and _static_native_hierarchy(manifest):
        entries = []
    elif not isinstance(entries, list) or not entries:
        raise PackageError("Version 4 requires nonempty numeric clips.")
    original_count = _animation_integer(manifest.get("animationCount"), "animationCount")
    if original_count < len(entries):
        raise PackageError("Version 4 has more packaged clips than original animation identities.")
    nodes = manifest.get("nodes") or []
    native_hierarchy = _animation_native_hierarchy(manifest)
    _animation_skin_preflight(manifest, package, native_raw_primitives)
    for node_index, node in enumerate(nodes):
        if node.get("trs") is None or native_hierarchy or node_index in direct_nodes:
            _animation_matrix(node.get("localMatrix"), "native matrix node %d" % node_index)
        if (native_hierarchy or node_index in direct_nodes) and node.get("trs") is not None:
            if not isinstance(node["trs"], dict):
                raise PackageError("A bounded native hierarchy has malformed authored TRS metadata.")
            _animation_rest_trs(node["trs"])
        if node.get("morphWeights") is not None:
            _animation_morph_defaults(manifest, node_index)
    clips, identities = [], set()
    global_owners, point_bytes = _animation_owner_reserve(manifest, entries, native_geometry)
    rotation_modes = {}
    presentation = _animation_presentation_qualification(nodes)
    numeric_bytes = 0
    total_keys = 0
    for entry in entries:
        if not isinstance(entry, dict):
            raise PackageError("An animation clip must be an object.")
        source_index = _animation_integer(entry.get("sourceIndex"), "animation sourceIndex")
        if source_index in identities or source_index >= original_count:
            raise PackageError("Animation source indices must be unique and within the original clip domain.")
        identities.add(source_index)
        duration = _animation_number(entry.get("durationSeconds"), "animation durationSeconds")
        if duration < 0 or duration * ANIMATION_FPS > ANIMATION_MAXIMUM_FRAME:
            raise PackageError("Animation duration exceeds Blender's source-frame domain.")
        declared = _animation_declared_channels(entry, native_geometry)
        channels, targets = [], set()
        transform_properties = {}
        for raw in declared:
            if not isinstance(raw, dict):
                raise PackageError("An animation channel must be an object.")
            node_index, property_target = _animation_channel_target(manifest, raw)
            property_name = raw.get("property")
            if property_name in ("EulerRotation", "Rotation"):
                previous = rotation_modes.setdefault(node_index, property_name)
                if previous != property_name:
                    raise PackageError("An object cannot mix Euler and quaternion rotation modes across native clips.")
            if property_target is None and property_name != "MorphWeights":
                trs = nodes[node_index].get("trs")
                if not isinstance(trs, dict) and property_name != "LocalMatrix":
                    raise PackageError("Animated transform nodes require retained authored TRS; matrix decomposition is not animation lowering.")
                if isinstance(trs, dict):
                    _animation_rest_trs(trs)
                properties = transform_properties.setdefault(node_index, set())
                if properties and (property_name == "LocalMatrix" or "LocalMatrix" in properties):
                    raise PackageError("A clip cannot combine a complete local matrix with other transform channels on one node.")
                properties.add(property_name)
            source_domain = raw.get("sourceDomain")
            if not isinstance(source_domain, str) or not source_domain:
                raise PackageError("An animation channel requires its original source domain.")
            _animation_integer(raw.get("sourceTrack"), "animation sourceTrack")
            width = _animation_integer(raw.get("width"), "animation width", 1)
            offset = _animation_integer(raw.get("componentOffset"), "animation componentOffset")
            fanout = 1
            if property_name in ("Translation", "Scale"):
                valid_shape = width == 3 and offset == 0
            elif property_name == "EulerRotation":
                valid_shape = width == 1 and offset < 3
            elif property_name == "Rotation":
                valid_shape = width == 4 and offset == 0
            elif property_name in ("LocalMatrix", "PostTransform"):
                valid_shape = width == 16 and offset == 0
            elif property_name == "MorphWeights":
                defaults, fanout = global_owners[node_index, True]
                valid_shape = offset + width <= len(defaults) and (width == 1 or offset == 0 and width == len(defaults))
            elif property_target is not None:
                valid_shape = width == (3 if property_name in ANIMATION_COLOR_PROPERTIES else 1) and offset == 0
                if property_name != "NodeVisibility":
                    fanout = global_owners["material", property_target[1]][1]
            else:
                raise PackageError("The numeric animation property %r is unsupported." % property_name)
            if not valid_shape:
                raise PackageError("A numeric channel has an incompatible component domain.")
            interpolation = raw.get("interpolation")
            if interpolation not in ("Step", "Linear", "CubicSpline"):
                raise PackageError("Numeric animation requires derived STEP, LINEAR or CUBICSPLINE keys.")
            rotation_curve = raw.get("rotationCurve")
            if rotation_curve is not None and (property_name != "Rotation" or rotation_curve != "ComponentPolynomial"):
                raise PackageError("Only quaternion channels may declare raw ComponentPolynomial interpolation.")
            if property_name == "Rotation" and interpolation == "CubicSpline" and rotation_curve is None:
                raise PackageError("Native quaternion channels require certified component LINEAR or STEP keys.")
            times_manifest = raw.get("times")
            if not isinstance(times_manifest, dict):
                raise PackageError("An animation channel requires a times stream.")
            count = _animation_integer(times_manifest.get("count"), "animation key count", 1)
            segments = raw.get("segmentInterpolations")
            if segments is not None:
                if (not isinstance(segments, list) or len(segments) != count - 1
                        or any(mode not in ("Step", "Linear", "CubicSpline") for mode in segments)
                        or interpolation != "CubicSpline" and "CubicSpline" in segments):
                    raise PackageError("Animation segment policies must match the key intervals and encoded tangent layout.")
            if property_name == "NodeVisibility" and (interpolation != "Step"
                    or segments is not None and any(mode != "Step" for mode in segments)):
                raise PackageError("Node visibility requires exact binary STEP keys.")
            total_keys += count
            if total_keys > ANIMATION_MAXIMUM_KEYS:
                raise PackageError("The complete animation payload exceeds its bounded key count.")
            value_count = count * width * (3 if interpolation == "CubicSpline" else 1)
            numeric_bytes += (count + value_count + (len(segments) if segments is not None else 0)) * 4
            point_bytes += count * width * fanout * 80
            if numeric_bytes + point_bytes > ANIMATION_MAXIMUM_BYTES:
                raise PackageError("Animation preparation and expanded FCurves exceed 128 MiB.")
            times = _animation_stream(package, times_manifest, count, "animation times")
            values = _animation_stream(package, raw.get("values"), value_count, "animation values")
            if times[0] < 0 or times[-1] > duration or np.any(times[1:] <= times[:-1]):
                raise PackageError("Unclocked animation times must increase within the declared nonnegative clip duration.")
            if property_name == "NodeVisibility" and np.any((values != 0) & (values != 1)):
                raise PackageError("Node visibility values must be exactly zero or one.")
            if property_name == "Rotation" and rotation_curve is None:
                rotations = values.reshape(count, 4).astype(np.float64)
                # Amplitudes are intentional: normalizing each endpoint changes normalized linear interpolation.
                # BlendAnimationQuaternionDomain.RequireOrdinary repeats these two checks in C#; keep them in step.
                norms_squared = np.sum(rotations * rotations, axis=1)
                if np.any(norms_squared < 1 / 64) or np.any(norms_squared > 64):
                    raise PackageError("Native quaternion knots exceed the safe packaged amplitude range [1/8,8].")
                linear = (np.full(count - 1, interpolation == "Linear") if segments is None else
                          np.fromiter((mode == "Linear" for mode in segments), dtype=bool))
                if np.any(linear & (np.sum(rotations[:-1] * rotations[1:], axis=1) < 0)):
                    raise PackageError("Native quaternion LINEAR intervals must retain their certified nonnegative hemisphere.")
            if property_name in ("LocalMatrix", "PostTransform"):
                cubic = interpolation == "CubicSpline"
                matrices = values.reshape(count, 3 if cubic else 1, 16)
                if np.any(matrices[:, 1 if cubic else 0, (3, 7, 11, 15)] != (0, 0, 0, 1)):
                    raise PackageError("Native matrix keys must remain affine in source row-major order.")
                if cubic and (np.any(matrices[:, 0, (3, 7, 11, 15)] != 0)
                              or np.any(matrices[:, 2, (3, 7, 11, 15)] != 0)):
                    raise PackageError("Native matrix derivatives cannot animate perspective components.")
                if property_name == "PostTransform" and (interpolation != "Step"
                        or segments is not None and any(mode != "Step" for mode in segments)
                        or np.any(matrices != matrices[0])):
                    raise PackageError("A source post-transform basis must be a constant STEP matrix.")
            if property_target is None:
                _animation_presentation_check(presentation, nodes, node_index, property_name, values, interpolation)
            channel = {"source": raw, "node": node_index, "property": property_name, "width": width,
                       "offset": offset, "interpolation": interpolation, "segmentInterpolations": segments,
                       "times": times, "values": values, "target": property_target}
            if rotation_curve == "ComponentPolynomial":
                _animation_polynomial_rotation(channel)
            for component in range(width):
                target = (property_target if property_target is not None else (node_index, property_name), offset + component)
                if target in targets:
                    raise PackageError("A clip repeats an exact numeric target component.")
                targets.add(target)
                coordinates = _animation_coordinates(channel, component)
                if property_name == "MorphWeights" and any(
                        array is not None and (np.any(array[:, 1] < -10) or np.any(array[:, 1] > 10))
                        for array in coordinates):
                    raise PackageError("Morph animation control values exceed Blender's [-10,10] shape-key domain.")
            channels.append(channel)
        clips.append({"source": entry, "sourceIndex": source_index, "duration": duration, "channels": channels})
    return clips


def _animation_fcurve(container, path, index, channel, component):
    """Write one native scalar FCurve with held extrapolation and free cubic handles in frame units."""
    curve = container.fcurves.new(data_path=path, index=index)
    curve.extrapolation = "CONSTANT"
    points, left, right = _animation_coordinates(channel, component)
    curve.keyframe_points.add(count=len(points))
    curve.keyframe_points.foreach_set("co", points.ravel())
    modes = {"Step": "CONSTANT", "Linear": "LINEAR", "CubicSpline": "BEZIER"}
    segments = channel.get("segmentInterpolations")
    for index, key in enumerate(curve.keyframe_points):
        mode = segments[index] if segments is not None and index < len(segments) else channel["interpolation"]
        key.interpolation = modes[mode]
        if left is not None:
            key.handle_left_type = "FREE"
            key.handle_right_type = "FREE"
    if left is not None:
        curve.keyframe_points.foreach_set("handle_left", left.ravel())
        curve.keyframe_points.foreach_set("handle_right", right.ravel())
    # The admitted times are already strictly sorted and cubic handles are FREE.
    # FCurve.update() deduplicates nearby keys and recalculates handles, erasing
    # adjacent-Float32 boundary pairs and changing their neighboring cubics.
    # Preserve the explicitly supplied coordinates for evaluation and storage.
    return curve


def _animation_parent_inverse_rest(obj):
    """The object's actual static matrix_parent_inverse as the 16 rest components, in the channels' flat order.

    The flat order is the manifest's row-major row-vector order, which is Blender's column-major storage of the
    column-vector matrix (component i is row i % 4, column i // 4). A TRS node's and a camera-facing controller's parent
    inverse is identity and any other v4 matrix node's is its local matrix (a camera-facing parent's pivot or residual
    lives on its pivot empty), so the values match the previous identity / localMatrix rests; keying the stored value
    keeps that true for any structure.
    """
    matrix = obj.matrix_parent_inverse
    return tuple(float(matrix[row][column]) for column in range(4) for row in range(4))


def _animation_rest_curve(container, path, index, value):
    """Restore an unanimated component explicitly so selecting another clip cannot carry forward a prior value."""
    channel = {"times": np.array([0], dtype=F32), "values": np.array([value], dtype=F32),
               "width": 1, "interpolation": "Step"}
    _animation_fcurve(container, path, index, channel, 0)


def _animation_action(owner, id_type, clip, node_index=None, primitive_index=None, material_index=None, variant=None):
    """Create one persistent Blender 5 slotted action for an exact source owner and clip identity."""
    name = ("mt_clip_%04d_material_%04d_%s_%s" % (clip["sourceIndex"], material_index, variant[0], variant[1])
            if material_index is not None else "mt_clip_%04d_node_%04d" % (clip["sourceIndex"], node_index))
    if primitive_index is not None:
        name += "_primitive_%04d" % primitive_index
    action = bpy.data.actions.new(name=_clip_name(name + ":" + str(clip["source"].get("name") or "")))
    action.use_fake_user = True
    slot = action.slots.new(id_type=id_type, name=name)
    layer = action.layers.new(name="Source clip")
    strip = layer.strips.new(type="KEYFRAME")
    container = strip.channelbag(slot, ensure=True)
    action.use_frame_range = True
    action.frame_start = 0
    action.frame_end = max(1.0, clip["duration"] * ANIMATION_FPS)
    _set_prop(action, "mt_animation_index", clip["sourceIndex"])
    _set_prop(action, "mt_node_index", node_index)
    _set_prop(action, "mt_primitive_index", primitive_index)
    _set_prop(action, "mt_material_index", material_index)
    if variant is not None:
        _set_prop(action, "mt_vertex_color_variant", {"domain": variant[0], "storage": variant[1]})
    _set_prop(action, "mt_name", str(clip["source"].get("name") or ""))
    _set_prop(action, "mt_duration_seconds", clip["duration"])
    # The full source declaration is stored once on the scene, indexed by
    # mt_animation_index; duplicating it per node/primitive defeats its budget.
    return action, slot, container


def _animation_stash(owner, action, slot, active):
    """Persist each clip on a muted NLA track; activate only the globally first packaged clip."""
    data = owner.animation_data_create()
    track = data.nla_tracks.new()
    track.name = action.name
    track.mute = True
    strip = track.strips.new(action.name, 0, action)
    strip.action_slot = slot
    strip.action_frame_start = 0
    strip.action_frame_end = action.frame_end
    strip.frame_start = 0
    strip.frame_end = action.frame_end
    strip.extrapolation = "NOTHING"
    strip.blend_type = "REPLACE"
    if active:
        data.action = action
        data.action_slot = slot


def _animation_morph_owners(ctx):
    """Isolate shape-key datablocks before animation and apply exact per-node rest overrides to every primitive."""
    targeted = {channel["node"] for clip in ctx.animations for channel in clip["channels"]
                if channel["property"] == "MorphWeights"}
    result = {}
    for node_index, mesh_index, primitive_index, obj in ctx.primitive_objects:
        if obj.data.shape_keys is None:
            continue
        if node_index not in targeted and ctx.nodes[node_index].entry.get("morphWeights") is None:
            continue
        defaults, _ = _animation_morph_defaults(ctx.manifest, node_index)
        original_key = obj.data.shape_keys
        if obj.data.users > 1:
            obj.data = obj.data.copy()
            if obj.data.shape_keys is original_key:
                raise PackageError("Copying an animated mesh failed to isolate its shape-key datablock.")
        key = obj.data.shape_keys
        if len(key.key_blocks) != len(defaults) + 1:
            raise PackageError("An animated primitive's shape-key indices differ from its source target indices.")
        for index, value in enumerate(defaults):
            block = key.key_blocks[index + 1]
            block.slider_min = min(0.0, value)
            block.slider_max = max(1.0, value)
            block.value = value
        _set_prop(key, "mt_node_index", node_index)
        _set_prop(key, "mt_morph_weights", defaults)
        if node_index in targeted:
            result.setdefault(node_index, []).append((primitive_index, key, defaults))
    return result


def _animation_driver(owner, path, variables, expression):
    """A persistent simple-expression driver: no handlers, Python namespace, timers or playback script."""
    driver = owner.driver_add(path).driver
    driver.type = "SCRIPTED"
    for name, target, data_path in variables:
        variable = driver.variables.new()
        variable.name = name
        variable.type = "SINGLE_PROP"
        variable.targets[0].id = target
        variable.targets[0].data_path = data_path
    driver.expression = expression


def _animation_visibility_rest(entry):
    """Read authored local rest, retaining visible as the backward-compatible omitted default."""
    visible = entry.get("visible", True)
    if not isinstance(visible, bool):
        raise PackageError("Node rest visibility must be a boolean.")
    return 1.0 if visible else 0.0


def _animation_visibility_owners(ctx):
    """Keep local visibility on controllers and propagate an O(nodes) inherited product to geometry only."""
    targeted = {channel["node"] for clip in ctx.animations for channel in clip["channels"]
                if channel["property"] == "NodeVisibility"}
    if not targeted and not any(_animation_visibility_rest(record.entry) == 0 for record in ctx.nodes):
        return targeted
    for record in ctx.nodes:
        record.object["mt_visibility"] = _animation_visibility_rest(record.entry)
        record.object["mt_effective_visibility"] = 1.0
    for record in ctx.nodes:
        variables = [("own", record.object, '["mt_visibility"]')]
        parent = record.entry.get("parent")
        if parent is not None:
            variables.append(("parent", ctx.nodes[int(parent)].object, '["mt_effective_visibility"]'))
        _animation_driver(record.object, '["mt_effective_visibility"]', variables,
                          "own*parent" if parent is not None else "own")
    for node_index, mesh_index, primitive_index, obj in ctx.primitive_objects:
        record = ctx.nodes[node_index]
        if obj is record.object:
            raise PackageError("Animated visibility geometry must be separate from its transform controller.")
        primitive = ctx.manifest["meshes"][mesh_index]["primitives"][primitive_index]
        material_index = primitive.get("material")
        material = {} if material_index is None else ctx.manifest["materials"][int(material_index)]
        never_drawn = (primitive.get("purpose") == "NoDraw" or record.entry.get("role") == "NoDraw"
                       or (material.get("renderState") or {}).get("cull") == "FrontAndBack")
        for path in ("hide_render", "hide_viewport"):
            hidden = bool(getattr(obj, path)) or never_drawn
            _animation_driver(obj, path, [("visible", record.object, '["mt_effective_visibility"]')],
                              "1" if hidden else "visible<0.5")
        _set_prop(obj, "mt_visibility_node_index", node_index)
    return targeted


def _animation_material_actions(ctx, first_clip):
    """Fan out exact source property identities across every material's actual vertex-color variants."""
    for material_index, targets in ctx.property_targets.items():
        for variant in ctx.material_keys[material_index]:
            material = ctx.materials[material_index, variant]
            owner = material.node_tree
            bindings = ctx.property_bindings[material_index, variant]
            missing = targets.difference(bindings)
            if missing:
                raise PackageError("Material %d has no native binding for source properties %s."
                                   % (material_index, sorted(missing)))
            _set_prop(owner, "mt_material_index", material_index)
            _set_prop(owner, "mt_vertex_color_variant", {"domain": variant[0], "storage": variant[1]})
            for clip in ctx.animations:
                channels = [channel for channel in clip["channels"] if channel["target"] is not None
                            and channel["property"] != "NodeVisibility" and channel["target"][1] == material_index]
                action, slot, container = _animation_action(owner, "NODETREE", clip,
                                                             material_index=material_index, variant=variant)
                animated = set()
                for channel in channels:
                    kind, _, layer = channel["target"]
                    destinations = bindings[kind, layer]
                    if len(destinations) != channel["width"]:
                        raise PackageError("A native material binding differs from its original component domain.")
                    for component, (path, index, _) in enumerate(destinations):
                        _animation_fcurve(container, path, index, channel, component)
                        animated.add((path, index))
                rests = []
                for kind, layer in sorted(targets):
                    for component, (path, index, value) in enumerate(bindings[kind, layer]):
                        if (path, index) not in animated:
                            _animation_rest_curve(container, path, index, value)
                            rests.append({"dataPath": path, "component": index, "restValue": value,
                                          "target": {"kind": kind, "index": material_index, "layerIndex": layer},
                                          "sourceComponent": component})
                _set_prop(action, "mt_animation_channels", [channel["source"] for channel in channels])
                _set_prop(action, "mt_animation_rest_components", rests)
                _animation_stash(owner, action, slot, clip["sourceIndex"] == first_clip)


def _make_animations(ctx):
    """Create per-owner native actions after static objects exist, preserving source clip and target identity."""
    visibility_nodes = _animation_visibility_owners(ctx)
    if not ctx.animations:
        return
    scene = bpy.context.scene
    scene.render.fps = ANIMATION_FPS
    scene.render.fps_base = 1.0
    first_clip = ctx.animations[0]["sourceIndex"]
    morph_owners = _animation_morph_owners(ctx)
    euler_nodes = {channel["node"] for clip in ctx.animations for channel in clip["channels"]
                   if channel["property"] == "EulerRotation"}
    object_channels = [channel for clip in ctx.animations for channel in clip["channels"]
                       if channel["target"] is None or channel["property"] == "NodeVisibility"]
    global_owners = dict.fromkeys((channel["node"], channel["property"] == "MorphWeights")
                                 for channel in object_channels)
    # A camera-facing node without authored TRS keeps its decomposed controller; its admitted complete-matrix channels
    # (every key on the rest basis) key only the location, from lanes M41..M43, and keep the ordinary TRS rests.
    location_matrices = {index for index, record in enumerate(ctx.nodes) if _matrix_keys_location(record.entry)}
    rests = {}
    for node_index in {channel["node"] for channel in object_channels
                       if channel["target"] is None and channel["property"] != "MorphWeights"}:
        obj = ctx.nodes[node_index].object
        if node_index in euler_nodes:
            rest_rotation = tuple(obj.rotation_quaternion.to_euler("XYZ"))
            obj.rotation_mode = "XYZ"
            obj.rotation_euler = rest_rotation
            rotation_path = "rotation_euler"
        else:
            rest_rotation = tuple(obj.rotation_quaternion)
            obj.rotation_mode = "QUATERNION"
            rotation_path = "rotation_quaternion"
        rests[node_index] = {"location": tuple(obj.location), "scale": tuple(obj.scale), rotation_path: rest_rotation,
                             "matrix_parent_inverse": _animation_parent_inverse_rest(obj)}
    for node_index in visibility_nodes:
        rests.setdefault(node_index, {})['["mt_visibility"]'] = (_animation_visibility_rest(ctx.nodes[node_index].entry),)
    for clip in ctx.animations:
        groups = {owner: [] for owner in global_owners}
        for channel in clip["channels"]:
            if channel["target"] is not None and channel["property"] != "NodeVisibility":
                continue
            groups.setdefault((channel["node"], channel["property"] == "MorphWeights"), []).append(channel)
        for (node_index, morph), channels in groups.items():
            owners = morph_owners.get(node_index, []) if morph else [(None, ctx.nodes[node_index].object, rests[node_index])]
            if not owners:
                raise PackageError("An animated morph node has no corresponding primitive shape-key owners.")
            for primitive_index, owner, defaults in owners:
                if (not morph and node_index not in location_matrices
                        and any(channel["property"] == "LocalMatrix" for channel in channels)):
                    rotation_path = "rotation_euler" if node_index in euler_nodes else "rotation_quaternion"
                    defaults = {"location": (0, 0, 0), "scale": (1, 1, 1),
                                rotation_path: (0, 0, 0) if node_index in euler_nodes else (1, 0, 0, 0),
                                "matrix_parent_inverse": defaults["matrix_parent_inverse"]}
                    if node_index in visibility_nodes:
                        defaults['["mt_visibility"]'] = (_animation_visibility_rest(ctx.nodes[node_index].entry),)
                action, slot, container = _animation_action(owner, "KEY" if morph else "OBJECT", clip, node_index, primitive_index)
                animated = set()
                for channel in channels:
                    lowered = not morph and channel["property"] == "LocalMatrix" and node_index in location_matrices
                    for component in (12, 13, 14) if lowered else range(channel["width"]):
                        index = channel["offset"] + component
                        if lowered:
                            path, array_index = "location", component - 12
                        elif morph:
                            block = owner.key_blocks[index + 1]
                            path = block.path_from_id("value")
                            point_arrays = _animation_coordinates(channel, component)
                            low = min(float(array[:, 1].min()) for array in point_arrays if array is not None)
                            high = max(float(array[:, 1].max()) for array in point_arrays if array is not None)
                            block.slider_min = min(block.slider_min, low)
                            block.slider_max = max(block.slider_max, high)
                            array_index = 0
                        else:
                            path = {"Translation": "location", "Scale": "scale", "EulerRotation": "rotation_euler",
                                    "Rotation": "rotation_quaternion", "LocalMatrix": "matrix_parent_inverse",
                                    "PostTransform": "matrix_parent_inverse", "NodeVisibility": '["mt_visibility"]'}[channel["property"]]
                            array_index = (1, 2, 3, 0)[component] if channel["property"] == "Rotation" else index
                        _animation_fcurve(container, path, array_index, channel, component)
                        animated.add((path, array_index))
                if morph:
                    remaining = [(owner.key_blocks[index + 1].path_from_id("value"), 0, value)
                                 for index, value in enumerate(defaults)]
                else:
                    remaining = [(path, index, value) for path, vector in defaults.items() for index, value in enumerate(vector)]
                rest_components = []
                for path, index, value in remaining:
                    if (path, index) not in animated:
                        _animation_rest_curve(container, path, index, value)
                        rest_components.append({"dataPath": path, "component": index, "restValue": value})
                _set_prop(action, "mt_animation_channels", [channel["source"] for channel in channels])
                _set_prop(action, "mt_animation_rest_components", rest_components)
                _animation_stash(owner, action, slot, clip["sourceIndex"] == first_clip)
    _animation_material_actions(ctx, first_clip)
    scene.frame_start = 0
    scene.frame_end = max(1, math.ceil(max(clip["duration"] for clip in ctx.animations) * ANIMATION_FPS))
    _set_prop(scene, "mt_animation_fps", ANIMATION_FPS)
    _set_prop(scene, "mt_active_animation_index", first_clip)
    if _construction_version(ctx.manifest) not in (12, 13, 14, 15, 16, 17):
        _set_prop(scene, "mt_animation_sources", [
            {"sourceIndex": clip["sourceIndex"], "name": clip["source"].get("name"),
             "durationSeconds": clip["duration"], "metadata": clip["source"].get("metadata"),
             "extras": clip["source"].get("extras")} for clip in ctx.animations])
    scene.frame_set(0)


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


def _check_manifest(manifest):
    """Gate static/bind-projection/numeric-animation protocols before any scene data is touched."""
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


def _check_source_carrier_budget(package):
    """Admit bounded aggregate source storage before constructing native Blender data or carrier texts."""
    entries = package._zip.infolist()
    names = [entry.filename for entry in entries]
    if len(names) != len(set(names)) or len(names) > SOURCE_CARRIER_MAXIMUM_ENTRIES:
        raise PackageError("Source carrier member identities are duplicate or exceed the 16384-member limit.")
    if any(len(name) > 1024 for name in names):
        raise PackageError("Source carrier member identity exceeds 1024 characters.")
    total = sum(entry.file_size for entry in entries)
    chunks = sum((entry.file_size + SOURCE_CARRIER_CHUNK_BYTES - 1) // SOURCE_CARRIER_CHUNK_BYTES
                 for entry in entries)
    if total > SOURCE_CARRIER_MAXIMUM_BYTES or chunks > SOURCE_CARRIER_MAXIMUM_CHUNKS:
        raise PackageError("Source carrier exceeds 128 MiB of original bytes or 16384 persistent chunks.")
    index_bound = sum(len(json.dumps(name, ensure_ascii=True)) + 180 for name in names) + chunks * 48 + 128
    if index_bound > SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
        raise PackageError("Source carrier index bound exceeds 4 MiB.")
    if package._zip.getinfo("manifest.json").file_size > SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
        raise PackageError("Source carrier manifest exceeds 4 MiB.")


def _retain_source_carrier(ctx):
    """Retain original package members, not reconstructed native geometry, in persistent versioned texts.

    Each text holds at most 64 KiB of original bytes encoded as ASCII base64. The index records exact
    member identity/order, length and digest; the original ModelDocument snapshot supplies all retained
    source values independently of native package projection. No resource gains an invented mesh binding.
    """
    names = ctx.package._zip.namelist()
    entries = []
    for entry_index, path in enumerate(sorted(names)):
        if ctx.package._zip.getinfo(path).is_dir():
            continue
        digest = hashlib.sha256()
        length = 0
        chunks = []
        with ctx.package._zip.open(path, "r") as source:
            while True:
                data = source.read(SOURCE_CARRIER_CHUNK_BYTES)
                if not data:
                    break
                text = bpy.data.texts.new("mt_source_%06d_%06d" % (entry_index, len(chunks)))
                text.use_fake_user = True
                text.write(base64.b64encode(data).decode("ascii"))
                chunks.append(text.name)
                digest.update(data)
                length += len(data)
        entries.append({"path": path, "byteLength": length, "sha256": digest.hexdigest(), "chunks": chunks})
    encoded = json.dumps({"schema": SOURCE_CARRIER_SCHEMA, "entries": entries},
                         ensure_ascii=True, separators=(",", ":"))
    if len(encoded) > SOURCE_CARRIER_MAXIMUM_JSON_BYTES:
        raise PackageError("Source carrier index exceeds 4 MiB.")
    index = bpy.data.texts.new("mt_source_carrier_v1")
    index.use_fake_user = True
    index.write(encoded)
    _set_prop(bpy.context.scene, "mt_source_carrier", index.name)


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


def _snapshot_null_tokens(chunks, references):
    """Validate actual value tokens in one bounded pass, never accepting a null substring inside source text."""
    position = ordinal = remaining = 0
    quoted = escaped = need_delimiter = False
    previous = None
    for chunk in chunks:
        for byte in chunk:
            if ordinal < len(references) and position == references[ordinal][0]:
                if quoted or previous not in (ord("["), ord(":"), ord(",")):
                    raise PackageError("Source snapshot reference is not an unquoted JSON value token.")
                remaining = 4
                ordinal += 1
            if remaining:
                if byte != b"null"[4 - remaining]:
                    raise PackageError("Source snapshot reference is not the exact null token.")
                remaining -= 1
                if remaining == 0:
                    need_delimiter = True
            elif need_delimiter and byte not in b" \t\r\n":
                if byte not in b",]}":
                    raise PackageError("Source snapshot null token lacks its value delimiter.")
                need_delimiter = False
            if quoted:
                if escaped:
                    escaped = False
                elif byte == 92:
                    escaped = True
                elif byte == 34:
                    quoted = False
            elif byte == 34:
                quoted = True
            if not quoted and byte not in b" \t\r\n":
                previous = byte
            position += 1
        yield chunk
    if ordinal != len(references) or remaining or need_delimiter or quoted:
        raise PackageError("Source snapshot structure ended before its declared value tokens.")


def _check_source_snapshot(package, manifest):
    """Admit only an ordinary source dump or a bounded exact replay of its identity-factored values."""
    version, path = manifest.get("sourceSnapshotSchemaVersion"), manifest.get("sourceSnapshotPath")
    if version is None and path is None:
        return
    if (type(version) is not int or version not in (1, 2) or path != "source/model-document.json"
            or path not in package._names):
        raise PackageError("Invalid original ModelDocument snapshot declaration.")
    if version == 1:
        return
    index = package._read_transport_json(path)
    if (not isinstance(index, dict) or set(index) != {"schemaVersion", "encoding", "logicalSchemaVersion",
            "logicalByteLength", "structure", "payloads", "references"}
            or type(index.get("schemaVersion")) is not int or index["schemaVersion"] != 2
            or index.get("encoding") != "image-payload-null-spans/1"
            or type(index.get("logicalSchemaVersion")) is not int or index["logicalSchemaVersion"] != 1
            or type(index.get("logicalByteLength")) is not int
            or not 1 <= index["logicalByteLength"] <= SOURCE_CARRIER_MAXIMUM_BYTES
            or not isinstance(index.get("payloads"), list) or len(index["payloads"]) > SOURCE_CARRIER_MAXIMUM_ENTRIES
            or not isinstance(index.get("references"), list) or len(index["references"]) > SOURCE_CARRIER_MAXIMUM_ENTRIES):
        raise PackageError("Invalid or oversized source snapshot replay index.")
    parts = [index["structure"]] + index["payloads"]
    paths, physical = set(), package._physical_length(path)
    for ordinal, part in enumerate(parts):
        expected = ("source/model-document.structure.bin" if ordinal == 0
                    else "source/model-document.payload-%05d.bin" % (ordinal - 1))
        if (not isinstance(part, dict) or set(part) != {"path", "byteLength", "sha256"}
                or part.get("path") != expected or part["path"] in paths
                or type(part.get("byteLength")) is not int or not 1 <= part["byteLength"] <= SOURCE_CARRIER_MAXIMUM_BYTES
                or package._physical_length(expected) != part["byteLength"]
                or package._zip.getinfo(expected).compress_type != zipfile.ZIP_STORED
                or not isinstance(part.get("sha256"), str) or re.fullmatch(r"[0-9a-f]{64}", part["sha256"]) is None):
            raise PackageError("Source snapshot part identity, length or hash is invalid.")
        paths.add(expected)
        physical += part["byteLength"]
    if physical > SOURCE_CARRIER_MAXIMUM_BYTES:
        raise PackageError("Source snapshot physical parts exceed 128 MiB.")
    structure, payloads, refs = index["structure"], index["payloads"], index["references"]
    end, logical, used = 0, structure["byteLength"], set()
    for ref in refs:
        if (not isinstance(ref, list) or len(ref) != 2 or any(type(value) is not int for value in ref)
                or ref[0] < end or ref[0] > structure["byteLength"] - 4 or not 0 <= ref[1] < len(payloads)):
            raise PackageError("Source snapshot references overlap, cycle or exceed their source bounds.")
        end = ref[0] + 4
        used.add(ref[1])
        logical += payloads[ref[1]]["byteLength"] - 4
        if logical > SOURCE_CARRIER_MAXIMUM_BYTES:
            raise PackageError("Source snapshot logical replay exceeds 128 MiB.")
    if logical != index["logicalByteLength"] or used != set(range(len(payloads))):
        raise PackageError("Source snapshot logical count or payload reference coverage is inconsistent.")
    # All declared work bounds are established before reading/hash work or native construction.
    for part in parts:
        digest, length = hashlib.sha256(), 0
        with package._zip.open(part["path"], "r") as source:
            chunks = iter(lambda: source.read(SOURCE_CARRIER_CHUNK_BYTES), b"")
            if part is structure:
                chunks = _snapshot_null_tokens(chunks, refs)
            for data in chunks:
                length += len(data)
                if length > part["byteLength"]:
                    raise PackageError("Source snapshot part exceeds its declared bytes.")
                digest.update(data)
        if length != part["byteLength"] or digest.hexdigest() != part["sha256"]:
            raise PackageError("Source snapshot part bytes do not match their measured identity.")


def _import(package_path, output_path):
    """Read, check and build the package, then save; returns the summary."""
    package = Package(package_path)
    try:
        _check_source_carrier_budget(package)
        manifest = package.read_manifest()
        _check_manifest(manifest)
        _check_source_snapshot(package, manifest)
        _require_granny_srt_runtime(manifest)
        with tempfile.TemporaryDirectory(prefix="mt-import-", ignore_cleanup_errors=True) as directory:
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
