// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks immutable conditional bounds for actual stored armature factors without claiming Blender execution.</summary>
public sealed class BlendArmatureStaticBoundsTests
{
    private static readonly int[] JointIndices = [1, 0];
    private static readonly int[] DuplicateJoints = [0, 0];
    private static readonly int[] AbsentJoint = [0, 2];

    private static readonly SceneAffineMatrixEnvelope Identity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private static readonly SceneAffineMatrixEnvelope[] Identities = [Identity, Identity];
    private static readonly double[] InvalidScales = [0, -1, double.NaN, double.PositiveInfinity];

    /// <summary>Original palette order, exact interval endpoints and independent rest/helper factors survive caller mutations.</summary>
    [Fact]
    public void BoundsOwnTheirOriginalSourceAndImmutablePalettes()
    {
        var source = Document();
        var rest = Window(1, Math.BitDecrement(.25), Math.BitIncrement(.25));
        var helper = Window(12, -3.5, 7.25);
        SceneAffineMatrixEnvelope[] rests = [rest, Identity];
        SceneAffineMatrixEnvelope[] helpers = [Identity, helper];
        var bounds =
            BlendArmatureStaticBounds.Create(source, 0, .125, rests, helpers, TestContext.Current.CancellationToken);
        rests[0] = Identity;
        helpers[1] = Identity;

        Assert.Same(source, bounds.Source);
        Assert.Equal(0, bounds.SkinIndex);
        Assert.Equal(.125, bounds.OptionScale);
        Assert.Equal(JointIndices, bounds.JointNodeIndices);
        Assert.Equal(Math.BitDecrement(.25), bounds.RestMinimum[0][1]);
        Assert.Equal(Math.BitIncrement(.25), bounds.RestMaximum[0][1]);
        Assert.Equal(-3.5, bounds.HelperMinimum[1][12]);
        Assert.Equal(7.25, bounds.HelperMaximum[1][12]);
        Assert.Equal(rest.Components, bounds.RestMatrices[0].Components);
        Assert.Equal(helper.Components, bounds.HelperParentInverses[1].Components);
        AssertReadOnly(bounds.JointNodeIndices, 99);
        AssertReadOnly(bounds.RestMatrices, Identity);
        AssertReadOnly(bounds.HelperParentInverses, Identity);
        foreach (var palette in new[]
                     { bounds.RestMinimum, bounds.RestMaximum, bounds.HelperMinimum, bounds.HelperMaximum })
        {
            AssertReadOnly(palette, Array.Empty<double>());
            foreach (var row in palette)
            {
                AssertReadOnly(row, 99d);
            }
        }
    }

    /// <summary>A certificate belongs to one document reference, original skin index and exact output scale.</summary>
    [Fact]
    public void OwnershipCannotBeTransferredToAnEquivalentSourceOrScale()
    {
        var source = Document();
        var bounds = BlendArmatureStaticBounds.Create(source, 0, .125, Identities, Identities,
            TestContext.Current.CancellationToken);
        bounds.RequireSource(source, 0, .125);
        Assert.Throws<ArgumentException>(() => bounds.RequireSource(Document(), 0, .125));
        Assert.Throws<ArgumentException>(() => bounds.RequireSource(source, 1, .125));
        Assert.Throws<ArgumentException>(() => bounds.RequireSource(source, 0, Math.BitIncrement(.125)));
        bounds.RequireSource(source, 0, .125);
        Assert.Equal(JointIndices, bounds.JointNodeIndices);
    }

    /// <summary>Bounds preserve shear, reflection and extreme stored Float32 values without reconstructing a rigid rest.</summary>
    [Fact]
    public void FiniteStoredDomainDoesNotImposeAnIdealRigidBind()
    {
        var components = Identity.Components.ToArray();
        components[0] = SceneClockInterval.Exact(-2);
        components[1] = SceneClockInterval.Exact(.25);
        components[5] = SceneClockInterval.Exact(0);
        components[12] = SceneClockInterval.Exact(float.MaxValue);
        components[13] = SceneClockInterval.Exact(float.Epsilon);
        var affine = new SceneAffineMatrixEnvelope(components);
        SceneAffineMatrixEnvelope[] factors = [affine, Identity];
        var bounds =
            BlendArmatureStaticBounds.Create(Document(), 0, 1, factors, factors, TestContext.Current.CancellationToken);
        Assert.Equal(components, bounds.RestMatrices[0].Components);
        Assert.Equal(float.MaxValue, bounds.HelperMaximum[0][12]);
        Assert.Equal(float.Epsilon, bounds.RestMinimum[0][13]);
    }

    /// <summary>Both factor families reject finite doubles outside Float32 or intervals containing no stored Float32 value.</summary>
    /// <param name="helper">Whether the invalid interval belongs to a helper rather than a bone rest.</param>
    /// <param name="outside">Whether the interval exceeds Float32 instead of lying strictly between neighboring values.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void EveryIntervalMustContainAStoredFloat32Value(bool helper, bool outside)
    {
        var low = outside ? double.MaxValue : 1 + Math.ScaleB(1d, -25);
        var high = outside ? double.MaxValue : 1 + 3 * Math.ScaleB(1d, -25);
        SceneAffineMatrixEnvelope[] invalid = [Window(0, low, high), Identity];
        Assert.Throws<ArgumentOutOfRangeException>(() => BlendArmatureStaticBounds.Create(Document(), 0, 1,
            helper ? Identities : invalid, helper ? invalid : Identities, TestContext.Current.CancellationToken));
    }

    /// <summary>Malformed ownership, palette cardinalities and cancellation fail before a usable bound is published.</summary>
    [Fact]
    public void InvalidOwnershipAndIncompletePalettesAreRejected()
    {
        var source = Document();
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() =>
            BlendArmatureStaticBounds.Create(null!, 0, 1, Identities, Identities, token));
        Assert.Throws<ArgumentNullException>(() =>
            BlendArmatureStaticBounds.Create(source, 0, 1, null!, Identities, token));
        Assert.Throws<ArgumentNullException>(() =>
            BlendArmatureStaticBounds.Create(source, 0, 1, Identities, null!, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BlendArmatureStaticBounds.Create(source, -1, 1, Identities, Identities, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BlendArmatureStaticBounds.Create(source, 2, 1, Identities, Identities, token));
        foreach (var scale in InvalidScales)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                BlendArmatureStaticBounds.Create(source, 0, scale, Identities, Identities, token));
        }

        Assert.Throws<ArgumentException>(() => BlendArmatureStaticBounds.Create(source, 0, 1, [], Identities, token));
        Assert.Throws<ArgumentException>(() => BlendArmatureStaticBounds.Create(source, 0, 1, Identities, [], token));
        SceneAffineMatrixEnvelope[] missing = [Identity, null!];
        Assert.Throws<ArgumentException>(() =>
            BlendArmatureStaticBounds.Create(source, 0, 1, missing, Identities, token));
        Assert.Throws<ArgumentException>(() =>
            BlendArmatureStaticBounds.Create(source, 0, 1, Identities, missing, token));
        Assert.Throws<ArgumentException>(() =>
            BlendArmatureStaticBounds.Create(Document(DuplicateJoints), 0, 1, Identities, Identities, token));
        Assert.Throws<ArgumentException>(() =>
            BlendArmatureStaticBounds.Create(Document(AbsentJoint), 0, 1, Identities, Identities, token));
        Assert.Throws<NotSupportedException>(() => BlendArmatureStaticBounds.Create(Document([]), 0, 1, [], [], token));
        Assert.Throws<NotSupportedException>(() =>
            BlendArmatureStaticBounds.Create(Document(Enumerable.Repeat(0, 65_537)), 0, 1, [], [], token));
        Assert.Throws<OperationCanceledException>(() => BlendArmatureStaticBounds.Create(source, 0, 1, Identities,
            Identities,
            new CancellationToken(true)));
    }

    /// <summary>The optional package field serializes only its conditional numeric contract and leaves legacy skins unchanged.</summary>
    [Fact]
    public void OptionalManifestFieldOmitsOwnersAndRuntimeEnvelopes()
    {
        var source = Document();
        var skin = new BlenderPackageSkinManifest("same", JointIndices, [], "JointLocalIdentity", null, null);
        var metadata = BlenderPackageJsonContext.Default.GetTypeInfo(typeof(BlenderPackageSkinManifest));
        Assert.NotNull(metadata);
        var legacy = JsonSerializer.SerializeToElement(skin, metadata);
        Assert.False(legacy.TryGetProperty("staticBounds", out _));
        SceneAffineMatrixEnvelope[] rests = [Window(1, Math.BitDecrement(.25), Math.BitIncrement(.25)), Identity];
        var bounds =
            BlendArmatureStaticBounds.Create(source, 0, .125, rests, Identities, TestContext.Current.CancellationToken);
        var declared = JsonSerializer.SerializeToElement(skin with { StaticBounds = bounds }, metadata);
        var value = declared.GetProperty("staticBounds");
        Assert.Equal(0, value.GetProperty("skinIndex").GetInt32());
        Assert.Equal(.125, value.GetProperty("optionScale").GetDouble());
        Assert.Equal(JointIndices,
            value.GetProperty("jointNodeIndices").EnumerateArray().Select(static item => item.GetInt32()));
        Assert.Equal(2, value.GetProperty("restMinimum").GetArrayLength());
        Assert.Equal(Math.BitDecrement(.25), value.GetProperty("restMinimum")[0][1].GetDouble());
        Assert.Equal(Math.BitIncrement(.25), value.GetProperty("restMaximum")[0][1].GetDouble());
        Assert.Equal(16, value.GetProperty("helperMaximum")[1].GetArrayLength());
        Assert.False(value.TryGetProperty("source", out _));
        Assert.False(value.TryGetProperty("restMatrices", out _));
        Assert.False(value.TryGetProperty("helperParentInverses", out _));
        Assert.False(value.TryGetProperty("retainedBytes", out _));
    }

    /// <summary>Creates an original palette with duplicate display names and deliberately reversed node order.</summary>
    private static ModelDocument Document(IEnumerable<int>? joints = null)
    {
        var indices = (joints ?? JointIndices).ToArray();
        return new ModelDocument("test", "static bounds", [new SceneDefinition("same", [0, 1])],
            [new SceneNode("same", Matrix4x4.Identity), new SceneNode("same", Matrix4x4.Identity)], [],
            skins:
            [
                new SceneSkin("same", indices, []) { BindMode = SceneSkinBindMode.JointLocalIdentity },
                new SceneSkin("same", indices, []) { BindMode = SceneSkinBindMode.JointLocalIdentity }
            ]);
    }

    /// <summary>Changes one affine component while retaining the exact structural border.</summary>
    private static SceneAffineMatrixEnvelope Window(int component, double low, double high)
    {
        var values = Identity.Components.ToArray();
        values[component] = SceneClockInterval.FromBounds(low, high);
        return new SceneAffineMatrixEnvelope(values);
    }

    /// <summary>Any mutable interface exposed by a read-only collection must reject replacing an element.</summary>
    private static void AssertReadOnly<T>(IReadOnlyList<T> values, T replacement)
    {
        Assert.False(values is T[]);
        if (values is IList<T> mutable)
        {
            Assert.Throws<NotSupportedException>(() => mutable[0] = replacement);
        }
    }
}
