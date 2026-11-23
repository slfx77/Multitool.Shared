using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>An immutable target-facing camera, explicit orbit pivot and caller-owned navigation limits.</summary>
/// <remarks>
///     The constructor derives orientation with <see cref="CameraPose.LookAt" />; it never accepts an
///     unrelated pose and silently points it elsewhere. Float32 coordinates remain subject to representability.
///     A viewport-specific <see cref="CameraFrame" /> must still be created before rendering.
/// </remarks>
public sealed class CameraNavigationState
{
    /// <summary>Constructs a finite target-facing pose and rejects an initially out-of-bounds camera.</summary>
    /// <param name="eye">Finite eye position in document coordinates.</param>
    /// <param name="pivot">Distinct finite orbit target in the same coordinates.</param>
    /// <param name="upHint">Nonparallel direction selecting the initial camera roll.</param>
    /// <param name="lens">Retained perspective or orthographic lens, including its exact clipping distances.</param>
    /// <param name="limits">Explicit inclusive distance and orthographic-height bounds.</param>
    /// <exception cref="ArgumentNullException">The lens or limits are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The pose is undefined or its actual distance/height violates the limits.</exception>
    public CameraNavigationState(Vector3 eye, Vector3 pivot, Vector3 upHint, CameraLens lens,
        CameraNavigationLimits limits)
    {
        ArgumentNullException.ThrowIfNull(lens);
        ArgumentNullException.ThrowIfNull(limits);
        var pose = CameraPose.LookAt(eye, pivot, upHint);
        var distance = MeasureDistance(eye, pivot);
        if (distance < limits.MinimumDistance || distance > limits.MaximumDistance)
        {
            throw new ArgumentOutOfRangeException(nameof(eye),
                "The actual eye-to-pivot distance violates the supplied limits.");
        }

        if (!lens.IsPerspective && (lens.VerticalExtent < limits.MinimumOrthographicHeight ||
                                    lens.VerticalExtent > limits.MaximumOrthographicHeight))
        {
            throw new ArgumentOutOfRangeException(nameof(lens),
                "The orthographic height violates the supplied limits.");
        }

        Pose = pose;
        Pivot = pivot;
        Lens = lens;
        Limits = limits;
        Distance = distance;
    }

    /// <summary>Validates translated endpoints while retaining the source's already normalized viewing basis exactly.</summary>
    /// <param name="source">The valid camera supplying unchanged orientation, lens and limits.</param>
    /// <param name="eye">The translated, admitted Float32 eye.</param>
    /// <param name="pivot">The translated Float32 pivot.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Rounded endpoints violate existing limits or change the source direction
    ///     beyond Float32 basis tolerance.
    /// </exception>
    internal CameraNavigationState(CameraNavigationState source, Vector3 eye, Vector3 pivot)
        : this(eye, pivot, source.Pose.Up, source.Lens, source.Limits)
    {
        var expected = source.Pose.Forward;
        var actual = Pose.Forward;
        if (Math.Abs((double)expected.X - actual.X) > .00001 ||
            Math.Abs((double)expected.Y - actual.Y) > .00001 || Math.Abs((double)expected.Z - actual.Z) > .00001)
        {
            throw new ArgumentOutOfRangeException(nameof(eye),
                "Translated endpoints cannot retain the original viewing direction.");
        }

        Pose = CameraPose.FromBasis(eye, expected, source.Pose.Right, source.Pose.Up);
    }

    /// <summary>Gets the derived target-facing pose, including the exact supplied eye position.</summary>
    public CameraPose Pose { get; }

    /// <summary>Gets the explicit orbit target in document coordinates.</summary>
    public Vector3 Pivot { get; }

    /// <summary>Gets the retained lens and its unchanged near/far clipping distances.</summary>
    public CameraLens Lens { get; }

    /// <summary>Gets the immutable caller-supplied navigation bounds.</summary>
    public CameraNavigationLimits Limits { get; }

    /// <summary>Gets the actual distance between the stored Float32 eye and pivot, calculated in double precision.</summary>
    public double Distance { get; }

    /// <summary>Creates the same finite camera frame used by rendering for an actual viewport allocation.</summary>
    /// <param name="viewportWidth">Positive finite width in the same units as height and any pan delta.</param>
    /// <param name="viewportHeight">Positive finite height; no implicit DPI conversion is applied.</param>
    /// <returns>A complete immutable frame using the actual rounded width-to-height ratio.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A viewport dimension or its rounded aspect is invalid.</exception>
    /// <exception cref="ArithmeticException">The viewport-specific camera matrices are unrepresentable.</exception>
    public CameraFrame CreateFrame(float viewportWidth, float viewportHeight)
    {
        if (!float.IsFinite(viewportWidth) || viewportWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(viewportWidth));
        }

        if (!float.IsFinite(viewportHeight) || viewportHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(viewportHeight));
        }

        return new CameraFrame(Pose, Lens, CameraMath.Scalar((double)viewportWidth / viewportHeight));
    }

    /// <summary>Measures the actual separation of finite stored endpoints without Float32 subtraction overflow.</summary>
    /// <param name="eye">Finite eye position.</param>
    /// <param name="pivot">Finite target position.</param>
    /// <returns>The double-precision distance used for exact inclusive-limit admission.</returns>
    internal static double MeasureDistance(Vector3 eye, Vector3 pivot)
    {
        var x = (double)eye.X - pivot.X;
        var y = (double)eye.Y - pivot.Y;
        var z = (double)eye.Z - pivot.Z;
        return Math.Sqrt(x * x + y * y + z * z);
    }
}
