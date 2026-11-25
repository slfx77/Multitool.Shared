# SPDX-License-Identifier: 0BSD
"""Runtime for the Multitool Blender importer."""

import sys
import bpy

from .contract import MINIMUM_BLENDER, PackageError, _construction_version
from .runtime_api import _runtime_api_require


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


def _runtime_api_package_routes(manifest):
    """Name the probe routes a package's construction uses, from its declarations alone, before any scene data."""
    routes = ["ordinary"]
    if manifest.get("packageVersion") == 20 or "packageType" in manifest:
        routes.append("directActions")
    else:
        native = _construction_version(manifest) in (16, 17) or any(
            isinstance(node, dict) and (node.get("directMatrix") is True or "granny2Transform" in node
                                        or node.get("worldComposition") not in (None, "Standard"))
            for node in manifest.get("nodes") or [])
        for clip in manifest.get("animations") or []:
            if not isinstance(clip, dict):
                continue  # Structural validation reports malformed animation declarations.
            metadata = clip.get("metadata")
            if not isinstance(metadata, dict):
                continue
            for channel in metadata.get("channels") or []:
                if isinstance(channel, dict) and ("grannySrt" in channel or "granny2Srt" in channel
                                                  or channel.get("interpolation") in ("Granny1Srt", "Granny2Srt")):
                    native = True
        if native:
            routes.append("matrixControllers")
    if any(isinstance(primitive, dict) and isinstance(primitive.get("normalInfluences"), dict)
           for mesh in manifest.get("meshes") or [] if isinstance(mesh, dict)
           for primitive in mesh.get("primitives") or []):
        routes.append("normalTransport")
    if manifest.get("reflectedFaces") is not None:
        routes.append("reflectedFaces")
    return tuple(routes)


def _require_runtime_routes(routes):
    """Refuse before scene data when this Blender is below 5.0 or lacks an API one of the routes uses."""
    return _runtime_api_require(bpy, routes, PackageError)


def _require_runtime_api(manifest):
    """Accept any Blender at or above 5.0 that offers the Blender API this package's routes use.

    Native layouts, raw geometry and typed SRT arithmetic no longer pin one Blender build: their saved files are
    measured by dense sampling in the Blender that wrote them. A missing API is refused here, by name, before any
    scene mutation.
    """
    return _require_runtime_routes(_runtime_api_package_routes(manifest))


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
