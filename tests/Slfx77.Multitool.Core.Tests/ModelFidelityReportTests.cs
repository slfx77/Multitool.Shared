using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks evidence-based outcomes and bounded ownership of potentially lazy feature reports.</summary>
public sealed class ModelFidelityReportTests
{
    /// <summary>An estimate or an exceeded budget cannot be reported as a successful approximation.</summary>
    /// <param name="observedError">Missing or excessive numerical evidence.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(0.1251)]
    public void ApproximationRequiresEstablishedErrorWithinBudget(double? observedError)
    {
        var bounds = new ModelFidelityBounds("output position", "meters", 0.125, observedError);
        Assert.Throws<ArgumentException>(() => Row(0, ModelFidelityOutcome.Approximated, bounds));
        Assert.Throws<ArgumentException>(() => Row(0, ModelFidelityOutcome.Approximated));
    }

    /// <summary>The accepted error boundary is inclusive and zero remains valid measured evidence.</summary>
    /// <param name="observedError">A measured error within the declared limit.</param>
    [Theory]
    [InlineData(0d)]
    [InlineData(0.0625)]
    [InlineData(0.125)]
    public void EstablishedApproximationIncludesExactBoundary(double observedError)
    {
        var report = new ModelFidelityReport([
            Row(0, ModelFidelityOutcome.Approximated,
                new ModelFidelityBounds("output position", "meters", 0.125, observedError))
        ]);
        Assert.Equal(1, report.Count(ModelFidelityOutcome.Approximated));
        Assert.Equal(0, report.PendingCount);
    }

    /// <summary>Unknown fidelity remains pending and cannot be packaged as a successful committed conversion.</summary>
    [Fact]
    public void PendingEvidenceCannotBecomeSuccessfulConvertedOutput()
    {
        var report = new ModelFidelityReport([Row(0, null), Row(1, ModelFidelityOutcome.Exact)]);
        var path = Path.Combine(Path.GetTempPath(), "fidelity-contract.glb");

        Assert.Equal(1, report.PendingCount);
        Assert.Equal(1, report.Count(ModelFidelityOutcome.Exact));
        Assert.Equal(0, report.Count(ModelFidelityOutcome.Converted));
        Assert.Throws<ArgumentException>(() => new ModelWriteResult(ModelItemOutcome.Converted, path, 123, report));
        var skipped = new ModelWriteResult(ModelItemOutcome.Skipped, path, 0, report, "appeared during commit");
        Assert.Same(report, skipped.Fidelity);
        Assert.Equal(ModelItemOutcome.Skipped, skipped.Outcome);
    }

    /// <summary>Equal display descriptions do not collapse different primitive, mesh, morph or domain indices.</summary>
    [Fact]
    public void FeatureIdentityUsesEveryExactElementIndex()
    {
        SceneElementRef[] targets =
        [
            new(SceneElementKind.Primitive, 0, 0),
            new(SceneElementKind.Primitive, 0, 1),
            new(SceneElementKind.Primitive, 1, 0),
            new(SceneElementKind.MorphTarget, 0, 0, 0),
            new(SceneElementKind.MorphTarget, 0, 0, 1),
            new(SceneElementKind.Node, 0)
        ];
        var rows = targets.Select(target => new ModelFidelityRow(target, "appearance", ModelFidelityOutcome.Exact,
            "same-reason", "same display description")).ToList();
        var report = new ModelFidelityReport(rows);
        rows.Clear();

        Assert.Equal(targets, report.Rows.Select(row => row.Target));
        Assert.Equal(targets.Length, report.Count(ModelFidelityOutcome.Exact));
        var duplicate = new ModelFidelityRow(new SceneElementRef(SceneElementKind.Primitive, 0, 0),
            "appearance", ModelFidelityOutcome.Dropped, "different-reason", "different display description");
        Assert.Throws<ArgumentException>(() => new ModelFidelityReport([report.Rows[0], duplicate]));
    }

    /// <summary>Distinct ordinal feature keys on the same exact element remain separate ordered rows.</summary>
    [Fact]
    public void FeatureKeysRemainOrdinalWithinAnElement()
    {
        var target = new SceneElementRef(SceneElementKind.Material, 0);
        var report = new ModelFidelityReport([
            new ModelFidelityRow(target, "layer", ModelFidelityOutcome.Exact, "retained", "First feature."),
            new ModelFidelityRow(target, "Layer", ModelFidelityOutcome.Metadata, "metadata", "Second feature.")
        ]);

        Assert.Equal(["layer", "Layer"], report.Rows.Select(row => row.FeatureId));
        Assert.Equal(1, report.Count(ModelFidelityOutcome.Exact));
        Assert.Equal(1, report.Count(ModelFidelityOutcome.Metadata));
    }

    /// <summary>The first excessive lazy row aborts copying and releases the producer without traversing its tail.</summary>
    [Fact]
    public void RowBudgetStopsAndDisposesLazyProducer()
    {
        var produced = 0;
        var disposed = false;

        // <summary>Yields uniquely indexed exact-fidelity rows indefinitely while counting production and recording iterator cleanup.</summary>
        // <returns>The lazy report rows used to exercise the row-count cap.</returns>
        IEnumerable<ModelFidelityRow> Produce()
        {
            try
            {
                while (true)
                {
                    produced++;
                    yield return Row(produced, ModelFidelityOutcome.Exact);
                }
            }
            finally
            {
                disposed = true;
            }
        }

        Assert.Throws<ArgumentException>(() => new ModelFidelityReport(Produce()));
        Assert.Equal(ModelFidelityReport.MaximumRows + 1, produced);
        Assert.True(disposed);
    }

    /// <summary>The aggregate text budget stops small-count reports even when every individual row is valid.</summary>
    [Fact]
    public void TextBudgetStopsAndDisposesLazyProducer()
    {
        var description = new string('x', 8192);
        var produced = 0;
        var disposed = false;

        // <summary>Yields uniquely indexed rows sharing the long captured description while counting production and recording iterator cleanup.</summary>
        // <returns>The lazy rows used to exceed the aggregate text budget before the row-count cap.</returns>
        IEnumerable<ModelFidelityRow> Produce()
        {
            try
            {
                while (true)
                {
                    produced++;
                    yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, produced),
                        "f", ModelFidelityOutcome.Exact, "r", description);
                }
            }
            finally
            {
                disposed = true;
            }
        }

        Assert.Throws<ArgumentException>(() => new ModelFidelityReport(Produce()));
        Assert.Equal(32 * 1024 * 1024 / (description.Length + 2) + 1, produced);
        Assert.True(disposed);
    }

    /// <summary>A pre-canceled report does not enter its producer; mid-copy cancellation promptly disposes it.</summary>
    /// <param name="cancelAfter">Zero cancels before entry; three cancels before yielding the third row.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void CopyCancellationPreservesTokenAndStopsProducer(int cancelAfter)
    {
        using var cancellation = new CancellationTokenSource();
        var produced = 0;
        var disposed = false;

        // <summary>Counts and yields exact-fidelity rows, requesting cancellation at the selected count and recording iterator cleanup.</summary>
        // <returns>The lazy rows used to distinguish pre-entry cancellation from cancellation during copying.</returns>
        IEnumerable<ModelFidelityRow> Produce()
        {
            try
            {
                while (true)
                {
                    produced++;
                    if (produced == cancelAfter)
                    {
                        cancellation.Cancel();
                    }

                    yield return Row(produced, ModelFidelityOutcome.Exact);
                }
            }
            finally
            {
                disposed = true;
            }
        }

        if (cancelAfter == 0)
        {
            cancellation.Cancel();
        }

        var error = Assert.ThrowsAny<OperationCanceledException>(() =>
            new ModelFidelityReport(Produce(), cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(cancelAfter, produced);
        Assert.Equal(cancelAfter != 0, disposed);
    }

    /// <summary>Cancellation from the producer's final completion cannot publish a completed report.</summary>
    [Fact]
    public void ProducerCompletionCancellationPreventsReportPublication()
    {
        using var cancellation = new CancellationTokenSource();
        var disposed = false;

        // <summary>Yields one exact-fidelity row, then cancels as enumeration completes and records cleanup.</summary>
        // <returns>The sequence used to ensure completion-time cancellation prevents report publication.</returns>
        IEnumerable<ModelFidelityRow> Produce()
        {
            try
            {
                yield return Row(0, ModelFidelityOutcome.Exact);
                cancellation.Cancel();
            }
            finally
            {
                disposed = true;
            }
        }

        var error = Assert.ThrowsAny<OperationCanceledException>(() =>
            new ModelFidelityReport(Produce(), cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.True(disposed);
    }

    /// <summary>Creates a small uniquely indexed feature with explicit retained or pending reasoning.</summary>
    /// <param name="index">The exact target node index.</param>
    /// <param name="outcome">The established outcome or pending state.</param>
    /// <param name="bounds">Any applicable measured evidence.</param>
    /// <returns>A valid small fixture row.</returns>
    private static ModelFidelityRow Row(int index, ModelFidelityOutcome? outcome, ModelFidelityBounds? bounds = null)
    {
        return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index), "appearance", outcome, "fixture",
            outcome is null ? "Awaiting measured evidence." : "Measured fixture handling.", bounds);
    }
}
