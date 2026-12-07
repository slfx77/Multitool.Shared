// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Opts exact stock materials into blending display-encoded RGB within a linear-light scene.</summary>
/// <remarks>
///     Stock Blend, Additive and Subtractive materials can opt in. The existing sampled material, vertex and texture
///     alpha supplies the blend factor. This changes the framebuffer RGB domain, not texture sampling, lighting,
///     coverage or alpha arithmetic. Opted-in Additive and Subtractive draws share the depth-sorted Blend pass, so they
///     interleave with opted-in Blend draws by depth; Blend draws keep their pass. It does not reproduce a game's
///     integer framebuffer rounding. The declaration is bound to one immutable document and scene. Opaque backing and
///     opaque capture output are required; application draw routes cannot cover these materials.
/// </remarks>
public sealed class NativeSceneDisplayBlends
{
    private readonly ModelDocument _document;
    private readonly int[] _materials;
    private readonly int _sceneIndex;

    /// <summary>Copies a nonempty set of material ordinals for one exact scene.</summary>
    /// <param name="document">The immutable document whose material ordinals are supplied.</param>
    /// <param name="sceneIndex">The selected scene within that document.</param>
    /// <param name="materialIndices">
    ///     Distinct stock Blend, Additive or Subtractive materials, independent of their display names.
    /// </param>
    /// <exception cref="ArgumentNullException">A required input is absent.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A scene, count or material ordinal is invalid.</exception>
    /// <exception cref="ArgumentException">A material ordinal occurs more than once.</exception>
    /// <exception cref="NotSupportedException">
    ///     A material is not a nontransmissive stock Blend, Additive or Subtractive surface without a view-depth offset.
    /// </exception>
    /// <remarks>
    ///     The digest keeps its version text. Declarations that were valid before hold only Blend materials, and those
    ///     render as before. Additive and Subtractive members were refused before, so no earlier digest changes meaning.
    /// </remarks>
    public NativeSceneDisplayBlends(ModelDocument document, int sceneIndex, IReadOnlyList<int> materialIndices)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(materialIndices);
        ArgumentOutOfRangeException.ThrowIfNegative(sceneIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sceneIndex, document.Scenes.Count);
        ArgumentOutOfRangeException.ThrowIfLessThan(materialIndices.Count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(materialIndices.Count, document.Materials.Count);
        _materials = new int[materialIndices.Count];
        for (var index = 0; index < _materials.Length; index++)
        {
            var materialIndex = materialIndices[index];
            ArgumentOutOfRangeException.ThrowIfNegative(materialIndex);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(materialIndex, document.Materials.Count);
            var material = document.Materials[materialIndex];
            if (material.AlphaMode is not (SceneAlphaMode.Blend or SceneAlphaMode.Additive or
                    SceneAlphaMode.Subtractive) || material.TransmissionFactor > 0 ||
                material.TransmissionTexture is not null || material.RenderState?.ViewDepthOffset is not null)
            {
                throw new NotSupportedException(
                    "Display-encoded blending requires stock Blend, Additive or Subtractive materials without transmission or view-depth offsets.");
            }

            _materials[index] = materialIndex;
        }

        Array.Sort(_materials);
        for (var index = 1; index < _materials.Length; index++)
        {
            if (_materials[index] == _materials[index - 1])
            {
                throw new ArgumentException("Display-blend material ordinals must be distinct.",
                    nameof(materialIndices));
            }
        }

        _document = document;
        _sceneIndex = sceneIndex;
        MaterialIndices = Array.AsReadOnly(_materials);
        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes, System.Text.Encoding.UTF8, true))
        {
            writer.Write("stock-display-blends-v1");
            writer.Write(sceneIndex);
            writer.Write(_materials.Length);
            foreach (var material in _materials)
            {
                writer.Write(material);
            }
        }

        Digest = Convert.ToHexString(SHA256.HashData(bytes.GetBuffer().AsSpan(0, checked((int)bytes.Length))));
    }

    /// <summary>Gets the copied material ordinals in ascending order.</summary>
    public IReadOnlyList<int> MaterialIndices { get; }

    /// <summary>Gets the stable policy digest used together with the caller's complete source identity.</summary>
    public string Digest { get; }

    /// <summary>Rejects reuse with another document or selected scene.</summary>
    internal void ValidateBinding(ModelDocument document, int sceneIndex)
    {
        if (!ReferenceEquals(document, _document) || sceneIndex != _sceneIndex)
        {
            throw new ArgumentException("Display-blend materials belong to another exact document or scene.");
        }
    }

    /// <summary>Identifies one stock draw without changing the source material.</summary>
    internal bool Contains(int? materialIndex)
    {
        return materialIndex is { } index && Array.BinarySearch(_materials, index) >= 0;
    }

    /// <summary>Checks selected-scene reachability and the scene-wide output contract before pixel preparation.</summary>
    internal void ValidatePose(ScenePoseWorkspace pose, NativeSceneColorDomain domain,
        NativeSceneDrawSchedule? schedule, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ValidateBinding(pose.Document, pose.SceneIndex);
        if (domain != NativeSceneColorDomain.LinearLightSrgb || schedule is not null)
        {
            throw new NotSupportedException(
                "Stock display blending requires a linear-light scene without an application draw schedule.");
        }

        var seen = new HashSet<int>();
        foreach (var instance in pose.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var material = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].MaterialIndex;
            if (Contains(material))
            {
                seen.Add(material!.Value);
            }
        }

        if (seen.Count != _materials.Length)
        {
            throw new ArgumentException("Every display-blend material must occur in the selected scene.");
        }
    }

    /// <summary>Refuses competing application shader authority over an opted-in stock material.</summary>
    internal void ValidateRoutes(IReadOnlyList<NativeScenePrimitiveDrawRoute> routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        foreach (var route in routes)
        {
            ArgumentNullException.ThrowIfNull(route);
            if ((uint)route.MeshIndex >= (uint)_document.Meshes.Count ||
                (uint)route.PrimitiveIndex >= (uint)_document.Meshes[route.MeshIndex].Primitives.Count)
            {
                throw new ArgumentException("An application route names an invalid primitive.", nameof(routes));
            }

            if (Contains(_document.Meshes[route.MeshIndex].Primitives[route.PrimitiveIndex].MaterialIndex))
            {
                throw new NotSupportedException("An application route cannot cover a stock display-blend material.");
            }
        }
    }

    /// <summary>Preserves the opaque backing needed by mixed-domain framebuffer arithmetic.</summary>
    internal static void ValidateBackground(float backgroundAlpha, bool hasScreenBackground)
    {
        if (backgroundAlpha != 1 || hasScreenBackground)
        {
            throw new NotSupportedException(
                "Stock display blending requires an opaque clear without a screen background.");
        }
    }

    /// <summary>Rejects unsupported capture output before source acquisition or cache lookup.</summary>
    internal static void ValidateCapture(NativeSceneCaptureRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.DisplayBlendsDigest is null)
        {
            return;
        }

        if (request.ColorDomain != NativeSceneColorDomain.LinearLightSrgb || !request.IgnoreOutputAlpha ||
            request.DrawScheduleDigest is not null)
        {
            throw new NotSupportedException(
                "Stock display-blend captures require linear-light scene rendering, opaque output and stock scheduling.");
        }

        ValidateBackground(request.BackgroundAlpha, request.Appearance.ScreenBackground is not null);
    }

    /// <summary>Requires the acquired source to match the declaration used for capture and cache identity.</summary>
    internal static void ValidateMatch(NativeSceneDisplayBlends? actual, string? expectedDigest)
    {
        if (!string.Equals(actual?.Digest, expectedDigest, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Acquired display-blend materials differ from the capture request.");
        }
    }
}
