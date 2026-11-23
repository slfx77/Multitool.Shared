using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source bind semantics and complete authored weights before explicit legacy lowering.</summary>
public sealed class SceneSourceSkinTests
{
    private static readonly int[] RepeatedJointSlots = [0, 1, 0];

    /// <summary>Existing callers still carry their exact inverse binds through both validation boundaries.</summary>
    [Fact]
    public void DefaultModePreservesLegacyInverseBinds()
    {
        Matrix4x4[] matrices = [Matrix4x4.CreateTranslation(-3, 0, 0), Matrix4x4.CreateTranslation(0, 7, 0)];
        var skin = new SceneSkin("source", [1, 0], matrices, 2);
        var document = Document(skin);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);
        Assert.Equal(SceneSkinBindMode.InverseBind, skin.BindMode);
        Assert.Equal(matrices, skin.InverseBindMatrices);
        matrices[0] = Matrix4x4.Identity;
        Assert.Equal(-3, skin.InverseBindMatrices[0].M41);
    }

    /// <summary>Missing source binds and authored identity binds remain distinct without matrix synthesis.</summary>
    /// <param name="explicitIdentities">Whether the source actually stores one identity per joint.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void JointLocalSourcePreservesItsBindRepresentation(bool explicitIdentities)
    {
        var skin = Skin(SceneSkinBindMode.JointLocalIdentity,
            explicitIdentities ? [Matrix4x4.Identity, Matrix4x4.Identity] : []);
        var document = Document(skin, jointTransform: Matrix4x4.CreateScale(0, 2, 3));
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Equal(SceneSkinBindMode.JointLocalIdentity, skin.BindMode);
        Assert.Equal(explicitIdentities ? 2 : 0, skin.InverseBindMatrices.Count);
        Assert.Equal(0, document.Nodes[0].LocalTransform.M11);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new ScenePoseEvaluator(document, TestContext.Current.CancellationToken));
    }

    /// <summary>The source contract does not infer a backend's one-hot influence restriction from the bind mode.</summary>
    [Fact]
    public void JointLocalWeightsKeepDirectAuthoredContributions()
    {
        var influences = ScenePoseTestScenes.Influences([0, 1, 0], [2, -.25f, .5f]);
        var document = Document(Skin(SceneSkinBindMode.JointLocalIdentity, []), influences);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { 2, -.25f, .5f }, influences.Weights.Take(3));
        Assert.Equal(RepeatedJointSlots, influences.JointIndices.Take(3));
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Joint-local mode accepts no partial, nonidentity, nonfinite or projective bind palette.</summary>
    /// <param name="fault">The malformed source matrix representation.</param>
    [Theory]
    [InlineData("short")]
    [InlineData("nonidentity")]
    [InlineData("near-identity")]
    [InlineData("nonfinite")]
    [InlineData("projective")]
    public void JointLocalRejectsContradictoryMatrices(string fault)
    {
        var matrix = Matrix4x4.Identity;
        if (fault == "nonidentity")
        {
            matrix.M41 = 3;
        }

        if (fault == "near-identity")
        {
            matrix.M41 = float.Epsilon;
        }

        if (fault == "nonfinite")
        {
            matrix.M22 = float.PositiveInfinity;
        }

        if (fault == "projective")
        {
            matrix.M14 = 1;
        }

        Matrix4x4[] binds = fault == "short" ? [matrix] : [matrix, Matrix4x4.Identity];
        var document = Document(Skin(SceneSkinBindMode.JointLocalIdentity, binds));
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Unknown bind modes and empty palettes do not acquire guessed identity behavior.</summary>
    /// <param name="fault">The invalid palette declaration.</param>
    [Theory]
    [InlineData("enum")]
    [InlineData("empty-joints")]
    [InlineData("missing-inverse-binds")]
    public void InvalidBindDeclarationsFailStructurally(string fault)
    {
        var skin = fault == "empty-joints"
            ? new SceneSkin("source", [], []) { BindMode = SceneSkinBindMode.JointLocalIdentity }
            : Skin(fault == "enum" ? (SceneSkinBindMode)int.MaxValue : SceneSkinBindMode.InverseBind,
                fault == "missing-inverse-binds" ? [] : [Matrix4x4.Identity, Matrix4x4.Identity]);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(skin), TestContext.Current.CancellationToken));
    }

    /// <summary>Finite source sums, signs and repeated slots remain untouched while legacy admission stays strict.</summary>
    /// <param name="caseName">The authored influence pattern outside legacy normalized interpretation.</param>
    [Theory]
    [InlineData("non-unit-sum")]
    [InlineData("zero-sum")]
    [InlineData("signed")]
    [InlineData("repeated-joint")]
    [InlineData("large-finite")]
    public void AuthoredWeightsAreNotNormalizedOrMerged(string caseName)
    {
        float[] weights = caseName switch
        {
            "zero-sum" => [0, 0],
            "signed" => [-.25f, 1.25f],
            "repeated-joint" => [.25f, .75f],
            "large-finite" => [float.MaxValue, float.MaxValue],
            _ => [.25f, .5f]
        };
        int[] joints = caseName == "repeated-joint" ? [0, 0] : [0, 1];
        var influences = ScenePoseTestScenes.Influences(joints, weights);
        var document = Document(Skin(), influences);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Equal(weights, influences.Weights.Take(2));
        Assert.Equal(joints, influences.JointIndices.Take(2));
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        Assert.Equal(weights, influences.Weights.Take(2));
    }

    /// <summary>Every source slot is retained beyond hardware-sized influence vectors and independent of caller mutations.</summary>
    [Fact]
    public void FullInfluenceBuffersOwnAllAuthoredSlots()
    {
        int[] joints = [0, 1, 1, 0, 1, 0, 0, 1, 0];
        float[] weights = [.125f, 0, -.25f, .5f, 2, 0, .25f, .75f, 1];
        var influences = ScenePoseTestScenes.Influences(joints, weights);
        var expectedWeights = influences.Weights.ToArray();
        var expectedJoints = influences.JointIndices.ToArray();
        joints[0] = 99;
        weights[0] = float.NaN;
        SceneValidation.ValidateStructure(Document(Skin(), influences), TestContext.Current.CancellationToken);
        Assert.Equal(9, influences.InfluencesPerVertex);
        Assert.Equal(27, influences.Weights.Count);
        Assert.Equal(expectedWeights, influences.Weights);
        Assert.Equal(expectedJoints, influences.JointIndices);
        Assert.Throws<NotSupportedException>(() => ((IList<float>)influences.Weights)[0] = 9);
    }

    /// <summary>Source preservation still checks every index and rejects incomplete or nonfinite buffers.</summary>
    /// <param name="fault">The malformed influence domain.</param>
    [Theory]
    [InlineData("negative-joint")]
    [InlineData("zero-weight-out-of-domain")]
    [InlineData("short-joints")]
    [InlineData("short-weights")]
    [InlineData("zero-stride")]
    [InlineData("nan")]
    [InlineData("infinity")]
    public void SourceInfluencesKeepStructuralGuards(string fault)
    {
        int[] joints = [0, 1, 0, 1, 0, 1];
        float[] weights = [0, 1, .25f, .75f, .25f, .75f];
        if (fault == "negative-joint")
        {
            joints[0] = -1;
        }

        if (fault == "zero-weight-out-of-domain")
        {
            joints[0] = 2;
        }

        if (fault == "nan")
        {
            weights[0] = float.NaN;
        }

        if (fault == "infinity")
        {
            weights[0] = float.NegativeInfinity;
        }

        var influences = new SceneSkinInfluences(fault == "zero-stride" ? 0 : 2,
            fault == "short-joints" ? joints[..5] : joints, fault == "short-weights" ? weights[..5] : weights);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(Skin(), influences), TestContext.Current.CancellationToken));
    }

    /// <summary>Zero-valued padding remains valid under the existing legacy interpretation.</summary>
    [Fact]
    public void LegacyZeroPaddingRemainsUnchanged()
    {
        var influences = ScenePoseTestScenes.Influences([0, 1, 0], [1, 0, 0]);
        var document = Document(Skin(), influences);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);
        Assert.Equal(new float[] { 1, 0, 0 }, influences.Weights.Take(3));
    }

    /// <summary>Returns a two-joint palette in authored reverse node order with optional source bind storage.</summary>
    /// <param name="mode">The source bind interpretation.</param>
    /// <param name="binds">Exact matrices, or two explicit identities for an ordinary fixture.</param>
    /// <returns>An immutable skin whose skeleton root is node two.</returns>
    private static SceneSkin Skin(SceneSkinBindMode mode = SceneSkinBindMode.InverseBind, Matrix4x4[]? binds = null)
    {
        return new SceneSkin("source", [1, 0], binds ?? [Matrix4x4.Identity, Matrix4x4.Identity], 2)
            { BindMode = mode };
    }

    /// <summary>Builds a triangle and two joints under one root without requiring any skinning or matrix inversion.</summary>
    /// <param name="skin">The exact skin under test.</param>
    /// <param name="influences">Optional complete authored weights for the three vertices.</param>
    /// <param name="jointTransform">Optional finite affine first-joint transform, including singular matrices.</param>
    /// <returns>A document whose other structural domains are valid.</returns>
    private static ModelDocument Document(SceneSkin skin, SceneSkinInfluences? influences = null,
        Matrix4x4? jointTransform = null)
    {
        return new ModelDocument("fixture", "source-skin", [new SceneDefinition("scene", [2, 3])],
            [
                new SceneNode("joint", jointTransform ?? Matrix4x4.Identity),
                new SceneNode("joint", Matrix4x4.Identity),
                new SceneNode("root", Matrix4x4.Identity, [0, 1]),
                new SceneNode("instance", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            [ScenePoseTestScenes.Triangle(influences ?? ScenePoseTestScenes.Influences([0, 1], [.25f, .75f]))],
            skins: [skin]);
    }
}
