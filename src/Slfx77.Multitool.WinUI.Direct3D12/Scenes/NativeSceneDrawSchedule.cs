// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Immutable combined Blend/Additive/Subtractive scheduling for one exact static rigid selected scene.</summary>
/// <remarks>
///     The application supplies authored spheres already placed in the camera's coordinate space. Shared does not infer
///     source radius, opaque texture-bucket order or a blend equation. The declaration covers every genuine
///     Blend/Additive/Subtractive instance and requires complete application routes; it never alters material alpha
///     modes or source instance indices.
/// </remarks>
public sealed class NativeSceneDrawSchedule
{
    /// <summary>Snapshots scheduling facts and computes a canonical bounded-memory identity.</summary>
    /// <param name="document">Exact immutable document retained by the input and route.</param>
    /// <param name="sceneIndex">Original selected scene ordinal.</param>
    /// <param name="entries">Every transparent placement; submission ordinals form zero through Count minus one.</param>
    /// <exception cref="ArgumentNullException">The document or entry collection is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scene index is invalid.</exception>
    /// <exception cref="ArgumentException">
    ///     The queue is empty or contains duplicate/out-of-range submission or placement
    ///     ordinals.
    /// </exception>
    /// <remarks>Entry input order is immaterial; canonical storage is ordered by original instance index.</remarks>
    public NativeSceneDrawSchedule(ModelDocument document, int sceneIndex,
        IReadOnlyList<NativeSceneDrawScheduleEntry> entries)
        : this(document, sceneIndex, entries, [])
    {
    }

    /// <summary>Also declares one complete camera-relative background mesh using the ordinary camera projection.</summary>
    /// <param name="document">Exact immutable document retained by the input and route.</param>
    /// <param name="sceneIndex">Original selected scene ordinal.</param>
    /// <param name="entries">Every Blend/Additive/Subtractive placement, including background placements.</param>
    /// <param name="backgroundInstanceIndices">Every primitive of one sky placement, in effective source submission order.</param>
    /// <exception cref="ArgumentNullException">A required input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scene or a background ordinal is invalid.</exception>
    /// <exception cref="ArgumentException">Both queues are empty or an ordinal is duplicated or invalid.</exception>
    /// <remarks>
    ///     The background's opaque/masked draws precede its combined Blend/Additive/Subtractive draws. Within each of those
    ///     passes, this list supplies the complete order; sphere distance and transparent-entry submission ordinals apply
    ///     only to world draws. No ordering among multiple background placements is inferred. Admission requires identity
    ///     world placement with only the existing camera-translation sky rule, complete application routes and static
    ///     geometry.
    ///     After this phase, depth (and stencil when present) clears before world draws, preserving its color.
    ///     An empty list retains the original stock sky and world scheduling contracts.
    /// </remarks>
    public NativeSceneDrawSchedule(ModelDocument document, int sceneIndex,
        IReadOnlyList<NativeSceneDrawScheduleEntry> entries, IReadOnlyList<int> backgroundInstanceIndices)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(backgroundInstanceIndices);
        ArgumentOutOfRangeException.ThrowIfNegative(sceneIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sceneIndex, document.Scenes.Count);
        if (entries.Count == 0 && backgroundInstanceIndices.Count == 0)
        {
            throw new ArgumentException("A schedule requires a transparent instance or a complete background phase.",
                nameof(entries));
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
        var background = new int[backgroundInstanceIndices.Count];
        var seenBackground = new HashSet<int>();
        for (var index = 0; index < background.Length; index++)
        {
            var instance = backgroundInstanceIndices[index];
            ArgumentOutOfRangeException.ThrowIfNegative(instance);
            if (!seenBackground.Add(instance))
            {
                throw new ArgumentException("A background instance cannot be submitted twice.",
                    nameof(backgroundInstanceIndices));
            }

            background[index] = instance;
        }

        BackgroundInstanceIndices = Array.AsReadOnly(background);
        Digest = ComputeDigest(sceneIndex, snapshot, background);
    }

    /// <summary>Gets the exact document, compared by reference during admission and replacement.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the original selected scene.</summary>
    public int SceneIndex { get; }

    /// <summary>Gets the snapshotted entries in original instance-index order.</summary>
    public IReadOnlyList<NativeSceneDrawScheduleEntry> Entries { get; }

    /// <summary>Gets the complete single-background submission order, or an empty list for the existing policy.</summary>
    public IReadOnlyList<int> BackgroundInstanceIndices { get; }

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
        if (request.DrawScheduleDigest is null)
        {
            return;
        }

        if (request.ClipIndex is not null || request.AnimationLayers is { Count: > 0 } ||
            request.BackgroundAlpha != 1 || !request.IgnoreOutputAlpha || request.Appearance.Wireframe ||
            request.Appearance.ScreenBackground is not null)
        {
            throw new NotSupportedException(
                "Scheduled captures require static complete color draws and opaque output.");
        }
    }

    /// <summary>Hashes exact little-endian values with fixed scratch instead of staging a second entry payload.</summary>
    /// <param name="sceneIndex">The selected source scene.</param>
    /// <param name="entries">The immutable canonical placement sequence.</param>
    /// <param name="background">The immutable effective background submission sequence.</param>
    /// <returns>The uppercase SHA-256 of the version, scene and complete ordered declaration.</returns>
    private static string ComputeDigest(int sceneIndex, IReadOnlyList<NativeSceneDrawScheduleEntry> entries,
        IReadOnlyList<int> background)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        // Existing declarations retain their exact digest; the explicit phase has a separate versioned contract.
        hash.AppendData(background.Count == 0
            ? "native-static-sphere-schedule-v1"u8
            : "native-static-sphere-background-schedule-v2"u8);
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

        if (background.Count != 0)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes, background.Count);
            hash.AppendData(bytes[..4]);
            foreach (var instance in background)
            {
                BinaryPrimitives.WriteInt32LittleEndian(bytes, instance);
                hash.AppendData(bytes[..4]);
            }
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
