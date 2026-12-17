// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePaletteLightFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Pins the optional depth scale of a palette light environment and its art map: the validation of their words, the
///     environment's digest with and without them, and the art map's image reference.
/// </summary>
public sealed class ScenePaletteLightDepthScaleTests
{
    // The fixture environment's digest measured under the code before the depth scale existed (Multitool.Shared
    // decfa7f3, where the changed files are byte-identical to a8606ded), 2026-11-21, by a throwaway test there.
    private const string PlainDigest = "af62da9039943b66a7669191ab139c31190586cda21f0ca860427e5081e71c6f";

    /// <summary>
    ///     A valid scale keeps its words in the vertex stage's order,
    ///     <see cref="ScenePaletteLightDepthScale.WordCount" /> of them.
    /// </summary>
    [Fact]
    public void WordsAreTheStatedFourteenInOrder()
    {
        var scale = Scale();

        var words = scale.Words();

        Assert.Equal(ScenePaletteLightDepthScale.WordCount, words.Length);
        Assert.Equal(new[] { 1f, 300f, 25f, 2f, 0.002f, 2f, 0.002f, 500f, 10f, 3f, -4f, 0f, 1f, 0f }, words);
    }

    /// <summary>
    ///     A scale whose beta is negative and whose near read lies before the eye (a negative clearance) reaches 0 near
    ///     in: alpha 1, beta -1, clearance -5, near 1 reads D = -4, where the scale is 1 - (-1)(-4) = -3, though it is
    ///     11 at the end depth 10. It is refused. Control that must pass: alpha 20 gives 16 there.
    /// </summary>
    [Fact]
    public void ValidationRefusesAScaleNotPositiveAtTheNearDepth()
    {
        Assert.Throws<ArgumentException>(() => new ScenePaletteLightDepthScale(1f, 300f, -5f, 1f, -1f, 20f, -1f, 10f,
            1f, 0f, 0f, Vector3.UnitY, "fixture.depth-scale"));
        Assert.Throws<ArgumentException>(() => new ScenePaletteLightDepthScale(1f, 300f, -5f, 20f, -1f, 1f, -1f, 10f,
            1f, 0f, 0f, Vector3.UnitY, "fixture.depth-scale"));

        var control = new ScenePaletteLightDepthScale(1f, 300f, -5f, 20f, -1f, 20f, -1f, 10f, 1f, 0f, 0f,
            Vector3.UnitY, "fixture.depth-scale");
        Assert.Equal(20f, control.HorizontalAlpha);
    }

    /// <summary>A value that is not finite, a strength outside (0, 1] and a zero up axis are refused.</summary>
    [Fact]
    public void ValidationRefusesNonFiniteAndOutOfRangeWords()
    {
        Assert.Throws<ArgumentException>(() => new ScenePaletteLightDepthScale(1f, float.NaN, 25f, 2f, 0.002f, 2f,
            0.002f, 500f, 10f, 0f, 0f, Vector3.UnitY, "fixture.depth-scale"));
        Assert.Throws<ArgumentException>(() => new ScenePaletteLightDepthScale(0f, 300f, 25f, 2f, 0.002f, 2f, 0.002f,
            500f, 10f, 0f, 0f, Vector3.UnitY, "fixture.depth-scale"));
        Assert.Throws<ArgumentException>(() => new ScenePaletteLightDepthScale(1.5f, 300f, 25f, 2f, 0.002f, 2f, 0.002f,
            500f, 10f, 0f, 0f, Vector3.UnitY, "fixture.depth-scale"));
        Assert.Throws<ArgumentException>(() => new ScenePaletteLightDepthScale(1f, 300f, 25f, 2f, 0.002f, 2f, 0.002f,
            500f, 10f, 0f, 0f, Vector3.Zero, "fixture.depth-scale"));
    }

    /// <summary>
    ///     An environment without a depth scale keeps the digest it had before the member existed (the literal measured
    ///     there, and equal to one built with depthScale: null); one with a scale, and one whose scale carries an art
    ///     map, each digests differently. Control that must fail: any tag written without a scale moves the literal.
    /// </summary>
    [Fact]
    public void DigestIsUnchangedWithoutADepthScaleAndChangesWithOne()
    {
        var (_, image, digest) = Png(2, 2, static (x, y) => x + y);
        var plain = FixtureEnvironment(images: [image]);
        var plainAgain = Environment(image, null);
        var scaled = Environment(image, Scale());
        var mapped = Environment(image, Scale().WithArtMap(ArtMap(digest)));

        Assert.Equal(PlainDigest, plain.Digest);
        Assert.Equal(plain.Digest, plainAgain.Digest);
        Assert.Null(plain.DepthScale);
        Assert.NotEqual(plain.Digest, scaled.Digest);
        Assert.NotEqual(scaled.Digest, mapped.Digest);
        Assert.NotEqual(mapped.Digest, Environment(image, Scale().WithArtMap(ArtMap(digest, 175f, 156f))).Digest);
        Assert.NotEqual(mapped.Digest, Environment(image, Scale().WithArtMap(ArtMap(digest, 176f, 155f))).Digest);
        Assert.NotNull(mapped.DepthScale!.ArtMap);
    }

    /// <summary>
    ///     An art map naming an image the environment does not hold is refused (it would apply to nothing, silently).
    ///     Control that must pass: the same art map over an environment holding the image.
    /// </summary>
    [Fact]
    public void ArtMapMustNameAnImageOfTheEnvironment()
    {
        var (_, image, digest) = Png(2, 2, static (x, y) => x + y);
        var unknown = new string('0', 64);

        Assert.Throws<ArgumentException>(() => Environment(image, Scale().WithArtMap(ArtMap(unknown))));
        Assert.NotNull(Environment(image, Scale().WithArtMap(ArtMap(digest))).DepthScale!.ArtMap);
    }

    /// <summary>
    ///     The art map's CPU reference reads no coordinate at or under
    ///     <see cref="ScenePaletteLightArtMap.MinimumDistance" /> from the point, the pixel stage's bound, and reads
    ///     one past it. Control that must fail: the old bound (d &lt;= 0) reads one at half the minimum.
    /// </summary>
    [Fact]
    public void ArtMapCoordinateStopsAtThePixelStagesBound()
    {
        // Point 58, sheet column = screen column - 36, direction 1: distance = gx - 36 - 58.
        var map = ArtMap(new string('a', 64));

        Assert.Null(map.Coordinate(94f + ScenePaletteLightArtMap.MinimumDistance / 2f, 60f, false));
        Assert.NotNull(map.Coordinate(94.5f, 60f, false));
    }

    /// <summary>The partial fade uses the stored strength for sizes and the camera fade for lighting depth.</summary>
    [Fact]
    public void FadeBlendsTheLensWithTheOrdinaryProjection()
    {
        var scale = new ScenePaletteLightDepthScale(0.5f, 100f, 0f, 12f, 0f, 16f, 0f,
            20f, 1f, 8f, -4f, Vector3.UnitY, "fixture.fade");

        Assert.Equal(scale.Scales(10f), scale.Scales(10f, 0f));
        Assert.Equal(scale.Project(2f, 3f, 10f), scale.Project(2f, 3f, 10f, 8f, 0f));
        Assert.Equal((10.75f, 12.25f), scale.Scales(10f, 0.25f));
        var (right, down, depth) = scale.Project(2f, 3f, 10f, 8f, 0.25f);
        Assert.Equal(24.5f, right);
        Assert.Equal(-38.25f, down);
        Assert.Equal(0.25f * 8f + 0.75f * (100f / 10.75f), depth, 5);
        Assert.Equal((20f, -30f, 8f), scale.Project(2f, 3f, 10f, 8f, 1f));
        Assert.Equal((20f, -30f, 8f), scale.Project(2f, 3f, 10f, 8f, float.NaN));
        Assert.Equal((400f, 400f), scale.Scales(0.25f, 1f));
        Assert.Equal((400f, -800f, 0.2f), scale.Project(1f, 2f, 0.25f, 0.2f, 1f));
        Assert.Equal(scale.Scales(1f), scale.Scales(0.25f, 0f));
        var near = scale.Project(1f, 2f, 0.25f, 0.2f, 0.5f);
        Assert.Equal(320f, near.Right);
        Assert.Equal(-636f, near.Down);
        Assert.Equal(0.1f + 0.5f * (100f / 78f), near.Depth, 5);
    }

    /// <summary>The art window starts at zero and excludes the first pixel beyond either dimension.</summary>
    [Fact]
    public void OriginalArtWindowUsesBothHalfOpenBounds()
    {
        var map = ArtMap(new string('a', 64));
        Assert.True(map.InWindow(0f, 0f));
        Assert.True(map.InWindow(175.999f, 155.999f));
        Assert.False(map.InWindow(-0.001f, 0f));
        Assert.False(map.InWindow(0f, -0.001f));
        Assert.False(map.InWindow(176f, 0f));
        Assert.False(map.InWindow(0f, 156f));
        Assert.False(map.InWindow(float.NaN, 1f));
    }

    /// <summary>Every word used to bound original art has a positive finite extent.</summary>
    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(1f, -1f)]
    [InlineData(float.NaN, 1f)]
    [InlineData(1f, float.PositiveInfinity)]
    public void ArtWindowRequiresPositiveFiniteDimensions(float width, float height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ArtMap(new string('a', 64), width, height));
    }

    private static ScenePaletteLightDepthScale Scale()
    {
        return new ScenePaletteLightDepthScale(1f, 300f, 25f, 2f, 0.002f, 2f, 0.002f, 500f, 10f, 3f, -4f,
            Vector3.UnitY, "fixture.depth-scale");
    }

    private static ScenePaletteLightArtMap ArtMap(string digest, float width = 176f, float height = 156f)
    {
        return new ScenePaletteLightArtMap(digest, 88f, 78f, -36f, 1f, 58f, 41f, 1f, 86f, 0.5f, -0.5f, 1f, 90f,
            width, height);
    }

    private static ScenePaletteLightEnvironment Environment(ScenePaletteIndexImage image,
        ScenePaletteLightDepthScale? depthScale)
    {
        return new ScenePaletteLightEnvironment(EnvironmentId, Matrix4x4.Identity,
            [new ScenePaletteLightState("default")], null, [new ScenePaletteLightPalette("gray", GrayPalette())],
            images: [image], depthScale: depthScale);
    }
}
