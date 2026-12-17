// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Running totals of one pack folder: where its bytecode came from and what it refused.</summary>
/// <param name="PacksRead">Packs read from the folder and accepted; each is read once, at its inventory's first request.</param>
/// <param name="EntriesServed">Requests answered with a pack's bytecode, from memory after the pack's read.</param>
/// <param name="Failures">
///     Requests that failed with a <see cref="ShaderPackException" />: a missing or rejected pack, or a key the pack
///     lacks.
/// </param>
/// <remarks>Two readings subtract to what a span read and served; nothing here counts native compilations.</remarks>
public readonly record struct ShaderPackFolderStatistics(long PacksRead, long EntriesServed, long Failures);
