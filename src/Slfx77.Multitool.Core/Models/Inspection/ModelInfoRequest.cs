using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Requests one complete model inspection while borrowing existing source and companion ownership.</summary>
public sealed class ModelInfoRequest
{
    /// <summary>Retains one exact input and bounded immutable reader/writer settings without reading the source.</summary>
    /// <param name="input">The already-resolved source occurrence and display path.</param>
    /// <param name="createCache">Creates a fresh per-read scope; the operation disposes it.</param>
    /// <param name="estimateMemory">Explains the same full-read source and companion estimate used for conversion.</param>
    /// <param name="writers">
    ///     Writer options to inspect, or null for every registered writer with defaults; empty requests
    ///     none.
    /// </param>
    /// <param name="nativeDetail">Requested native-state retention during the full read.</param>
    /// <param name="appOptions">Opaque reader options copied into a bounded snapshot.</param>
    /// <param name="companionResolver">Borrowed resolution policy; null uses the retained source.</param>
    /// <param name="resolveFidelity">
    ///     When true, prepare the source for conversion and resolve writer fidelity without output;
    ///     false retains pixel-free inspection.
    /// </param>
    /// <exception cref="ArgumentException">An option, writer identity or enumeration bound is invalid.</exception>
    public ModelInfoRequest(ModelInputItem input, Func<ModelInputItem, IModelReadCacheScope> createCache,
        Func<ModelInputItem, ModelMemoryEstimate> estimateMemory, IEnumerable<ModelConvertOptions>? writers = null,
        ModelNativeDetail nativeDetail = ModelNativeDetail.Metadata,
        IReadOnlyDictionary<string, string>? appOptions = null, ModelCompanionResolver? companionResolver = null,
        bool resolveFidelity = false)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(createCache);
        ArgumentNullException.ThrowIfNull(estimateMemory);
        if (!Enum.IsDefined(nativeDetail))
        {
            throw new ArgumentOutOfRangeException(nameof(nativeDetail));
        }

        Input = input;
        CreateCache = createCache;
        EstimateMemory = estimateMemory;
        NativeDetail = nativeDetail;
        AppOptions = ModelOptionBag.Copy(appOptions);
        CompanionResolver = companionResolver;
        ResolveFidelity = resolveFidelity;
        if (writers is null)
        {
            return;
        }

        var copy = new List<ModelConvertOptions>();
        var formats = new HashSet<string>(StringComparer.Ordinal);
        foreach (var options in writers)
        {
            if (copy.Count == ModelWriterRegistry.MaximumWriters || options is null || !formats.Add(options.Format))
            {
                throw new ArgumentException("Inspection writer options must be non-null, unique and bounded.",
                    nameof(writers));
            }

            copy.Add(options);
        }

        Writers = copy.AsReadOnly();
    }

    /// <summary>The exact borrowed source occurrence.</summary>
    public ModelInputItem Input { get; }

    /// <summary>The application factory for one fresh cache scope.</summary>
    public Func<ModelInputItem, IModelReadCacheScope> CreateCache { get; }

    /// <summary>The explained full-read estimate, evaluated before opening the full source.</summary>
    public Func<ModelInputItem, ModelMemoryEstimate> EstimateMemory { get; }

    /// <summary>The selected writer options, or null to inspect all implemented registrations with defaults.</summary>
    public IReadOnlyList<ModelConvertOptions>? Writers { get; }

    /// <summary>The native-state retention requested from the reader.</summary>
    public ModelNativeDetail NativeDetail { get; }

    /// <summary>The bounded immutable application options.</summary>
    public IReadOnlyDictionary<string, string> AppOptions { get; }

    /// <summary>The optional borrowed companion resolver.</summary>
    public ModelCompanionResolver? CompanionResolver { get; }

    /// <summary>Whether source conversion preparation and complete writer fidelity assessment are requested without output.</summary>
    public bool ResolveFidelity { get; }
}
