// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains independently evaluated original transforms and destination hierarchy errors for one output window.</summary>
/// <param name="Layout">The exact persistent original-node Blender layout.</param>
/// <param name="SourcePose">Complete original source worlds, native frames and palettes, before output conversion.</param>
/// <param name="Hierarchy">Original-node destination comparisons including the conditional evaluated output root.</param>
/// <param name="Output">The exact ideal-source and conditional evaluated-root association used by the same hierarchy.</param>
/// <param name="OptionScale">The unchanged package scale used to establish Output.</param>
/// <remarks>This transform-only result does not certify Blender armature execution, deformation, normals or pixels.</remarks>
internal sealed record BlendNativeHierarchyWindow(
    BlendNativeHierarchyLayout Layout,
    SceneSourcePoseEnclosure SourcePose,
    IReadOnlyList<SceneHierarchyNodeError> Hierarchy,
    SceneHierarchyOutputTransform Output,
    double OptionScale)
{
    private readonly SceneSourcePoseEnclosure _originalMotionSource = SourcePose;
    private SceneGranny2MotionComparison? _motion;
    private bool _motionAttempted;

    /// <summary>
    ///     True only for a singleton whose stored time is absent from at least one original native
    ///     sampling track in this phase. Geometry may reject such a probe early because resampling remains
    ///     possible; accepted geometry still requires complete coverage. This does not promise that another
    ///     sample will repair the bound. Rest and fully sampled points retain complete terminal diagnostics.
    /// </summary>
    internal bool HasAbsentNativeSample { get; init; }

    /// <summary>The exact current phase that can prepare optional same-time matrix motion for this window.</summary>
    internal BlendNativeHierarchyPhase? MotionOwner { get; init; }

    /// <summary>Owns at most one optional motion proof within this query; nothing survives its window or native revision.</summary>
    internal SceneGranny2MotionComparison? TryPrepareMotion(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(SourcePose, _originalMotionSource))
        {
            throw new ArgumentException(
                "A motion window cannot replace its exact source pose, even within the same document.");
        }

        if (MotionOwner is null)
        {
            return null;
        }

        MotionOwner.RequireMotionWindow(this);
        if (_motionAttempted)
        {
            return _motion;
        }

        var result = MotionOwner.TryCreateMotion(this, token);
        token.ThrowIfCancellationRequested();
        _motion = result;
        _motionAttempted = true;
        return result;
    }
}
