using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>One thumbnail result with owned pixels and an immutable, bounded diagnostic transcript.</summary>
/// <remarks>
///     Diagnostic resource expressions stay untranslated until presentation. Producers must not mutate image pixels.
///     A result without artwork is a failure unless it carries media metadata or the producer declined it through
///     <see cref="Declined" />.
/// </remarks>
public sealed class ThumbnailContent
{
    /// <summary>The maximum diagnostic messages admitted for one thumbnail.</summary>
    public const int MaximumDiagnostics = 4096;

    /// <summary>The maximum retained UTF-16 code units across all diagnostic expressions.</summary>
    public const int MaximumDiagnosticCharacters = 32 * 1024;

    /// <summary>The maximum expression nodes across all diagnostic messages, including repeated occurrences.</summary>
    public const int MaximumDiagnosticTextNodes = 4096;

    /// <summary>Snapshots diagnostic references and validates their aggregate bounds without translating messages.</summary>
    /// <param name="image">The fitted RGBA image, or null for an unsupported result that can still explain its limitations.</param>
    /// <param name="diagnostics">Immutable raw or localized messages, in their display order; null means no messages.</param>
    /// <exception cref="ArgumentException">The messages contain null or exceed the count, retained-text, or expression bounds.</exception>
    /// <param name="mediaMetadata">Optional inspected media metadata; a result without artwork can still be successful.</param>
    public ThumbnailContent(DecodedImage? image, IEnumerable<DocumentText>? diagnostics = null,
        MediaFileMetadata? mediaMetadata = null)
        : this(image, diagnostics, mediaMetadata, null)
    {
    }

    /// <summary>Snapshots one result, counting a decline reason toward the same aggregate message bounds.</summary>
    /// <param name="image">The fitted RGBA image, or null.</param>
    /// <param name="diagnostics">Immutable messages in display order, or null.</param>
    /// <param name="mediaMetadata">Optional inspected media metadata.</param>
    /// <param name="reason">The producer's reason for declining artwork, or null when it did not decline.</param>
    /// <exception cref="ArgumentException">
    ///     A message is null, or the reason and messages exceed the count, retained-text, or expression bounds.
    /// </exception>
    private ThumbnailContent(DecodedImage? image, IEnumerable<DocumentText>? diagnostics,
        MediaFileMetadata? mediaMetadata, DocumentText? reason)
    {
        Image = image;
        MediaMetadata = mediaMetadata;
        DeclineReason = reason;
        var messages = new List<DocumentText>();
        var characters = reason?.RetainedCharacterCount ?? 0;
        var nodes = reason?.TextNodeCount ?? 0;
        if (characters > MaximumDiagnosticCharacters || nodes > MaximumDiagnosticTextNodes)
        {
            throw new ArgumentException("The thumbnail decline reason exceeds the retained-text or expression limit.",
                nameof(reason));
        }

        if (diagnostics is not null)
        {
            foreach (var message in diagnostics)
            {
                if (message is null || messages.Count == MaximumDiagnostics)
                {
                    throw new ArgumentException("Thumbnail diagnostics contain null or exceed the message limit.",
                        nameof(diagnostics));
                }

                characters += message.RetainedCharacterCount;
                nodes += message.TextNodeCount;
                if (characters > MaximumDiagnosticCharacters || nodes > MaximumDiagnosticTextNodes)
                {
                    throw new ArgumentException("Thumbnail diagnostics exceed the retained-text or expression limit.",
                        nameof(diagnostics));
                }

                messages.Add(message);
            }
        }

        Diagnostics = messages.AsReadOnly();
        // Image-only adapters keep their exact existing pixel-byte charge. The additional conservative
        // bound includes node objects, argument arrays, boxed scalar values, and retained UTF-16 text.
        EstimatedCacheBytes = (image?.Pixels.Length ?? 0L) + 2 * characters +
                              (long)nodes * (128 + DocumentText.MaximumFormatArguments * 32) +
                              (mediaMetadata is null ? 0 : 128);
    }

    /// <summary>Gets the source-owned fitted RGBA image, or null when no artwork was produced.</summary>
    public DecodedImage? Image { get; }

    /// <summary>
    ///     Gets the producer's reason for declining artwork for this source, such as a file above its size ceiling or
    ///     a kind it does not draw, or null when the producer did not decline.
    /// </summary>
    public DocumentText? DeclineReason { get; }

    /// <summary>Gets immutable inspected metadata, including for successful audio without embedded artwork.</summary>
    public MediaFileMetadata? MediaMetadata { get; }

    /// <summary>Gets the immutable bounded diagnostic sequence, independent of UI language.</summary>
    public IReadOnlyList<DocumentText> Diagnostics { get; }

    /// <summary>
    ///     Gets the cache charge for pixels and conservative retained diagnostic storage, before the cache's minimum
    ///     charge.
    /// </summary>
    public long EstimatedCacheBytes { get; }

    /// <summary>Creates a producer's deliberate decline: no artwork for this source, for a stated reason.</summary>
    /// <param name="reason">
    ///     Why the producer draws no artwork, as a raw or localized expression resolved when presented; the tile shows it
    ///     in its tooltip and accessibility help text.
    /// </param>
    /// <param name="diagnostics">Optional further immutable messages, in display order.</param>
    /// <param name="mediaMetadata">Optional inspected media metadata, still published with the decline.</param>
    /// <returns>A result the loader caches and publishes like a failure, which the tile shows with its declined glyph.</returns>
    /// <exception cref="ArgumentNullException">The reason is null.</exception>
    /// <exception cref="ArgumentException">A message is null, or the reason and messages exceed the aggregate bounds.</exception>
    /// <remarks>
    ///     The reason counts toward the same retained-text, expression and cache-charge bounds as a diagnostic. Like a
    ///     failure, a decline is not retried until the source session is replaced or the cache evicts it.
    /// </remarks>
    public static ThumbnailContent Declined(DocumentText reason, IEnumerable<DocumentText>? diagnostics = null,
        MediaFileMetadata? mediaMetadata = null)
    {
        ArgumentNullException.ThrowIfNull(reason);
        return new ThumbnailContent(null, diagnostics, mediaMetadata, reason);
    }
}
