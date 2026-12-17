// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Applies the authored Level1 placement metadata to the active scene in the sample viewer.</summary>
internal sealed record AweReviewLevel(bool Entities = true, bool Icons = false, bool Collision = false,
    bool Sky = true, int? Gate = null)
{
    internal sealed record Entity(string Name, int[] Gates, double[] Position);
    internal sealed record Story(int[] Gates, Entity[] Entities);

    internal bool Active(Entity entity) => Gate is not int progress || entity.Gates.Contains(progress);

    internal string Summary(Story story) =>
        $"{story.Entities.Count(Active)} of {story.Entities.Length} entities in story";

    // A placement can require both the entity and editor-icon layers. Story 0 is a real choice.
    private bool Visible(JsonElement layer, Story story)
    {
        switch (layer.GetProperty("layer").GetString())
        {
            case "terrain": return true;
            case "sky": return Sky;
            case "collision": return Collision;
            case "placement":
                var index = layer.GetProperty("entity").GetInt32();
                if ((uint)index >= (uint)story.Entities.Length)
                {
                    throw new InvalidDataException($"Missing Level1 entity {index}.");
                }
                return (Entities || !layer.GetProperty("entities").GetBoolean()) &&
                       (Icons || !layer.GetProperty("icons").GetBoolean()) && Active(story.Entities[index]);
            default: throw new InvalidDataException("Unknown Level1 layer.");
        }
    }

    internal ModelDocument Preview(ModelDocument source, Story story, CancellationToken token)
    {
        // Only change membership in the preview scene. Indices, skins, animations and other scenes stay intact.
        var scenes = source.Scenes.ToArray();
        var scene = scenes[source.DefaultSceneIndex];
        var roots = new List<int>();
        foreach (var index in scene.RootNodeIndices)
        {
            token.ThrowIfCancellationRequested();
            var metadata = source.Nodes[index].ExtrasJson ?? throw new InvalidDataException("Missing Level1 metadata.");
            using var node = JsonDocument.Parse(metadata);
            var layer = node.RootElement.GetProperty("glTFExtras").GetProperty("reviewWorld");
            if (Visible(layer, story)) roots.Add(index);
        }
        scenes[source.DefaultSceneIndex] = new SceneDefinition(scene.Name, roots, scene.ExtrasJson);
        return new ModelDocument(source.SourceFormat, source.Name, scenes, source.Nodes, source.Meshes,
            source.Materials, source.Images, source.Samplers, source.Animations, source.DefaultSceneIndex,
            source.SourceIdentity, source.ExtrasJson, source.Skins, source.Diagnostics, source.Units, source.SourceBasis,
            source.NativeStates, source.LayerSets, source.Palettes, source.Cameras)
        {
            SourceProvenance = source.SourceProvenance
        };
    }
}
