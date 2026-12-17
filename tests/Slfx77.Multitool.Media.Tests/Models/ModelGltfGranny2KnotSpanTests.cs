// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks that a Granny 2 track is written to follow its source inside each knot span.</summary>
/// <remarks>
///     These tests use only the planning and channel entry points. A lowering that keys the knots with LINEAR chords
///     fails them: by 12.03 degrees inside the fast span, 0.92 degrees inside the linear quarter turn and 0.125 units
///     at the near step.
/// </remarks>
public sealed class ModelGltfGranny2KnotSpanTests
{
    /// <summary>The largest written rotation error, in degrees, of an exact conversion with Float32 storage.</summary>
    private const double AngleLimit = 1e-4;

    private static readonly float RootHalf = MathF.Sqrt(.5f);

    /// <summary>
    ///     The defect in miniature: a quadratic rotation that turns fast inside one span is written as CUBICSPLINE keys
    ///     at the knots and follows the source between them, where one chord per span is 12.03 degrees away.
    /// </summary>
    [Fact]
    public void FastRotationInsideOneKnotSpanIsWrittenExactly()
    {
        var token = TestContext.Current.CancellationToken;
        var fixture = new ModelGltfGranny2SpanFixture(Raw(null, Miniature()), 3, token);
        var chord = Quaternion.Slerp(fixture.NativeRotation(1, token), fixture.NativeRotation(2, token), .515625f);
        Assert.InRange(ModelGltfGranny2SpanFixture.AngleDegrees(fixture.NativeRotation(1.515625f, token), chord),
            12.03, 12.032);

        for (var knot = 0; knot < 3; knot++)
        {
            for (var step = 0; step <= 64; step++)
            {
                var seconds = knot + step / 64f;
                Assert.InRange(ModelGltfGranny2SpanFixture.AngleDegrees(fixture.Native(seconds, token),
                    fixture.Written(seconds, token)), 0, AngleLimit);
            }
        }

        var rotation = fixture.Helper(SceneTransformProperty.Rotation);
        Assert.Equal(SceneInterpolation.CubicSpline, rotation.Interpolation);
        Assert.Equal(new float[] { 0, 1, 2, 3 }, rotation.Times);
        AssertKey(rotation, 4, 1, [0, 0, 0, 0], [0, 0, 0, 1], [0, 0, 0, .0823922f]);
        AssertKey(rotation, 4, 2, [0, 0, .7944969f, -.2466992f], [0, 0, .3826834f, .9238795f],
            [0, 0, .7362368f, -.3873515f]);
        AssertKey(rotation, 4, 3, [0, 0, -.0582601f, -.0582601f], [0, 0, RootHalf, RootHalf], [0, 0, 0, 0]);
    }

    /// <summary>
    ///     One linear span of a quarter turn blends its quaternion lanes; it is written exactly, where the
    ///     shortest-arc chord of its two keys is 0.92 degrees away at 0.78 s.
    /// </summary>
    [Fact]
    public void LinearQuarterTurnIsWrittenExactly()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, RootHalf, RootHalf]);
        var fixture = new ModelGltfGranny2SpanFixture(Raw(null, curve), 1, token);
        var chord = Quaternion.Slerp(fixture.NativeRotation(0, token), fixture.NativeRotation(1, token), .78125f);
        Assert.InRange(ModelGltfGranny2SpanFixture.AngleDegrees(fixture.NativeRotation(.78125f, token), chord),
            .918, .92);

        for (var step = 0; step <= 32; step++)
        {
            var seconds = step / 32f;
            Assert.InRange(ModelGltfGranny2SpanFixture.AngleDegrees(fixture.Native(seconds, token),
                fixture.Written(seconds, token)), 0, AngleLimit);
        }

        var rotation = fixture.Helper(SceneTransformProperty.Rotation);
        Assert.Equal(SceneInterpolation.CubicSpline, rotation.Interpolation);
        Assert.Equal(new float[] { 0, 1 }, rotation.Times);
    }

    /// <summary>
    ///     A near step in translation, a quadratic that holds and then rises, is written through its knots: at the span
    ///     midpoints it is 0.125 and 0.875, where the chord of its knot values gives 0.25 and 0.75.
    /// </summary>
    [Fact]
    public void QuadraticTranslationSpanIsWrittenExactly()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(2, 3, [0, 1, 2, 3, 4], [0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0], 4);
        var fixture = new ModelGltfGranny2SpanFixture(Raw(curve, null), 4, token);
        Assert.Equal(.125f, fixture.Native(2.5f, token).M41);
        Assert.Equal(.875f, fixture.Native(3.5f, token).M41);
        Assert.Equal(.125f, fixture.Written(2.5f, token).M41);
        Assert.Equal(.875f, fixture.Written(3.5f, token).M41);

        for (var knot = 0; knot < 4; knot++)
        {
            for (var step = 0; step <= 64; step++)
            {
                var seconds = knot + step / 64f;
                var native = fixture.Native(seconds, token).Translation;
                var written = fixture.Written(seconds, token).Translation;
                Assert.InRange(Vector3.Distance(native, written), 0, 1e-6f);
            }
        }

        var translation = fixture.Helper(SceneTransformProperty.Translation);
        Assert.Equal(SceneInterpolation.CubicSpline, translation.Interpolation);
        Assert.Equal(new float[] { 0, 1, 2, 3, 4 }, translation.Times);
        AssertKey(translation, 3, 3, [1, 0, 0], [.5f, 0, 0], [1, 0, 0]);
        AssertKey(translation, 3, 4, [0, 0, 0], [1, 0, 0], [0, 0, 0]);
    }

    /// <summary>The design's miniature: degree 2, knots 0 to 3, controls identity, identity, Z90, Z90.</summary>
    internal static SceneGrannyCurve Miniature()
    {
        return new SceneGrannyCurve(2, 4, [0, 1, 2, 3],
            [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, RootHalf, RootHalf, 0, 0, RootHalf, RootHalf], 3);
    }

    /// <summary>Builds raw source curves with identity binding and binary64 sampling.</summary>
    internal static SceneGranny2SrtCurve Raw(SceneGrannyCurve? translation, SceneGrannyCurve? rotation,
        IEnumerable<SceneGrannyCurve>? scaleRows = null,
        SceneGranny2Precision sampling = SceneGranny2Precision.Pc53)
    {
        return new SceneGranny2SrtCurve(SceneGrannySrt.Identity, translation, rotation, scaleRows,
            SceneGranny2Precision.Pc53, sampling, TestContext.Current.CancellationToken);
    }

    /// <summary>Checks one CUBICSPLINE key's incoming tangent, value and outgoing tangent to 1e-6.</summary>
    private static void AssertKey(SceneTransformTrack track, int width, int key, float[] incoming, float[] value,
        float[] outgoing)
    {
        var offset = key * 3 * width;
        for (var lane = 0; lane < width; lane++)
        {
            Assert.InRange(track.Values[offset + lane], incoming[lane] - 1e-6f, incoming[lane] + 1e-6f);
            Assert.InRange(track.Values[offset + width + lane], value[lane] - 1e-6f, value[lane] + 1e-6f);
            Assert.InRange(track.Values[offset + 2 * width + lane], outgoing[lane] - 1e-6f, outgoing[lane] + 1e-6f);
        }
    }
}
