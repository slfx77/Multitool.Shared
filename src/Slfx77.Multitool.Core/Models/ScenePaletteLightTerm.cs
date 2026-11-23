// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>One light term of a palette light row; its kind names its arithmetic, its rule names the engine rule it maps.</summary>
/// <remarks>
///     <para>
///         Terms are added to the row's base in order (L = B, then L += each term). Each kind reads only the members its
///         factory sets; the others stay null or empty. The rule is provenance for writers and inspection, never a
///         dispatch key. Integer kinds floor the evaluation point, the eye and the lights to integers first.
///     </para>
///     <para>
///         Lights are visited in the set's list order (an eye-attached light sits at the uncorrected eye plus its
///         offset); a set's <see cref="ScenePaletteLightSet.EyeRange" /> skips every light whose octagonal distance from
///         the eye on the engine X and Z axes is not below it. A light set the frame's state disables contributes no
///         light. In the Placement frame the placement record's lights replace the set's.
///     </para>
/// </remarks>
public sealed class ScenePaletteLightTerm
{
    /// <summary>The most entries a ChebyshevGridBonus table holds.</summary>
    public const int MaximumBonuses = 8;

    /// <summary>The most registered light ordinals a QuadraticFalloff registration selects.</summary>
    public const int MaximumRegistered = 5;

    /// <summary>Starts a term of one kind; factories set the kind's members.</summary>
    /// <param name="kind">The kind.</param>
    private ScenePaletteLightTerm(ScenePaletteLightTermKind kind)
    {
        Kind = kind;
    }

    /// <summary>The term's arithmetic.</summary>
    public ScenePaletteLightTermKind Kind { get; }

    /// <summary>The environment light set id for the light-reading kinds, else null.</summary>
    public string? LightSet { get; private init; }

    /// <summary>The first plane axis of the octagonal kinds and of ChebyshevGridBonus.</summary>
    public ScenePaletteLightAxis FirstAxis { get; private init; } = ScenePaletteLightAxis.X;

    /// <summary>The second plane axis of the octagonal kinds and of ChebyshevGridBonus.</summary>
    public ScenePaletteLightAxis SecondAxis { get; private init; } = ScenePaletteLightAxis.Z;

    /// <summary>OctagonalStepRow: the row T at or past which a light contributes nothing.</summary>
    public ScenePaletteLightValue? Threshold { get; private init; }

    /// <summary>OctagonalStepRow: the row U drawn when no light contributes.</summary>
    public ScenePaletteLightValue? Unlit { get; private init; }

    /// <summary>OctagonalStepRow: the penalty B added when a light is on the face's inner side.</summary>
    public ScenePaletteLightValue? InnerPenalty { get; private init; }

    /// <summary>OctagonalStepRow: the optional side code (0 to 3, or -1 for none) and plane coordinate input.</summary>
    public ScenePaletteLightInput? InnerSide { get; private init; }

    /// <summary>OctagonalRampRow: the initial row I0.</summary>
    public ScenePaletteLightValue? Initial { get; private init; }

    /// <summary>OctagonalRampRow: the cap T.</summary>
    public ScenePaletteLightValue? Cap { get; private init; }

    /// <summary>OctagonalRampRow: the ramp scale S.</summary>
    public ScenePaletteLightValue? Scale { get; private init; }

    /// <summary>QuadraticFalloff: the frame distances are measured in.</summary>
    public ScenePaletteLightFrame Frame { get; private init; }

    /// <summary>QuadraticFalloff: d^2 against r^2, Less or LessEqual.</summary>
    public SceneCompareFunction RangeTest { get; private init; } = SceneCompareFunction.LessEqual;

    /// <summary>QuadraticFalloff: how lights combine.</summary>
    public ScenePaletteLightAccumulation Accumulation { get; private init; }

    /// <summary>QuadraticFalloff: up to five light ordinals per triangle, in registration order; null visits every light.</summary>
    /// <remarks>Ordinals index the set's lights (World) or the placement record's lights (Placement); -1 ends the list.</remarks>
    public ScenePaletteLightInput? Registration { get; private init; }

    /// <summary>QuadraticFalloff in the Placement frame: the three-component mesh-frame position input.</summary>
    public ScenePaletteLightInput? Position { get; private init; }

    /// <summary>QuadraticFalloff: an index map applied to the d^2 array when exactly this many lights register.</summary>
    /// <remarks>Light i then tests and uses d^2 of light Permutation[i] with its own r^2, intensity and slope.</remarks>
    public IReadOnlyList<int> DistancePermutation { get; private init; } = [];

    /// <summary>QuadraticFalloff: the term contributes nothing when the base reaches this value; null never skips.</summary>
    public ScenePaletteLightValue? SkipWhenBaseAtLeast { get; private init; }

    /// <summary>ViewDepthLinear: the numerator N.</summary>
    public ScenePaletteLightValue? Numerator { get; private init; }

    /// <summary>ViewDepthLinear: the positive denominator D.</summary>
    public ScenePaletteLightValue? Denominator { get; private init; }

    /// <summary>ChebyshevGridBonus: the positive cell size c in engine units.</summary>
    public ScenePaletteLightValue? CellSize { get; private init; }

    /// <summary>ChebyshevGridBonus: the bonus per Chebyshev cell distance, at most eight.</summary>
    public IReadOnlyList<long> Bonuses { get; private init; } = [];

    /// <summary>ChebyshevGridBonus: the two-component Int32 cell input.</summary>
    public ScenePaletteLightInput? Cell { get; private init; }

    /// <summary>The engine rule this term maps, or null.</summary>
    public SceneMaterialRule? Rule { get; private init; }

    /// <summary>
    ///     A row from octagonal distance: per light d = max(|dx|, |dz|) + floor(min(|dx|, |dz|) / 4), h = floor(r / 2);
    ///     skip if d > r; v = d &lt; h ? 0 : 1 + floor((d - h) / max(1, floor(h / 13))); skip if v >= T; a light on the inner
    ///     side adds B and becomes U when that reaches T; the minimum over lights, or U when none contributes or the
    ///     minimum reaches T.
    /// </summary>
    /// <param name="lightSet">The light set id.</param>
    /// <param name="threshold">T.</param>
    /// <param name="unlit">U.</param>
    /// <param name="innerPenalty">B.</param>
    /// <param name="innerSide">Optional two-component Int32 input: side code 0 to 3 (or -1) and plane coordinate m.</param>
    /// <param name="firstAxis">The first plane axis (side codes 1 and 3 test it).</param>
    /// <param name="secondAxis">The second plane axis (side codes 0 and 2 test it).</param>
    /// <param name="rule">The engine rule mapped, or null.</param>
    /// <returns>The term.</returns>
    /// <exception cref="ArgumentException">A required member is missing or invalid.</exception>
    public static ScenePaletteLightTerm OctagonalStepRow(string lightSet, ScenePaletteLightValue threshold,
        ScenePaletteLightValue unlit, ScenePaletteLightValue innerPenalty, ScenePaletteLightInput? innerSide = null,
        ScenePaletteLightAxis firstAxis = ScenePaletteLightAxis.X,
        ScenePaletteLightAxis secondAxis = ScenePaletteLightAxis.Z, SceneMaterialRule? rule = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lightSet);
        ArgumentNullException.ThrowIfNull(threshold);
        ArgumentNullException.ThrowIfNull(unlit);
        ArgumentNullException.ThrowIfNull(innerPenalty);
        ValidateAxes(firstAxis, secondAxis);
        if (innerSide is not null)
        {
            RequireIntegers(innerSide, 2, nameof(innerSide));
        }

        return new ScenePaletteLightTerm(ScenePaletteLightTermKind.OctagonalStepRow)
        {
            LightSet = lightSet, Threshold = threshold, Unlit = unlit, InnerPenalty = innerPenalty,
            InnerSide = innerSide, FirstAxis = firstAxis, SecondAxis = secondAxis, Rule = rule
        };
    }

    /// <summary>
    ///     A ramp row from octagonal distance: m = I0; per light, d &lt; h sets m = 0 and ends the search, h &lt;= d &lt; r
    ///     gives m = min(m, floor(S (d - h) / h)), d >= r nothing; the result is min(m, T).
    /// </summary>
    /// <param name="lightSet">The light set id.</param>
    /// <param name="initial">I0.</param>
    /// <param name="cap">T.</param>
    /// <param name="scale">S.</param>
    /// <param name="firstAxis">The first plane axis.</param>
    /// <param name="secondAxis">The second plane axis.</param>
    /// <param name="rule">The engine rule mapped, or null.</param>
    /// <returns>The term.</returns>
    /// <exception cref="ArgumentException">A required member is missing or invalid.</exception>
    public static ScenePaletteLightTerm OctagonalRampRow(string lightSet, ScenePaletteLightValue initial,
        ScenePaletteLightValue cap, ScenePaletteLightValue scale,
        ScenePaletteLightAxis firstAxis = ScenePaletteLightAxis.X,
        ScenePaletteLightAxis secondAxis = ScenePaletteLightAxis.Z, SceneMaterialRule? rule = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lightSet);
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(cap);
        ArgumentNullException.ThrowIfNull(scale);
        ValidateAxes(firstAxis, secondAxis);
        return new ScenePaletteLightTerm(ScenePaletteLightTermKind.OctagonalRampRow)
        {
            LightSet = lightSet, Initial = initial, Cap = cap, Scale = scale, FirstAxis = firstAxis,
            SecondAxis = secondAxis, Rule = rule
        };
    }

    /// <summary>
    ///     Quadratic falloff in float32: per light d2 = (dx dx + dy dy) + dz dz with d = light - point, and when d2 passes
    ///     the range test against r^2 either s = (I' - slope d2) + s (SumThenTruncate, the term trunc(s)) or the running
    ///     light value += trunc(I' - slope d2) (TruncateEach, saturating at the row's Maximum).
    /// </summary>
    /// <param name="lightSet">The light set id; in the Placement frame it supplies nothing but must still resolve.</param>
    /// <param name="frame">World or Placement.</param>
    /// <param name="rangeTest">Less or LessEqual.</param>
    /// <param name="accumulation">How lights combine.</param>
    /// <param name="registration">Optional Int32 ordinals, 1 to 5 components, Face or PlacementFace.</param>
    /// <param name="position">The three-component Float32 Vertex input in the Placement frame; null in the World frame.</param>
    /// <param name="distancePermutation">Optional permutation of 0..n-1 applied when n lights register.</param>
    /// <param name="skipWhenBaseAtLeast">Optional base at which the term contributes nothing.</param>
    /// <param name="rule">The engine rule mapped, or null.</param>
    /// <returns>The term.</returns>
    /// <exception cref="ArgumentException">A required member is missing or invalid.</exception>
    public static ScenePaletteLightTerm QuadraticFalloff(string lightSet, ScenePaletteLightFrame frame,
        SceneCompareFunction rangeTest, ScenePaletteLightAccumulation accumulation,
        ScenePaletteLightInput? registration = null, ScenePaletteLightInput? position = null,
        IReadOnlyList<int>? distancePermutation = null, ScenePaletteLightValue? skipWhenBaseAtLeast = null,
        SceneMaterialRule? rule = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lightSet);
        if (!Enum.IsDefined(frame))
        {
            throw new ArgumentOutOfRangeException(nameof(frame));
        }

        if (rangeTest is not (SceneCompareFunction.Less or SceneCompareFunction.LessEqual))
        {
            throw new ArgumentOutOfRangeException(nameof(rangeTest), "The range test is Less or LessEqual.");
        }

        if (!Enum.IsDefined(accumulation))
        {
            throw new ArgumentOutOfRangeException(nameof(accumulation));
        }

        if (registration is not null)
        {
            RequireIntegers(registration, null, nameof(registration));
            if (registration.Domain == ScenePaletteLightInputDomain.Vertex ||
                registration.ComponentCount > MaximumRegistered)
            {
                throw new ArgumentException("A registration is up to five per-triangle ordinals.",
                    nameof(registration));
            }
        }

        if (frame == ScenePaletteLightFrame.Placement)
        {
            if (position is not { Domain: ScenePaletteLightInputDomain.Vertex, ComponentCount: 3 } ||
                position.ComponentType != SceneAttributeComponentType.Float32)
            {
                throw new ArgumentException("The Placement frame reads a three-component Float32 Vertex position.",
                    nameof(position));
            }
        }
        else if (position is not null)
        {
            throw new ArgumentException("The World frame reads the evaluation point, not a position input.",
                nameof(position));
        }

        var permutation = CopyPermutation(distancePermutation);
        return new ScenePaletteLightTerm(ScenePaletteLightTermKind.QuadraticFalloff)
        {
            LightSet = lightSet, Frame = frame, RangeTest = rangeTest, Accumulation = accumulation,
            Registration = registration, Position = position, DistancePermutation = permutation,
            SkipWhenBaseAtLeast = skipWhenBaseAtLeast, Rule = rule
        };
    }

    /// <summary>The view-depth term -floor(floor(z) N / D), z the engine view depth.</summary>
    /// <param name="numerator">N.</param>
    /// <param name="denominator">D, positive.</param>
    /// <param name="rule">The engine rule mapped, or null.</param>
    /// <returns>The term.</returns>
    /// <exception cref="ArgumentNullException">A value is null.</exception>
    public static ScenePaletteLightTerm ViewDepthLinear(ScenePaletteLightValue numerator,
        ScenePaletteLightValue denominator, SceneMaterialRule? rule = null)
    {
        ArgumentNullException.ThrowIfNull(numerator);
        ArgumentNullException.ThrowIfNull(denominator);
        return new ScenePaletteLightTerm(ScenePaletteLightTermKind.ViewDepthLinear)
        {
            Numerator = numerator, Denominator = denominator, Rule = rule
        };
    }

    /// <summary>
    ///     A bonus by Chebyshev cell distance: camera cell floor(E / c) on the axes, d the Chebyshev distance to the cell
    ///     input, the term Bonuses[d] when d is below the table's length, else zero.
    /// </summary>
    /// <param name="cellSize">c, positive.</param>
    /// <param name="bonuses">One to eight bonuses.</param>
    /// <param name="cell">The two-component Int32 cell input.</param>
    /// <param name="firstAxis">The first cell axis.</param>
    /// <param name="secondAxis">The second cell axis.</param>
    /// <param name="rule">The engine rule mapped, or null.</param>
    /// <returns>The term.</returns>
    /// <exception cref="ArgumentException">A member is missing or invalid.</exception>
    public static ScenePaletteLightTerm ChebyshevGridBonus(ScenePaletteLightValue cellSize,
        IEnumerable<long> bonuses, ScenePaletteLightInput cell,
        ScenePaletteLightAxis firstAxis = ScenePaletteLightAxis.X,
        ScenePaletteLightAxis secondAxis = ScenePaletteLightAxis.Z, SceneMaterialRule? rule = null)
    {
        ArgumentNullException.ThrowIfNull(cellSize);
        ArgumentNullException.ThrowIfNull(bonuses);
        ArgumentNullException.ThrowIfNull(cell);
        ValidateAxes(firstAxis, secondAxis);
        RequireIntegers(cell, 2, nameof(cell));
        var table = bonuses.Take(MaximumBonuses + 1).ToArray();
        if (table.Length is < 1 or > MaximumBonuses)
        {
            throw new ArgumentException("A bonus table holds one to eight entries.", nameof(bonuses));
        }

        return new ScenePaletteLightTerm(ScenePaletteLightTermKind.ChebyshevGridBonus)
        {
            CellSize = cellSize, Bonuses = Array.AsReadOnly(table), Cell = cell, FirstAxis = firstAxis,
            SecondAxis = secondAxis, Rule = rule
        };
    }

    /// <summary>The inputs this term reads, in member order.</summary>
    /// <returns>The inputs, excluding null members.</returns>
    public IEnumerable<ScenePaletteLightInput> Inputs()
    {
        foreach (var value in Values())
        {
            if (value.Input is { } input)
            {
                yield return input;
            }
        }

        if (InnerSide is not null)
        {
            yield return InnerSide;
        }

        if (Registration is not null)
        {
            yield return Registration;
        }

        if (Position is not null)
        {
            yield return Position;
        }

        if (Cell is not null)
        {
            yield return Cell;
        }
    }

    /// <summary>The values this term reads, in member order.</summary>
    /// <returns>The values, excluding null members.</returns>
    public IEnumerable<ScenePaletteLightValue> Values()
    {
        ScenePaletteLightValue?[] values =
        [
            Threshold, Unlit, InnerPenalty, Initial, Cap, Scale, SkipWhenBaseAtLeast, Numerator, Denominator, CellSize
        ];
        foreach (var value in values)
        {
            if (value is not null)
            {
                yield return value;
            }
        }
    }

    /// <summary>Writes the canonical form.</summary>
    /// <param name="writer">The digest writer.</param>
    internal void Write(ScenePaletteLightCanonicalWriter writer)
    {
        writer.Section("term");
        writer.WriteInt32((int)Kind);
        writer.WriteString(LightSet);
        writer.WriteInt32((int)FirstAxis);
        writer.WriteInt32((int)SecondAxis);
        ScenePaletteLightValue?[] values =
        [
            Threshold, Unlit, InnerPenalty, Initial, Cap, Scale, SkipWhenBaseAtLeast, Numerator, Denominator, CellSize
        ];
        foreach (var value in values)
        {
            if (value is null)
            {
                writer.WriteString(null);
            }
            else
            {
                value.Write(writer);
            }
        }

        ScenePaletteLightInput?[] inputs = [InnerSide, Registration, Position, Cell];
        foreach (var input in inputs)
        {
            if (input is null)
            {
                writer.WriteString(null);
            }
            else
            {
                input.Write(writer);
            }
        }

        writer.WriteInt32((int)Frame);
        writer.WriteInt32((int)RangeTest);
        writer.WriteInt32((int)Accumulation);
        writer.WriteInt32(DistancePermutation.Count);
        foreach (var index in DistancePermutation)
        {
            writer.WriteInt32(index);
        }

        writer.WriteInt32(Bonuses.Count);
        foreach (var bonus in Bonuses)
        {
            writer.WriteInt64(bonus);
        }

        writer.WriteString(Rule?.Id);
        writer.WriteInt32(Rule is null ? -1 : (int)Rule.Provenance);
        writer.WriteString(Rule?.Evidence);
    }

    /// <summary>Refuses equal or undefined axes.</summary>
    /// <param name="first">The first axis.</param>
    /// <param name="second">The second axis.</param>
    private static void ValidateAxes(ScenePaletteLightAxis first, ScenePaletteLightAxis second)
    {
        if (!Enum.IsDefined(first))
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }

        if (!Enum.IsDefined(second))
        {
            throw new ArgumentOutOfRangeException(nameof(second));
        }

        if (first == second)
        {
            throw new ArgumentException("The two plane axes must differ.", nameof(second));
        }
    }

    /// <summary>Requires an Int32 input, optionally of an exact component count.</summary>
    /// <param name="input">The input.</param>
    /// <param name="components">The required count, or null for any.</param>
    /// <param name="parameterName">The parameter named by a failure.</param>
    private static void RequireIntegers(ScenePaletteLightInput input, int? components, string parameterName)
    {
        if (input.ComponentType != SceneAttributeComponentType.Int32 ||
            (components is { } count && input.ComponentCount != count))
        {
            throw new ArgumentException(components is { } required
                ? $"The input must select {required} Int32 components."
                : "The input must select Int32 components.", parameterName);
        }
    }

    /// <summary>Copies and checks a distance permutation.</summary>
    /// <param name="permutation">The permutation, or null.</param>
    /// <returns>The owned copy, empty for none.</returns>
    private static IReadOnlyList<int> CopyPermutation(IReadOnlyList<int>? permutation)
    {
        if (permutation is null || permutation.Count == 0)
        {
            return [];
        }

        if (permutation.Count > MaximumRegistered)
        {
            throw new ArgumentException("A distance permutation maps at most five lights.",
                nameof(permutation));
        }

        var copy = permutation.ToArray();
        var seen = new bool[copy.Length];
        foreach (var index in copy)
        {
            if ((uint)index >= (uint)copy.Length || seen[index])
            {
                throw new ArgumentException("A distance permutation must reorder 0 to n - 1.", nameof(permutation));
            }

            seen[index] = true;
        }

        return Array.AsReadOnly(copy);
    }
}
