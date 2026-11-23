// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact-plan fidelity resolution without dependency discovery, file writing or report substitution.</summary>
public sealed class ModelFidelityResolverTests
{
    /// <summary>Resolution may reorder report rows but preserves exact identities and leaves the pending plan immutable.</summary>
    [Fact]
    public void ResolvesPendingCensusWithoutWritingOrMutatingPlan()
    {
        var writer = new ModelFidelityResolverTestWriter();
        var registry = new ModelWriterRegistry([writer]);
        var plan = Plan(registry);
        ModelFidelityReport? expected = null;
        writer.OnResolve = (actual, token) =>
        {
            Assert.Same(plan, actual);
            Assert.Equal(TestContext.Current.CancellationToken, token);
            expected = new ModelFidelityReport(ModelFidelityResolverTestWriter.Resolved(actual).Rows.Reverse(), token);
            return expected;
        };

        var resolved = registry.ResolveFidelity(plan, TestContext.Current.CancellationToken);

        Assert.Same(expected, resolved);
        Assert.Same(plan, writer.LastPlan);
        Assert.Equal(0, resolved.PendingCount);
        Assert.Equal(1, resolved.Count(ModelFidelityOutcome.Exact));
        Assert.Equal(1, resolved.Count(ModelFidelityOutcome.Metadata));
        Assert.Same(writer.PlannedFidelity, plan.Fidelity);
        Assert.Equal(1, plan.Fidelity.PendingCount);
        Assert.Equal(1, writer.ResolveCalls);
        Assert.Equal(0, writer.Inner.PreflightCalls);
        Assert.Equal(1, writer.Inner.PlanCalls);
        Assert.Equal(0, writer.Inner.WriteCalls);
    }

    /// <summary>A nonresolving writer remains usable for planning but cannot pretend its pending report is resolved.</summary>
    [Fact]
    public void RejectsMissingResolverCapabilityAndNullPlan()
    {
        var writer = new ModelWriterContractTestWriter();
        var registry = new ModelWriterRegistry([writer]);
        var plan = Plan(registry);
        Assert.Throws<NotSupportedException>(() =>
            registry.ResolveFidelity(plan, TestContext.Current.CancellationToken));
        Assert.Throws<NotSupportedException>(() =>
            new ModelWriterRegistry([]).ResolveFidelity(plan, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() =>
            registry.ResolveFidelity(null!, TestContext.Current.CancellationToken));
        Assert.Equal(0, writer.WriteCalls);
    }

    /// <summary>Null, pending, missing, added and changed feature identities cannot claim completed analysis.</summary>
    /// <param name="fault">The invalid resolver response to exercise.</param>
    [Theory]
    [InlineData("null")]
    [InlineData("pending")]
    [InlineData("missing")]
    [InlineData("added")]
    [InlineData("feature")]
    [InlineData("target")]
    public void RejectsMalformedResolverReports(string fault)
    {
        var writer = new ModelFidelityResolverTestWriter
        {
            OnResolve = (plan, token) =>
            {
                if (fault == "null")
                {
                    return null!;
                }

                if (fault == "pending")
                {
                    return plan.Fidelity;
                }

                var rows = ModelFidelityResolverTestWriter.Resolved(plan).Rows.ToList();
                if (fault == "missing")
                {
                    rows.RemoveAt(0);
                }
                else if (fault == "added")
                {
                    rows.Add(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "fixture/extra",
                        ModelFidelityOutcome.Exact, "extra", "An unplanned feature."));
                }
                else
                {
                    rows[0] = new ModelFidelityRow(
                        fault == "target" ? new SceneElementRef(SceneElementKind.Scene, 0) : rows[0].Target,
                        fault == "feature" ? "fixture/changed" : rows[0].FeatureId,
                        ModelFidelityOutcome.Exact, "changed", "A substituted planned identity.");
                }

                return new ModelFidelityReport(rows, token);
            }
        };
        var registry = new ModelWriterRegistry([writer]);
        var plan = Plan(registry);
        Assert.Throws<InvalidDataException>(() =>
            registry.ResolveFidelity(plan, TestContext.Current.CancellationToken));
        Assert.Equal(1, writer.ResolveCalls);
        Assert.Equal(0, writer.Inner.WriteCalls);
        Assert.Equal(1, plan.Fidelity.PendingCount);
    }

    /// <summary>
    ///     Cancellation before dispatch invokes no resolver, while cancellation inside it rejects its otherwise valid
    ///     result.
    /// </summary>
    /// <param name="before">Whether cancellation is already requested when registry dispatch begins.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationIsObservedBeforeAndAfterResolver(bool before)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var writer = new ModelFidelityResolverTestWriter
        {
            OnResolve = (plan, _) =>
            {
                var report = ModelFidelityResolverTestWriter.Resolved(plan);
                cancellation.Cancel();
                return report;
            }
        };
        var registry = new ModelWriterRegistry([writer]);
        var plan = Plan(registry);
        if (before)
        {
            cancellation.Cancel();
        }

        var error = Assert.ThrowsAny<OperationCanceledException>(() =>
            registry.ResolveFidelity(plan, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(before ? 0 : 1, writer.ResolveCalls);
        Assert.Equal(0, writer.Inner.WriteCalls);
    }

    /// <summary>Resolution retains exact registered format identity instead of dispatching a mutated writer under its old key.</summary>
    [Fact]
    public void ChangedWriterIdentityRejectsBeforeResolution()
    {
        var writer = new ModelFidelityResolverTestWriter();
        var registry = new ModelWriterRegistry([writer]);
        var plan = Plan(registry);
        writer.Inner.Format = "blend";
        Assert.Throws<InvalidDataException>(() =>
            registry.ResolveFidelity(plan, TestContext.Current.CancellationToken));
        Assert.Equal(0, writer.ResolveCalls);
        Assert.Equal(0, writer.Inner.WriteCalls);
    }

    /// <summary>Builds a tiny source-bound plan with one scene so both fixture fidelity target kinds are valid.</summary>
    /// <param name="registry">Registry containing the fixture's glb writer.</param>
    /// <returns>The actual registry-checked plan.</returns>
    private static ModelWritePlan Plan(ModelWriterRegistry registry)
    {
        return registry.Plan(
            new ModelDocument("fixture.model", "fixture", [new SceneDefinition("root", [])], [], []),
            new ModelWriterContractTestEnvironment(), new ModelConvertOptions(), TestContext.Current.CancellationToken);
    }
}
