using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Workflows;
using Slfx77.Multitool.WinUI.Localization;
using Windows.Storage.Pickers;

namespace Slfx77.Multitool.WinUI.Workflows;

/// <summary>Provides borrowed window services without owning a workflow, asset source or session.</summary>
/// <remarks>
///     Picker calls belong to the window's UI thread. The caller prevents new requests during shutdown
///     and rejects late results before changing a disposed pane or retired source. These services do not
///     coordinate window closure or cancel pending pickers. Status and diagnostic callbacks execute
///     synchronously on the calling thread; their application owner retains thread and lifetime policy.
/// </remarks>
public interface IWindowWorkflowServices
{
    /// <summary>Gets the existing localization controller borrowed from the same window.</summary>
    /// <remarks>The window retains ownership; consumers must not dispose this controller.</remarks>
    LocalizationController Localization { get; }

    /// <summary>Gets whether this window supplies a native save destination picker.</summary>
    bool SupportsSaveFilePicker => false;

    /// <summary>Gets whether this window supplies native multiple-file selection.</summary>
    bool SupportsMultipleFilePicker => false;

    /// <summary>Gets whether folder and file pickers accept a per-request native starting location.</summary>
    /// <remarks>Multiple-file requests also require <see cref="SupportsMultipleFilePicker" />.</remarks>
    bool SupportsPickerStartLocation => false;

    /// <summary>Begins an independent display scope on the captured window without owning its work.</summary>
    /// <param name="label">The original operation or phase label.</param>
    /// <param name="indeterminate">Whether a measurable total is unavailable.</param>
    /// <returns>The caller-owned display scope; disposing it never cancels processing.</returns>
    /// <exception cref="NotSupportedException">This window has no configured progress presenter.</exception>
    WindowProgressScope BeginProgress(string label, bool indeterminate = false)
    {
        throw new NotSupportedException("This window does not supply operation progress.");
    }

    /// <summary>Admits an immutable raw or resource label captured before workflow callbacks can reenter.</summary>
    /// <param name="label">The retained display expression, independent of any window or source owner.</param>
    /// <param name="indeterminate">Whether a measurable total is unavailable.</param>
    /// <returns>The caller-owned progress scope without acquiring processing or cancellation.</returns>
    /// <exception cref="NotSupportedException">This window has no configured retained progress presenter.</exception>
    WindowProgressScope BeginProgress(DocumentText label, bool indeterminate = false)
    {
        throw new NotSupportedException("This window does not supply retained operation progress.");
    }

    /// <summary>Retains a keyed progress label without recreating its scope when the language changes.</summary>
    /// <param name="key">The nonblank invariant resource key.</param>
    /// <param name="indeterminate">Whether a measurable total is unavailable.</param>
    /// <param name="arguments">Immutable display values captured before progress admission.</param>
    /// <returns>The caller-owned display scope; disposing it never cancels processing.</returns>
    /// <exception cref="NotSupportedException">This window has no configured localized progress presenter.</exception>
    WindowProgressScope BeginProgressResource(string key, bool indeterminate = false,
        params object?[] arguments)
    {
        throw new NotSupportedException("This window does not supply localized operation progress.");
    }

    /// <summary>Shows the stock folder picker owned by the window.</summary>
    /// <returns>The selected folder path, or null when the picker is dismissed.</returns>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    Task<string?> PickFolderAsync();

    /// <summary>Shows the stock folder picker with a starting-location suggestion for this request.</summary>
    /// <param name="suggestedStartLocation">The native suggestion, without changing this service's default.</param>
    /// <returns>The selected folder path, or null when the picker is dismissed.</returns>
    /// <exception cref="NotSupportedException">This window does not supply per-request starting locations.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The starting location is not a defined native picker location.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    Task<string?> PickFolderAsync(PickerLocationId suggestedStartLocation)
    {
        throw new NotSupportedException("This window does not supply per-request picker starting locations.");
    }

    /// <summary>Shows the stock file picker with the caller's native extension filters.</summary>
    /// <param name="extensions">A nonempty list of nonblank WinRT filters, such as ".gr2" or "*".</param>
    /// <returns>The selected file path, or null when the picker is dismissed.</returns>
    /// <remarks>Filters are passed unchanged to WinRT, which validates their native syntax.</remarks>
    /// <exception cref="ArgumentNullException">The filter list or a filter is null.</exception>
    /// <exception cref="ArgumentException">The list is empty or a filter is blank.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    Task<string?> PickFileAsync(IReadOnlyList<string> extensions);

    /// <summary>Shows the stock file picker with the caller's filters and a request-specific starting location.</summary>
    /// <param name="extensions">A nonempty list of nonblank WinRT filters, such as ".csv" or "*".</param>
    /// <param name="suggestedStartLocation">The native suggestion, without changing this service's default.</param>
    /// <returns>The selected file path, or null when the picker is dismissed.</returns>
    /// <remarks>Filters are passed unchanged to WinRT, which validates their native syntax.</remarks>
    /// <exception cref="NotSupportedException">This window does not supply per-request starting locations.</exception>
    /// <exception cref="ArgumentNullException">The filter list or a filter is null.</exception>
    /// <exception cref="ArgumentException">The list is empty or a filter is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The starting location is not a defined native picker location.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    Task<string?> PickFileAsync(IReadOnlyList<string> extensions, PickerLocationId suggestedStartLocation)
    {
        throw new NotSupportedException("This window does not supply per-request picker starting locations.");
    }

    /// <summary>Shows the stock multiple-file picker with the caller's native extension filters.</summary>
    /// <param name="extensions">A nonempty list of nonblank WinRT filters, such as ".csv" or "*".</param>
    /// <returns>The selected file paths in native returned order, or an empty list on dismissal.</returns>
    /// <remarks>Filters are passed unchanged to WinRT, which validates their native syntax.</remarks>
    /// <exception cref="NotSupportedException">This window does not supply multiple-file selection.</exception>
    /// <exception cref="ArgumentNullException">The filter list or a filter is null.</exception>
    /// <exception cref="ArgumentException">The list is empty or a filter is blank.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    Task<IReadOnlyList<string>> PickMultipleFilesAsync(IReadOnlyList<string> extensions)
    {
        throw new NotSupportedException("This window does not supply a multiple-file picker.");
    }

    /// <summary>Shows the stock multiple-file picker with filters and a request-specific starting location.</summary>
    /// <param name="extensions">A nonempty list of nonblank WinRT filters, such as ".csv" or "*".</param>
    /// <param name="suggestedStartLocation">The native suggestion, without changing this service's default.</param>
    /// <returns>The selected file paths in native returned order, or an empty list on dismissal.</returns>
    /// <remarks>Filters are passed unchanged to WinRT. Both picker capabilities must be available.</remarks>
    /// <exception cref="NotSupportedException">
    ///     This window does not supply multiple-file selection with per-request starting
    ///     locations.
    /// </exception>
    /// <exception cref="ArgumentNullException">The filter list or a filter is null.</exception>
    /// <exception cref="ArgumentException">The list is empty or a filter is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The starting location is not a defined native picker location.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    Task<IReadOnlyList<string>> PickMultipleFilesAsync(IReadOnlyList<string> extensions,
        PickerLocationId suggestedStartLocation)
    {
        throw new NotSupportedException(
            "This window does not supply a multiple-file picker with per-request starting locations.");
    }

    /// <summary>Selects a destination without opening or writing the output file.</summary>
    /// <param name="suggestedName">The initial file name without a directory.</param>
    /// <param name="fileTypeDescription">The localized label for the supported file extensions.</param>
    /// <param name="extensions">Nonempty native extension filters, such as ".png".</param>
    /// <param name="cancellationToken">The requesting workflow's lifetime.</param>
    /// <returns>The selected path, or null on dismissal.</returns>
    /// <exception cref="NotSupportedException">This window does not supply save picking.</exception>
    Task<string?> PickSaveFileAsync(string suggestedName, string fileTypeDescription,
        IReadOnlyList<string> extensions, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("This window does not supply a save file picker.");
    }

    /// <summary>Forwards a raw status value to the application without translating it.</summary>
    /// <param name="text">The status text; an empty string can clear the status.</param>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    void SetStatus(string text);

    /// <summary>Forwards a resource key and its values while preserving live status localization.</summary>
    /// <param name="key">The nonblank invariant status resource key.</param>
    /// <param name="arguments">Resource values, forwarded unchanged to the application's status owner.</param>
    /// <remarks>The application callback retains responsibility for capturing values it stores.</remarks>
    /// <exception cref="ArgumentNullException">The key or argument array is null.</exception>
    /// <exception cref="ArgumentException">The resource key is blank.</exception>
    void SetStatusResource(string key, params object?[] arguments);

    /// <summary>Forwards a workflow failure to the application's existing diagnostic policy.</summary>
    /// <param name="workflow">The nonblank workflow identifier used by the diagnostic sink.</param>
    /// <param name="exception">The original failure; its identity is preserved.</param>
    /// <remarks>Failures thrown by the supplied diagnostic callback propagate to its caller.</remarks>
    /// <exception cref="ArgumentNullException">The workflow or exception is null.</exception>
    /// <exception cref="ArgumentException">The workflow identifier is blank.</exception>
    void ReportFailure(string workflow, Exception exception);
}
