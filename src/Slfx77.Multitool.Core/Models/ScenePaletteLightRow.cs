// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>How a palette light program computes its light value and table row.</summary>
/// <remarks>
///     <para>
///         B = min(sum of (base value &lt;&lt; shift), BaseMaximum); L = B, then each term in order; L = clamp(L, Minimum,
///         Maximum) once, after every term, for each declared bound; row = (L &gt;&gt; Shift) + Offset with an arithmetic
///         shift of the floored value. A row at or above RawFrom bypasses the row table.
///     </para>
///     <para>
///         Vertex evaluation computes B, the terms and the clamp at each vertex, interpolates the clamped value with
///         centroid sampling and floors it per pixel before the shift and offset. Under Vertex evaluation every input read
///         before the clamp must be a Vertex input, because a vertex shared by two triangles has one value; Face and
///         PlacementFace inputs are admitted in the Offset and in posts. Instance evaluation reads literals and scalars
///         only and is evaluated once per drawn instance on the CPU at the node origin plus <see cref="InstanceOffset" />.
///     </para>
/// </remarks>
public sealed class ScenePaletteLightRow
{
    /// <summary>The most base summands.</summary>
    public const int MaximumBaseTerms = 3;

    /// <summary>The most light terms.</summary>
    public const int MaximumTerms = 4;

    /// <summary>The largest right shift.</summary>
    public const int MaximumShift = 30;

    /// <summary>Retains a complete row declaration.</summary>
    /// <param name="evaluation">Where the light value is evaluated.</param>
    /// <param name="baseTerms">One to three base summands.</param>
    /// <param name="terms">Zero to four light terms, applied in order.</param>
    /// <param name="shift">The right shift, 0 to 30.</param>
    /// <param name="offset">The row offset; null is zero.</param>
    /// <param name="interpolation">How a Vertex-evaluated value reaches the pixel; ignored otherwise.</param>
    /// <param name="baseMaximum">Optional cap of the base before any term.</param>
    /// <param name="minimum">Optional lower bound of the one clamp.</param>
    /// <param name="maximum">Optional upper bound of the one clamp.</param>
    /// <param name="rawFrom">Optional first row that bypasses the row table.</param>
    /// <param name="instanceOffset">The node-local offset of an Instance evaluation point; zero otherwise.</param>
    /// <exception cref="ArgumentNullException">A collection is null.</exception>
    /// <exception cref="ArgumentException">A count, bound or member is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An enumeration or the shift is outside its range.</exception>
    public ScenePaletteLightRow(ScenePaletteLightEvaluation evaluation,
        IEnumerable<ScenePaletteLightBaseTerm> baseTerms, IEnumerable<ScenePaletteLightTerm>? terms = null,
        int shift = 0, ScenePaletteLightValue? offset = null,
        ScenePaletteLightInterpolation interpolation = ScenePaletteLightInterpolation.ScreenLinear,
        long? baseMaximum = null, long? minimum = null, long? maximum = null, int? rawFrom = null,
        Vector3 instanceOffset = default)
    {
        if (!Enum.IsDefined(evaluation))
        {
            throw new ArgumentOutOfRangeException(nameof(evaluation));
        }

        if (!Enum.IsDefined(interpolation))
        {
            throw new ArgumentOutOfRangeException(nameof(interpolation));
        }

        ArgumentNullException.ThrowIfNull(baseTerms);
        var bases = baseTerms.Take(MaximumBaseTerms + 1).ToArray();
        if (bases.Length is < 1 or > MaximumBaseTerms || bases.Any(static term => term is null))
        {
            throw new ArgumentException("A row has one to three non-null base terms.", nameof(baseTerms));
        }

        var lights = (terms ?? []).Take(MaximumTerms + 1).ToArray();
        if (lights.Length > MaximumTerms || lights.Any(static term => term is null))
        {
            throw new ArgumentException("A row has at most four non-null terms.", nameof(terms));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(shift);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(shift, MaximumShift);
        if (minimum is { } low && maximum is { } high && low > high)
        {
            throw new ArgumentException("The clamp's minimum exceeds its maximum.", nameof(minimum));
        }

        if (rawFrom is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rawFrom));
        }

        if (!float.IsFinite(instanceOffset.X) || !float.IsFinite(instanceOffset.Y) ||
            !float.IsFinite(instanceOffset.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(instanceOffset));
        }

        if (evaluation != ScenePaletteLightEvaluation.Instance && instanceOffset != Vector3.Zero)
        {
            throw new ArgumentException("Only Instance evaluation reads a local offset.", nameof(instanceOffset));
        }

        if (evaluation == ScenePaletteLightEvaluation.Constant && lights.Length != 0)
        {
            throw new ArgumentException("Constant evaluation admits no light term.", nameof(terms));
        }

        Evaluation = evaluation;
        Interpolation = interpolation;
        Base = Array.AsReadOnly(bases);
        Terms = Array.AsReadOnly(lights);
        Shift = shift;
        Offset = offset ?? ScenePaletteLightValue.Zero;
        BaseMaximum = baseMaximum;
        Minimum = minimum;
        Maximum = maximum;
        RawFrom = rawFrom;
        InstanceOffset = instanceOffset;
    }

    /// <summary>Where the light value is evaluated.</summary>
    public ScenePaletteLightEvaluation Evaluation { get; }

    /// <summary>How a Vertex-evaluated value reaches the pixel.</summary>
    public ScenePaletteLightInterpolation Interpolation { get; }

    /// <summary>The base summands.</summary>
    public IReadOnlyList<ScenePaletteLightBaseTerm> Base { get; }

    /// <summary>The cap of the base before any term, or null.</summary>
    public long? BaseMaximum { get; }

    /// <summary>The light terms, in order.</summary>
    public IReadOnlyList<ScenePaletteLightTerm> Terms { get; }

    /// <summary>The lower bound of the one clamp, or null.</summary>
    public long? Minimum { get; }

    /// <summary>The upper bound of the one clamp, or null.</summary>
    public long? Maximum { get; }

    /// <summary>The right shift.</summary>
    public int Shift { get; }

    /// <summary>The row offset.</summary>
    public ScenePaletteLightValue Offset { get; }

    /// <summary>The first row that bypasses the row table, or null.</summary>
    public int? RawFrom { get; }

    /// <summary>The node-local offset of an Instance evaluation point.</summary>
    public Vector3 InstanceOffset { get; }

    /// <summary>Every value this row reads, base and terms included, in declaration order.</summary>
    /// <returns>The values.</returns>
    public IEnumerable<ScenePaletteLightValue> Values()
    {
        foreach (var term in Base)
        {
            yield return term.Value;
        }

        foreach (var term in Terms)
        {
            foreach (var value in term.Values())
            {
                yield return value;
            }
        }

        yield return Offset;
    }

    /// <summary>Every input this row reads, in declaration order.</summary>
    /// <returns>The inputs.</returns>
    public IEnumerable<ScenePaletteLightInput> Inputs()
    {
        foreach (var term in Base)
        {
            if (term.Value.Input is { } input)
            {
                yield return input;
            }
        }

        foreach (var term in Terms)
        {
            foreach (var input in term.Inputs())
            {
                yield return input;
            }
        }

        if (Offset.Input is { } offset)
        {
            yield return offset;
        }
    }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("row");
        writer.WriteInt32((int)Evaluation);
        writer.WriteInt32((int)Interpolation);
        writer.WriteInt32(Base.Count);
        foreach (var term in Base)
        {
            term.Write(writer);
        }

        writer.WriteNullableInt64(BaseMaximum);
        writer.WriteInt32(Terms.Count);
        foreach (var term in Terms)
        {
            term.Write(writer);
        }

        writer.WriteNullableInt64(Minimum);
        writer.WriteNullableInt64(Maximum);
        writer.WriteInt32(Shift);
        Offset.Write(writer);
        writer.WriteNullableInt32(RawFrom);
        writer.WriteVector3(InstanceOffset);
    }
}
