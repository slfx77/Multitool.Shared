// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;
using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Carries an application's own inventory to the shader pack tool as one self-contained file.</summary>
/// <remarks>
///     <para>
///         The tool knows Shared's inventories by linking them. An application states its inventory in its own code,
///         so its build runs the built application once to write this file and gives it to the tool, which compiles
///         it. The application loads no compiler and the tool loads no application. The file is a build intermediate.
///     </para>
///     <para>
///         It holds every source text once, where each root and each include directive leads, and every permutation.
///         The inventory read back therefore resolves includes as the application's provider does and has the same
///         pack fingerprint, which is what lets the application accept the pack.
///     </para>
/// </remarks>
public static class ShaderInventoryWorkList
{
    /// <summary>The extension of a work list; the file is named after the inventory's identifier.</summary>
    public const string FileExtension = ".shaderwork";

    private const int Format = 1;

    /// <summary>Writes an inventory with every text it reaches.</summary>
    /// <param name="output">The stream written to; it is left open.</param>
    /// <param name="inventory">The inventory.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidDataException">A root or include does not resolve; the message names it.</exception>
    public static void Write(Stream output, ShaderInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(inventory);
        var walk = ShaderInventorySources.LoadComplete(inventory);
        var document = new WorkListDocument(Format, inventory.Identifier, walk.Roots,
            [.. walk.Texts.Select(text => new WorkListSource(text.Key, text.Value, walk.Includes[text.Key]))],
            [.. inventory.Permutations.Select(WorkListPermutation.From)]);
        JsonSerializer.Serialize(output, document, WorkListJson.Default.WorkListDocument);
    }

    /// <summary>Reads an inventory written by <see cref="Write" />.</summary>
    /// <param name="input">The stream read to its end; it is left open.</param>
    /// <returns>The inventory, with its texts in memory.</returns>
    /// <exception cref="ArgumentNullException">The stream is null.</exception>
    /// <exception cref="InvalidDataException">The file is not a work list of this format.</exception>
    public static ShaderInventory Read(Stream input)
    {
        ArgumentNullException.ThrowIfNull(input);
        try
        {
            var document = JsonSerializer.Deserialize(input, WorkListJson.Default.WorkListDocument);
            if (document is not { Format: Format })
            {
                throw new InvalidDataException($"The shader work list is not of format {Format}.");
            }

            return new ShaderInventory(document.Identifier, new WorkListSources(document),
                document.Permutations.Select(static permutation => permutation.ToPermutation()));
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            throw new InvalidDataException($"The shader work list is damaged: {exception.Message}", exception);
        }
    }

    /// <summary>Resolves names exactly where the written inventory's provider resolved them.</summary>
    private sealed class WorkListSources : IShaderSourceProvider
    {
        private readonly Dictionary<string, WorkListSource> _byName;
        private readonly IReadOnlyDictionary<string, string> _roots;

        internal WorkListSources(WorkListDocument document)
        {
            _byName = document.Sources.ToDictionary(static source => source.Name, StringComparer.Ordinal);
            _roots = document.Roots;
        }

        /// <inheritdoc />
        public ShaderSource Load(string name, string? includingSource)
        {
            if (includingSource is null)
            {
                return _roots.TryGetValue(name, out var root)
                    ? Get(root)
                    : throw new FileNotFoundException($"The work list has no shader root '{name}'.", name);
            }

            return _byName.TryGetValue(includingSource, out var parent) &&
                   parent.Includes.TryGetValue(name, out var included)
                ? Get(included)
                : throw new FileNotFoundException($"The work list has no '{name}' for '{includingSource}'.", name);
        }

        private ShaderSource Get(string canonicalName)
        {
            return _byName.TryGetValue(canonicalName, out var source)
                ? new ShaderSource(source.Name, source.Text)
                : throw new FileNotFoundException($"The work list lacks the text of '{canonicalName}'.", canonicalName);
        }
    }
}

/// <summary>The file's content.</summary>
/// <param name="Format">The format number.</param>
/// <param name="Identifier">The inventory's identifier.</param>
/// <param name="Roots">Each root name the permutations use, to its canonical name.</param>
/// <param name="Sources">Every text once, ordered ordinally by canonical name.</param>
/// <param name="Permutations">Every permutation, ordered ordinally by key.</param>
internal sealed record WorkListDocument(int Format, string Identifier, IReadOnlyDictionary<string, string> Roots,
    WorkListSource[] Sources, WorkListPermutation[] Permutations);

/// <summary>One text and where its include directives lead.</summary>
/// <param name="Name">The canonical name.</param>
/// <param name="Text">The complete text.</param>
/// <param name="Includes">Each directive's operand to the canonical name of the included source.</param>
internal sealed record WorkListSource(string Name, string Text, IReadOnlyDictionary<string, string> Includes);

/// <summary>One definition.</summary>
/// <param name="Name">The macro's name.</param>
/// <param name="Value">Its value, or null when it is defined without one.</param>
internal sealed record WorkListDefinition(string Name, string? Value);

/// <summary>The constructor arguments of a <see cref="ShaderPermutation" />.</summary>
/// <param name="SourceName">The root source name.</param>
/// <param name="EntryPoint">The entry point.</param>
/// <param name="Stage">The stage.</param>
/// <param name="ShaderModel">The shader model.</param>
/// <param name="Options">The compile options.</param>
/// <param name="Purpose">Why the permutation exists.</param>
/// <param name="Definitions">The compiler's macros, in order.</param>
/// <param name="PrependedDefinitions">The definitions in front of the root text, in order.</param>
internal sealed record WorkListPermutation(string SourceName, string EntryPoint, ShaderStage Stage,
    ShaderModel ShaderModel, ShaderCompileOptions Options, string Purpose, WorkListDefinition[] Definitions,
    WorkListDefinition[] PrependedDefinitions)
{
    /// <summary>Copies a permutation.</summary>
    /// <param name="permutation">The permutation.</param>
    /// <returns>Its arguments.</returns>
    internal static WorkListPermutation From(ShaderPermutation permutation)
    {
        return new WorkListPermutation(permutation.SourceName, permutation.EntryPoint, permutation.Stage,
            permutation.ShaderModel, permutation.Options, permutation.Purpose, Copy(permutation.Definitions),
            Copy(permutation.PrependedDefinitions));
    }

    /// <summary>Creates the permutation again, which checks every argument.</summary>
    /// <returns>A permutation with the same key.</returns>
    internal ShaderPermutation ToPermutation()
    {
        return new ShaderPermutation(SourceName, EntryPoint, Stage, ShaderModel, Options, Purpose,
            Definitions.Select(static definition => new ShaderMacro(definition.Name, definition.Value)),
            PrependedDefinitions.Select(static definition => new ShaderMacro(definition.Name, definition.Value)));
    }

    private static WorkListDefinition[] Copy(IReadOnlyList<ShaderMacro> definitions)
    {
        return [.. definitions.Select(static macro => new WorkListDefinition(macro.Name!, macro.Definition))];
    }
}

/// <summary>The compiled JSON contract; a missing or null member makes the file damaged.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true,
    RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true, WriteIndented = true)]
[JsonSerializable(typeof(WorkListDocument))]
internal sealed partial class WorkListJson : JsonSerializerContext;
