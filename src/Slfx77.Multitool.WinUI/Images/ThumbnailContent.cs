using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>One thumbnail result with owned pixels and an immutable, bounded diagnostic transcript.</summary>
/// <remarks>Diagnostic resource expressions stay untranslated until presentation. Producers must not mutate image pixels.</remarks>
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
    {
        Image = image;
        MediaMetadata = mediaMetadata;
        var messages = new List<DocumentText>();
        long characters = 0;
        var nodes = 0;
        if (diagnostics is not null)
        {
            foreach (var message in diagnostics)
            {
                if (message is null || messages.Count == MaximumDiagnostics)
                    throw new ArgumentException("Thumbnail diagnostics contain null or exceed the message limit.",
                        nameof(diagnostics));
                characters += message.RetainedCharacterCount;
                nodes += message.TextNodeCount;
                if (characters > MaximumDiagnosticCharacters || nodes > MaximumDiagnosticTextNodes)
                    throw new ArgumentException("Thumbnail diagnostics exceed the retained-text or expression limit.",
                        nameof(diagnostics));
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

    /// <summary>Gets immutable inspected metadata, including for successful audio without embedded artwork.</summary>
    public MediaFileMetadata? MediaMetadata { get; }

    /// <summary>Gets the immutable bounded diagnostic sequence, independent of UI language.</summary>
    public IReadOnlyList<DocumentText> Diagnostics { get; }

    /// <summary>
    ///     Gets the cache charge for pixels and conservative retained diagnostic storage, before the cache's minimum
    ///     charge.
    /// </summary>
    public long EstimatedCacheBytes { get; }
}
