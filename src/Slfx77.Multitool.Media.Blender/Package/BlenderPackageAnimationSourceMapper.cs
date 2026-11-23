// SPDX-License-Identifier: 0BSD

using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Retains every original clip without deriving playback for omitted or metadata-only sources.</summary>
internal static class BlenderPackageAnimationSourceMapper
{
    /// <summary>Maximum combined UTF-8 metadata, name and extras bytes across the complete original clip collection.</summary>
    internal const long MaximumBytes = 128L * 1024 * 1024;

    /// <summary>Maximum original clip, channel, event and scalar visits before a complete collection is returned.</summary>
    internal const int MaximumVisits = 1_048_576;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>Resolves executable correspondence by original index and reuses its already-created metadata strings.</summary>
    /// <param name="source">All original clips in source order.</param>
    /// <param name="written">Actual executable output order.</param>
    /// <param name="token">Cancels indexing, source traversal and publication.</param>
    /// <param name="maximumBytes">Optional smaller aggregate allowance, never above the fixed production ceiling.</param>
    /// <param name="maximumVisits">Optional smaller visit allowance, never above the fixed production ceiling.</param>
    /// <returns>A completed immutable source-ordered collection; failure returns no partial result.</returns>
    /// <exception cref="InvalidDataException">An executable source identity, name, extras or metadata is inconsistent.</exception>
    /// <exception cref="NotSupportedException">A complete source, metadata extent or visit allowance cannot be retained.</exception>
    internal static IReadOnlyList<BlenderPackageAnimationSourceManifest> Map(IReadOnlyList<SceneAnimation> source,
        IReadOnlyList<BlenderPackageAnimationManifest> written, CancellationToken token,
        long maximumBytes = MaximumBytes, int maximumVisits = MaximumVisits)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(written);
        token.ThrowIfCancellationRequested();
        if (maximumBytes is < 1 or > MaximumBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumBytes));
        }

        if (maximumVisits is < 1 or > MaximumVisits)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumVisits));
        }

        var remaining = maximumVisits;
        Spend(ref remaining, (long)source.Count + written.Count);
        var outputs = new Dictionary<int, int>(written.Count);
        for (var index = 0; index < written.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = written[index];
            if ((uint)clip.SourceIndex >= (uint)source.Count || !outputs.TryAdd(clip.SourceIndex, index) ||
                !string.Equals(clip.Name, source[clip.SourceIndex].Name, StringComparison.Ordinal) ||
                !string.Equals(clip.Extras, source[clip.SourceIndex].ExtrasJson, StringComparison.Ordinal) ||
                clip.Metadata is null)
            {
                throw new InvalidDataException(
                    "An executable animation does not match its original metadata identity.");
            }
        }

        var result = new BlenderPackageAnimationSourceManifest[source.Count];
        long bytes = 0;
        for (var index = 0; index < source.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source[index];
            Preflight(clip, ref remaining, token);
            int? output = outputs.TryGetValue(index, out var mapped) ? mapped : null;
            var metadata = output is { } ordinal
                ? written[ordinal].Metadata!
                : BlendAnimationMetadata.CreateSource(clip, token);
            var metadataBytes = StrictUtf8.GetByteCount(metadata);
            if (metadataBytes > BlendAnimationMetadata.MaximumBytes)
            {
                throw new NotSupportedException(
                    "One original Blender animation exceeds its four MiB metadata allowance.");
            }

            var current = (long)metadataBytes + StrictUtf8.GetByteCount(clip.Name) +
                          (clip.ExtrasJson is null ? 0 : StrictUtf8.GetByteCount(clip.ExtrasJson));
            // Executable clips appear in both manifest domains even though their immutable strings are shared in memory.
            if (output is not null)
            {
                current *= 2;
            }

            if (current > maximumBytes - bytes)
            {
                throw new NotSupportedException(
                    "Original Blender animation metadata exceeds its complete 128 MiB allowance.");
            }

            CountJson(metadata, output is null ? 1 : 2, ref remaining, token);
            if (clip.ExtrasJson is { } extras)
            {
                CountJson(extras, output is null ? 1 : 2, ref remaining, token);
            }

            bytes += current;
            result[index] =
                new BlenderPackageAnimationSourceManifest(index, clip.Name, output, metadata, clip.ExtrasJson);
        }

        token.ThrowIfCancellationRequested();
        return Array.AsReadOnly(result);
    }

    /// <summary>Validates bounded original JSON and conservatively charges every token before importer traversal.</summary>
    /// <param name="json">One metadata or extras object, already admitted against the aggregate byte allowance.</param>
    /// <param name="copies">Serialized occurrences of this shared string.</param>
    /// <param name="remaining">Persistent visit allowance.</param>
    /// <param name="token">Cancels between JSON tokens.</param>
    private static void CountJson(string json, int copies, ref int remaining, CancellationToken token)
    {
        var bytes = StrictUtf8.GetBytes(json);
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { MaxDepth = 64 });
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            throw new InvalidDataException("Original animation metadata and extras must be JSON objects.");
        }

        do
        {
            token.ThrowIfCancellationRequested();
            Spend(ref remaining, copies);
        } while (reader.Read());
    }

    /// <summary>Charges source declarations and scalar payloads before any new metadata string is created.</summary>
    private static void Preflight(SceneAnimation clip, ref int remaining, CancellationToken token)
    {
        Spend(ref remaining, (long)clip.Events.Count + clip.TransformTracks.Count + clip.EulerRotationTracks.Count +
                             clip.MorphTracks.Count + clip.MorphTargetTracks.Count + clip.MatrixTracks.Count +
                             clip.TransformBases.Count + clip.PropertyTracks.Count);
        foreach (var curve in BlendAnimationCurves.EnumerateMetadata(clip))
        {
            token.ThrowIfCancellationRequested();
            // Ordinary playback values remain in numeric streams and are not revisited by source metadata encoding.
            Spend(ref remaining, 1L + (curve.StaticValue?.Count ?? 0) +
                                 (long)(curve.TbcParameters?.Count ?? 0) * 3 +
                                 (curve.TbcEndpoints?.StartOutgoing.Count ?? 0) +
                                 (curve.TbcEndpoints?.EndIncoming.Count ?? 0));
            if (curve.TransformTrack?.GamebryoSquadPolicy is not null)
            {
                Spend(ref remaining, (long)(curve.Values.Count / 12) * 8);
            }

            if (curve.MatrixTrack is { } matrix)
            {
                Spend(ref remaining, matrix.Times.Count);
                if (matrix.GrannySrt is { } first)
                {
                    SpendRaw(first.Translation, first.Rotation, first.ScaleRows, ref remaining);
                }

                if (matrix.Granny2Srt is { } second)
                {
                    SpendRaw(second.Translation, second.Rotation, second.ScaleRows, ref remaining);
                }
            }

            if (curve.TransformTrack?.GrannyCurve is { } numeric)
            {
                SpendCurve(numeric, ref remaining);
            }
        }
    }

    /// <summary>Charges complete native controls, including inactive domains, using their privately owned cardinalities.</summary>
    private static void SpendRaw(SceneGrannyCurve? translation, SceneGrannyCurve? rotation,
        IReadOnlyList<SceneGrannyCurve> rows, ref int remaining)
    {
        Spend(ref remaining, 16);
        SpendCurve(translation, ref remaining);
        SpendCurve(rotation, ref remaining);
        foreach (var row in rows)
        {
            SpendCurve(row, ref remaining);
        }
    }

    /// <summary>Charges every retained knot and scalar without evaluating the original curve.</summary>
    private static void SpendCurve(SceneGrannyCurve? curve, ref int remaining)
    {
        if (curve is not null)
        {
            Spend(ref remaining, 1L + curve.Times.Count + curve.ControlPoints.Count);
        }
    }

    /// <summary>Subtracts before traversal and never permits an overflowing or partially retained work domain.</summary>
    private static void Spend(ref int remaining, long visits)
    {
        if (visits > remaining)
        {
            throw new NotSupportedException("Original Blender animation metadata exceeds 1,048,576 source visits.");
        }

        remaining -= (int)visits;
    }
}
