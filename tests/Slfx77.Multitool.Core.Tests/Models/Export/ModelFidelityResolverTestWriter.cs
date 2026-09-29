// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Observes evidence resolution separately from ordinary writer planning and output publication.</summary>
internal sealed class ModelFidelityResolverTestWriter : IModelWriter, IModelFidelityResolver
{
    /// <summary>Creates a writer with one pending feature and one already classified feature.</summary>
    /// <param name="format">Exact registry identity.</param>
    internal ModelFidelityResolverTestWriter(string format = "glb")
    {
        Inner = new ModelWriterContractTestWriter(format);
        PlannedFidelity = new ModelFidelityReport(
        [
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "fixture/decoded-evidence", null,
                "pending.fixture", "The fixture requires resolution."),
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Scene, 0), "fixture/native",
                ModelFidelityOutcome.Metadata, "native.fixture",
                "The fixture retains nonvisual native state as metadata.")
        ]);
        Inner.OnPlan = (document, environment, options, token) =>
            new ModelWriterContractTestPlan(document, environment, options, PlannedFidelity, token);
    }

    /// <summary>Ordinary writer call counters and configurable responses, independent of resolution.</summary>
    internal ModelWriterContractTestWriter Inner { get; }

    /// <summary>The immutable report returned by planning before expensive evidence is resolved.</summary>
    internal ModelFidelityReport PlannedFidelity { get; }

    /// <summary>Number of direct resolution dispatches.</summary>
    internal int ResolveCalls { get; private set; }

    /// <summary>The exact source-bound plan passed to the last resolution.</summary>
    internal ModelWritePlan? LastPlan { get; private set; }

    /// <summary>Optional callback injecting evidence, failure or cancellation without writing a file.</summary>
    internal Func<ModelWritePlan, CancellationToken, ModelFidelityReport>? OnResolve { get; set; }

    /// <summary>Records resolution and returns a complete report without creating output.</summary>
    /// <param name="plan">Exact admitted source and writer identities.</param>
    /// <param name="cancellationToken">Caller cancellation, deliberately passed through to permit registry boundary tests.</param>
    /// <returns>The configured response or the same census with pending rows resolved.</returns>
    public ModelFidelityReport ResolveFidelity(ModelWritePlan plan, CancellationToken cancellationToken = default)
    {
        ResolveCalls++;
        LastPlan = plan;
        return OnResolve is null ? Resolved(plan) : OnResolve(plan, cancellationToken);
    }

    /// <summary>The exact format identity delegated to the existing writer fixture.</summary>
    public string Format => Inner.Format;

    /// <summary>Delegates dependency discovery without resolving or publishing.</summary>
    /// <param name="options">Writer options.</param>
    /// <param name="cancellationToken">Caller cancellation.</param>
    /// <returns>The configured writer environment.</returns>
    public ValueTask<ModelWriterEnvironment> PreflightAsync(IReadOnlyDictionary<string, string> options,
        CancellationToken cancellationToken = default)
    {
        return Inner.PreflightAsync(options, cancellationToken);
    }

    /// <summary>Delegates admission while retaining the configured pending evidence report.</summary>
    /// <param name="document">Exact owned model.</param>
    /// <param name="environment">Exact preflight result.</param>
    /// <param name="options">Exact conversion options.</param>
    /// <param name="cancellationToken">Caller cancellation.</param>
    /// <returns>The source-bound writer plan.</returns>
    public ModelWritePlan Plan(ModelDocument document, ModelWriterEnvironment environment, ModelConvertOptions options,
        CancellationToken cancellationToken = default)
    {
        return Inner.Plan(document, environment, options, cancellationToken);
    }

    /// <summary>Delegates the observable write path so tests detect any accidental output publication.</summary>
    /// <param name="request">Admitted output request.</param>
    /// <param name="cancellationToken">Caller cancellation.</param>
    /// <returns>The existing fixture's output result.</returns>
    public Task<ModelWriteResult> WriteAsync(ModelWriteRequest request, CancellationToken cancellationToken = default)
    {
        return Inner.WriteAsync(request, cancellationToken);
    }

    /// <summary>Resolves only pending outcomes while retaining every original target and feature identity.</summary>
    /// <param name="plan">Source-bound planned census.</param>
    /// <returns>An independently owned completed report.</returns>
    internal static ModelFidelityReport Resolved(ModelWritePlan plan)
    {
        return new ModelFidelityReport(plan.Fidelity.Rows.Select(row =>
            new ModelFidelityRow(row.Target, row.FeatureId, row.Outcome ?? ModelFidelityOutcome.Exact,
                "resolved.fixture", "The fixture has resolved this feature.", row.Bounds)));
    }
}
