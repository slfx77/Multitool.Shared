// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models;

/// <summary>Checks default-animation source ownership, identity defaults and the caller's native time boundary.</summary>
public sealed class SceneGranny1SrtCurveTests
{
    /// <summary>A present position-only track receives identity rotation/scale before its nonidentity raw-bind mapping.</summary>
    [Fact]
    public void PartialTrackUsesIdentityComponentsInsteadOfTargetRest()
    {
        var bind = new SceneGrannySrt(new Vector3(1, 2, 3), new Quaternion(0, 0, .5f, .5f), Matrix4x4.Identity);
        var position = new SceneGrannyCurve(0, 3, [0], [3, 5, 7]);
        var source = new SceneGranny1SrtCurve(bind, position, null,
            cancellationToken: TestContext.Current.CancellationToken);
        var frame = source.SampleFrame(0, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(1.5f, 2.75f, 7), frame.Translation);
        Assert.Equal(new Quaternion(0, 0, 0, .6875f), frame.Rotation);
        Assert.Equal(Matrix4x4.CreateScale(.25f, .25f, 1), frame.ScaleShear);
        var expected = Matrix4x4.CreateScale(.25f, .25f, 1);
        expected.Translation = new Vector3(1.5f, 2.75f, 7);
        Assert.Equal(expected, source.Sample(0, TestContext.Current.CancellationToken));
        Assert.Equal(bind, source.BindFrame);
    }

    /// <summary>The default-animation caller stores time before the raw sampler's double-time inclusive search.</summary>
    [Fact]
    public void CallerTimeStorePrecedesKeySelection()
    {
        var positions = new SceneGrannyCurve(0, 3, [0, 1, 2], [0, 0, 0, 10, 20, 30, 40, 50, 60]);
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, positions, null,
            cancellationToken: TestContext.Current.CancellationToken);
        var after = Math.BitIncrement(1d);
        Assert.Equal(1f, (float)after);
        Span<float> raw = stackalloc float[3];
        SceneGranny1CurveSampler.Sample(positions, after, raw, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(40, 50, 60), new Vector3(raw));
        Assert.Equal(new Vector3(10, 20, 30), source.Sample(after, TestContext.Current.CancellationToken).Translation);
    }

    /// <summary>Three complete source rows preserve signed asymmetric shear and snapshot only immutable curve references.</summary>
    [Fact]
    public void ScaleRowsRetainShearAndIndependentTimeline()
    {
        var first = new SceneGrannyCurve(0, 3, [-2, 4], [2, .5f, -.25f, 3, .25f, -.5f]);
        var second = new SceneGrannyCurve(0, 3, [-2, 4], [.75f, -3, 1, -.25f, 2, .5f]);
        var third = new SceneGrannyCurve(0, 3, [-2, 4], [1, -.5f, 4, .5f, -.75f, -2]);
        SceneGrannyCurve[] rows = [first, second, third];
        var rotation = new SceneGrannyCurve(0, 4, [-3, 7], [0, 0, 0, 1, 0, 0, 0, 1]);
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, rotation, rows,
            TestContext.Current.CancellationToken);
        rows[0] = third;
        Assert.Same(first, source.ScaleRows[0]);
        Assert.Equal(-3f, source.StartSeconds);
        Assert.Equal(7f, source.StopSeconds);
        Assert.Equal(new Matrix4x4(2, .5f, -.25f, 0, .75f, -3, 1, 0, 1, -.5f, 4, 0, 0, 0, 0, 1),
            source.Sample(-2, TestContext.Current.CancellationToken));
        Assert.Equal(new Matrix4x4(3, .25f, -.5f, 0, -.25f, 2, .5f, 0, .5f, -.75f, -2, 0, 0, 0, 0, 1),
            source.Sample(4, TestContext.Current.CancellationToken));
        var collection = Assert.IsAssignableFrom<IList<SceneGrannyCurve>>(source.ScaleRows);
        Assert.True(collection.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => collection[0] = third);
    }

    /// <summary>Entirely absent tracks, mismatched source domains and the wrong scalar widths are explicit admission errors.</summary>
    [Fact]
    public void InvalidWholeTrackAndScaleDomainsAreRejected()
    {
        var row = new SceneGrannyCurve(0, 3, [0], [1, 2, 3]);
        var other = new SceneGrannyCurve(0, 3, [1], [1, 2, 3]);
        Assert.Throws<ArgumentException>(() => new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, null,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, row,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, null,
            [row, row], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, null,
            [row, other, row], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, null,
            [row, row, row, row], TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation, invalid time and source-domain failures leave the immutable source reusable for valid requests.</summary>
    [Fact]
    public void FailureAndCancellationDoNotChangeTheSource()
    {
        var position = new SceneGrannyCurve(1, 3, [0, 1, 1], [0, 0, 0, 1, 2, 3, 4, 5, 6]);
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, position, null,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Throws<OperationCanceledException>(() => source.Sample(0, new CancellationToken(true)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            source.Sample(double.NaN, TestContext.Current.CancellationToken));
        Assert.Throws<ArithmeticException>(() => source.Sample(double.MaxValue, TestContext.Current.CancellationToken));
        Assert.Throws<ArithmeticException>(() => source.Sample(2, TestContext.Current.CancellationToken));
        Assert.Equal(new Vector3(1, 2, 3), source.Sample(1, TestContext.Current.CancellationToken).Translation);
        Assert.Equal(new[] { 0f, 1, 1 }, position.Times);
    }
}
