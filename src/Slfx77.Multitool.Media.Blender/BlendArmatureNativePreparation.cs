// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Measures native static bone construction before host certification, without writing a provisional scene.</summary>
internal static class BlendArmatureNativePreparation
{
    private const int MaximumBytes = 64 * 1024 * 1024;

    /// <summary>Runs the production bone/helper constructors and binds their exact stored output to the original request.</summary>
    /// <param name="layout">Exact source layout whose attachment residuals are identity.</param>
    /// <param name="optionScale">The unchanged output scale controlling native bone display length.</param>
    /// <param name="environment">Located Blender and existing process memory, deadline and cancellation policy.</param>
    /// <param name="token">Cancels preparation, native work and response publication.</param>
    /// <param name="chargeWork">Optional persistent scene accounting, charged before proportional request construction.</param>
    /// <returns>Complete original-order static envelopes, requiring exact rechecks during final import.</returns>
    /// <remarks>
    ///     No geometry or animation is copied or exported. Pure planning remains independent of Blender.
    ///     Temporary request/receipt files are owned until process shutdown and then retired. The final importer must
    ///     check these singleton envelopes; this measurement does not establish animation or geometry fidelity.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Blender has not been located.</exception>
    /// <exception cref="InvalidDataException">Native execution or the associated receipt is invalid.</exception>
    /// <exception cref="NotSupportedException">The complete work, input or retained recipe domain exceeds its allowance.</exception>
    internal static async Task<IReadOnlyList<BlendArmatureStaticBounds>> PrepareAsync(BlendNativeHierarchyLayout layout,
        double optionScale, BlendWriterEnvironment environment, CancellationToken token, Action<int>? chargeWork = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var (hash, bytes) = await MeasureAsync(layout.Source, layout, optionScale, environment, chargeWork, token)
            .ConfigureAwait(false);
        var measured = BlendArmatureStaticReadback.Parse(layout, optionScale, hash, bytes, token);
        if (measured.Any(static skin => skin.EvaluatedRootEnvelope is null || skin.RestChannelOwner is null))
        {
            throw new InvalidDataException(
                "Native static preparation did not return the requested root and complete rest channels.");
        }

        return measured;
    }

    /// <summary>Measures editable bone rests in original skin order before converting source curves into those bases.</summary>
    internal static async Task<IReadOnlyList<BlendDirectRigRest>> PrepareDirectAsync(ModelDocument source,
        double optionScale, BlendWriterEnvironment environment, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        var (hash, bytes) = await MeasureAsync(source, null, optionScale, environment, null, token)
            .ConfigureAwait(false);
        return BlendDirectRigRest.Read(source, hash, bytes, token);
    }

    /// <summary>Shares the bounded process and file lifetime across the two distinct rest construction protocols.</summary>
    private static async Task<(string Hash, byte[] Bytes)> MeasureAsync(ModelDocument source,
        BlendNativeHierarchyLayout? matrixLayout, double optionScale, BlendWriterEnvironment environment,
        Action<int>? chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(environment);
        token.ThrowIfCancellationRequested();
        if (environment.ExecutablePath is not { } executable)
        {
            throw new InvalidOperationException(ModelBlendWriter.NotLocatedMessage);
        }

        var script = Path.Combine(Path.GetDirectoryName(BlenderRun.ResolveScriptPath())!, "prepare_armatures.py");
        if (!File.Exists(script))
        {
            throw new FileNotFoundException("The native armature preparation script is missing.", script);
        }

        RequireBudget(source, chargeWork, token);
        var root = BlenderPackageRootManifest.FromDocument(source, optionScale);
        if (!double.IsFinite(root.Scale) || root.Scale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(optionScale));
        }

        var directory = Directory.CreateTempSubdirectory("multitool-blender-static-").FullName;
        var requestPath = Path.Combine(directory, "request.json");
        var receiptPath = Path.Combine(directory, "receipt.json");
        try
        {
            var hash = await WriteRequestAsync(source, matrixLayout, root, requestPath, token).ConfigureAwait(false);
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var argument in new[]
                     {
                         "--background", "--factory-startup", "--python-exit-code", "1",
                         "--python", script, "--", requestPath, receiptPath
                     })
            {
                start.ArgumentList.Add(argument);
            }

            var limits = new MediaProcessOptions(64 * 1024, diagnosticName: "Blender static armature preparation")
            {
                ExecutionLimits = environment.ExecutionLimits
            };
            var result = await MediaProcessRunner.RunAsync(start, limits, token).ConfigureAwait(false);
            if (result.ExitCode != 0)
            {
                throw new InvalidDataException(
                    $"Blender static armature preparation failed: {BlenderRun.Tail(result.StandardError)}");
            }

            await using var stream = new FileStream(receiptPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length is <= 0 or > MaximumBytes)
            {
                throw new InvalidDataException("The native static armature receipt exceeds its byte allowance.");
            }

            var bytes = new byte[checked((int)stream.Length)];
            await stream.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
            return (hash, bytes);
        }
        finally
        {
            DeleteOwnedFiles(directory, requestPath, receiptPath);
        }
    }

    /// <summary>Reserves complete native input and eventual binding/query storage before launching a process.</summary>
    private static void RequireBudget(ModelDocument source, Action<int>? chargeWork, CancellationToken token)
    {
        if (source.Skins.Count is < 1 or > 65_536 || source.Nodes.Count is < 1 or > 65_536)
        {
            throw new NotSupportedException(
                "Native static preparation requires bounded nonempty node and skin domains.");
        }

        long retained = 4096;
        var work = source.Nodes.Count * 2L + source.Skins.Count + 1L;
        long joints = 0;
        foreach (var skin in source.Skins)
        {
            token.ThrowIfCancellationRequested();
            var count = skin.JointNodeIndices.Count;
            if (skin.BindMode is not (SceneSkinBindMode.InverseBind or SceneSkinBindMode.JointLocalIdentity) ||
                (skin.BindMode == SceneSkinBindMode.InverseBind && skin.InverseBindMatrices.Count != count) ||
                (skin.BindMode == SceneSkinBindMode.JointLocalIdentity && skin.InverseBindMatrices.Count != 0 &&
                 skin.InverseBindMatrices.Count != count))
            {
                throw new InvalidDataException("Native static preparation requires a complete source bind palette.");
            }

            joints += skin.JointNodeIndices.Count;
            if (skin.JointNodeIndices.Count == 0 || joints > 65_536)
            {
                throw SceneBoundResourceFailure.Create(
                    "Native static preparation exceeds its complete joint allowance.");
            }

            retained += BlendArmatureSceneBinding.EstimateRetainedBytes(skin.JointNodeIndices.Count);
            work += skin.JointNodeIndices.Count * 2L;
        }

        foreach (var node in source.Nodes)
        {
            token.ThrowIfCancellationRequested();
            work += node.Children.Count;
            if (node.Name.Length > 16_384)
            {
                throw new NotSupportedException("A static preparation node name exceeds its text allowance.");
            }
        }

        if (retained > 256L * 1024 * 1024 || work > SceneSourcePoseBounds.MaximumWorkItems)
        {
            throw SceneBoundResourceFailure.Create(
                "Native static preparation exceeds its complete storage or work allowance.");
        }

        chargeWork?.Invoke((int)work);
        token.ThrowIfCancellationRequested();
    }

    /// <summary>Writes original rest layout, topology, binds and scale, then hashes the exact completed request bytes.</summary>
    private static async Task<string> WriteRequestAsync(ModelDocument source, BlendNativeHierarchyLayout? matrixLayout,
        BlenderPackageRootManifest root, string path, CancellationToken token)
    {
        await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await using var writer = new Utf8JsonWriter(stream);
            writer.WriteStartObject();
            writer.WriteNumber("version", matrixLayout is null ? 3 : 2);
            writer.WritePropertyName("rootScale");
            BlenderPackageNumberWriter.Write(writer, root.Scale, "G17");
            writer.WriteStartArray("rootMatrix");
            foreach (var value in root.Matrix)
            {
                BlenderPackageNumberWriter.Write(writer, value, "G17");
            }

            writer.WriteEndArray();
            WriteRestNodes(writer, source, matrixLayout, token);
            writer.WriteStartArray("skins");
            for (var index = 0; index < source.Skins.Count; index++)
            {
                token.ThrowIfCancellationRequested();
                var skin = source.Skins[index];
                writer.WriteStartObject();
                writer.WriteNumber("skinIndex", index);
                writer.WriteString("name", "static skin");
                writer.WriteString("bindMode", skin.BindMode.ToString());
                writer.WriteStartArray("joints");
                foreach (var joint in skin.JointNodeIndices)
                {
                    writer.WriteNumberValue(joint);
                }

                writer.WriteEndArray();
                writer.WriteStartArray("inverseBinds");
                foreach (var matrix in skin.InverseBindMatrices)
                {
                    token.ThrowIfCancellationRequested();
                    writer.WriteStartArray();
                    for (var row = 0; row < 4; row++)
                    for (var column = 0; column < 4; column++)
                    {
                        BlenderPackageNumberWriter.Write(writer, matrix[row, column], "G9");
                    }

                    writer.WriteEndArray();
                    RequireRequestSize(writer);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
                RequireRequestSize(writer);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
            await writer.FlushAsync(token).ConfigureAwait(false);
            RequireRequestSize(writer);
        }

        await using var input = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(input, token).ConfigureAwait(false);
        return Convert.ToHexStringLower(hash);
    }

    /// <summary>Writes the same original local matrix, authored TRS and direct-matrix selection as final node mapping.</summary>
    internal static void WriteRestNodes(Utf8JsonWriter writer, BlendNativeHierarchyLayout layout,
        CancellationToken token)
    {
        WriteRestNodes(writer, layout.Source, layout, token);
    }

    private static void WriteRestNodes(Utf8JsonWriter writer, ModelDocument source, BlendNativeHierarchyLayout? layout,
        CancellationToken token)
    {
        var parents = new int?[source.Nodes.Count];
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            foreach (var child in source.Nodes[node].Children)
            {
                token.ThrowIfCancellationRequested();
                if ((uint)child >= (uint)parents.Length || parents[child].HasValue)
                {
                    throw new InvalidDataException("Static preparation requires unique present node parents.");
                }

                parents[child] = node;
            }
        }

        writer.WriteStartArray("nodes");
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = source.Nodes[index];
            writer.WriteStartObject();
            writer.WriteString("name", node.Name);
            if (parents[index] is { } parent)
            {
                writer.WriteNumber("parent", parent);
            }
            else
            {
                writer.WriteNull("parent");
            }

            if (layout is null)
            {
                writer.WriteEndObject();
                RequireRequestSize(writer);
                continue;
            }

            writer.WriteBoolean("directMatrix", layout.IsDirectMatrix(index));
            writer.WriteStartArray("localMatrix");
            var destinationLocal = layout.GetDestinationRestMatrix(index);
            for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
            {
                BlenderPackageNumberWriter.Write(writer, destinationLocal[row, column], "G17");
            }

            writer.WriteEndArray();
            if (node.LocalTrs is { } trs)
            {
                writer.WriteStartObject("trs");
                WriteComponents(writer, "translation", [trs.Translation.X, trs.Translation.Y, trs.Translation.Z]);
                WriteComponents(writer, "rotation", [trs.Rotation.X, trs.Rotation.Y, trs.Rotation.Z, trs.Rotation.W]);
                WriteComponents(writer, "scale", [trs.Scale.X, trs.Scale.Y, trs.Scale.Z]);
                writer.WriteEndObject();
            }
            else
            {
                writer.WriteNull("trs");
            }

            writer.WriteEndObject();
            RequireRequestSize(writer);
        }

        writer.WriteEndArray();
        token.ThrowIfCancellationRequested();
    }

    /// <summary>Preserves exact authored Float32 component storage using the final package number policy.</summary>
    private static void WriteComponents(Utf8JsonWriter writer, string name, ReadOnlySpan<float> values)
    {
        writer.WriteStartArray(name);
        foreach (var value in values)
        {
            BlenderPackageNumberWriter.Write(writer, value, "G17");
        }

        writer.WriteEndArray();
    }

    /// <summary>Includes buffered and committed JSON bytes in the same native input limit.</summary>
    private static void RequireRequestSize(Utf8JsonWriter writer)
    {
        if (writer.BytesCommitted + writer.BytesPending > MaximumBytes)
        {
            throw new NotSupportedException("The native static armature request exceeds its byte allowance.");
        }
    }

    /// <summary>Removes only the two owned temporary files and their empty directory after native shutdown.</summary>
    private static void DeleteOwnedFiles(string directory, string request, string receipt)
    {
        try
        {
            File.Delete(request);
            File.Delete(receipt);
            Directory.Delete(directory, false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Cleanup must not mask the caller's cancellation or native process failure.
        }
    }
}
