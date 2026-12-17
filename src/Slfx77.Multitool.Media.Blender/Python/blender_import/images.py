# SPDX-License-Identifier: 0BSD
"""Images for the Multitool Blender importer."""

import os
import struct
import bpy

from .contract import PackageError
from .package import _stream_path
from .render_state import _compile_blend_state
from .shader_graph import ALPHA_MODES
from .values import _enum, _set_prop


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


def _is_native_dds_cube_strip(path, width, height, face_size):
    """Recognize Blender's vertical strip for a complete single DDS cube."""
    if width != face_size or height != 6 * face_size:
        return False
    with open(path, "rb") as stream:
        header = stream.read(148)
    if len(header) < 128 or header[:4] != b"DDS " or struct.unpack_from("<I", header, 4)[0] != 124:
        return False
    if struct.unpack_from("<II", header, 12) != (face_size, face_size):
        return False
    caps2, = struct.unpack_from("<I", header, 112)
    # The legacy cube flag and all six face flags must be set, without the volume flag.
    if caps2 & 0xFE00 != 0xFE00 or caps2 & 0x200000:
        return False
    if header[84:88] != b"DX10":
        return True
    # The DX10 extension must declare a 2D cube with a single array member.
    if len(header) < 148:
        return False
    dimension, misc, array_size = struct.unpack_from("<III", header, 132)
    return dimension == 3 and bool(misc & 4) and array_size == 1


def _validate_image_buffer(image, entry, index, path):
    """Require a usable bounded RGBA buffer without copying it or claiming numerical fidelity.

    The 32-Mpixel allowance bounds Blender's four float32 lanes to 512 MiB.
    Original and selected descriptors stay distinct; an empty selected descriptor
    never silently borrows the original container's dimensions. A complete DDS
    cube may load as a strip of six faces while its descriptor reports one face.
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
                if (name == "height" and type(declared) is int and declared > 0 and
                        descriptor.get("isCube") is True and entry.get("container") == "dds" and
                        _is_native_dds_cube_strip(path, width, height, declared)):
                    continue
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
        _validate_image_buffer(image, entry, index, path)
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
