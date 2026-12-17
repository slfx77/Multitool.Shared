// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Collections.ObjectModel;
using System.Text.Json;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns complete actual stored armature matrices returned for one exact native preparation request.</summary>
/// <remarks>
///     The caller derives the expected hash from the exact request bytes for this layout and option scale.
///     Matching that hash associates the response with those inputs; this parser does not authenticate an external
///     process. Returned singleton conditions must still be enforced by the final importer before saving.
/// </remarks>
internal static class BlendArmatureStaticReadback
{
    /// <summary>Maximum UTF-8 response bytes; streaming plus capped recipes stays below the 256 MiB preparation profile.</summary>
    internal const int MaximumResponseBytes = 64 * 1024 * 1024;

    private const long MaximumRetainedBytes = 128L * 1024 * 1024;
    private const int MaximumSkins = 65_536;

    /// <summary>Validates every identity and stored component before publishing a complete immutable skin palette.</summary>
    /// <param name="layout">The original source association used to construct the native preparation request.</param>
    /// <param name="optionScale">The finite positive scale included in those exact request bytes.</param>
    /// <param name="expectedRequestHash">The lowercase SHA-256 of the caller's exact request bytes.</param>
    /// <param name="utf8">The complete bounded native response, with no trailing JSON values.</param>
    /// <param name="token">Cancels source admission, every token traversal and final result publication.</param>
    /// <returns>Owned singleton static factors and version-two rest channels in unchanged original skin and joint order.</returns>
    /// <exception cref="ArgumentException">The expected hash or source palette domain is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The requested scale is nonfinite or nonpositive.</exception>
    /// <exception cref="InvalidDataException">
    ///     The response is malformed, mismatched, incomplete or outside exact affine
    ///     Float32 storage.
    /// </exception>
    /// <exception cref="NotSupportedException">Response or retained memory exceeds the bounded preparation allowance.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication of a partial result.</exception>
    internal static IReadOnlyList<BlendArmatureStaticBounds> Parse(BlendNativeHierarchyLayout layout,
        double optionScale,
        string expectedRequestHash, ReadOnlyMemory<byte> utf8, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(expectedRequestHash);
        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(optionScale) || optionScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(optionScale));
        }

        if (expectedRequestHash.Length != 64 ||
            expectedRequestHash.Any(static value => value is not (>= '0' and <= '9' or >= 'a' and <= 'f')))
        {
            throw new ArgumentException(
                "An armature preparation request hash must contain 64 lowercase hexadecimal characters.",
                nameof(expectedRequestHash));
        }

        if (utf8.Length > MaximumResponseBytes)
        {
            throw SceneBoundResourceFailure.Create("The native armature response exceeds its 64 MiB input allowance.");
        }

        AdmitSource(layout, token);
        try
        {
            var reader = new Utf8JsonReader(utf8.Span, new JsonReaderOptions { MaxDepth = 8 });
            RequireNext(ref reader, JsonTokenType.StartObject, token);
            IReadOnlyList<BlendArmatureStaticBounds>? skins = null;
            var seen = 0;
            var version = 0;
            while (Next(ref reader, token) != JsonTokenType.EndObject)
            {
                RequireToken(reader, JsonTokenType.PropertyName);
                if (reader.ValueTextEquals("version"u8))
                {
                    Claim(ref seen, 1);
                    RequireNext(ref reader, JsonTokenType.Number, token);
                    if (!reader.TryGetInt32(out version) || version is not (1 or 2))
                    {
                        throw Invalid("The native armature response requires version one or two.");
                    }
                }
                else if (reader.ValueTextEquals("requestHash"u8))
                {
                    Claim(ref seen, 2);
                    RequireNext(ref reader, JsonTokenType.String, token);
                    if (!reader.ValueTextEquals(expectedRequestHash))
                    {
                        throw Invalid("The native armature response belongs to a different request hash.");
                    }
                }
                else if (reader.ValueTextEquals("blenderVersion"u8))
                {
                    Claim(ref seen, 4);
                    RequireRuntimeVersion(ref reader, token);
                }
                else if (reader.ValueTextEquals("skins"u8))
                {
                    Claim(ref seen, 8);
                    skins = ReadSkins(ref reader, layout, optionScale, token);
                }
                else
                {
                    throw Invalid("The native armature response contains an unknown property.");
                }
            }

            if (seen != 15 || skins is null)
            {
                throw Invalid("The native armature response is incomplete.");
            }

            foreach (var skin in skins)
            {
                token.ThrowIfCancellationRequested();
                if (version == 2 != skin.RestChannelOwner is not null || (version == 2 && skin.EvaluatedRoot is null))
                {
                    throw Invalid(
                        "Version two requires measured root and rest channels for every original skin; version one cannot carry channels.");
                }
            }

            token.ThrowIfCancellationRequested();
            if (reader.Read())
            {
                throw Invalid("The native armature response contains trailing JSON.");
            }

            token.ThrowIfCancellationRequested();
            return skins;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The native armature response contains invalid JSON.", exception);
        }
    }

    /// <summary>Reserves owned matrices and endpoints before parsing; streaming avoids retaining a second JSON document tree.</summary>
    private static void AdmitSource(BlendNativeHierarchyLayout layout, CancellationToken token)
    {
        var source = layout.Source;
        if (source.Skins.Count is < 1 or > MaximumSkins)
        {
            throw new NotSupportedException("Native armature readback requires one through 65,536 original skins.");
        }

        var retained = 4096L + source.Skins.Count * (long)IntPtr.Size;
        foreach (var skin in source.Skins)
        {
            token.ThrowIfCancellationRequested();
            retained += BlendArmatureStaticBounds.EstimateRetainedBytes(skin.JointNodeIndices.Count);
            if (retained > MaximumRetainedBytes)
            {
                throw SceneBoundResourceFailure.Create(
                    "Native armature readback exceeds its 128 MiB retained recipe allowance.");
            }
        }
    }

    /// <summary>Reads exactly one complete original-skin record per source index without publishing intermediate owners.</summary>
    private static ReadOnlyCollection<BlendArmatureStaticBounds> ReadSkins(ref Utf8JsonReader reader,
        BlendNativeHierarchyLayout layout, double optionScale, CancellationToken token)
    {
        RequireNext(ref reader, JsonTokenType.StartArray, token);
        var result = new BlendArmatureStaticBounds[layout.Source.Skins.Count];
        for (var index = 0; index < result.Length; index++)
        {
            RequireNext(ref reader, JsonTokenType.StartObject, token);
            result[index] = ReadSkin(ref reader, layout, index, optionScale, token);
        }

        RequireNext(ref reader, JsonTokenType.EndArray, token);
        return Array.AsReadOnly(result);
    }

    /// <summary>Allows property reordering while rejecting every duplicate, unknown or absent field in an indexed skin.</summary>
    private static BlendArmatureStaticBounds ReadSkin(ref Utf8JsonReader reader, BlendNativeHierarchyLayout layout,
        int skinIndex, double optionScale, CancellationToken token)
    {
        var joints = layout.Source.Skins[skinIndex].JointNodeIndices;
        SceneAffineMatrixEnvelope[]? rests = null;
        SceneAffineMatrixEnvelope[]? helpers = null;
        SceneAffineMatrixEnvelope? evaluatedRoot = null;
        BlendArmatureRestChannels? restChannels = null;
        var seen = 0;
        while (Next(ref reader, token) != JsonTokenType.EndObject)
        {
            RequireToken(reader, JsonTokenType.PropertyName);
            if (reader.ValueTextEquals("skinIndex"u8))
            {
                Claim(ref seen, 1);
                RequireInteger(ref reader, skinIndex, token);
            }
            else if (reader.ValueTextEquals("joints"u8))
            {
                Claim(ref seen, 2);
                RequireNext(ref reader, JsonTokenType.StartArray, token);
                foreach (var joint in joints)
                {
                    RequireInteger(ref reader, joint, token);
                }

                RequireNext(ref reader, JsonTokenType.EndArray, token);
            }
            else if (reader.ValueTextEquals("rest"u8))
            {
                Claim(ref seen, 4);
                rests = ReadMatrices(ref reader, joints.Count, token);
            }
            else if (reader.ValueTextEquals("helper"u8))
            {
                Claim(ref seen, 8);
                helpers = ReadMatrices(ref reader, joints.Count, token);
            }
            else if (reader.ValueTextEquals("evaluatedRoot"u8))
            {
                Claim(ref seen, 16);
                evaluatedRoot = ReadMatrix(ref reader, token);
            }
            else if (reader.ValueTextEquals("restChannels"u8))
            {
                Claim(ref seen, 32);
                restChannels = ReadChannels(ref reader, layout, skinIndex, optionScale, token);
            }
            else
            {
                throw Invalid("A native armature skin contains an unknown property.");
            }
        }

        if ((seen & 15) != 15 || rests is null || helpers is null)
        {
            throw Invalid("A native armature skin is incomplete.");
        }

        try
        {
            return BlendArmatureStaticBounds.Create(layout.Source, skinIndex, optionScale, rests, helpers,
                evaluatedRoot, restChannels, token);
        }
        catch (ArgumentException error)
        {
            throw new InvalidDataException("Native static factors or measured root storage do not match the request.",
                error);
        }
    }

    /// <summary>Reads complete exact runtime channels without imposing an ideal affine border on native inverse output.</summary>
    [SuppressMessage("Sonar", "S1244",
        Justification = "Native channel readback requires exact finite Float32 storage.")]
    private static BlendArmatureRestChannels ReadChannels(ref Utf8JsonReader reader, BlendNativeHierarchyLayout layout,
        int skinIndex, double optionScale, CancellationToken token)
    {
        RequireNext(ref reader, JsonTokenType.StartArray, token);
        var matrices = new BlendMatrixEnvelope[layout.Source.Skins[skinIndex].JointNodeIndices.Count];
        for (var joint = 0; joint < matrices.Length; joint++)
        {
            var lanes = new SceneClockInterval[16];
            RequireNext(ref reader, JsonTokenType.StartArray, token);
            for (var lane = 0; lane < lanes.Length; lane++)
            {
                RequireNext(ref reader, JsonTokenType.Number, token);
                if (!reader.TryGetDouble(out var value) || !double.IsFinite(value) || !float.IsFinite((float)value) ||
                    !value.Equals((float)value))
                {
                    throw Invalid("A rest channel requires sixteen exact finite Float32 values.");
                }

                lanes[lane] = SceneClockInterval.Exact(value);
            }

            RequireNext(ref reader, JsonTokenType.EndArray, token);
            matrices[joint] = new BlendMatrixEnvelope(lanes);
        }

        RequireNext(ref reader, JsonTokenType.EndArray, token);
        return BlendArmatureRestChannels.Create(layout, skinIndex, optionScale, matrices, token);
    }

    /// <summary>
    ///     Copies complete matrices as singleton intervals, preserving every exact stored Float32 value and affine
    ///     border.
    /// </summary>
    private static SceneAffineMatrixEnvelope[] ReadMatrices(ref Utf8JsonReader reader, int count,
        CancellationToken token)
    {
        RequireNext(ref reader, JsonTokenType.StartArray, token);
        var result = new SceneAffineMatrixEnvelope[count];
        for (var joint = 0; joint < count; joint++)
        {
            result[joint] = ReadMatrix(ref reader, token);
        }

        RequireNext(ref reader, JsonTokenType.EndArray, token);
        return result;
    }

    /// <summary>Reads one exact affine stored matrix for either a bone/helper factor or the measured output root.</summary>
    [SuppressMessage("Sonar", "S1244",
        Justification =
            "Only exact Float32 storage and exact affine structural lanes establish native readback correspondence.")]
    private static SceneAffineMatrixEnvelope ReadMatrix(ref Utf8JsonReader reader, CancellationToken token)
    {
        var lanes = new SceneClockInterval[16];
        RequireNext(ref reader, JsonTokenType.StartArray, token);
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            RequireNext(ref reader, JsonTokenType.Number, token);
            if (!reader.TryGetDouble(out var value) || !double.IsFinite(value) || !float.IsFinite((float)value) ||
                !value.Equals((float)value) || ((lane & 3) == 3 && !value.Equals(lane == 15 ? 1d : 0d)))
            {
                throw Invalid("A native armature matrix must contain sixteen exact finite affine Float32 values.");
            }

            lanes[lane] = SceneClockInterval.Exact(value);
        }

        RequireNext(ref reader, JsonTokenType.EndArray, token);
        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Rejects duplicate decoded property names without allocating a set of caller-controlled strings.</summary>
    private static void Claim(ref int seen, int bit)
    {
        if ((seen & bit) != 0)
        {
            throw Invalid("The native armature response contains a duplicate property.");
        }

        seen |= bit;
    }

    /// <summary>Requires an exact integer version or source identity, never a Boolean, fraction or coerced string.</summary>
    private static void RequireInteger(ref Utf8JsonReader reader, int expected, CancellationToken token)
    {
        RequireNext(ref reader, JsonTokenType.Number, token);
        if (!reader.TryGetInt32(out var value) || value != expected)
        {
            throw Invalid("A native armature version or original source identity does not match the request.");
        }
    }

    /// <summary>
    ///     Requires the measuring Blender's [major, minor, patch] version at or above the declared minimum; any such
    ///     Blender may measure the rests, and no build is pinned.
    /// </summary>
    private static void RequireRuntimeVersion(ref Utf8JsonReader reader, CancellationToken token)
    {
        RequireNext(ref reader, JsonTokenType.StartArray, token);
        var parts = new int[3];
        for (var index = 0; index < parts.Length; index++)
        {
            RequireNext(ref reader, JsonTokenType.Number, token);
            if (!reader.TryGetInt32(out parts[index]) || parts[index] < 0)
            {
                throw Invalid("The native armature response reports an invalid Blender version.");
            }
        }

        RequireNext(ref reader, JsonTokenType.EndArray, token);
        if (!BlendRuntimeIdentity.IsSupported(new Version(parts[0], parts[1], parts[2])))
        {
            throw Invalid("The native armature response was measured by a Blender older than the declared minimum.");
        }
    }

    /// <summary>Advances one bounded JSON token while respecting cancellation and incomplete input.</summary>
    private static JsonTokenType Next(ref Utf8JsonReader reader, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!reader.Read())
        {
            throw Invalid("The native armature response ended before its complete schema.");
        }

        return reader.TokenType;
    }

    /// <summary>Advances and requires one specific structural token.</summary>
    private static void RequireNext(ref Utf8JsonReader reader, JsonTokenType expected, CancellationToken token)
    {
        RequireToken(Next(ref reader, token), expected);
    }

    /// <summary>Checks the current token without advancing beyond an object property.</summary>
    private static void RequireToken(Utf8JsonReader reader, JsonTokenType expected)
    {
        RequireToken(reader.TokenType, expected);
    }

    /// <summary>Rejects mismatched JSON shapes with the same response-domain exception.</summary>
    private static void RequireToken(JsonTokenType actual, JsonTokenType expected)
    {
        if (actual != expected)
        {
            throw Invalid("The native armature response has an invalid JSON shape.");
        }
    }

    /// <summary>Reports malformed external readback distinctly from local input or resource admission failures.</summary>
    private static InvalidDataException Invalid(string message)
    {
        return new InvalidDataException(message);
    }
}
