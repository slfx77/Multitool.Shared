using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Observes registry dispatch and permits deliberately invalid adapter responses.</summary>
internal sealed class ModelWriterContractTestWriter : IModelWriter
{
    /// <summary>Creates an independently observable implemented writer.</summary>
    /// <param name="format">The fixture's exact registered ID.</param>
    internal ModelWriterContractTestWriter(string format = "glb")
    {
        Format = format;
    }

    /// <summary>The number of dependency-discovery calls.</summary>
    internal int PreflightCalls { get; private set; }

    /// <summary>The number of pure admission calls.</summary>
    internal int PlanCalls { get; private set; }

    /// <summary>The number of write calls, without creating real output files.</summary>
    internal int WriteCalls { get; private set; }

    /// <summary>The exact last dispatched write request.</summary>
    internal ModelWriteRequest? LastWriteRequest { get; private set; }

    /// <summary>An optional dependency-discovery response or failure.</summary>
    internal Func<IReadOnlyDictionary<string, string>, CancellationToken, ValueTask<ModelWriterEnvironment>>?
        OnPreflight { get; set; }

    /// <summary>An optional plan response that can deliberately substitute analyzed objects.</summary>
    internal Func<ModelDocument, ModelWriterEnvironment, ModelConvertOptions, CancellationToken, ModelWritePlan>? OnPlan
    {
        get;
        set;
    }

    /// <summary>An optional write response or failure.</summary>
    internal Func<ModelWriteRequest, CancellationToken, Task<ModelWriteResult>>? OnWrite { get; set; }

    /// <summary>The fixture's registered format.</summary>
    public string Format { get; internal set; }

    /// <summary>Records discovery without invoking admission or writing.</summary>
    /// <param name="options">Borrowed immutable options.</param>
    /// <param name="cancellationToken">The original caller token.</param>
    /// <returns>The configured response or a fresh environment.</returns>
    public ValueTask<ModelWriterEnvironment> PreflightAsync(IReadOnlyDictionary<string, string> options,
        CancellationToken cancellationToken = default)
    {
        PreflightCalls++;
        return OnPreflight is null
            ? new ValueTask<ModelWriterEnvironment>(new ModelWriterContractTestEnvironment(Format, options))
            : OnPreflight(options, cancellationToken);
    }

    /// <summary>Records pure admission and returns the configured identity tuple.</summary>
    /// <param name="document">The source snapshot.</param>
    /// <param name="environment">The exact environment.</param>
    /// <param name="options">The analyzed options.</param>
    /// <param name="cancellationToken">The original caller token.</param>
    /// <returns>A fixture plan without decoded data or external resources.</returns>
    public ModelWritePlan Plan(ModelDocument document, ModelWriterEnvironment environment, ModelConvertOptions options,
        CancellationToken cancellationToken = default)
    {
        PlanCalls++;
        return OnPlan is null
            ? new ModelWriterContractTestPlan(document, environment, options)
            : OnPlan(document, environment, options, cancellationToken);
    }

    /// <summary>Records write dispatch without touching the filesystem.</summary>
    /// <param name="request">The admitted request.</param>
    /// <param name="cancellationToken">The original caller token.</param>
    /// <returns>The configured response or a synthetic explicit skip.</returns>
    public Task<ModelWriteResult> WriteAsync(ModelWriteRequest request, CancellationToken cancellationToken = default)
    {
        WriteCalls++;
        LastWriteRequest = request;
        return OnWrite is null
            ? Task.FromResult(new ModelWriteResult(ModelItemOutcome.Skipped,
                request.OutputPath, 0, request.Plan.Fidelity, "Synthetic fixture skip."))
            : OnWrite(request, cancellationToken);
    }
}
