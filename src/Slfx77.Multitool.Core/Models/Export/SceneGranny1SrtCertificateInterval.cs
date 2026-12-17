// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>An immutable analytic enclosure of all sixteen local-matrix lanes over one stable selector interval.</summary>
public sealed class SceneGranny1SrtCertificateInterval
{
    /// <summary>Retains the private completed lane array only after every operation and cancellation check succeeded.</summary>
    /// <param name="startSeconds">Inclusive source-time start.</param>
    /// <param name="stopSeconds">Inclusive source-time stop.</param>
    /// <param name="components">Sixteen finite lane certificates in Shared row-major matrix order.</param>
    internal SceneGranny1SrtCertificateInterval(float startSeconds, float stopSeconds,
        SceneGranny1SrtCertificateComponent[] components)
    {
        StartSeconds = startSeconds;
        StopSeconds = stopSeconds;
        Components = Array.AsReadOnly(components);
    }

    /// <summary>The inclusive unrounded caller-time start in seconds.</summary>
    public float StartSeconds { get; }

    /// <summary>The inclusive unrounded caller-time stop in seconds.</summary>
    public float StopSeconds { get; }

    /// <summary>Sixteen lanes in M11 through M44 row-major order, including exact affine-border reference constants.</summary>
    public IReadOnlyList<SceneGranny1SrtCertificateComponent> Components { get; }
}
