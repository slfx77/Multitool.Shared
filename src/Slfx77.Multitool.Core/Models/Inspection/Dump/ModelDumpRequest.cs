// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Captures one exact model dump while borrowing its source and UTF-8 output ownership.</summary>
public sealed class ModelDumpRequest
{
    /// <summary>Requests inspection and snapshots options without opening input, allocating a cache or writing output.</summary>
    /// <param name="input">The exact occurrence retained by the caller through execution and failed cleanup.</param>
    /// <param name="output">An exclusively borrowed writable stream, left open even after partial output or failure.</param>
    /// <param name="createCache">Creates one fresh scope for the admitted full read.</param>
    /// <param name="estimateMemory">Accounts for the full read and companions under the ordinary memory policy.</param>
    /// <param name="includeNative">Requests full native bytes instead of metadata-only native retention.</param>
    /// <param name="appOptions">Opaque reader choices copied into a bounded immutable snapshot.</param>
    /// <param name="companionResolver">Optional borrowed companion policy; null uses the retained source.</param>
    /// <exception cref="ArgumentException">The output is not writable or the option bag exceeds its limits.</exception>
    public ModelDumpRequest(ModelInputItem input, Stream output,
        Func<ModelInputItem, IModelReadCacheScope> createCache,
        Func<ModelInputItem, ModelMemoryEstimate> estimateMemory, bool includeNative = false,
        IReadOnlyDictionary<string, string>? appOptions = null, ModelCompanionResolver? companionResolver = null)
        : this(input, output, createCache, estimateMemory, ModelReadPurpose.Inspection, includeNative,
            appOptions, companionResolver)
    {
    }

    /// <summary>Requests explicit inspection or conversion source state through the same admitted read lifetime.</summary>
    /// <param name="input">The exact occurrence retained by the caller through execution and failed cleanup.</param>
    /// <param name="output">An exclusively borrowed writable stream, left open even after partial output or failure.</param>
    /// <param name="createCache">Creates one fresh scope for the admitted full read.</param>
    /// <param name="estimateMemory">Accounts for the selected read, including conversion image resources and companions.</param>
    /// <param name="purpose">Inspection without pixel decoding, or the complete source state prepared for conversion.</param>
    /// <param name="includeNative">Requests full native bytes independently of the selected read purpose.</param>
    /// <param name="appOptions">Opaque reader choices copied into a bounded immutable snapshot.</param>
    /// <param name="companionResolver">Optional borrowed companion policy; null uses the retained source.</param>
    /// <exception cref="ArgumentOutOfRangeException">The purpose is Preview or an undefined value.</exception>
    /// <exception cref="ArgumentException">The output is not writable or the option bag exceeds its limits.</exception>
    public ModelDumpRequest(ModelInputItem input, Stream output,
        Func<ModelInputItem, IModelReadCacheScope> createCache,
        Func<ModelInputItem, ModelMemoryEstimate> estimateMemory, ModelReadPurpose purpose, bool includeNative = false,
        IReadOnlyDictionary<string, string>? appOptions = null, ModelCompanionResolver? companionResolver = null)
    {
        if (purpose is not (ModelReadPurpose.Inspection or ModelReadPurpose.Conversion))
        {
            throw new ArgumentOutOfRangeException(nameof(purpose), purpose,
                "Model dumps support only Inspection or Conversion read purposes.");
        }

        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(createCache);
        ArgumentNullException.ThrowIfNull(estimateMemory);
        if (!output.CanWrite)
        {
            throw new ArgumentException("The model dump destination must be writable.", nameof(output));
        }

        Input = input;
        Output = output;
        CreateCache = createCache;
        EstimateMemory = estimateMemory;
        Purpose = purpose;
        IncludeNative = includeNative;
        AppOptions = ModelOptionBag.Copy(appOptions);
        CompanionResolver = companionResolver;
    }

    /// <summary>The exact borrowed input occurrence; the operation never disposes its source owner.</summary>
    public ModelInputItem Input { get; }

    /// <summary>The borrowed UTF-8 destination, never closed, rewound or truncated by the operation.</summary>
    public Stream Output { get; }

    /// <summary>The fresh exclusively acquired cache factory.</summary>
    public Func<ModelInputItem, IModelReadCacheScope> CreateCache { get; }

    /// <summary>The explained complete selected-purpose source, decoded-resource and companion estimate.</summary>
    public Func<ModelInputItem, ModelMemoryEstimate> EstimateMemory { get; }

    /// <summary>The explicit source-read purpose, independent of native detail and subsequent writer admission.</summary>
    public ModelReadPurpose Purpose { get; }

    /// <summary>Whether the reader must retain full native bytes alongside its typed metadata.</summary>
    public bool IncludeNative { get; }

    /// <summary>The corresponding reader retention level; all returned native state is serialized.</summary>
    public ModelNativeDetail NativeDetail => IncludeNative ? ModelNativeDetail.Full : ModelNativeDetail.Metadata;

    /// <summary>The owned bounded reader-option snapshot.</summary>
    public IReadOnlyDictionary<string, string> AppOptions { get; }

    /// <summary>The optional borrowed companion resolver.</summary>
    public ModelCompanionResolver? CompanionResolver { get; }
}
