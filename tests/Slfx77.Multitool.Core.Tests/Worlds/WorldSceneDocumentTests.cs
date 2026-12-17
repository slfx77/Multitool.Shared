// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Tests.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>Checks the world scene frame, element admission, chunk validation and walk availability.</summary>
public sealed class WorldSceneDocumentTests
{
    /// <summary>
    ///     World up is normalized, the map plane normal follows cross(vertical, horizontal), and up may not lie in the
    ///     plane: a north-up Z-up world and an X/Z voxel world both get the expected normal.
    /// </summary>
    [Fact]
    public void DocumentNormalizesUpAndDerivesThePlaneNormal()
    {
        var northUp = new MapCoordinateSpace("wrld", null, "units", Vector3.Zero, Vector3.UnitX, -Vector3.UnitY);
        var scene = new WorldSceneDocument(northUp, new Vector3(0, 0, 5), new SceneUnits(1 / 64.0), Bounds());
        Assert.Equal(Vector3.UnitZ, scene.WorldUp);
        Assert.Equal(Vector3.UnitZ, scene.MapPlaneNormal);
        Assert.Equal(64, scene.UnitsPerMeter);
        Assert.Same(MapLegend.Empty, scene.Legend);
        var voxels = new MapCoordinateSpace("level", null, "voxels", Vector3.Zero, new Vector3(128, 0, 0),
            new Vector3(0, 0, 128));
        Assert.Equal(Vector3.UnitY,
            new WorldSceneDocument(voxels, Vector3.UnitY, SceneUnits.Unknown, Bounds()).MapPlaneNormal);
        Assert.Throws<ArgumentException>(() => new WorldSceneDocument(northUp, Vector3.UnitX, SceneUnits.Unknown,
            Bounds()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSceneDocument(northUp, Vector3.Zero,
            SceneUnits.Unknown, Bounds()));
        var unmapped = new WorldSceneDocument(new MapCoordinateSpace("w", null, "u"), Vector3.UnitX,
            SceneUnits.Unknown, Bounds());
        Assert.Null(unmapped.MapPlaneNormal);
    }

    /// <summary>Elements are copied, and every categorized element must name a legend category.</summary>
    [Fact]
    public void ElementsAreCopiedAndCategoriesChecked()
    {
        var legend = new MapLegend([
            new MapCategory("static", "Static", Vector4.One), new MapCategory("tree", "Tree", Vector4.One)
        ]);
        var instances = new List<WorldSceneInstance>
        {
            new(0x14, "meshes/rock.nif#snow", Matrix4x4.CreateTranslation(1, 2, 3), categoryIndex: 1)
        };
        var scene = new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds(), legend)
        {
            Instances = instances,
            Billboards = [new WorldSceneBillboard(7, "flat:12", Vector3.Zero, new Vector2(64, 96))],
            Lights = [WorldSceneLight.Ambient(1, new Vector3(.2f))]
        };
        instances.Clear();
        Assert.Equal("meshes/rock.nif#snow", Assert.Single(scene.Instances).ModelKey);
        Assert.Equal(new Vector2(.5f, 1), Assert.Single(scene.Billboards).Anchor);
        Assert.Throws<ArgumentException>(() => new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown,
            Bounds(), legend) { Instances = [new WorldSceneInstance(1, "m", Matrix4x4.Identity, categoryIndex: 2)] });
        Assert.Throws<ArgumentException>(() => new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown,
            Bounds()) { Instances = [new WorldSceneInstance(1, "m", Matrix4x4.Identity, categoryIndex: 0)] });
        Assert.Throws<ArgumentException>(() => new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown,
            Bounds()) { Instances = [default] });
        Assert.Throws<ArgumentException>(() => new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown,
                Bounds(), legend)
            { Billboards = [new WorldSceneBillboard(1, "s", default, Vector2.One, categoryIndex: 5)] });
        Assert.Throws<ArgumentException>(() => new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown,
            Bounds()) { Lights = [null!] });
    }

    /// <summary>Water needs a world mapping; chunks are checked against the document's legend and frame.</summary>
    [Fact]
    public void WaterAndChunksAreCheckedAgainstTheFrame()
    {
        var water = new WorldSceneWaterPlane(3, new MapRectangle(0, -4096, 4096, 4096), -512.5, "watr:0x1");
        var unmapped = new MapCoordinateSpace("w", null, "u");
        Assert.Throws<ArgumentException>(() =>
            new WorldSceneDocument(unmapped, Vector3.UnitZ, SceneUnits.Unknown, Bounds()) { WaterPlanes = [water] });
        var mapped = new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
        {
            WaterPlanes = [water]
        };
        Assert.Equal(-512.5, Assert.Single(mapped.WaterPlanes).Height);
        var wet = new WorldSceneChunk(new MapGridCell(0, 0)) { WaterPlanes = [water], TerrainKey = "land:0,0" };
        mapped.ValidateChunk(wet);
        Assert.Throws<InvalidDataException>(() =>
            new WorldSceneDocument(unmapped, Vector3.UnitZ, SceneUnits.Unknown, Bounds()).ValidateChunk(wet));
        var categorized = new WorldSceneChunk(new MapGridCell(1, 0))
        {
            Instances = [new WorldSceneInstance(9, "m", Matrix4x4.Identity, categoryIndex: 0)]
        };
        Assert.Throws<InvalidDataException>(() => mapped.ValidateChunk(categorized));
        Assert.Throws<ArgumentException>(() => new WorldSceneChunk(default) { TerrainKey = "" });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldSceneWaterPlane(1, new MapRectangle(0, 0, 1, 1), double.NaN));
    }

    /// <summary>Instances, billboards and lights reject malformed values; light directions are normalized.</summary>
    [Fact]
    public void ElementValidationRejectsMalformedValues()
    {
        var perspective = Matrix4x4.Identity;
        perspective.M14 = 1;
        Assert.Throws<ArgumentException>(() => new WorldSceneInstance(1, "m", perspective));
        Assert.Throws<ArgumentException>(() => new WorldSceneInstance(1, " ", Matrix4x4.Identity));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldSceneInstance(1, "m", Matrix4x4.Identity, flags: (WorldElementStates)16));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WorldSceneBillboard(1, "s", default, new Vector2(0, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldSceneBillboard(1, "s", default, Vector2.One, (WorldBillboardFacing)9));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldSceneBillboard(1, "s", default, Vector2.One, anchor: new Vector2(float.NaN, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldSceneLight.Ambient(1, new Vector3(-1, 0, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WorldSceneLight.Spot(1, Vector3.One, default, Vector3.UnitZ, MathF.PI));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldSceneLight.Directional(1, Vector3.One, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldSceneLight.Point(1, Vector3.One, default, 0));
        var sun = WorldSceneLight.Directional(2, Vector3.One, new Vector3(0, 0, -4), 1.5f, WorldElementStates.Disabled);
        Assert.Equal(-Vector3.UnitZ, sun.Direction);
        Assert.Equal(WorldLightKind.Directional, sun.Kind);
        Assert.Null(sun.Position);
        Assert.Equal(WorldElementStates.Disabled, sun.Flags);
        var lamp = WorldSceneLight.Point(3, new Vector3(2, 1, .5f), new Vector3(1, 2, 3), 256);
        Assert.Equal(256, lamp.Range);
        Assert.Null(lamp.Direction);
    }

    /// <summary>Walk is offered only with a collision provider that samples ground.</summary>
    [Fact]
    public void WalkRequiresGroundSampling()
    {
        Assert.False(new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds()).CanWalk);
        Assert.True(new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
        {
            Collision = new CameraMotionTestCollision()
        }.CanWalk);
        Assert.False(new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
        {
            Collision = new CameraMotionTestCollision { CanSampleGround = false }
        }.CanWalk);
    }

    /// <summary>
    ///     A document may carry motion options in its own units (Arena's 60-unit eye height, read from the executable);
    ///     they must use the document's world up, and the view takes them as given instead of the derived defaults.
    /// </summary>
    /// <remarks>Control: options built for another world up are refused.</remarks>
    [Fact]
    public void MotionOptionsUseTheDocumentsWorldUp()
    {
        var options = new CameraMotionOptions(Vector3.UnitZ, eyeHeight: 60);
        var scene = new WorldSceneDocument(Frame(), new Vector3(0, 0, 3), SceneUnits.Unknown, Bounds())
        {
            MotionOptions = options
        };
        Assert.Same(options, scene.MotionOptions);
        Assert.Same(options, WorldSceneCameraPlan.CreateMotionOptions(scene, scene.WorldUp));
        Assert.Equal(60f, WorldSceneCameraPlan.CreateMotionOptions(scene, scene.WorldUp).EyeHeight);
        Assert.Null(new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds()).MotionOptions);
        Assert.Throws<ArgumentException>(() =>
            new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
            {
                MotionOptions = new CameraMotionOptions(Vector3.UnitY)
            });
    }

    /// <summary>
    ///     A document may carry the game's own walk body (Battlespire's, read from the executable); it must stand the eye
    ///     where the motion options do, and a view resolves it instead of the body it derives from the motion options.
    /// </summary>
    /// <remarks>
    ///     Controls: without a body the derived one is resolved (the eye height, a 35% step, a 24-unit radius and a
    ///     0.05-unit retreat, scaled, under the ceiling headroom), so the resolved body is not the derived one by accident;
    ///     a body standing its eye elsewhere is refused in either initializer order, and when it meets derived defaults.
    /// </remarks>
    [Fact]
    public void WalkBodyStandsTheEyeAtTheMotionOptionsEyeHeight()
    {
        var motion = new CameraMotionOptions(Vector3.UnitZ, 2, eyeHeight: 72, ceilingHeadroom: 45);
        var body = new SceneWalkBody(144, 60, 32, 180, .1f);
        var scene = new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
        {
            MotionOptions = motion, WalkBody = body
        };
        Assert.Same(body, scene.WalkBody);
        Assert.Same(body, scene.ResolveWalkBody(motion));

        var derived =
            new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds()).ResolveWalkBody(motion);
        Assert.Equal(144f, derived.EyeHeight);
        Assert.Equal(144f * .35f, derived.MaximumStepHeight);
        Assert.Equal(48f, derived.Radius);
        Assert.Equal(90f, derived.HeadClearance);
        Assert.Equal(.1f, derived.ContactOffset);

        var elsewhere = new SceneWalkBody(100, 30, 16, 90, 0);
        Assert.Throws<ArgumentException>(() =>
            new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
            {
                MotionOptions = motion, WalkBody = elsewhere
            });
        Assert.Throws<ArgumentException>(() =>
            new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
            {
                WalkBody = elsewhere, MotionOptions = motion
            });
        var bodyOnly = new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
            { WalkBody = elsewhere };
        Assert.Same(elsewhere, bodyOnly.WalkBody);
        Assert.Throws<ArgumentException>(() => bodyOnly.ResolveWalkBody(motion));
        Assert.Throws<ArgumentNullException>(() => scene.ResolveWalkBody(null!));
    }

    /// <summary>
    ///     A document may declare a ground-only collision source (Redguard's terrain) instead of a full collision: it admits
    ///     walking, keeps the walk body for the geometry part, and a document declaring both is refused in either
    ///     initializer order; without it both existing modes keep their meaning.
    /// </summary>
    /// <remarks>
    ///     Controls: walk admission reads the ground source's provider, so it ends when that provider stops sampling
    ///     ground; a document with no collision still cannot walk, and a full collision alone still can.
    /// </remarks>
    [Fact]
    public void GroundCollisionAdmitsWalkingAndExcludesAFullCollision()
    {
        var provider = new CameraMotionTestCollision { Ground = 0 };
        var ground = new WorldSceneGroundCollision(provider, "scene.terrain");
        var motion = new CameraMotionOptions(Vector3.UnitZ, 2, eyeHeight: 72, ceilingHeadroom: 45);
        var body = new SceneWalkBody(144, 60, 32, 180, .1f);
        var scene = new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
        {
            GroundCollision = ground, MotionOptions = motion, WalkBody = body
        };
        Assert.Same(ground, scene.GroundCollision);
        Assert.Null(scene.Collision);
        Assert.True(scene.CanWalk);
        Assert.Same(body, scene.ResolveWalkBody(motion));
        provider.CanSampleGround = false;
        Assert.False(scene.CanWalk);

        var full = new CameraMotionTestCollision();
        Assert.Throws<ArgumentException>(() => new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown,
            Bounds()) { Collision = full, GroundCollision = ground });
        Assert.Throws<ArgumentException>(() => new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown,
            Bounds()) { GroundCollision = ground, Collision = full });

        var none = new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds());
        Assert.Null(none.GroundCollision);
        Assert.False(none.CanWalk);
        var walled = new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds()) { Collision = full };
        Assert.Same(full, walled.Collision);
        Assert.Null(walled.GroundCollision);
        Assert.True(walled.CanWalk);
    }

    /// <summary>A stated vertical field of view rejects the same open-range violations as a perspective lens.</summary>
    /// <param name="fieldOfView">A non-finite value or one outside zero to mathematical pi.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(-.5f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(MathF.PI)]
    public void VerticalFieldOfViewRejectsInvalidValues(float fieldOfView)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
            {
                VerticalFieldOfViewRadians = fieldOfView
            });
    }

    /// <summary>
    ///     The optional value defaults to null and retains admissible values exactly, including the floats immediately
    ///     inside both limits; MathF.PI itself is above mathematical pi, so its predecessor is the upper control.
    /// </summary>
    [Fact]
    public void VerticalFieldOfViewKeepsNullAndAdjacentInRangeValues()
    {
        Assert.Null(new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
            .VerticalFieldOfViewRadians);
        ReadOnlySpan<float> values = [float.Epsilon, .5289f, MathF.BitDecrement(MathF.PI)];
        foreach (var value in values)
        {
            var scene = new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
            {
                VerticalFieldOfViewRadians = value
            };
            Assert.Equal(value, scene.VerticalFieldOfViewRadians);
        }
    }

    /// <summary>
    ///     A document declares no screen background by default, so its view keeps the clear color, and keeps the exact
    ///     source it is given, which the view borrows and never copies or disposes.
    /// </summary>
    [Fact]
    public void ScreenBackgroundDefaultsToNoneAndIsKeptAsGiven()
    {
        Assert.Null(new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds()).ScreenBackground);
        var source = new ScreenBackgroundTestSource(12, 1);
        var scene = new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
        {
            ScreenBackground = source
        };
        Assert.Same(source, scene.ScreenBackground);
    }

    /// <summary>The optional framing ratio preserves null and the exact finite positive source double.</summary>
    [Fact]
    public void PreferredAspectRatioDefaultsToNullAndRetainsSourcePrecision()
    {
        Assert.Null(new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds()).PreferredAspectRatio);
        foreach (var value in new[] { double.Epsilon, Math.BitIncrement(4d / 3), double.MaxValue })
        {
            var scene = new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
            {
                PreferredAspectRatio = value
            };
            Assert.Equal(value, scene.PreferredAspectRatio);
        }
    }

    /// <summary>Invalid source ratios refuse at document construction, before native framing or allocation.</summary>
    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void PreferredAspectRatioRejectsInvalidValues(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorldSceneDocument(Frame(), Vector3.UnitZ, SceneUnits.Unknown, Bounds())
                { PreferredAspectRatio = value });
    }

    /// <summary>Creates the north-up frame of a Z-up world.</summary>
    /// <returns>A mapped coordinate space.</returns>
    private static MapCoordinateSpace Frame()
    {
        return new MapCoordinateSpace("wrld", null, "units", Vector3.Zero, Vector3.UnitX, -Vector3.UnitY);
    }

    /// <summary>Creates scene bounds.</summary>
    /// <returns>Bounds.</returns>
    private static Bounds3 Bounds()
    {
        return new Bounds3(new Vector3(-8192), new Vector3(8192));
    }
}
