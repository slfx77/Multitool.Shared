// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePaletteLightTestScenes;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Tests the production color and inspection lens controls on WARP.</summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ScenePaletteLightLensGpuTests
{
    private const string WindowsReason = "Requires Windows WARP and D3DCompiler.";
    private const int Size = 64;
    private static readonly byte[] Bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    /// <summary>Reports whether the Windows shader compiler and software adapter are available.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>The same tilted, textured card is independently pinned in ScenePaletteLightDrawBaselineTests.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ExplicitLevelAxisAndFullFadeMatchTheTwoPinnedBaselineCards()
    {
        var previousLens = ScenePaletteLightDrawBaselineTests.DrawBaseline(true);
        Assert.Equal(previousLens, ScenePaletteLightDrawBaselineTests.DrawBaseline(true, 0f, -Vector3.UnitZ));
        var ordinary = ScenePaletteLightDrawBaselineTests.DrawBaseline(false);
        Assert.Equal(ordinary, ScenePaletteLightDrawBaselineTests.DrawBaseline(true, 1f, Vector3.UnitX));
    }

    /// <summary>The two texture readings differ at every sample in six aligned interior blocks.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void HalfArtFadeUsesEightArtSamplesPerBayerBlock()
    {
        var art = SideWall(176, 156, 0f, 0f);
        var ordinary = SideWall(176, 156, 1f, 0f);
        var mixed = SideWall(176, 156, 0.5f, 0f);
        for (var y = 24; y < 32; y++)
        {
            for (var x = 44; x < 56; x++)
            {
                var at = (y * Size + x) * 4;
                Assert.Equal(byte.MaxValue, mixed[at + 3]);
                Assert.Equal((byte)0, art[at]);
                Assert.Equal((byte)210, ordinary[at]);
                Assert.Equal(Bayer[(y % 4) * 4 + x % 4] < 8 ? art[at] : ordinary[at], mixed[at]);
            }
        }
    }

    /// <summary>A yawed camera sees beyond the art window with the bend on the authored forward.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void YawedCardUsesOrdinaryTileOutsideTheAuthoredWindow()
    {
        var bounded = SideWall(176, 156, 0f, 5f);
        var extended = SideWall(1_000_000, 1_000_000, 0f, 5f);
        for (var y = 28; y < 32; y++)
        {
            Assert.Equal((byte)0, bounded[(y * Size + 50) * 4]);
            for (var x = 55; x < 59; x++)
            {
                var at = (y * Size + x) * 4;
                Assert.Equal(byte.MaxValue, bounded[at + 3]);
                Assert.Equal(byte.MaxValue, extended[at + 3]);
                Assert.Equal((byte)210, bounded[at]);
                Assert.Equal((byte)0, extended[at]);
            }
        }
    }

    /// <summary>Door coverage has the same ordered thresholds in color, full-frame IDs and shifted click IDs.</summary>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(0f, 0, 0)]
    [InlineData(1f, 0, 0)]
    [InlineData(0.5f, 0, 0)]
    [InlineData(0.8125f, 2, 0)]
    [InlineData(0.8125f, 0, 2)]
    [InlineData(0.9375f, 2, 2)]
    public void DoorDitherMatchesColorFullFrameAndClick(float fade, int quadX, int quadY)
    {
        const int side = 8;
        var (png, image, digest) = Png(1, 1, static (_, _) => 210);
        var door = Program(digest, true);
        var env = FixtureEnvironment([], [image]);
        var camera = new ScenePaletteLightGpuDraw.Camera(Matrix4x4.Identity, Vector3.Zero, -Vector3.UnitZ, false);
        var color = ScenePaletteLightGpuDraw.Draw(true, png, door, env, Quad(0), camera, side, side, 1, fade);
        ScenePoseInstance[] instances = [new(0, 0, 0, null)];
        var token = TestContext.Current.CancellationToken;
        var ids = ScenePaletteLightInspectionDraw.Inspect(true, png, door, env, side, 1, instances, token, fade);
        var click = ScenePaletteLightInspectionDraw.Inspect(true, png, door, env, side, 1, instances, token, fade,
            new Vector2(-quadX, -quadY));
        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                bool shown = (Bayer[(y % 4) * 4 + x % 4] + 0.5f) / 16f >= 1f - fade;
                var index = y * side + x;
                // A hidden layer leaves the transparent magenta clear. A shown layer gives opaque palette entry 210.
                Assert.Equal(shown ? (byte)210 : byte.MaxValue, color[index * 4]);
                Assert.Equal(shown ? (byte)210 : (byte)0, color[index * 4 + 1]);
                Assert.Equal(shown ? (byte)210 : byte.MaxValue, color[index * 4 + 2]);
                Assert.Equal(shown ? byte.MaxValue : (byte)0, color[index * 4 + 3]);
                Assert.Equal(shown ? 1u : 0u, ids.InstancePlusOne[index]);
            }
        }

        for (var y = 0; y < 2; y++)
        {
            for (var x = 0; x < 2; x++)
            {
                Assert.Equal(ids.InstancePlusOne[(quadY + y) * side + quadX + x], click.InstancePlusOne[y * side + x]);
            }
        }
    }

    /// <summary>A small positive fade crosses a pixel centre by more than one D3D subpixel.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void AThousandthOfFadeChangesCoverageAtTheNearMissEdge()
    {
        var (png, image, digest) = Png(1, 1, static (_, _) => 210);
        var scale = new ScenePaletteLightDepthScale(1, 32, 0, 8, 0, 8, 0, 6, 0.25f, 16.511f, 0,
            Vector3.UnitY, "test.edge");
        var env = FixtureEnvironment([], [image], depthScale: scale);
        var camera = Camera(new Vector3(0, 0, 2), -Vector3.UnitZ);
        var program = Program(digest);
        var card = Quad(0);
        var full = ScenePaletteLightGpuDraw.Draw(true, png, program, env, card, camera, Size, Size, 1);
        var eased = ScenePaletteLightGpuDraw.Draw(true, png, program, env, card, camera, Size, Size, 1, 1e-3f);
        // The left edge moves from 40.511 toward 16. Pixel centre 40.5 becomes covered.
        var at = (32 * Size + 40) * 4 + 3;
        Assert.Equal((byte)0, full[at]);
        Assert.Equal(byte.MaxValue, eased[at]);
        Assert.Equal(byte.MaxValue, full[at + 4]);
    }

    private static byte[] SideWall(float viewWidth, float viewHeight, float artFade, float yawDegrees)
    {
        var (png, image, digest) = Png(2, 1, static (x, _) => x == 0 ? 0 : 210);
        var map = new ScenePaletteLightArtMap(digest, 150, 78, 100, 1, 0, 0, 1, 1000, 16, -1, 1, 32,
            viewWidth, viewHeight);
        var scale = new ScenePaletteLightDepthScale(1, 32, 0, 40, 6, 8, 0, 6, 0.25f, 0, 0,
            Vector3.UnitY, "test.side").WithArtMap(map);
        var source = Quad(0);
        // Camera-right x is constant, depth runs horizontally from five to one. Geometric U=.75 selects
        // texel 1, and the authored log coordinate wraps to texel 0 throughout the tested strip.
        var wall = new ScenePrimitive("side wall", source.Vertices.Select(static vertex => vertex with
        {
            Position = new Vector3(1, vertex.Position.Y * 4, -3 + vertex.Position.X * 2),
            TexCoord = new Vector2(0.75f, 0.5f)
        }), source.Indices, 0);
        var yaw = yawDegrees * MathF.PI / 180f;
        var camera = Camera(Vector3.Zero, new Vector3(MathF.Sin(yaw), 0, -MathF.Cos(yaw)));
        var environment = FixtureEnvironment([], [image], depthScale: scale);
        return ScenePaletteLightGpuDraw.Draw(true, png, Program(digest), environment, wall, camera, Size, Size,
            1, 0f, -Vector3.UnitZ, artFade);
    }

    private static ScenePaletteLightGpuDraw.Camera Camera(Vector3 eye, Vector3 forward)
    {
        var view = Matrix4x4.CreateLookAt(eye, eye + forward, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 2f, 1f, 0.1f, 20f);
        return new ScenePaletteLightGpuDraw.Camera(view * projection, eye, forward, true);
    }

    private static ScenePaletteLightProgram Program(string digest, bool lensDoor = false) =>
        new(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)]),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), lensDoor: lensDoor);
}
