# SPDX-License-Identifier: 0BSD
"""Runtime for the Multitool Blender importer."""

import sys
import bpy

from .contract import MINIMUM_BLENDER, PackageError, _construction_version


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
