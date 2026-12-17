using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact source layer membership, bounded ownership and fail-closed legacy admission.</summary>
public sealed class SceneLayerSetTests
{
    private static readonly int[] RepeatedMembers = [2, 0, 2];
    private static readonly int[] OverlappingMembers = [0, 1];

    /// <summary>Source order, repeated members, labels and kind strings survive copying independently of stable identities.</summary>
    [Fact]
    public void MembershipAndDocumentCollectionsAreOwned()
    {
        int[] members = [2, 0, 2];
        var layer = new SceneLayerSet(" layer:1 ", "same", members, false, " custom.kind ", " group ");
        SceneLayerSet[] layers = [layer];
        var document = Document(layers);
        members[0] = 1;
        layers[0] = Layer("replacement");

        Assert.Same(layer, Assert.Single(document.LayerSets));
        Assert.Equal(RepeatedMembers, layer.Members);
        Assert.Equal(" layer:1 ", layer.Id);
        Assert.Equal("same", layer.Label);
        Assert.Equal(" custom.kind ", layer.SourceKind);
        Assert.Equal(" group ", layer.ExclusiveGroup);
        Assert.False(layer.DefaultOn);
        Assert.Throws<NotSupportedException>(() => ((IList<int>)layer.Members)[0] = 1);
        Assert.Throws<NotSupportedException>(() => ((IList<SceneLayerSet>)document.LayerSets).Clear());
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
    }

    /// <summary>Repeated display names and overlapping membership do not merge groups or infer exclusivity.</summary>
    [Fact]
    public void OverlapsAndOrdinalIdentitiesRemainLegal()
    {
        var layers = new[]
        {
            Layer("a", true, "LOD"), Layer("A", true, "lod"),
            Layer(" a "), Layer("fourth")
        };
        var document = Document(layers);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.All(document.LayerSets, layer => Assert.Equal("same", layer.Label));
        Assert.All(document.LayerSets, layer => Assert.Equal(OverlappingMembers, layer.Members));
        Assert.Equal(layers.Select(layer => layer.Id), document.LayerSets.Select(layer => layer.Id));
    }

    /// <summary>Duplicate stable identifiers remain visible to validation rather than being silently deduplicated.</summary>
    [Fact]
    public void DuplicateIdentitiesAreRejected()
    {
        var document = Document([Layer("same-id", true, "first"), Layer("same-id", false, "second")]);
        Assert.Equal(2, document.LayerSets.Count);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Explicit exclusive groups admit zero or one default-on alternative and reject two.</summary>
    /// <param name="first">The first alternative's source default.</param>
    /// <param name="second">The second alternative's source default.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ExclusiveDefaultsAreCheckedWithoutSelectingAnAlternative(bool first, bool second)
    {
        var document = Document([Layer("a", first, "switch"), Layer("b", second, "switch")]);
        if (first && second)
        {
            Assert.Throws<InvalidDataException>(() =>
                SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));
        }
        else
        {
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        }

        Assert.Equal(first, document.LayerSets[0].DefaultOn);
        Assert.Equal(second, document.LayerSets[1].DefaultOn);
    }

    /// <summary>Nodes are referenced by exact indices, including otherwise unreachable nodes.</summary>
    [Fact]
    public void NodeBoundsAreCheckedWithoutNameOrHierarchyInference()
    {
        SceneValidation.ValidateStructure(Document([new SceneLayerSet("unused", "same", [2], false, "hidden")]),
            TestContext.Current.CancellationToken);
        var invalid = Document([new SceneLayerSet("outside", "same", [3], true, "switch")]);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(invalid, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneLayerSet("negative", "same", [-1], true, "source"));
    }

    /// <summary>
    ///     Identifiers are nonblank while unnamed source labels remain exact; an absent group differs from a malformed
    ///     group.
    /// </summary>
    [Fact]
    public void MalformedContractsAndNullRowsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new SceneLayerSet(null!, "label", [], true, "source"));
        Assert.Throws<ArgumentNullException>(() => new SceneLayerSet("id", null!, [], true, "source"));
        Assert.Throws<ArgumentNullException>(() => new SceneLayerSet("id", "label", null!, true, "source"));
        Assert.Throws<ArgumentNullException>(() => new SceneLayerSet("id", "label", [], true, null!));
        Assert.Throws<ArgumentException>(() => new SceneLayerSet(" ", "label", [], true, "source"));
        Assert.Throws<ArgumentException>(() => new SceneLayerSet("id", "label", [], true, " "));
        Assert.Throws<ArgumentException>(() => new SceneLayerSet("id", "label", [], true, "source", " "));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneLayerSet("id", "label", [], true, "source", maximumMembers: 0));
        Assert.Throws<ArgumentException>(() => Document([null!]));
        Assert.Empty(new SceneLayerSet("empty", "label", [], false, "source").Members);
        Assert.Equal(string.Empty, new SceneLayerSet("id", string.Empty, [], false, "source").Label);
        Assert.Equal("  ", new SceneLayerSet("id", "  ", [], false, "source").Label);
    }

    /// <summary>A lazy membership source stops at its first excessive entry and is disposed without silently truncating.</summary>
    [Fact]
    public void MemberBudgetIsInclusiveAndDisposesTheProducer()
    {
        var yielded = 0;
        var disposed = false;
        var source = Counted(0, 6, () => yielded++, () => disposed = true);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneLayerSet("id", "label", source, true,
            "source", maximumMembers: 3));
        Assert.Equal(4, yielded);
        Assert.True(disposed);
        Assert.Equal(3, new SceneLayerSet("id", "label", [0, 1, 2], true, "source", maximumMembers: 3).Members.Count);
    }

    /// <summary>The document limits lazy rows independently of their shared immutable membership storage.</summary>
    [Fact]
    public void DocumentRowBudgetIsInclusiveAndDisposesTheProducer()
    {
        var layer = Layer("same-id");
        var yielded = 0;
        var disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => Document(Counted(layer,
            ModelDocument.MaximumLayerSets + 2, () => yielded++, () => disposed = true)));
        Assert.Equal(ModelDocument.MaximumLayerSets + 1, yielded);
        Assert.True(disposed);
        Assert.Equal(ModelDocument.MaximumLayerSets,
            Document(Enumerable.Repeat(layer, ModelDocument.MaximumLayerSets)).LayerSets.Count);
    }

    /// <summary>Reusing one immutable row still counts every member reference toward the aggregate document limit.</summary>
    [Fact]
    public void AggregateMembershipBudgetCountsRepeatedRows()
    {
        var layer = new SceneLayerSet("large", "large", Enumerable.Repeat(0, 16384), false, "source");
        var accepted = checked((int)(ModelDocument.MaximumLayerSetMembers / layer.Members.Count));
        Assert.Equal(accepted, Document(Enumerable.Repeat(layer, accepted)).LayerSets.Count);
        var yielded = 0;
        var disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => Document(Counted(layer, accepted + 2,
            () => yielded++, () => disposed = true)));
        Assert.Equal(accepted + 1, yielded);
        Assert.True(disposed);
    }

    /// <summary>Cancellation during membership production disposes the producer and preserves the supplied token.</summary>
    [Fact]
    public void CancellationStopsCopyingAndValidation()
    {
        using var cancellation = new CancellationTokenSource();
        var disposed = false;
        var source = Counted(0, 3, cancellation.Cancel, () => disposed = true);
        var error = Assert.Throws<OperationCanceledException>(() => new SceneLayerSet("id", "label", source,
            true, "source", cancellationToken: cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.True(disposed);
        var document = Document([Layer("id")]);
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneValidation.ValidateStructure(document, cancellation.Token)).CancellationToken);
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneValidation.Validate(document, cancellation.Token)).CancellationToken);
    }

    /// <summary>
    ///     A legacy document remains accepted, while even empty or default-on layer declarations require explicit
    ///     lowering before legacy validation; the pose path resolves them itself and admits them.
    /// </summary>
    /// <param name="defaultOn">The source default, which does not grant legacy admission.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegacyConsumersRejectAnyUnloweredLayerSet(bool defaultOn)
    {
        var legacy = Document();
        Assert.Empty(legacy.LayerSets);
        SceneValidation.Validate(legacy, TestContext.Current.CancellationToken);
        var source = Document([new SceneLayerSet("empty", "empty", [], defaultOn, "unknown.kind")]);
        SceneValidation.ValidateStructure(source, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(source, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateWithVertexAttributes(source, TestContext.Current.CancellationToken));
        SceneValidation.ValidatePose(source, TestContext.Current.CancellationToken);
        Assert.NotNull(new ScenePoseEvaluator(source, TestContext.Current.CancellationToken));
    }

    /// <summary>Pose admission still checks the declarations it admits: identities, exclusive defaults and members.</summary>
    [Fact]
    public void PoseValidationChecksTheLayerSetsItAdmits()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidatePose(Document([Layer("same-id"), Layer("same-id")]), token));
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidatePose(Document([Layer("a", true, "switch"), Layer("b", true, "switch")]), token));
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidatePose(Document([new SceneLayerSet("outside", "same", [3], true, "source")]), token));
        SceneValidation.ValidatePose(Document([Layer("a", true, "switch"), Layer("b", false, "switch")]), token);
    }

    /// <summary>Creates an immutable source group with repeated labels and predictable overlapping membership.</summary>
    /// <param name="id">The stable layer identity.</param>
    /// <param name="defaultOn">The source visibility default.</param>
    /// <param name="exclusiveGroup">Optional explicit alternative group.</param>
    /// <returns>The retained source declaration.</returns>
    private static SceneLayerSet Layer(string id, bool defaultOn = true, string? exclusiveGroup = null)
    {
        return new SceneLayerSet(id, "same", [0, 1], defaultOn, "source.kind", exclusiveGroup);
    }

    /// <summary>Builds three identically named nodes so tests cannot substitute name matching for exact node indices.</summary>
    /// <param name="layers">The optional source layer producer.</param>
    /// <returns>A source document with two reachable nodes and one unreferenced node.</returns>
    private static ModelDocument Document(IEnumerable<SceneLayerSet>? layers = null)
    {
        return new ModelDocument("fixture", "layers", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", Matrix4x4.Identity), new SceneNode("same", Matrix4x4.Identity),
                new SceneNode("same", Matrix4x4.Identity)
            ],
            [], layerSets: layers);
    }

    /// <summary>Produces repeated values while exposing bounded enumeration and disposal without allocating the sequence.</summary>
    /// <typeparam name="T">The immutable row or scalar type.</typeparam>
    /// <param name="value">The repeated source value.</param>
    /// <param name="count">The available number of entries.</param>
    /// <param name="onYield">Called immediately before each produced entry.</param>
    /// <param name="onDispose">Called when the enumerator completes or its consumer stops.</param>
    /// <returns>A lazy sequence with observable lifetime.</returns>
    private static IEnumerable<T> Counted<T>(T value, int count, Action onYield, Action onDispose)
    {
        try
        {
            for (var index = 0; index < count; index++)
            {
                onYield();
                yield return value;
            }
        }
        finally
        {
            onDispose();
        }
    }
}
