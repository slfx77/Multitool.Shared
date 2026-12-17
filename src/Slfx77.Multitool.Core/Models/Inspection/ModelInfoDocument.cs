using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Retains inspection metadata without retaining geometry, encoded images, animation keys or native payloads.</summary>
public sealed class ModelInfoDocument
{
    /// <summary>The inclusive maximum image metadata rows retained by one inspection.</summary>
    public const int MaximumTextures = 65536;

    /// <summary>The aggregate UTF-16 character budget for retained texture labels and declarations.</summary>
    public const int MaximumTextureTextCharacters = 16 * 1024 * 1024;

    /// <summary>The inclusive maximum unresolved material rows retained by one inspection.</summary>
    public const int MaximumMaterialPreparationRequirements = 65536;

    /// <summary>The aggregate UTF-16 character budget for unresolved material codes and reasons.</summary>
    public const int MaximumMaterialPreparationTextCharacters = 16 * 1024 * 1024;

    /// <summary>Counts authored points/faces and inspects encoded image headers without decoding or copying pixels.</summary>
    /// <param name="document">The structurally validated full source document, borrowed only during construction.</param>
    /// <param name="cancellationToken">Cancels traversal between primitives, nodes, images and materials.</param>
    internal ModelInfoDocument(ModelDocument document, CancellationToken cancellationToken)
    {
        Format = document.SourceFormat;
        Name = document.Name;
        SourceIdentity = document.SourceIdentity;
        Units = document.Units;
        Basis = document.SourceBasis;
        Layers = document.LayerSets;
        NativeStateCount = document.NativeStates.Count;
        NumAnimations = document.Animations.Count;
        NumCameras = document.Cameras.Count;
        foreach (var mesh in document.Meshes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pointDomains = new HashSet<string>(StringComparer.Ordinal);
            foreach (var primitive in mesh.Primitives)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (primitive.PointIndices?.SourceDomainId is not { } domain || pointDomains.Add(domain))
                {
                    Vertices = checked(Vertices + (primitive.PointIndices?.PointCount ?? primitive.Vertices.Count));
                }

                Faces = checked(Faces + (primitive.Faces?.FaceCount ?? primitive.Indices.Count / 3));
            }
        }

        foreach (var node in document.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HasSkeleton |= node.Role == SceneNodeRole.Joint;
        }

        if (document.Images.Count > MaximumTextures)
        {
            throw new InvalidDataException("The model exceeds the inspection texture-row budget.");
        }

        var textures = new ModelTextureInfo[document.Images.Count];
        long textureCharacters = 0;
        for (var index = 0; index < textures.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var image = document.Images[index];
            var paletteCharacters = 0;
            if (image.Source?.PaletteIndex is { } paletteIndex)
            {
                if ((uint)paletteIndex >= (uint)document.Palettes.Count)
                {
                    throw new InvalidDataException("An image refers outside the model palette domain.");
                }

                paletteCharacters = document.Palettes[paletteIndex].Name.Length;
            }

            textureCharacters += (long)image.Name.Length + (image.Source?.Container.Length ?? 0) +
                                 (image.Source?.MissingReason?.Length ?? 0) +
                                 (image.Source?.Descriptor.Compression?.Length ?? 0) +
                                 (image.Source?.Descriptor.Layout?.Length ?? 0) +
                                 (image.Source?.Descriptor.ColorSpaceEvidence?.Length ?? 0) +
                                 paletteCharacters;
            if (textureCharacters > MaximumTextureTextCharacters)
            {
                throw new InvalidDataException("The model exceeds the inspection texture-metadata text budget.");
            }

            textures[index] = ModelTextureInspector.Inspect(index, document, cancellationToken);
        }

        Textures = Array.AsReadOnly(textures);
        MaterialPreparationRequirements = CollectMaterialPreparation(document, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>The reader-declared format, without inference from filenames.</summary>
    public string Format { get; }

    /// <summary>The source document label.</summary>
    public string Name { get; }

    /// <summary>The source document identity, separate from the input occurrence.</summary>
    public string? SourceIdentity { get; }

    /// <summary>The exact declared source units, including any explicitly unknown fallback.</summary>
    public SceneUnits? Units { get; }

    /// <summary>The declared source basis; no conversion has been applied.</summary>
    public SceneSourceBasis? Basis { get; }

    /// <summary>The original immutable source layer declarations and memberships.</summary>
    public IReadOnlyList<SceneLayerSet> Layers { get; }

    /// <summary>The number of retained native-state rows; their payloads are not retained here.</summary>
    public int NativeStateCount { get; }

    /// <summary>
    ///     Source points including declared unused points, counting an explicit shared domain once per mesh.
    ///     Primitives without shared identities remain independent; node instances do not multiply counts.
    /// </summary>
    public long Vertices { get; }

    /// <summary>Source faces summed over primitive definitions; each source polygon counts once.</summary>
    public long Faces { get; }

    /// <summary>Whether the supported typed animation vocabulary declares at least one clip.</summary>
    /// <remarks>Readers group embedded controllers into a clip. Unsequenced poses are not inferred to be animation.</remarks>
    public bool IsAnimated => NumAnimations > 0;

    /// <summary>Whether at least one source node explicitly declares the Joint role.</summary>
    public bool HasSkeleton { get; }

    /// <summary>The number of declared clips, including embedded-controller groupings.</summary>
    public int NumAnimations { get; }

    /// <summary>The number of authored camera definitions, including unused definitions and repeated labels.</summary>
    public int NumCameras { get; }

    /// <summary>One metadata row per source image index, preserving duplicate labels and payload identities.</summary>
    public IReadOnlyList<ModelTextureInfo> Textures { get; }

    /// <summary>Explicit unfinished material interpretations, available even when no writer plan is requested.</summary>
    public IReadOnlyList<ModelMaterialPreparationInfo> MaterialPreparationRequirements { get; }

    /// <summary>Snapshots bounded interpretation requirements without retaining materials or encoded candidates.</summary>
    /// <param name="document">The borrowed full source document.</param>
    /// <param name="cancellationToken">Cancels before each source material is visited.</param>
    /// <returns>Ordered immutable metadata identified by original material ordinal.</returns>
    /// <exception cref="InvalidDataException">The row or aggregate text budget is exceeded.</exception>
    private static ReadOnlyCollection<ModelMaterialPreparationInfo> CollectMaterialPreparation(ModelDocument document,
        CancellationToken cancellationToken)
    {
        var result = new List<ModelMaterialPreparationInfo>();
        long characters = 0;
        for (var index = 0; index < document.Materials.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (document.Materials[index].Source?.RequiredPreparation is not { } requirement)
            {
                continue;
            }

            characters += (long)requirement.Code.Length + requirement.Reason.Length;
            if (result.Count == MaximumMaterialPreparationRequirements ||
                characters > MaximumMaterialPreparationTextCharacters)
            {
                throw new InvalidDataException(
                    "The model exceeds the inspection material-preparation metadata budget.");
            }

            result.Add(new ModelMaterialPreparationInfo(index, requirement));
        }

        return result.AsReadOnly();
    }
}
