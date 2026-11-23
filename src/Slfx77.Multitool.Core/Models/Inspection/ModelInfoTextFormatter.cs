using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Writes invariant mesh information for thin CLI shells without taking ownership of their destination.</summary>
public static class ModelInfoTextFormatter
{
    /// <summary>Writes source metadata, five-field texture rows and explicit writer/retirement failures.</summary>
    /// <param name="destination">The borrowed text output, left open and not flushed.</param>
    /// <param name="result">A retired inspection; this method never reads sources or runs writers.</param>
    /// <param name="verbose">Includes basis, layers, native/coverage counts, texture metadata and every fidelity row.</param>
    /// <param name="cancellationToken">Cancels between metadata rows.</param>
    /// <exception cref="OperationCanceledException">The output was canceled; already written text remains.</exception>
    /// <remarks>
    ///     Names containing whitespace are JSON-quoted within texture rows. Unknown values are question marks;
    ///     control characters are escaped so source labels cannot inject lines. IO failures propagate.
    /// </remarks>
    public static void Write(TextWriter destination, ModelInfoResult result, bool verbose = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(result);
        cancellationToken.ThrowIfCancellationRequested();
        Line(destination, "file", result.File);
        if (result.Document is { } document)
        {
            Line(destination, "format",
                document.Format + (result.FormatEvidence is null ? "" : " | " + result.FormatEvidence));
            var units = document.Units;
            Line(destination, "units", units is null
                ? "Unknown"
                : (units.Provenance == SceneValueProvenance.Unknown
                      ? "Unknown"
                      : units.MetersPerUnit.ToString("R", CultureInfo.InvariantCulture) + " m per unit") +
                  " | " + units.Provenance + " | " + (units.Evidence ?? "?"));
            Line(destination, "vertices", Number(document.Vertices));
            Line(destination, "faces", Number(document.Faces));
            Line(destination, "isAnimated", document.IsAnimated ? "true" : "false");
            Line(destination, "hasSkeleton", document.HasSkeleton ? "true" : "false");
            Line(destination, "numAnimations", Number(document.NumAnimations));
            Line(destination, "numCameras", Number(document.NumCameras));
            Line(destination, "textures", Number(document.Textures.Count));
            foreach (var texture in document.Textures)
            {
                cancellationToken.ThrowIfCancellationRequested();
                destination.Write("  ");
                destination.Write(Name(texture.Name));
                // An inspected base mip can have authored data even when its encoded bytes were omitted.
                var authoredBase = texture.MipLevels.Count > 0 &&
                                   texture.MipLevels[0] is { Level: 0, Presence: SceneTextureMipPresence.Authored };
                var missing = texture.MissingReason is not null && !authoredBase;
                if (missing && texture.Width is null && texture.Height is null &&
                    texture.BitsPerPixel is null && texture.Channels == SceneTextureChannels.Unknown &&
                    texture.Compression is null)
                {
                    destination.WriteLine(" missing");
                    continue;
                }

                destination.Write(' ');
                destination.Write(texture.Width is null && texture.Height is null
                    ? "?"
                    : Number(texture.Width) + "x" + Number(texture.Height));
                destination.Write(' ');
                destination.Write(texture.BitsPerPixel is null ? "?" : Number(texture.BitsPerPixel) + "bpp");
                destination.Write(' ');
                destination.Write(Channels(texture.Channels));
                destination.Write(' ');
                destination.Write(Name(texture.Compression ?? "?"));
                if (missing) destination.Write(" missing");
                destination.WriteLine();
            }

            foreach (var preparation in document.MaterialPreparationRequirements)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Line(destination, "material[" + Number(preparation.MaterialIndex) + "].preparation",
                    preparation.Requirement.Code + " | " + preparation.Requirement.Reason);
            }

            Line(destination, "fidelity",
                result.Writers.Count == 0
                    ? "none registered or selected"
                    : string.Join(" | ", result.Writers.Select(WriterSummary)));
            foreach (var writer in result.Writers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Line(destination, writer.Format + ".executableAvailability", writer.RequiresExecutable switch
                {
                    null => "unknown",
                    false => "not required",
                    true when writer.ExecutableLocated == true => "located (not runtime-verified)",
                    _ => "not located"
                });
            }

            if (verbose)
            {
                WriteDetails(destination, result, document, cancellationToken);
            }
        }

        if (result.Status != ModelInfoStatus.Completed)
        {
            Line(destination, "status", result.Status.ToString());
        }

        if (result.Reason is not null)
        {
            Line(destination, "reason", result.Reason);
        }

        if (result.CleanupFailure is not null)
        {
            Line(destination, "cleanupFailure", result.CleanupFailure);
        }

        if (result.ExitCode != 0)
        {
            Line(destination, "exitCode", Number(result.ExitCode));
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Writes original metadata and complete per-writer feature explanations without retaining output text.</summary>
    private static void WriteDetails(TextWriter destination, ModelInfoResult result, ModelInfoDocument document,
        CancellationToken cancellationToken)
    {
        Line(destination, "sourceId", result.Reference.SourceId);
        Line(destination, "occurrenceId", result.Reference.OccurrenceId);
        Line(destination, "provenance", result.Provenance);
        var basis = document.Basis;
        Line(destination, "basis",
            basis is null
                ? "Unknown"
                : $"up {Vector(basis.Up)} | forward {Vector(basis.Forward)} | right {Vector(basis.Right)} | {basis.Handedness} | {basis.Provenance}");
        if (basis is not null)
        {
            Line(destination, "basis.normalizedByReader", basis.NormalizedByReader ? "true" : "false");
            Line(destination, "basis.evidence", basis.Evidence);
        }

        Line(destination, "nativeStates", Number(document.NativeStateCount));
        Line(destination, "layers", Number(document.Layers.Count));
        foreach (var layer in document.Layers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Line(destination, "layer",
                $"{layer.Id} | {layer.Label} | default {(layer.DefaultOn ? "on" : "off")} | {Number(layer.Members.Count)} members | {layer.SourceKind} | exclusive {layer.ExclusiveGroup ?? "?"}");
        }

        if (result.Coverage is { } coverage)
        {
            Line(destination, "sourceCoverage",
                $"total {Number(coverage.TotalCount)}, typed {Number(coverage.TypedCount)}, native {Number(coverage.NativeOnlyCount)}, dropped {Number(coverage.DroppedCount)}");
            Line(destination, "sourceCoverage.evidence", coverage.CensusEvidence);
        }

        foreach (var texture in document.Textures)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = "texture[" + Number(texture.Index) + "]";
            Line(destination, key + ".container", texture.Container);
            Line(destination, key + ".layout", texture.Layout);
            Line(destination, key + ".declaredMipLevels", Number(texture.MipLevels.Count));
            foreach (var mip in texture.MipLevels)
            {
                Line(destination, key + ".mip[" + Number(mip.Level) + "]",
                    $"{mip.Presence} | {Number(mip.Width)}x{Number(mip.Height)}x{Number(mip.Depth)}");
            }

            Line(destination, key + ".colorSpace", (texture.ColorSpace?.ToString() ?? "?") + " | " +
                                                   (texture.ColorSpaceProvenance?.ToString() ?? "?") + " | " +
                                                   (texture.ColorSpaceEvidence ?? "?"));
            Line(destination, key + ".palette", texture.Palette);
            Line(destination, key + ".sha256", texture.Sha256 is { } hash ? hash[..Math.Min(16, hash.Length)] : null);
            if (texture.MissingReason is not null)
            {
                Line(destination, key + ".missingReason", texture.MissingReason);
            }
        }

        foreach (var writer in result.Writers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (writer.ExecutablePath is not null || writer.ExecutableVersion is not null)
            {
                Line(destination, writer.Format + ".executable", writer.ExecutablePath);
                Line(destination, writer.Format + ".version", writer.ExecutableVersion?.ToString());
            }

            if (writer.Fidelity is not { } fidelity)
            {
                continue;
            }

            ModelFidelityTextFormatter.Write(destination, fidelity, writer.Format + ".", cancellationToken);
        }
    }

    /// <summary>Reports every defined fidelity class and pending count, or the explicit writer failure.</summary>
    private static string WriterSummary(ModelInfoWriterResult result)
    {
        return result.Fidelity is not { } fidelity
            ? result.Format + " unavailable: " + (result.Failure ?? "No admission report.")
            : result.Format + " " + string.Join(", ", Enum.GetValues<ModelFidelityOutcome>().Select(outcome =>
                  outcome.ToString().ToLowerInvariant() + " " + Number(fidelity.Count(outcome)))) + ", pending " +
              Number(fidelity.PendingCount);
    }

    /// <summary>Maps source channel declarations to invariant stored-channel labels without reconstructing channels.</summary>
    internal static string Channels(SceneTextureChannels channels)
    {
        return channels switch
        {
            SceneTextureChannels.R => "R", SceneTextureChannels.Rg => "RG", SceneTextureChannels.Rgb => "RGB",
            SceneTextureChannels.Rgba => "RGBA", SceneTextureChannels.Luminance => "L",
            SceneTextureChannels.LuminanceAlpha => "LA", SceneTextureChannels.Indexed => "Indexed", _ => "?"
        };
    }

    /// <summary>Writes one escaped field while preserving the caller's newline convention.</summary>
    private static void Line(TextWriter destination, string key, string? value)
    {
        destination.Write(key);
        destination.Write(": ");
        destination.WriteLine(ModelTextOutput.Escape(value));
    }

    /// <summary>Formats nullable scalars independently of the current UI culture.</summary>
    private static string Number(object? value)
    {
        return value is null ? "?" : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "?";
    }

    /// <summary>Formats a source vector without culture-dependent delimiters or precision loss.</summary>
    private static string Vector(Vector3? value)
    {
        return value is { } vector
            ? FormattableString.Invariant($"{vector.X:R},{vector.Y:R},{vector.Z:R}")
            : "?";
    }

    /// <summary>Quotes ambiguous texture labels as one field, without interpreting their contents.</summary>
    /// <remarks>
    ///     Escapes exactly as the default JSON serializer writes a string, but through <see cref="JsonEncodedText" />,
    ///     which needs no reflection metadata: a trimmed consumer disables reflection-based serialization, and a
    ///     backslash-separated source path (every NIF texture) would otherwise throw here.
    /// </remarks>
    private static string Name(string value)
    {
        return value.Length == 0 || value.Any(character => char.IsWhiteSpace(character) || char.IsControl(character) ||
                                                           char.GetUnicodeCategory(character) ==
                                                           UnicodeCategory.Format || character is '"' or '\\')
            ? "\"" + JsonEncodedText.Encode(value).Value + "\""
            : value;
    }
}
