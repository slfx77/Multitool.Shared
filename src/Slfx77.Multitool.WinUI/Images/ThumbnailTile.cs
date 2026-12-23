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
    /// <summary>The help text of a tile still waiting for its artwork.</summary>
    private static readonly DocumentText WaitingText = DocumentText.Resource("Thumbnail.Waiting");

    private readonly string _displayName = string.Empty;
    private bool _broken;
    private ThumbnailCheckReveal _checkReveal;
    private IStringCatalog _catalog = SharedStrings.Create();
    private DocumentText? _declineReason;
    private ThumbnailDecode? _decode;
    private bool _isChecked;
    private bool _isRealized;
    private Func<bool?>? _readExportCheck;
    private object? _requestIdentity;
    private object? _sessionIdentity;
    private int _viewIndex = -1;
    private ThumbnailViewRange? _viewRange;
    private bool _waiting;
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

    /// <summary>
    ///     A stable automation identifier for the tile's row and thumbnail, unique within the gallery; empty by default,
    ///     which leaves the tile without one.
    /// </summary>
    /// <remarks>Two tiles may share a display name (bits.psx in two folders); UI checks find them by this key.</remarks>
    public virtual string AutomationKey => string.Empty;

    /// <summary>Format-owned metadata displayed below the tile.</summary>
    public abstract string Caption { get; }

    /// <summary>Fuller metadata for the native list row; compact thumbnail captions remain independent.</summary>
    public virtual string ListCaption => Caption;

    /// <summary>File metadata for the Details column when size has its own cell.</summary>
    public virtual string ListDetails => ListCaption;

    /// <summary>Size in the file table. Folder and action rows can leave it empty.</summary>
    public virtual string ListSize => Detail;

    /// <summary>Whether the file opens like a folder, such as an archive. Without a picture its tile then shows an archive's card.</summary>
    public virtual bool IsContainer => false;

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
            if (ExportCheckState == value)
            {
                return;
            }

            if (_writeExportCheck is { } write)
            {
                write(value);
            }
            else
            {
                _isChecked = value;
            }

            NotifyCheckStateChanged();
        }
    }

    /// <summary>The native nullable check state; mixed recursive groups remain distinct from unchecked leaves.</summary>
    /// <remarks>Unbound adapters retain their existing IsChecked overrides. Reading does not change preview focus.</remarks>
    public virtual bool? ExportCheckState => _readExportCheck is { } read ? read() : IsChecked;

    /// <summary>Shows an optional native check control without reserving space for unsupported adapters.</summary>
    public Visibility CheckVisibility => CanCheck ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    ///     The thumbnail check's opacity: opaque while checked or mixed, while the pointer is over the tile, while the
    ///     tile or its check holds keyboard focus and while the tile is selected; otherwise hidden.
    /// </summary>
    /// <remarks>The rule of BMT's Assets gallery (AssetGalleryCheckBehavior) and of the Windows File Explorer.</remarks>
    public double CheckOpacity => IsCheckShown ? 1 : 0;

    /// <summary>Whether the thumbnail check takes pointer input: only while it is shown.</summary>
    /// <remarks>A hidden check lets a click or tap on its corner select the tile, as in BMT's Assets gallery.</remarks>
    public bool CheckHitTestVisible => IsCheckShown;

    private bool IsCheckShown => _checkReveal != ThumbnailCheckReveal.None || ExportCheckState != false;

    /// <summary>Shows or hides an unchecked thumbnail check for the pointer over its tile.</summary>
    /// <param name="revealed">Whether the pointer is over the tile.</param>
    /// <remarks>Call on the owning UI thread. Check state, selection and artwork are unchanged.</remarks>
    public void RevealCheck(bool revealed)
    {
        RevealCheck(ThumbnailCheckReveal.Pointer, revealed);
    }

    /// <summary>Adds or removes one reason to show an unchecked thumbnail check.</summary>
    /// <param name="reason">The pointer, keyboard focus or selection.</param>
    /// <param name="revealed">Whether that reason now holds.</param>
    /// <remarks>
    ///     Call on the owning UI thread. The reasons are kept apart, so the pointer leaving a tile does not hide the
    ///     check of the tile that is focused or selected.
    /// </remarks>
    internal void RevealCheck(ThumbnailCheckReveal reason, bool revealed)
    {
        var next = revealed ? _checkReveal | reason : _checkReveal & ~reason;
        if (next == _checkReveal)
        {
            return;
        }

        _checkReveal = next;
        OnPropertyChanged(nameof(CheckOpacity));
        OnPropertyChanged(nameof(CheckHitTestVisible));
    }

    /// <summary>The format's intentional no-artwork marker, before any actual decoding failure.</summary>
    public virtual string NoArtworkGlyph => "\uE91B";

    /// <summary>The adapter's marker for artwork its producer declined; by default its no-artwork marker.</summary>
    /// <remarks>
    ///     Override to tell a declined tile from one still waiting for artwork, such as a film glyph for a movie above a
    ///     size ceiling. A declined tile never shows the failure marker.
    /// </remarks>
    public virtual string DeclinedGlyph => NoArtworkGlyph;

    /// <summary>The marker of a tile whose artwork was requested and has no answer yet: Segoe Fluent's clock.</summary>
    public virtual string WaitingGlyph => "";

    /// <summary>Whether this tile asked for artwork for its current source and shows no answer yet.</summary>
    /// <remarks>
    ///     Set when the loader queues the tile's request; ended by the published artwork, decline or failure, by
    ///     recycling, by <see cref="Reset" />, by a source change, or when the worker drops the request unserved.
    /// </remarks>
    public bool IsWaiting => _waiting && Thumbnail is null && _declineReason is null && !_broken;

    /// <summary>Whether the producer declined artwork for this tile's current source generation.</summary>
    /// <remarks>
    ///     Kept through recycling as a failure is, and cleared by <see cref="Reset" />, a source refresh or a later
    ///     publication.
    /// </remarks>
    public bool IsDeclined => _declineReason is not null;

    /// <summary>The producer's reason for declining artwork in the current language, or empty when it did not decline.</summary>
    /// <remarks>Also part of <see cref="PresentationMetadata" />, which supplies the tooltip and accessibility help text.</remarks>
    public string DeclineReason => _declineReason?.Resolve(_catalog) ?? string.Empty;

    /// <summary>Full row metadata, including untruncated names and paths, for native tooltips and assistive technology.</summary>
    public virtual string Metadata => string.Join(Environment.NewLine,
        new[] { DisplayName, ListCaption, Badge }.Where(value => value.Length > 0));

    /// <summary>
    ///     Full adapter metadata followed by the current-language decline reason or waiting state and diagnostics, for
    ///     native tooltips and assistive technology.
    /// </summary>
    public string PresentationMetadata => Diagnostics.Count == 0 && _declineReason is null && !IsWaiting
        ? Metadata
        : string.Join(Environment.NewLine,
            new[] { Metadata, DeclineReason, IsWaiting ? WaitingText.Resolve(_catalog) : string.Empty }
                .Concat(Diagnostics.Select(message => message.Resolve(_catalog))).Where(value => value.Length > 0));

    /// <summary>Immutable messages published with the current realized artwork, released when its container retires.</summary>
    public IReadOnlyList<DocumentText> Diagnostics { get; private set; } = Array.Empty<DocumentText>();

    /// <summary>Gets inspected metadata retained across bitmap recycling, until the source session changes.</summary>
    public MediaFileMetadata? MediaMetadata { get; private set; }

    /// <summary>A format-owned provenance marker, or empty when none applies.</summary>
    public abstract string Badge { get; }

    /// <summary>The file type a file tile shows in a box while it has no picture, such as PSX; empty shows the glyph.</summary>
    public virtual string TypeLabel => string.Empty;

    /// <summary>A short fact at the end of a file tile's caption line, such as its size.</summary>
    public virtual string Detail => string.Empty;

    /// <summary>Whether the provenance marker occupies space.</summary>
    public Visibility BadgeVisibility => Badge.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Optional presentation for model and pixel artwork. Never used for actor portraits or Details.</summary>
    public virtual ThumbnailArtworkMode ArtworkMode => ThumbnailArtworkMode.Default;

    /// <summary>The decoded visual, published only on the owning UI thread.</summary>
    public ImageSource? Thumbnail { get; private set; }

    /// <summary>Whether the tile should show a pending, declined or failed image marker.</summary>
    public Visibility PlaceholderVisibility => Thumbnail is null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    ///     The adapter's declined marker after a declined request, the existing AWT failure marker after a failed
    ///     request, the waiting marker while a request has no answer, or otherwise the format's artwork marker.
    /// </summary>
    public string PlaceholderGlyph
    {
        get
        {
            if (_declineReason is not null)
            {
                return DeclinedGlyph;
            }

            if (_broken)
            {
                return "\uE783";
            }

            return IsWaiting ? WaitingGlyph : NoArtworkGlyph;
        }
    }

    /// <summary>Whether the gallery currently has this tile on screen; recycling releases its native bitmap.</summary>
    /// <remarks>
    ///     Recycling also cancels this tile's decode while it runs, through that decode's own token; the decoder's
    ///     cancellation callbacks run on the calling thread. A queued request stays queued behind every realized tile's
    ///     request, and the worker skips it while the tile is not realized.
    /// </remarks>
    public bool IsRealized
    {
        get => _isRealized;
        set
        {
            if (_isRealized == value)
            {
                return;
            }

            _isRealized = value;
            if (!value)
            {
                // Fenced between this write and the read: a worker starting this tile's decode either sees the tile
                // recycled or has already published the decode canceled here.
                Interlocked.MemoryBarrier();
                Volatile.Read(ref _decode)?.Cancel();
            }

            if (!value && Thumbnail is not null)
            {
                Thumbnail = null;
                OnPropertyChanged(nameof(Thumbnail));
                OnPropertyChanged(nameof(PlaceholderVisibility));
            }

            if (!value)
            {
                ClearDiagnostics();
                EndWaiting();
            }
        }
    }

    /// <summary>An identity-only marker that does not retain the session's decoder or cache.</summary>
    internal object? SessionIdentity
    {
        get => Volatile.Read(ref _sessionIdentity);
        set
        {
            if (ReferenceEquals(Volatile.Read(ref _sessionIdentity), value))
            {
                return;
            }

            Volatile.Write(ref _sessionIdentity, value);
            SetMediaMetadata(null);
        }
    }

    /// <summary>The rank of this tile's waiting thumbnail work; its worker serves lower ranks first.</summary>
    /// <remarks>
    ///     Read by the worker inside its queue lock on every turn, so a tile that scrolls into or out of view, or is
    ///     recycled, while its request waits takes its new place at once. <see cref="ThumbnailViewRange" /> defines the
    ///     order.
    /// </remarks>
    internal long ViewRank => ThumbnailViewRange.Rank(Volatile.Read(ref _viewRange), Volatile.Read(ref _viewIndex),
        Volatile.Read(ref _isRealized));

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
        OnPropertyChanged(nameof(ListDetails));
        OnPropertyChanged(nameof(ListSize));
        OnPropertyChanged(nameof(Detail));
        OnPropertyChanged(nameof(TypeLabel));
        OnPropertyChanged(nameof(ArtworkMode));
        OnPropertyChanged(nameof(NoArtworkGlyph));
        OnPropertyChanged(nameof(DeclinedGlyph));
        OnPropertyChanged(nameof(WaitingGlyph));
        OnPropertyChanged(nameof(PlaceholderGlyph));
        OnPropertyChanged(nameof(DeclineReason));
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
        OnPropertyChanged(nameof(CheckOpacity));
        OnPropertyChanged(nameof(CheckHitTestVisible));
    }

    /// <summary>Publishes one decoded bitmap while preserving device pixel geometry.</summary>
    /// <param name="source">The decoded bitmap, or null when the request produced no artwork.</param>
    /// <param name="deviceScale">The realized tiles' positive presentation scale.</param>
    /// <param name="diagnostics">Immutable messages published with the result, or null.</param>
    /// <param name="mediaMetadata">Inspected metadata published with the result, or null.</param>
    /// <param name="declineReason">The producer's reason for declining artwork, or null when it did not decline.</param>
    internal void SetThumbnail(WriteableBitmap? source, double deviceScale,
        IReadOnlyList<DocumentText>? diagnostics = null,
        MediaFileMetadata? mediaMetadata = null, DocumentText? declineReason = null)
    {
        var wasWaiting = IsWaiting;
        _waiting = false;
        Diagnostics = diagnostics ?? Array.Empty<DocumentText>();
        var declineChanged = SetDeclineReason(source is null ? declineReason : null);
        _broken = source is null && mediaMetadata is null && _declineReason is null;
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
        if (wasWaiting)
        {
            OnPropertyChanged(nameof(IsWaiting));
        }

        if (declineChanged)
        {
            NotifyDeclineChanged();
        }

        OnPropertyChanged(nameof(Diagnostics));
        OnPropertyChanged(nameof(PresentationMetadata));
    }

    /// <summary>
    ///     Drops the decoded visual and a declined or failed state without changing source identity or display metadata.
    /// </summary>
    /// <remarks>
    ///     The superseded request's decode is canceled if it is running; its cancellation callbacks run on the calling
    ///     thread. A later request for this tile starts a fresh decode.
    /// </remarks>
    public void Reset()
    {
        var wasWaiting = IsWaiting;
        _waiting = false;
        _broken = false;
        var declineChanged = SetDeclineReason(null);
        Interlocked.Exchange(ref _requestIdentity, null);
        Volatile.Read(ref _decode)?.Cancel();
        Thumbnail = null;
        ClearDiagnostics();
        OnPropertyChanged(nameof(Thumbnail));
        OnPropertyChanged(nameof(PlaceholderVisibility));
        OnPropertyChanged(nameof(PlaceholderGlyph));
        if (wasWaiting)
        {
            OnPropertyChanged(nameof(IsWaiting));
        }

        if (!declineChanged && !wasWaiting)
        {
            return;
        }

        if (declineChanged)
        {
            NotifyDeclineChanged();
        }

        OnPropertyChanged(nameof(PresentationMetadata));
    }

    /// <summary>Records where a gallery shows this tile, which orders its waiting thumbnail work.</summary>
    /// <param name="range">The showing gallery's live view range.</param>
    /// <param name="index">The tile's item index in that gallery, or a negative value when it is unknown.</param>
    /// <remarks>
    ///     Call on the owning UI thread when the tile is realized, before its thumbnail is requested, and again after a
    ///     structural change shifted its index. The index is written before the range, which a worker reads first.
    /// </remarks>
    internal void PlaceInView(ThumbnailViewRange range, int index)
    {
        Volatile.Write(ref _viewIndex, index);
        Volatile.Write(ref _viewRange, range);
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

    /// <summary>Whether a request for this tile's current source is queued, being decoded or being published.</summary>
    internal bool HasRequestForSource =>
        Volatile.Read(ref _requestIdentity) is { } identity && ReferenceEquals(identity, SessionIdentity);

    /// <summary>Marks a realized tile whose current source has a request as waiting, on the owning UI thread.</summary>
    /// <returns>Whether the tile is marked.</returns>
    internal bool BeginWaiting()
    {
        if (!_isRealized || !HasRequestForSource)
        {
            return false;
        }

        SetWaiting(true);
        return true;
    }

    /// <summary>Ends the waiting mark on the owning UI thread; an answer, decline or failure already shown stays.</summary>
    internal void EndWaiting()
    {
        SetWaiting(false);
    }

    /// <summary>Publishes the decode the worker is starting for this tile, so recycling or a reset can cancel it.</summary>
    /// <param name="decode">The new decode; one from an earlier source generation is replaced and left to its session.</param>
    /// <remarks>Full fence: the worker reads <see cref="IsRealized" /> only after the decode is visible here.</remarks>
    internal void BeginDecode(ThumbnailDecode decode)
    {
        Interlocked.Exchange(ref _decode, decode);
    }

    /// <summary>Withdraws a finished decode, leaving a newer generation's decode in place.</summary>
    /// <param name="decode">The decode whose decoder has returned.</param>
    internal void EndDecode(ThumbnailDecode decode)
    {
        Interlocked.CompareExchange(ref _decode, null, decode);
    }

    /// <summary>Changes the waiting mark and refreshes the bindings that show it.</summary>
    /// <param name="waiting">Whether a request for the current source has no answer yet.</param>
    private void SetWaiting(bool waiting)
    {
        if (_waiting == waiting)
        {
            return;
        }

        var shown = IsWaiting;
        _waiting = waiting;
        if (shown == IsWaiting)
        {
            return;
        }

        OnPropertyChanged(nameof(IsWaiting));
        OnPropertyChanged(nameof(PlaceholderGlyph));
        OnPropertyChanged(nameof(PresentationMetadata));
    }

    /// <summary>Replaces the retained decline reason.</summary>
    /// <param name="reason">The published reason, or null when the tile is not declined.</param>
    /// <returns>Whether the declined state or its reason changed.</returns>
    private bool SetDeclineReason(DocumentText? reason)
    {
        if (ReferenceEquals(_declineReason, reason))
        {
            return false;
        }

        _declineReason = reason;
        return true;
    }

    /// <summary>Refreshes bindings that read the declined state and its current-language reason.</summary>
    private void NotifyDeclineChanged()
    {
        OnPropertyChanged(nameof(IsDeclined));
        OnPropertyChanged(nameof(DeclineReason));
    }

    /// <summary>Publishes already generation-checked metadata on the UI thread and refreshes derived adapter labels.</summary>
    /// <param name="metadata">The current file's inspected metadata, or null after replacement or a failed result.</param>
    private void SetMediaMetadata(MediaFileMetadata? metadata)
    {
        if (Equals(MediaMetadata, metadata))
        {
            return;
        }

        MediaMetadata = metadata;
        OnPropertyChanged(nameof(MediaMetadata));
        RefreshMetadata();
    }

    /// <summary>Releases published message graphs while the bounded session cache remains their only reusable owner.</summary>
    private void ClearDiagnostics()
    {
        if (Diagnostics.Count == 0)
        {
            return;
        }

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
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PresentationMetadata)));
        }
    }
}
