// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Composition;

/// <summary>Bounds new composition storage before allocating remapped rows, validating each reusable model once.</summary>
internal sealed class ModelCompositionAdmission
{
    private readonly long _diagnostics;
    private readonly long _nativeBytes;
    private readonly long _nativeRows;
    private readonly long _paletteBytes;
    private readonly long _paletteCharacters;
    private readonly long _palettes;
    private long _copiedMetadataCharacters;
    private long _references;
    private long _rows = 1;
    private long _scopeCharacters;

    /// <summary>Enumerates a bounded placement sequence and caches exact forest roots for each source object.</summary>
    /// <param name="placements">The caller's borrowed producer, disposed on completion or failure.</param>
    /// <param name="token">Cancellation observed between every source and graph row.</param>
    internal ModelCompositionAdmission(IEnumerable<ModelScenePlacement> placements, CancellationToken token)
    {
        var copy = new List<ModelScenePlacement>();
        var identities = new HashSet<string>(StringComparer.Ordinal);
        foreach (var placement in placements)
        {
            token.ThrowIfCancellationRequested();
            if (copy.Count == ModelSceneComposer.MaximumPlacements)
            {
                Fail();
            }

            ArgumentNullException.ThrowIfNull(placement);
            if (!identities.Add(placement.Identity))
            {
                throw new ArgumentException("Composition placement identities must be unique.", nameof(placements));
            }

            var source = placement.Model;
            if (copy.Count == 0)
            {
                ReflectedFaces = source.ReflectedFaces;
            }
            else if (!SameReflectedFaces(ReflectedFaces, source.ReflectedFaces))
            {
                throw new NotSupportedException(
                    "Composition requires the same reflection-culling declaration and evidence for every source; per-placement reflection rules are not implemented.");
            }

            var first = !Roots.ContainsKey(source);
            // Reserve all cheap source counts before structural validation scans payloads or allocates indices.
            Rows((long)source.Nodes.Count + source.Skins.Count + source.Animations.Count + source.Scenes.Count +
                 source.LayerSets.Count + source.NativeStates.Count + source.Diagnostics.Count);
            if (first)
            {
                Rows((long)source.Meshes.Count + source.Materials.Count + source.Images.Count + source.Samplers.Count +
                     source.Palettes.Count + source.Cameras.Count);
                _palettes += source.Palettes.Count;
                if (_palettes > ModelDocument.MaximumPalettes)
                {
                    Fail();
                }

                foreach (var palette in source.Palettes)
                {
                    token.ThrowIfCancellationRequested();
                    _paletteBytes += palette.RetainedByteLength;
                    _paletteCharacters += palette.RetainedTextCharacters;
                    if (_paletteBytes > ModelDocument.MaximumPaletteDataBytes ||
                        _paletteCharacters > ModelDocument.MaximumPaletteTextCharacters)
                    {
                        Fail();
                    }
                }

                foreach (var image in source.Images)
                {
                    token.ThrowIfCancellationRequested();
                    if (image.Source?.Derivation is not { } derivation)
                    {
                        continue;
                    }

                    References(derivation.InputImageIndices.Count);
                    Metadata(derivation.DetailsJson);
                }

                foreach (var mesh in source.Meshes)
                {
                    token.ThrowIfCancellationRequested();
                    Rows(mesh.Primitives.Count);
                    References(mesh.Primitives.Count + (long)(mesh.MorphWeights?.Count ?? 0));
                    Metadata(mesh.ExtrasJson);
                }

                foreach (var material in source.Materials)
                {
                    token.ThrowIfCancellationRequested();
                    Rows(material.Layers.Count);
                    if (material.Source?.LayerStack is { } stack)
                    {
                        Rows(stack.CountRows());
                    }

                    Metadata(material.ExtrasJson);
                }
            }

            foreach (var node in source.Nodes)
            {
                token.ThrowIfCancellationRequested();
                References(node.Children.Count + (long)(node.MorphWeights?.Count ?? 0));
                Metadata(node.ExtrasJson);
                if (node.Presentation?.Flipbook is { } frame)
                {
                    ScopeCharacters(placement.Identity, frame.GroupIdentity);
                }
            }

            foreach (var skin in source.Skins)
            {
                token.ThrowIfCancellationRequested();
                References(skin.JointNodeIndices.Count + (long)skin.InverseBindMatrices.Count);
                Metadata(skin.ExtrasJson);
            }

            foreach (var clip in source.Animations)
            {
                token.ThrowIfCancellationRequested();
                Rows((long)clip.MorphTracks.Count + clip.TransformTracks.Count + clip.MatrixTracks.Count +
                     clip.TransformBases.Count +
                     clip.EulerRotationTracks.Count + clip.PropertyTracks.Count + clip.MorphTargetTracks.Count);
                References(clip.Events.Count);
                Metadata(clip.ExtrasJson);
            }

            foreach (var scene in source.Scenes)
            {
                token.ThrowIfCancellationRequested();
                References(scene.RootNodeIndices.Count);
                Metadata(scene.ExtrasJson);
            }

            References(source.Scenes[placement.SceneIndex].RootNodeIndices.Count);
            foreach (var layer in source.LayerSets)
            {
                token.ThrowIfCancellationRequested();
                References(layer.Members.Count);
                ScopeCharacters(placement.Identity, layer.Id);
                if (layer.ExclusiveGroup is { } group)
                {
                    ScopeCharacters(placement.Identity, group);
                }
            }

            foreach (var state in source.NativeStates)
            {
                token.ThrowIfCancellationRequested();
                _nativeBytes += state.RawByteLength + 2L * state.PayloadJson.Length;
            }

            _nativeRows += source.NativeStates.Count;
            _diagnostics += source.Diagnostics.Count;
            if (_nativeBytes > ModelDocument.MaximumNativePayloadBytes ||
                _nativeRows > ModelDocument.MaximumNativeStates ||
                _diagnostics > ModelDocument.MaximumDiagnostics)
            {
                Fail();
            }

            if (first)
            {
                SceneValidation.ValidateStructure(source, token);
                var hierarchy = new SceneHierarchyIndex(source.Nodes, token);
                Roots.Add(source,
                    Enumerable.Range(0, source.Nodes.Count).Where(index => hierarchy.Roots[index] == index).ToArray());
            }

            Rows(Roots[source].Length);
            References(Roots[source].Length);
            copy.Add(placement);
        }

        token.ThrowIfCancellationRequested();
        Placements = copy.AsReadOnly();
        ModelCompositionMetadata.Admit(Placements);
    }

    /// <summary>The bounded ordered placement snapshot.</summary>
    internal IReadOnlyList<ModelScenePlacement> Placements { get; }

    /// <summary>The common source reflection rule; conflicting or unknown/known mixtures are rejected before composition.</summary>
    internal SceneReflectedFaces? ReflectedFaces { get; }

    /// <summary>Original forest roots in source order, including roots outside the selected scene.</summary>
    internal Dictionary<ModelDocument, int[]> Roots { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Checks exact rule and evidence agreement without upgrading an unknown or assumed source.</summary>
    /// <param name="first">The first placement's declaration, or null when unknown.</param>
    /// <param name="next">The next placement's declaration.</param>
    /// <returns>True for two unknown declarations or identical rule, provenance and verbatim evidence.</returns>
    private static bool SameReflectedFaces(SceneReflectedFaces? first, SceneReflectedFaces? next)
    {
        return ReferenceEquals(first, next) || (first is not null && next is not null && first.Rule == next.Rule &&
                                                first.Provenance == next.Provenance && string.Equals(first.Evidence,
                                                    next.Evidence, StringComparison.Ordinal));
    }

    /// <summary>Reserves newly allocated rows across all indexed domains without allowing arithmetic wraparound.</summary>
    private void Rows(long count)
    {
        _rows += count;
        if (_rows > ModelSceneComposer.MaximumRows)
        {
            Fail();
        }
    }

    /// <summary>Reserves copied graph or collection entries independently from immutable geometry payloads.</summary>
    private void References(long count)
    {
        _references += count;
        if (_references > ModelSceneComposer.MaximumReferences)
        {
            Fail();
        }
    }

    /// <summary>Bounds newly allocated qualified group identities independently from borrowed source strings.</summary>
    private void ScopeCharacters(string placement, string source)
    {
        _scopeCharacters += placement.Length + (long)source.Length + 24;
        if (_scopeCharacters > 4 * 1024 * 1024)
        {
            Fail();
        }
    }

    /// <summary>Bounds JSON text copied by existing immutable node, material, scene, mesh, skin and clip constructors.</summary>
    private void Metadata(string? json)
    {
        _copiedMetadataCharacters += json?.Length ?? 0;
        if (_copiedMetadataCharacters > 8 * 1024 * 1024)
        {
            Fail();
        }
    }

    /// <summary>Rejects excessive composition instead of truncating source content or returning partial output.</summary>
    private static void Fail()
    {
        throw new NotSupportedException(
            "The composition exceeds its bounded row, reference, palette or native-state budget.");
    }
}
