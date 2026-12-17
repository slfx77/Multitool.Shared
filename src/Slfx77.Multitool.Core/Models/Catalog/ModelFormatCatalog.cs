// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Catalog;

/// <summary>Owns an immutable registry-backed catalog without retaining readers, writers or external resources.</summary>
public sealed class ModelFormatCatalog
{
    /// <summary>
    ///     The inclusive aggregate UTF-16 text payload budget, counting two bytes per character and each displayed
    ///     occurrence.
    /// </summary>
    public const long MaximumRetainedTextBytes = 8L * 1024 * 1024;

    /// <summary>Freezes exclusively owned entry lists after identity and aggregate checks finish.</summary>
    /// <param name="readers">Captured readers in exact registration order.</param>
    /// <param name="writers">Captured writers in exact registration order.</param>
    private ModelFormatCatalog(List<ModelSourceFormatCatalogEntry> readers, List<ModelWriterFormatCatalogEntry> writers)
    {
        Readers = readers.AsReadOnly();
        Writers = writers.AsReadOnly();
    }

    /// <summary>All registered source formats, including explicit missing metadata.</summary>
    public IReadOnlyList<ModelSourceFormatCatalogEntry> Readers { get; }

    /// <summary>All registered writers, including explicit missing metadata.</summary>
    public IReadOnlyList<ModelWriterFormatCatalogEntry> Writers { get; }

    /// <summary>Captures declared metadata and capabilities without reading inputs or invoking operational methods.</summary>
    /// <param name="readers">The application's existing source registry.</param>
    /// <param name="writers">The application's existing writer registry.</param>
    /// <param name="cancellationToken">Cancels between registrations and while counting bounded metadata.</param>
    /// <returns>An implementation-independent catalog preserving the original registration order.</returns>
    /// <exception cref="ArgumentNullException">A registry is null.</exception>
    /// <exception cref="InvalidDataException">
    ///     A registration changed identity, a provider returned null, or aggregate text
    ///     exceeds eight MiB.
    /// </exception>
    /// <exception cref="OperationCanceledException">Capture was canceled before publication.</exception>
    /// <remarks>
    ///     Optional metadata absence does not remove a registration. Provider metadata is already immutable
    ///     and bounded; references are retained without copying strings or calling Probe, Read, Preflight, Plan or Write.
    /// </remarks>
    public static ModelFormatCatalog Capture(ModelSourceRegistry readers, ModelWriterRegistry writers,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(readers);
        ArgumentNullException.ThrowIfNull(writers);
        cancellationToken.ThrowIfCancellationRequested();
        var sourceRows = new List<ModelSourceFormatCatalogEntry>();
        var writerRows = new List<ModelWriterFormatCatalogEntry>();
        long textBytes = 0;
        foreach (var registration in readers.Registrations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ValidateReaderIdentity(registration);
            var reader = registration.Reader;
            var metadata = reader is IModelSourceFormatMetadataProvider provider
                ? provider.FormatMetadata ??
                  throw new InvalidDataException("A registered model reader returned null format metadata.")
                : null;
            var supportsInspection = reader.SupportsInspectionWithoutPixelDecoding;
            ValidateReaderIdentity(registration);
            AddText(registration.FormatId, ref textBytes);
            if (metadata is not null)
            {
                AddText(metadata.DisplayName, ref textBytes);
                AddText(metadata.UnitPolicy, ref textBytes);
                AddText(metadata.DefaultUnits.Evidence, ref textBytes);
                foreach (var variant in metadata.SupportedVariants)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    AddText(variant, ref textBytes);
                }

                AddRules(metadata.AdmissionRules, ref textBytes, cancellationToken);
            }

            sourceRows.Add(new ModelSourceFormatCatalogEntry(registration.FormatId, supportsInspection, metadata));
        }

        foreach (var writer in writers.Writers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var format = writer.Format;
            ValidateWriterIdentity(writers, writer, format);
            var metadata = writer is IModelWriterFormatMetadataProvider provider
                ? provider.FormatMetadata ??
                  throw new InvalidDataException("A registered model writer returned null format metadata.")
                : null;
            var resolvesFidelity = writer is IModelFidelityResolver;
            ValidateWriterIdentity(writers, writer, format);
            AddText(format, ref textBytes);
            if (metadata is not null)
            {
                AddText(metadata.DisplayName, ref textBytes);
                AddRules(metadata.AdmissionRules, ref textBytes, cancellationToken);
            }

            writerRows.Add(new ModelWriterFormatCatalogEntry(format, resolvesFidelity, metadata));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelFormatCatalog(sourceRows, writerRows);
    }

    /// <summary>Rejects live source identities that differ from the registry's immutable original registration.</summary>
    /// <param name="registration">The registry-owned reader and original identity pair.</param>
    /// <exception cref="InvalidDataException">The reader changed its identity.</exception>
    private static void ValidateReaderIdentity(ModelSourceRegistration registration)
    {
        if (!StringComparer.Ordinal.Equals(registration.Reader.FormatId, registration.FormatId))
        {
            throw new InvalidDataException("A registered model reader changed its format identity.");
        }
    }

    /// <summary>Uses the registry's original mapping to reject changed, unregistered or substituted writer identities.</summary>
    /// <param name="registry">The original writer registry.</param>
    /// <param name="writer">The current registered instance.</param>
    /// <param name="format">The identity captured before reading optional metadata.</param>
    /// <exception cref="InvalidDataException">The writer no longer corresponds to its original registration.</exception>
    private static void ValidateWriterIdentity(ModelWriterRegistry registry, IModelWriter writer, string format)
    {
        if (format is null || !StringComparer.Ordinal.Equals(writer.Format, format))
        {
            throw new InvalidDataException("A registered model writer changed its format identity.");
        }

        try
        {
            if (!ReferenceEquals(registry.GetRequired(format), writer))
            {
                throw new InvalidDataException(
                    "A model writer's format identifies a different registered implementation.");
            }
        }
        catch (NotSupportedException error)
        {
            throw new InvalidDataException("A registered model writer changed its format identity.", error);
        }
    }

    /// <summary>Accounts for every displayed rule occurrence, even when immutable descriptors are shared.</summary>
    /// <param name="rules">The already bounded static table.</param>
    /// <param name="textBytes">Current aggregate UTF-16 payload bytes.</param>
    /// <param name="cancellationToken">Cancels between rules.</param>
    /// <exception cref="InvalidDataException">The aggregate text budget is exceeded.</exception>
    private static void AddRules(IReadOnlyList<ModelStaticAdmissionRule> rules, ref long textBytes,
        CancellationToken cancellationToken)
    {
        foreach (var rule in rules)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AddText(rule.Id, ref textBytes);
            AddText(rule.Condition, ref textBytes);
            AddText(rule.Handling, ref textBytes);
        }
    }

    /// <summary>Checks the inclusive text payload budget before retaining one more displayed field.</summary>
    /// <param name="text">The exact field, or null for absent optional evidence.</param>
    /// <param name="textBytes">Aggregate bytes, updated only if the field fits.</param>
    /// <exception cref="InvalidDataException">The catalog would exceed its eight-MiB UTF-16 payload budget.</exception>
    private static void AddText(string? text, ref long textBytes)
    {
        var bytes = 2L * (text?.Length ?? 0);
        if (bytes > MaximumRetainedTextBytes - textBytes)
        {
            throw new InvalidDataException("The model format catalog exceeds its 8 MiB retained text budget.");
        }

        textBytes += bytes;
    }
}
