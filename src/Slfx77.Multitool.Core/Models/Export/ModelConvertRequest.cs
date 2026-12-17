using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Captures conversion policy and application-specific read dependencies under the caller's existing source
///     leases.
/// </summary>
/// <remarks>
///     Retain every source and companion owner until ExecuteAsync completes. Cache scopes transfer to the executor,
///     one fresh scope per item. Navigation cancellation is independent of this export token.
/// </remarks>
public sealed class ModelConvertRequest
{
    /// <summary>Composes the shared plan request with explicit per-item cache and memory policies.</summary>
    /// <param name="output">The exact metadata snapshot and output options.</param>
    /// <param name="createCache">Creates a fresh caller-independent scope; never return a shared/global cache.</param>
    /// <param name="estimateMemory">Declares source bytes and companion allowance with provenance before any full read.</param>
    /// <param name="nativeDetail">The reader's native-state retention policy.</param>
    /// <param name="appOptions">Application-specific read options, copied into a bounded immutable bag.</param>
    /// <param name="companionResolver">Optional existing resolver under the caller's retained companion owners.</param>
    /// <param name="progress">Optional compact progress; observers must not retain decoded data or block retirement.</param>
    /// <param name="reportStream">
    ///     Optional caller-owned writable stream receiving the existing detailed JSON report,
    ///     independently of an optional report file. Retain exclusive write access until execution completes; the operation
    ///     neither seeks nor closes it. Writes apply backpressure and must complete for report retirement. An unusable or
    ///     failing stream records ReportFailure while model conversion continues; failed streams may contain partial JSON.
    /// </param>
    public ModelConvertRequest(ModelOutputRequest output, Func<ModelInputItem, IModelReadCacheScope> createCache,
        Func<ModelInputItem, ModelMemoryEstimate> estimateMemory,
        ModelNativeDetail nativeDetail = ModelNativeDetail.Metadata,
        IReadOnlyDictionary<string, string>? appOptions = null, ModelCompanionResolver? companionResolver = null,
        IProgress<ModelConversionItemResult>? progress = null, Stream? reportStream = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(createCache);
        ArgumentNullException.ThrowIfNull(estimateMemory);
        if (!Enum.IsDefined(nativeDetail))
        {
            throw new ArgumentOutOfRangeException(nameof(nativeDetail));
        }

        Output = output;
        CreateCache = createCache;
        EstimateMemory = estimateMemory;
        NativeDetail = nativeDetail;
        AppOptions = ModelOptionBag.Copy(appOptions);
        CompanionResolver = companionResolver;
        Progress = progress;
        ReportStream = reportStream;
    }

    /// <summary>The immutable inputs and shared destination policy.</summary>
    public ModelOutputRequest Output { get; }

    /// <summary>The fresh per-item scope factory; the executor disposes every successfully returned scope.</summary>
    public Func<ModelInputItem, IModelReadCacheScope> CreateCache { get; }

    /// <summary>The application's explicit byte/companion estimate; unknown lengths must not be silently treated as zero.</summary>
    public Func<ModelInputItem, ModelMemoryEstimate> EstimateMemory { get; }

    /// <summary>Optional bounded source inspection, run after content recognition and before a full conversion read.</summary>
    public IModelConversionMemoryPreflight? MemoryPreflight { get; init; }

    /// <summary>The exact reader retention level.</summary>
    public ModelNativeDetail NativeDetail { get; }

    /// <summary>The immutable application option snapshot.</summary>
    public IReadOnlyDictionary<string, string> AppOptions { get; }

    /// <summary>The optional borrowed companion resolver.</summary>
    public ModelCompanionResolver? CompanionResolver { get; }

    /// <summary>The optional compact per-item observer.</summary>
    public IProgress<ModelConversionItemResult>? Progress { get; }

    /// <summary>The optional borrowed detailed JSON destination; never disposed, rewound or truncated by conversion.</summary>
    public Stream? ReportStream { get; }

    /// <summary>Combines frozen batch defaults and one input's overrides immediately before its read.</summary>
    /// <param name="input">The current planned input, including its immutable reader choices.</param>
    /// <returns>A bounded immutable option bag; absent overrides reuse the existing batch snapshot.</returns>
    /// <exception cref="ArgumentException">The combined options exceed the original per-read option budget.</exception>
    /// <remarks>
    ///     Work and temporary storage are bounded by two model-option bags. A merged-budget failure is
    ///     handled by the executor as this item's failure, without mutating options or discarding other outputs.
    /// </remarks>
    internal IReadOnlyDictionary<string, string> ReaderOptionsFor(ModelInputItem input)
    {
        if (input.ReaderOptions.Count == 0)
        {
            return AppOptions;
        }

        if (AppOptions.Count == 0)
        {
            return input.ReaderOptions;
        }

        var merged = new Dictionary<string, string>(AppOptions, StringComparer.Ordinal);
        foreach (var pair in input.ReaderOptions)
        {
            merged[pair.Key] = pair.Value;
        }

        return ModelOptionBag.Copy(merged);
    }
}
