// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     A view-space depth scale for a renderer whose screen size falls linearly with depth instead of as 1 / depth: the
///     palette light route's vertex stage moves each vertex sideways and up or down about the eye so that an ordinary
///     level camera of focal length <see cref="ReferenceFocal" /> draws it at the stated scale.
/// </summary>
/// <remarks>
///     <para>
///         View space: the eye at the origin, <c>u</c> = <see cref="Up" />, the level forward <c>a</c> = the
///         camera's forward with its <c>u</c> component removed, the right <c>r</c> = a x u, so x = (P - eye) . r,
///         y = (P - eye) . u and d = (P - eye) . a. With D = d + <see cref="Clearance" />, the target scales in view
///         pixels a unit are s_h(D) = <see cref="HorizontalAlpha" /> - <see cref="HorizontalBeta" /> D and
///         s_v(D) = <see cref="VerticalAlpha" /> - <see cref="VerticalBeta" /> D for D up to
///         <see cref="EndDepth" />, and past it
///         s(End) (End - Clearance) / d (a real lens from the eye, continuous at the end). The strength t blends them
///         with the real lens: s_t(d) = (1 - t) F / d + t s(D). The vertex moves to eye + a d + r (x k_h + t ShiftX d /
///         F) + u (y k_v - t ShiftY d / F), k = s_t d / F, so the camera draws it at X = center + t ShiftX + x s_h,t
///         and Y = center + t ShiftY - y s_v,t view pixels. Depth along a is unchanged, so the depth buffer orders as
///         before. Nearer than <see cref="NearDepth" /> the bend is held at its value there (s and the factor d / F
///         both read at n), so a point behind the eye keeps its side and is moved by a bounded amount.
///     </para>
///     <para>
///         The program's view depth (the fade and every light term that reads depth) becomes F / s_h,t(d) times the
///         engine scale. A per-draw fade blends this lighting depth back to ordinary camera depth. The palette light
///         route applies the same bend in its color and inspection passes. The CPU light evaluator uses the depth
///         supplied in <see cref="ScenePaletteLightPoint" />. The authored projection is exact for a level camera
///         aligned with the lens frame.
///     </para>
/// </remarks>
public sealed class ScenePaletteLightDepthScale
{
    /// <summary>The float32 words a depth scale gives the vertex stage (<see cref="Words" />).</summary>
    public const int WordCount = 14;

    /// <summary>Retains a depth scale.</summary>
    /// <param name="strength">The strength t, above 0 and at most 1.</param>
    /// <param name="referenceFocal">The camera's focal length in view pixels, positive.</param>
    /// <param name="clearance">The offset added to the eye's depth before the scale is read, finite.</param>
    /// <param name="horizontalAlpha">The horizontal scale's value at D = 0.</param>
    /// <param name="horizontalBeta">The horizontal scale's fall per unit of D.</param>
    /// <param name="verticalAlpha">The vertical scale's value at D = 0.</param>
    /// <param name="verticalBeta">The vertical scale's fall per unit of D.</param>
    /// <param name="endDepth">
    ///     The D past which the real lens takes over; both scales positive there and at the near depth, so positive in
    ///     between (they are linear in D).
    /// </param>
    /// <param name="nearDepth">The least d the scale is read at, positive.</param>
    /// <param name="shiftX">The screen shift to the right at full strength, in view pixels.</param>
    /// <param name="shiftY">The screen shift downward at full strength, in view pixels.</param>
    /// <param name="up">The world up axis, nonzero.</param>
    /// <param name="rule">The consumer's nonblank rule id.</param>
    /// <exception cref="ArgumentException">A value is out of range or not finite, or the rule is blank.</exception>
    public ScenePaletteLightDepthScale(float strength, float referenceFocal, float clearance, float horizontalAlpha,
        float horizontalBeta, float verticalAlpha, float verticalBeta, float endDepth, float nearDepth, float shiftX,
        float shiftY, Vector3 up, string rule)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rule);
        float[] values =
        [
            strength, referenceFocal, clearance, horizontalAlpha, horizontalBeta, verticalAlpha, verticalBeta,
            endDepth, nearDepth, shiftX, shiftY, up.X, up.Y, up.Z
        ];
        if (values.Any(static value => !float.IsFinite(value)))
        {
            throw new ArgumentException("Every value of a depth scale is finite.", nameof(strength));
        }

        if (strength is <= 0f or > 1f)
        {
            throw new ArgumentException("A depth scale's strength is above 0 and at most 1.", nameof(strength));
        }

        if (referenceFocal <= 0f || nearDepth <= 0f)
        {
            throw new ArgumentException("The focal length and the near depth are positive.", nameof(referenceFocal));
        }

        // Both scales positive at the end depth and at the nearest depth read (nearDepth + clearance): a scale linear
        // in D is then positive everywhere between, whatever the sign of its beta.
        var near = nearDepth + clearance;
        if (horizontalAlpha - horizontalBeta * endDepth <= 0f || verticalAlpha - verticalBeta * endDepth <= 0f ||
            horizontalAlpha - horizontalBeta * near <= 0f || verticalAlpha - verticalBeta * near <= 0f ||
            endDepth - clearance <= nearDepth)
        {
            throw new ArgumentException(
                "Both scales stay positive from the near depth to the end depth, which lies past the near depth.",
                nameof(endDepth));
        }

        if (up.LengthSquared() == 0f)
        {
            throw new ArgumentException("The up axis is nonzero.", nameof(up));
        }
        Strength = strength;
        ReferenceFocal = referenceFocal;
        Clearance = clearance;
        HorizontalAlpha = horizontalAlpha;
        HorizontalBeta = horizontalBeta;
        VerticalAlpha = verticalAlpha;
        VerticalBeta = verticalBeta;
        EndDepth = endDepth;
        NearDepth = nearDepth;
        ShiftX = shiftX;
        ShiftY = shiftY;
        Up = Vector3.Normalize(up);
        Rule = rule;
    }

    /// <summary>The strength t.</summary>
    public float Strength { get; }

    /// <summary>The camera's focal length F in view pixels.</summary>
    public float ReferenceFocal { get; }

    /// <summary>The offset added to the eye's depth before the scale is read.</summary>
    public float Clearance { get; }

    /// <summary>The horizontal scale's value at D = 0.</summary>
    public float HorizontalAlpha { get; }

    /// <summary>The horizontal scale's fall per unit of D.</summary>
    public float HorizontalBeta { get; }

    /// <summary>The vertical scale's value at D = 0.</summary>
    public float VerticalAlpha { get; }

    /// <summary>The vertical scale's fall per unit of D.</summary>
    public float VerticalBeta { get; }

    /// <summary>The D past which the real lens takes over.</summary>
    public float EndDepth { get; }

    /// <summary>The least d the scale is read at.</summary>
    public float NearDepth { get; }

    /// <summary>The screen shift to the right at full strength, in view pixels.</summary>
    public float ShiftX { get; }

    /// <summary>The screen shift downward at full strength, in view pixels.</summary>
    public float ShiftY { get; }

    /// <summary>The unit world up axis.</summary>
    public Vector3 Up { get; }

    /// <summary>The consumer's rule id.</summary>
    public string Rule { get; }

    /// <summary>The art map side walls of one image read at full strength, or null for none.</summary>
    public ScenePaletteLightArtMap? ArtMap { get; private init; }

    /// <summary>This depth scale with an art map.</summary>
    /// <param name="artMap">The art map.</param>
    /// <returns>A depth scale of the same words that carries the art map.</returns>
    /// <exception cref="ArgumentNullException">The art map is null.</exception>
    public ScenePaletteLightDepthScale WithArtMap(ScenePaletteLightArtMap artMap)
    {
        ArgumentNullException.ThrowIfNull(artMap);
        return new ScenePaletteLightDepthScale(Strength, ReferenceFocal, Clearance, HorizontalAlpha, HorizontalBeta,
            VerticalAlpha, VerticalBeta, EndDepth, NearDepth, ShiftX, ShiftY, Up, Rule)
        {
            ArtMap = artMap
        };
    }

    /// <summary>The float32 words the vertex stage reads, in its order (<see cref="WordCount" /> words).</summary>
    /// <returns>The words.</returns>
    public float[] Words()
    {
        return
        [
            Strength, ReferenceFocal, Clearance, HorizontalAlpha, HorizontalBeta, VerticalAlpha, VerticalBeta,
            EndDepth, NearDepth, ShiftX, ShiftY, Up.X, Up.Y, Up.Z
        ];
    }

    /// <summary>Where a view-space point is drawn, in view pixels from the camera's center (CPU reference).</summary>
    /// <param name="x">The right coordinate.</param>
    /// <param name="y">The up coordinate.</param>
    /// <param name="d">The level forward depth, positive.</param>
    /// <returns>The screen offsets right and down and the program's view depth before the engine scale.</returns>
    public (float Right, float Down, float Depth) Project(float x, float y, float d)
    {
        return Project(x, y, d, d, 0f);
    }

    /// <summary>Projects a point in the level lens frame and blends its lighting depth with the camera depth.</summary>
    /// <param name="x">The coordinate along the lens frame's right axis.</param>
    /// <param name="y">The up coordinate.</param>
    /// <param name="d">The positive depth along the level lens axis.</param>
    /// <param name="viewDepth">The eye-relative position dotted with the camera's forward direction.</param>
    /// <param name="fade">Zero retains the depth scale. One uses the ordinary perspective scale and camera depth.</param>
    /// <returns>Screen offsets in the level lens frame and the lighting depth before engine scaling.</returns>
    /// <remarks>At zero fade the offsets retain the historical near-depth hold. With a partial fade the bend is
    /// held at the near depth, then projected at the point's positive depth as in the vertex shader.</remarks>
    public (float Right, float Down, float Depth) Project(float x, float y, float d, float viewDepth, float fade)
    {
        var blend = NormalizeFade(fade);
        var strength = Strength * (1f - blend);
        var (h, v) = Scales(d, blend);
        var lensDepth = ReferenceFocal / h;
        var depth = blend switch
        {
            0f => lensDepth,
            1f => viewDepth,
            _ => blend * viewDepth + (1f - blend) * lensDepth
        };
        var right = strength * ShiftX + x * h;
        var down = strength * ShiftY - y * v;
        if (blend is > 0f and < 1f && d > 0f && d < NearDepth)
        {
            var nearRatio = NearDepth / d;
            right *= nearRatio;
            down *= nearRatio;
        }

        return (right, down, depth);
    }

    /// <summary>The blended scales s_h,t and s_v,t at a depth (see the type remarks).</summary>
    /// <param name="d">The level forward depth.</param>
    /// <returns>The horizontal and vertical scales in view pixels a unit.</returns>
    public (float Horizontal, float Vertical) Scales(float d)
    {
        return Scales(d, 0f);
    }

    /// <summary>Returns the depth-dependent horizontal and vertical scales at the given draw fade.</summary>
    /// <param name="d">The level forward depth.</param>
    /// <param name="fade">Fade from the stored strength to ordinary perspective, clamped to [0, 1]. NaN selects 1.</param>
    public (float Horizontal, float Vertical) Scales(float d, float fade)
    {
        var blend = NormalizeFade(fade);
        if (blend == 1f && d > 0f)
        {
            // The renderer bypasses the entire bend at full fade, including its near-depth hold.
            var perspective = ReferenceFocal / d;
            return (perspective, perspective);
        }

        return ScalesAtStrength(d, Strength * (1f - blend));
    }

    private static float NormalizeFade(float fade) => float.IsNaN(fade) ? 1f : Math.Clamp(fade, 0f, 1f);

    private (float Horizontal, float Vertical) ScalesAtStrength(float d, float strength)
    {
        var depth = MathF.Max(d, NearDepth);
        var full = depth + Clearance;
        float h, v;
        if (full <= EndDepth)
        {
            h = HorizontalAlpha - HorizontalBeta * full;
            v = VerticalAlpha - VerticalBeta * full;
        }
        else
        {
            var tail = (EndDepth - Clearance) / depth;
            h = (HorizontalAlpha - HorizontalBeta * EndDepth) * tail;
            v = (VerticalAlpha - VerticalBeta * EndDepth) * tail;
        }

        var real = ReferenceFocal / depth;
        return ((1f - strength) * real + strength * h, (1f - strength) * real + strength * v);
    }

    /// <summary>Writes the canonical serialization.</summary>
    /// <param name="writer">The writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.WriteString(Rule);
        foreach (var value in Words())
        {
            writer.WriteSingle(value);
        }

        if (ArtMap is null)
        {
            return;
        }

        writer.Section(ScenePaletteLightProgram.Revision + "/art-map");
        ArtMap.Write(writer);
    }
}
