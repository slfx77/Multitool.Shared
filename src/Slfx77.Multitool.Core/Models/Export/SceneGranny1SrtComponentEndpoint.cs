// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains one derived endpoint's fixed-size proof data while private adaptive intervals share its identity.</summary>
internal sealed class SceneGranny1SrtComponentEndpoint
{
    /// <summary>Allocates fixed-width private lane arrays after the converter admits this key.</summary>
    /// <param name="time">The finite Float32 source time.</param>
    internal SceneGranny1SrtComponentEndpoint(float time)
    {
        Time = time;
    }

    /// <summary>The exact source key time.</summary>
    internal float Time { get; }

    /// <summary>Sixteen independently stored analytic-reference components in row-major matrix order.</summary>
    internal float[] Values { get; } = new float[16];

    /// <summary>Each stored value's absolute distance bound from its point reference enclosure.</summary>
    internal double[] Storage { get; } = new double[16];

    /// <summary>Each point reference's separate source-runtime rounding bound.</summary>
    internal double[] Runtime { get; } = new double[16];

    /// <summary>Each point's max(1, absolute reference envelope), retained for bridge normalization.</summary>
    internal double[] Scale { get; } = new double[16];

    /// <summary>The completed point precision certificate, assigned before sharing the endpoint.</summary>
    internal SceneGranny1SrtComponentSegment Error { get; set; }
}
