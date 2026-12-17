// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Immutable application texture uses bound to one exact document and selected scene.</summary>
/// <remarks>
///     Preparation admits the complete declaration before decoding and merges its roles into ordinary image/mip budgets.
///     Authored samplers and mip bytes remain authoritative; optional display filtering is not admitted for this profile.
///     Source and shader identities remain the caller's cache responsibility beside this declaration digest.
/// </remarks>
public sealed class NativeSceneTextureDeclarations
{
    /// <summary>Snapshots exact source uses without creating a route, reading images or acquiring ownership.</summary>
    /// <param name="document">Exact immutable source retained by the input.</param>
    /// <param name="sceneIndex">Original selected scene index.</param>
    /// <param name="entries">Distinct uses in deterministic application order; repeated placements share one use.</param>
    /// <exception cref="ArgumentNullException">The document, collection or an entry is null.</exception>
    /// <exception cref="ArgumentException">The collection is empty or contains a duplicate use.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A source index or coordinate set is outside its original domain.</exception>
    public NativeSceneTextureDeclarations(ModelDocument document, int sceneIndex,
        IReadOnlyList<NativeSceneTextureDeclaration> entries)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentOutOfRangeException.ThrowIfNegative(sceneIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sceneIndex, document.Scenes.Count);
        if (entries.Count == 0)
        {
            throw new ArgumentException("Application texture declarations cannot be empty.", nameof(entries));
        }

        var snapshot = new NativeSceneTextureDeclaration[entries.Count];
        var unique = new HashSet<NativeSceneTextureDeclaration>();
        for (var index = 0; index < snapshot.Length; index++)
        {
            var entry = entries[index];
            ArgumentNullException.ThrowIfNull(entry);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(entry.MeshIndex, document.Meshes.Count);
            var mesh = document.Meshes[entry.MeshIndex];
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(entry.PrimitiveIndex, mesh.Primitives.Count);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(entry.Binding.ImageIndex, document.Images.Count);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(entry.Binding.SamplerIndex, document.Samplers.Count);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(entry.Binding.EffectiveTextureCoordinateSet,
                mesh.Primitives[entry.PrimitiveIndex].AdditionalTextureCoordinates.Count);
            if (!unique.Add(entry))
            {
                throw new ArgumentException("Application texture uses must be distinct.", nameof(entries));
            }

            snapshot[index] = entry;
        }

        Document = document;
        SceneIndex = sceneIndex;
        Entries = Array.AsReadOnly(snapshot);
        Digest = ComputeDigest(sceneIndex, snapshot);
    }

    /// <summary>Gets the exact immutable source reference.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the original selected scene index.</summary>
    public int SceneIndex { get; }

    /// <summary>Gets the privately snapshotted declaration sequence.</summary>
    public IReadOnlyList<NativeSceneTextureDeclaration> Entries { get; }

    /// <summary>Gets a versioned digest of every source index, interpretation and coordinate occurrence.</summary>
    public string Digest { get; }

    /// <summary>Rejects reuse across source replacement before image decoding or source acquisition.</summary>
    /// <param name="document">Exact current source.</param>
    /// <param name="sceneIndex">Current selected scene.</param>
    /// <exception cref="ArgumentException">The declaration belongs to another source scene.</exception>
    internal void ValidateBinding(ModelDocument document, int sceneIndex)
    {
        if (!ReferenceEquals(Document, document) || SceneIndex != sceneIndex)
        {
            throw new ArgumentException("Application textures belong to another exact source scene.");
        }
    }

    /// <summary>Admits only selected source primitives and exact authored filtering before decoding any image.</summary>
    /// <param name="pose">The structurally validated selected pose.</param>
    /// <param name="filtering">Requested preparation policy.</param>
    /// <param name="cancellationToken">Cancels traversal before image allocation.</param>
    /// <exception cref="ArgumentException">A declaration names an unselected primitive.</exception>
    /// <exception cref="NotSupportedException">Optional display filtering would alter declared application texture use.</exception>
    internal void ValidateSelected(ScenePoseWorkspace pose, NativeSceneDisplayFiltering filtering,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(filtering);
        cancellationToken.ThrowIfCancellationRequested();
        ValidateBinding(pose.Document, pose.SceneIndex);
        if (filtering.FiltersDistance)
        {
            throw new NotSupportedException("Application textures require declared authored filtering.");
        }

        var selected = new HashSet<(int Mesh, int Primitive)>();
        foreach (var instance in pose.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            selected.Add((instance.MeshIndex, instance.PrimitiveIndex));
        }

        foreach (var entry in Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!selected.Contains((entry.MeshIndex, entry.PrimitiveIndex)))
            {
                throw new ArgumentException("An application texture names an unselected source primitive.");
            }
        }
    }

    /// <summary>Requires the actual native program to own every primitive that declared extra texture use.</summary>
    /// <param name="routes">The native owner's snapshotted primitive declarations.</param>
    /// <exception cref="NotSupportedException">An application texture could fall through to a stock draw.</exception>
    internal void ValidateRoutes(IReadOnlyList<NativeScenePrimitiveDrawRoute> routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        var selected = new HashSet<(int Mesh, int Primitive)>();
        foreach (var route in routes)
        {
            ArgumentNullException.ThrowIfNull(route);
            selected.Add((route.MeshIndex, route.PrimitiveIndex));
        }

        if (Entries.Any(entry => !selected.Contains((entry.MeshIndex, entry.PrimitiveIndex))))
        {
            throw new NotSupportedException(
                "Application texture use requires the matching application primitive route.");
        }
    }

    /// <summary>Merges requested interpretations into the existing image preparation plan without decoding or copies.</summary>
    /// <param name="selected">Existing material image uses, updated by exact original image identity.</param>
    /// <param name="cancellationToken">Cancels per declaration.</param>
    /// <remarks>Call after selected-scene admission; color and raw data may share authored RGBA8 levels.</remarks>
    internal void AddImageUses(SortedDictionary<int, SceneTextureMipUsage> selected,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selected);
        foreach (var entry in Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var binding = entry.Binding;
            selected.TryGetValue(binding.ImageIndex, out var prior);
            var role = entry.Linear ? SceneTextureMipUsage.Data : SceneTextureMipUsage.Color;
            selected[binding.ImageIndex] = prior |
                                           (entry.Linear
                                               ? SceneTextureMipUsage.DataImage
                                               : SceneTextureMipUsage.ColorImage) |
                                           (Document.Samplers[binding.SamplerIndex].UsesMipmaps
                                               ? role
                                               : SceneTextureMipUsage.None);
        }
    }

    /// <summary>Refuses optional display rewriting before a cache lookup can bypass source preparation.</summary>
    /// <param name="request">Exact immutable requested output recipe.</param>
    /// <exception cref="NotSupportedException">Application texture declarations request optional display filtering.</exception>
    internal static void ValidateCapture(NativeSceneCaptureRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ApplicationTextureDigest is not null && request.Preparation.DisplayFiltering.FiltersDistance)
        {
            throw new NotSupportedException("Application textures require declared authored filtering.");
        }
    }

    /// <summary>Compares pre-cache requested identity with the actually acquired source declaration.</summary>
    /// <param name="declarations">Actual optional source declaration.</param>
    /// <param name="digest">Requested optional digest.</param>
    /// <exception cref="ArgumentException">Requested and acquired application texture identities differ.</exception>
    internal static void ValidateMatch(NativeSceneTextureDeclarations? declarations, string? digest)
    {
        if (!string.Equals(declarations?.Digest, digest, StringComparison.Ordinal))
        {
            throw new ArgumentException("The capture application texture digest does not match its acquired source.");
        }
    }

    /// <summary>Hashes all fixed-width declaration fields using bounded scratch rather than copying image payloads.</summary>
    /// <param name="sceneIndex">Original selected scene.</param>
    /// <param name="entries">Immutable ordered declarations.</param>
    /// <returns>Uppercase SHA-256 of the complete versioned declaration.</returns>
    private static string ComputeDigest(int sceneIndex, IReadOnlyList<NativeSceneTextureDeclaration> entries)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData("native-application-textures-v1"u8);
        Span<byte> bytes = stackalloc byte[56];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, sceneIndex);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[4..], entries.Count);
        hash.AppendData(bytes[..8]);
        foreach (var entry in entries)
        {
            var binding = entry.Binding;
            var transform = binding.Transform;
            BinaryPrimitives.WriteInt32LittleEndian(bytes, entry.MeshIndex);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[4..], entry.PrimitiveIndex);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[8..], binding.ImageIndex);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[12..], binding.SamplerIndex);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[16..], entry.Linear ? 1 : 0);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[20..], binding.TextureCoordinateSet);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[24..], transform.HasValue ? 1 : 0);
            BinaryPrimitives.WriteSingleLittleEndian(bytes[28..], transform?.Offset.X ?? 0);
            BinaryPrimitives.WriteSingleLittleEndian(bytes[32..], transform?.Offset.Y ?? 0);
            BinaryPrimitives.WriteSingleLittleEndian(bytes[36..], transform?.Scale.X ?? 0);
            BinaryPrimitives.WriteSingleLittleEndian(bytes[40..], transform?.Scale.Y ?? 0);
            BinaryPrimitives.WriteSingleLittleEndian(bytes[44..], transform?.Rotation ?? 0);
            BinaryPrimitives.WriteInt32LittleEndian(bytes[48..], transform?.TextureCoordinateOverride ?? -1);
            hash.AppendData(bytes[..52]);
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
