using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Owns the shared visual state of one virtualized thumbnail tile.</summary>
public abstract class ThumbnailTile : INotifyPropertyChanged
{
    private readonly string _displayName = string.Empty;
    private bool _broken;
    private IStringCatalog _catalog = SharedStrings.Create();
    private bool _isChecked;
    private bool _isRealized;
    private Func<bool?>? _readExportCheck;
    private object? _requestIdentity;
    private object? _sessionIdentity;
    private Action<bool>? _writeExportCheck;

    /// <summary>
    ///     The source's display label, or the current-language expression supplied through <see cref="DisplayNameText" />
    ///     .
    /// </summary>
    /// <remarks>
    ///     The original required string remains the fallback when no expression is supplied. Neither value is a source
    ///     identity.
    /// </remarks>
    public required string DisplayName
    {
        get => DisplayNameText?.Resolve(_catalog) ?? _displayName;
        init => _displayName = value;
    }

    /// <summary>An optional immutable name expression resolved by the tile's current display catalog.</summary>
    /// <remarks>Language changes refresh this label without replacing artwork, source identity or selection.</remarks>
    public DocumentText? DisplayNameText { get; init; }

    /// <summary>Format-owned metadata displayed below the tile.</summary>
    public abstract string Caption { get; }

    /// <summary>Fuller metadata for the native list row; compact thumbnail captions remain independent.</summary>
    public virtual string ListCaption => Caption;

    /// <summary>Whether a realized thumbnail should request source artwork.</summary>
    /// <remarks>Return false when artwork is intentionally unavailable; this is not a decoding failure.</remarks>
    public virtual bool CanRequestThumbnail => true;

    /// <summary>Whether this adapter exposes an export check independently of preview focus.</summary>
    /// <remarks>
    ///     Bind an existing selection owner with <see cref="BindExportCheck" />, or override this property for a
    ///     specialized adapter.
    /// </remarks>
    public virtual bool CanCheck => _readExportCheck is not null;

    /// <summary>The adapter's export check, retained when the tile is filtered, recycled or changes layout.</summary>
    /// <remarks>
    ///     On the owning UI thread, forwards bound state to the existing selection owner; otherwise retains standalone
    ///     state. The gallery never selects a preview here.
    /// </remarks>
    public virtual bool IsChecked
    {
        get => _readExportCheck is { } read ? read() == true : _isChecked;
        set
        {
            if (ExportCheckState == value) return;
            if (_writeExportCheck is { } write) write(value);
            else _isChecked = value;
            NotifyCheckStateChanged();
        }
    }

    /// <summary>The native nullable check state; mixed recursive groups remain distinct from unchecked leaves.</summary>
    /// <remarks>Unbound adapters retain their existing IsChecked overrides. Reading does not change preview focus.</remarks>
    public virtual bool? ExportCheckState => _readExportCheck is { } read ? read() : IsChecked;

    /// <summary>Shows an optional native check control without reserving space for unsupported adapters.</summary>
    public Visibility CheckVisibility => CanCheck ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The format's intentional no-artwork marker, before any actual decoding failure.</summary>
    public virtual string NoArtworkGlyph => "\uE91B";

    /// <summary>Full row metadata, including untruncated names and paths, for native tooltips and assistive technology.</summary>
    public virtual string Metadata => string.Join(Environment.NewLine,
        new[] { DisplayName, ListCaption, Badge }.Where(value => value.Length > 0));

    /// <summary>Full adapter metadata followed by current-language diagnostics for native tooltips and assistive technology.</summary>
    public string PresentationMetadata => Diagnostics.Count == 0
        ? Metadata
        : string.Join(Environment.NewLine,
            new[] { Metadata }.Concat(Diagnostics.Select(message => message.Resolve(_catalog)))
                .Where(value => value.Length > 0));

    /// <summary>Immutable messages published with the current realized artwork, released when its container retires.</summary>
    public IReadOnlyList<DocumentText> Diagnostics { get; private set; } = Array.Empty<DocumentText>();

    /// <summary>Gets inspected metadata retained across bitmap recycling, until the source session changes.</summary>
    public MediaFileMetadata? MediaMetadata { get; private set; }

    /// <summary>A format-owned provenance marker, or empty when none applies.</summary>
    public abstract string Badge { get; }

    /// <summary>Whether the provenance marker occupies space.</summary>
    public Visibility BadgeVisibility => Badge.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>The decoded visual, published only on the owning UI thread.</summary>
    public ImageSource? Thumbnail { get; private set; }

    /// <summary>Whether the tile should show a pending or failed image marker.</summary>
    public Visibility PlaceholderVisibility => Thumbnail is null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The format's artwork marker, or the existing AWT failure marker after a failed request.</summary>
    public string PlaceholderGlyph => _broken ? "\uE783" : NoArtworkGlyph;

    /// <summary>Whether the gallery currently has this tile on screen; recycling releases its native bitmap.</summary>
    public bool IsRealized
    {
        get => _isRealized;
        set
        {
            if (_isRealized == value) return;
            _isRealized = value;
            if (!value && Thumbnail is not null)
            {
                Thumbnail = null;
                OnPropertyChanged(nameof(Thumbnail));
                OnPropertyChanged(nameof(PlaceholderVisibility));
            }

            if (!value) ClearDiagnostics();
        }
    }

    /// <summary>An identity-only marker that does not retain the session's decoder or cache.</summary>
    internal object? SessionIdentity
    {
        get => Volatile.Read(ref _sessionIdentity);
        set
        {
            if (ReferenceEquals(Volatile.Read(ref _sessionIdentity), value)) return;
            Volatile.Write(ref _sessionIdentity, value);
            SetMediaMetadata(null);
        }
    }

    /// <summary>The thumbnail's device-correct width in DIPs.</summary>
    public double ThumbnailWidth { get; private set; }

    /// <summary>The thumbnail's device-correct height in DIPs.</summary>
    public double ThumbnailHeight { get; private set; }

    /// <summary>Notifies the existing template that visual state changed.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Binds export checks to an existing selection owner without copying its state or changing preview focus.</summary>
    /// <param name="read">Reads the exact occurrence's current check state.</param>
    /// <param name="write">Applies a user check after validating the occurrence and its source generation.</param>
    /// <exception cref="ArgumentNullException">Either callback is null.</exception>
    /// <remarks>
    ///     Call on the owning UI thread. Callbacks run synchronously on that thread and remain retained until replaced or
    ///     cleared.
    /// </remarks>
    public void BindExportCheck(Func<bool> read, Action<bool> write)
    {
        ArgumentNullException.ThrowIfNull(read);
        BindExportGroupCheck(() => read(), write);
    }

    /// <summary>Binds a recursive group whose current descendants may have mixed export checks.</summary>
    /// <param name="read">Returns true for all checked, false for none, or null for mixed descendants.</param>
    /// <param name="write">Applies the explicit check or clear command through the caller's existing selection owner.</param>
    /// <exception cref="ArgumentNullException">Either callback is null.</exception>
    /// <remarks>Call on the owning UI thread. Clearing bindings retires both callbacks; no selection rules are copied.</remarks>
    public void BindExportGroupCheck(Func<bool?> read, Action<bool> write)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(write);
        _readExportCheck = read;
        _writeExportCheck = write;
        RefreshMetadata();
        RefreshExportCheck();
    }

    /// <summary>Refreshes retained list and thumbnail checks after their existing selection owner changes.</summary>
    /// <remarks>
    ///     Call on the owning UI thread. This does not write check state or change artwork, source ownership or preview
    ///     focus.
    /// </remarks>
    public void RefreshExportCheck()
    {
        NotifyCheckStateChanged();
    }

    /// <summary>Releases selection callbacks and clears standalone check state when an occurrence retires.</summary>
    /// <remarks>
    ///     Call on the owning UI thread before releasing the selection owner. Later check events cannot invoke the
    ///     retired callbacks.
    /// </remarks>
    public void ClearExportCheck()
    {
        _readExportCheck = null;
        _writeExportCheck = null;
        _isChecked = false;
        RefreshMetadata();
        RefreshExportCheck();
    }

    /// <summary>Refreshes display-only metadata after a language change without discarding decoded artwork.</summary>
    /// <remarks>Call on the owning UI thread after replacing the adapter's display catalog.</remarks>
    public void RefreshMetadata()
    {
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(Caption));
        OnPropertyChanged(nameof(ListCaption));
        OnPropertyChanged(nameof(NoArtworkGlyph));
        OnPropertyChanged(nameof(PlaceholderGlyph));
        OnPropertyChanged(nameof(Badge));
        OnPropertyChanged(nameof(BadgeVisibility));
        OnPropertyChanged(nameof(Metadata));
        OnPropertyChanged(nameof(CanCheck));
        OnPropertyChanged(nameof(CheckVisibility));
    }

    /// <summary>Refreshes existing bindings and retained name and diagnostic expressions using the window's current catalog.</summary>
    /// <param name="catalog">The current shared or composed display catalog; no decoder, selection, or bitmap is replaced.</param>
    /// <remarks>Call on the owning UI thread when a tile is created and after the window changes language.</remarks>
    public void RefreshMetadata(IStringCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
        RefreshMetadata();
    }

    /// <summary>Refreshes native check bindings after the existing operation owner changes its state.</summary>
    /// <remarks>Call on the owning UI thread. This does not change source, gallery selection, artwork or playback.</remarks>
    protected void NotifyCheckStateChanged()
    {
        OnPropertyChanged(nameof(IsChecked));
        OnPropertyChanged(nameof(ExportCheckState));
    }

    /// <summary>Publishes one decoded bitmap while preserving device pixel geometry.</summary>
    internal void SetThumbnail(WriteableBitmap? source, double deviceScale,
        IReadOnlyList<DocumentText>? diagnostics = null,
        MediaFileMetadata? mediaMetadata = null)
    {
        Diagnostics = diagnostics ?? Array.Empty<DocumentText>();
        _broken = source is null && mediaMetadata is null;
        SetMediaMetadata(mediaMetadata);
        if (source is not null && deviceScale > 0)
        {
            ThumbnailWidth = source.PixelWidth / deviceScale;
            ThumbnailHeight = source.PixelHeight / deviceScale;
            OnPropertyChanged(nameof(ThumbnailWidth));
            OnPropertyChanged(nameof(ThumbnailHeight));
        }

        Thumbnail = source;
        OnPropertyChanged(nameof(Thumbnail));
        OnPropertyChanged(nameof(PlaceholderVisibility));
        OnPropertyChanged(nameof(PlaceholderGlyph));
        OnPropertyChanged(nameof(Diagnostics));
        OnPropertyChanged(nameof(PresentationMetadata));
    }

    /// <summary>Drops the decoded visual without changing source identity or display metadata.</summary>
    public void Reset()
    {
        _broken = false;
        Interlocked.Exchange(ref _requestIdentity, null);
        Thumbnail = null;
        ClearDiagnostics();
        OnPropertyChanged(nameof(Thumbnail));
        OnPropertyChanged(nameof(PlaceholderVisibility));
        OnPropertyChanged(nameof(PlaceholderGlyph));
    }

    /// <summary>Claims an idle tile for one source generation without duplicating pending work.</summary>
    internal bool TryBeginRequest(object identity)
    {
        return Interlocked.CompareExchange(ref _requestIdentity, identity, null) is null;
    }

    /// <summary>Retires only the matching generation's request, leaving a replacement request intact.</summary>
    internal void EndRequest(object identity)
    {
        Interlocked.CompareExchange(ref _requestIdentity, null, identity);
    }

    /// <summary>Publishes already generation-checked metadata on the UI thread and refreshes derived adapter labels.</summary>
    /// <param name="metadata">The current file's inspected metadata, or null after replacement or a failed result.</param>
    private void SetMediaMetadata(MediaFileMetadata? metadata)
    {
        if (Equals(MediaMetadata, metadata)) return;
        MediaMetadata = metadata;
        OnPropertyChanged(nameof(MediaMetadata));
        RefreshMetadata();
    }

    /// <summary>Releases published message graphs while the bounded session cache remains their only reusable owner.</summary>
    private void ClearDiagnostics()
    {
        if (Diagnostics.Count == 0) return;
        Diagnostics = Array.Empty<DocumentText>();
        OnPropertyChanged(nameof(Diagnostics));
        OnPropertyChanged(nameof(PresentationMetadata));
    }

    /// <summary>Raises a display-property notification on the caller's presentation thread.</summary>
    /// <param name="name">The adapter or shared property that changed, or null to refresh all bindings.</param>
    /// <remarks>
    ///     Adapters use this same event when forwarding an existing record's metadata; no second binding owner is
    ///     created.
    /// </remarks>
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        if (name == nameof(Metadata))
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PresentationMetadata)));
    }
}
