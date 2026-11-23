# Media.Blender provenance

This project is the Blender writer for the shared model document. Its C# and
Python sources are licensed under the repository's 0BSD license
(`SPDX-License-Identifier: 0BSD` on every file). Part of it moves from
NeversoftMultitool commit `83b7ec3d` and is relicensed from MIT to 0BSD by its
author, who is the sole author of every moved line (`git blame --line-porcelain
83b7ec3d` shows one author, `slfx77`, on every line of each donor file listed
below, including all 3,652 lines of `import_package.py`).

## Donor files

Digests are SHA-256 over the donor file's bytes with every line ending
normalized to LF (`git show 83b7ec3d:<path> | tr -d '\r' | sha256sum`).

| Shared file | Donor path (NeversoftMultitool `83b7ec3d`, under `src/NeversoftMultitool/`) | Donor LF-normalized SHA-256 | Moved lines |
| --- | --- | --- | --- |
| `Python/import_model.py` and its `Python/blender_import/` modules | `BlenderExporter/import_package.py` | `5bfb95d7db101610f506949e6c7e6b9f24e87bf36ce861fe3023447a8125ae50` | 1-63 (constants, minus the `_PSX_IMPORT_SCALE` block 55-62), 119-122, 295-318, 377-402, 1388-1500, 1729-1734, 1977-2021, 2155-2176, 2246-2270, 2273-2290, 2513-2523, 2729-2760, 2763-2882, 3186-3192, 3602-3619. Native numeric animation adapts the slot-binding, fake-user/muted-NLA persistence and channelbag patterns from 3260-3276, 3385-3418 and 3516-3535 into strict Blender 5 handling; no donor animation function body is copied verbatim. Pose-basis and other animation ranges remain unmigrated. |
| `Package/BlenderPackageSkinManifest.cs` | `Core/Formats/Mesh/Conversion/BlendBoneManifest.cs` | `7959cb50bb13b70cd07708424e5555fd62eec6cd00a4cc40635b197d533bff66` | 1-13 (the per-joint idea; the joint palette and inverse binds now live on the skin record) |
| `Package/BlenderPackageMeshManifest.cs` | `Core/Formats/Mesh/Conversion/BlendMeshManifest.cs` | `cac0fbed8299a6fb663503b91d447c3ae969ef76d27d4f11971d41361aea725b` | 1-8 |
| `Package/BlenderPackageNodeManifest.cs` | `Core/Formats/Mesh/Conversion/BlendNodeManifest.cs` | `6b942c5235a7909dc3ad472b65062769332b4a7e8dc2deb3666efeaefd695e64` | 1-10 (gains parent, role, billboard and presentation) |
| `Package/BlenderPackageSkinManifest.cs` | `Core/Formats/Mesh/Conversion/BlendSkeletonManifest.cs` | `e24ca2b4ff28fcc966bee9d1032c9e693890b2fc5d94082cc51712aa33ddb6dd` | 1-9 |
| (animation cut) | `Core/Formats/Mesh/Conversion/BlendMorphChannelManifest.cs` | `6bcd5f5022595272d7f0af94d44723a6348830db6b0bd5857c7f7ecbae43806e` | 1-16, reserved for the animation cut; no Shared file carries it yet |

Each moved range was authored by the owner (one author on every listed range
and on all five manifest files) and is relicensed under 0BSD by that author
(the owner's relicensing ruling, R10). The rest of this project is newly
authored Shared code under the same license.

## Scoped review facts

- No 40-character run of the moved Python overlaps the staged `io_thps_scene`
  copies; the PCSX2 citation in the donor lived only in the dead
  `_ps2_modulate_*` helpers (`import_package.py` 405-453), which are not moved.
- No Blender, `io_scene_gltf2` or `io_thps_scene` source text is present. The
  scripts use the `bpy` API only.
- Blender is an external GPL tool. It is never bundled, never linked and never
  started by this project's plan or package steps; only the writer's execution
  step launches an installation the user has selected or that discovery
  located, and the minimum accepted version is 5.0.
- `.blend` output belongs to the user. Nothing in this project claims rights
  over files it asks Blender to save.
- The package written by this project (`manifest.json`, little-endian streams
  and the original image bytes) contains no timestamps, machine identifiers
  or absolute paths.

The Media.Blender project notice rules copy this file into build, publish and
package output. Licensing-document entries for the shared repository are
drafted separately.
