namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>An immutable, explicitly composed reader registry with bounded, content-only recognition.</summary>
public sealed class ModelSourceRegistry
{
    /// <summary>The inclusive maximum registered readers; lazy registrations cannot allocate without bound.</summary>
    public const int MaximumReaders = 256;

    private readonly Dictionary<string, IModelSourceReader> _byFormat = new(StringComparer.Ordinal);

    /// <summary>Snapshots registrations, rejecting duplicate exact format IDs instead of overriding a reader.</summary>
    /// <param name="readers">Application-composed readers in explicit diagnostic order; no discovery occurs.</param>
    /// <param name="cancellationToken">Cancels between registrations and preserves the original cancellation token.</param>
    /// <exception cref="ArgumentException">A reader is null, has an invalid ID, duplicates an ID or exceeds the limit.</exception>
    public ModelSourceRegistry(IEnumerable<IModelSourceReader> readers, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(readers);
        cancellationToken.ThrowIfCancellationRequested();
        var registrations = new List<ModelSourceRegistration>();
        foreach (var reader in readers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (registrations.Count == MaximumReaders)
            {
                throw new ArgumentOutOfRangeException(nameof(readers), "The reader registration budget was exceeded.");
            }

            if (reader is null)
            {
                throw new ArgumentException("A reader registration cannot be null.", nameof(readers));
            }

            var formatId = reader.FormatId;
            ModelSourceGuard.FormatId(formatId);
            if (!_byFormat.TryAdd(formatId, reader))
            {
                throw new ArgumentException($"The format ID '{formatId}' is already registered.", nameof(readers));
            }

            registrations.Add(new ModelSourceRegistration(formatId, reader));
        }

        cancellationToken.ThrowIfCancellationRequested();
        Registrations = registrations.AsReadOnly();
    }

    /// <summary>The immutable registration snapshot; original list and reader ID mutation cannot rewrite it.</summary>
    public IReadOnlyList<ModelSourceRegistration> Registrations { get; }

    /// <summary>Looks up an explicitly named registered format using exact ordinal identity.</summary>
    /// <param name="formatId">The original registered format ID, with no alias or extension inference.</param>
    /// <returns>The application-owned registered reader.</returns>
    /// <exception cref="KeyNotFoundException">The exact identifier was not registered.</exception>
    public IModelSourceReader GetReader(string formatId)
    {
        ArgumentNullException.ThrowIfNull(formatId);
        return _byFormat[formatId];
    }

    /// <summary>Asks every reader to examine one bounded prefix and retains every recognized result.</summary>
    /// <param name="candidate">Owned bytes and metadata with no way to reopen a source.</param>
    /// <param name="cancellationToken">Cancels before and after each synchronous content probe.</param>
    /// <returns>An immutable supported, unsupported, non-model or ambiguous selection.</returns>
    /// <exception cref="InvalidDataException">A reader returns null or claims evidence outside actual available bytes.</exception>
    /// <exception cref="OperationCanceledException">The original caller token is canceled.</exception>
    /// <remarks>
    ///     Any two recognized results are ambiguous even when their confidence or supported status differs.
    ///     Reader exceptions propagate; they never become non-model input or a silent fallback to another reader.
    /// </remarks>
    public ModelSourceSelection Probe(ModelSourceCandidate candidate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        cancellationToken.ThrowIfCancellationRequested();
        var matches = new List<ModelSourceMatch>();
        foreach (var registration in Registrations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = registration.Reader.Probe(candidate);
            cancellationToken.ThrowIfCancellationRequested();
            if (result is null)
            {
                throw new InvalidDataException($"Reader '{registration.FormatId}' returned no probe result.");
            }

            if (result.Evidence is { } evidence &&
                (long)evidence.ByteOffset + evidence.ByteLength > candidate.ContentLength)
            {
                throw new InvalidDataException(
                    $"Reader '{registration.FormatId}' claimed unavailable content evidence.");
            }

            if (result.Kind != ModelProbeKind.NotAModel)
            {
                matches.Add(new ModelSourceMatch(registration, result));
            }
        }

        return new ModelSourceSelection(matches);
    }
}
