// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Box figures for the whole-head and head-finder tests: one skinned mesh whose boxes are each weighted wholly to
///     one joint, every joint bound without rotation at its pivot, and the checks those tests share.
/// </summary>
internal static class PortraitHeadFigures
{
    /// <summary>The body box, weighted to a joint at the origin.</summary>
    internal static readonly (Vector3 Minimum, Vector3 Maximum) BodyBox =
        (new Vector3(-2, 0, -1), new Vector3(2, 9, 1));

    /// <summary>The 2 x 3 x 2 head box, weighted to a joint at <see cref="HeadPivot" />.</summary>
    internal static readonly (Vector3 Minimum, Vector3 Maximum) HeadBox =
        (new Vector3(-1, 10.5f, -.5f), new Vector3(1, 13.5f, 1.5f));

    /// <summary>The head joint's pivot.</summary>
    internal static readonly Vector3 HeadPivot = new(0, 10, 0);

    /// <summary>
    ///     Builds a figure: nodes 0 through n - 1 are the joints in order, node n draws the skinned mesh, and a flattened
    ///     or many-rooted figure has a synthetic skeleton root at node n + 1.
    /// </summary>
    /// <param name="joints">The joints, each with its parent joint (minus one for a root) and its bind pivot.</param>
    /// <param name="parts">The boxes, eight vertices each in part order, each weighted wholly to its joint.</param>
    /// <param name="flat">
    ///     Whether every joint is a scene root placed at its pivot, as a skeleton flattened for absolute part matrices is;
    ///     the binds and the rest positions are unchanged.
    /// </param>
    /// <param name="turn">An optional joint and the rotation a one-second clip turns it to from rest.</param>
    /// <returns>A figure whose skin's inverse binds are translations to the pivots.</returns>
    internal static ModelDocument Build(IReadOnlyList<(string Name, int Parent, Vector3 Pivot)> joints,
        IReadOnlyList<(int Joint, Vector3 Minimum, Vector3 Maximum)> parts, bool flat = false,
        (int Joint, Quaternion Rotation)? turn = null)
    {
        var nodes = new List<SceneNode>();
        for (var index = 0; index < joints.Count; index++)
        {
            var joint = joints[index];
            var nested = !flat && joint.Parent >= 0;
            var local = nested ? joint.Pivot - joints[joint.Parent].Pivot : joint.Pivot;
            var current = index;
            var children = flat
                ? Array.Empty<int>()
                : Enumerable.Range(0, joints.Count).Where(child => joints[child].Parent == current);
            nodes.Add(new SceneNode(joint.Name, new SceneTrs(local, Quaternion.Identity, Vector3.One), children));
        }

        nodes.Add(new SceneNode("skinned", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0));
        // A skin's joints must share an ancestor (SceneSkinValidation). As NMT's PsxV6SceneAdapter gives every
        // skeleton a synthetic root, a flattened or many-rooted figure gets one here, after the drawing node, so the
        // joints stay nodes 0 through n - 1 and the drawing node stays n.
        var rootJoints = Enumerable.Range(0, joints.Count).Where(index => flat || joints[index].Parent < 0).ToArray();
        int? skeletonRoot = null;
        if (rootJoints.Length > 1)
        {
            skeletonRoot = nodes.Count;
            nodes.Add(new SceneNode("figure_root", Matrix4x4.Identity, rootJoints));
        }

        int[] topJoints = skeletonRoot is { } synthetic ? [synthetic] : rootJoints;
        var roots = topJoints.Append(joints.Count);
        var vertices = parts.SelectMany(part => Box(part.Minimum, part.Maximum))
            .Select(point => new SceneVertex(point, Vector3.UnitZ, Vector4.One, Vector2.Zero)).ToArray();
        int[] box = [0, 1, 2, 3, 4, 5, 6, 7, 0];
        var indices = Enumerable.Range(0, parts.Count).SelectMany(part => box.Select(index => part * 8 + index));
        var influences = new SceneSkinInfluences(1, parts.SelectMany(part => Enumerable.Repeat(part.Joint, 8)),
            parts.SelectMany(_ => Enumerable.Repeat(1f, 8)));
        var mesh = new SceneMesh("figure",
            [new ScenePrimitive("figure", vertices, indices, skinInfluences: influences)]);
        var skin = new SceneSkin("figure", Enumerable.Range(0, joints.Count),
            joints.Select(joint => Matrix4x4.CreateTranslation(-joint.Pivot)), skeletonRoot);
        SceneAnimation[] clips = turn is { } rotation
            ?
            [
                new SceneAnimation("turn", [], transformTracks:
                [
                    new SceneTransformTrack(rotation.Joint, SceneTransformProperty.Rotation, [0, 1],
                    [
                        0, 0, 0, 1, rotation.Rotation.X, rotation.Rotation.Y, rotation.Rotation.Z,
                        rotation.Rotation.W
                    ])
                ])
            ]
            : [];
        return new ModelDocument("fixture", "figure", [new SceneDefinition("figure", roots)], nodes, [mesh],
            animations: clips, skins: [skin]);
    }

    /// <summary>Publishes the rest pose, or the turn clip's one-second sample.</summary>
    /// <param name="source">The figure.</param>
    /// <param name="clip">Whether to sample the turn clip instead of rest.</param>
    /// <returns>A published pose.</returns>
    internal static ScenePoseWorkspace Evaluate(ModelDocument source, bool clip = false)
    {
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        if (clip)
        {
            evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        }
        else
        {
            evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        }

        return pose;
    }

    /// <summary>Measures a figure that must measure, on a square tile with up along Y and the rest front along Z.</summary>
    /// <param name="pose">The published pose.</param>
    /// <param name="head">The named head, or null to find it.</param>
    /// <param name="parents">The hierarchy to pass, or null for the document's own.</param>
    /// <returns>The region and the facing.</returns>
    internal static (PortraitRegion Region, Vector3 Facing) Measure(ScenePoseWorkspace pose, int? head,
        IReadOnlyList<int>? parents = null)
    {
        Assert.True(PortraitHeadNode.TryMeasure(pose, head, Vector3.UnitZ, Vector3.UnitY, 1, parents,
            out var region, out var facing, TestContext.Current.CancellationToken));
        return (region, facing);
    }

    /// <summary>Frames the region as a square character tile does, over the figure's complete posed bounds.</summary>
    /// <param name="pose">The measured pose.</param>
    /// <param name="measured">The measured region and facing.</param>
    /// <returns>The shared portrait frame.</returns>
    internal static CameraFrame Frame(ScenePoseWorkspace pose, (PortraitRegion Region, Vector3 Facing) measured)
    {
        var all = Enumerable.Range(0, pose.Instances.Count)
            .SelectMany(instance => pose.GetWorldPositions(instance).ToArray()).ToArray();
        return PortraitFraming.Create(new Bounds3(all.Aggregate(Vector3.Min), all.Aggregate(Vector3.Max)),
            measured.Facing, Vector3.UnitY, 1, .01, measured.Region);
    }

    /// <summary>Copies the posed vertices of some parts of the figure's one skinned instance.</summary>
    /// <param name="pose">A published figure pose.</param>
    /// <param name="parts">Part ordinals, in the order the figure was built with.</param>
    /// <returns>Eight posed corners per part.</returns>
    internal static Vector3[] Points(ScenePoseWorkspace pose, params int[] parts)
    {
        var positions = pose.GetWorldPositions(0).ToArray();
        return parts.SelectMany(part => positions[(part * 8)..(part * 8 + 8)]).ToArray();
    }

    /// <summary>Places points in a tile image.</summary>
    /// <param name="frame">The tile frame.</param>
    /// <param name="points">Posed points.</param>
    /// <returns>
    ///     The highest and lowest point as shares of the image height below its top edge, and the leftmost and rightmost
    ///     in clip units across, where the edges are minus one and one.
    /// </returns>
    internal static (double Top, double Bottom, double Left, double Right) Place(CameraFrame frame, Vector3[] points)
    {
        var projected = points.Select(point => Vector4.Transform(new Vector4(point, 1), frame.ViewProjection))
            .ToArray();
        // Clip Y is +1 at the top edge and -1 at the bottom edge.
        return ((1 - (double)projected.Max(point => point.Y)) / 2, (1 - (double)projected.Min(point => point.Y)) / 2,
            projected.Min(point => point.X), projected.Max(point => point.X));
    }

    /// <summary>Checks that the region's box holds every point.</summary>
    /// <param name="region">The measured region.</param>
    /// <param name="points">Posed points the region must contain.</param>
    internal static void AssertHeld(PortraitRegion region, Vector3[] points)
    {
        var origin = region.FramingCorner(0);
        Vector3[] edges =
        [
            region.FramingCorner(1) - origin, region.FramingCorner(2) - origin, region.FramingCorner(4) - origin
        ];
        foreach (var point in points)
        {
            foreach (var edge in edges)
            {
                Assert.InRange(Vector3.Dot(point - origin, edge) / edge.LengthSquared(), -.0001f, 1.0001f);
            }
        }
    }

    /// <summary>Checks that two regions have the same anchor and corners, up to single-precision rounding.</summary>
    /// <param name="expected">The expected region.</param>
    /// <param name="actual">The actual region.</param>
    internal static void AssertSameRegion(PortraitRegion expected, PortraitRegion actual)
    {
        Near(expected.FaceAnchor, actual.FaceAnchor);
        for (var corner = 0; corner < 8; corner++)
        {
            Near(expected.FramingCorner(corner), actual.FramingCorner(corner));
        }
    }

    /// <summary>One unskinned box primitive, for a part drawn rigidly by its node.</summary>
    /// <param name="minimum">Lower corner, in the node's frame.</param>
    /// <param name="maximum">Upper corner, in the node's frame.</param>
    /// <returns>A single-primitive mesh.</returns>
    internal static SceneMesh RigidBox(Vector3 minimum, Vector3 maximum)
    {
        var vertices = Box(minimum, maximum)
            .Select(point => new SceneVertex(point, Vector3.UnitZ, Vector4.One, Vector2.Zero));
        return new SceneMesh("box", [new ScenePrimitive("box", vertices, [0, 1, 2, 3, 4, 5, 6, 7, 0])]);
    }

    /// <summary>Lists a box's eight corners by x, y and z minimum/maximum bits.</summary>
    /// <param name="minimum">Lower corner.</param>
    /// <param name="maximum">Upper corner.</param>
    /// <returns>Eight corners.</returns>
    private static IEnumerable<Vector3> Box(Vector3 minimum, Vector3 maximum)
    {
        return Enumerable.Range(0, 8).Select(index => new Vector3((index & 1) == 0 ? minimum.X : maximum.X,
            (index & 2) == 0 ? minimum.Y : maximum.Y, (index & 4) == 0 ? minimum.Z : maximum.Z));
    }
}
