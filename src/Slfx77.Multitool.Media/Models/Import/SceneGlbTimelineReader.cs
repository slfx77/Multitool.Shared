// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Restores explicit playback controls over a GLB import's final ordinary animation identities.</summary>
public static class SceneGlbTimelineReader
{
    private static readonly int MaximumCharacters = 6 * new SceneGlbImportLimits().MaximumJsonBytes + 16;
    private static readonly string[] PolicyFields = ["version", "sourceAnimationCount", "animationCount", "clips"];

    private static readonly string[] ClipFields =
        ["sourceClipIndex", "animationIndex", "intervalEndSeconds", "loop", "weight"];

    /// <summary>Reads the exact imported root policy without guessing clip identity from names or channel types.</summary>
    /// <param name="document">The retained result of SceneGlbImporter.Read; original-source carriers remain nonexecuting.</param>
    /// <param name="cancellationToken">Cancels metadata traversal and construction before a timeline is returned.</param>
    /// <returns>A timeline over the imported ordinary clips, or null when no Shared policy is present.</returns>
    /// <exception cref="InvalidDataException">Fields, mappings or competing playback authorities are inconsistent.</exception>
    /// <exception cref="NotSupportedException">The revision or retained metadata size is unsupported.</exception>
    /// <remarks>
    ///     O(clips + metadata characters) time and bounded parse storage; selected rows are capped at 4,096.
    ///     The returned timeline retains the document and has no timer, file handle or separate playback clock.
    /// </remarks>
    public static SceneAnimationTimeline? Read(ModelDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        if (document.ExtrasJson is not { } text)
        {
            return null;
        }

        if (text.Length > MaximumCharacters)
        {
            throw new NotSupportedException("GLB timeline metadata exceeds its bounded import allowance.");
        }

        try
        {
            using var json = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 65 });
            var root = json.RootElement;
            if (!Unique(root, "glTF", out var gltf, cancellationToken) ||
                !Unique(gltf, "extras", out var extras, cancellationToken) ||
                !Unique(extras, ModelGltfTimelineMetadata.Key, out var policy, cancellationToken))
            {
                return null;
            }

            if (Unique(root, ModelGltfTimelineMetadata.Key, out _, cancellationToken) ||
                Unique(root, "aweAnimationTimeline", out _, cancellationToken) ||
                Unique(extras, "aweAnimationTimeline", out _, cancellationToken))
            {
                throw Invalid("Multiple playback timeline authorities are present.");
            }

            foreach (var key in new[]
                         { "multitoolMatrixAnimations", "multitoolPresentationAnimations", "multitoolTransformBases" })
            {
                if (Unique(extras, key, out _, cancellationToken))
                {
                    throw Invalid("A native sidecar can change the final ordinary animation domain.");
                }
            }

            Fields(policy, PolicyFields, cancellationToken);
            if (Integer(policy.GetProperty("version")) != 1)
            {
                throw new NotSupportedException("Only multitoolAnimationTimeline version 1 is supported.");
            }

            var count = Integer(policy.GetProperty("animationCount"));
            var sourceCount = Integer(policy.GetProperty("sourceAnimationCount"));
            if (sourceCount > 1_048_576 || sourceCount < count)
            {
                throw Invalid("The original animation count exceeds its writer domain or omits output identities.");
            }

            var actual = Unique(gltf, "animations", out var animations, cancellationToken)
                ? ArrayLength(animations)
                : 0;
            if (count != document.Animations.Count || count != actual)
            {
                throw Invalid("The final animation count changed after timeline publication.");
            }

            var rows = policy.GetProperty("clips");
            var length = ArrayLength(rows);
            if (length > SceneAnimationTimeline.MaximumClips)
            {
                throw Invalid("The selected clip count exceeds 4,096.");
            }

            var sources = new HashSet<int>();
            var outputs = new HashSet<int>();
            var clips = new List<SceneAnimationTimelineClip>(length);
            foreach (var row in rows.EnumerateArray())
            {
                cancellationToken.ThrowIfCancellationRequested();
                Fields(row, ClipFields, cancellationToken);
                var original = Integer(row.GetProperty("sourceClipIndex"));
                var output = Integer(row.GetProperty("animationIndex"));
                if (!sources.Add(original) || !outputs.Add(output) || original >= sourceCount || output >= count)
                {
                    throw Invalid("Timeline identities are duplicated or reference a missing animation.");
                }

                var end = row.GetProperty("intervalEndSeconds");
                var loop = row.GetProperty("loop");
                if (loop.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    throw Invalid("Timeline loop must be Boolean.");
                }

                clips.Add(new SceneAnimationTimelineClip(output,
                    end.ValueKind == JsonValueKind.Null ? null : Finite(end), loop.GetBoolean(),
                    Finite(row.GetProperty("weight"))));
            }

            return new SceneAnimationTimeline(document, clips, cancellationToken);
        }
        catch (JsonException error)
        {
            throw Invalid("Malformed timeline JSON.", error);
        }
        catch (ArgumentException error)
        {
            throw Invalid("Invalid timeline interval, weight or identity.", error);
        }
    }

    /// <summary>Finds an exact direct field and rejects duplicate declarations instead of selecting the last.</summary>
    /// <param name="owner">A direct metadata object; other kinds contain no named fields.</param>
    /// <param name="name">The case-sensitive field identity.</param>
    /// <param name="value">Receives the borrowed field value when present.</param>
    /// <param name="token">Cancels each field visit.</param>
    /// <returns>Whether the field appears exactly once.</returns>
    private static bool Unique(JsonElement owner, string name, out JsonElement value, CancellationToken token)
    {
        value = default;
        if (owner.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var found = false;
        foreach (var field in owner.EnumerateObject())
        {
            token.ThrowIfCancellationRequested();
            if (!field.NameEquals(name))
            {
                continue;
            }

            if (found)
            {
                throw Invalid("Duplicate timeline owner field: " + name);
            }

            value = field.Value;
            found = true;
        }

        return found;
    }

    /// <summary>Admits all required fields once, rejecting unknown fields and malformed record shapes.</summary>
    /// <param name="record">The policy or clip record.</param>
    /// <param name="allowed">The small fixed set of required field identities.</param>
    /// <param name="token">Cancels each field visit before using a complete record.</param>
    private static void Fields(JsonElement record, string[] allowed, CancellationToken token)
    {
        if (record.ValueKind != JsonValueKind.Object)
        {
            throw Invalid("A timeline record must be an object.");
        }

        var mask = 0;
        foreach (var field in record.EnumerateObject())
        {
            token.ThrowIfCancellationRequested();
            var index = Array.IndexOf(allowed, field.Name);
            if (index < 0 || (mask & (1 << index)) != 0)
            {
                throw Invalid("Unknown or duplicated timeline field.");
            }

            mask |= 1 << index;
        }

        if (mask != (1 << allowed.Length) - 1)
        {
            throw Invalid("A required timeline field is absent.");
        }
    }

    /// <summary>Requires a finite Float32 value, preserving an explicitly authored zero.</summary>
    /// <param name="value">The encoded scalar.</param>
    /// <returns>The finite value or an invalid-data failure.</returns>
    private static float Finite(JsonElement value)
    {
        return value.ValueKind == JsonValueKind.Number &&
               value.TryGetSingle(out var number) && float.IsFinite(number)
            ? number
            : throw Invalid("A timeline scalar must be finite Float32.");
    }

    /// <summary>Requires a nonnegative exact Int32 identity or count.</summary>
    /// <param name="value">The encoded identity.</param>
    /// <returns>The integer or an invalid-data failure.</returns>
    private static int Integer(JsonElement value)
    {
        return value.ValueKind == JsonValueKind.Number &&
               value.TryGetInt32(out var number) && number >= 0
            ? number
            : throw Invalid("A timeline identity must be a nonnegative integer.");
    }

    /// <summary>Requires an array before obtaining a bounded collection length.</summary>
    /// <param name="value">The encoded collection.</param>
    /// <returns>The length or an invalid-data failure.</returns>
    private static int ArrayLength(JsonElement value)
    {
        return value.ValueKind == JsonValueKind.Array
            ? value.GetArrayLength()
            : throw Invalid("A timeline collection must be an array.");
    }

    /// <summary>Identifies policy admission errors separately from source decoder failures.</summary>
    /// <param name="message">The failed policy premise.</param>
    /// <param name="inner">An optional parsing failure.</param>
    /// <returns>An exception preserving the original cause.</returns>
    private static InvalidDataException Invalid(string message, Exception? inner = null)
    {
        return new InvalidDataException("Invalid GLB timeline: " + message, inner);
    }
}
