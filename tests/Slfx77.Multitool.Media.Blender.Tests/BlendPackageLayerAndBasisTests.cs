using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Layer selection and the units/basis root as the package records them (plan §1.11, §1.14 item 10, D:403,
///     D:615).
/// </summary>
public sealed class BlendPackageLayerAndBasisTests
{
    /// <summary>Each selection mode is recorded with its ids; every set is still present.</summary>
    [Theory]
    [InlineData(ModelLayerSelectionMode.Default)]
    [InlineData(ModelLayerSelectionMode.All)]
    [InlineData(ModelLayerSelectionMode.Explicit)]
    public async Task LayerSelectionModeIsRecordedInTheManifest(ModelLayerSelectionMode mode)
    {
        using var tree = new BlendTestTree();
        var layers = mode == ModelLayerSelectionMode.Explicit
            ? new ModelLayerSelection(mode, ["lod1"])
            : new ModelLayerSelection(mode);
        using var package = await BlendTestPackage.WriteAsync(tree, BlendTestScenes.WithLayerSets(),
            BlendTestWriter.Options(layers: layers));
        var selection = package.Root.GetProperty("layerSelection");
        Assert.Equal(mode.ToString(), selection.GetProperty("mode").GetString(), true);
        var ids = selection.GetProperty("ids").EnumerateArray().Select(id => id.GetString()).ToList();
        string?[] expectedIds = mode == ModelLayerSelectionMode.Explicit ? ["lod1"] : [];
        Assert.Equal(expectedIds, ids);
        var sets = package.Root.GetProperty("layerSets").EnumerateArray().ToList();
        Assert.Equal(["lod0", "lod1"], sets.Select(set => set.GetProperty("id").GetString()));
        Assert.True(sets[0].GetProperty("defaultOn").GetBoolean());
        Assert.False(sets[1].GetProperty("defaultOn").GetBoolean());
        Assert.Equal("lod", sets[0].GetProperty("exclusiveGroup").GetString());
        Assert.Equal([1], sets[1].GetProperty("members").EnumerateArray().Select(member => member.GetInt32()));
    }

    /// <summary>
    ///     The root carries meters-per-unit times the output scale, float32-rounded, and maps the source up axis onto
    ///     Blender's Z.
    /// </summary>
    /// <remarks>The control is the identity root: for a Y-up source it leaves up on Y, which the Z-axis assertion rejects.</remarks>
    [Theory]
    [InlineData("z-up", 1d)]
    [InlineData("y-up", 1d)]
    [InlineData("y-up", 2.5d)]
    public async Task RootMapsTheSourceUpAxisToBlenderZAtTheOutputScale(string basis, double scale)
    {
        using var tree = new BlendTestTree();
        var sourceBasis = basis == "z-up" ? BlendTestScenes.ZUp : BlendTestScenes.YUp;
        var document = BlendTestScenes.Single(BlendTestScenes.Quad(), basis: sourceBasis);
        using var package = await BlendTestPackage.WriteAsync(tree, document, BlendTestWriter.Options(scale));
        var root = package.Root.GetProperty("root");
        var expectedScale = (float)(BlendTestScenes.NifMetersPerUnit * scale);
        Assert.Equal(expectedScale, root.GetProperty("scale").GetSingle());
        var values = root.GetProperty("matrix").EnumerateArray().Select(value => value.GetSingle()).ToArray();
        Assert.Equal(16, values.Length);
        var matrix = new Matrix4x4(values[0], values[1], values[2], values[3], values[4], values[5], values[6],
            values[7],
            values[8], values[9], values[10], values[11], values[12], values[13], values[14], values[15]);
        var mappedUp = Vector3.Transform(sourceBasis.Up!.Value, matrix);
        Assert.Equal(0, mappedUp.X, 5);
        Assert.Equal(0, mappedUp.Y, 5);
        Assert.Equal(expectedScale, MathF.Abs(mappedUp.Z), 5);
        Assert.True(matrix.GetDeterminant() > 0, "The root must preserve handedness.");
        if (basis == "z-up")
        {
            Assert.Equal(Matrix4x4.CreateScale(expectedScale), matrix);
        }
        else
        {
            Assert.NotEqual(Matrix4x4.CreateScale(expectedScale), matrix);
        }

        Assert.Equal(sourceBasis.Up.Value, ReadVector(package.Root.GetProperty("basis").GetProperty("up")));
        Assert.Equal(sourceBasis.Forward!.Value, ReadVector(package.Root.GetProperty("basis").GetProperty("forward")));
    }

    /// <summary>A sky node's presentation is recorded in world space, independent of the scaled root.</summary>
    [Fact]
    public async Task SkyPresentationIsRecordedIndependentlyOfTheRootScale()
    {
        using var tree = new BlendTestTree();
        var presentation = new SceneNodePresentation(true, flipbook: new SceneFlipbookFrame("clouds", 1, 4, 2.5));
        var document = BlendTestScenes.Single(BlendTestScenes.Quad(), presentation: presentation);
        using var scaled = await BlendTestPackage.WriteAsync(tree, document, BlendTestWriter.Options(10), "scaled.zip");
        using var unit = await BlendTestPackage.WriteAsync(tree, document, BlendTestWriter.Options(), "unit.zip");
        var scaledNode = scaled.Root.GetProperty("nodes")[0].GetProperty("presentation");
        var unitNode = unit.Root.GetProperty("nodes")[0].GetProperty("presentation");
        Assert.Equal(unitNode.GetRawText(), scaledNode.GetRawText());
        Assert.True(scaledNode.GetProperty("isSky").GetBoolean());
        var flipbook = scaledNode.GetProperty("flipbook");
        Assert.Equal("clouds", flipbook.GetProperty("groupIdentity").GetString());
        Assert.Equal(1, flipbook.GetProperty("frameIndex").GetInt32());
        Assert.Equal(4, flipbook.GetProperty("frameCount").GetInt32());
        Assert.Equal(2.5, flipbook.GetProperty("periodSeconds").GetDouble());
        Assert.NotEqual(unit.Root.GetProperty("root").GetProperty("scale").GetSingle(),
            scaled.Root.GetProperty("root").GetProperty("scale").GetSingle());
    }

    /// <summary>Asserts that the JSON array has exactly three Single components and returns them as a vector.</summary>
    /// <param name="element">Numeric array read from the package manifest.</param>
    private static Vector3 ReadVector(JsonElement element)
    {
        var values = element.EnumerateArray().Select(value => value.GetSingle()).ToArray();
        Assert.Equal(3, values.Length);
        return new Vector3(values[0], values[1], values[2]);
    }
}
