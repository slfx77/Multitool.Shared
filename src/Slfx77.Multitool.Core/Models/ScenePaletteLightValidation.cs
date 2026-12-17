// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks palette light programs against their materials, documents and environments.</summary>
/// <remarks>
///     <para>
///         The rules (docs/palette-light-tables.md): V2 the portable material, V3 the base PNG, V4 the inputs, V5 the
///         table
///         chains and every state's reachable rows, V6 the integer bounds, V9 the environment id. V7 (sky and billboard
///         nodes) and the per-placement half of V4 need the composed node graph and are checked by the route's plan; V8's
///         arena budget is the route's.
///     </para>
///     <para>
///         <see cref="CheckDocument" /> reads every attribute stream a program selects (proportional to triangles), so a
///         consumer runs it in its off-thread preparation; <see cref="CheckBindings" /> reads only per-primitive facts
///         (proportional to primitives times inputs) and is what a route factory runs.
///     </para>
/// </remarks>
public static class ScenePaletteLightValidation
{
    /// <summary>The bound of every literal and scalar: the shader evaluates in 32-bit integers.</summary>
    public const long ValueBound = int.MaxValue;

    /// <summary>The bound of every light coordinate and radius: no integer product overflows.</summary>
    public const double CoordinateBound = 1 << 24;

    /// <summary>The most Int32 Vertex streams one program binds.</summary>
    public const int MaximumIntegerVertexStreams = 2;

    /// <summary>An unbounded range.</summary>
    private static (double Low, double High) Unbounded => (double.NegativeInfinity, double.PositiveInfinity);

    /// <summary>Runs every document rule, reading the selected streams, and throws on the first problems.</summary>
    /// <param name="document">The document.</param>
    /// <param name="resolve">Resolves an environment id.</param>
    /// <exception cref="InvalidDataException">A rule fails; the message lists every problem found.</exception>
    public static void Validate(ModelDocument document, Func<string, ScenePaletteLightEnvironment?> resolve)
    {
        var problems = CheckDocument(document, resolve);
        if (problems.Count != 0)
        {
            throw new InvalidDataException(string.Join(" ", problems));
        }
    }

    /// <summary>Runs every document rule, reading the selected streams.</summary>
    /// <param name="document">The document.</param>
    /// <param name="resolve">Resolves an environment id.</param>
    /// <returns>The problems, each naming the material.</returns>
    public static IReadOnlyList<string> CheckDocument(ModelDocument document,
        Func<string, ScenePaletteLightEnvironment?> resolve)
    {
        return Check(document, resolve, true);
    }

    /// <summary>Runs the per-primitive rules a route factory needs (V2, V4, V9), without reading stream contents.</summary>
    /// <param name="document">The document.</param>
    /// <param name="resolve">Resolves an environment id.</param>
    /// <returns>The problems, each naming the material.</returns>
    public static IReadOnlyList<string> CheckBindings(ModelDocument document,
        Func<string, ScenePaletteLightEnvironment?> resolve)
    {
        return Check(document, resolve, false);
    }

    /// <summary>Checks one environment's integer bounds (V6) and its referenced light radii.</summary>
    /// <param name="environment">The environment.</param>
    /// <returns>The problems.</returns>
    public static IReadOnlyList<string> CheckEnvironment(ScenePaletteLightEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        var problems = new List<string>();
        foreach (var (key, value) in environment.Scalars)
        {
            CheckValue(value, $"scalar {key}", problems);
        }

        foreach (var state in environment.States)
        {
            foreach (var (key, value) in state.Scalars)
            {
                CheckValue(value, $"state {state.Id} scalar {key}", problems);
            }
        }

        foreach (var set in environment.LightSets)
        {
            foreach (var light in set.Lights)
            {
                CheckLight(light, $"light set {set.Id}", problems);
            }
        }

        foreach (var placement in environment.Placements)
        {
            foreach (var light in placement.Lights)
            {
                CheckLight(light, $"placement {placement.InstanceId:X16}#{placement.Ordinal}", problems);
            }
        }

        return problems;
    }

    /// <summary>Checks the programmed materials of a document.</summary>
    /// <param name="document">The document.</param>
    /// <param name="resolve">Resolves an environment id.</param>
    /// <param name="contents">Whether stream contents are read (V3 digest, V5 reach).</param>
    /// <returns>The problems.</returns>
    private static List<string> Check(ModelDocument document, Func<string, ScenePaletteLightEnvironment?> resolve,
        bool contents)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(resolve);
        var problems = new List<string>();
        var checkedEnvironments = new HashSet<ScenePaletteLightEnvironment>();
        for (var materialIndex = 0; materialIndex < document.Materials.Count; materialIndex++)
        {
            var material = document.Materials[materialIndex];
            if (material.Source?.PaletteLight is not { } program)
            {
                continue;
            }

            var label = $"Palette light material {materialIndex} ({material.Name})";
            var environment = resolve(program.Environment);
            if (environment is null)
            {
                problems.Add($"{label} names the environment {program.Environment}, which does not resolve.");
                continue;
            }

            if (contents && checkedEnvironments.Add(environment))
            {
                problems.AddRange(CheckEnvironment(environment));
            }

            CheckMaterial(document, material, program, label, contents, problems);
            CheckProgram(program, environment, label, problems);
            var primitives = new List<ScenePrimitive>();
            foreach (var mesh in document.Meshes)
            {
                foreach (var primitive in mesh.Primitives)
                {
                    if (primitive.MaterialIndex != materialIndex)
                    {
                        continue;
                    }

                    primitives.Add(primitive);
                    CheckPrimitive(primitive, program, $"{label}, mesh {mesh.Name}", problems);
                }
            }

            if (contents)
            {
                CheckReach(program, environment, primitives, label, problems);
            }
        }

        return problems;
    }

    /// <summary>V2 and V3: the portable material and its base PNG.</summary>
    private static void CheckMaterial(ModelDocument document, SceneMaterial material,
        ScenePaletteLightProgram program, string label, bool contents, List<string> problems)
    {
        var keyed = program.TransparentIndex is not null;
        if (!material.Unlit || material.BaseColor != Vector4.One ||
            material.AlphaMode != (keyed ? SceneAlphaMode.Mask : SceneAlphaMode.Opaque) ||
            material.RenderState?.ViewDepthOffset is not null)
        {
            problems.Add(
                $"{label} must be unlit with base color one, {(keyed ? "Mask" : "Opaque")} alpha and no view-depth offset.");
        }

        if (material.Texture is not { } texture || texture.ImageIndex >= document.Images.Count)
        {
            problems.Add($"{label} has no base texture.");
            return;
        }

        // The route samples UV0 untransformed through the factory's one layer; any other binding or source shape would
        // let the route and the stock fallback (and every writer) sample different texels.
        if (texture.TextureCoordinateSet != 0 || texture.Transform is not null)
        {
            problems.Add($"{label}'s base texture must read texture coordinate set 0 with no transform.");
        }

        if (material.Source is not { } source || source.LayerStack is not null || source.Layers.Count != 1 ||
            source.Layers[0] != ScenePaletteLightMaterials.BaseLayer(texture))
        {
            problems.Add(
                $"{label}'s source must be the factory's: one identity BaseColor layer over the base binding.");
        }

        if (!contents)
        {
            return;
        }

        var image = document.Images[texture.ImageIndex];
        var bytes = image.LegacyContent;
        if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != program.BaseImageDigest)
        {
            problems.Add($"{label}'s base image does not have the program's digest {program.BaseImageDigest}.");
            return;
        }

        try
        {
            var decoded = ScenePaletteIndexImage.Decode(bytes);
            if (program.TransparentIndex is { } transparent)
            {
                for (var index = 0; index < decoded.Palette.Count; index++)
                {
                    var alpha = decoded.Palette[index].A;
                    if (index == transparent != (alpha == 0) || (alpha != 0 && alpha != 255))
                    {
                        problems.Add($"{label}'s base PNG tRNS does not key exactly index {transparent}.");
                        break;
                    }
                }
            }
        }
        catch (InvalidDataException exception)
        {
            problems.Add($"{label}'s base image is not an admitted palettized PNG: {exception.Message}");
        }
    }

    /// <summary>V1, V5 chains, V6 values and the environment references of a program.</summary>
    private static void CheckProgram(ScenePaletteLightProgram program, ScenePaletteLightEnvironment environment,
        string label, List<string> problems)
    {
        if (!environment.Images.ContainsKey(program.BaseImageDigest))
        {
            problems.Add($"{label}'s environment holds no decoded index image {program.BaseImageDigest}.");
        }

        var row = program.Row;
        var evaluation = row.Evaluation;
        foreach (var value in program.Values())
        {
            if (value.Literal is { } literal)
            {
                CheckValue(literal, $"{label} literal", problems);
            }

            if (value.Scalar is { } scalar)
            {
                for (var state = 0; state < environment.States.Count; state++)
                {
                    if (!environment.TryGetScalar(scalar, state, out _))
                    {
                        problems.Add(
                            $"{label} reads the scalar {scalar}, which does not resolve in state {environment.States[state].Id}.");
                    }
                }
            }
        }

        if (program.Post is { } post && post.Level.Values().Any(static value => value.Input is not null))
        {
            problems.Add($"{label}'s post reads an input; posts read literals and scalars.");
        }

        foreach (var term in row.Terms)
        {
            if (term.LightSet is { } set && !environment.TryGetLightSet(set, 0, out _))
            {
                problems.Add($"{label} reads the light set {set}, which does not resolve.");
            }

            if (term.Kind == ScenePaletteLightTermKind.OctagonalRampRow && term.LightSet is { } ramp &&
                environment.LightSets.FirstOrDefault(found => found.Id == ramp) is { } rampSet &&
                rampSet.Lights.Any(static light => Math.Floor(light.Radius) < 2))
            {
                problems.Add($"{label}'s ramp row reads a light with radius below 2 (h = 0).");
            }

            for (var state = 0; state < environment.States.Count; state++)
            {
                if (term.Kind == ScenePaletteLightTermKind.ViewDepthLinear &&
                    Resolved(term.Denominator!, environment, state) is 0)
                {
                    problems.Add($"{label}'s view-depth term divides by zero.");
                }

                if (term.Kind == ScenePaletteLightTermKind.ChebyshevGridBonus &&
                    Resolved(term.CellSize!, environment, state) is <= 0)
                {
                    problems.Add($"{label}'s grid bonus needs a positive cell size.");
                }
            }
        }

        if (evaluation == ScenePaletteLightEvaluation.Instance && program.Inputs().Any())
        {
            problems.Add($"{label}: Instance evaluation reads literals and scalars only.");
        }

        if (program.Post?.Evaluation == ScenePaletteLightEvaluation.Instance &&
            evaluation != ScenePaletteLightEvaluation.Instance && evaluation != ScenePaletteLightEvaluation.Constant)
        {
            problems.Add($"{label}: an Instance post needs Instance or Constant row evaluation.");
        }

        CheckChains(program, environment, label, problems);
    }

    /// <summary>V5 table chains in every state.</summary>
    private static void CheckChains(ScenePaletteLightProgram program, ScenePaletteLightEnvironment environment,
        string label, List<string> problems)
    {
        for (var state = 0; state < environment.States.Count; state++)
        {
            var stateLabel = $"{label} in state {environment.States[state].Id}";
            ScenePaletteLightTable? rowTable = null;
            if (program.RowTable is { } rowId)
            {
                rowTable = environment.FindTable(rowId, state);
                if (rowTable is null)
                {
                    problems.Add($"{stateLabel} names the row table {rowId}, which does not resolve.");
                    continue;
                }
            }

            var domain = rowTable is null
                ? 0
                : rowTable.Layout switch
                {
                    ScenePaletteLightTableLayout.IndexRemap => 0,
                    ScenePaletteLightTableLayout.ColorCodes when rowTable.CodeFormat == ScenePaletteLightCodeFormat.X555
                        => 1,
                    ScenePaletteLightTableLayout.ColorCodes => 2,
                    _ => -1
                };
            if (domain < 0)
            {
                problems.Add($"{stateLabel}'s row table must be IndexRemap or ColorCodes.");
                continue;
            }

            if (program.Post is { } post)
            {
                var postTable = environment.FindTable(post.Table, state);
                var expected = domain switch
                {
                    0 => (ScenePaletteLightPostKind.IndexRemapByPointer, ScenePaletteLightTableLayout.IndexRemap),
                    1 => (ScenePaletteLightPostKind.ChannelTables, ScenePaletteLightTableLayout.ChannelTables),
                    _ => (ScenePaletteLightPostKind.PackedCodes, ScenePaletteLightTableLayout.PackedCodes)
                };
                if (postTable is null)
                {
                    problems.Add($"{stateLabel} names the post table {post.Table}, which does not resolve.");
                }
                else if (post.Kind != expected.Item1 || postTable.Layout != expected.Item2)
                {
                    problems.Add($"{stateLabel}'s post does not chain from its row table's code domain.");
                }
            }

            var output = domain switch
            {
                0 => ScenePaletteLightOutputKind.PaletteEntries,
                1 => ScenePaletteLightOutputKind.X555Replicated,
                _ => ScenePaletteLightOutputKind.Rgb444Times17
            };
            if (program.Output.Kind != output)
            {
                problems.Add($"{stateLabel}'s output does not decode its code domain ({output} expected).");
            }
            else if (output == ScenePaletteLightOutputKind.PaletteEntries &&
                     environment.FindPalette(program.Output.Palette!) is null)
            {
                problems.Add($"{stateLabel} names the palette {program.Output.Palette}, which does not resolve.");
            }
        }
    }

    /// <summary>V4: the primitive's streams and the evaluation's input domains.</summary>
    private static void CheckPrimitive(ScenePrimitive primitive, ScenePaletteLightProgram program, string label,
        List<string> problems)
    {
        var evaluation = program.Row.Evaluation;
        var triangles = primitive.Indices.Count / 3;
        var integerStreams = new HashSet<string>(StringComparer.Ordinal);
        var positionStreams = new HashSet<string>(StringComparer.Ordinal);
        var preClamp = new HashSet<ScenePaletteLightInput>(ReferenceEqualityComparer.Instance);
        foreach (var term in program.Row.Base)
        {
            if (term.Value.Input is { } input)
            {
                preClamp.Add(input);
            }
        }

        foreach (var term in program.Row.Terms)
        {
            foreach (var input in term.Inputs())
            {
                preClamp.Add(input);
            }
        }

        if (primitive.SkinInfluences is not null || primitive.MorphTargets.Count != 0)
        {
            problems.Add($"{label}: skinned and morphed primitives are refused.");
        }

        foreach (var input in program.Inputs())
        {
            var position = program.Row.Terms.Any(term => ReferenceEquals(term.Position, input));
            switch (input.Domain)
            {
                case ScenePaletteLightInputDomain.Vertex:
                    if (position)
                    {
                        if (evaluation is not (ScenePaletteLightEvaluation.Pixel or ScenePaletteLightEvaluation.Vertex))
                        {
                            problems.Add($"{label}: a mesh-frame position needs Pixel or Vertex evaluation.");
                        }

                        positionStreams.Add(input.Name);
                    }
                    else if (evaluation != ScenePaletteLightEvaluation.Vertex ||
                             input.ComponentType != SceneAttributeComponentType.Int32)
                    {
                        problems.Add(
                            $"{label}: the Vertex input {input.Name} must be Int32 under Vertex evaluation, or a mesh-frame position.");
                    }
                    else
                    {
                        integerStreams.Add(input.Name);
                    }

                    RequireStream(primitive, input, SceneAttributeDomain.Vertex, primitive.Vertices.Count, label,
                        problems);
                    break;
                case ScenePaletteLightInputDomain.Face:
                    if (evaluation == ScenePaletteLightEvaluation.Vertex && preClamp.Contains(input))
                    {
                        problems.Add(
                            $"{label}: under Vertex evaluation the Face input {input.Name} is admitted only after the clamp.");
                    }

                    RequireStream(primitive, input, SceneAttributeDomain.Face, triangles, label, problems);
                    if (primitive.Faces is not { } faces || faces.FaceCount != triangles ||
                        faces.FaceSizes.Any(static size => size != 3) ||
                        !faces.CornerIndices.SequenceEqual(primitive.Indices))
                    {
                        problems.Add($"{label}: a Face input needs a face list that is exactly the triangle list.");
                    }

                    break;
                default:
                    if (evaluation == ScenePaletteLightEvaluation.Vertex && preClamp.Contains(input))
                    {
                        problems.Add(
                            $"{label}: under Vertex evaluation the PlacementFace input {input.Name} is admitted only after the clamp.");
                    }

                    break;
            }
        }

        if (integerStreams.Count > MaximumIntegerVertexStreams || positionStreams.Count > 1)
        {
            problems.Add($"{label} binds more than two Int32 Vertex streams or more than one position stream.");
        }
    }

    /// <summary>Requires exactly one raw stream for an input.</summary>
    private static void RequireStream(ScenePrimitive primitive, ScenePaletteLightInput input,
        SceneAttributeDomain domain, int count, string label, List<string> problems)
    {
        var matches = primitive.Attributes.Where(stream =>
            string.Equals(stream.Name, input.Name, StringComparison.Ordinal) && stream.Domain == domain).ToArray();
        if (matches.Length != 1)
        {
            problems.Add(
                $"{label}: the {input.Domain} input {input.Name} needs exactly one {domain}-domain stream of that name.");
            return;
        }

        var stream = matches[0];
        if (stream.ComponentType != input.ComponentType || stream.Normalized ||
            stream.Components < input.FirstComponent + input.ComponentCount || stream.Count != count ||
            (domain == SceneAttributeDomain.Vertex &&
             stream.Components > ScenePaletteLightInput.MaximumVertexComponents))
        {
            problems.Add(
                $"{label}: the stream {input.Name} must be a raw {input.ComponentType} stream with the selected components and one tuple per {(domain == SceneAttributeDomain.Vertex ? "vertex" : "triangle")}.");
        }
    }

    /// <summary>V5 reach: every state's rows below RawFrom lie inside the row table.</summary>
    private static void CheckReach(ScenePaletteLightProgram program, ScenePaletteLightEnvironment environment,
        List<ScenePrimitive> primitives, string label, List<string> problems)
    {
        if (program.RowTable is null)
        {
            return;
        }

        var row = program.Row;
        for (var state = 0; state < environment.States.Count; state++)
        {
            var table = environment.FindTable(program.RowTable, state);
            if (table is null)
            {
                continue;
            }

            var light = Sum(row.Base.Select(term => Shift(Range(term.Value, environment, state, primitives),
                term.Shift)));
            if (row.BaseMaximum is { } cap)
            {
                light = (Math.Min(light.Low, cap), Math.Min(light.High, cap));
            }

            foreach (var term in row.Terms)
            {
                light = Add(light, TermRange(term, environment, state));
            }

            if (row.Minimum is { } low)
            {
                light = (Math.Max(light.Low, low), Math.Max(light.High, low));
            }

            if (row.Maximum is { } high)
            {
                light = (Math.Min(light.Low, high), Math.Min(light.High, high));
            }

            var offset = Range(row.Offset, environment, state, primitives);
            var rows = Add(
                (Math.Floor(light.Low / Math.Pow(2, row.Shift)), Math.Floor(light.High / Math.Pow(2, row.Shift))),
                offset);
            if (row.RawFrom is { } raw)
            {
                if (rows.Low >= raw)
                {
                    continue;
                }

                rows = (rows.Low, Math.Min(rows.High, raw - 1));
            }

            if (!double.IsFinite(rows.Low) || !double.IsFinite(rows.High))
            {
                problems.Add($"{label} has unbounded rows in state {environment.States[state].Id}; declare the clamp.");
            }
            else if (rows.Low < 0 || rows.High >= table.Rows)
            {
                problems.Add(
                    $"{label} reaches rows {rows.Low} to {rows.High} of {table.Rows} in state {environment.States[state].Id}.");
            }
        }
    }

    /// <summary>A value's range over every point.</summary>
    private static (double Low, double High) Range(ScenePaletteLightValue value,
        ScenePaletteLightEnvironment environment, int state, List<ScenePrimitive> primitives)
    {
        if (value.Literal is { } literal)
        {
            return (literal, literal);
        }

        if (value.Scalar is { } scalar)
        {
            return environment.TryGetScalar(scalar, state, out var resolved) ? (resolved, resolved) : Unbounded;
        }

        var input = value.Input!;
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        if (input.Domain == ScenePaletteLightInputDomain.PlacementFace)
        {
            foreach (var placement in environment.Placements)
            {
                foreach (var stream in placement.Streams.Where(stream => stream.Name == input.Name))
                {
                    for (var index = input.FirstComponent; index < stream.Values.Count; index += stream.Components)
                    {
                        low = Math.Min(low, stream.Values[index]);
                        high = Math.Max(high, stream.Values[index]);
                    }
                }
            }
        }
        else
        {
            var domain = input.Domain == ScenePaletteLightInputDomain.Vertex
                ? SceneAttributeDomain.Vertex
                : SceneAttributeDomain.Face;
            foreach (var primitive in primitives)
            {
                foreach (var stream in primitive.Attributes)
                {
                    if (stream.Name != input.Name || stream.Domain != domain)
                    {
                        continue;
                    }

                    for (var tuple = 0; tuple < stream.Count; tuple++)
                    {
                        var bytes = stream.GetTupleBytes(tuple);
                        if (bytes.Length < (input.FirstComponent + 1) * 4)
                        {
                            continue;
                        }

                        double component = stream.ComponentType == SceneAttributeComponentType.Int32
                            ? BinaryPrimitives.ReadInt32LittleEndian(bytes[(input.FirstComponent * 4)..])
                            : Math.Floor(BinaryPrimitives.ReadSingleLittleEndian(bytes[(input.FirstComponent * 4)..]));
                        low = Math.Min(low, component);
                        high = Math.Max(high, component);
                    }
                }
            }
        }

        return low > high ? (0, 0) : (low, high);
    }

    /// <summary>A term's contribution range.</summary>
    private static (double Low, double High) TermRange(ScenePaletteLightTerm term,
        ScenePaletteLightEnvironment environment, int state)
    {
        switch (term.Kind)
        {
            case ScenePaletteLightTermKind.OctagonalStepRow:
            {
                var threshold = Resolved(term.Threshold!, environment, state) ?? double.PositiveInfinity;
                var unlit = Resolved(term.Unlit!, environment, state) ?? double.NaN;
                return double.IsNaN(unlit) ? Unbounded : (Math.Min(0, unlit), Math.Max(threshold - 1, unlit));
            }
            case ScenePaletteLightTermKind.OctagonalRampRow:
            {
                var initial = Resolved(term.Initial!, environment, state) ?? double.NaN;
                var cap = Resolved(term.Cap!, environment, state) ?? double.NaN;
                var scale = Resolved(term.Scale!, environment, state) ?? double.NaN;
                if (double.IsNaN(initial) || double.IsNaN(cap) || double.IsNaN(scale) || scale < 0)
                {
                    return Unbounded;
                }

                var high = Math.Min(initial, cap);
                return (Math.Min(0, high), Math.Max(0, high));
            }
            case ScenePaletteLightTermKind.ChebyshevGridBonus:
                return (Math.Min(0, term.Bonuses.Min()), Math.Max(0, term.Bonuses.Max()));
            default:
                return Unbounded;
        }
    }

    /// <summary>Resolves a literal or scalar, or null for an input.</summary>
    private static double? Resolved(ScenePaletteLightValue value, ScenePaletteLightEnvironment environment, int state)
    {
        if (value.Literal is { } literal)
        {
            return literal;
        }

        if (value.Scalar is { } scalar && environment.TryGetScalar(scalar, state, out var resolved))
        {
            return resolved;
        }

        return null;
    }

    /// <summary>Adds two ranges.</summary>
    private static (double Low, double High) Add((double Low, double High) a, (double Low, double High) b)
    {
        return (a.Low + b.Low, a.High + b.High);
    }

    /// <summary>Sums ranges.</summary>
    private static (double Low, double High) Sum(IEnumerable<(double Low, double High)> ranges)
    {
        (double Low, double High) total = (0, 0);
        foreach (var range in ranges)
        {
            total = Add(total, range);
        }

        return total;
    }

    /// <summary>Shifts a range left.</summary>
    private static (double Low, double High) Shift((double Low, double High) range, int shift)
    {
        var factor = Math.Pow(2, shift);
        return (range.Low * factor, range.High * factor);
    }

    /// <summary>Checks a 32-bit value.</summary>
    private static void CheckValue(long value, string label, List<string> problems)
    {
        if (value is > ValueBound or < -ValueBound)
        {
            problems.Add($"The {label} exceeds the 32-bit evaluation range.");
        }
    }

    /// <summary>Checks a light's coordinate and radius bounds.</summary>
    private static void CheckLight(ScenePaletteLight light, string label, List<string> problems)
    {
        if (Math.Abs(light.Position.X) >= CoordinateBound || Math.Abs(light.Position.Y) >= CoordinateBound ||
            Math.Abs(light.Position.Z) >= CoordinateBound || light.Radius >= CoordinateBound ||
            Math.Abs(light.RadiusSquared) >= float.MaxValue || Math.Abs(light.Intensity) >= float.MaxValue ||
            Math.Abs(light.Slope) >= float.MaxValue)
        {
            problems.Add($"A light of {label} exceeds the integer bound 2^24 or the float32 range.");
        }
    }
}
