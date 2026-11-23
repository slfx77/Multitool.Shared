// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The streams one palette light program reads, in slot order: bound Vertex streams and CPU-read face tables.</summary>
/// <remarks>
///     Int32 Vertex streams bind to input slots 1 and 2 (semantic PALINT0 and PALINT1), the Float32 mesh-frame position
///     stream to slot 3 (PALPOS0); Face and PlacementFace streams are never bound: the route copies them into its arena
///     and the shader indexes them by SV_PrimitiveID. Slots follow the program's input order, first use.
/// </remarks>
internal sealed class ScenePaletteLightInputLayout
{
    /// <summary>The first input slot of the Int32 Vertex streams.</summary>
    internal const int IntegerSlot = 1;

    /// <summary>The input slot of the position stream.</summary>
    internal const int PositionSlot = 3;

    /// <summary>Starts an empty layout.</summary>
    private ScenePaletteLightInputLayout()
    {
    }

    /// <summary>The Int32 Vertex stream names, at most two.</summary>
    internal List<string> IntegerStreams { get; } = [];

    /// <summary>Per Int32 Vertex stream, the components the input layout reads (the largest selected end, 1 to 4).</summary>
    internal List<int> IntegerComponents { get; } = [];

    /// <summary>The Float32 mesh-frame position stream name, or null.</summary>
    internal string? PositionStream { get; private set; }

    /// <summary>The Face stream names.</summary>
    internal List<string> FaceStreams { get; } = [];

    /// <summary>The PlacementFace stream names.</summary>
    internal List<string> PlacementStreams { get; } = [];

    /// <summary>
    ///     The variant key of the vertex shader and input layout: the first Int32 stream's components, plus five times the
    ///     second's, plus 25 for a position stream (0 to 49).
    /// </summary>
    internal int Signature => Components(0) + 5 * Components(1) + (PositionStream is null ? 0 : 25);

    /// <summary>The components read from one Int32 stream slot, zero when absent.</summary>
    /// <param name="stream">The slot, 0 or 1.</param>
    /// <returns>The components.</returns>
    internal int Components(int stream)
    {
        return stream < IntegerComponents.Count ? IntegerComponents[stream] : 0;
    }

    /// <summary>Decodes a signature's components: first stream, second stream and whether a position is bound.</summary>
    /// <param name="signature">The signature.</param>
    /// <returns>The components.</returns>
    internal static (int First, int Second, bool Position) Decode(int signature)
    {
        return (signature % 5, signature / 5 % 5, signature >= 25);
    }

    /// <summary>Collects a program's streams.</summary>
    /// <param name="program">The program.</param>
    /// <returns>The layout.</returns>
    /// <exception cref="NotSupportedException">The program binds more streams than the shader declares.</exception>
    internal static ScenePaletteLightInputLayout Create(ScenePaletteLightProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var layout = new ScenePaletteLightInputLayout();
        var positions = program.Row.Terms.Select(static term => term.Position).OfType<ScenePaletteLightInput>()
            .ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var input in program.Inputs())
        {
            switch (input.Domain)
            {
                case ScenePaletteLightInputDomain.Face:
                    if (!layout.FaceStreams.Contains(input.Name))
                    {
                        layout.FaceStreams.Add(input.Name);
                    }

                    break;
                case ScenePaletteLightInputDomain.PlacementFace:
                    if (!layout.PlacementStreams.Contains(input.Name))
                    {
                        layout.PlacementStreams.Add(input.Name);
                    }

                    break;
                default:
                    if (positions.Contains(input))
                    {
                        if (layout.PositionStream is not null && layout.PositionStream != input.Name)
                        {
                            throw new NotSupportedException("A palette light program binds one position stream.");
                        }

                        layout.PositionStream = input.Name;
                    }
                    else
                    {
                        var slot = layout.IntegerStreams.IndexOf(input.Name);
                        if (slot < 0)
                        {
                            layout.IntegerStreams.Add(input.Name);
                            layout.IntegerComponents.Add(0);
                            slot = layout.IntegerStreams.Count - 1;
                        }

                        layout.IntegerComponents[slot] = Math.Max(layout.IntegerComponents[slot],
                            input.FirstComponent + input.ComponentCount);
                    }

                    break;
            }
        }

        if (layout.IntegerStreams.Count > ScenePaletteLightValidation.MaximumIntegerVertexStreams)
        {
            throw new NotSupportedException("A palette light program binds at most two Int32 Vertex streams.");
        }

        return layout;
    }
}
