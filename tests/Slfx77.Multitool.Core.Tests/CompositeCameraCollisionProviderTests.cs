// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks the ground composition rule with explicit synthetic surfaces: the ground source counts at any height, the
///     full provider's support only within the body's step window, and walls and ceilings are the full provider's alone.
/// </summary>
/// <remarks>
///     The eye stands at height 1.6 over feet at 0 with a 0.4 step, so the step window ends at 0.4. The ground source
///     reports -0.25 unless a case says otherwise, below every mesh support, so a case that wrongly prefers it is seen.
/// </remarks>
public sealed class CompositeCameraCollisionProviderTests
{
    private const float Terrain = -0.25f;
    private static readonly Vector3 Eye = new(0, 1.6f, 0);
    private static readonly SceneWalkBody Body = new(1.6f, .4f, .3f, .2f, .01f);

    /// <summary>
    ///     With no mesh support within the step, the floor is the ground source's: none at all, a surface the full
    ///     provider reports above the window (its recovery hit overhead, a bridge the walker passes under), and a mesh far
    ///     below the terrain.
    /// </summary>
    /// <param name="support">The full provider's support, or null for none.</param>
    /// <remarks>Control: the higher of the two would put the walker on the bridge at 0.9.</remarks>
    [Theory]
    [InlineData(null)]
    [InlineData(.9f)]
    [InlineData(-3f)]
    public void GroundComesFromTheGroundSourceWhenNoMeshIsWithinTheStep(float? support)
    {
        var (composite, ground, geometry) = Compose(Terrain, support);
        Assert.Equal(Terrain, composite.SampleGround(Eye, Vector3.UnitY, TestContext.Current.CancellationToken));
        Assert.Equal(1, ground.Queries);
        Assert.Equal(1, geometry.Queries);
    }

    /// <summary>
    ///     A mesh floor above the terrain and within the step wins, up to and including the window's end; one a hair
    ///     above the end is set aside.
    /// </summary>
    /// <param name="support">The full provider's support.</param>
    /// <param name="expected">The floor the composition reports.</param>
    /// <remarks>
    ///     Controls: a window ending at the feet would set 0.3 aside, an exclusive end would set 0.4 aside, and no window
    ///     would take 0.4001.
    /// </remarks>
    [Theory]
    [InlineData(.3f, .3f)]
    [InlineData(.4f, .4f)]
    [InlineData(.4001f, Terrain)]
    public void AMeshFloorAboveTheTerrainWithinTheStepWins(float support, float expected)
    {
        var (composite, _, _) = Compose(Terrain, support);
        Assert.Equal(expected, composite.SampleGround(Eye, Vector3.UnitY, TestContext.Current.CancellationToken));
    }

    /// <summary>The ground source counts above the step window, lifting a walker that fell below it.</summary>
    /// <remarks>
    ///     Control: a ground source bounded by the window like the mesh support would leave the walker on the mesh at
    ///     0.2.
    /// </remarks>
    [Fact]
    public void TerrainAboveTheFeetLiftsTheWalker()
    {
        var (composite, _, _) = Compose(2.5f, .2f);
        Assert.Equal(2.5f, composite.SampleGround(Eye, Vector3.UnitY, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Where the ground source has no ground, the full provider's answer is returned unchanged, even above the
    ///     window.
    /// </summary>
    /// <param name="support">The full provider's support, or null.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(.9f)]
    [InlineData(.3f)]
    public void OffTheGroundSourceTheFullProviderAnswerIsUnchanged(float? support)
    {
        var (composite, _, _) = Compose(null, support);
        Assert.Equal(support, composite.SampleGround(Eye, Vector3.UnitY, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Walls and ceilings are the full provider's and the ground source is never asked for either, even when it would
    ///     block every move and lower every ceiling; the capabilities follow the full provider's.
    /// </summary>
    [Fact]
    public void WallsAndCeilingsComeFromTheFullProviderAlone()
    {
        var token = TestContext.Current.CancellationToken;
        var ground = new CameraMotionTestCollision
        {
            Ground = Terrain, Ceiling = .5f, CanSampleCeiling = true, CanResolveHorizontal = true,
            HorizontalFraction = 0
        };
        var geometry = new CameraMotionTestCollision
        {
            Ground = null, Ceiling = 3, CanSampleCeiling = true, CanResolveHorizontal = true, HorizontalFraction = .25f
        };
        var composite = new CompositeCameraCollisionProvider(ground, geometry, Body);
        Assert.Equal(new Vector3(1, 0, 0),
            composite.ResolveHorizontal(Eye, new Vector3(4, 0, 0), Vector3.UnitY, token));
        Assert.Equal(3f, composite.SampleCeiling(Eye, Vector3.UnitY, token));
        Assert.Equal(0, ground.Queries);
        Assert.Equal(2, geometry.Queries);
        Assert.True(composite.CanSampleGround);
        Assert.True(composite.CanSampleCeiling);
        Assert.True(composite.CanResolveHorizontal);
        geometry.CanSampleCeiling = false;
        geometry.CanResolveHorizontal = false;
        geometry.CanSampleGround = false;
        Assert.False(composite.CanSampleCeiling);
        Assert.False(composite.CanResolveHorizontal);
        Assert.True(composite.CanSampleGround);
        Assert.Equal(Terrain, composite.SampleGround(Eye, Vector3.UnitY, token));
        Assert.Equal(2, geometry.Queries);
        Assert.Same(ground, composite.Ground);
        Assert.Same(geometry, composite.Geometry);
        Assert.Same(Body, composite.Body);
    }

    /// <summary>The step window is measured along the given world up, in the body's own units, at any scale.</summary>
    /// <param name="scale">The uniform document scale.</param>
    /// <remarks>Control: measured along Y, the Z-up eye's window would end at 5 x scale + 0.4 x scale - 1.6 x scale.</remarks>
    [Theory]
    [InlineData(.001f)]
    [InlineData(1f)]
    [InlineData(10000f)]
    public void TheWindowFollowsWorldUpAndScale(float scale)
    {
        var token = TestContext.Current.CancellationToken;
        var body = new SceneWalkBody(1.6f * scale, .4f * scale, .3f * scale, .2f * scale, .01f * scale);
        var eye = new Vector3(5, 5, 1.6f) * scale;
        var within = new CompositeCameraCollisionProvider(new CameraMotionTestCollision { Ground = -scale },
            new CameraMotionTestCollision { Ground = .35f * scale }, body);
        Assert.Equal(.35f * scale, within.SampleGround(eye, Vector3.UnitZ * 3, token));
        var above = new CompositeCameraCollisionProvider(new CameraMotionTestCollision { Ground = -scale },
            new CameraMotionTestCollision { Ground = .45f * scale }, body);
        Assert.Equal(-scale, above.SampleGround(eye, Vector3.UnitZ * 3, token));
    }

    /// <summary>
    ///     Construction refuses missing providers, a ground source that cannot sample ground and one provider in both
    ///     roles.
    /// </summary>
    [Fact]
    public void ConstructionRefusesInvalidProviders()
    {
        var ground = new CameraMotionTestCollision { Ground = 0 };
        var geometry = new CameraMotionTestCollision();
        Assert.Throws<ArgumentNullException>(() => new CompositeCameraCollisionProvider(null!, geometry, Body));
        Assert.Throws<ArgumentNullException>(() => new CompositeCameraCollisionProvider(ground, null!, Body));
        Assert.Throws<ArgumentNullException>(() => new CompositeCameraCollisionProvider(ground, geometry, null!));
        Assert.Throws<ArgumentException>(() =>
            new CompositeCameraCollisionProvider(new CameraMotionTestCollision { CanSampleGround = false }, geometry,
                Body));
        Assert.Throws<ArgumentException>(() => new CompositeCameraCollisionProvider(ground, ground, Body));
    }

    /// <summary>
    ///     Non-finite heights, invalid inputs and cancellation are refused; cancellation asks no provider.
    /// </summary>
    /// <remarks>
    ///     Control: an unchecked comparison would set an infinite mesh support aside as "above the window" and report
    ///     the terrain as if nothing were wrong.
    /// </remarks>
    [Fact]
    public void NonFiniteHeightsInvalidInputsAndCancellationAreRefused()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() =>
            Compose(float.NaN, .2f).Composite.SampleGround(Eye, Vector3.UnitY, token));
        Assert.Throws<InvalidDataException>(() =>
            Compose(Terrain, float.PositiveInfinity).Composite.SampleGround(Eye, Vector3.UnitY, token));
        var (composite, ground, geometry) = Compose(Terrain, .2f);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            composite.SampleGround(new Vector3(float.NaN, 0, 0), Vector3.UnitY, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => composite.SampleGround(Eye, Vector3.Zero, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => composite.SampleGround(Eye, Vector3.UnitY, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => composite.SampleCeiling(Eye, Vector3.UnitY, canceled.Token));
        Assert.Throws<OperationCanceledException>(() =>
            composite.ResolveHorizontal(Eye, Vector3.UnitX, Vector3.UnitY, canceled.Token));
        Assert.Equal(0, ground.Queries);
        Assert.Equal(0, geometry.Queries);
    }

    /// <summary>Composes a synthetic ground source and full provider with the standard body.</summary>
    /// <param name="terrain">The ground source's height, or null for none.</param>
    /// <param name="support">The full provider's support, or null for none.</param>
    /// <returns>The composition and both providers.</returns>
    private static (CompositeCameraCollisionProvider Composite, CameraMotionTestCollision Ground,
        CameraMotionTestCollision Geometry) Compose(float? terrain, float? support)
    {
        var ground = new CameraMotionTestCollision { Ground = terrain };
        var geometry = new CameraMotionTestCollision { Ground = support };
        return (new CompositeCameraCollisionProvider(ground, geometry, Body), ground, geometry);
    }
}
