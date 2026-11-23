// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks native direct parenting and skin bridges without converting finite samples into a clip certificate.</summary>
public sealed class BlendDirectRigDestinationTests
{
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    /// <summary>A complete interval follows native parent order, retaining signed scale and the original normal graph.</summary>
    [Fact]
    public void WholeTranslationWindowRetainsChildBeforeParentAndSignedScale()
    {
        var token = TestContext.Current.CancellationToken;
        var set = BlendDirectRigDestinationFixture.Prepare();
        var evaluator = new BlendDirectRigEvaluator(set.Rigs[0], token);
        var parent = BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(-2, 3, 1)).Components.ToArray();
        parent[12] = B.FromBounds(-2, 3);
        var inputs = new[] { Identity, new BlendMatrixEnvelope(parent) };
        var local = BlendDirectRigLocalWindow.FromQualifiedMatrices(evaluator, 0, 0, 1, inputs, token);
        inputs[0] = inputs[1];
        var binding = new BlendDirectRigDestinationBinding(set, 0, token);
        var output = binding.Enclose(local, token);
        Assert.Same(Identity, local.Matrices[0]);
        Assert.InRange(binding.RetainedBytes, 1, 32768);
        foreach (var pose in output.Poses)
        {
            Contains(pose.Components[12], -2);
            Contains(pose.Components[12], 3);
            Contains(pose.Components[0], -2);
            Contains(pose.Components[5], 3);
        }
        Contains(output.Poses[0].Components[13], 6);
        Contains(output.Palette.Channels[0].Components[13], 0);
        var raw = new B[3];
        var normalized = new B[3];
        output.EncloseNormal(Vector3.UnitX, [0], [1], raw, normalized, token);
        Contains(raw[0], -2);
        Contains(normalized[0], -1);
    }

    /// <summary>A native local head discrepancy remains visible even when the supplied global rest is unchanged.</summary>
    [Fact]
    public void MeasuredLocalOperandIsNotReconstructedFromGlobalRests()
    {
        var token = TestContext.Current.CancellationToken;
        var head = MathF.BitIncrement(MathF.BitIncrement(1));
        var set = BlendDirectRigDestinationFixture.Prepare(localHeadY: head);
        var local = BlendDirectRigLocalWindow.FromQualifiedMatrices(new BlendDirectRigEvaluator(set.Rigs[0], token),
            0, 0, 1, [Identity, Identity], token);
        var output = new BlendDirectRigDestinationBinding(set, 0, token).Enclose(local, token);
        var nativeY = head + 1f;
        Contains(output.Poses[0].Components[13], nativeY);
        // The stored addition executes, including nearest-even tie behavior; it is not child * inverse(parent).
        Assert.Equal(nativeY, output.Poses[0].Components[13].Low);
        Assert.Equal(nativeY, output.Poses[0].Components[13].High);
    }

    /// <summary>The separate scalar translation store can differ from the four-term pair product.</summary>
    [Fact]
    public void PoseTranslationUsesItsOwnNativeReduction()
    {
        var token = TestContext.Current.CancellationToken;
        var transform = Matrix4x4.Identity;
        transform.M11 = 1e20f;
        transform.M21 = 1;
        transform.M31 = -1e20f;
        transform.M41 = 1;
        var local = BlendMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(1, 1, 1));
        var parent = BlendMatrixEnvelope.FromMatrix(transform);
        var pair = BlendArmatureDestinationArithmetic.Product(local, parent, token);
        var pose = BlendDirectRigParentArithmetic.Pose(local, parent, false, token);
        Assert.Equal(0, pair.Components[12].Low);
        Assert.Equal(0, pair.Components[12].High);
        Contains(pose.Components[12], 1);
    }

    /// <summary>Old readback and unrelated candidate identities cannot silently provide the missing native operands.</summary>
    [Fact]
    public void MissingNativeOperandsAndForeignCandidateAreRefused()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<NotSupportedException>(() => new BlendDirectRigDestinationBinding(
            BlendDirectRigDestinationFixture.Prepare(native: false), 0, token));
        var set = BlendDirectRigDestinationFixture.Prepare();
        var other = BlendDirectRigDestinationFixture.Prepare();
        var foreign = BlendDirectRigLocalWindow.FromQualifiedMatrices(new BlendDirectRigEvaluator(other.Rigs[0], token),
            0, 0, 1, [Identity, Identity], token);
        Assert.Throws<ArgumentException>(() => new BlendDirectRigDestinationBinding(set, 0, token).Enclose(foreign, token));
    }

    /// <summary>The skin bridge owns an exact source window and preserves caller outputs on failure or cancellation.</summary>
    [Fact]
    public void PositionBridgeChecksSourceAndWindowBeforePublishing()
    {
        var token = TestContext.Current.CancellationToken;
        var set = BlendDirectRigDestinationFixture.Prepare();
        var local = BlendDirectRigLocalWindow.FromQualifiedMatrices(new BlendDirectRigEvaluator(set.Rigs[0], token),
            0, 0, 0, [Identity, Identity], token);
        var output = new BlendDirectRigDestinationBinding(set, 0, token).Enclose(local, token);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(set.Source, token);
        var source = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 0, cancellationToken: token);
        var raw = SceneSkinInfluences.FromGranny2FourWeightSse([0, 0, 0, 0], [255, 0, 0, 0]);
        var weights = BlendNativeSkinWeights.Prepare(raw, raw, 1, 2, token);
        B[] differences = [B.Exact(99), B.Exact(99), B.Exact(99), B.Exact(101)];
        var bound = output.EnclosePosition(source, weights, 0, Vector3.UnitX, Vector3.UnitX, differences, token);
        Assert.InRange(bound, 0, .001);
        Assert.Equal(101, differences[3].Low);
        var retained = differences.ToArray();
        var otherWindow = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 1, cancellationToken: token);
        Assert.Throws<ArgumentException>(() => output.EnclosePosition(otherWindow, weights, 0,
            Vector3.UnitX, Vector3.UnitX, differences, token));
        Assert.Equal(retained, differences);
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() => output.EnclosePosition(source, weights, 0,
            Vector3.UnitX, Vector3.UnitX, differences, canceled)).CancellationToken);
        Assert.Equal(retained, differences);
    }

    /// <summary>Only complete bounded native local-matrix windows reach hierarchy evaluation.</summary>
    [Fact]
    public void LocalWindowRefusesMissingJointNonAffineInputAndInvalidTime()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new BlendDirectRigEvaluator(BlendDirectRigDestinationFixture.Prepare().Rigs[0], token);
        Assert.Throws<ArgumentException>(() => BlendDirectRigLocalWindow.FromQualifiedMatrices(evaluator, 0, 0, 1, [Identity], token));
        Assert.Throws<ArgumentException>(() => BlendDirectRigLocalWindow.FromQualifiedMatrices(evaluator, 0, 0, 1,
            [Identity, BlendMatrixEnvelope.FromMatrix(default)], token));
        Assert.Throws<ArgumentOutOfRangeException>(() => BlendDirectRigLocalWindow.FromQualifiedMatrices(evaluator, 0, 0, 2,
            [Identity, Identity], token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() => BlendDirectRigLocalWindow.FromQualifiedMatrices(
            evaluator, 0, 0, 1, [Identity, Identity], canceled)).CancellationToken);
    }

    /// <summary>Optional additive storage survives the real package serializer without altering old measurement behavior.</summary>
    [Fact]
    public void NativeOperandsAreSerializedAndReadAsVersionedExactStorage()
    {
        var token = TestContext.Current.CancellationToken;
        var set = BlendDirectRigDestinationFixture.Prepare();
        var request = new BlenderPackageRequest(set.Source, BlendTestWriter.Options(), new ModelFidelityReport([]), [], null, null, directRigs: set);
        var layout = BlenderPackageManifestBuilder.Build(request, token);
        var manifest = Assert.Single(layout.Manifest.DirectRigs!);
        Assert.NotNull(manifest.NativeParenting);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(layout.Manifest, BlenderPackageJsonContext.Default.BlenderPackageManifest);
        using var document = JsonDocument.Parse(bytes);
        var rig = document.RootElement.GetProperty("directRigs")[0];
        var read = BlendDirectRigNativeRest.Read(rig, 2, token);
        Assert.NotNull(read);
        Assert.Equal(set.Rests[0].NativeParenting!.LocalMatrices, read.LocalMatrices);
        Assert.Equal(set.Rests[0].NativeParenting!.Lengths, read.Lengths);
        using var old = JsonDocument.Parse("{}");
        Assert.Null(BlendDirectRigNativeRest.Read(old.RootElement, 2, token));
    }

    private static void Contains(B interval, double value) => Assert.InRange(value, interval.Low, interval.High);
}
