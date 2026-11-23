namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     Owns exact source-image content and separates it from re-containerization, display rules and recovery
///     provenance.
/// </summary>
public sealed class SceneImageSource
{
    /// <summary>The maximum number of ordered display interpretations retained by one image.</summary>
    public const int MaximumDisplayTransforms = 64;

    /// <summary>Retains immutable source state without decoding, repairing or inventing missing levels.</summary>
    /// <param name="container">Original container identity, also retained for a missing image.</param>
    /// <param name="descriptor">Original storage metadata; unknown values stay explicit.</param>
    /// <param name="original">Exact owned original bytes, or null for a produced image or explicitly missing content.</param>
    /// <param name="location">Optional original asset/byte provenance.</param>
    /// <param name="standardPayload">Reader-declared lossless re-containerization with evidence, never a recovery substitute.</param>
    /// <param name="displayTransforms">Bounded ordered shared display rules; they are not baked into either payload.</param>
    /// <param name="derivation">Optional provenance for this image's produced content.</param>
    /// <param name="origin">How the image was resolved or produced.</param>
    /// <param name="missingReason">
    ///     Nonblank reason for absent original bytes; optional for a Derived image with produced
    ///     bytes.
    /// </param>
    /// <param name="paletteIndex">Optional exact palette index in the containing document, independent of its label.</param>
    /// <exception cref="ArgumentException">
    ///     Ownership, presence, origin, display budgets or declared lossless dimensions
    ///     conflict.
    /// </exception>
    public SceneImageSource(string container, SceneTextureDescriptor descriptor, SceneImagePayload? original,
        SceneSourceLocation? location = null, SceneStandardImagePayload? standardPayload = null,
        IEnumerable<SceneImageDisplayTransform>? displayTransforms = null, SceneImageDerivation? derivation = null,
        SceneImageOrigin origin = SceneImageOrigin.Unknown, string? missingReason = null, int? paletteIndex = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(container);
        ArgumentNullException.ThrowIfNull(descriptor);
        if (!Enum.IsDefined(origin))
        {
            throw new ArgumentOutOfRangeException(nameof(origin));
        }

        if (paletteIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(paletteIndex));
        }

        if (original is null)
        {
            if (origin != SceneImageOrigin.Derived || derivation?.Payload is null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(missingReason);
            }
            else if (missingReason is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(missingReason);
            }

            if (standardPayload is not null)
            {
                throw new ArgumentException("A standard payload cannot replace absent original content.",
                    nameof(standardPayload));
            }
        }
        else
        {
            if (original.Container != container)
            {
                throw new ArgumentException("The original payload must preserve the declared container identity.",
                    nameof(original));
            }

            if (missingReason is not null)
            {
                throw new ArgumentException("Present original bytes cannot also be classified as missing.",
                    nameof(missingReason));
            }
        }

        if (origin == SceneImageOrigin.Derived && derivation is null)
        {
            throw new ArgumentException("A derived image requires its producer provenance.", nameof(derivation));
        }

        if (standardPayload is not null)
        {
            ValidateStandardDescriptor(descriptor, standardPayload.Descriptor);
        }

        var transforms = new List<SceneImageDisplayTransform>();
        foreach (var transform in displayTransforms ?? [])
        {
            if (transforms.Count == MaximumDisplayTransforms)
            {
                throw new ArgumentOutOfRangeException(nameof(displayTransforms),
                    "Image display transforms exceed their row budget.");
            }

            ArgumentNullException.ThrowIfNull(transform);
            transforms.Add(transform);
        }

        Container = container;
        Descriptor = descriptor;
        Original = original;
        Location = location;
        StandardPayload = standardPayload;
        DisplayTransforms = transforms.AsReadOnly();
        Derivation = derivation;
        Origin = origin;
        MissingReason = missingReason;
        PaletteIndex = paletteIndex;
    }

    /// <summary>Rebinds source references while sharing every immutable descriptor, payload, location and display rule.</summary>
    private SceneImageSource(SceneImageSource source, int? paletteIndex, SceneImageDerivation? derivation)
    {
        Container = source.Container;
        Descriptor = source.Descriptor;
        Original = source.Original;
        Location = source.Location;
        StandardPayload = source.StandardPayload;
        DisplayTransforms = source.DisplayTransforms;
        Derivation = derivation;
        Origin = source.Origin;
        MissingReason = source.MissingReason;
        PaletteIndex = paletteIndex;
    }

    /// <summary>The original source container, independent of the standard payload's container.</summary>
    public string Container { get; }

    /// <summary>Original format, channel and mip declarations.</summary>
    public SceneTextureDescriptor Descriptor { get; }

    /// <summary>Exact original bytes and hash, or null for explicitly missing content.</summary>
    public SceneImagePayload? Original { get; }

    /// <summary>Original location without a retained parser or stream.</summary>
    public SceneSourceLocation? Location { get; }

    /// <summary>Optional reader-declared lossless standard payload and its independent metadata.</summary>
    public SceneStandardImagePayload? StandardPayload { get; }

    /// <summary>Ordered shared display interpretations, separate from stored channels.</summary>
    public IReadOnlyList<SceneImageDisplayTransform> DisplayTransforms { get; }

    /// <summary>Optional production or recovery provenance; writers never execute its recipe name.</summary>
    public SceneImageDerivation? Derivation { get; }

    /// <summary>How the image participates in the source model.</summary>
    public SceneImageOrigin Origin { get; }

    /// <summary>The unresolved-content reason, or null when bytes are present.</summary>
    public string? MissingReason { get; }

    /// <summary>The exact document palette ordinal, or null when no palette binding is declared.</summary>
    public int? PaletteIndex { get; }

    /// <summary>Rebases exact document references without copying original, standard or produced byte payloads.</summary>
    /// <param name="imageOffset">The nonnegative offset of the original image domain.</param>
    /// <param name="paletteOffset">The nonnegative offset of the original palette domain.</param>
    /// <returns>This source when no references change; otherwise an immutable source sharing all encoded content.</returns>
    internal SceneImageSource ReindexSource(int imageOffset, int paletteOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(imageOffset);
        ArgumentOutOfRangeException.ThrowIfNegative(paletteOffset);
        var palette = PaletteIndex is { } index ? checked(index + paletteOffset) : (int?)null;
        var derivation = Derivation;
        if (imageOffset != 0 && derivation is { InputImageIndices.Count: > 0 })
        {
            derivation = new SceneImageDerivation(derivation.Recipe,
                derivation.InputImageIndices.Select(input => checked(input + imageOffset)), derivation.DetailsJson,
                derivation.Reason, derivation.Payload, derivation.Descriptor);
        }

        return palette == PaletteIndex && ReferenceEquals(derivation, Derivation)
            ? this
            : new SceneImageSource(this, palette, derivation);
    }

    /// <summary>Rejects explicit dimensional or mip losses in a claimed lossless re-containerization.</summary>
    /// <remarks>Unknown metadata cannot prove equivalence. Reader evidence must cover content/layout correctness.</remarks>
    private static void ValidateStandardDescriptor(SceneTextureDescriptor original, SceneTextureDescriptor standard)
    {
        RequireSameKnown(original.Width, standard.Width);
        RequireSameKnown(original.Height, standard.Height);
        RequireSameKnown(original.Depth, standard.Depth);
        RequireSameKnown(original.ArrayLayers, standard.ArrayLayers);
        if (original.IsCube.HasValue && standard.IsCube.HasValue && original.IsCube != standard.IsCube)
        {
            throw new ArgumentException("A lossless payload cannot change the declared cube domain.", nameof(standard));
        }

        var standards = standard.MipLevels.ToDictionary(mip => mip.Level);
        foreach (var mip in original.MipLevels)
        {
            if (!standards.TryGetValue(mip.Level, out var converted))
            {
                if (mip.Presence == SceneTextureMipPresence.Authored)
                {
                    throw new ArgumentException("A lossless payload cannot omit an authored mip declaration.",
                        nameof(standard));
                }

                continue;
            }

            if (mip.Presence != SceneTextureMipPresence.Unknown &&
                converted.Presence != SceneTextureMipPresence.Unknown &&
                mip.Presence != converted.Presence)
            {
                throw new ArgumentException("A lossless payload cannot discard or fabricate a declared mip.",
                    nameof(standard));
            }

            RequireSameKnown(mip.Width, converted.Width);
            RequireSameKnown(mip.Height, converted.Height);
            RequireSameKnown(mip.Depth, converted.Depth);
        }
    }

    /// <summary>Rejects contradictory known dimensions without inventing unknown metadata.</summary>
    private static void RequireSameKnown(int? original, int? standard)
    {
        if (original.HasValue && standard.HasValue && original != standard)
        {
            throw new ArgumentException("A lossless payload cannot change a declared image dimension.",
                nameof(standard));
        }
    }
}
