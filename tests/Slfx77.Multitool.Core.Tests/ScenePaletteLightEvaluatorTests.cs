// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePaletteLightFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Pins every term kind, the clamp order, the state selector, the posts and the outputs with near misses.</summary>
public sealed class ScenePaletteLightEvaluatorTests
{
    private static readonly ScenePaletteLightValue T14 = ScenePaletteLightValue.FromLiteral(14);
    private static readonly ScenePaletteLightValue U13 = ScenePaletteLightValue.FromLiteral(13);

    /// <summary>A light at exactly half its radius gives row 1, not 0 (the step starts at h).</summary>
    [Fact]
    public void StepRowAtHalfRadiusIsOne()
    {
        Assert.Equal(1, StepRow(new Vector3(160, 0, 0), Vector3.Zero, 320));
    }

    /// <summary>The octagonal distance of (200, 40) is 210, row 5; the Euclidean near miss (203) would give 4.</summary>
    [Fact]
    public void StepRowUsesTheOctagonalDistance()
    {
        Assert.Equal(5, StepRow(new Vector3(200, 0, 40), Vector3.Zero, 320));
        var euclidean = (long)Math.Floor(Math.Sqrt(200 * 200 + 40 * 40));
        Assert.Equal(4, 1 + (euclidean - 160) / 12);
    }

    /// <summary>A light whose own row reaches the threshold contributes nothing; no light gives the unlit row.</summary>
    [Fact]
    public void StepRowSkipsLightsAtTheThresholdAndDefaultsToUnlit()
    {
        Assert.Equal(13, StepRow(new Vector3(200, 0, 40), Vector3.Zero, 320, threshold: 3));
        Assert.Equal(13, StepRow(null, Vector3.Zero, 320));
    }

    /// <summary>A light on the inner side adds the penalty, and becomes the unlit row when that reaches the threshold.</summary>
    [Fact]
    public void StepRowInnerSidePenalty()
    {
        Assert.Equal(13, StepRow(new Vector3(200, 0, 40), Vector3.Zero, 320, penalty: 8, unlit: 11, side: (1, 300)));
        Assert.Equal(11, StepRow(new Vector3(200, 0, 40), Vector3.Zero, 320, penalty: 9, unlit: 11, side: (1, 300)));
        // Near miss: the light outside the plane (x 200 is not >= 300 for side 3) keeps its own row.
        Assert.Equal(5, StepRow(new Vector3(200, 0, 40), Vector3.Zero, 320, penalty: 9, unlit: 11, side: (3, 300)));
    }

    /// <summary>The eye range is strict: a light at octagonal distance 2,048 from the eye is excluded, 2,047 included.</summary>
    [Fact]
    public void EyeRangeIsStrict()
    {
        // The evaluation point sits on the light; only the light's distance from the eye (at the origin) decides.
        Assert.Equal(13, StepRow(new Vector3(2048, 0, 0), new Vector3(2048, 0, 0), 320, eyeRange: 2048));
        Assert.Equal(0, StepRow(new Vector3(2047, 0, 0), new Vector3(2047, 0, 0), 320, eyeRange: 2048));
        // Near miss: at most 2,048 would include the first light, which then draws row 0.
        Assert.Equal(0, StepRow(new Vector3(2048, 0, 0), new Vector3(2048, 0, 0), 320, eyeRange: 2049));
    }

    /// <summary>An unlit floor is the ramp's initial 13, not its cap 14; a dawn cap applies; d below h ends at 0.</summary>
    [Fact]
    public void RampRow()
    {
        Assert.Equal(13, EvaluateRampRow(null, 14));
        Assert.Equal(5, EvaluateRampRow(null, 5));
        Assert.Equal(0, EvaluateRampRow(new Vector3(100, 0, 0), 14));
        Assert.Equal(6, EvaluateRampRow(new Vector3(240, 0, 0), 14));
    }

    /// <summary>Exchanging the second and third distances changes the truncated sum (157 against 141).</summary>
    [Fact]
    public void QuadraticDistancePermutation()
    {
        ScenePaletteLight[] lights =
        [
            new(Vector3.Zero, 1000), new(new Vector3(3, 0, 0), 1000, intensity: 100, slope: 1),
            new(new Vector3(5, 0, 0), 1000, intensity: 100, slope: 2), new(Vector3.Zero, 1000),
            new(Vector3.Zero, 1000)
        ];
        Assert.Equal(157, Quadratic(lights, permutation: [0, 2, 1, 3, 4]));
        Assert.Equal(141, Quadratic(lights));
    }

    /// <summary>The sum truncates (10.6 gives 10, not the rounded 11); d^2 = r^2 counts only under LessEqual.</summary>
    [Fact]
    public void QuadraticTruncatesAndTestsTheRange()
    {
        Assert.Equal(10, Quadratic([new ScenePaletteLight(Vector3.Zero, 10, intensity: 10.6)]));
        ScenePaletteLight[] edge = [new(new Vector3(3, 0, 0), 3, intensity: 7)];
        Assert.Equal(7, Quadratic(edge));
        Assert.Equal(0, Quadratic(edge, SceneCompareFunction.Less));
    }

    /// <summary>A base at the skip value adds no light; one below it does; TruncateEach saturates at the maximum.</summary>
    [Fact]
    public void QuadraticSkipAndSaturation()
    {
        ScenePaletteLight[] lights = [new(Vector3.Zero, 10, intensity: 10)];
        Assert.Equal(0x3F00, Quadratic(lights, baseValue: 0x3F00, skip: 0x3F00));
        Assert.Equal(0x3EFF + 10, Quadratic(lights, baseValue: 0x3EFF, skip: 0x3F00));
        ScenePaletteLight[] two = [new(Vector3.Zero, 10, intensity: 10), new(Vector3.Zero, 10, intensity: 10)];
        Assert.Equal(15, Quadratic(two, accumulation: ScenePaletteLightAccumulation.TruncateEach, maximum: 15));
    }

    /// <summary>
    ///     A World-frame registration indexes the set's stored list and then applies the eye range to the light it
    ///     names, as the shader does. Ordinal 1 names the in-range light 1 although light 0 is outside the range (near
    ///     miss: indexing the range-filtered list finds no light 1 and gives 0); ordinal 0 names the out-of-range light
    ///     0, which contributes nothing although the evaluation point is inside its radius (near miss: no eye-range test
    ///     on a registered light gives its 50).
    /// </summary>
    [Fact]
    public void RegistrationIndexesTheStoredListThenTestsTheEyeRange()
    {
        var registration = new ScenePaletteLightInput("lights", ScenePaletteLightInputDomain.Face,
            SceneAttributeComponentType.Int32);
        var term = ScenePaletteLightTerm.QuadraticFalloff("lights", ScenePaletteLightFrame.World,
            SceneCompareFunction.LessEqual, ScenePaletteLightAccumulation.SumThenTruncate, registration);
        var row = new ScenePaletteLightRow(ScenePaletteLightEvaluation.Pixel,
            [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)], [term]);
        var set = new ScenePaletteLightSet("lights",
        [
            new ScenePaletteLight(new Vector3(500, 0, 0), 10, intensity: 50),
            new ScenePaletteLight(Vector3.Zero, 10, intensity: 7)
        ], 100);
        var evaluator = new ScenePaletteLightEvaluator(FixtureEnvironment(sets: [set]));
        var second = new Dictionary<(string, int), double> { [("lights", 0)] = 1 };
        var first = new Dictionary<(string, int), double> { [("lights", 0)] = 0 };
        Assert.Equal(7, evaluator.Light(row, Point(Vector3.Zero, Vector3.Zero, 0, second), 0));
        Assert.Equal(0, evaluator.Light(row, Point(new Vector3(500, 0, 0), Vector3.Zero, 0, first), 0));
        // Without the eye range, ordinal 0 lights the point it contains.
        var unranged = new ScenePaletteLightEvaluator(FixtureEnvironment(sets:
        [
            new ScenePaletteLightSet("lights",
                set.Lights)
        ]));
        Assert.Equal(50, unranged.Light(row, Point(new Vector3(500, 0, 0), Vector3.Zero, 0, first), 0));
    }

    /// <summary>
    ///     The integer arithmetic wraps in 32 bits as the shader's does: a base value of 2^30 shifted left by 2 is 0
    ///     (near miss: 64-bit arithmetic gives 2^32), and 2^31 - 1 plus a ViewDepthLinear term of -1 wraps to -2^31.
    /// </summary>
    [Fact]
    public void IntegerArithmeticWrapsInThirtyTwoBits()
    {
        var shifted = new ScenePaletteLightRow(ScenePaletteLightEvaluation.Pixel,
            [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.FromLiteral(1 << 30), 2)]);
        var evaluator = new ScenePaletteLightEvaluator(FixtureEnvironment());
        Assert.Equal(0, evaluator.Light(shifted, Point(Vector3.Zero), 0));
        var depth = ScenePaletteLightTerm.ViewDepthLinear(ScenePaletteLightValue.FromLiteral(-1),
            ScenePaletteLightValue.FromLiteral(1));
        var summed = new ScenePaletteLightRow(ScenePaletteLightEvaluation.Pixel,
            [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.FromLiteral(int.MaxValue))], [depth]);
        Assert.Equal(int.MinValue, evaluator.Light(summed, Point(Vector3.Zero, depth: 1), 0));
    }

    /// <summary>Two placements of one mesh, each with its own registered light, draw different values.</summary>
    /// <remarks>Near miss: a registration shared on the mesh draws both alike.</remarks>
    [Fact]
    public void PlacementsOfOneMeshUseTheirOwnLights()
    {
        var registration = new ScenePaletteLightInput("lights", ScenePaletteLightInputDomain.PlacementFace,
            SceneAttributeComponentType.Int32, 0, 5);
        var position = new ScenePaletteLightInput("mesh", ScenePaletteLightInputDomain.Vertex,
            SceneAttributeComponentType.Float32, 0, 3);
        var term = ScenePaletteLightTerm.QuadraticFalloff("unused", ScenePaletteLightFrame.Placement,
            SceneCompareFunction.LessEqual, ScenePaletteLightAccumulation.SumThenTruncate, registration, position);
        var row = new ScenePaletteLightRow(ScenePaletteLightEvaluation.Pixel,
            [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)], [term]);
        int[] ordinals = [0, -1, -1, -1, -1];
        var near = new ScenePaletteLightPlacement(7, 0, [new ScenePaletteLight(Vector3.Zero, 10, intensity: 50)],
            [new ScenePaletteLightPlacementStream("quad", 0, "lights", 5, ordinals)]);
        var far = new ScenePaletteLightPlacement(7, 1,
            [new ScenePaletteLight(new Vector3(100, 0, 0), 1, intensity: 50)],
            [new ScenePaletteLightPlacementStream("quad", 0, "lights", 5, ordinals)]);
        var environment = FixtureEnvironment(sets: [new ScenePaletteLightSet("unused", [])], placements: [near, far]);
        var evaluator = new ScenePaletteLightEvaluator(environment);
        var values = new Dictionary<(string, int), double> { [("lights", 0)] = 0, [("lights", 1)] = -1 };
        Assert.Equal(50, evaluator.Light(row, Point(Vector3.Zero, values: values, placement: near), 0));
        Assert.Equal(0, evaluator.Light(row, Point(Vector3.Zero, values: values, placement: far), 0));
        Assert.Same(near, environment.FindPlacement(7, 0));
        Assert.Same(far, environment.FindPlacement(7, 1));
    }

    /// <summary>
    ///     The clamp applies once after every term: a stored 0x200 plus the 0xC00 bonus is 0xE00, row 14 plus k; a base
    ///     clamped to 0x400 first (the near miss) would give 0x1000, row 16 plus k.
    /// </summary>
    [Fact]
    public void ClampAppliesOnceAfterEveryTerm()
    {
        Assert.Equal(16, ShadowkeyRow(0x200, cellDistance: 0, depth: 0));
        Assert.Equal(18, ShadowkeyRow(0x400, cellDistance: 0, depth: 0));
        Assert.Equal(12, ShadowkeyRow(0x200, cellDistance: 1, depth: 0));
        // The 0x400 floor: 0x500 less a depth of 1,000 is 780, clamped to 1,024 (row 4 plus k; near miss: 3 plus k).
        Assert.Equal(6, ShadowkeyRow(0x500, cellDistance: 9, depth: 1000));
    }

    /// <summary>The selector is strict: an eye exactly at the height draws the default state, 0.001 above the other.</summary>
    [Fact]
    public void StateSelectorIsStrict()
    {
        var environment = FixtureEnvironment(
            states: [new ScenePaletteLightState("dry"), new ScenePaletteLightState("water")],
            selector: new ScenePaletteLightStateSelector(ScenePaletteLightAxis.Y, 300, "water"));
        Assert.Equal(0, environment.SelectState(new Vector3(0, 300, 0)));
        Assert.Equal(1, environment.SelectState(new Vector3(0, 300.001f, 0)));
    }

    /// <summary>RawFrom bypasses a row-63 entry that is not the identity; the near miss looks it up.</summary>
    [Fact]
    public void RawFromBypassesTheTable()
    {
        var (_, image, digest) = Png(1, 1, static (_, _) => 5);
        var environment = FixtureEnvironment([ShiftTable("shift", 64)], images: [image]);
        var evaluator = new ScenePaletteLightEvaluator(environment);
        var raw = ConstantProgram(digest, ScenePaletteLightValue.FromLiteral(63), rawFrom: 63);
        var looked = ConstantProgram(digest, ScenePaletteLightValue.FromLiteral(63));
        Assert.Equal(5, evaluator.Code(raw, 5, 63, 0));
        Assert.Equal(68, evaluator.Code(looked, 5, 63, 0));
    }

    /// <summary>ChannelTables on a constant-depth span: none at the start, 31 just past it, 1 just inside far, 0 at far.</summary>
    [Fact]
    public void ChannelTablesLevels()
    {
        var (program, evaluator) = Haze();
        Assert.Null(evaluator.PostLevel(program, 8, 0));
        Assert.Equal(31, evaluator.PostLevel(program, 8.1f, 0));
        Assert.Equal(1, evaluator.PostLevel(program, 1023.9f, 0));
        Assert.Equal(0, evaluator.PostLevel(program, 1024, 0));
        // Each channel reads its own table: red carries the level, green and blue the input (near miss: R and B swapped).
        var code = evaluator.ApplyPost(program, (3 << 10) | (5 << 5) | 7, 31, 0);
        Assert.Equal((31 << 10) | (5 << 5) | 7, code);
        // Level 0 is the table's own row 0, never the clear word.
        Assert.Equal((5 << 5) | 7, evaluator.ApplyPost(program, (3 << 10) | (5 << 5) | 7, 0, 0));
    }

    /// <summary>The pointer at z 3,033 reads row 62 row-aligned and the entry at address + index unaligned.</summary>
    [Fact]
    public void PointerAlignments()
    {
        var (_, image, digest) = Png(1, 1, static (_, _) => 0);
        var environment = FixtureEnvironment([ShiftTable("shift", 64), ShiftTable("haze", 64)], images: [image]);
        var evaluator = new ScenePaletteLightEvaluator(environment);
        foreach (var (alignment, expected) in new[]
                 {
                     (ScenePaletteLightPointerAlignment.RowAligned, 62),
                     (ScenePaletteLightPointerAlignment.Unaligned, (235 + 62) & 0xFF)
                 })
        {
            var post = new ScenePaletteLightPost("haze", ScenePaletteLightLevel.DepthPointer(
                ScenePaletteLightValue.FromLiteral(0x3F00), ScenePaletteLightValue.FromLiteral(21),
                ScenePaletteLightValue.FromLiteral(3032), alignment));
            var program = ConstantProgram(digest, ScenePaletteLightValue.Zero, rawFrom: 0, post: post);
            Assert.Null(evaluator.PostLevel(program, 3032, 0));
            var level = evaluator.PostLevel(program, 3033, 0);
            Assert.Equal(0x3F00 - 21, level);
            Assert.Equal(expected, evaluator.ApplyPost(program, 0, level, 0));
            Assert.Equal(0, evaluator.PostLevel(program, 3800, 0));
        }
    }

    /// <summary>The packed level crosses from 14 to 15 at the 11.25-tile boundary (2,880 to 2,881) and caps at 15.</summary>
    [Fact]
    public void PackedLevels()
    {
        var bytes = new byte[16 * 4096 * 2];
        var (_, image, digest) = Png(1, 1, static (_, _) => 0);
        var environment = FixtureEnvironment([
                Table("codes", ScenePaletteLightTableLayout.ColorCodes, new byte[512],
                    format: ScenePaletteLightCodeFormat.Rgb444),
                Table("fog", ScenePaletteLightTableLayout.PackedCodes, bytes)
            ],
            images: [image]);
        var evaluator = new ScenePaletteLightEvaluator(environment);
        var post = new ScenePaletteLightPost("fog", ScenePaletteLightLevel.Packed(
            ScenePaletteLightValue.FromLiteral(15),
            ScenePaletteLightValue.FromLiteral(0x10000 / 12), ScenePaletteLightValue.FromLiteral(20)));
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)]),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.Rgb444Times17), "codes", post);
        Assert.Equal(14, evaluator.PostLevel(program, 2880, 0));
        Assert.Equal(15, evaluator.PostLevel(program, 2881, 0));
        Assert.Equal(15, evaluator.PostLevel(program, 100000, 0));
    }

    /// <summary>x555 widens 31 to 255 and 16 to 132 (near miss: a plain shift gives 128); RGB444 widens 15 to 255.</summary>
    [Fact]
    public void Outputs()
    {
        var (_, image, digest) = Png(1, 1, static (_, _) => 0);
        var environment = FixtureEnvironment(images: [image]);
        var evaluator = new ScenePaletteLightEvaluator(environment);
        var x555 = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)]),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.X555Replicated));
        Assert.Equal(new ScenePaletteEntry(255, 132, 0, 255), evaluator.Decode(x555, (31 << 10) | (16 << 5), 0));
        var rgb444 = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)]),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.Rgb444Times17));
        Assert.Equal(new ScenePaletteEntry(255, 0, 17, 255), evaluator.Decode(rgb444, 0xF01, 0));
    }

    /// <summary>A palette override applies after the row table (near miss: before it, texel 1 would show the override).</summary>
    [Fact]
    public void OverridesApplyAfterTheRowTable()
    {
        var (_, image, digest) = Png(1, 1, static (_, _) => 1);
        var blue = new ScenePaletteEntry(0, 0, 255, 255);
        var environment = new ScenePaletteLightEnvironment(EnvironmentId, Matrix4x4.Identity,
            [new ScenePaletteLightState("default")], [ShiftTable("shift", 4)],
            [
                new ScenePaletteLightPalette("gray", GrayPalette(),
                    new Dictionary<int, ScenePaletteEntry> { [1] = blue })
            ],
            images: [image]);
        var evaluator = new ScenePaletteLightEvaluator(environment);
        var program = ConstantProgram(digest, ScenePaletteLightValue.FromLiteral(2));
        var point = Point(Vector3.Zero);
        Assert.Equal(new ScenePaletteEntry(3, 3, 3, 255), evaluator.Shade(program, 1, point, 0));
        Assert.Equal(blue, evaluator.Shade(program, 255, point, 0));
    }

    /// <summary>
    ///     A camera-plane billboard's eye light at a 45-degree bearing, 340 units away, reads the uncorrected eye: d = 300,
    ///     row 12. The corrected eye on the flat's rest normal (the near miss) is 340 > r away and draws U 13.
    /// </summary>
    [Fact]
    public void BillboardInstanceReadsTheUncorrectedEye()
    {
        var term = ScenePaletteLightTerm.OctagonalStepRow("player", T14, U13, ScenePaletteLightValue.Zero);
        var row = new ScenePaletteLightRow(ScenePaletteLightEvaluation.Instance,
            [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)], [term]);
        var environment = FixtureEnvironment(sets:
        [
            new ScenePaletteLightSet("player",
                [new ScenePaletteLight(Vector3.Zero, 320, attachment: ScenePaletteLightAttachment.Eye)])
        ]);
        var evaluator = new ScenePaletteLightEvaluator(environment);
        var bearing = 340 / MathF.Sqrt(2);
        var uncorrected = ScenePaletteLightPoint.ForInstance(environment, Matrix4x4.Identity, Vector3.Zero,
            new Vector3(bearing, 0, bearing), -Vector3.UnitZ);
        var corrected = ScenePaletteLightPoint.ForInstance(environment, Matrix4x4.Identity, Vector3.Zero,
            new Vector3(0, 0, 340), -Vector3.UnitZ);
        Assert.Equal(12, evaluator.Light(row, uncorrected, 0));
        Assert.Equal(13, evaluator.Light(row, corrected, 0));
    }

    /// <summary>Evaluates one OctagonalStepRow at a point, the eye at the origin.</summary>
    private static long StepRow(Vector3? light, Vector3 point, double radius, long threshold = 14, long unlit = 13,
        long penalty = 8, (int Side, int Plane)? side = null, long? eyeRange = null)
    {
        var inner = side is null
            ? null
            : new ScenePaletteLightInput("side", ScenePaletteLightInputDomain.Face, SceneAttributeComponentType.Int32,
                0, 2);
        var term = ScenePaletteLightTerm.OctagonalStepRow("lights", ScenePaletteLightValue.FromLiteral(threshold),
            ScenePaletteLightValue.FromLiteral(unlit), ScenePaletteLightValue.FromLiteral(penalty), inner);
        var row = new ScenePaletteLightRow(ScenePaletteLightEvaluation.Pixel,
            [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)], [term]);
        var set = new ScenePaletteLightSet("lights",
            light is { } position ? [new ScenePaletteLight(position, radius)] : [], eyeRange);
        var evaluator = new ScenePaletteLightEvaluator(FixtureEnvironment(sets: [set]));
        var values = side is { } code
            ? new Dictionary<(string, int), double> { [("side", 0)] = code.Side, [("side", 1)] = code.Plane }
            : null;
        return evaluator.Light(row, Point(point, Vector3.Zero, 0, values), 0);
    }

    /// <summary>Evaluates one OctagonalRampRow from the origin.</summary>
    private static long EvaluateRampRow(Vector3? light, long cap)
    {
        var term = ScenePaletteLightTerm.OctagonalRampRow("lights", ScenePaletteLightValue.FromLiteral(13),
            ScenePaletteLightValue.FromLiteral(cap), ScenePaletteLightValue.FromLiteral(13));
        var row = new ScenePaletteLightRow(ScenePaletteLightEvaluation.Pixel,
            [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)], [term]);
        var set = new ScenePaletteLightSet("lights",
            light is { } position ? [new ScenePaletteLight(position, 320)] : []);
        return new ScenePaletteLightEvaluator(FixtureEnvironment(sets: [set])).Light(row, Point(Vector3.Zero), 0);
    }

    /// <summary>Evaluates one World-frame QuadraticFalloff at the origin.</summary>
    private static long Quadratic(IEnumerable<ScenePaletteLight> lights,
        SceneCompareFunction test = SceneCompareFunction.LessEqual,
        ScenePaletteLightAccumulation accumulation = ScenePaletteLightAccumulation.SumThenTruncate,
        IReadOnlyList<int>? permutation = null, long baseValue = 0, long? skip = null, long? maximum = null)
    {
        var term = ScenePaletteLightTerm.QuadraticFalloff("lights", ScenePaletteLightFrame.World, test, accumulation,
            distancePermutation: permutation,
            skipWhenBaseAtLeast: skip is { } value ? ScenePaletteLightValue.FromLiteral(value) : null);
        var row = new ScenePaletteLightRow(ScenePaletteLightEvaluation.Pixel,
            [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.FromLiteral(baseValue))], [term], maximum: maximum);
        var evaluator = new ScenePaletteLightEvaluator(FixtureEnvironment(sets:
            [new ScenePaletteLightSet("lights", lights)]));
        return evaluator.Light(row, Point(Vector3.Zero), 0);
    }

    /// <summary>A Shadowkey-like row: stored cell light, view depth / 2, the camera-cell bonus, one clamp, shift 8, k 2.</summary>
    private static long ShadowkeyRow(int cellLight, int cellDistance, float depth)
    {
        var cellLightInput = new ScenePaletteLightInput("light", ScenePaletteLightInputDomain.Vertex,
            SceneAttributeComponentType.Int32);
        var cell = new ScenePaletteLightInput("cell", ScenePaletteLightInputDomain.Vertex,
            SceneAttributeComponentType.Int32, 0, 2);
        var k = new ScenePaletteLightInput("k", ScenePaletteLightInputDomain.Face, SceneAttributeComponentType.Int32);
        var row = new ScenePaletteLightRow(ScenePaletteLightEvaluation.Vertex,
            [
                new ScenePaletteLightBaseTerm(ScenePaletteLightValue.FromScalar("w484")),
                new ScenePaletteLightBaseTerm(ScenePaletteLightValue.FromInput(cellLightInput))
            ],
            [
                ScenePaletteLightTerm.ViewDepthLinear(ScenePaletteLightValue.FromLiteral(1),
                    ScenePaletteLightValue.FromLiteral(2)),
                ScenePaletteLightTerm.ChebyshevGridBonus(ScenePaletteLightValue.FromLiteral(256),
                    [0xC00, 0x800, 0x400], cell)
            ], 8, ScenePaletteLightValue.FromInput(k), minimum: 0x400, maximum: 0x3F00);
        var evaluator =
            new ScenePaletteLightEvaluator(FixtureEnvironment(scalars: new Dictionary<string, long> { ["w484"] = 0 }));
        var values = new Dictionary<(string, int), double>
        {
            [("light", 0)] = cellLight, [("cell", 0)] = cellDistance, [("cell", 1)] = 0, [("k", 0)] = 2
        };
        var point = Point(Vector3.Zero, Vector3.Zero, depth, values);
        return evaluator.RowOf(row, evaluator.Light(row, point, 0), point, 0);
    }

    /// <summary>A ChannelTables haze: red carries the level, green and blue their inputs.</summary>
    private static (ScenePaletteLightProgram Program, ScenePaletteLightEvaluator Evaluator) Haze()
    {
        var bytes = new byte[ScenePaletteLightTable.ChannelBytes * 3];
        for (var level = 0; level < 32; level++)
        {
            for (var input = 0; input < 32; input++)
            {
                var offset = (level * 32 + input) * 4;
                BitConverter.TryWriteBytes(bytes.AsSpan(offset), (uint)(level << 10));
                BitConverter.TryWriteBytes(bytes.AsSpan(ScenePaletteLightTable.ChannelBytes + offset),
                    (uint)(input << 5));
                BitConverter.TryWriteBytes(bytes.AsSpan(2 * ScenePaletteLightTable.ChannelBytes + offset), (uint)input);
            }
        }

        var (_, image, digest) = Png(1, 1, static (_, _) => 0);
        var environment = FixtureEnvironment([
            Table("htbl", ScenePaletteLightTableLayout.ColorCodes, new byte[512]),
            Table("haze", ScenePaletteLightTableLayout.ChannelTables, bytes)
        ], images: [image]);
        var post = new ScenePaletteLightPost("haze", ScenePaletteLightLevel.Fog(ScenePaletteLightValue.FromLiteral(8),
            ScenePaletteLightValue.FromLiteral(1024), ScenePaletteLightValue.FromLiteral(0xF80),
            ScenePaletteLightValue.FromLiteral(0xF80), ScenePaletteLightValue.FromLiteral(7)));
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)]),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.X555Replicated), "htbl", post);
        return (program, new ScenePaletteLightEvaluator(environment));
    }
}
