// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.WinUI.Operations;

/// <summary>Captures a workflow's localized export captions while retaining the shared job and native presentation owner.</summary>
/// <typeparam name="TInput">The application's captured input and output plan.</typeparam>
/// <typeparam name="TResult">The application's unchanged per-item result.</typeparam>
/// <remarks>
///     Delegates run on the controls' UI thread, only for the admission that still owns presentation.
///     They return immutable text which the existing localization controller resolves again on language changes;
///     language changes do not rerun these delegates or export processing. Delegate failures are retained as
///     native presentation failures without discarding the operation result or a failed input owner.
/// </remarks>
public sealed class ExportStatusText<TInput, TResult>
{
    /// <summary>Retains the workflow's three presentation-only caption factories.</summary>
    /// <param name="preparing">Creates the initial caption from the captured plan length.</param>
    /// <param name="progress">Creates progress text from counts accumulated before UI coalescing.</param>
    /// <param name="terminal">Creates final text from the unchanged retired result and captured plan length.</param>
    /// <exception cref="ArgumentNullException">A caption factory is null.</exception>
    public ExportStatusText(Func<int, DocumentText> preparing, Func<ExportProgressSummary, DocumentText> progress,
        Func<OperationJobResult<TInput, TResult>, int, DocumentText> terminal)
    {
        ArgumentNullException.ThrowIfNull(preparing);
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(terminal);
        Preparing = preparing;
        Progress = progress;
        Terminal = terminal;
    }

    /// <summary>Gets the initial caption factory.</summary>
    public Func<int, DocumentText> Preparing { get; }

    /// <summary>Gets the coalesced progress caption factory.</summary>
    public Func<ExportProgressSummary, DocumentText> Progress { get; }

    /// <summary>Gets the final caption factory, which can preserve application-specific per-item errors.</summary>
    public Func<OperationJobResult<TInput, TResult>, int, DocumentText> Terminal { get; }

    /// <summary>
    ///     Resolves these captions from Shared's resources using the existing window's culture and pseudo-localization
    ///     state.
    /// </summary>
    /// <remarks>
    ///     False by default so application-owned captions retain their original catalog. The choice applies
    ///     to nested resource messages as well; raw input names and diagnostic text remain untranslated.
    /// </remarks>
    public bool UseSharedCatalog { get; init; }

    /// <summary>Captures only immutable text and its catalog choice for live display updates after admission.</summary>
    /// <param name="text">The caption already produced for one preparing, progress or terminal state.</param>
    /// <returns>A renderer that borrows each current display catalog without retaining the job's caption factories.</returns>
    /// <exception cref="ArgumentNullException">The captured text or a later display catalog is null.</exception>
    internal Func<IStringCatalog, bool, string> CreateRenderer(DocumentText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var shared = UseSharedCatalog;
        return (catalog, pseudoLocalize) =>
        {
            ArgumentNullException.ThrowIfNull(catalog);
            return text.Resolve(shared ? SharedStrings.Create(catalog.Culture, pseudoLocalize) : catalog);
        };
    }
}
