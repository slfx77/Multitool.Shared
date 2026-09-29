// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Original source and byte provenance of an element, without a parser handle or an asset reference.</summary>
/// <param name="SourceIdentity">The reader's exact stable source identity.</param>
/// <param name="ElementIdentity">The original block, record or element identity, or null.</param>
/// <param name="ByteOffset">The decoded-stream offset, or null when unknown.</param>
/// <param name="ByteLength">The decoded-stream extent, or null when unknown.</param>
public sealed record BlenderPackageSourceLocationManifest(
    string SourceIdentity,
    string? ElementIdentity,
    long? ByteOffset,
    long? ByteLength);
