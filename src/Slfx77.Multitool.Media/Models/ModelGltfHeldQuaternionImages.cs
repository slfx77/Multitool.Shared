// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Forwards the retained GLB proof entry points to the shared portable numeric kernel.</summary>
internal static class ModelGltfHeldQuaternionImages
{
    /// <summary>Bounds all declared polynomial schedules against the same unchanged exact-real reference.</summary>
    /// <param name="q">Four exact stored XYZW inputs, with no preceding quaternion error.</param>
    /// <param name="errors">Receives sixteen component bounds, or an empty array when the optional proof fails.</param>
    /// <returns>Whether exact Float32 inputs and finite intermediate images were proved.</returns>
    internal static bool TryErrors(IReadOnlyList<B> q, out double[] errors)
    {
        return SceneTrsQuaternionImages.TryErrors(q, out errors);
    }

    /// <summary>Retains actual stored matrix ranges without recentering them on the ideal polynomial.</summary>
    /// <param name="q">Four exact raw Float32 components in XYZW order; callers qualify any sanitation separately.</param>
    /// <param name="images">Receives sixteen actual component ranges, or an empty array on optional-proof failure.</param>
    /// <returns>Whether all supported construction schedules have finite Float32 images.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only an exact singleton equal to a stored Float32 value admits the image proof; approximate equality would discard input error.")]
    internal static bool TryImages(IReadOnlyList<B> q, out B[] images)
    {
        return SceneTrsQuaternionImages.TryImages(q, out images);
    }

    /// <summary>Reuses every polynomial/store schedule for independently certified runtime quaternion intervals.</summary>
    /// <param name="q">Four finite component envelopes after the caller's complete sampling and normalization policy.</param>
    /// <param name="images">Receives actual stored matrix ranges, or an empty array when finite construction is unproved.</param>
    /// <returns>Whether every declared construction schedule remains finite over the supplied component domain.</returns>
    /// <remarks>
    ///     No quaternion normalization or unit-length assumption is introduced. Correlation between
    ///     components may be discarded conservatively; this overload never treats an interval as a held sample.
    /// </remarks>
    internal static bool TryRuntimeImages(IReadOnlyList<B> q, out B[] images)
    {
        return SceneTrsQuaternionImages.TryRuntimeImages(q, out images);
    }

    /// <summary>Uses monotone correctly rounded endpoint conversion for a mandatory stored result.</summary>
    /// <param name="value">Every possible real input including earlier rounding choices.</param>
    /// <returns>Exact widened Float32 endpoints enclosing all stored values.</returns>
    /// <exception cref="NotSupportedException">An input or endpoint image is nonfinite.</exception>
    internal static B Store(B value)
    {
        return SceneTrsQuaternionImages.Store(value);
    }
}
