// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>The exact reference evaluation of palette light programs, the arithmetic the route's shader reproduces.</summary>
/// <remarks>
///     <para>
///         Integer kinds floor positions, the eye, radii and depths to integers bounded by
///         <see cref="ScenePaletteLightPoint.IntegerBound" /> and use floor division. QuadraticFalloff runs in float32,
///         round to nearest per operation in the stated order with no fused multiply-add, and truncates toward zero.
///         Shared's shader shares this model; it is not GAME.EXE's 24-bit round-toward-zero x87, so float-derived rows are
///         exact only once a measurement says the two agree (docs/palette-light-tables.md).
///     </para>
///     <para>
///         Rows and table addresses are clamped to their tables exactly as the shader clamps them, independently of
///         validation, so the evaluator and the shader agree even on an invalid program.
///     </para>
///     <para>
///         Integer arithmetic is the shader's 32-bit two's complement: the base sum and each shifted base value, the
///         value after every term, the step row's inner penalty, the ramp row's S (d - h), the view-depth product
///         floor(z) N, the fog level and the row (L &gt;&gt; Shift) + Offset all wrap to 32 bits, and a float32
///         contribution converts to a 32-bit integer saturating (as D3D's float-to-integer conversion and .NET's
///         conversion do). Validation bounds values, not these sums and products, so a program that overflows still
///         draws what the evaluator computes.
///     </para>
/// </remarks>
public sealed class ScenePaletteLightEvaluator
{
    /// <summary>Binds the evaluator to an environment.</summary>
    /// <param name="environment">The environment.</param>
    /// <exception cref="ArgumentNullException">The environment is null.</exception>
    public ScenePaletteLightEvaluator(ScenePaletteLightEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        Environment = environment;
    }

    /// <summary>The environment.</summary>
    public ScenePaletteLightEnvironment Environment { get; }

    /// <summary>Evaluates the clamped light value of a row at a point.</summary>
    /// <param name="row">The row.</param>
    /// <param name="point">The point.</param>
    /// <param name="state">The state index.</param>
    /// <returns>L after the base, every term and the one clamp.</returns>
    /// <exception cref="InvalidOperationException">A scalar, set or input does not resolve.</exception>
    public long Light(ScenePaletteLightRow row, in ScenePaletteLightPoint point, int state)
    {
        ArgumentNullException.ThrowIfNull(row);
        long sum = 0;
        foreach (var term in row.Base)
        {
            sum = Wrap32(sum + unchecked((int)Resolve(term.Value, point, state) << term.Shift));
        }

        if (row.BaseMaximum is { } cap && sum > cap)
        {
            sum = cap;
        }

        var light = sum;
        foreach (var term in row.Terms)
        {
            light = Wrap32(Apply(term, row, light, sum, point, state));
        }

        if (row.Minimum is { } low && light < low)
        {
            light = low;
        }

        if (row.Maximum is { } high && light > high)
        {
            light = high;
        }

        return light;
    }

    /// <summary>The row of a light value: (L &gt;&gt; Shift) + Offset.</summary>
    /// <param name="row">The row.</param>
    /// <param name="light">The light value.</param>
    /// <param name="point">The point, for an input offset.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The table row.</returns>
    public long RowOf(ScenePaletteLightRow row, long light, in ScenePaletteLightPoint point, int state)
    {
        ArgumentNullException.ThrowIfNull(row);
        return Wrap32((light >> row.Shift) + Resolve(row.Offset, point, state));
    }

    /// <summary>The row of an interpolated Vertex light value: floored, then shifted and offset.</summary>
    /// <param name="row">The row.</param>
    /// <param name="interpolated">The interpolated value.</param>
    /// <param name="point">The point, for an input offset.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The table row.</returns>
    public long RowOfInterpolated(ScenePaletteLightRow row, double interpolated, in ScenePaletteLightPoint point,
        int state)
    {
        return RowOf(row, (long)Math.Floor(interpolated), point, state);
    }

    /// <summary>The code after the row table: the texel at or above RawFrom or without a table, else the table entry.</summary>
    /// <param name="program">The program.</param>
    /// <param name="texel">The texel index.</param>
    /// <param name="row">The row.</param>
    /// <param name="state">The state index.</param>
    /// <returns>A palette index or color code.</returns>
    /// <exception cref="InvalidOperationException">The table does not resolve.</exception>
    public int Code(ScenePaletteLightProgram program, int texel, long row, int state)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.RowTable is null || (program.Row.RawFrom is { } raw && row >= raw))
        {
            return texel;
        }

        var table = Environment.FindTable(program.RowTable, state) ??
                    throw new InvalidOperationException($"The table {program.RowTable} does not resolve.");
        var clamped = (int)Math.Clamp(row, 0, table.Rows - 1);
        return table.Layout == ScenePaletteLightTableLayout.IndexRemap
            ? table.IndexAt(clamped, texel & 0xFF)
            : table.CodeAt(clamped, Math.Min((texel & 0xFF) >> table.ColumnShift, table.Columns - 1));
    }

    /// <summary>The post's level (or IndexRemapByPointer address) at a view depth, or null when no post applies.</summary>
    /// <param name="program">The program.</param>
    /// <param name="viewDepth">The engine view depth.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The level or byte address, or null.</returns>
    public long? PostLevel(ScenePaletteLightProgram program, float viewDepth, int state)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Post is not { } post)
        {
            return null;
        }

        var level = post.Level;
        var none = default(ScenePaletteLightPoint);
        switch (post.Kind)
        {
            case ScenePaletteLightPostKind.IndexRemapByPointer:
            {
                var z = ScenePaletteLightPoint.FloorBounded(viewDepth);
                var start = Resolve(level.Start!, none, state);
                if (z <= start)
                {
                    return null;
                }

                var table = PostTable(program, state);
                // 32-bit two's-complement products and differences, as the shader computes them.
                var address = (long)unchecked((int)Resolve(level.BaseOffset!, none, state) -
                                              (int)Resolve(level.BytesPerUnit!, none, state) * (int)(z - start));
                var length = table.Content.ByteLength;
                return level.Alignment == ScenePaletteLightPointerAlignment.RowAligned
                    ? Math.Clamp(address, 0, length - 1)
                    : Math.Clamp(address, 0, length - ScenePaletteLightTable.IndexColumns);
            }
            case ScenePaletteLightPostKind.ChannelTables:
            {
                var start = Resolve(level.Start!, none, state);
                var far = Resolve(level.Far!, none, state);
                if (start == -1 || start >= far)
                {
                    return null;
                }

                if (viewDepth <= start)
                {
                    return null;
                }

                if (viewDepth >= far)
                {
                    return 0;
                }

                var k = 3840f / (far - start);
                var fog = Wrap32((int)(k * (start - viewDepth)) + Resolve(level.Bias!, none, state));
                return (fog & Resolve(level.Mask!, none, state)) >> (int)Resolve(level.LevelShift!, none, state);
            }
            default:
            {
                var z = ScenePaletteLightPoint.FloorBounded(viewDepth);
                var scaled = (long)(unchecked((int)z * (int)Resolve(level.Scale!, none, state)) >>
                                    (int)Resolve(level.LevelShift!, none, state));
                return Math.Clamp(scaled, 0, Resolve(level.LevelMaximum!, none, state));
            }
        }
    }

    /// <summary>Applies the post at a level to a code.</summary>
    /// <param name="program">The program.</param>
    /// <param name="code">The row table's code.</param>
    /// <param name="level">The level from <see cref="PostLevel" />, or null for none.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The post's code.</returns>
    public int ApplyPost(ScenePaletteLightProgram program, int code, long? level, int state)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.Post is null || level is not { } at)
        {
            return code;
        }

        var table = PostTable(program, state);
        switch (program.Post.Kind)
        {
            case ScenePaletteLightPostKind.IndexRemapByPointer:
                if (program.Post.Level.Alignment == ScenePaletteLightPointerAlignment.RowAligned)
                {
                    return table.IndexAt((int)(at >> 8), code & 0xFF);
                }

                return table.Content.Content[(int)at + (code & 0xFF)];
            case ScenePaletteLightPostKind.ChannelTables:
            {
                var f = (int)Math.Clamp(at, 0, 31);
                var value = table.ChannelAt(0, f, (code >> 10) & 31) | table.ChannelAt(1, f, (code >> 5) & 31) |
                            table.ChannelAt(2, f, code & 31);
                return (int)(value & 0xFFFF);
            }
            default:
                return table.CodeAt((int)Math.Clamp(at, 0, table.Rows - 1), code & 0xFFF);
        }
    }

    /// <summary>Decodes a final code to display color.</summary>
    /// <param name="program">The program.</param>
    /// <param name="code">The final code.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The display RGBA8 color, alpha 255.</returns>
    /// <exception cref="InvalidOperationException">The palette does not resolve.</exception>
    public ScenePaletteEntry Decode(ScenePaletteLightProgram program, int code, int state)
    {
        ArgumentNullException.ThrowIfNull(program);
        switch (program.Output.Kind)
        {
            case ScenePaletteLightOutputKind.PaletteEntries:
            {
                var palette = Environment.FindPalette(program.Output.Palette!) ??
                              throw new InvalidOperationException(
                                  $"The palette {program.Output.Palette} does not resolve.");
                return palette.Entry(code & 0xFF, Environment.PaletteOverrides(palette, state));
            }
            case ScenePaletteLightOutputKind.X555Replicated:
                return new ScenePaletteEntry(Widen5((code >> 10) & 31), Widen5((code >> 5) & 31), Widen5(code & 31),
                    255);
            default:
                return new ScenePaletteEntry((byte)(((code >> 8) & 15) * 17), (byte)(((code >> 4) & 15) * 17),
                    (byte)((code & 15) * 17), 255);
        }
    }

    /// <summary>The complete pipeline for one texel at one point: null when the texel is transparent.</summary>
    /// <param name="program">The program.</param>
    /// <param name="texel">The texel index.</param>
    /// <param name="point">The point; under Vertex evaluation it is treated as a vertex (no interpolation).</param>
    /// <param name="state">The state index.</param>
    /// <returns>The display color, or null.</returns>
    public ScenePaletteEntry? Shade(ScenePaletteLightProgram program, int texel, in ScenePaletteLightPoint point,
        int state)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.TransparentIndex == texel)
        {
            return null;
        }

        var row = RowOf(program.Row, Light(program.Row, point, state), point, state);
        var code = Code(program, texel, row, state);
        return Decode(program, ApplyPost(program, code, PostLevel(program, point.ViewDepth, state), state), state);
    }

    /// <summary>Resolves a value at a point in a state.</summary>
    /// <param name="value">The value.</param>
    /// <param name="point">The point.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The integer.</returns>
    /// <exception cref="InvalidOperationException">A scalar or input does not resolve.</exception>
    public long Resolve(ScenePaletteLightValue value, in ScenePaletteLightPoint point, int state)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Literal is { } literal)
        {
            return literal;
        }

        if (value.Scalar is { } scalar)
        {
            return Environment.TryGetScalar(scalar, state, out var resolved)
                ? resolved
                : throw new InvalidOperationException($"The scalar {scalar} does not resolve.");
        }

        return (long)Math.Floor(ReadInput(value.Input!, 0, point));
    }

    /// <summary>Floor division.</summary>
    /// <param name="numerator">The numerator.</param>
    /// <param name="denominator">The nonzero denominator.</param>
    /// <returns>floor(numerator / denominator).</returns>
    public static long FloorDivide(long numerator, long denominator)
    {
        var quotient = numerator / denominator;
        if (numerator % denominator != 0 && numerator < 0 != denominator < 0)
        {
            quotient--;
        }

        return quotient;
    }

    /// <summary>A value wrapped to 32-bit two's complement, as the shader's int arithmetic leaves it.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The low 32 bits, sign extended.</returns>
    public static long Wrap32(long value)
    {
        return unchecked((int)value);
    }

    /// <summary>The octagonal distance max(|a|, |b|) + floor(min(|a|, |b|) / 4).</summary>
    /// <param name="a">The first difference.</param>
    /// <param name="b">The second difference.</param>
    /// <returns>The distance.</returns>
    public static long Octagonal(long a, long b)
    {
        a = Math.Abs(a);
        b = Math.Abs(b);
        return Math.Max(a, b) + Math.Min(a, b) / 4;
    }

    /// <summary>Widens a five-bit channel by bit replication.</summary>
    /// <param name="value">The channel.</param>
    /// <returns>(v &lt;&lt; 3) | (v &gt;&gt; 2).</returns>
    private static byte Widen5(int value)
    {
        return (byte)((value << 3) | (value >> 2));
    }

    /// <summary>Applies one term to the running light value.</summary>
    /// <param name="term">The term.</param>
    /// <param name="row">The row, for TruncateEach saturation.</param>
    /// <param name="light">The running value.</param>
    /// <param name="baseValue">The capped base B.</param>
    /// <param name="point">The point.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The new running value.</returns>
    private long Apply(ScenePaletteLightTerm term, ScenePaletteLightRow row, long light, long baseValue,
        in ScenePaletteLightPoint point, int state)
    {
        switch (term.Kind)
        {
            case ScenePaletteLightTermKind.OctagonalStepRow:
                return light + StepRow(term, point, state);
            case ScenePaletteLightTermKind.OctagonalRampRow:
                return light + RampRow(term, point, state);
            case ScenePaletteLightTermKind.QuadraticFalloff:
                return Quadratic(term, row, light, baseValue, point, state);
            case ScenePaletteLightTermKind.ViewDepthLinear:
            {
                var z = ScenePaletteLightPoint.FloorBounded(point.ViewDepth);
                return light - FloorDivide(Wrap32(z * Resolve(term.Numerator!, point, state)),
                    Resolve(term.Denominator!, point, state));
            }
            default:
            {
                var size = Resolve(term.CellSize!, point, state);
                var cameraFirst = FloorDivide(ScenePaletteLightPoint.FloorBounded(Axis(point.Eye, term.FirstAxis)),
                    size);
                var cameraSecond =
                    FloorDivide(ScenePaletteLightPoint.FloorBounded(Axis(point.Eye, term.SecondAxis)), size);
                var cellFirst = (long)Math.Floor(ReadInput(term.Cell!, 0, point));
                var cellSecond = (long)Math.Floor(ReadInput(term.Cell!, 1, point));
                var distance = Math.Max(Math.Abs(cellFirst - cameraFirst), Math.Abs(cellSecond - cameraSecond));
                return distance < term.Bonuses.Count ? light + term.Bonuses[(int)distance] : light;
            }
        }
    }

    /// <summary>OctagonalStepRow.</summary>
    /// <param name="term">The term.</param>
    /// <param name="point">The point.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The row-valued contribution.</returns>
    private long StepRow(ScenePaletteLightTerm term, in ScenePaletteLightPoint point, int state)
    {
        var threshold = Resolve(term.Threshold!, point, state);
        var unlit = Resolve(term.Unlit!, point, state);
        var penalty = Resolve(term.InnerPenalty!, point, state);
        long side = -1, plane = 0;
        if (term.InnerSide is { } inner)
        {
            side = (long)Math.Floor(ReadInput(inner, 0, point));
            plane = (long)Math.Floor(ReadInput(inner, 1, point));
        }

        var first = ScenePaletteLightPoint.FloorBounded(Axis(point.Position, term.FirstAxis));
        var second = ScenePaletteLightPoint.FloorBounded(Axis(point.Position, term.SecondAxis));
        long? minimum = null;
        foreach (var light in Lights(term, point, state))
        {
            var lightFirst = ScenePaletteLightPoint.FloorBounded(Axis(light.Position, term.FirstAxis));
            var lightSecond = ScenePaletteLightPoint.FloorBounded(Axis(light.Position, term.SecondAxis));
            var d = Octagonal(lightFirst - first, lightSecond - second);
            var r = ScenePaletteLightPoint.FloorBounded(light.Radius);
            var h = r / 2;
            if (d > r)
            {
                continue;
            }

            var v = d < h ? 0 : 1 + (d - h) / Math.Max(1, h / 13);
            if (v >= threshold)
            {
                continue;
            }

            var isInner = side switch
            {
                0 => lightSecond >= plane,
                1 => lightFirst < plane,
                2 => lightSecond < plane,
                3 => lightFirst >= plane,
                _ => false
            };
            if (isInner)
            {
                v = Wrap32(v + penalty);
                if (v >= threshold)
                {
                    v = unlit;
                }
            }

            minimum = minimum is { } current ? Math.Min(current, v) : v;
        }

        return minimum is { } found && found < threshold ? found : unlit;
    }

    /// <summary>OctagonalRampRow.</summary>
    /// <param name="term">The term.</param>
    /// <param name="point">The point.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The row-valued contribution.</returns>
    private long RampRow(ScenePaletteLightTerm term, in ScenePaletteLightPoint point, int state)
    {
        var m = Resolve(term.Initial!, point, state);
        var cap = Resolve(term.Cap!, point, state);
        var scale = Resolve(term.Scale!, point, state);
        var first = ScenePaletteLightPoint.FloorBounded(Axis(point.Position, term.FirstAxis));
        var second = ScenePaletteLightPoint.FloorBounded(Axis(point.Position, term.SecondAxis));
        foreach (var light in Lights(term, point, state))
        {
            var d = Octagonal(ScenePaletteLightPoint.FloorBounded(Axis(light.Position, term.FirstAxis)) - first,
                ScenePaletteLightPoint.FloorBounded(Axis(light.Position, term.SecondAxis)) - second);
            var r = ScenePaletteLightPoint.FloorBounded(light.Radius);
            var h = r / 2;
            if (h == 0)
            {
                continue;
            }

            if (d < h)
            {
                m = 0;
                break;
            }

            if (d < r)
            {
                m = Math.Min(m, FloorDivide(Wrap32(scale * (d - h)), h));
            }
        }

        return Math.Min(m, cap);
    }

    /// <summary>QuadraticFalloff in float32.</summary>
    /// <param name="term">The term.</param>
    /// <param name="row">The row, for TruncateEach saturation.</param>
    /// <param name="light">The running value.</param>
    /// <param name="baseValue">The capped base.</param>
    /// <param name="point">The point.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The new running value.</returns>
    private long Quadratic(ScenePaletteLightTerm term, ScenePaletteLightRow row, long light, long baseValue,
        in ScenePaletteLightPoint point, int state)
    {
        if (term.SkipWhenBaseAtLeast is { } skip && baseValue >= Resolve(skip, point, state))
        {
            return light;
        }

        IReadOnlyList<ScenePaletteLight> source;
        long? range = null;
        Vector3 at;
        if (term.Frame == ScenePaletteLightFrame.Placement)
        {
            source = point.Placement?.Lights ?? [];
            at = new Vector3((float)ReadInput(term.Position!, 0, point), (float)ReadInput(term.Position!, 1, point),
                (float)ReadInput(term.Position!, 2, point));
        }
        else
        {
            (source, range) = StoredLights(term, point, state);
            at = point.Position;
        }

        // A registered ordinal indexes the stored list (the set's, or the placement's); the eye range then applies to
        // the light it names, as to every visited light.
        var visited = new List<ScenePaletteLight>(ScenePaletteLightTerm.MaximumRegistered);
        if (term.Registration is { } registration)
        {
            for (var component = 0; component < registration.ComponentCount; component++)
            {
                var ordinal = (long)Math.Floor(ReadInput(registration, component, point));
                if (ordinal < 0)
                {
                    break;
                }

                if (ordinal < source.Count && InEyeRange(source[(int)ordinal], range, point))
                {
                    visited.Add(source[(int)ordinal]);
                }
            }
        }
        else
        {
            foreach (var lamp in source)
            {
                if (InEyeRange(lamp, range, point))
                {
                    visited.Add(lamp);
                }
            }
        }

        var count = visited.Count;
        var squared = new float[count];
        for (var index = 0; index < count; index++)
        {
            var position = visited[index].Position;
            var dx = position.X - at.X;
            var dy = position.Y - at.Y;
            var dz = position.Z - at.Z;
            var xy = dx * dx + dy * dy;
            squared[index] = xy + dz * dz;
        }

        var permute = term.DistancePermutation.Count == count && count > 0;
        float sum = 0;
        var running = light;
        for (var index = 0; index < count; index++)
        {
            var lamp = visited[index];
            var d2 = squared[permute ? term.DistancePermutation[index] : index];
            var r2 = (float)lamp.RadiusSquared;
            var inside = term.RangeTest == SceneCompareFunction.Less ? d2 < r2 : d2 <= r2;
            if (!inside)
            {
                continue;
            }

            var falloff = (float)lamp.Slope * d2;
            var contribution = (float)lamp.Intensity - falloff;
            if (term.Accumulation == ScenePaletteLightAccumulation.SumThenTruncate)
            {
                sum = contribution + sum;
                continue;
            }

            running = Wrap32(running + (int)contribution);
            if (row.Maximum is { } maximum && running > maximum)
            {
                running = maximum;
            }
        }

        return term.Accumulation == ScenePaletteLightAccumulation.SumThenTruncate ? light + (int)sum : running;
    }

    /// <summary>The lights a term visits: the set's lights (eye lights at the eye) in list order, within EyeRange.</summary>
    /// <param name="term">The term.</param>
    /// <param name="point">The point, for the eye.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The lights with eye-attached positions resolved.</returns>
    /// <exception cref="InvalidOperationException">The set does not resolve.</exception>
    private IEnumerable<ScenePaletteLight> Lights(ScenePaletteLightTerm term, ScenePaletteLightPoint point, int state)
    {
        var (lights, range) = StoredLights(term, point, state);
        foreach (var light in lights)
        {
            if (InEyeRange(light, range, point))
            {
                yield return light;
            }
        }
    }

    /// <summary>The set's stored lights in list order, eye lights at the eye, before the eye range, and that range.</summary>
    /// <param name="term">The term.</param>
    /// <param name="point">The point, for the eye.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The resolved lights (none when the state disables the set) and the set's eye range.</returns>
    /// <exception cref="InvalidOperationException">The set does not resolve.</exception>
    private (IReadOnlyList<ScenePaletteLight> Lights, long? EyeRange) StoredLights(ScenePaletteLightTerm term,
        in ScenePaletteLightPoint point, int state)
    {
        if (!Environment.TryGetLightSet(term.LightSet!, state, out var set))
        {
            throw new InvalidOperationException($"The light set {term.LightSet} does not resolve.");
        }

        if (set is null)
        {
            return (Array.Empty<ScenePaletteLight>(), null);
        }

        var resolved = new ScenePaletteLight[set.Lights.Count];
        for (var index = 0; index < resolved.Length; index++)
        {
            var light = set.Lights[index];
            resolved[index] = light.Attachment == ScenePaletteLightAttachment.Eye
                ? new ScenePaletteLight(point.Eye + light.Position, light.Radius, light.RadiusSquared, light.Intensity,
                    light.Slope)
                : light;
        }

        return (resolved, set.EyeRange);
    }

    /// <summary>Whether a resolved light lies strictly within an eye range (always, without one).</summary>
    /// <param name="light">The resolved light.</param>
    /// <param name="range">The eye range, or null.</param>
    /// <param name="point">The point, for the eye.</param>
    /// <returns>True when the light is visited.</returns>
    private static bool InEyeRange(ScenePaletteLight light, long? range, in ScenePaletteLightPoint point)
    {
        return range is not { } limit ||
               Octagonal(ScenePaletteLightPoint.FloorBounded(light.Position.X) -
                         ScenePaletteLightPoint.FloorBounded(point.Eye.X),
                   ScenePaletteLightPoint.FloorBounded(light.Position.Z) -
                   ScenePaletteLightPoint.FloorBounded(point.Eye.Z)) < limit;
    }

    /// <summary>The post's table in a state.</summary>
    /// <param name="program">The program.</param>
    /// <param name="state">The state index.</param>
    /// <returns>The table.</returns>
    /// <exception cref="InvalidOperationException">The table does not resolve.</exception>
    private ScenePaletteLightTable PostTable(ScenePaletteLightProgram program, int state)
    {
        return Environment.FindTable(program.Post!.Table, state) ??
               throw new InvalidOperationException($"The table {program.Post.Table} does not resolve.");
    }

    /// <summary>Reads one input component.</summary>
    /// <param name="input">The input.</param>
    /// <param name="offset">The component offset within the selection.</param>
    /// <param name="point">The point.</param>
    /// <returns>The raw component.</returns>
    /// <exception cref="InvalidOperationException">The point carries no inputs.</exception>
    private static double ReadInput(ScenePaletteLightInput input, int offset, in ScenePaletteLightPoint point)
    {
        return point.Inputs is { } inputs
            ? inputs(input, input.FirstComponent + offset)
            : throw new InvalidOperationException($"The input {input.Name} has no value at this point.");
    }

    /// <summary>One coordinate of a vector.</summary>
    /// <param name="value">The vector.</param>
    /// <param name="axis">The axis.</param>
    /// <returns>The coordinate.</returns>
    private static float Axis(Vector3 value, ScenePaletteLightAxis axis)
    {
        return axis switch
        {
            ScenePaletteLightAxis.X => value.X,
            ScenePaletteLightAxis.Y => value.Y,
            _ => value.Z
        };
    }
}
