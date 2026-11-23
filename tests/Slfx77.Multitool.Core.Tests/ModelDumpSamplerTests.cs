// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ModelDumpJsonTestHelper;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Discriminates absent, unspecified and authored anisotropy without changing ordinary source dumps.</summary>
public sealed class ModelDumpSamplerTests
{
    /// <summary>Existing ordinary sampler bytes retain their property order and gain no null anisotropy member.</summary>
    [Fact]
    public void OrdinarySamplerRetainsExactDumpBytes()
    {
        using var dump = Dump(Document(new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge,
            SceneTextureFilter.Linear, SceneTextureFilter.Nearest)));
        Assert.Equal(
            "{\"wrapU\":\"Repeat\",\"wrapV\":\"ClampToEdge\",\"minFilter\":\"Linear\",\"magFilter\":\"Nearest\",\"usesMipmaps\":false}",
            dump.RootElement.GetProperty("document").GetProperty("samplers")[0].GetRawText());
    }

    /// <summary>A requested but unknown maximum remains explicit null, distinct from both absent and authored caps.</summary>
    /// <param name="maximum">The authored cap, or an unspecified request.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(32)]
    public void RequestedMaximumRetainsItsExactSourceValue(int? maximum)
    {
        using var dump = Dump(Document(new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)
        {
            Anisotropy = new SceneTextureAnisotropy(maximum)
        }));
        var sampler = dump.RootElement.GetProperty("document").GetProperty("samplers")[0];
        Assert.True(sampler.GetProperty("usesMipmaps").GetBoolean());
        var cap = sampler.GetProperty("anisotropy").GetProperty("maximum");
        if (maximum is { } value)
        {
            Assert.Equal(value, cap.GetInt32());
        }
        else
        {
            Assert.Equal(JsonValueKind.Null, cap.ValueKind);
        }
    }

    /// <summary>Owns only the source sampler; no image or renderer interpretation participates.</summary>
    private static ModelDocument Document(SceneSampler sampler)
    {
        return new ModelDocument("test", "samplers",
            [new SceneDefinition("empty", [])], [], [], samplers: [sampler]);
    }
}
