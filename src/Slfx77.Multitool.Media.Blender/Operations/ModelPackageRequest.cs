// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Media.Blender.Operations;

/// <summary>Requests one Blender inspection package while borrowing the exact source and companion ownership.</summary>
public sealed class ModelPackageRequest
{
    /// <summary>Captures bounded immutable options and a safe destination without reading or locating external tools.</summary>
    /// <param name="input">The already-retained input occurrence and its physical file or container identity.</param>
    /// <param name="outputPath">An absolute .zip destination, distinct from the physical input.</param>
    /// <param name="createCache">Creates one fresh cache owned and retired by the operation.</param>
    /// <param name="estimateMemory">Explains the complete source and companion allocation estimate.</param>
    /// <param name="options">Immutable Blender conversion policy; null selects blend with no overwrite and scale one.</param>
    /// <param name="nativeDetail">The native-state retention requested during the conversion read.</param>
    /// <param name="appOptions">Opaque reader settings copied into a bounded owned snapshot.</param>
    /// <param name="companionResolver">Borrowed companion policy; null uses the retained source.</param>
    /// <param name="progress">Borrowed progress reported before publication, never afterward.</param>
    /// <exception cref="ArgumentException">The destination, format, native detail or option bag is invalid.</exception>
    /// <remarks>
    ///     Input/output identity follows the shared lexical path policy; it does not resolve filesystem links.
    ///     Existing source leases must outlive execution and any returned failed-retirement handles.
    /// </remarks>
    public ModelPackageRequest(ModelInputItem input, string outputPath,
        Func<ModelInputItem, IModelReadCacheScope> createCache,
        Func<ModelInputItem, ModelMemoryEstimate> estimateMemory, ModelConvertOptions? options = null,
        ModelNativeDetail nativeDetail = ModelNativeDetail.Metadata,
        IReadOnlyDictionary<string, string>? appOptions = null, ModelCompanionResolver? companionResolver = null,
        IProgress<ModelWriteProgress>? progress = null)
        : this(input, outputPath, createCache, estimateMemory, options, nativeDetail, appOptions, companionResolver,
            progress, null)
    {
    }

    /// <summary>Optionally borrows an exact original-source destination written before writer planning.</summary>
    /// <param name="input">The exact source occurrence retained through execution and failed retirement.</param>
    /// <param name="outputPath">The absolute ZIP destination, distinct from the input and snapshot.</param>
    /// <param name="createCache">Creates the same single admitted read scope.</param>
    /// <param name="estimateMemory">Accounts for reading, companions and streaming serialization.</param>
    /// <param name="options">Blender policy; null retains the ordinary defaults.</param>
    /// <param name="nativeDetail">The original read's native retention, independent of snapshot capture.</param>
    /// <param name="appOptions">Opaque reader choices copied into the existing bounded snapshot.</param>
    /// <param name="companionResolver">The original borrowed companion resolver.</param>
    /// <param name="progress">The existing prepublication progress observer.</param>
    /// <param name="sourceSnapshotOutput">
    ///     Null disables capture; otherwise an exclusively borrowed writable stream distinct from every input,
    ///     companion and output. A valid distinct destination is never sought, truncated or closed by the operation.
    ///     Partial bytes may remain on failure. An invalid alias of the owned input still undergoes input retirement.
    /// </param>
    /// <remarks>
    ///     All arguments are required in this overload to retain the original constructor's binary signature and
    ///     positional null/default calls. Snapshot bytes qualify a pair only after Converted/exit 0 and successful
    ///     caller-owned sidecar publication. Opaque stream aliases and filesystem links remain caller responsibilities.
    ///     Cancellation is cooperative; arbitrary synchronous Write/Flush calls cannot be forcibly interrupted.
    /// </remarks>
    /// <exception cref="ArgumentException">The ordinary request or snapshot capability/known path identity is invalid.</exception>
    public ModelPackageRequest(ModelInputItem input, string outputPath,
        Func<ModelInputItem, IModelReadCacheScope> createCache,
        Func<ModelInputItem, ModelMemoryEstimate> estimateMemory, ModelConvertOptions? options,
        ModelNativeDetail nativeDetail, IReadOnlyDictionary<string, string>? appOptions,
        ModelCompanionResolver? companionResolver, IProgress<ModelWriteProgress>? progress,
        Stream? sourceSnapshotOutput)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(createCache);
        ArgumentNullException.ThrowIfNull(estimateMemory);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (!Path.IsPathFullyQualified(outputPath) ||
            !StringComparer.OrdinalIgnoreCase.Equals(Path.GetExtension(outputPath), ".zip"))
        {
            throw new ArgumentException("A model package requires an absolute .zip destination.", nameof(outputPath));
        }

        var destination = ModelPathPolicy.NormalizeAbsolute(outputPath);
        if (ModelPathPolicy.Comparer.Equals(destination, input.PhysicalInputPath))
        {
            throw new ArgumentException("The model package destination aliases its physical input.",
                nameof(outputPath));
        }

        var selected = options ?? new ModelConvertOptions("blend");
        if (!StringComparer.Ordinal.Equals(selected.Format, "blend"))
        {
            throw new ArgumentException("A model package requires the blend writer format.", nameof(options));
        }

        if (!Enum.IsDefined(nativeDetail))
        {
            throw new ArgumentOutOfRangeException(nameof(nativeDetail));
        }

        Input = input;
        OutputPath = destination;
        CreateCache = createCache;
        EstimateMemory = estimateMemory;
        Options = selected;
        NativeDetail = nativeDetail;
        AppOptions = ModelOptionBag.Copy(appOptions);
        CompanionResolver = companionResolver;
        Progress = progress;
        SourceSnapshotOutput = sourceSnapshotOutput;
        ValidateSourceSnapshotOutput();
    }

    /// <summary>The exact borrowed occurrence; the operation never disposes its source owner.</summary>
    public ModelInputItem Input { get; }

    /// <summary>The normalized absolute .zip destination, checked against the physical input before any skip.</summary>
    public string OutputPath { get; }

    /// <summary>The factory supplying one exclusively acquired cache per complete read.</summary>
    public Func<ModelInputItem, IModelReadCacheScope> CreateCache { get; }

    /// <summary>The explained full-read estimate evaluated before memory admission.</summary>
    public Func<ModelInputItem, ModelMemoryEstimate> EstimateMemory { get; }

    /// <summary>The immutable Blender planning, scale, layer and overwrite policy.</summary>
    public ModelConvertOptions Options { get; }

    /// <summary>The requested native-state retention.</summary>
    public ModelNativeDetail NativeDetail { get; }

    /// <summary>The bounded owned reader-option snapshot.</summary>
    public IReadOnlyDictionary<string, string> AppOptions { get; }

    /// <summary>The borrowed optional companion resolver.</summary>
    public ModelCompanionResolver? CompanionResolver { get; }

    /// <summary>The borrowed prepublication progress sink.</summary>
    public IProgress<ModelWriteProgress>? Progress { get; }

    /// <summary>The optional borrowed original-source destination; never an output-package-derived oracle.</summary>
    public Stream? SourceSnapshotOutput { get; }

    /// <summary>Rechecks mutable stream capability and identifiable lexical aliases before operation side effects.</summary>
    internal void ValidateSourceSnapshotOutput()
    {
        ValidateSourceSnapshotOutput(SourceSnapshotOutput, Input, OutputPath);
    }

    /// <summary>Preserves the original argument name while sharing construction and execution capability checks.</summary>
    private static void ValidateSourceSnapshotOutput(Stream? sourceSnapshotOutput, ModelInputItem input,
        string outputPath)
    {
        if (sourceSnapshotOutput is not { } output)
        {
            return;
        }

        if (!output.CanWrite)
        {
            throw new ArgumentException("The original source snapshot destination must be writable.",
                nameof(sourceSnapshotOutput));
        }

        if (output is not FileStream file || !Path.IsPathFullyQualified(file.Name))
        {
            return;
        }

        var path = ModelPathPolicy.NormalizeAbsolute(file.Name);
        if (ModelPathPolicy.Comparer.Equals(path, input.PhysicalInputPath) ||
            ModelPathPolicy.Comparer.Equals(path, outputPath))
        {
            throw new ArgumentException("The original source snapshot destination aliases the input or package output.",
                nameof(sourceSnapshotOutput));
        }
    }
}
