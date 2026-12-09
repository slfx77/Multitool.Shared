// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuTestScenes;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     Builds the corner stream fixtures: documents, rest poses, placements, a recording corner source, the CPU twin of
///     the sprite vertex stage, and the readback checks.
/// </summary>
internal static class ScenePs1CornerTestScenes
{
    /// <summary>The fixture targets' side in pixels.</summary>
    private const int Size = 64;

    /// <summary>Writes one placement's corners.</summary>
    /// <param name="frame">The placement.</param>
    /// <returns>Whether the placement is drawn.</returns>
    internal delegate bool WriteCorners(in ScenePs1CornerFrame frame);

    /// <summary>The CPU twin of NeversoftMultitool's PSX_SPRITE_CORNER vertex stage, line for line (ExpandInClip).</summary>
    internal static Vector4 ExpandInClip(Vector3 anchor, Vector3 mate, float halfWidth, Matrix4x4 world,
        Matrix4x4 viewProjection, float cornerScale, float aspectScale)
    {
        var anchorWorld = Vector4.Transform(new Vector4(anchor, 1f), world);
        var mateWorld = Vector4.Transform(new Vector4(mate, 1f), world);
        var sigma = new Vector3(world.M11, world.M12, world.M13).Length();
        var anchorClip = Vector4.Transform(anchorWorld, viewProjection);
        var mateClip = Vector4.Transform(mateWorld, viewProjection);
        var p00 = new Vector3(viewProjection.M11, viewProjection.M21, viewProjection.M31).Length();
        var p11 = new Vector3(viewProjection.M12, viewProjection.M22, viewProjection.M32).Length();
        var du = (mateClip.X * anchorClip.W - anchorClip.X * mateClip.W) / p00;
        var dv = (mateClip.Y * anchorClip.W - anchorClip.Y * mateClip.W) / p11;
        var n = MathF.Sqrt(aspectScale * du * aspectScale * du + dv * dv);
        if (!(n > 0f))
        {
            return anchorClip;
        }

        return anchorClip + new Vector4(
            p00 * sigma * halfWidth * cornerScale * dv / n,
            -p11 * sigma * halfWidth * aspectScale * du / n,
            0f,
            0f);
    }

    /// <summary>Two flat quads in one mesh: an untouched strip at the bottom and the quad a source moves.</summary>
    internal static ModelDocument TwoQuads()
    {
        return Document([Material("flat", Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true), null)],
            [], [new SceneMesh("quads", [Quad(0, 8, 44, 56, 56, (32, 240, 128)), Quad(0, 16, 8, 40, 32, (240, 64, 16))])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
    }

    /// <summary>The same document with plain materials: no PS1 GPU program.</summary>
    internal static ModelDocument StripPrograms(ModelDocument document)
    {
        var material = SceneMaterial.FromSource("plain",
            new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert, null),
            new SceneRenderState(new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero,
                    clamp: false), new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false), false),
                new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false), cull: SceneCullMode.None));
        return Document([material], [], document.Meshes, document.Nodes);
    }

    /// <summary>A flat untextured quad over a pixel rectangle under the identity view.</summary>
    internal static ScenePrimitive Quad(int material, int left, int top, int right, int bottom,
        (byte R, byte G, byte B) packet)
    {
        return Primitive(material, [.. PixelQuad(Size, Size, left, top, right, bottom, 0.5f)
            .Select(corner => new Corner(corner.Position, corner.TexCoord, packet, false, false))], QuadIndices(1));
    }

    /// <summary>A primitive's vertex positions as the host would pose them under an identity node.</summary>
    internal static Vector3[] Posed(ScenePrimitive primitive)
    {
        return [.. primitive.Vertices.Select(static vertex => vertex.Position)];
    }

    /// <summary>The document's rest pose in its first scene, published as a host publishes it before drawing.</summary>
    internal static ScenePoseWorkspace Rest(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = ScenePoseEvaluator.CreateRetainingSourceGeometry(document, false, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        return pose;
    }

    /// <summary>A placement under a perspective camera at the given frame time, carrying the borrowed pose.</summary>
    internal static ScenePs1CornerPlacement Placement(ScenePoseWorkspace pose, int instance, int node, int mesh,
        int primitive, double seconds, Matrix4x4 viewProjection, Matrix4x4? world = null)
    {
        return new ScenePs1CornerPlacement(instance, node, mesh, primitive, pose, seconds, world ?? Matrix4x4.Identity,
            viewProjection, true, new Vector4(0, 0, 10, 1), default);
    }

    /// <summary>
    ///     Whether a pixel centre lies inside a convex quad (corners in order) by more than one pixel (true), outside by
    ///     more than one pixel (false), or within a pixel of an edge (null, not compared).
    /// </summary>
    internal static bool? Coverage(Vector2[] quad, int x, int y)
    {
        var point = new Vector2(x + 0.5f, y + 0.5f);
        var area = 0f;
        for (var index = 0; index < quad.Length; index++)
        {
            var a = quad[index];
            var b = quad[(index + 1) % quad.Length];
            area += a.X * b.Y - b.X * a.Y;
        }

        var nearest = float.MaxValue;
        for (var index = 0; index < quad.Length; index++)
        {
            var a = quad[index];
            var edge = quad[(index + 1) % quad.Length] - a;
            var offset = point - a;
            // Positive inside for either winding.
            var distance = MathF.Sign(area) * (edge.X * offset.Y - edge.Y * offset.X) / edge.Length();
            nearest = MathF.Min(nearest, distance);
        }

        if (nearest > 1)
        {
            return true;
        }

        return nearest < -1 ? false : null;
    }

    /// <summary>A pixel of a top-down BGRA readback of the given width.</summary>
    internal static (byte, byte, byte, byte) Pixel(byte[] color, int width, int x, int y)
    {
        var at = (y * width + x) * 4;
        return (color[at], color[at + 1], color[at + 2], color[at + 3]);
    }

    /// <summary>Asserts a BGRA pixel: exact on WARP, one per channel on a hardware adapter.</summary>
    internal static void AssertPixel(bool warpOnly, (byte, byte, byte, byte) expected, (byte, byte, byte, byte) actual,
        int x, int y)
    {
        var tolerance = warpOnly ? 0 : 1;
        Assert.True(Math.Abs(expected.Item1 - actual.Item1) <= tolerance &&
                    Math.Abs(expected.Item2 - actual.Item2) <= tolerance &&
                    Math.Abs(expected.Item3 - actual.Item3) <= tolerance && expected.Item4 == actual.Item4,
            $"Pixel ({x}, {y}) is {actual}, not {expected}{(warpOnly ? "" : " within one")}.");
    }

    /// <summary>Keeps every corner as it is.</summary>
    internal static bool Keep(in ScenePs1CornerFrame frame)
    {
        return true;
    }

    /// <summary>A corner source that records each call and lets the test write the corners.</summary>
    internal sealed class TestSource(IReadOnlyList<ScenePs1CornerTarget> targets, WriteCorners write)
        : INativeScenePs1CornerSource
    {
        /// <summary>Gets the calls in order.</summary>
        public List<(int Mesh, int Primitive, int Node, double Seconds)> Calls { get; } = [];

        /// <inheritdoc />
        public IReadOnlyList<ScenePs1CornerTarget> Targets => targets;

        /// <inheritdoc />
        public bool Write(in ScenePs1CornerFrame frame)
        {
            Calls.Add((frame.MeshIndex, frame.PrimitiveIndex, frame.NodeIndex, frame.PresentationTimeSeconds));
            return write(in frame);
        }
    }
}
