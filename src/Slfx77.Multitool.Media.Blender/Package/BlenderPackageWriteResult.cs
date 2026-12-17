// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Records one completed package write: the manifest that was embedded and the file's exact size.</summary>
/// <param name="Manifest">The manifest object serialized into <c>manifest.json</c>, retained for callers and tests.</param>
/// <param name="ZipPath">The normalized absolute path of the written package.</param>
/// <param name="BytesWritten">The package file length after the archive was closed.</param>
/// <param name="EntryCount">The number of archive entries, including the manifest.</param>
public sealed record BlenderPackageWriteResult(
    BlenderPackageManifest Manifest,
    string ZipPath,
    long BytesWritten,
    int EntryCount);
