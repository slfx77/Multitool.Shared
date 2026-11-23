// SPDX-License-Identifier: 0BSD

using System.IO.Compression;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Retains exact sampling requests in actual packages without certifying Blender's image-node projection.</summary>
public sealed class BlendSamplerAnisotropyTests
{
    /// <summary>Actual ZIP manifest and source snapshot retain the request, with explicit unbounded appearance loss.</summary>
    /// <param name="maximum">The authored cap, or a request whose numerical maximum is unspecified.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(32)]
    public async Task PackageRetainsRequestAndKeepsFilterLoss(int? maximum)
    {
        var token = TestContext.Current.CancellationToken;
        var sampler = new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge,
            SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Nearest)
        {
            Anisotropy = new SceneTextureAnisotropy(maximum)
        };
        var plan = Plan(Single(samplers: [sampler]));
        var row = Row(plan, SceneElementKind.Sampler, "filter/anisotropy");
        Assert.Equal(ModelFidelityOutcome.Metadata, row.Outcome);
        Assert.Equal(BlendReasonCodes.SamplerAnisotropyMetadata, row.ReasonCode);
        Assert.Null(row.Bounds);
        Assert.Contains("Appearance loss is unbounded", row.Description, StringComparison.Ordinal);
        Assert.Equal(BlendReasonCodes.SamplerFilterMetadata, Row(plan, SceneElementKind.Sampler, "filter").ReasonCode);
        var output = Path.Combine(Path.GetTempPath(), "mt-blend-anisotropy-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            await BlenderPackageWriter.WriteAsync(plan, [], output, cancellationToken: token);
            using var zip = await ZipFile.OpenReadAsync(output, token);
            await using var manifestStream = await zip.GetEntry("manifest.json")!.OpenAsync(token);
            using var manifest = await JsonDocument.ParseAsync(manifestStream, cancellationToken: token);
            var retained = manifest.RootElement.GetProperty("samplers")[0];
            Assert.True(retained.GetProperty("usesMipmaps").GetBoolean());
            AssertMaximum(retained.GetProperty("anisotropy").GetProperty("maximum"), maximum);
            await using var sourceStream = await zip.GetEntry("source/model-document.json")!.OpenAsync(token);
            using var source = await JsonDocument.ParseAsync(sourceStream, cancellationToken: token);
            AssertMaximum(source.RootElement.GetProperty("document").GetProperty("samplers")[0]
                .GetProperty("anisotropy").GetProperty("maximum"), maximum);
        }
        finally
        {
            File.Delete(output);
        }
    }

    /// <summary>The optional package field leaves old ordinary manifest sampler bytes unchanged.</summary>
    [Fact]
    public void OrdinaryPackageSamplerHasNoNewMember()
    {
        var plan = Plan(Single(samplers: [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]));
        var manifest = BlenderPackageWriter.BuildManifest(BlenderPackageRequest.FromPlan(plan, []),
            TestContext.Current.CancellationToken);
        var json = JsonSerializer.SerializeToElement(manifest,
            BlenderPackageJsonContext.Default.BlenderPackageManifest);
        Assert.Equal(
            "{\"wrapU\":\"Repeat\",\"wrapV\":\"Repeat\",\"minFilter\":\"Automatic\",\"magFilter\":\"Automatic\",\"usesMipmaps\":false}",
            json.GetProperty("samplers")[0].GetRawText());
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.FeatureId == "filter/anisotropy");
    }

    /// <summary>Checks independent serialized null or integer values without substituting a display maximum.</summary>
    private static void AssertMaximum(JsonElement value, int? expected)
    {
        if (expected is { } maximum)
        {
            Assert.Equal(maximum, value.GetInt32());
        }
        else
        {
            Assert.Equal(JsonValueKind.Null, value.ValueKind);
        }
    }
}
