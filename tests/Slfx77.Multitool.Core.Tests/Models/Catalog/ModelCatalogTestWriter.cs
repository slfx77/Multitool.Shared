// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Catalog;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exposes static writer metadata and fidelity capability while observing forbidden processing calls.</summary>
internal sealed class ModelCatalogTestWriter : IModelWriter, IModelWriterFormatMetadataProvider, IModelFidelityResolver
{
    /// <summary>Creates independent writer counters and immutable descriptive metadata.</summary>
    /// <param name="format">Exact registered writer identity.</param>
    /// <param name="metadata">Optional replacement metadata.</param>
    internal ModelCatalogTestWriter(string format = "glb", ModelWriterFormatMetadata? metadata = null)
    {
        Inner = new ModelWriterContractTestWriter(format);
        Metadata = metadata ?? new ModelWriterFormatMetadata("Fixture writer",
        [
            new ModelStaticAdmissionRule("fixture/output", "The source can be represented.",
                "Preserve the admitted features.")
        ]);
    }

    /// <summary>Observable preflight, admission and publication counters.</summary>
    internal ModelWriterContractTestWriter Inner { get; }

    /// <summary>Descriptive metadata returned unless a callback overrides it.</summary>
    internal ModelWriterFormatMetadata Metadata { get; set; }

    /// <summary>Optional callback introducing missing metadata, cancellation or identity mutation.</summary>
    internal Func<ModelWriterFormatMetadata>? OnMetadata { get; set; }

    /// <summary>Number of metadata property observations.</summary>
    internal int MetadataCalls { get; private set; }

    /// <summary>Number of resolution calls, which static capture must leave at zero.</summary>
    internal int ResolveCalls { get; private set; }

    /// <summary>Exact identity; the inner fixture permits deliberate mutation after registration.</summary>
    public string Format => Inner.Format;

    /// <summary>Returns descriptive metadata without dependency discovery or fidelity assessment.</summary>
    public ModelWriterFormatMetadata FormatMetadata
    {
        get
        {
            MetadataCalls++;
            return OnMetadata is null ? Metadata : OnMetadata();
        }
    }

    /// <summary>Detects accidental expensive fidelity resolution during static listing.</summary>
    /// <param name="plan">Unexpected source-bound plan.</param>
    /// <param name="cancellationToken">Unexpected resolution cancellation token.</param>
    /// <returns>No result; static catalog capture cannot resolve feature evidence.</returns>
    /// <exception cref="InvalidOperationException">Resolution is forbidden in this fixture.</exception>
    public ModelFidelityReport ResolveFidelity(ModelWritePlan plan, CancellationToken cancellationToken = default)
    {
        ResolveCalls++;
        throw new InvalidOperationException("Static catalog capture must not resolve model fidelity.");
    }

    /// <summary>Delegates observable dependency discovery so catalog tests detect accidental preflight.</summary>
    /// <param name="options">Writer options.</param>
    /// <param name="cancellationToken">Caller cancellation.</param>
    /// <returns>The existing fixture environment.</returns>
    public ValueTask<ModelWriterEnvironment> PreflightAsync(IReadOnlyDictionary<string, string> options,
        CancellationToken cancellationToken = default)
    {
        return Inner.PreflightAsync(options, cancellationToken);
    }

    /// <summary>Delegates observable admission so catalog tests detect accidental planning.</summary>
    /// <param name="document">The source model.</param>
    /// <param name="environment">Preflight environment.</param>
    /// <param name="options">Writer options.</param>
    /// <param name="cancellationToken">Caller cancellation.</param>
    /// <returns>The existing fixture plan.</returns>
    public ModelWritePlan Plan(ModelDocument document, ModelWriterEnvironment environment, ModelConvertOptions options,
        CancellationToken cancellationToken = default)
    {
        return Inner.Plan(document, environment, options, cancellationToken);
    }

    /// <summary>Delegates observable output dispatch so catalog tests detect accidental writing.</summary>
    /// <param name="request">The output request.</param>
    /// <param name="cancellationToken">Caller cancellation.</param>
    /// <returns>The existing fixture result.</returns>
    public Task<ModelWriteResult> WriteAsync(ModelWriteRequest request, CancellationToken cancellationToken = default)
    {
        return Inner.WriteAsync(request, cancellationToken);
    }
}
