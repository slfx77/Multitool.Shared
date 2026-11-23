namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Registers executable writers explicitly and checks their returned plans against the analyzed input.</summary>
public sealed class ModelWriterRegistry
{
    /// <summary>The inclusive maximum number of explicitly registered writers.</summary>
    public const int MaximumWriters = 256;

    private readonly Dictionary<string, IModelWriter> _byFormat = new(StringComparer.Ordinal);

    /// <summary>Snapshots a bounded writer set, rejecting duplicate or malformed invariant format IDs.</summary>
    /// <param name="writers">The application's implemented writer instances.</param>
    /// <exception cref="ArgumentException">A writer is null, duplicated, invalid or exceeds the 256-writer limit.</exception>
    public ModelWriterRegistry(IEnumerable<IModelWriter> writers)
    {
        ArgumentNullException.ThrowIfNull(writers);
        var copy = new List<IModelWriter>();
        foreach (var writer in writers)
        {
            if (writer is null || copy.Count == MaximumWriters)
            {
                throw new ArgumentException("Writer registrations must be non-null and bounded.", nameof(writers));
            }

            var format = writer.Format;
            ValidateFormat(format);
            if (!_byFormat.TryAdd(format, writer))
            {
                throw new ArgumentException("A model writer format is registered more than once.", nameof(writers));
            }

            copy.Add(writer);
        }

        Writers = copy.AsReadOnly();
    }

    /// <summary>The owned registration order, containing only implemented writers.</summary>
    public IReadOnlyList<IModelWriter> Writers { get; }

    /// <summary>Returns the exact registered writer without aliases, case folding or fallback.</summary>
    /// <param name="format">The invariant writer ID.</param>
    /// <returns>The corresponding implementation.</returns>
    /// <exception cref="NotSupportedException">No writer is registered for the requested format.</exception>
    /// <exception cref="InvalidDataException">A registered implementation changed its format identity.</exception>
    public IModelWriter GetRequired(string format)
    {
        ArgumentNullException.ThrowIfNull(format);
        if (!_byFormat.TryGetValue(format, out var writer))
        {
            throw new NotSupportedException($"No model writer is registered for '{format}'.");
        }

        if (!StringComparer.Ordinal.Equals(writer.Format, format))
        {
            throw new InvalidDataException("A registered model writer changed its format identity.");
        }

        return writer;
    }

    /// <summary>Runs dependency discovery through the selected implementation and verifies its format identity.</summary>
    /// <param name="options">The immutable common options and writer-specific bag.</param>
    /// <param name="cancellationToken">Cancels discovery.</param>
    /// <returns>The selected writer's retained environment.</returns>
    /// <exception cref="InvalidDataException">The writer returns a different or missing environment.</exception>
    public async ValueTask<ModelWriterEnvironment> PreflightAsync(ModelConvertOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        var environment = await GetRequired(options.Format).PreflightAsync(options.WriterOptions, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (environment is null || !StringComparer.Ordinal.Equals(environment.Format, options.Format))
        {
            throw new InvalidDataException("The writer returned an environment for a different format.");
        }

        return environment;
    }

    /// <summary>Runs pure admission and rejects a plan bound to different document, environment or options objects.</summary>
    /// <param name="document">The exact source document retained by the operation.</param>
    /// <param name="environment">The selected writer's preflight result.</param>
    /// <param name="options">The exact immutable options supplied to admission.</param>
    /// <param name="cancellationToken">Cancels feature traversal.</param>
    /// <returns>The verified source-bound plan.</returns>
    /// <exception cref="ArgumentException">The options and environment select different formats.</exception>
    /// <exception cref="InvalidDataException">The returned plan substitutes analyzed input or environment.</exception>
    public ModelWritePlan Plan(ModelDocument document, ModelWriterEnvironment environment,
        ModelConvertOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(options);
        if (!StringComparer.Ordinal.Equals(environment.Format, options.Format))
        {
            throw new ArgumentException("The environment selects a different model writer.", nameof(environment));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var plan = GetRequired(options.Format).Plan(document, environment, options, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (plan is null || !ReferenceEquals(plan.Document, document) ||
            !ReferenceEquals(plan.Environment, environment) || !ReferenceEquals(plan.Options, options))
        {
            throw new InvalidDataException(
                "The writer plan does not retain its exact analyzed document, environment and options.");
        }

        return plan;
    }

    /// <summary>Resolves planned fidelity through an explicitly capable writer without writing an output.</summary>
    /// <param name="plan">The exact document, environment and immutable options retained by writer admission.</param>
    /// <param name="cancellationToken">Cancels preparation, assessment or returned-report validation.</param>
    /// <returns>The complete resolved report with every planned feature identity preserved.</returns>
    /// <exception cref="ArgumentException">The plan's environment and options select different formats.</exception>
    /// <exception cref="NotSupportedException">The selected writer is absent or does not implement fidelity resolution.</exception>
    /// <exception cref="InvalidDataException">The writer returns no report, leaves pending work or changes the feature census.</exception>
    /// <remarks>
    ///     Resolution may decode pixels but must finish its work before returning. Unlike committed output,
    ///     a report has no publication boundary that supersedes caller cancellation.
    /// </remarks>
    public ModelFidelityReport ResolveFidelity(ModelWritePlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!StringComparer.Ordinal.Equals(plan.Environment.Format, plan.Options.Format))
        {
            throw new ArgumentException("The environment selects a different model writer.", nameof(plan));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (GetRequired(plan.Options.Format) is not IModelFidelityResolver resolver)
        {
            throw new NotSupportedException(
                $"The model writer '{plan.Options.Format}' does not support fidelity resolution.");
        }

        var report = resolver.ResolveFidelity(plan, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (report is null || report.PendingCount != 0)
        {
            throw new InvalidDataException("The model writer returned no complete resolved fidelity report.");
        }

        ValidateFeatureIdentities(plan.Fidelity, report, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return report;
    }

    /// <summary>Executes the registered writer and verifies destination and complete feature-report correspondence.</summary>
    /// <param name="request">The retained source-bound plan, absolute destination and optional progress sink.</param>
    /// <param name="cancellationToken">Cancels writer work before publication; a committed result wins later cancellation.</param>
    /// <returns>The writer's committed or skipped result with every planned feature still accounted for.</returns>
    /// <exception cref="InvalidDataException">The writer substitutes the destination or loses/adds feature identities.</exception>
    /// <remarks>
    ///     The writer owns its commit boundary. Do not check cancellation after it returns: output already
    ///     published successfully remains Converted when cancellation races with completion.
    /// </remarks>
    public async Task<ModelWriteResult> WriteAsync(ModelWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        var result = await GetRequired(request.Plan.Options.Format).WriteAsync(request, cancellationToken)
            .ConfigureAwait(false);
        if (result is null || !StringComparer.Ordinal.Equals(result.OutputPath, request.OutputPath))
        {
            throw new InvalidDataException("The model writer returned a result for a different destination.");
        }

        ValidateFeatureIdentities(request.Plan.Fidelity, result.Fidelity, CancellationToken.None);
        return result;
    }

    /// <summary>Checks the complete planned element/feature census independently from classification or row order.</summary>
    /// <param name="planned">The immutable report established by admission.</param>
    /// <param name="resolved">The returned report to validate.</param>
    /// <param name="cancellationToken">Resolution lifetime, or None after a writer's output commit boundary.</param>
    /// <exception cref="InvalidDataException">A planned identity is missing or a new identity appears.</exception>
    private static void ValidateFeatureIdentities(ModelFidelityReport planned, ModelFidelityReport resolved,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (resolved.Rows.Count != planned.Rows.Count)
        {
            throw new InvalidDataException(
                "The model writer's final report does not account for every planned feature.");
        }

        var identities = new HashSet<(SceneElementRef, string)>();
        foreach (var row in planned.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            identities.Add((row.Target, row.FeatureId));
        }

        foreach (var row in resolved.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!identities.Remove((row.Target, row.FeatureId)))
            {
                throw new InvalidDataException("The model writer's final report changes a planned feature identity.");
            }
        }
    }

    /// <summary>Validates a safe invariant format that is also usable as a filename extension.</summary>
    /// <param name="format">The exact lowercase ASCII format ID.</param>
    /// <exception cref="ArgumentException">The ID is empty, longer than 32 characters or contains other characters.</exception>
    internal static void ValidateFormat(string format)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(format);
        if (format.Length > 32 || format[0] is < 'a' or > 'z')
        {
            throw new ArgumentException("A model writer format must start with a lowercase ASCII letter.",
                nameof(format));
        }

        foreach (var value in format)
        {
            if (!(value is >= 'a' and <= 'z' or >= '0' and <= '9'))
            {
                throw new ArgumentException("A model writer format contains an unsupported character.", nameof(format));
            }
        }
    }
}
