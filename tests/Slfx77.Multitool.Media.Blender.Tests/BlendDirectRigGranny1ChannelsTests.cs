// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks the Granny 1 knot-span Bezier channels, the split-node fold and the package rows of the synthetic split rig
///     against the qualified runtime, without starting Blender.
/// </summary>
/// <remarks>
///     With an identity basis the requested and stored rests equal the bind worlds, so joint 0's bone map is the
///     identity and its location channel is the runtime's local translation.
/// </remarks>
public sealed class BlendDirectRigGranny1ChannelsTests
{
    /// <summary>The location channel is keyed at the four knots and its handles are the exact degree elevation.</summary>
    [Fact]
    public void LocationIsKeyedAtTheKnotsWithElevatedHandles()
    {
        var token = TestContext.Current.CancellationToken;
        var (source, actions) = Create(Quaternion.Identity);
        var location = Channel(actions, 0, "location");
        Assert.Equal(BlendDirectRigGranny1Fixture.Knots, location.Times);
        Assert.Equal(3, location.Width);
        Assert.All(location.SegmentInterpolations, static mode => Assert.Equal("BEZIER", mode));
        var curve = Track(source, 0).Translation!;
        var spans = SceneGranny1CurveSpans.Enumerate(curve, 0, 1, token);
        Assert.Equal(3, spans.Count);
        for (var span = 0; span < spans.Count; span++)
        {
            var (start, end, controls) = spans[span];
            var step = ((double)end - start) / 3;
            Assert.Equal((float)(start + step), location.HandleRightTimes[span]);
            Assert.Equal((float)(end - step), location.HandleLeftTimes[span + 1]);
            for (var lane = 0; lane < 3; lane++)
            {
                Near((controls[lane] + 2 * controls[3 + lane]) / 3, location.HandleRightValues[span * 3 + lane]);
                Near((controls[6 + lane] + 2 * controls[3 + lane]) / 3, location.HandleLeftValues[(span + 1) * 3 + lane]);
                Near(controls[6 + lane], location.Values[(span + 1) * 3 + lane]);
            }
        }

        // The numbers of fixture_numbers.py: keys 0, 0.5, 1.0101010 and 3 and their elevated handles.
        Near(.5, location.Values[3]);
        Near(1.0101010098729544, location.Values[6]);
        Near(3, location.Values[9]);
        Near(.16666666666666666, location.HandleLeftValues[3]);
        Near(.83333333333333337, location.HandleRightValues[3]);
        Near(1.0033670032909847, location.HandleLeftValues[6]);
        Near(1.6700336699576515, location.HandleRightValues[6]);
        Near(2.3333333333333335, location.HandleLeftValues[9]);
    }

    /// <summary>
    ///     At a quarter, a half and three quarters of every span the Bezier equals the qualified runtime's local
    ///     translation and rotation within 1e-6 of max(1, |value|).
    /// </summary>
    [Fact]
    public void BezierMatchesTheQualifiedRuntimeInsideEverySpan()
    {
        var token = TestContext.Current.CancellationToken;
        var (source, actions) = Create(Quaternion.Identity);
        var runtime = Track(source, 0);
        var location = Channel(actions, 0, "location");
        var rotation = Channel(actions, 0, "rotation_quaternion");
        Assert.Equal(new[] { 0f, 1f }, rotation.Times);
        Assert.Equal("LINEAR", Assert.Single(rotation.SegmentInterpolations));
        foreach (var fraction in new[] { .25, .5, .75 })
        {
            for (var key = 0; key + 1 < location.Times.Count; key++)
            {
                var seconds = location.Times[key] + fraction * ((double)location.Times[key + 1] - location.Times[key]);
                var translation = runtime.Sample(seconds, token).Translation;
                float[] expected = [translation.X, translation.Y, translation.Z];
                for (var lane = 0; lane < 3; lane++)
                {
                    var actual = Bezier(location, key, lane, fraction);
                    var value = (double)expected[lane];
                    Assert.True(Math.Abs(actual - value) <= 1e-6 * Math.Max(1, Math.Abs(value)),
                        $"Span {key}, fraction {fraction}, lane {lane}: Bezier {actual:R}, runtime {value:R}.");
                }
            }

            var frame = runtime.SampleFrame(fraction, token).Rotation;
            var written = Quaternion.Normalize(new Quaternion(
                (float)Linear(rotation, 1, fraction), (float)Linear(rotation, 2, fraction),
                (float)Linear(rotation, 3, fraction), (float)Linear(rotation, 0, fraction)));
            var source0 = Quaternion.Normalize(frame);
            Assert.True(Math.Abs(Quaternion.Dot(written, source0)) >= 1 - 1e-6,
                $"Rotation at {fraction}: written {written}, runtime {source0}.");
        }
    }

    /// <summary>
    ///     Regression witness: the ordinary route's 4,096-step LINEAR lattice misses the first span by about 7.45e-5,
    ///     beyond 1e-6, which the exact Bezier keys do not.
    /// </summary>
    [Fact]
    public void FourThousandStepLinearLatticeMissesTheFirstSpan()
    {
        var token = TestContext.Current.CancellationToken;
        var runtime = Track(BlendDirectRigGranny1Fixture.Source(Quaternion.Identity), 0);
        const double step = 1d / 4096;
        double worst = 0;
        for (var k = 0; (k + 1) * step <= BlendDirectRigGranny1Fixture.Knots[1]; k++)
        {
            var first = runtime.Sample(k * step, token).M41;
            var last = runtime.Sample((k + 1) * step, token).M41;
            var middle = runtime.Sample((k + .5) * step, token).M41;
            worst = Math.Max(worst, Math.Abs(((double)first + last) / 2 - middle));
        }

        Assert.True(worst > 1e-6, "Lattice miss " + worst);
        Assert.InRange(worst, 7e-5, 8e-5);
    }

    /// <summary>The held scale/shear is not animated, and the folded split node makes joint 1 a child of joint 0.</summary>
    [Fact]
    public void HeldScaleIsConstantAndTheSplitNodeFolds()
    {
        var (source, actions) = Create(Quaternion.Identity);
        Assert.Equal(new[] { -1, 0 }, actions.ParentJoints);
        Assert.DoesNotContain(actions.Actions[0].Channels,
            static channel => channel.Property == "scale" && channel.Times.Count > 1);
        Assert.Equal(new[] { 0, 1 }, actions.Actions[0].SourceMatrixTracks);
        Assert.True(BlendDirectRigSourceHierarchy.TryParents(source, new HashSet<int> { 2, 3 }, out _, out var folded,
            out var refusal, TestContext.Current.CancellationToken), refusal);
        Assert.Equal(new[] { false, true, false, false, false, false }, folded);
    }

    /// <summary>A joint no clip drives keeps its static local as the rest pose.</summary>
    [Fact]
    public void UndrivenJointKeepsItsStaticLocal()
    {
        var (_, actions) = Create(Quaternion.Identity, trackChild: false);
        var rest = actions.RestLocal[1];
        Assert.All(rest.Location, static value => Assert.Equal(0f, value, 6));
        Assert.Equal(1f, rest.RotationQuaternion[0], 6);
        Assert.All(rest.Scale, static value => Assert.Equal(1f, value, 6));
        Assert.Equal(new[] { 0 }, actions.Actions[0].SourceMatrixTracks);
    }

    /// <summary>
    ///     The package lists the folded split node instead of giving it a helper row, composes the root bone node in
    ///     Granny1Pc53 order, and keeps each joint's Granny 1 bind as source-only text.
    /// </summary>
    [Fact]
    public void PackageListsFoldedNodesAndKeepsGranny1Binds()
    {
        var token = TestContext.Current.CancellationToken;
        var source = BlendDirectRigGranny1Fixture.Source();
        var set = BlendDirectRigSet.TryCreate(source, 1, [BlendDirectRigGranny1Fixture.Rest(source)], token);
        Assert.NotNull(set);
        var layout = BlenderPackageManifestBuilder.Build(new BlenderPackageRequest(source, BlendTestWriter.Options(),
            new ModelFidelityReport([]), [], null, null, directRigs: set), token);
        var hierarchy = Assert.IsType<BlenderPackageDirectHierarchyManifest>(layout.Manifest.DirectHierarchy);
        Assert.Equal(new[] { 1 }, hierarchy.Folded);
        Assert.Equal(new[] { 0, 4, 5 }, hierarchy.Nodes.Select(static node => node.Node));
        var root = SceneGrannySrtMath.ComposeWorld(Matrix4x4.Identity, source.Nodes[5].LocalTransform);
        Assert.Equal(ToArray(root), hierarchy.Nodes[0].WorldMatrix);
        var rig = Assert.Single(layout.Manifest.DirectRigs!);
        var binds = Assert.IsAssignableFrom<IReadOnlyList<string?>>(rig.Granny1Binds);
        Assert.Equal(2, binds.Count);
        using (var bind = JsonDocument.Parse(binds[1]!))
        {
            Assert.Equal("GRANNY1_1_2B_PC53_BIND", bind.RootElement.GetProperty("policy").GetString());
            Assert.Equal("sourceMetadataOnly", bind.RootElement.GetProperty("execution").GetString());
            Assert.Equal(BitConverter.SingleToInt32Bits(2f),
                bind.RootElement.GetProperty("frameBits")[1].GetInt32());
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(layout.Manifest,
            BlenderPackageJsonContext.Default.BlenderPackageManifest);
        using var json = JsonDocument.Parse(bytes);
        Assert.Equal(1, json.RootElement.GetProperty("directHierarchy").GetProperty("folded")[0].GetInt32());
        Assert.Equal(2, json.RootElement.GetProperty("directRigs")[0].GetProperty("granny1Binds").GetArrayLength());

        var undriven = BlendDirectRigGranny1Fixture.Source(trackChild: false);
        var partial = BlendDirectRigSet.TryCreate(undriven, 1, [BlendDirectRigGranny1Fixture.Rest(undriven)], token);
        var manifest = BlenderPackageManifestBuilder.Build(new BlenderPackageRequest(undriven,
            BlendTestWriter.Options(), new ModelFidelityReport([]), [], null, null, directRigs: partial), token);
        var partialBinds = Assert.Single(manifest.Manifest.DirectRigs!).Granny1Binds!;
        Assert.NotNull(partialBinds[0]);
        Assert.Null(partialBinds[1]);
    }

    /// <summary>Builds the direct actions of the fixture against rests equal to its bind worlds.</summary>
    private static (ModelDocument Source, BlendDirectRigActions Actions) Create(Quaternion basis,
        bool trackChild = true)
    {
        var source = BlendDirectRigGranny1Fixture.Source(basis, trackChild: trackChild);
        var worlds = BlendDirectRigGranny1Fixture.BindWorlds(source);
        Assert.True(BlendDirectRigChannels.TryCreate(source, 0, worlds, worlds, out var actions, out var refusal,
            token: TestContext.Current.CancellationToken), refusal);
        return (source, actions!);
    }

    private static SceneGranny1SrtCurve Track(ModelDocument source, int track) =>
        source.Animations[0].MatrixTracks[track].GrannySrt!;

    private static BlendDirectRigChannel Channel(BlendDirectRigActions actions, int joint, string property) =>
        Assert.Single(actions.Actions[0].Channels, channel => channel.Joint == joint && channel.Property == property);

    /// <summary>Evaluates one lane of a Bezier segment whose time handles sit at its thirds.</summary>
    private static double Bezier(BlendDirectRigChannel channel, int key, int lane, double u)
    {
        var width = channel.Width;
        double p0 = channel.Values[key * width + lane], r0 = channel.HandleRightValues[key * width + lane];
        double l1 = channel.HandleLeftValues[(key + 1) * width + lane], p1 = channel.Values[(key + 1) * width + lane];
        var a = 1 - u;
        return a * a * a * p0 + 3 * a * a * u * r0 + 3 * a * u * u * l1 + u * u * u * p1;
    }

    /// <summary>Evaluates one lane of the first LINEAR segment.</summary>
    private static double Linear(BlendDirectRigChannel channel, int lane, double u) =>
        (1 - u) * channel.Values[lane] + u * channel.Values[channel.Width + lane];

    private static void Near(double expected, float actual) =>
        Assert.True(Math.Abs(actual - expected) <= 1e-7 * Math.Max(1, Math.Abs(expected)),
            $"Expected {expected:R}, actual {actual:R}.");

    private static float[] ToArray(Matrix4x4 m) =>
        [m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44];
}
