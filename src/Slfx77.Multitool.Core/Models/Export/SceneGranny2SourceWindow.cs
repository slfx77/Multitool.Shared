// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>One inclusive Float32 output range with monotone source clocks and unchanged native curve selectors.</summary>
/// <remarks>
///     Produced by <see cref="SceneGranny2SourceWindows" />. Adjacent windows meet at successive
///     representable output instants, not at a shared real-valued endpoint. Source endpoints retain playback
///     direction and all intermediate clock stores; their hull can include source times the clocks skip.
///     This is a clock and selector partition, not a certificate of complete source arithmetic or conversion error.
/// </remarks>
public sealed class SceneGranny2SourceWindow
{
    /// <summary>Retains validated output endpoints and their actual, directional source-clock results.</summary>
    /// <param name="outputStartSeconds">First included nonnegative output instant.</param>
    /// <param name="outputStopSeconds">Last included output instant.</param>
    /// <param name="sourceStartSeconds">Actual source time at the first output instant.</param>
    /// <param name="sourceStopSeconds">Actual source time at the last output instant.</param>
    internal SceneGranny2SourceWindow(float outputStartSeconds, float outputStopSeconds,
        float sourceStartSeconds, float sourceStopSeconds)
    {
        OutputStartSeconds = outputStartSeconds;
        OutputStopSeconds = outputStopSeconds;
        SourceStartSeconds = sourceStartSeconds;
        SourceStopSeconds = sourceStopSeconds;
    }

    /// <summary>First included Float32 output instant in seconds.</summary>
    public float OutputStartSeconds { get; }

    /// <summary>Last included Float32 output instant, including the requested terminal instant.</summary>
    public float OutputStopSeconds { get; }

    /// <summary>Actual mapped source time at <see cref="OutputStartSeconds" />.</summary>
    public float SourceStartSeconds { get; }

    /// <summary>Actual mapped source time at <see cref="OutputStopSeconds" />; it may precede the start value.</summary>
    public float SourceStopSeconds { get; }

    /// <summary>Lower source endpoint for existing native frame range calculations.</summary>
    public float SourceMinimumSeconds => Math.Min(SourceStartSeconds, SourceStopSeconds);

    /// <summary>Upper source endpoint for existing native frame range calculations.</summary>
    public float SourceMaximumSeconds => Math.Max(SourceStartSeconds, SourceStopSeconds);
}
