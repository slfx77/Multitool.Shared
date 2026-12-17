// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source palettes that cannot be reconstructed by ordinary inverse-bind multiplication.</summary>
public sealed class SceneStoredSkinPaletteTests
{
    /// <summary>A stored source translation must remain visible even when the ordinary source product is identity.</summary>
    [Fact]
    public void OriginalStoredPaletteIsAuthoritativeAndOwned()
    {
        var token = TestContext.Current.CancellationToken;
        var world = Matrix4x4.Identity;
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([world],
            [new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(world)])],
            cancellationToken: token);
        Matrix4x4[] originals = [Matrix4x4.CreateTranslation(3, 0, 0)];
        var palette = SceneSkinPositionCertificate.PrepareStoredPalettes(hierarchy, [world], originals,
            cancellationToken: token);
        originals[0] = Matrix4x4.Identity;
        var result = SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], Vector3.Zero, token);
        Assert.InRange(result.MaximumEuclideanDisplacement, 3, 3.001);
        Assert.InRange(result.Position.MaximumAbsoluteAxisErrors[0], 3, 3.001);
        var ordinary = SceneSkinPositionCertificate.Prepare(hierarchy, [world], cancellationToken: token);
        Assert.True(SceneSkinPositionCertificate.Enclose(ordinary, [0], [1], [1], Vector3.Zero, token)
            .MaximumEuclideanDisplacement < .001);
    }

    /// <summary>Complete repeated/signed influences and a changed weight remain bounded after a nonidentity output root.</summary>
    /// <param name="outputScale">Uniform comparison-space scaling, performed after source point storage.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(.25f)]
    public void StoredPalettesEncloseWrittenWeightsAndOutput(float outputScale)
    {
        var token = TestContext.Current.CancellationToken;
        var root = Matrix4x4.CreateScale(outputScale);
        var rootEnvelope = SceneAffineMatrixEnvelope.FromMatrix(root);
        var output = new SceneHierarchyOutputTransform(rootEnvelope, rootEnvelope, new double[16]);
        Matrix4x4[] worlds = [Matrix4x4.CreateTranslation(2, -3, 4), Matrix4x4.CreateScale(2, .5f, 1)];
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds(worlds,
            worlds.Select(world => new SceneHierarchyDestinationNode(null,
                [SceneAffineMatrixEnvelope.FromMatrix(world)])).ToArray(), output, token);
        Matrix4x4[] binds = [Matrix4x4.CreateTranslation(-1, 2, 0), Matrix4x4.Identity];
        Matrix4x4[] originals =
        [
            Matrix4x4.CreateTranslation(1.25f, -.75f, 4),
            Matrix4x4.CreateScale(2.001f, .5f, 1) * Matrix4x4.CreateTranslation(.125f, 0, 0)
        ];
        Matrix4x4[] targets = [binds[0] * (worlds[0] * root), binds[1] * (worlds[1] * root)];
        var palette = SceneSkinPositionCertificate.PrepareStoredPalettes(hierarchy, binds, originals, output, token);
        int[] indices = [0, 1, 0, 1];
        float[] sourceWeights = [.5f, -.125f, .75f, 0];
        float[] targetWeights = [.625f, -.125f, .75f, 0];
        var sourceInfluences = new SceneSkinInfluences(indices.Length, indices, sourceWeights);
        var prepared =
            SceneSkinPositionCertificate.PrepareInfluences(palette, indices, sourceWeights, targetWeights, token);
        ReadOnlySpan<Vector3> positions = [Vector3.Zero, new(1, 2, 3), new(-8, 5, 12)];
        foreach (var position in positions)
        {
            var result = SceneSkinPositionCertificate.Enclose(prepared, position, token);
            var source = ScenePositionDeformation.Skin(position, sourceInfluences, 0, originals, token) * outputScale;
            var destination = Vector3.Zero;
            for (var slot = 0; slot < indices.Length; slot++)
            {
                destination += Vector3.Transform(position, targets[indices[slot]]) * targetWeights[slot];
            }

            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(Math.Abs((double)destination[axis] - source[axis]), 0,
                    result.Position.MaximumAbsoluteAxisErrors[axis]);
            }

            Assert.Contains(result.WeightConversionAxisErrors, static error => error > 0);
        }
    }

    /// <summary>A changed stored source linear map contributes to normal and tangent bounds, not just positions.</summary>
    [Fact]
    public void StoredLinearMapFeedsDirectionEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = Matrix4x4.Identity;
        var source = Matrix4x4.CreateScale(1.01f, 1, 1);
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([identity],
            [new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(identity)])],
            cancellationToken: token);
        var palette = SceneSkinPositionCertificate.PrepareStoredPalettes(hierarchy, [identity], [source],
            cancellationToken: token);
        var influences = SceneSkinPositionCertificate.PrepareInfluences(palette, [0], [1], [1], token);
        var normal = Vector3.Normalize(new Vector3(1, 1, 0));
        var tangent = Vector3.Normalize(new Vector3(1, -1, 0));
        var point = SceneSkinPositionCertificate.Enclose(influences, Vector3.Zero, token);
        var proof = SceneDirectionTransportCertificate.Enclose(point.LinearMap, normal,
            new Vector4(tangent, 1), cancellationToken: token);
        var sourceNormal = Vector3.Normalize(new Vector3(normal.X / source.M11, normal.Y, normal.Z));
        var sourceTangent = Vector3.Normalize(Vector3.TransformNormal(tangent, source));
        var normalAngle = Math.Acos(Math.Clamp(Vector3.Dot(sourceNormal, normal), -1d, 1d)) * 180 / Math.PI;
        var tangentAngle = Math.Acos(Math.Clamp(Vector3.Dot(sourceTangent, tangent), -1d, 1d)) * 180 / Math.PI;
        Assert.InRange(normalAngle, 0, proof.Normal.MaximumErrorDegrees);
        Assert.InRange(tangentAngle, 0, proof.Tangent!.MaximumErrorDegrees);
        Assert.True(proof.Normal.MaximumErrorDegrees > .05);
    }

    /// <summary>Different matrix dispatch is retained rather than hidden in an ordinary palette reference.</summary>
    /// <param name="precision">Qualified source arithmetic used by the scale/shear palette path.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void GrannyPaletteArithmeticRemainsTheSource(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var frame = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(2, -1, .25f),
                new Quaternion(.1f, -.2f, .3f, .9f), Matrix4x4.CreateScale(1.25f, .75f, 2)),
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation |
            SceneGranny2TransformComponents.ScaleShear, precision);
        var world = frame.ComposeWorld(Matrix4x4.CreateTranslation(4, 7, -2), token);
        var bind = Matrix4x4.CreateRotationY(.37f) * Matrix4x4.CreateTranslation(-1, 2, 3);
        var original = frame.ComposeSkinMatrix(bind, world, token);
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([world],
            [new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(world)])],
            cancellationToken: token);
        var palette = SceneSkinPositionCertificate.PrepareStoredPalettes(hierarchy, [bind], [original],
            cancellationToken: token);
        var position = new Vector3(100, -50, 8);
        var source =
            ScenePositionDeformation.Skin(position, new SceneSkinInfluences(1, [0], [1]), 0, [original], token);
        var destination = Vector3.Transform(position, bind * world);
        var result = SceneSkinPositionCertificate.Enclose(palette, [0], [1], [1], position, token);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(Math.Abs((double)destination[axis] - source[axis]), 0,
                result.Position.MaximumAbsoluteAxisErrors[axis]);
        }
    }

    /// <summary>Wrong domains, nonfinite/perspective matrices, mismatched output and cancellation cannot publish evidence.</summary>
    [Fact]
    public void InvalidStoredPaletteInputsAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = Matrix4x4.Identity;
        var hierarchy = SceneHierarchyArithmeticCertificate.EncloseStoredWorlds([identity],
            [new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(identity)])],
            cancellationToken: token);
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.PrepareStoredPalettes(hierarchy,
            [identity], [], cancellationToken: token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.PrepareStoredPalettes(hierarchy,
            [identity], [identity with { M14 = .1f }], cancellationToken: token));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.PrepareStoredPalettes(hierarchy,
            [identity], [identity with { M11 = float.NaN }], cancellationToken: token));
        var translated = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(1, 0, 0));
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.PrepareStoredPalettes(hierarchy,
            [identity], [identity], new SceneHierarchyOutputTransform(translated, translated, new double[16]), token));
        var scaled = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(.5f));
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.PrepareStoredPalettes(hierarchy,
            [identity], [identity], new SceneHierarchyOutputTransform(scaled, scaled, new double[16]), token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneSkinPositionCertificate.PrepareStoredPalettes(hierarchy,
            [identity], [identity], cancellationToken: canceled.Token));
    }
}
