// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Reflection;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks retained written operand evidence against actual encoded GLB local transforms.</summary>
public sealed class ModelGltfWrittenPointEvidenceTests
{
    /// <summary>Every admitted key branch contributes to the same retained point domain, including a STEP boundary.</summary>
    /// <param name="interpolation">The actual emitted vector and quaternion interpolation policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.Step)]
    public void WrittenPointBoundsContainEncodedInteriorAndBoundaryPlayback(SceneInterpolation interpolation)
    {
        var token = TestContext.Current.CancellationToken;
        var document = CreateDocument(interpolation);
        var glb = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(glb, false);
        var decoded = ModelRoot.ReadGLB(stream);
        var prepared = ModelGltfWrittenHierarchyBounds.Prepare(document, [0], 0, null, token);
        var factor = Assert.Single(Assert.Single(prepared.Enclose(.25f, .75f, token)).DestinationFactors);
        Bound[] point = [Bound.Exact(.75), Bound.Exact(-.5), Bound.Exact(1.25)];
        Bound[] projection =
        [
            Bound.Exact(0), Bound.Exact(1), Bound.Exact(-.5),
            Bound.Exact(1), Bound.Exact(-1), Bound.Exact(.25),
            Bound.Exact(1), Bound.Exact(.5), Bound.Exact(1)
        ];
        var original = ProjectEnvelope(factor, point, projection);
        var refined = original.ToArray();
        Assert.True(GetContract(factor)(point, projection, refined, token));
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(refined[axis].Low >= original[axis].Low);
            Assert.True(refined[axis].High <= original[axis].High);
        }

        for (var sample = 0; sample <= 64; sample++)
        {
            var time = .25f + .5f * sample / 64;
            var actual = decoded.LogicalNodes[0].GetLocalTransform(decoded.LogicalAnimations[0], time).Matrix;
            for (var axis = 0; axis < 3; axis++)
            {
                double value = 0;
                for (var column = 0; column < 3; column++)
                {
                    double local = actual[3, column];
                    for (var row = 0; row < 3; row++)
                    {
                        local += point[row].Low * actual[row, column];
                    }

                    value += local * projection[column * 3 + axis].Low;
                }

                Assert.InRange(value, refined[axis].Low, refined[axis].High);
            }
        }

        Assert.True(prepared.Matches(document, 0, null));
        Assert.False(prepared.Matches(CreateDocument(interpolation), 0, null));
    }

    /// <summary>One unavailable branch prevents publishing partial operand evidence without replacing matrix admission.</summary>
    [Fact]
    public void IncompleteOperandUnionRetainsOriginalMatrix()
    {
        var original = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var operands = new ModelGltfTrsPointOperands();
        Bound[] rotation = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        Bound[] translation = [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0)];
        Bound[] scale = [Bound.Exact(1), Bound.Exact(1), Bound.Exact(1)];
        Assert.Same(original, operands.Attach(original));
        operands.Include(rotation, translation, scale, true);
        operands.Include(rotation, translation, scale, false);
        operands.Include(rotation, translation, scale, true);
        Assert.Same(original, operands.Attach(original));
    }

    /// <summary>Creates emitted channels with differing signs, nonuniform scale and an interior key boundary.</summary>
    /// <param name="interpolation">Unchanged channel interpolation used by both builder and consumer.</param>
    /// <returns>A single-node ordinary document requiring no source-format approximation.</returns>
    private static ModelDocument CreateDocument(SceneInterpolation interpolation)
    {
        float[] times = [0, .5f, 1];
        var rest = new SceneTrs(new Vector3(3, -2, .25f), new Quaternion(.5f, .5f, .5f, .5f), Vector3.One);
        var animation = new SceneAnimation("actual channels", [], transformTracks:
        [
            new SceneTransformTrack(0, SceneTransformProperty.Translation, times,
                [3, -2, .25f, 4, -1, .5f, 2, -3, .75f], interpolation),
            new SceneTransformTrack(0, SceneTransformProperty.Scale, times,
                [-2, .75f, 1.25f, -1, 1.5f, .5f, -3, .5f, 2], interpolation),
            new SceneTransformTrack(0, SceneTransformProperty.Rotation, times,
            [
                .5f, .5f, .5f, .5f, .5f, .5f, .5f, MathF.BitIncrement(.5f),
                .5f, .5f, .5f, MathF.BitDecrement(.5f)
            ], interpolation)
        ]);
        return new ModelDocument("fixture", "written point", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", rest)], [], animations: [animation]);
    }

    /// <summary>Builds the original independent coefficient enclosure before applying optional point refinement.</summary>
    /// <param name="matrix">The complete actual written local matrix enclosure.</param>
    /// <param name="point">Three exact-real point coefficients.</param>
    /// <param name="projection">Nine independent linear projection coefficients.</param>
    /// <returns>Three complete projected point intervals including translation.</returns>
    private static Bound[] ProjectEnvelope(SceneAffineMatrixEnvelope matrix, Bound[] point, Bound[] projection)
    {
        var result = new Bound[3];
        for (var column = 0; column < 3; column++)
        {
            var local = matrix.Components[12 + column];
            for (var row = 0; row < 3; row++)
            {
                local += point[row] * matrix.Components[row * 4 + column];
            }

            for (var axis = 0; axis < 3; axis++)
            {
                result[axis] += local * projection[column * 3 + axis];
            }
        }

        return result;
    }

    /// <summary>Finds the qualified producer's internal evidence without adding a public test-only runtime entry point.</summary>
    /// <param name="matrix">The actual envelope returned by written hierarchy preparation.</param>
    /// <returns>A closed delegate to the existing optional projected-point proof.</returns>
    private static Contract GetContract(SceneAffineMatrixEnvelope matrix)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var property =
            Assert.IsAssignableFrom<PropertyInfo>(
                typeof(SceneAffineMatrixEnvelope).GetProperty("TrsPointEvidence", flags));
        var evidence = Assert.IsAssignableFrom<object>(property.GetValue(matrix));
        var method = Assert.IsAssignableFrom<MethodInfo>(evidence.GetType().GetMethod("TryContractProjected", flags));
        return method.CreateDelegate<Contract>(evidence);
    }

    /// <summary>Calls the internal optional proof without expanding the public numeric API for test access.</summary>
    private delegate bool Contract(ReadOnlySpan<Bound> point, ReadOnlySpan<Bound> projection,
        Span<Bound> original, CancellationToken token);
}
