using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Reuses existing asset-source enumeration to prepare physical/logical model input mappings without payload
///     reads.
/// </summary>
/// <remarks>
///     The source remains borrowed. Adapters open containers and interpret entry selectors; these helpers
///     preserve occurrences and common directory/output layout. The planner supplies final ordinal ordering.
/// </remarks>
public static class ModelInputExpansion
{
    /// <summary>Maps metadata beneath a source directory while excluding a nested output subtree from the returned inputs.</summary>
    /// <param name="source">The exact source already retained by the operation.</param>
    /// <param name="physicalDirectory">The physical directory corresponding to the source prefix.</param>
    /// <param name="sourcePrefix">Optional source-relative directory, or null for the source root.</param>
    /// <param name="outputDirectory">Optional output subtree to exclude before retaining input metadata.</param>
    /// <param name="cancellationToken">Cancels source enumeration and mapping.</param>
    /// <returns>Borrowed source items with explicit directory-relative output layout.</returns>
    /// <remarks>Filtering excludes returned entries; pruning enumeration traversal remains the source's responsibility.</remarks>
    public static async IAsyncEnumerable<ModelInputItem> DirectoryAsync(IAssetSource source, string physicalDirectory,
        string? sourcePrefix = null, string? outputDirectory = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        var root = ModelPathPolicy.NormalizeAbsolute(physicalDirectory);
        var prefix = AssetPath.Normalize(sourcePrefix ?? string.Empty);
        var output = outputDirectory is null ? null : ModelPathPolicy.NormalizeAbsolute(outputDirectory);
        if (output is not null && ModelPathPolicy.Comparer.Equals(root, output))
        {
            throw new ArgumentException("A directory input cannot equal its excluded output root.",
                nameof(outputDirectory));
        }

        var excludesOutput = output is not null && ModelPathPolicy.IsWithin(output, root);
        await foreach (var entry in source.EnumerateAsync(prefix, cancellationToken).WithCancellation(cancellationToken)
                           .ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relative = RelativeDescendant(entry.Reference.Path, prefix, source.PathComparer);
            if (relative.Length == 0)
            {
                continue;
            }

            var item = ModelInputItem.DirectoryFile(new ModelSourceItem(source, entry), root, relative);
            if (excludesOutput && ModelPathPolicy.IsWithin(item.PhysicalInputPath, output!))
            {
                continue;
            }

            yield return item;
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Maps selected container metadata while preserving each complete occurrence identity.</summary>
    /// <param name="source">The already-retained container source.</param>
    /// <param name="physicalContainer">The real container file used for input collisions and the output stem.</param>
    /// <param name="include">Optional application entry-selection predicate; null selects all entries.</param>
    /// <param name="sourcePrefix">Optional source enumeration directory; output entry paths remain complete.</param>
    /// <param name="explicitlyNamed">Whether non-model/unsupported selections are explicit-input failures.</param>
    /// <param name="cancellationToken">Cancels source enumeration and selection.</param>
    /// <returns>Borrowed container occurrences without loading their content.</returns>
    public static async IAsyncEnumerable<ModelInputItem> ContainerAsync(IAssetSource source, string physicalContainer,
        Func<AssetEntry, bool>? include = null, string? sourcePrefix = null, bool explicitlyNamed = false,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        var container = ModelPathPolicy.NormalizeAbsolute(physicalContainer);
        var prefix = AssetPath.Normalize(sourcePrefix ?? string.Empty);
        await foreach (var entry in source.EnumerateAsync(prefix, cancellationToken).WithCancellation(cancellationToken)
                           .ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (include is not null && !include(entry))
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            yield return ModelInputItem.ContainerEntry(new ModelSourceItem(source, entry), container,
                explicitlyNamed: explicitlyNamed);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Snapshots an asynchronous metadata expansion using the same bounded request contract as synchronous callers.</summary>
    /// <param name="inputs">The operation's borrowed metadata expansion.</param>
    /// <param name="outputPath">The model destination interpreted by the planner.</param>
    /// <param name="options">The exact conversion policy, or defaults.</param>
    /// <param name="reportPath">Optional independent JSON report path.</param>
    /// <param name="cancellationToken">Cancels enumeration before a request is returned.</param>
    /// <returns>The immutable request with normalized paths and retained source mappings.</returns>
    public static async Task<ModelOutputRequest> CreateRequestAsync(IAsyncEnumerable<ModelInputItem> inputs,
        string outputPath, ModelConvertOptions? options = null, string? reportPath = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        cancellationToken.ThrowIfCancellationRequested();
        var items = new List<ModelInputItem>();
        long characters = 0;
        await foreach (var item in inputs.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (item is null || items.Count == ModelOutputRequest.MaximumItems)
            {
                throw new ArgumentException("The model metadata expansion is null or exceeds its item budget.",
                    nameof(inputs));
            }

            characters += item.PhysicalInputPath.Length + item.RelativePath.Length + (item.InputDirectory?.Length ?? 0);
            if (characters > ModelOutputRequest.MaximumPathCharacters)
            {
                throw new ArgumentException("The model metadata expansion exceeds its path-text budget.",
                    nameof(inputs));
            }

            items.Add(item);
        }

        return new ModelOutputRequest(items, outputPath, options, reportPath, cancellationToken);
    }

    /// <summary>Removes a directory prefix at its actual source separator, preserving custom comparer semantics.</summary>
    /// <param name="path">An enumerated virtual path.</param>
    /// <param name="prefix">The normalized requested directory.</param>
    /// <param name="comparer">The retained source's path identity policy.</param>
    /// <returns>The relative descendant path, or empty for the directory entry itself.</returns>
    private static string RelativeDescendant(string path, string prefix, StringComparer comparer)
    {
        var normalized = AssetPath.Normalize(path);
        if (prefix.Length == 0)
        {
            return normalized;
        }

        if (comparer.Equals(normalized, prefix))
        {
            return string.Empty;
        }

        for (var separator = normalized.IndexOf('/');
             separator >= 0;
             separator = normalized.IndexOf('/', separator + 1))
        {
            if (comparer.Equals(normalized[..separator], prefix))
            {
                return normalized[(separator + 1)..];
            }
        }

        throw new InvalidDataException("The source enumerated an asset outside the requested model directory.");
    }
}
