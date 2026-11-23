// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Catalog;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks owned, bounded source and writer descriptions independently of runtime capability registration.</summary>
public sealed class ModelFormatMetadataTests
{
    /// <summary>Metadata snapshots input sequences without merging case-distinct variants or rules.</summary>
    [Fact]
    public void OwnsVariantAndAdmissionRuleCollections()
    {
        var variants = new List<string> { "revision", "REVISION" };
        var first = new ModelStaticAdmissionRule("rule", "condition", "handling");
        var second = new ModelStaticAdmissionRule("Rule", "other condition", "other handling");
        var rules = new List<ModelStaticAdmissionRule> { first, second };
        var source =
            new ModelSourceFormatMetadata("Source", variants, SceneUnits.Unknown, "Unknown source scale.", rules);
        var writer = new ModelWriterFormatMetadata("Writer", rules);
        variants.Clear();
        rules.Clear();

        Assert.Equal(["revision", "REVISION"], source.SupportedVariants);
        Assert.Equal([first, second], source.AdmissionRules);
        Assert.Equal([first, second], writer.AdmissionRules);
        Assert.Equal("rule", first.Id);
        Assert.Equal("condition", first.Condition);
        Assert.Equal("handling", first.Handling);
        Assert.Same(SceneUnits.Unknown, source.DefaultUnits);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)source.SupportedVariants).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<ModelStaticAdmissionRule>)source.AdmissionRules).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<ModelStaticAdmissionRule>)writer.AdmissionRules).Clear());
    }

    /// <summary>Duplicate rule identities are rejected instead of silently collapsing distinct admission rows.</summary>
    [Fact]
    public void RejectsDuplicateRuleIdentities()
    {
        var first = new ModelStaticAdmissionRule("same", "first condition", "first handling");
        var second = new ModelStaticAdmissionRule("same", "different condition", "different handling");
        Assert.Throws<ArgumentException>(() =>
            new ModelSourceFormatMetadata("Source", [], SceneUnits.Unknown, "Unknown.", [first, second]));
        Assert.Throws<ArgumentException>(() => new ModelWriterFormatMetadata("Writer", [first, second]));
    }

    /// <summary>Required descriptions, policies and collections cannot be missing or blank.</summary>
    [Fact]
    public void RejectsMissingAndBlankMetadata()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ModelSourceFormatMetadata("Source", null!, SceneUnits.Unknown, "Unknown.", []));
        Assert.Throws<ArgumentNullException>(() => new ModelSourceFormatMetadata("Source", [], null!, "Unknown.", []));
        Assert.Throws<ArgumentNullException>(() => new ModelWriterFormatMetadata("Writer", null!));
        Assert.Throws<ArgumentException>(() =>
            new ModelSourceFormatMetadata(" ", [], SceneUnits.Unknown, "Unknown.", []));
        Assert.Throws<ArgumentException>(() =>
            new ModelSourceFormatMetadata("Source", [" "], SceneUnits.Unknown, "Unknown.", []));
        Assert.Throws<ArgumentException>(() =>
            new ModelSourceFormatMetadata("Source", [], SceneUnits.Unknown, " ", []));
        Assert.Throws<ArgumentException>(() => new ModelWriterFormatMetadata(" ", []));
        Assert.Throws<ArgumentException>(() => new ModelStaticAdmissionRule(" ", "Condition", "Handling"));
        Assert.Throws<ArgumentException>(() => new ModelStaticAdmissionRule("rule", " ", "Handling"));
        Assert.Throws<ArgumentException>(() => new ModelStaticAdmissionRule("rule", "Condition", " "));
    }

    /// <summary>Each rule field accepts its exact bound and rejects the first excessive character.</summary>
    [Fact]
    public void BoundsIndividualRuleFields()
    {
        Assert.Equal(256, ModelStaticAdmissionRule.MaximumIdLength);
        Assert.Equal(8192, ModelStaticAdmissionRule.MaximumTextLength);
        var id = new string('i', ModelStaticAdmissionRule.MaximumIdLength);
        var text = new string('t', ModelStaticAdmissionRule.MaximumTextLength);
        var rule = new ModelStaticAdmissionRule(id, text, text);
        Assert.Equal(id, rule.Id);
        Assert.Equal(text, rule.Condition);
        Assert.Equal(text, rule.Handling);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelStaticAdmissionRule(id + "i", text, text));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelStaticAdmissionRule(id, text + "t", text));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelStaticAdmissionRule(id, text, text + "t"));
    }

    /// <summary>Variant enumeration stops at the first excess row and disposes even a lazy producer.</summary>
    [Fact]
    public void BoundsLazyVariantEnumeration()
    {
        Assert.Equal(64, ModelSourceFormatMetadata.MaximumVariants);
        var count = ModelSourceFormatMetadata.MaximumVariants;
        var variants = Enumerable.Range(0, count + 2)
            .Select(index => "revision " + index.ToString(CultureInfo.InvariantCulture));
        var admitted =
            new ModelSourceFormatMetadata("Source", variants.Take(count), SceneUnits.Unknown, "Unknown.", []);
        Assert.Equal(count, admitted.SupportedVariants.Count);
        var observed = 0;
        var disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelSourceFormatMetadata("Source",
            Observe(variants, () => observed++, () => disposed = true), SceneUnits.Unknown, "Unknown.", []));
        Assert.Equal(count + 1, observed);
        Assert.True(disposed);
    }

    /// <summary>Both metadata families bound and dispose lazy rule enumeration without publishing truncated lists.</summary>
    /// <param name="sourceMetadata">Whether the source rather than output metadata constructor is exercised.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundsLazyRuleEnumeration(bool sourceMetadata)
    {
        Assert.Equal(256, ModelSourceFormatMetadata.MaximumRules);
        Assert.Equal(256, ModelWriterFormatMetadata.MaximumRules);
        var count = ModelWriterFormatMetadata.MaximumRules;
        var rules = Enumerable.Range(0, count + 2).Select(index => new ModelStaticAdmissionRule(
            "rule/" + index.ToString(CultureInfo.InvariantCulture), "Condition", "Handling"));
        Assert.Equal(count,
            new ModelSourceFormatMetadata("Source", [], SceneUnits.Unknown, "Unknown.", rules.Take(count))
                .AdmissionRules.Count);
        Assert.Equal(count, new ModelWriterFormatMetadata("Writer", rules.Take(count)).AdmissionRules.Count);
        var observed = 0;
        var disposed = false;
        var observedRules = Observe(rules, () => observed++, () => disposed = true);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            if (sourceMetadata)
            {
                _ = new ModelSourceFormatMetadata("Source", [], SceneUnits.Unknown, "Unknown.", observedRules);
            }
            else
            {
                _ = new ModelWriterFormatMetadata("Writer", observedRules);
            }
        });
        Assert.Equal(count + 1, observed);
        Assert.True(disposed);
    }

    /// <summary>Observes only rows actually requested and reliably records producer disposal.</summary>
    /// <typeparam name="T">The immutable metadata row type.</typeparam>
    /// <param name="rows">A lazy bounded or oversized row producer.</param>
    /// <param name="onRow">Callback immediately before each yielded row.</param>
    /// <param name="onDispose">Callback when enumeration is completed or rejected.</param>
    /// <returns>The original values in order.</returns>
    private static IEnumerable<T> Observe<T>(IEnumerable<T> rows, Action onRow, Action onDispose)
    {
        try
        {
            foreach (var row in rows)
            {
                onRow();
                yield return row;
            }
        }
        finally
        {
            onDispose();
        }
    }
}
