// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.PortraitHeadFigures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks that a head portrait holds the whole head: the head, every node below it and every sibling bound at its
///     place, easing the crop out only as far as they need.
/// </summary>
/// <remarks>
///     The figures stand at rest facing +Z on a square tile. Expected values are derived from the character camera axes
///     (30 degrees azimuth, 10 degrees elevation), not from the code: at rest the camera's up is (sin 10 sin 30, cos 10,
///     -sin 10 cos 30) and its right (cos 30, 0, sin 30). The 2 x 3 x 2 head box spans h = 2 sin 10 (sin 30 + cos 30) +
///     3 cos 10 = 3.428839 along up and w = 2.732051 along right; alone it is cropped h / 0.69 = 4.969332.
/// </remarks>
public sealed class PortraitHeadNodeWholeHeadTests
{
    private const int Body = 0;
    private const int Head = 1;
    private const int Third = 2;
    private const int Elsewhere = 3;

    /// <summary>
    ///     A jaw below the head that fits inside the head-high crop changes nothing. The jaw, x [-0.5, 0.5], y [9.75,
    ///     10.5], z [0, 1], lies within the head's extent along right and the view and adds 0.620002 below it, so the
    ///     whole head is 4.048841 tall: 4.048841 / 0.86 = 4.707954 is less than the head's own crop, and the jaw ends
    ///     0.07 + 4.048841 / 4.969332 = 0.884766 below the top edge.
    /// </summary>
    [Fact]
    public void ADescendantInsideTheHeadHighCropChangesNothing()
    {
        var alone = Evaluate(Build(Joints(Head), [Part(Body, BodyBox), Part(Head, HeadBox)]));
        var pose = Evaluate(Build(Joints(Head),
        [
            Part(Body, BodyBox), Part(Head, HeadBox), (Third, new Vector3(-.5f, 9.75f, 0), new Vector3(.5f, 10.5f, 1))
        ]));

        var expected = Measure(alone, Head);
        var measured = Measure(pose, Head);

        AssertSameRegion(expected.Region, measured.Region);
        Assert.Equal(expected.Facing, measured.Facing);
        var whole = Place(Frame(pose, measured), Points(pose, 1, 2));
        Assert.InRange(whole.Top, .069, .071);
        Assert.InRange(whole.Bottom, .883766, .885766);
    }

    /// <summary>
    ///     A jaw hanging wholly below the chin eases the crop out until it fits, the head turned or not. The jaw is a head
    ///     box 3 lower, so the whole head is 2 sin 10 (sin 30 + cos 30) + 6 cos 10 = 6.383262 tall and the crop
    ///     6.383262 / 0.86 = 7.422398: the whole head spans 0.07 to 0.93 of the height, and the head takes
    ///     3.428839 / 7.422398 = 0.461958 of it and 2.732051 / 7.422398 = 0.368082 of the width either side of center.
    /// </summary>
    /// <param name="turnDegrees">The head's turn about up, which turns the jaw below it.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(20f)]
    public void ADescendantBelowTheChinEasesTheCropUntilItFits(float turnDegrees)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turnDegrees * MathF.PI / 180);
        var pose = Evaluate(Build(Joints(Head), [Part(Body, BodyBox), Part(Head, HeadBox), BelowTheChin()],
            turn: (Head, turn)), clip: true);

        var measured = Measure(pose, Head);

        var frame = Frame(pose, measured);
        var head = Place(frame, Points(pose, 1));
        var whole = Place(frame, Points(pose, 1, 2));
        Assert.InRange(frame.Lens.VerticalExtent, 7.4223, 7.4225);
        Assert.InRange(whole.Top, .069, .071);
        Assert.InRange(whole.Bottom, .929, .931);
        Assert.InRange(head.Bottom - head.Top, .460958, .462958);
        Assert.InRange(head.Right, .367082, .369082);
        Assert.InRange(Math.Abs(head.Left + head.Right), 0, .00001);
        AssertHeld(measured.Region, Points(pose, 1, 2));
    }

    /// <summary>
    ///     A shell bound at the head's place under the same parent, such as a flame, is part of the head: its top takes
    ///     the margin and the crop is the larger of h / 0.69 and its height over 0.86. Reaching 0.5 above the crown and
    ///     0.5 below the chin it is 4.413647 tall, so the crop eases to 5.132147 and the head sits 0.5 cos 10 / 5.132147
    ///     = 0.095945 lower; reaching only above, it is 3.921243 tall, the crop stays 4.969332 and the head moves down
    ///     0.099089.
    /// </summary>
    /// <param name="shellBottom">The shell's lowest height; the head box's is 10.5.</param>
    /// <param name="crop">The derived crop height.</param>
    /// <param name="headTop">The derived crown, as a share of the image height below its top edge.</param>
    /// <param name="wholeBottom">The derived lowest point of head and shell, as a share of the image height.</param>
    [Theory]
    [InlineData(10f, 5.132147, .165945, .93)]
    [InlineData(10.5f, 4.969332, .169089, .859089)]
    public void ATwinShellAboveTheCrownIsPartOfTheHead(float shellBottom, double crop, double headTop,
        double wholeBottom)
    {
        var pose = Evaluate(Build(Joints(Body, HeadPivot),
        [
            Part(Body, BodyBox), Part(Head, HeadBox),
            (Third, new Vector3(-1, shellBottom, -.5f), new Vector3(1, 14, 1.5f))
        ]));

        var measured = Measure(pose, Head);

        var frame = Frame(pose, measured);
        var head = Place(frame, Points(pose, 1));
        var whole = Place(frame, Points(pose, 1, 2));
        Assert.InRange(frame.Lens.VerticalExtent, crop - .0001, crop + .0001);
        Assert.InRange(whole.Top, .069, .071);
        Assert.InRange(whole.Bottom, wholeBottom - .001, wholeBottom + .001);
        Assert.InRange(head.Top, headTop - .001, headTop + .001);
        Assert.InRange(Math.Abs(head.Left + head.Right), 0, .00001);
        AssertHeld(measured.Region, Points(pose, 1, 2));
    }

    /// <summary>
    ///     Of rigid parts, a sibling at the head's own rest place under the same parent is part of the head and one placed
    ///     elsewhere is not. The twin holds the shell above that reaches 0.5 above the crown and 0.5 below the chin, so the
    ///     numbers are that case's: the crop eases to 5.132147 and the crown sits 0.165945 below the top edge. The sibling
    ///     placed elsewhere holds a box down to a height of 4, which would ease the crop to about 12 if it counted.
    /// </summary>
    [Fact]
    public void ARigidSiblingAtTheHeadsRestPlaceIsPartOfTheHead()
    {
        var place = new SceneTrs(HeadPivot, Quaternion.Identity, Vector3.One);
        SceneNode[] nodes =
        [
            new("body", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [Head, Third, Elsewhere], 0),
            new("head", place, meshIndex: 1),
            new("shell", place, meshIndex: 2),
            new("elsewhere", new SceneTrs(new Vector3(0, 10.5f, 0), Quaternion.Identity, Vector3.One), meshIndex: 3)
        ];
        var pose = Evaluate(new ModelDocument("fixture", "figure", [new SceneDefinition("figure", [Body])], nodes,
        [
            RigidBox(BodyBox.Minimum, BodyBox.Maximum),
            RigidBox(HeadBox.Minimum - HeadPivot, HeadBox.Maximum - HeadPivot),
            RigidBox(new Vector3(-1, 0, -.5f), new Vector3(1, 4, 1.5f)),
            RigidBox(new Vector3(-1, -6.5f, -.5f), new Vector3(1, -.5f, 1.5f))
        ]));

        var measured = Measure(pose, Head);

        var frame = Frame(pose, measured);
        Vector3[] both = [.. NodePoints(pose, Head), .. NodePoints(pose, Third)];
        var head = Place(frame, NodePoints(pose, Head));
        var whole = Place(frame, both);
        Assert.InRange(frame.Lens.VerticalExtent, 5.132147 - .0001, 5.132147 + .0001);
        Assert.InRange(whole.Top, .069, .071);
        Assert.InRange(whole.Bottom, .929, .931);
        Assert.InRange(head.Top, .164945, .166945);
        Assert.InRange(Math.Abs(head.Left + head.Right), 0, .00001);
        AssertHeld(measured.Region, both);
    }

    /// <summary>The same shell on a sibling bound elsewhere is not part of the head: the region is the head's alone.</summary>
    [Fact]
    public void ASiblingBoundElsewhereIsNotPartOfTheHead()
    {
        var alone = Evaluate(Build(Joints(Head), [Part(Body, BodyBox), Part(Head, HeadBox)]));
        var pose = Evaluate(Build(Joints(Body, new Vector3(0, 10.5f, 0)),
            [Part(Body, BodyBox), Part(Head, HeadBox), (Third, new Vector3(-1, 10, -.5f), new Vector3(1, 14, 1.5f))]));

        var expected = Measure(alone, Head);
        var measured = Measure(pose, Head);

        Assert.Equal(expected.Region.FaceAnchor, measured.Region.FaceAnchor);
        for (var corner = 0; corner < 8; corner++)
        {
            Assert.Equal(expected.Region.FramingCorner(corner), measured.Region.FramingCorner(corner));
        }

        Assert.Equal(expected.Facing, measured.Facing);
    }

    /// <summary>
    ///     On a flattened skeleton, where every joint hangs from one synthetic root, the document tells no relatives and
    ///     the head is measured alone; the source's hierarchy, passed as parents, puts the jaw back below the head and
    ///     eases the crop as on the parented figure. The jaw hinges below the head's pivot, so on the flattened skeleton
    ///     it is not a sibling bound at the head's own place either.
    /// </summary>
    [Fact]
    public void SuppliedParentsReplaceAFlatHierarchy()
    {
        (int, Vector3, Vector3)[] parts = [Part(Body, BodyBox), Part(Head, HeadBox), BelowTheChin()];
        var hinge = new Vector3(0, 9.5f, 0);
        var alone = Evaluate(Build(Joints(Head), [Part(Body, BodyBox), Part(Head, HeadBox)]));
        var parented = Evaluate(Build(Joints(Head, hinge), parts));
        var flat = Evaluate(Build(Joints(Head, hinge), parts, flat: true));
        Assert.Equal(5, flat.Document.Nodes.Count);

        AssertSameRegion(Measure(alone, Head).Region, Measure(flat, Head).Region);
        AssertSameRegion(Measure(parented, Head).Region, Measure(flat, Head, [-1, Body, Head, -1, -1]).Region);
        AssertSameRegion(Measure(flat, Head).Region, Measure(parented, Head, [-1, -1, -1, -1]).Region);
    }

    /// <summary>The body, the head under it and a third joint under the given parent.</summary>
    /// <param name="thirdParent">The third joint's parent.</param>
    /// <param name="thirdPivot">The third joint's pivot, or null for the head's.</param>
    /// <returns>Three joints.</returns>
    private static (string, int, Vector3)[] Joints(int thirdParent, Vector3? thirdPivot = null)
    {
        return
        [
            ("body", -1, Vector3.Zero), ("head", Body, HeadPivot), ("third", thirdParent, thirdPivot ?? HeadPivot)
        ];
    }

    /// <summary>A jaw box the head box's size, directly below it.</summary>
    /// <returns>The third joint's box.</returns>
    private static (int, Vector3, Vector3) BelowTheChin()
    {
        return (Third, new Vector3(-1, 7.5f, -.5f), new Vector3(1, 10.5f, 1.5f));
    }

    /// <summary>Copies the posed vertices a rigid node draws.</summary>
    /// <param name="pose">A published pose.</param>
    /// <param name="node">A node that draws one rigid primitive.</param>
    /// <returns>Its posed vertices.</returns>
    private static Vector3[] NodePoints(ScenePoseWorkspace pose, int node)
    {
        var instance = Enumerable.Range(0, pose.Instances.Count)
            .Single(index => pose.Instances[index].NodeIndex == node);
        return pose.GetWorldPositions(instance).ToArray();
    }

    /// <summary>Weights a fixture box to a joint.</summary>
    /// <param name="joint">The joint.</param>
    /// <param name="box">The box.</param>
    /// <returns>The part.</returns>
    private static (int, Vector3, Vector3) Part(int joint, (Vector3 Minimum, Vector3 Maximum) box)
    {
        return (joint, box.Minimum, box.Maximum);
    }
}
