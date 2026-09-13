using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Owns the shared visual state of one virtualized thumbnail tile.</summary>
public abstract class ThumbnailTile : INotifyPropertyChanged
{
    private bool _broken;
    private bool _isRealized;
    private ImageSource? _thumbnail;
    private object? _requestIdentity;
    private object? _sessionIdentity;

    /// <summary>The source's display label, retained independently of export selection.</summary>
    public required string DisplayName { get; init; }
    /// <summary>Format-owned metadata displayed below the tile.</summary>
    public abstract string Caption { get; }
    /// <summary>Fuller metadata for the native list row; compact thumbnail captions remain independent.</summary>
    public virtual string ListCaption => Caption;
    /// <summary>Whether a realized thumbnail should request source artwork.</summary>
    /// <remarks>Return false when artwork is intentionally unavailable; this is not a decoding failure.</remarks>
    public virtual bool CanRequestThumbnail => true;
    /// <summary>The format's intentional no-artwork marker, before any actual decoding failure.</summary>
    public virtual string NoArtworkGlyph => "\uE91B";
    /// <summary>Full row metadata, including untruncated names and paths, for native tooltips and assistive technology.</summary>
    public virtual string Metadata => string.Join(Environment.NewLine,
        new[] { DisplayName, ListCaption, Badge }.Where(value => value.Length > 0));
    /// <summary>A format-owned provenance marker, or empty when none applies.</summary>
    public abstract string Badge { get; }
    /// <summary>Whether the provenance marker occupies space.</summary>
    public Visibility BadgeVisibility => Badge.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    /// <summary>The decoded visual, published only on the owning UI thread.</summary>
    public ImageSource? Thumbnail => _thumbnail;
    /// <summary>Whether the tile should show a pending or failed image marker.</summary>
    public Visibility PlaceholderVisibility => _thumbnail is null ? Visibility.Visible : Visibility.Collapsed;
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
            if (!value && _thumbnail is not null)
            {
                _thumbnail = null;
                OnPropertyChanged(nameof(Thumbnail));
                OnPropertyChanged(nameof(PlaceholderVisibility));
            }
        }
    }
    /// <summary>An identity-only marker that does not retain the session's decoder or cache.</summary>
    internal object? SessionIdentity
    {
        get => Volatile.Read(ref _sessionIdentity);
        set => Volatile.Write(ref _sessionIdentity, value);
    }
    /// <summary>The thumbnail's device-correct width in DIPs.</summary>
    public double ThumbnailWidth { get; private set; }
    /// <summary>The thumbnail's device-correct height in DIPs.</summary>
    public double ThumbnailHeight { get; private set; }
    /// <summary>Notifies the existing template that visual state changed.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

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
    }

    /// <summary>Publishes one decoded bitmap while preserving device pixel geometry.</summary>
    internal void SetThumbnail(WriteableBitmap? source, double deviceScale)
    {
        _broken = source is null;
        if (source is not null && deviceScale > 0)
        {
            ThumbnailWidth = source.PixelWidth / deviceScale;
            ThumbnailHeight = source.PixelHeight / deviceScale;
            OnPropertyChanged(nameof(ThumbnailWidth));
            OnPropertyChanged(nameof(ThumbnailHeight));
        }
        _thumbnail = source;
        OnPropertyChanged(nameof(Thumbnail));
        OnPropertyChanged(nameof(PlaceholderVisibility));
        OnPropertyChanged(nameof(PlaceholderGlyph));
    }

    /// <summary>Drops the decoded visual without changing source identity or display metadata.</summary>
    public void Reset()
    {
        _broken = false;
        Interlocked.Exchange(ref _requestIdentity, null);
        _thumbnail = null;
        OnPropertyChanged(nameof(Thumbnail));
        OnPropertyChanged(nameof(PlaceholderVisibility));
        OnPropertyChanged(nameof(PlaceholderGlyph));
    }

    /// <summary>Claims an idle tile for one source generation without duplicating pending work.</summary>
    internal bool TryBeginRequest(object identity) => Interlocked.CompareExchange(ref _requestIdentity, identity, null) is null;

    /// <summary>Retires only the matching generation's request, leaving a replacement request intact.</summary>
    internal void EndRequest(object identity) => Interlocked.CompareExchange(ref _requestIdentity, null, identity);

    /// <summary>Raises a property notification on the caller's presentation thread.</summary>
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
