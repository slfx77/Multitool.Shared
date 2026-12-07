using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks additive and subtractive admission without broadening the alpha enum to undefined numeric policies.</summary>
public sealed class SceneAlphaModeTests
{
    /// <summary>Existing numeric identities remain unchanged and the appended additive and subtractive policies validate.</summary>
    /// <param name="mode">The explicitly supported material policy.</param>
    /// <param name="identity">Its stable numeric value.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Opaque, 0)]
    [InlineData(SceneAlphaMode.Mask, 1)]
    [InlineData(SceneAlphaMode.Blend, 2)]
    [InlineData(SceneAlphaMode.Additive, 3)]
    [InlineData(SceneAlphaMode.Subtractive, 4)]
    public void DefinedPoliciesRetainTheirIdentity(SceneAlphaMode mode, int identity)
    {
        Assert.Equal(identity, (int)mode);
        var document = Document(mode);
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);
        Assert.Equal(mode, document.Materials[0].AlphaMode);
    }

    /// <summary>Adjacent and distant unknown values fail through the unchanged scene-validation boundary.</summary>
    /// <param name="value">A numeric policy not defined by the portable contract.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    [InlineData(int.MaxValue)]
    public void UndefinedPoliciesRemainRejected(int value)
    {
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(Document((SceneAlphaMode)value),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Creates an otherwise valid scene whose sole variable is its retained material alpha policy.</summary>
    /// <param name="mode">The policy under validation.</param>
    /// <returns>An immutable scene with one unreferenced but validated material.</returns>
    private static ModelDocument Document(SceneAlphaMode mode)
    {
        return new ModelDocument("fixture", "alpha", [new SceneDefinition("scene", [])], [], [],
            [new SceneMaterial("surface", new Vector4(.2f, .4f, .6f, .5f), alphaMode: mode)]);
    }
}
