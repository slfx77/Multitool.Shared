// Owned AWE window-helper adaptation under 0BSD; donor provenance is in NOTICE.md.

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Workflows;
using Windows.Storage.Pickers;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Slfx77.Multitool.WinUI.Localization;
using WinRT.Interop;
using FileSavePicker = Microsoft.Windows.Storage.Pickers.FileSavePicker;

namespace Slfx77.Multitool.WinUI.Workflows;

/// <summary>Binds native pickers and application callbacks to one existing window.</summary>
/// <remarks>
///     Construct on the window's UI thread after its native handle exists. The handle and dispatcher
///     are captured once; no later active-window lookup or source ownership is added. When supplied, the
///     window-owned progress controller borrows this window's language and detaches its listener on retirement.
///     The application owns window, localization and callback lifetimes, prevents requests during
///     shutdown and handles pending picker completion before using or retiring its workflow owners.
///     This service neither closes the window nor disposes any borrowed owner.
/// </remarks>
public sealed class WindowWorkflowServices : IWindowWorkflowServices
{
    private readonly DispatcherQueue _dispatcher;
    private readonly WindowProgressController? _progress;
    private readonly Action<string, Exception> _reportFailure;
    private readonly Action<string> _setStatus;
    private readonly Action<string, object?[]> _setStatusResource;
    private readonly PickerLocationId? _suggestedStartLocation;
    private readonly nint _windowHandle;

    /// <summary>Captures one native picker owner and borrows its existing application services.</summary>
    /// <param name="window">The live window whose native handle will own every picker.</param>
    /// <param name="localization">The existing controller owned by that window.</param>
    /// <param name="setStatus">Receives raw status text synchronously on the calling thread.</param>
    /// <param name="setStatusResource">Receives the original resource key and values without translation.</param>
    /// <param name="reportFailure">Receives the workflow identifier and original failure.</param>
    /// <exception cref="ArgumentNullException">Any borrowed owner or callback is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Construction is off the window's UI thread or its native handle is
    ///     unavailable.
    /// </exception>
    public WindowWorkflowServices(Window window, LocalizationController localization,
        Action<string> setStatus, Action<string, object?[]> setStatusResource,
        Action<string, Exception> reportFailure)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(setStatus);
        ArgumentNullException.ThrowIfNull(setStatusResource);
        ArgumentNullException.ThrowIfNull(reportFailure);

        _dispatcher = window.DispatcherQueue;
        VerifyPickerThread();
        _windowHandle = WindowNative.GetWindowHandle(window);
        if (_windowHandle == 0)
        {
            throw new InvalidOperationException("Window workflow services require an existing native window handle.");
        }

        Localization = localization;
        _setStatus = setStatus;
        _setStatusResource = setStatusResource;
        _reportFailure = reportFailure;
    }

    /// <summary>Captures native window services with a suggested starting location for file and folder pickers.</summary>
    /// <param name="window">The live window whose native handle will own every picker.</param>
    /// <param name="localization">The existing controller owned by that window.</param>
    /// <param name="setStatus">Receives raw status text synchronously on the calling thread.</param>
    /// <param name="setStatusResource">Receives the original resource key and values without translation.</param>
    /// <param name="reportFailure">Receives the workflow identifier and original failure.</param>
    /// <param name="suggestedStartLocation">The native starting-location suggestion applied to file and folder pickers.</param>
    /// <remarks>
    ///     This overload changes neither save picking nor borrowed owner lifetimes. Existing constructors retain the
    ///     native picker's default location policy.
    /// </remarks>
    /// <exception cref="ArgumentNullException">A borrowed owner or callback is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The starting location is not a defined native picker location.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Construction is off the window's UI thread or its native handle is
    ///     unavailable.
    /// </exception>
    public WindowWorkflowServices(Window window, LocalizationController localization,
        Action<string> setStatus, Action<string, object?[]> setStatusResource,
        Action<string, Exception> reportFailure, PickerLocationId suggestedStartLocation)
        : this(window, localization, setStatus, setStatusResource, reportFailure)
    {
        if (!Enum.IsDefined(suggestedStartLocation))
        {
            throw new ArgumentOutOfRangeException(nameof(suggestedStartLocation), suggestedStartLocation,
                "The picker starting location is not defined.");
        }

        _suggestedStartLocation = suggestedStartLocation;
    }

    /// <summary>Borrows this window's progress owner and configures its existing live display language.</summary>
    /// <param name="window">The existing native picker owner.</param>
    /// <param name="localization">Its existing localization controller.</param>
    /// <param name="setStatus">The original raw status callback.</param>
    /// <param name="setStatusResource">The original keyed status callback.</param>
    /// <param name="reportFailure">The original diagnostic callback.</param>
    /// <param name="progress">The window-owned progress registry; the window retains disposal responsibility.</param>
    /// <exception cref="ArgumentNullException">A required borrowed dependency is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     The native window is unavailable, on another thread, or the progress owner
    ///     uses another language service.
    /// </exception>
    public WindowWorkflowServices(Window window, LocalizationController localization,
        Action<string> setStatus, Action<string, object?[]> setStatusResource,
        Action<string, Exception> reportFailure, WindowProgressController progress)
        : this(window, localization, setStatus, setStatusResource, reportFailure)
    {
        ArgumentNullException.ThrowIfNull(progress);
        progress.ConfigureLanguage(localization.Language);
        _progress = progress;
    }

    /// <summary>Delegates display admission to the captured registry without acquiring a job or source.</summary>
    /// <param name="label">The original operation label.</param>
    /// <param name="indeterminate">Whether the operation currently has no measurable total.</param>
    /// <returns>The operation's independently disposable display scope.</returns>
    /// <exception cref="NotSupportedException">The existing constructor supplied no progress presenter.</exception>
    /// <remarks>A retired progress owner returns an inert scope without retaining the window.</remarks>
    public WindowProgressScope BeginProgress(string label, bool indeterminate = false)
    {
        return (_progress ?? throw new NotSupportedException("This window does not supply operation progress."))
            .Begin(label, indeterminate);
    }

    /// <summary>Delegates an already captured display expression to the existing window's progress owner.</summary>
    /// <param name="label">An immutable raw or resource label captured before reentrant workflow callbacks.</param>
    /// <param name="indeterminate">Whether the operation currently has no measurable total.</param>
    /// <returns>The operation's independently disposable display scope.</returns>
    /// <exception cref="NotSupportedException">The existing constructor supplied no progress presenter.</exception>
    /// <exception cref="ArgumentNullException">The display expression is null.</exception>
    public WindowProgressScope BeginProgress(DocumentText label, bool indeterminate = false)
    {
        return (_progress ?? throw new NotSupportedException("This window does not supply operation progress."))
            .Begin(label, indeterminate);
    }

    /// <summary>Retains a resource label in the existing progress owner for immediate language updates.</summary>
    /// <param name="key">The nonblank invariant progress resource key.</param>
    /// <param name="indeterminate">Whether the operation currently has no measurable total.</param>
    /// <param name="arguments">Immutable display values copied before admitting the scope.</param>
    /// <returns>The independently disposable display scope without owning processing or cancellation.</returns>
    /// <exception cref="NotSupportedException">The existing constructor supplied no progress presenter.</exception>
    /// <exception cref="ArgumentException">The key or retained arguments are invalid.</exception>
    /// <remarks>The borrowed progress controller, not this service, owns language-listener retirement.</remarks>
    public WindowProgressScope BeginProgressResource(string key, bool indeterminate = false,
        params object?[] arguments)
    {
        return (_progress ?? throw new NotSupportedException("This window does not supply operation progress."))
            .BeginResource(key, indeterminate, arguments);
    }

    /// <summary>Gets the borrowed localization controller without transferring its ownership.</summary>
    public LocalizationController Localization { get; }

    /// <summary>Shows a stock folder picker using the captured HWND and the existing wildcard filter.</summary>
    /// <returns>The selected folder path, or null when the picker is dismissed.</returns>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    public async Task<string?> PickFolderAsync()
    {
        var picker = CreateFolderPicker(_suggestedStartLocation);
        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
    }

    /// <summary>Shows the stock folder picker with a starting-location suggestion for this request.</summary>
    /// <param name="suggestedStartLocation">The native suggestion, without changing the constructor's default.</param>
    /// <returns>The selected folder path, or null when the picker is dismissed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The starting location is not a defined native picker location.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    public async Task<string?> PickFolderAsync(PickerLocationId suggestedStartLocation)
    {
        var picker = CreateFolderPicker(suggestedStartLocation);
        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
    }

    /// <summary>Shows a stock file picker without changing the caller's extension filters.</summary>
    /// <param name="extensions">A nonempty list of nonblank native file filters.</param>
    /// <returns>The selected file path, or null when the picker is dismissed.</returns>
    /// <remarks>WinRT validates extension syntax. The caller retains source-opening and format-admission policy.</remarks>
    /// <exception cref="ArgumentNullException">The filter list or a filter is null.</exception>
    /// <exception cref="ArgumentException">The list is empty or a filter is blank.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    public async Task<string?> PickFileAsync(IReadOnlyList<string> extensions)
    {
        var picker = CreateFilePicker(extensions, _suggestedStartLocation);
        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    /// <summary>Shows the stock file picker with filters and a starting-location suggestion for this request.</summary>
    /// <param name="extensions">A nonempty list of nonblank native file filters.</param>
    /// <param name="suggestedStartLocation">The native suggestion, without changing the constructor's default.</param>
    /// <returns>The selected file path, or null when the picker is dismissed.</returns>
    /// <remarks>WinRT validates extension syntax. The caller retains source-opening and format-admission policy.</remarks>
    /// <exception cref="ArgumentNullException">The filter list or a filter is null.</exception>
    /// <exception cref="ArgumentException">The list is empty or a filter is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The starting location is not a defined native picker location.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    public async Task<string?> PickFileAsync(IReadOnlyList<string> extensions, PickerLocationId suggestedStartLocation)
    {
        var picker = CreateFilePicker(extensions, suggestedStartLocation);
        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    /// <summary>Gets the multiple-file selection capability supplied by this native window owner.</summary>
    public bool SupportsMultipleFilePicker => true;

    /// <summary>Gets whether native folder and file pickers accept a starting location for each request.</summary>
    public bool SupportsPickerStartLocation => true;

    /// <summary>Shows the stock multiple-file picker using the constructor's starting-location policy.</summary>
    /// <param name="extensions">A nonempty list of nonblank native file filters.</param>
    /// <returns>The selected paths in native returned order, or an empty list on dismissal.</returns>
    /// <remarks>WinRT validates extension syntax. Filters and returned selection order are preserved.</remarks>
    /// <exception cref="ArgumentNullException">The filter list or a filter is null.</exception>
    /// <exception cref="ArgumentException">The list is empty or a filter is blank.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    public Task<IReadOnlyList<string>> PickMultipleFilesAsync(IReadOnlyList<string> extensions)
    {
        return PickMultipleFilesCoreAsync(extensions, _suggestedStartLocation);
    }

    /// <summary>Shows the stock multiple-file picker with filters and a request-specific starting location.</summary>
    /// <param name="extensions">A nonempty list of nonblank native file filters.</param>
    /// <param name="suggestedStartLocation">The native suggestion, without changing the constructor's default.</param>
    /// <returns>The selected paths in native returned order, or an empty list on dismissal.</returns>
    /// <remarks>WinRT validates extension syntax. Filters and returned selection order are preserved.</remarks>
    /// <exception cref="ArgumentNullException">The filter list or a filter is null.</exception>
    /// <exception cref="ArgumentException">The list is empty or a filter is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The starting location is not a defined native picker location.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    public Task<IReadOnlyList<string>> PickMultipleFilesAsync(IReadOnlyList<string> extensions,
        PickerLocationId suggestedStartLocation)
    {
        return PickMultipleFilesCoreAsync(extensions, suggestedStartLocation);
    }

    /// <summary>Gets the save capability supplied by this native window owner.</summary>
    public bool SupportsSaveFilePicker => true;

    /// <summary>Shows the stock desktop save picker without creating or truncating the selected file.</summary>
    /// <param name="suggestedName">The initial file name without a directory.</param>
    /// <param name="fileTypeDescription">The localized label for this format.</param>
    /// <param name="extensions">A nonempty collection of native extension filters.</param>
    /// <param name="cancellationToken">Cancels the native operation when its workflow retires.</param>
    /// <returns>The selected path, or null on dismissal.</returns>
    /// <exception cref="ArgumentException">A required string or extension collection is empty.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    /// <exception cref="OperationCanceledException">The requesting workflow is canceled.</exception>
    public async Task<string?> PickSaveFileAsync(string suggestedName, string fileTypeDescription,
        IReadOnlyList<string> extensions, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(suggestedName);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileTypeDescription);
        ArgumentNullException.ThrowIfNull(extensions);
        if (extensions.Count == 0)
        {
            throw new ArgumentException("At least one file extension filter is required.", nameof(extensions));
        }

        var filters = new List<string>(extensions.Count);
        foreach (var extension in extensions)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(extension, nameof(extensions));
            filters.Add(extension);
        }

        VerifyPickerThread();
        cancellationToken.ThrowIfCancellationRequested();
        var picker = new FileSavePicker(
            Win32Interop.GetWindowIdFromWindow(_windowHandle))
        {
            SuggestedFileName = suggestedName,
            DefaultFileExtension = filters[0]
        };
        picker.FileTypeChoices.Add(fileTypeDescription, filters);
        var file = await picker.PickSaveFileAsync().AsTask(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return file?.Path;
    }

    /// <summary>Passes raw status text to the borrowed callback without dispatching or translating it.</summary>
    /// <param name="text">The status text; an empty string can clear the status.</param>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public void SetStatus(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _setStatus(text);
    }

    /// <summary>Preserves the application's live resource status and original argument values.</summary>
    /// <param name="key">The nonblank invariant resource key.</param>
    /// <param name="arguments">Values forwarded unchanged; the application captures any values it retains.</param>
    /// <exception cref="ArgumentNullException">The key or argument array is null.</exception>
    /// <exception cref="ArgumentException">The resource key is blank.</exception>
    public void SetStatusResource(string key, params object?[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(arguments);
        _setStatusResource(key, arguments);
    }

    /// <summary>Calls the application's diagnostic sink inline, preserving the original exception.</summary>
    /// <param name="workflow">The nonblank workflow identifier.</param>
    /// <param name="exception">The observed failure.</param>
    /// <remarks>A throwing diagnostic sink propagates its failure; this service supplies no fallback policy.</remarks>
    /// <exception cref="ArgumentNullException">The workflow or exception is null.</exception>
    /// <exception cref="ArgumentException">The workflow identifier is blank.</exception>
    public void ReportFailure(string workflow, Exception exception)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflow);
        ArgumentNullException.ThrowIfNull(exception);
        _reportFailure(workflow, exception);
    }

    /// <summary>Creates a folder picker owned by the captured window with the existing wildcard filter.</summary>
    /// <param name="suggestedStartLocation">The optional native suggestion; null preserves the native default.</param>
    /// <returns>The initialized picker, ready for a single-folder request.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The supplied location is not defined.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    private FolderPicker CreateFolderPicker(PickerLocationId? suggestedStartLocation)
    {
        VerifyPickerThread();
        VerifyPickerStartLocation(suggestedStartLocation);
        var picker = new FolderPicker();
        if (suggestedStartLocation is { } startLocation)
        {
            picker.SuggestedStartLocation = startLocation;
        }

        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, _windowHandle);
        return picker;
    }

    /// <summary>Creates an owned file picker while retaining the original filter-validation precedence.</summary>
    /// <param name="extensions">The caller's unchanged native filters, in their original order.</param>
    /// <param name="suggestedStartLocation">The optional native suggestion; null preserves the native default.</param>
    /// <returns>The initialized picker for either single-file or multiple-file selection.</returns>
    /// <remarks>Null or empty collections fail before thread verification; individual filters fail afterward.</remarks>
    /// <exception cref="ArgumentNullException">The filter list or a filter is null.</exception>
    /// <exception cref="ArgumentException">The list is empty or a filter is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The supplied location is not defined.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    private FileOpenPicker CreateFilePicker(IReadOnlyList<string> extensions, PickerLocationId? suggestedStartLocation)
    {
        ArgumentNullException.ThrowIfNull(extensions);
        if (extensions.Count == 0)
        {
            throw new ArgumentException("At least one file extension filter is required.", nameof(extensions));
        }

        VerifyPickerThread();
        VerifyPickerStartLocation(suggestedStartLocation);
        var picker = new FileOpenPicker();
        if (suggestedStartLocation is { } startLocation)
        {
            picker.SuggestedStartLocation = startLocation;
        }

        foreach (var extension in extensions)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(extension, nameof(extensions));
            picker.FileTypeFilter.Add(extension);
        }

        InitializeWithWindow.Initialize(picker, _windowHandle);
        return picker;
    }

    /// <summary>Copies the stock picker's selected paths without sorting or dropping selected files.</summary>
    /// <param name="extensions">The caller's unchanged native extension filters.</param>
    /// <param name="suggestedStartLocation">The constructor default or this request's native suggestion.</param>
    /// <returns>A path list in native returned order, including an empty list on dismissal.</returns>
    /// <exception cref="ArgumentNullException">The filter list or a filter is null.</exception>
    /// <exception cref="ArgumentException">The list is empty or a filter is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The supplied location is not defined.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the owning UI thread.</exception>
    private async Task<IReadOnlyList<string>> PickMultipleFilesCoreAsync(IReadOnlyList<string> extensions,
        PickerLocationId? suggestedStartLocation)
    {
        var picker = CreateFilePicker(extensions, suggestedStartLocation);
        var files = await picker.PickMultipleFilesAsync();
        if (files.Count == 0)
        {
            return Array.Empty<string>();
        }

        var paths = new string[files.Count];
        for (var index = 0; index < files.Count; index++)
        {
            paths[index] = files[index].Path;
        }

        return paths;
    }

    /// <summary>Rejects undefined native starting locations while allowing an unchanged native default.</summary>
    /// <param name="suggestedStartLocation">The optional starting-location suggestion.</param>
    /// <exception cref="ArgumentOutOfRangeException">The supplied location is not defined.</exception>
    private static void VerifyPickerStartLocation(PickerLocationId? suggestedStartLocation)
    {
        if (suggestedStartLocation is { } startLocation && !Enum.IsDefined(startLocation))
        {
            throw new ArgumentOutOfRangeException(nameof(suggestedStartLocation), startLocation,
                "The picker starting location is not defined.");
        }
    }

    /// <summary>Rejects cross-thread native picker construction and invocation.</summary>
    /// <exception cref="InvalidOperationException">The caller does not own the captured UI dispatcher.</exception>
    private void VerifyPickerThread()
    {
        if (!_dispatcher.HasThreadAccess)
        {
            throw new InvalidOperationException(
                "Window workflow pickers must be created and invoked on their owning UI thread.");
        }
    }
}
