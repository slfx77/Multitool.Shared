// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks ordinary animated TRS retains each existing local error instead of broadcasting its maximum.</summary>
public sealed class ModelGltfHierarchyTrsComponentErrorTests
{
    /// <summary>A varying rotation leaves copied translation axes exact while its matrix lanes retain their full allowances.</summary>
    [Fact]
    public void RotationEvidenceDoesNotChargeCopiedTranslation()
    {
        var token = TestContext.Current.CancellationToken;
        var first = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .2f);
        var last = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .2008f);
        var rest = new SceneTrs(new Vector3(2, -3, 4), first, Vector3.One);
        var node = new SceneNode("rotating", rest);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1],
            [first.X, first.Y, first.Z, first.W, last.X, last.Y, last.Z, last.W]);
        var local = ModelGltfHierarchyTrsLocals.Enclose(node, [track], [track], null, 0, 1, token);
        Assert.True(local.MaximumLocalComponentError > 0);
        Assert.Equal(local.MaximumLocalComponentErrors.Max(), local.MaximumLocalComponentError);
        for (var lane = 12; lane < 16; lane++)
        {
            Assert.Equal(0d, local.MaximumLocalComponentErrors[lane]);
        }

        var proof = Assert.Single(SceneHierarchyArithmeticCertificate.Enclose([local], token));
        for (var lane = 12; lane < 16; lane++)
        {
            Assert.Equal(0d, proof.DestinationErrors[lane]);
        }

        for (var sample = 0; sample <= 16; sample++)
        {
            var amount = sample / 16f;
            var raw = Quaternion.Slerp(first, last, amount);
            var source = new SceneTrs(rest.Translation, Quaternion.Normalize(raw), rest.Scale).ToMatrix();
            var destination = new AffineTransform(rest.Scale, raw, rest.Translation).Matrix;
            for (var lane = 0; lane < 16; lane++)
            {
                Assert.InRange(Math.Abs((double)source[lane / 4, lane % 4] - destination[lane / 4, lane % 4]),
                    0, local.MaximumLocalComponentErrors[lane]);
            }
        }
    }

    /// <summary>One changing translation coordinate does not acquire the other coordinate's larger amplitude allowance.</summary>
    [Fact]
    public void VectorCoordinatesKeepIndependentBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var rest = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1],
            [1, 0, 0, 100, 0, 0]);
        var local = ModelGltfHierarchyTrsLocals.Enclose(new SceneNode("moving", rest), [track], [track], null, 0, 1,
            token);
        Assert.True(local.MaximumLocalComponentErrors[12] > local.MaximumLocalComponentErrors[13]);
        Assert.True(local.MaximumLocalComponentErrors[12] > local.MaximumLocalComponentErrors[14]);
        Assert.InRange(local.MaximumLocalComponentErrors[13], 0, 2 * (double)float.Epsilon);
        Assert.InRange(local.MaximumLocalComponentErrors[14], 0, 2 * (double)float.Epsilon);
        var original = track.Values.ToArray();
        _ = SceneHierarchyArithmeticCertificate.Enclose([local], token);
        Assert.Equal(original, track.Values);
    }
}
