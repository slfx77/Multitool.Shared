// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Immutable combined Blend/Additive scheduling for one exact static rigid selected scene.</summary>
/// <remarks>
/// The application supplies authored spheres already placed in the camera's coordinate space. Shared does not infer
/// source radius, opaque texture-bucket order or a blend equation. The declaration covers every genuine Blend/Additive
/// instance and requires complete application routes; it never alters material alpha modes or source instance indices.
/// </remarks>
public sealed class NativeSceneDrawSchedule
{
    /// <summary>Snapshots scheduling facts and computes a canonical bounded-memory identity.</summary>
    /// <param name="document">Exact immutable document retained by the input and route.</param>
    /// <param name="sceneIndex">Original selected scene ordinal.</param>
    /// <param name="entries">Every transparent placement; submission ordinals form zero through Count minus one.</param>
    /// <exception cref="ArgumentNullException">The document or entry collection is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scene index is invalid.</exception>
    /// <exception cref="ArgumentException">The queue is empty or contains duplicate/out-of-range submission or placement ordinals.</exception>
    /// <remarks>Entry input order is immaterial; canonical storage is ordered by original instance index.</remarks>
    public NativeSceneDrawSchedule(ModelDocument document, int sceneIndex,
        IReadOnlyList<NativeSceneDrawScheduleEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentOutOfRangeException.ThrowIfNegative(sceneIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sceneIndex, document.Scenes.Count);
        if (entries.Count == 0)
        {
            throw new ArgumentException("A schedule requires at least one transparent instance.", nameof(entries));
        }
        var snapshot = new NativeSceneDrawScheduleEntry[entries.Count];
        var submissions = new bool[entries.Count];
        for (var index = 0; index < snapshot.Length; index++)
        {
            var entry = entries[index];
            if ((uint)entry.SubmissionOrdinal >= (uint)snapshot.Length || submissions[entry.SubmissionOrdinal])
            {
                throw new ArgumentException("Submission ordinals must form one exact queue.", nameof(entries));
            }
            submissions[entry.SubmissionOrdinal] = true;
            snapshot[index] = entry;
        }
        Array.Sort(snapshot, static (left, right) => left.InstanceIndex.CompareTo(right.InstanceIndex));
        for (var index = 1; index < snapshot.Length; index++)
        {
            if (snapshot[index - 1].InstanceIndex == snapshot[index].InstanceIndex)
            {
                throw new ArgumentException("An original instance cannot be scheduled twice.", nameof(entries));
            }
        }
        Document = document;
        SceneIndex = sceneIndex;
        Entries = Array.AsReadOnly(snapshot);
        Digest = ComputeDigest(sceneIndex, snapshot);
    }

    /// <summary>Gets the exact document, compared by reference during admission and replacement.</summary>
    public ModelDocument Document { get; }
    /// <summary>Gets the original selected scene.</summary>
    public int SceneIndex { get; }
    /// <summary>Gets the snapshotted entries in original instance-index order.</summary>
    public IReadOnlyList<NativeSceneDrawScheduleEntry> Entries { get; }
    /// <summary>Gets the versioned scheduling SHA-256 for capture identity before source acquisition/cache lookup.</summary>
    /// <remarks>Document bytes and custom shader revision remain part of the caller's existing source/recipe key.</remarks>
    public string Digest { get; }

    /// <summary>Rejects a declaration carried across document or scene replacement.</summary>
    /// <param name="document">The exact input or published pose document.</param>
    /// <param name="sceneIndex">Its original selected scene.</param>
    /// <exception cref="ArgumentException">The declaration belongs to a different source domain.</exception>
    internal void ValidateBinding(ModelDocument document, int sceneIndex)
    {
        if (!ReferenceEquals(Document, document) || SceneIndex != sceneIndex)
        {
            throw new ArgumentException("The draw schedule belongs to another exact source scene.");
        }
    }

    /// <summary>Checks the requested pre-cache digest against the actually acquired declaration.</summary>
    /// <param name="schedule">The acquired input's optional declaration.</param>
    /// <param name="digest">The immutable capture request's optional digest.</param>
    /// <exception cref="ArgumentException">The request and source scheduling contracts differ.</exception>
    internal static void ValidateMatch(NativeSceneDrawSchedule? schedule, string? digest)
    {
        if (!string.Equals(schedule?.Digest, digest, StringComparison.Ordinal))
        {
            throw new ArgumentException("The capture scheduling digest does not match its acquired source.");
        }
    }

    /// <summary>Rejects capture options that would invalidate static opaque application scheduling before cache lookup.</summary>
    /// <param name="request">The immutable capture request carrying the expected digest.</param>
    /// <exception cref="NotSupportedException">Animation, wireframe, transparent output or screen background is requested.</exception>
    internal static void ValidateCapture(NativeSceneCaptureRequest request)
    {
        if (request.DrawScheduleDigest is null) return;
        if (request.ClipIndex is not null || request.AnimationLayers is { Count: > 0 } ||
            request.BackgroundAlpha != 1 || !request.IgnoreOutputAlpha || request.Appearance.Wireframe ||
            request.Appearance.ScreenBackground is not null)
        {
            throw new NotSupportedException("Scheduled captures require static complete color draws and opaque output.");
        }
    }

    /// <summary>Hashes exact little-endian values with fixed scratch instead of staging a second entry payload.</summary>
    /// <param name="sceneIndex">The selected source scene.</param>
    /// <param name="entries">The immutable canonical placement sequence.</param>
    /// <returns>The uppercase SHA-256 of the version, scene and complete ordered declaration.</returns>
    private static string ComputeDigest(int sceneIndex, IReadOnlyList<NativeSceneDrawScheduleEntry> entries)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData("native-static-sphere-schedule-v1"u8);
        Span<byte> bytes = stackalloc byte[40];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, sceneIndex);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[4..], entries.Count);
        hash.AppendData(bytes[..8]);
        foreach (var entry in entries)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes, entry.InstanceIndex);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[4..], entry.Instance.NodeIndex);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[8..], entry.Instance.MeshIndex);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[12..], entry.Instance.PrimitiveIndex);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[16..], entry.Instance.SkinIndex ?? -1);
            BinaryPrimitives.WriteSingleLittleEndian(bytes[20..], entry.WorldSphereCenter.X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes[24..], entry.WorldSphereCenter.Y);
            BinaryPrimitives.WriteSingleLittleEndian(bytes[28..], entry.WorldSphereCenter.Z);
            BinaryPrimitives.WriteSingleLittleEndian(bytes[32..], entry.WorldSphereRadius);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[36..], entry.SubmissionOrdinal);
            hash.AppendData(bytes);
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
