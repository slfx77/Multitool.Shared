using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises production plan identity guards without lowering or copying the document.</summary>
internal sealed class ModelWriterContractTestPlan : ModelWritePlan
{
    /// <summary>Retains the supplied identity tuple and optional feature report through the production guards.</summary>
    /// <param name="document">The exact document.</param>
    /// <param name="environment">The preflight environment.</param>
    /// <param name="options">The admitted options.</param>
    /// <param name="fidelity">The planned feature report.</param>
    /// <param name="cancellationToken">Cancels production target validation.</param>
    internal ModelWriterContractTestPlan(ModelDocument document, ModelWriterEnvironment environment,
        ModelConvertOptions options,
        ModelFidelityReport? fidelity = null, CancellationToken cancellationToken = default)
        : base(document, environment, options, fidelity ?? new ModelFidelityReport([]), cancellationToken)
    {
    }
}
