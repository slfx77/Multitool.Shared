using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact absolute morph storage and explicit rejection by existing relative-only consumers.</summary>
public sealed class SceneAbsoluteMorphTests
{
    /// <summary>Absolute positions and direction channels are copied without subtracting bases or changing source order.</summary>
    [Fact]
    public void AbsoluteSourceArraysAreOwnedAndRemainDistinctFromDeltas()
    {
        Vector3[] positions = [new(10, 20, 30), Vector3.UnitX, -Vector3.UnitY];
        Vector3[] normals = [Vector3.UnitY, Vector3.Zero, Vector3.UnitX];
        Vector3[] tangents = [-Vector3.UnitX, Vector3.Zero, Vector3.UnitZ];
        var target = new SceneMorphTarget("authored", [], normals, tangents, positions);
        Array.Fill(positions, Vector3.Zero);
        Array.Fill(normals, Vector3.Zero);
        Array.Fill(tangents, Vector3.Zero);

        Assert.Empty(target.PositionDeltas);
        Assert.Equal<Vector3>([new Vector3(10, 20, 30), Vector3.UnitX, -Vector3.UnitY], target.AbsolutePositions!);
        Assert.Equal(Vector3.UnitY, target.NormalDeltas![0]);
        Assert.Equal(-Vector3.UnitX, target.TangentDeltas![0]);
        Assert.Throws<NotSupportedException>(() => ((IList<Vector3>)target.AbsolutePositions!)[0] = Vector3.Zero);
        Assert.Null(new SceneMorphTarget("legacy", new Vector3[3]).AbsolutePositions);
    }

    /// <summary>Invalid forms remain exact source snapshots until strict scene validation reports their actual domain fault.</summary>
    /// <param name="fault">The malformed absolute source property.</param>
    [Theory]
    [InlineData("mixed")]
    [InlineData("empty")]
    [InlineData("short")]
    [InlineData("long")]
    [InlineData("nan")]
    [InlineData("infinite")]
    public void MixedAndMalformedAbsoluteDomainsAreRejected(string fault)
    {
        var count = fault switch { "empty" => 0, "short" => 2, "long" => 4, _ => 3 };
        var positions = new Vector3[count];
        if (fault == "nan")
        {
            positions[1] = new Vector3(float.NaN, 0, 0);
        }

        if (fault == "infinite")
        {
            positions[2] = new Vector3(0, 0, float.NegativeInfinity);
        }

        var deltas = fault == "mixed" ? new Vector3[3] : [];
        var target = new SceneMorphTarget("invalid", deltas, absolutePositions: positions);
        Assert.Equal(count, target.AbsolutePositions!.Count);

        var failure = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(target, 0), TestContext.Current.CancellationToken));
        var structural = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(target, 0), TestContext.Current.CancellationToken));

        Assert.Equal(failure.Message, structural.Message);
        Assert.Contains("Absolute morph positions", failure.Message, StringComparison.Ordinal);
        Assert.Contains(fault switch
        {
            "mixed" => "cannot be combined",
            "nan" or "infinite" => "must be finite",
            _ => "exact primitive vertex domain"
        }, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A valid absolute target cannot silently pass through a zero weight into the legacy evaluator or writer gate.</summary>
    /// <param name="weight">Authored morph weight, including inactive and extrapolating values.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(-0.5f)]
    public void LegacyConsumptionRejectsAbsoluteTargetsBeforePoseAllocation(float weight)
    {
        var target = new SceneMorphTarget("absolute", [],
            absolutePositions: [Vector3.Zero, Vector3.UnitX, Vector3.UnitY]);
        var document = Document(target, weight);
        var token = TestContext.Current.CancellationToken;

        SceneValidation.ValidateStructure(document, token);
        var validation = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(document, token));
        var evaluation = Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(document, token));

        Assert.Contains("Absolute morph positions require explicit lowering", validation.Message,
            StringComparison.Ordinal);
        Assert.Equal(validation.Message, evaluation.Message);
        Assert.Equal(weight, document.Meshes[0].MorphWeights![0]);
        Assert.Empty(target.PositionDeltas);
    }

    /// <summary>
    ///     Existing delta construction, validation and repeated pose evaluation preserve their original numerical
    ///     behavior.
    /// </summary>
    [Fact]
    public void RelativeTargetsRetainTheirExistingDeformation()
    {
        Vector3[] deltas = [2 * Vector3.UnitX, 2 * Vector3.UnitX, 2 * Vector3.UnitX];
        var target = new SceneMorphTarget("relative", deltas);
        Array.Fill(deltas, Vector3.Zero);
        var document = Document(target, .5f);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.Validate(document, token);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);

        evaluator.EvaluateRest(pose, token);
        Assert.Equal([Vector3.UnitX, 2 * Vector3.UnitX, Vector3.UnitX + Vector3.UnitY],
            pose.GetWorldPositions(0).ToArray());
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(new Vector3(2, 0, 0), pose.GetWorldPositions(0).Span[1]);
        Assert.Null(target.AbsolutePositions);
        Assert.Equal(2 * Vector3.UnitX, target.PositionDeltas[0]);
    }

    /// <summary>Builds one exact triangle with the supplied target and an authored mesh default weight.</summary>
    private static ModelDocument Document(SceneMorphTarget target, float weight)
    {
        return ScenePoseTestScenes.Single(
            mesh: new SceneMesh("mesh", ScenePoseTestScenes.Triangle(targets: [target]).Primitives,
                morphWeights: [weight]));
    }
}
