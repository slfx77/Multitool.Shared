// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Retains an unmodified RenderWare chunk declaration, separate from any game-specific size correction.</summary>
/// <param name="Type">The raw chunk or plugin identifier.</param>
/// <param name="DeclaredSize">The declared payload byte count, excluding the twelve-byte header.</param>
/// <param name="LibraryId">The original packed library/version word.</param>
public readonly record struct RenderWareChunkHeader(uint Type, uint DeclaredSize, uint LibraryId);
