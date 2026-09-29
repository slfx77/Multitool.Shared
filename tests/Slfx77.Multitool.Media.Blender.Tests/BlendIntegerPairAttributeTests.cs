// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks that two-component sixteen-bit integer attributes receive lossless Blender widening.</summary>
public sealed class BlendIntegerPairAttributeTests
{
    /// <summary>Both signed and unsigned pairs retain their raw values through a Converted INT32_2D carrier.</summary>
    /// <param name="componentType">The source signedness, retained in source metadata.</param>
    /// <param name="normalized">Whether the source separately declares normalized interpretation.</param>
    [Theory]
    [InlineData(SceneAttributeComponentType.Int16, false)]
    [InlineData(SceneAttributeComponentType.UInt16, false)]
    [InlineData(SceneAttributeComponentType.Int16, true)]
    [InlineData(SceneAttributeComponentType.UInt16, true)]
    public async Task SixteenBitPairsAreConvertedWithoutLosingValues(SceneAttributeComponentType componentType,
        bool normalized)
    {
        // The same words mean (-32768, -1) when signed and (32768, 65535) when unsigned.
        var stream = new SceneAttributeStream("pair", "custom", SceneAttributeDomain.Face, componentType, 2, 1,
            [0, 128, 255, 255], normalized);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.Single(BlendTestScenes.Quad(attributes: [stream])));

        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "attributes/0");

        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Converted, BlendReasonCodes.AttributeWidened);
        Assert.Contains("INT32_2D (widened without changing values)", row.Description, StringComparison.Ordinal);
    }

    /// <summary>Existing signed 32-bit pairs remain Exact, while unsupported widths and tuple sizes stay Degraded.</summary>
    /// <param name="componentType">The source scalar encoding.</param>
    /// <param name="components">The source tuple size.</param>
    /// <param name="componentBytes">Bytes per source scalar.</param>
    /// <param name="outcome">The unchanged classification outside the new widening cases.</param>
    [Theory]
    [InlineData(SceneAttributeComponentType.Int32, 2, 4, ModelFidelityOutcome.Exact)]
    [InlineData(SceneAttributeComponentType.UInt32, 2, 4, ModelFidelityOutcome.Degraded)]
    [InlineData(SceneAttributeComponentType.Int16, 3, 2, ModelFidelityOutcome.Degraded)]
    [InlineData(SceneAttributeComponentType.UInt16, 3, 2, ModelFidelityOutcome.Degraded)]
    [InlineData(SceneAttributeComponentType.UInt8, 2, 1, ModelFidelityOutcome.Degraded)]
    public async Task OtherIntegerLayoutsKeepTheirClassification(SceneAttributeComponentType componentType,
        int components, int componentBytes, ModelFidelityOutcome outcome)
    {
        var stream = new SceneAttributeStream("control", "custom", SceneAttributeDomain.Face, componentType,
            components, 1, new byte[components * componentBytes]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree,
            BlendTestScenes.Single(BlendTestScenes.Quad(attributes: [stream])));

        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "attributes/0");

        BlendFidelityRows.Expect(row, outcome, outcome == ModelFidelityOutcome.Exact
            ? BlendReasonCodes.AttributeNamed
            : BlendReasonCodes.AttributeUnrepresentable);
    }
}
