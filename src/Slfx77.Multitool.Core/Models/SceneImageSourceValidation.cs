namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks image ownership domains and keeps raw source images out of legacy PNG consumers.</summary>
internal static class SceneImageSourceValidation
{
    /// <summary>Validates source references and legacy image declarations without decoding or running recipes.</summary>
    /// <param name="document">The immutable model whose image indices scope derivations.</param>
    /// <param name="requireLegacyInterpretation">Whether exact source images require explicit prior lowering.</param>
    /// <param name="cancellationToken">Cancellation observed during image and graph traversal.</param>
    /// <exception cref="InvalidDataException">A legacy image is unsupported, or a derivation has a stale or cyclic reference.</exception>
    internal static void Validate(ModelDocument document, bool requireLegacyInterpretation,
        CancellationToken cancellationToken)
    {
        var hasDerivations = false;
        foreach (var image in document.Images)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (image.Source is { } source)
            {
                if (source.PaletteIndex is { } palette && (uint)palette >= (uint)document.Palettes.Count)
                {
                    throw new InvalidDataException("An image refers outside the model palette domain.");
                }

                if (requireLegacyInterpretation)
                {
                    throw new InvalidDataException(
                        "Source images require explicit model-writer lowering before legacy scene interpretation.");
                }

                hasDerivations |= source.Derivation is not null;
            }
            else
            {
                if (!image.HasPngSignature())
                {
                    throw new InvalidDataException("This scene increment requires encoded PNG images.");
                }

                image.ValidateMipLevels(cancellationToken);
            }
        }

        if (hasDerivations)
        {
            ValidateDerivations(document.Images, cancellationToken);
        }
    }

    /// <summary>Walks exact input occurrences with bounded stack depth and no recursive call chain or copied edge graph.</summary>
    /// <param name="images">The complete indexed image domain.</param>
    /// <param name="cancellationToken">Cancellation checked on every graph step.</param>
    /// <exception cref="InvalidDataException">An input points outside the image domain or participates in a cycle.</exception>
    private static void ValidateDerivations(IReadOnlyList<SceneImage> images, CancellationToken cancellationToken)
    {
        var states = new byte[images.Count];
        var frames = new Stack<(int Image, int Input)>();
        for (var root = 0; root < images.Count; root++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (states[root] != 0)
            {
                continue;
            }

            states[root] = 1;
            frames.Push((root, 0));
            while (frames.TryPop(out var frame))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var inputs = images[frame.Image].Source?.Derivation?.InputImageIndices;
                if (inputs is null || frame.Input == inputs.Count)
                {
                    states[frame.Image] = 2;
                    continue;
                }

                var target = inputs[frame.Input];
                if ((uint)target >= (uint)images.Count)
                {
                    throw new InvalidDataException("An image derivation refers outside the model image domain.");
                }

                frames.Push((frame.Image, frame.Input + 1));
                if (states[target] == 1)
                {
                    throw new InvalidDataException("The image derivation graph contains a cycle.");
                }

                if (states[target] == 0)
                {
                    states[target] = 1;
                    frames.Push((target, 0));
                }
            }
        }
    }
}
