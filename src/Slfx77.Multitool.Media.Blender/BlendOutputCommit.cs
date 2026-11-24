// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Stages the Blender output beside its destination and commits it with the planned overwrite policy.</summary>
/// <remarks>
///     A staged file is accepted only when it is a non-empty regular file starting with the <c>BLENDER</c>
///     header or the zstd frame magic Blender writes for compressed files. A no-overwrite collision recognized by the
///     shared classifier becomes a skip; every other failure deletes the staged file and propagates unchanged.
/// </remarks>
internal static class BlendOutputCommit
{
    /// <summary>The skip reason reported when the destination appeared while Blender ran.</summary>
    public const string AppearedDuringRun = "appeared during run";

    private const int SignatureLength = 7;

    /// <summary>Returns the seven-byte ASCII BLENDER prefix accepted for an uncompressed staged output.</summary>
    private static ReadOnlySpan<byte> BlenderMagic => "BLENDER"u8;

    /// <summary>Returns the standard zstd frame magic accepted for a compressed staged output.</summary>
    private static ReadOnlySpan<byte> ZstdMagic => [0x28, 0xB5, 0x2F, 0xFD];

    /// <summary>Builds a unique staging path in the destination's directory: <c>.&lt;file name&gt;.&lt;guid&gt;.tmp</c>.</summary>
    /// <param name="outputPath">The fully qualified planned destination.</param>
    /// <returns>A path no other run can produce, without creating the file.</returns>
    /// <exception cref="ArgumentException">The path is not fully qualified or has no directory.</exception>
    public static string CreateStagedPath(string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (!Path.IsPathFullyQualified(outputPath) || Path.GetDirectoryName(outputPath) is not { } directory)
        {
            throw new ArgumentException("A staged output requires a fully qualified destination with a directory.",
                nameof(outputPath));
        }

        return Path.Combine(directory,
            "." + Path.GetFileName(outputPath) + "." + Guid.NewGuid().ToString("N") + ".tmp");
    }

    /// <summary>Whether leading bytes look like a .blend file: the plain header or the zstd frame magic.</summary>
    /// <param name="head">At least the first bytes of the file.</param>
    /// <returns>True for <c>BLENDER</c> or <c>28 B5 2F FD</c>.</returns>
    public static bool HasBlendSignature(ReadOnlySpan<byte> head)
    {
        return head.StartsWith(BlenderMagic) || head.StartsWith(ZstdMagic);
    }

    /// <summary>Validates the staged file, then moves it to the destination or reports a collision skip.</summary>
    /// <param name="stagedPath">The file Blender wrote.</param>
    /// <param name="outputPath">The fully qualified planned destination.</param>
    /// <param name="overwrite">The planned overwrite policy; a failed replacement is never a skip.</param>
    /// <param name="fidelity">The resolved report to attach.</param>
    /// <param name="diagnostics">The retained Blender stderr, included when the staged file is rejected.</param>
    /// <param name="cancellationToken">Cancels before validation and immediately before publication.</param>
    /// <param name="writerMemory">The completed external writer's observations, if available.</param>
    /// <param name="reason">
    ///     An optional explanation of the committed conversion, such as a saved-pose miss published as degraded. A
    ///     collision skip keeps its own reason.
    /// </param>
    /// <returns>A committed result with the destination length, or a skip when the destination appeared during the run.</returns>
    /// <exception cref="InvalidDataException">
    ///     The staged file is missing, empty, not a regular file or has no .blend
    ///     signature.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before publication; the stage is removed.</exception>
    /// <remarks>The staged file never survives this call.</remarks>
    public static ModelWriteResult Commit(string stagedPath, string outputPath, bool overwrite,
        ModelFidelityReport fidelity,
        string diagnostics, ModelWriterMemoryUsage? writerMemory = null, CancellationToken cancellationToken = default,
        string? reason = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stagedPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        ArgumentNullException.ThrowIfNull(fidelity);
        ArgumentNullException.ThrowIfNull(diagnostics);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var bytesWritten = ValidateStaged(stagedPath, diagnostics);
            var committed = new ModelWriteResult(ModelItemOutcome.Converted, outputPath, bytesWritten, fidelity,
                reason, writerMemory);
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                File.Move(stagedPath, outputPath, overwrite);
            }
            catch (IOException error) when (ModelCommitClassifier.IsAppearedDuringCommit(error, overwrite))
            {
                DeleteStaged(stagedPath);
                return new ModelWriteResult(ModelItemOutcome.Skipped, outputPath, 0, fidelity, AppearedDuringRun,
                    writerMemory);
            }

            return committed;
        }
        catch
        {
            DeleteStaged(stagedPath);
            throw;
        }
    }

    /// <summary>Deletes a staged file if it still exists, never masking the caller's own failure.</summary>
    /// <param name="stagedPath">The staged file path.</param>
    public static void DeleteStaged(string stagedPath)
    {
        try
        {
            if (File.Exists(stagedPath))
            {
                File.Delete(stagedPath);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The operation's result is not replaced by a cleanup failure.
        }
    }

    /// <summary>Rejects anything but a non-empty regular file carrying a .blend signature.</summary>
    /// <param name="stagedPath">The staged file path.</param>
    /// <param name="diagnostics">The retained Blender stderr for the failure text.</param>
    /// <returns>The validated staged file length, captured before publication.</returns>
    /// <exception cref="InvalidDataException">The staged output is unusable.</exception>
    private static long ValidateStaged(string stagedPath, string diagnostics)
    {
        var info = new FileInfo(stagedPath);
        if (!info.Exists)
        {
            Reject("Blender completed without producing the staged .blend file", diagnostics);
        }

        if ((info.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
        {
            Reject("the staged output is not a regular file", diagnostics);
        }

        if (info.Length == 0)
        {
            Reject("Blender produced an empty staged file", diagnostics);
        }

        Span<byte> head = stackalloc byte[SignatureLength];
        int read;
        long bytesWritten;
        using (var stream = new FileStream(stagedPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            read = stream.ReadAtLeast(head, SignatureLength, false);
            bytesWritten = stream.Length;
        }

        if (!HasBlendSignature(head[..read]))
        {
            Reject("the staged file does not start with the BLENDER header or the zstd frame magic", diagnostics);
        }

        return bytesWritten;
    }

    /// <summary>Throws the rejection with the retained diagnostics appended.</summary>
    /// <param name="reason">The rejection reason.</param>
    /// <param name="diagnostics">The retained Blender stderr.</param>
    private static void Reject(string reason, string diagnostics)
    {
        throw new InvalidDataException(string.IsNullOrWhiteSpace(diagnostics)
            ? reason + "."
            : reason + ". " + diagnostics);
    }
}
