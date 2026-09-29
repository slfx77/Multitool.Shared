using System.Text.Json;
using Slfx77.Multitool.Core.Assets;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks legacy serialization and exact occurrence identity independently of source path comparison rules.</summary>
public sealed class AssetReferenceTests
{
    private static readonly string[] ExpectedOccurrencePropertyNames = ["SourceId", "Path", "OccurrenceId"];

    /// <summary>The original constructor, JSON fields and diagnostic text remain valid under both constructor policies.</summary>
    /// <param name="requireConstructorParameters">Whether deserialization rejects missing nonoptional constructor parameters.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegacyJsonAndDiagnosticShapeRemainCompatible(bool requireConstructorParameters)
    {
        const string json = "{\"SourceId\":\"source\",\"Path\":\"textures/skin.dds\"}";
        var reference = new AssetReference("source", "./textures//skin.dds");
        var options = new JsonSerializerOptions { RespectRequiredConstructorParameters = requireConstructorParameters };
        Assert.Equal(json, JsonSerializer.Serialize(reference, options));
        Assert.Equal(reference, JsonSerializer.Deserialize<AssetReference>(json, options));
        Assert.Null(reference.OccurrenceId);
        Assert.Equal("AssetReference { SourceId = source, Path = textures/skin.dds }", reference.ToString());
        Assert.NotNull(typeof(AssetReference).GetConstructor([typeof(string), typeof(string)]));
    }

    /// <summary>Occurrence tokens round-trip exactly without acquiring path normalization or case folding.</summary>
    [Fact]
    public void OccurrenceJsonRoundTripsExactTokenWithRequiredConstructorPolicy()
    {
        const string token = "  container:/A\\B#entry:01  ";
        var reference = new AssetReference("source", "./textures//skin.dds", token);
        var options = new JsonSerializerOptions { RespectRequiredConstructorParameters = true };
        var serialized = JsonSerializer.Serialize(reference, options);
        using var document = JsonDocument.Parse(serialized);
        Assert.Equal(ExpectedOccurrencePropertyNames,
            document.RootElement.EnumerateObject().Select(property => property.Name));
        Assert.Equal(token, document.RootElement.GetProperty("OccurrenceId").GetString());
        Assert.Equal("textures/skin.dds", reference.Path);
        Assert.Equal(reference, JsonSerializer.Deserialize<AssetReference>(serialized, options));
        Assert.Contains(", OccurrenceId = " + token, reference.ToString(), StringComparison.Ordinal);
        Assert.Null(JsonSerializer.Deserialize<AssetReference>(
            "{\"SourceId\":\"source\",\"Path\":\"same\",\"OccurrenceId\":null}", options)!.OccurrenceId);
    }

    /// <summary>Blank supplied tokens are rejected instead of silently becoming legacy path identities.</summary>
    /// <param name="token">An invalid supplied occurrence token.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    public void BlankOccurrenceTokensAreRejected(string token)
    {
        Assert.Throws<ArgumentException>(() => new AssetReference("source", "same", token));
    }

    /// <summary>Record equality and dictionary lookup include exact occurrence identity while retaining legacy null equality.</summary>
    [Fact]
    public void RecordEqualityIncludesOccurrenceWithoutChangingOriginalFields()
    {
        var legacy = new AssetReference("source", "same");
        var explicitNull = new AssetReference("source", "same", null);
        var first = new AssetReference("source", "same", "entry:1");
        var second = new AssetReference("source", "same", "entry:2");
        Assert.Equal(legacy, explicitNull);
        Assert.Equal(legacy.GetHashCode(), explicitNull.GetHashCode());
        Assert.NotEqual(legacy, first);
        Assert.NotEqual(first, second);
        Assert.NotEqual(first, new AssetReference("source", "same", "ENTRY:1"));
        Assert.NotEqual(first, new AssetReference("source", "SAME", "entry:1"));
        var identities = new HashSet<AssetReference> { legacy, explicitNull, first, second, first with { } };
        Assert.Equal(3, identities.Count);
        Assert.Equal("same", first.Path);
    }

    /// <summary>Only path equality uses the source comparer; source and occurrence tokens remain ordinal.</summary>
    /// <param name="custom">Whether to supply a user-defined comparer without alternate span lookup.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceAwareComparerRetainsExactSourceAndOccurrence(bool custom)
    {
        var comparer = new AssetReferenceComparer(custom ? new CustomPathComparer() : StringComparer.OrdinalIgnoreCase);
        var first = new AssetReference("source", "textures/SAME", "a");
        var alias = new AssetReference("source", "TEXTURES/same", "a");
        var upperToken = new AssetReference("source", "textures/same", "A");
        var legacy = new AssetReference("source", "textures/same");
        var otherSource = new AssetReference("Source", "textures/same", "a");
        Assert.True(comparer.Equals(first, alias));
        Assert.Equal(0, comparer.Compare(first, alias));
        Assert.Equal(comparer.GetHashCode(first), comparer.GetHashCode(alias));
        Assert.False(comparer.Equals(first, upperToken));
        Assert.False(comparer.Equals(first, otherSource));
        var identities = new HashSet<AssetReference>(comparer) { first, alias, upperToken, legacy, otherSource };
        Assert.Equal(4, identities.Count);
        Assert.Equal(new[] { otherSource, legacy, upperToken, first }, identities.Order(comparer));
        Assert.True(comparer.Equals(null, null));
        Assert.False(comparer.Equals(null, first));
        Assert.True(comparer.Compare(null, first) < 0);
        Assert.True(comparer.Compare(first, null) > 0);
        Assert.Throws<ArgumentNullException>(() => comparer.GetHashCode(null!));
    }
}
