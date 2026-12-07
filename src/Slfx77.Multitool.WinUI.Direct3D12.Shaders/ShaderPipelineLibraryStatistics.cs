// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>A reading of what one device's <see cref="ShaderPipelineLibrary" /> keeps and how often it was reused.</summary>
/// <param name="RootSignatures">Root signatures kept now: every one the library created, until its disposal begins.</param>
/// <param name="Pipelines">Pipelines kept now: every one the library created, until its disposal begins.</param>
/// <param name="RootSignatureHits">Requests answered with a kept root signature since the library was created.</param>
/// <param name="PipelineHits">Requests answered with a kept pipeline since the library was created.</param>
/// <param name="ContentBytes">
///     Bytes of the distinct shader bytecode and serialized root signatures the library keeps copies of, to find
///     objects again by their exact content.
/// </param>
/// <remarks>
///     Nothing is evicted, so the kept counts and bytes grow with the distinct descriptions created on the device and
///     fall to zero only when the library is disposed. Compare two readings taken around an operation to see how many
///     objects it created and how many it reused.
/// </remarks>
public readonly record struct ShaderPipelineLibraryStatistics(
    int RootSignatures,
    int Pipelines,
    long RootSignatureHits,
    long PipelineHits,
    long ContentBytes);
