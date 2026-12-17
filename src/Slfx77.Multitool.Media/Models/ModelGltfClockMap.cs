// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains glTF clock-map inspection while delegating partitioning and certification to Core.</summary>
internal static class ModelGltfClockMap
{
    /// <summary>The unchanged source/output key-budget refusal used by glTF fidelity classification.</summary>
    internal const string BudgetMessage = SceneClockMap.BudgetMessage;

    /// <summary>The unchanged rounding-work refusal used by glTF fidelity classification.</summary>
    internal const string RoundingBudgetMessage = SceneClockMap.RoundingBudgetMessage;

    /// <summary>The shared heuristic that selects exact held runs before value-sensitive admission.</summary>
    internal const double MaximumIntermediateErrorUlp = SceneClockMap.MaximumIntermediateErrorUlp;

    /// <summary>Whether the authored clock repeats rather than holds.</summary>
    internal static bool Repeats(SceneAnimationClock clock)
    {
        return SceneClockMap.Repeats(clock);
    }

    /// <summary>Returns the output extent of the original clock.</summary>
    internal static double Extent(SceneAnimationClock clock)
    {
        return SceneClockMap.Extent(clock);
    }

    /// <summary>Enumerates the shared certified affine pieces and adapts their immutable descriptors.</summary>
    internal static List<ModelGltfClockPiece> Enumerate(SceneAnimationClock? clip, SceneAnimationClock? track,
        double window,
        int maximumPieces, CancellationToken token, Func<double, double, double, bool>? admitTimeError = null)
    {
        return Adapt(SceneClockMap.Enumerate(clip, track, window, maximumPieces, token, admitTimeError), token);
    }

    /// <summary>Enumerates exact STEP runs using the shared source-key selection and clock-lattice rules.</summary>
    internal static List<ModelGltfClockPiece> EnumerateStep(SceneAnimationClock? clip, SceneAnimationClock? track,
        double window, ModelGltfLoweredCurve curve, int maximumPieces, CancellationToken token)
    {
        return Adapt(SceneClockMap.EnumerateStep(clip, track, window, curve.Core, maximumPieces, token), token);
    }

    /// <summary>Maps a local coordinate into its authored interval with the shared boundary conventions.</summary>
    internal static double Position(SceneAnimationClock clock, double local)
    {
        return SceneClockMap.Position(clock, local);
    }

    /// <summary>Preserves the existing internal piece type without duplicating any clock arithmetic.</summary>
    private static List<ModelGltfClockPiece> Adapt(List<SceneClockPiece> pieces, CancellationToken token)
    {
        var result = new List<ModelGltfClockPiece>(pieces.Count);
        foreach (var piece in pieces)
        {
            token.ThrowIfCancellationRequested();
            result.Add(new ModelGltfClockPiece(piece.OutputStart, piece.OutputStop, piece.SourceStart, piece.SourceStop,
                piece.Slope));
        }

        return result;
    }
}
