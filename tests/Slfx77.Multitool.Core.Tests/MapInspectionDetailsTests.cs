using System.Globalization;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact map selection identity, immutable display snapshots, and unchanged property admission limits.</summary>
public sealed class MapInspectionDetailsTests
{
    /// <summary>Equal-looking or newer source bindings remain distinct despite identical titles and occurrence ordinals.</summary>
    /// <param name="replacementGeneration">The replacement binding's source generation.</param>
    [Theory]
    [InlineData(7L)]
    [InlineData(8L)]
    public void DocumentsRetainExactTargetsAcrossBindings(long replacementGeneration)
    {
        var original = Domain();
        var replacement = new InspectionDomain(original.SourceIdentity, replacementGeneration,
            original.CatalogIdentity, original.ProviderIdentity, original.GranularityIdentity, original.TargetCount);
        var originalTarget = new InspectionTarget(original, 1);
        var replacementTarget = new InspectionTarget(replacement, 1);
        var details = new MapInspectionDetails("Repeated placement", []);

        var first = details.ToDocument(originalTarget);
        var second = details.ToDocument(replacementTarget);

        Assert.Same(original, first.Domain);
        Assert.Same(originalTarget, first.Target);
        Assert.Same(replacement, second.Domain);
        Assert.Same(replacementTarget, second.Target);
        Assert.NotEqual(first.Target, second.Target);
        Assert.Empty(first.Links);
        Assert.Empty(first.Incoming);
        Assert.Throws<ArgumentNullException>(() => details.ToDocument(null!));
    }

    /// <summary>Legacy mutable rows are snapshotted and never interpreted as resource keys or composite formats.</summary>
    [Fact]
    public void SourcePropertiesRemainImmutableAndRawUnderPseudoLocalization()
    {
        const string title = "  source:{0}\r\n";
        var rows = new List<KeyValuePair<string, string>>
        {
            new("SceneInspection.Identity", "0000abcd:{0}"),
            new("Author\t", "  exact source value\r\n")
        };
        var bounds = new MapRectangle(2, 3, 4, 5);
        var details = new MapInspectionDetails(title, rows, bounds);
        rows[0] = new KeyValuePair<string, string>("replacement", "different value");
        var document = details.ToDocument(new InspectionTarget(Domain(), 0));
        rows.Clear();
        var english = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        var pseudo = SharedStrings.Create(CultureInfo.GetCultureInfo("ar-SA"), true);

        Assert.Equal(title, document.Title.Resolve(english));
        Assert.Equal(title, document.Title.Resolve(pseudo));
        Assert.Collection(document.Properties,
            property =>
            {
                Assert.Equal("SceneInspection.Identity", property.Name.Resolve(pseudo));
                Assert.Equal("0000abcd:{0}", property.Value.Resolve(pseudo));
            },
            property =>
            {
                Assert.Equal("Author\t", property.Name.Resolve(pseudo));
                Assert.Equal("  exact source value\r\n", property.Value.Resolve(pseudo));
            });
        Assert.Equal(bounds, details.Bounds);
        Assert.Throws<NotSupportedException>(() => ((IList<DocumentProperty>)document.Properties).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<KeyValuePair<string, string>>)details.Properties).Clear());
    }

    /// <summary>The existing map property budget admits its exact boundary and rejects excess before adaptation.</summary>
    [Fact]
    public void ExistingPropertyLimitRemainsInForce()
    {
        var property = new KeyValuePair<string, string>("node", "0");
        var details = new MapInspectionDetails("At limit",
            Enumerable.Repeat(property, MapLimits.MaximumProperties).ToArray());

        var document = details.ToDocument(new InspectionTarget(Domain(), 0));

        Assert.Equal(MapLimits.MaximumProperties, document.Properties.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapInspectionDetails("Over limit",
            Enumerable.Repeat(property, MapLimits.MaximumProperties + 1).ToArray()));
    }

    /// <summary>Creates one opaque source binding with two distinct selectable placements.</summary>
    /// <returns>A fresh domain whose identities are borrowed markers rather than source resources.</returns>
    private static InspectionDomain Domain()
    {
        return new InspectionDomain(new object(), 7, new object(), new object(), new object(), 2);
    }
}
