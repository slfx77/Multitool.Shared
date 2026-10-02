// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains complete original-phase transform maxima for one exact source, layout and output scale.</summary>
/// <remarks>This result is published only after independent rest and every original clip have accepted covering
/// windows. Callback acceptance is not relabeled as a geometry, skinning or production export certificate.</remarks>
internal sealed class BlendNativeHierarchyResult
{
    /// <summary>Takes ownership of a completed private aggregate after every phase and final cancellation check.</summary>
    internal BlendNativeHierarchyResult(ModelDocument source, BlendNativeHierarchyLayout layout, double optionScale,
        int phaseCount, int acceptedWindowCount, double[] errors)
    {
        Source = source;
        Layout = layout;
        OptionScale = optionScale;
        PhaseCount = phaseCount;
        AcceptedWindowCount = acceptedWindowCount;
        MaximumAbsoluteComponentErrors = Array.AsReadOnly(errors);
    }

    /// <summary>The exact unchanged original source document and clip collection.</summary>
    internal ModelDocument Source { get; }

    /// <summary>The exact persistent original-node destination layout used for every comparison.</summary>
    internal BlendNativeHierarchyLayout Layout { get; }

    /// <summary>The exact requested scale shared by every conditional output-root comparison.</summary>
    internal double OptionScale { get; }

    /// <summary>Independent true rest plus every original clip, including absent-track and zero-duration clips.</summary>
    internal int PhaseCount { get; }

    /// <summary>The total accepted covering windows; rejected attempts never contribute to the aggregate.</summary>
    internal int AcceptedWindowCount { get; }

    /// <summary>Immutable output-space absolute matrix-component maxima in complete original-node order.</summary>
    internal IReadOnlyList<double> MaximumAbsoluteComponentErrors { get; }
}
