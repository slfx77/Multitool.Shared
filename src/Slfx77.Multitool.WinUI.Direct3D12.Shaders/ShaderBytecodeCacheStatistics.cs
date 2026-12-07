// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>A reading of the process-wide in-memory bytecode kept by <see cref="ShaderCompiler" />.</summary>
/// <param name="Compilations">Successful native compilations since the process started.</param>
/// <param name="Hits">Requests answered from memory without running the native compiler.</param>
/// <param name="Entries">Compiled programs kept now.</param>
/// <param name="RetainedBytes">Bytecode bytes kept now.</param>
/// <remarks>
///     Counts only grow. Compare two readings taken around an operation to see how many programs it compiled and how many
///     it found in memory; other threads compiling at the same time add to the same counts.
/// </remarks>
public readonly record struct ShaderBytecodeCacheStatistics(long Compilations, long Hits, int Entries, long RetainedBytes);
