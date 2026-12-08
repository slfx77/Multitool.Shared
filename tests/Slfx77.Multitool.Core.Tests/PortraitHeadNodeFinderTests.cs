// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.PortraitHeadFigures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks the head found for a figure whose source names none: the axial joint that reaches highest as the figure
///     was built, cut at the top of its limbs when it carries them.
/// </summary>
/// <remarks>
///     The figures face +Z with up along Y, so the finder's right is -X and the vertical axis is the middle of the
///     figure's x range.
/// </remarks>
public sealed class PortraitHeadNodeFinderTests
{
    private const int Body = 0;
    private const int Head = 1;

    /// <summary>With arms beside the body and the head on top, the found head is the head, measured as if named.</summary>
    [Fact]
    public void WithoutANamedHeadTheTopmostAxialPartIsFound()
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 20 * MathF.PI / 180);
        var pose = Evaluate(Build(Standing(), StandingParts(new Vector3(2, 9, 1)), turn: (Head, turn)), clip: true);

        AssertFoundAsNamed(pose);
    }

    /// <summary>
    ///     A torso that carries the head bulb on a collar and two arms is cut at the arms' top, 8.5: the found geometry
    ///     is the collar, x [-6, 6], y [9, 10], z [-1, 1], and the bulb, x [-1, 1], y [10, 13], z [-0.5, 1.5]. On the
    ///     character camera's up it spans 8.191941 to 12.964517, so h = 4.772575 and the crop is h / 0.69 = 6.916776;
    ///     the collar's corners reach 6 cos 30 + 0.5 = 5.696152 either side, 1.647054 of the half-width, and are cut.
    ///     Uncut, the torso box below the arms would make the head 13 tall; with the width in the crop it would be
    ///     2.2 * 5.696152 = 12.531534.
    /// </summary>
    [Fact]
    public void AFoundTorsoIsCutAtItsLimbsTopAndCroppedByHeight()
    {
        var pose = Evaluate(Build(
            [
                ("torso", -1, Vector3.Zero), ("left", Body, new Vector3(-7, 8.5f, 0)),
                ("right", Body, new Vector3(7, 8.5f, 0))
            ],
            [
                (Body, new Vector3(-2, 0, -1), new Vector3(2, 8, 1)),
                (Body, new Vector3(-6, 9, -1), new Vector3(6, 10, 1)),
                (Body, new Vector3(-1, 10, -.5f), new Vector3(1, 13, 1.5f)),
                (1, new Vector3(-7.5f, 2, -.5f), new Vector3(-6.5f, 8.5f, .5f)),
                (2, new Vector3(6.5f, 2, -.5f), new Vector3(7.5f, 8.5f, .5f))
            ]));

        var measured = Measure(pose, null);

        Assert.Equal(Vector3.UnitZ, measured.Facing);
        var frame = Frame(pose, measured);
        var found = Place(frame, Points(pose, 1, 2));
        Assert.InRange(frame.Lens.VerticalExtent, 6.9167, 6.9169);
        Assert.InRange(found.Top, .069, .071);
        Assert.InRange(found.Bottom, .759, .761);
        Assert.InRange(found.Right, 1.646054, 1.648054);
        Assert.InRange(Math.Abs(found.Left + found.Right), 0, .00001);
        Assert.True(Place(frame, Points(pose, 0)).Bottom > 1.5);
    }

    /// <summary>
    ///     The finder reads the figure as built: a clip that turns the head over, down beside the body's top, still finds
    ///     the head, where a finder reading the posed figure would take the body.
    /// </summary>
    [Fact]
    public void TheFinderReadsBindPositions()
    {
        var over = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI);
        var pose = Evaluate(Build(Standing(), StandingParts(new Vector3(2, 10, 1)), turn: (Head, over)), clip: true);
        var head = Points(pose, 1);
        Assert.True(head.Max(point => point.Y) < 10, "The posed head is below the body's top.");

        AssertFoundAsNamed(pose);
    }

    /// <summary>
    ///     Nothing is found, and nothing is measured, when no joint spans the vertical axis, when an arm reaches above
    ///     the joint that does, when the figure is built only from rigid parts, or when the front is along up.
    /// </summary>
    [Fact]
    public void NothingIsFoundWithoutAnAxialJointOrAboveTheLimbs()
    {
        var apart = Evaluate(Build([("left", -1, new Vector3(-2, 0, 0)), ("right", -1, new Vector3(2, 0, 0))],
        [
            (0, new Vector3(-3, 0, -1), new Vector3(-1, 10, 1)), (1, new Vector3(1, 0, -1), new Vector3(3, 10, 1))
        ]));
        var raised = Evaluate(Build(
            [("torso", -1, Vector3.Zero), ("left", Body, new Vector3(-3, 9, 0)), ("right", Body, new Vector3(3, 9, 0))],
            [
                (Body, new Vector3(-2, 0, -1), new Vector3(2, 9, 1)),
                (1, new Vector3(-3.5f, 4, -.5f), new Vector3(-2.5f, 9, .5f)),
                (2, new Vector3(2.5f, 9, -.5f), new Vector3(3.5f, 14, .5f))
            ]));
        var rigid = Evaluate(Rigid());
        var standing = Evaluate(Build(Standing(), StandingParts(new Vector3(2, 9, 1))));

        AssertNothingFound(apart, Vector3.UnitZ);
        AssertNothingFound(raised, Vector3.UnitZ);
        AssertNothingFound(rigid, Vector3.UnitZ);
        AssertNothingFound(standing, Vector3.UnitY);
        Measure(standing, null);
    }

    /// <summary>Checks that the found head measures the same region and facing as naming the head.</summary>
    /// <param name="pose">A published pose of a standing figure.</param>
    private static void AssertFoundAsNamed(ScenePoseWorkspace pose)
    {
        var named = Measure(pose, Head);
        var found = Measure(pose, null);

        Assert.Equal(named.Facing, found.Facing);
        Assert.Equal(named.Region.FaceAnchor, found.Region.FaceAnchor);
        for (var corner = 0; corner < 8; corner++)
        {
            Assert.Equal(named.Region.FramingCorner(corner), found.Region.FramingCorner(corner));
        }
    }

    /// <summary>Checks that no head is found and nothing is measured.</summary>
    /// <param name="pose">A published pose.</param>
    /// <param name="front">The rest front to pass.</param>
    private static void AssertNothingFound(ScenePoseWorkspace pose, Vector3 front)
    {
        Assert.False(PortraitHeadNode.TryMeasure(pose, null, front, Vector3.UnitY, 1, null, out var region,
            out var facing, TestContext.Current.CancellationToken));
        Assert.Null(region);
        Assert.Equal(Vector3.Zero, facing);
    }

    /// <summary>A body, a head on it and two arms hanging beside it from its top.</summary>
    /// <returns>Four joints.</returns>
    private static (string, int, Vector3)[] Standing()
    {
        return
        [
            ("body", -1, Vector3.Zero), ("head", Body, HeadPivot), ("left", Body, new Vector3(-3, 9, 0)),
            ("right", Body, new Vector3(3, 9, 0))
        ];
    }

    /// <summary>The standing figure's boxes: the body up to the given corner, the head box and two arms.</summary>
    /// <param name="bodyMaximum">The body box's upper corner; its lower is (-2, 0, -1).</param>
    /// <returns>Four parts, one per joint.</returns>
    private static (int, Vector3, Vector3)[] StandingParts(Vector3 bodyMaximum)
    {
        return
        [
            (Body, new Vector3(-2, 0, -1), bodyMaximum), (Head, HeadBox.Minimum, HeadBox.Maximum),
            (2, new Vector3(-3.5f, 4, -.5f), new Vector3(-2.5f, 9, .5f)),
            (3, new Vector3(2.5f, 4, -.5f), new Vector3(3.5f, 9, .5f))
        ];
    }

    /// <summary>A figure of two rigid parts, a body box and a head box, with no skin.</summary>
    /// <returns>The figure.</returns>
    private static ModelDocument Rigid()
    {
        SceneNode[] nodes =
        [
            new("body", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [Head], 0),
            new("head", new SceneTrs(HeadPivot, Quaternion.Identity, Vector3.One), meshIndex: 1)
        ];
        return new ModelDocument("fixture", "figure", [new SceneDefinition("figure", [Body])], nodes,
        [
            RigidBox(BodyBox.Minimum, BodyBox.Maximum),
            RigidBox(HeadBox.Minimum - HeadPivot, HeadBox.Maximum - HeadPivot)
        ]);
    }
}
