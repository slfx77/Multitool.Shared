using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Media;

/// <summary>Describes one borrowed immutable prepared file without transferring its source or file ownership.</summary>
/// <remarks>
///     The caller retains the prepared file and any source lease until the returned decoder has drained.
///     The original name is display/detection context, never a substitute for the exact asset occurrence identity.
/// </remarks>
public sealed class MediaDecoderInput
{
    /// <summary>Validates portable input context without opening the file or performing format detection.</summary>
    /// <param name="preparedPath">The absolute path of an immutable prepared file retained by the caller.</param>
    /// <param name="originalFileName">The original basename, including any extension, without directory separators.</param>
    /// <param name="assetReference">The existing source/occurrence identity, when available.</param>
    /// <param name="requirements">
    ///     Optional adapter-established selected-track requirements; omitted inputs keep existing
    ///     admission.
    /// </param>
    /// <exception cref="ArgumentException">A path is not absolute or the original name is blank or contains path syntax.</exception>
    public MediaDecoderInput(string preparedPath, string originalFileName, AssetReference? assetReference = null,
        MediaDecoderRequirements? requirements = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(preparedPath);
        if (!Path.IsPathFullyQualified(preparedPath))
        {
            throw new ArgumentException("Prepared media requires an absolute immutable file path.",
                nameof(preparedPath));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        if (originalFileName is "." or ".." || originalFileName.IndexOfAny(['/', '\\', '\0']) >= 0)
        {
            throw new ArgumentException("The original media filename must be a basename without directory separators.",
                nameof(originalFileName));
        }

        PreparedPath = Path.GetFullPath(preparedPath);
        OriginalFileName = originalFileName;
        AssetReference = assetReference;
        Requirements = requirements ?? MediaDecoderRequirements.None;
    }

    /// <summary>The absolute caller-retained immutable file path.</summary>
    public string PreparedPath { get; }

    /// <summary>The original basename used for source context without replacing byte-based detection.</summary>
    public string OriginalFileName { get; }

    /// <summary>The exact source/occurrence identity when supplied; no new identity is synthesized.</summary>
    public AssetReference? AssetReference { get; }

    /// <summary>Immutable source requirements that incomplete native or decoded admissions must satisfy.</summary>
    public MediaDecoderRequirements Requirements { get; }
}
