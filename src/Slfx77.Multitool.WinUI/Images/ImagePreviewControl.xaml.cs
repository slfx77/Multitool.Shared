using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Controls;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Displays images with AWT-derived transparency, zoom, panning and device-pixel sizing.</summary>
/// <remarks>
///     Fit mode can interpolate or enlarge by whole pixels. Actual-size mode uses one display pixel per
///     source pixel at any display scale. Nearest-neighbor enlargement retains one scaled bitmap within
///     a 64 MiB limit; oversized source images shrink to fit. This owned adaptation uses the root 0BSD license; NOTICE.md
///     records its provenance.
/// </remarks>
[GeneratedWinRTExposedType]
[SuppressMessage("Design", "CA1001",
    Justification =
        "The remountable native control ends its borrowed pan gesture on clear/unload. End releases capture and control references; a failed release propagates and retains its host for retry. Terminal gesture disposal would prevent remounting.")]
public sealed partial class ImagePreviewControl : UserControl
{
    private const int CheckerboardMaximumDimension = 1024;
    private const double CheckerboardCellSize = 16;

    /// <summary>From this width the commands below a picture fit in one row.</summary>
    private const double WideCommands = 480;

    /// <summary>Ceiling on an upscaled buffer. A 640x480 canvas at 4x is already 20 MB.</summary>
    private const long MaximumScaledBytes = 64L * 1024 * 1024;

    /// <summary>Enables optional native optical zoom from 25% through 1600%; disabled by default.</summary>
    public static readonly DependencyProperty ContinuousZoomEnabledProperty = DependencyProperty.Register(
        nameof(ContinuousZoomEnabled), typeof(bool), typeof(ImagePreviewControl),
        new PropertyMetadata(false, OnContinuousZoomEnabledChanged));

    /// <summary>Controls interpolated fitting; hosts select their established default explicitly.</summary>
    public static readonly DependencyProperty FilteringEnabledProperty = DependencyProperty.Register(
        nameof(FilteringEnabled), typeof(bool), typeof(ImagePreviewControl),
        new PropertyMetadata(false, OnFilteringEnabledChanged));

    private readonly ImageChannelOption[] _channelOptions =
    [
        new(ImageChannel.Rgba, "RGBA"), new(ImageChannel.Rgb, "RGB (opaque)"),
        new(ImageChannel.Red, "Red"), new(ImageChannel.Green, "Green"),
        new(ImageChannel.Blue, "Blue"), new(ImageChannel.Alpha, "Alpha")
    ];

    private readonly List<FrameworkElement> _commands = [];
    private readonly ImageZoomOption _customZoomOption = new();
    private readonly ScrollViewerPanGesture _panGesture = new();

    private WriteableBitmap? _bitmap;
    private string? _paletteCaption;
    private bool _showPalette;
    private CancellationTokenSource? _channelCancellation;
    private bool _channelPending;
    private bool _channelPreservesViewport;
    private long _channelRequest;
    private bool _channelSelectionChanging;
    private DecodedImage? _channelSource;
    private bool _channelSuspended;
    private bool _channelWorkerRunning;
    private int _checkerboardCellSize;
    private int _checkerboardHeight;
    private bool _checkerboardPending;
    private int _checkerboardWidth;
    private float _customZoomFactor = 1;
    private XamlRoot? _stageRoot;
    private ImageFrameOption[] _frameOptions = [];
    private bool _frameSelectionChanging;

    private LocalizationController? _localization;
    private ImageMipOption[] _mipOptions = [];
    private bool _mipSelectionChanging;
    private XamlRoot? _observedRoot;
    private float? _pendingZoomFactor;
    private string? _placeholderKey;
    private string? _placeholderRaw;
    private bool _rescalePending;
    private WriteableBitmap? _scaledBitmap;
    private int _scaledScale;
    private WriteableBitmap? _scaledSourceOf;
    private bool _selectingZoom;

    /// <summary>Creates one persistent image surface and subscribes to mount/unmount events.</summary>
    public ImagePreviewControl()
    {
        InitializeComponent();
        AutomationProperties.SetName(ZoomModeCombo, SharedStrings.Create().GetString("Image.ZoomMode"));
        FilteringCheckbox.IsChecked = FilteringEnabled;
        ChannelCombo.ItemsSource = _channelOptions;
        ChannelCombo.SelectedIndex = 0;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>The requested zero-based frame; zero when the producer supplies no frame sequence.</summary>
    public int SelectedFrameIndex { get; private set; }

    /// <summary>The requested authored level; zero when no producer supplied a mip chain.</summary>
    public int SelectedMipLevel { get; private set; }

    /// <summary>The retained channel preference; source replacement, clearing and language changes preserve it.</summary>
    public ImageChannel SelectedChannel { get; private set; }

    /// <summary>Completes when the current conversion worker has drained the latest request or an unload cancellation.</summary>
    /// <remarks>
    ///     All access belongs to the UI thread. Await after SetSource or SetChannel on a loaded control.
    ///     Failed conversions are reported by ChannelError and ChannelConversionFailed rather than faulting this task.
    /// </remarks>
    public Task ChannelUpdate { get; private set; } = Task.CompletedTask;

    /// <summary>The latest current-request conversion or presentation failure; a new request clears it.</summary>
    public Exception? ChannelError { get; private set; }

    /// <summary>Enables pinch and Ctrl+wheel zoom in pixel-size mode, initially selecting 100%.</summary>
    public bool ContinuousZoomEnabled
    {
        get => (bool)GetValue(ContinuousZoomEnabledProperty);
        set => SetValue(ContinuousZoomEnabledProperty, value);
    }

    /// <summary>The retained optical factor relative to one display pixel per source pixel.</summary>
    public float ZoomFactor { get; private set; } = 1;

    /// <summary>Whether fit mode permits interpolated scaling; actual-size mode remains one device pixel per pixel.</summary>
    public bool FilteringEnabled
    {
        get => (bool)GetValue(FilteringEnabledProperty);
        set => SetValue(FilteringEnabledProperty, value);
    }

    /// <summary>
    /// Use a width-fit checkbox in place of the viewport zoom picker. Unchecking returns to
    /// one physical pixel per source pixel. Continuous zoom remains available in that mode.
    /// </summary>
    public bool UseWidthFit
    {
        get => WidthFitCheckbox.Visibility == Visibility.Visible;
        set
        {
            if (UseWidthFit == value)
            {
                return;
            }
            WidthFitCheckbox.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            ZoomModeCombo.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
            WidthFitCheckbox.IsChecked = !IsActualSize;
            BindFilteringHelp();
            UpdateToolbarLayout();
            ApplyZoomMode();
        }
    }

    /// <summary>Reports whether the selected zoom entry uses pixel-size mode.</summary>
    private bool IsActualSize => ZoomModeCombo.SelectedIndex > 0;

    /// <summary>Reads the interpolation preference, treating a missing or indeterminate checkbox as enabled.</summary>
    private bool IsFilteringEnabled => FilteringCheckbox?.IsChecked != false;

    /// <summary>
    ///     Device pixels per DIP, so integer scales land on real pixels. Taken from the
    ///     <see cref="XamlRoot" /> rather than <see cref="UIElement.RasterizationScale" />, which reads zero
    ///     until the element has been through a layout pass.
    /// </summary>
    private double DeviceScale =>
        XamlRoot is { RasterizationScale: > 0 } root ? root.RasterizationScale : 1.0;

    /// <summary>Exposes the host's automation identity while preserving the native image-control descendants.</summary>
    /// <returns>An accessible group for the existing preview, without another image or interaction owner.</returns>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new ImagePreviewControlAutomationPeer(this);
    }

    /// <summary>Requests one frame through the host's existing cancellable decode job; it never starts autoplay.</summary>
    public event EventHandler<int>? FrameChanged;

    /// <summary>Requests a level from the host's existing decode job; no source or decoder is owned by the selector.</summary>
    public event EventHandler<int>? MipLevelChanged;

    /// <summary>Reports current conversion failures through the containing workflow's diagnostic owner.</summary>
    public event EventHandler<Exception>? ChannelConversionFailed;

    /// <summary>Selects an explicit optical scale without replacing the source or its transparency.</summary>
    /// <param name="factor">A finite factor between 0.25 and 16, inclusive.</param>
    /// <exception cref="InvalidOperationException">Continuous zoom is disabled.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The requested factor is outside the supported range.</exception>
    public void SetZoomFactor(float factor)
    {
        if (!ContinuousZoomEnabled)
        {
            throw new InvalidOperationException("Continuous image zoom is disabled.");
        }

        if (!float.IsFinite(factor) || factor < 0.25f || factor > 16)
        {
            throw new ArgumentOutOfRangeException(nameof(factor));
        }

        ZoomFactor = factor;
        UpdateZoomCaption();
        ApplyZoomMode();
    }

    /// <summary>Changes only the optional native zoom capability and preserves default fit behavior.</summary>
    private static void OnContinuousZoomEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var control = (ImagePreviewControl)sender;
        if (control.ZoomModeCombo is null)
        {
            return;
        }

        control.ZoomFactor = 1;
        control._pendingZoomFactor = null;
        if ((bool)args.NewValue || control.IsActualSize)
        {
            control.ZoomModeCombo.SelectedIndex = 1;
        }

        if (!(bool)args.NewValue)
        {
            control.ZoomModeCombo.Items.Remove(control._customZoomOption);
        }

        control.ApplyZoomMode();
    }

    /// <summary>Updates the existing checkbox when a host changes its filtering preference.</summary>
    private static void OnFilteringEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var control = (ImagePreviewControl)sender;
        if (control.FilteringCheckbox is not null)
        {
            control.FilteringCheckbox.IsChecked = (bool)args.NewValue;
        }

        control.ApplyZoomMode();
    }

    /// <summary>Shows an already premultiplied bitmap without offering unavailable original-channel inspection.</summary>
    /// <param name="bitmap">A UI-thread bitmap retained as the source without copying or changing its pixels.</param>
    /// <remarks>
    ///     The channel preference survives for the next normalized image. Pending normalized-source
    ///     conversion is canceled and cannot replace this bitmap.
    /// </remarks>
    public void SetSource(WriteableBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        SetPalette(null);
        SetMipLevels([]);
        SetFrames([]);
        RetireChannelSource();
        _panGesture.End();
        ShowBitmap(bitmap, false);
    }

    /// <summary>Copies original straight RGBA and schedules the retained channel's display conversion.</summary>
    /// <param name="image">
    ///     Normalized pixels borrowed only during this synchronous call; the caller may release or mutate them
    ///     afterward.
    /// </param>
    /// <remarks>
    ///     Call on the UI thread. One private exact-sized RGBA copy remains until replacement or Clear.
    ///     At most one background conversion and the latest pending source are retained; rapid changes do not
    ///     queue a task or bitmap per selection. The existing bitmap and bounded enlargement cache are retained
    ///     only for the displayed channel. Await ChannelUpdate to observe readiness without blocking the dispatcher.
    /// </remarks>
    public void SetSource(DecodedImage image)
    {
        SetSource(image, false);
    }

    /// <summary>Publishes another authored level while optionally retaining the existing selector, zoom and pan.</summary>
    /// <param name="image">Borrowed straight RGBA pixels, copied before returning.</param>
    /// <param name="preserveViewport">
    ///     True for a level/frame change within the current source; false retires its source
    ///     options.
    /// </param>
    /// <remarks>
    ///     The host must reject stale decode results before calling this method. Native scrolling clamps
    ///     offsets to the new dimensions. The channel and zoom preferences remain unchanged in either case.
    /// </remarks>
    public void SetSource(DecodedImage image, bool preserveViewport)
    {
        ArgumentNullException.ThrowIfNull(image);
        var owned = new DecodedImage(image.Width, image.Height, image.Pixels.ToArray());
        SetPalette(null);
        if (!preserveViewport)
        {
            SetMipLevels([]);
            SetFrames([]);
        }

        RetireChannelSource();
        if (!preserveViewport)
        {
            ClearSurface();
        }

        _channelSource = owned;
        ChannelCombo.Visibility = Visibility.Visible;
        UpdateToolbarLayout();
        QueueChannelConversion(preserveViewport);
    }

    /// <summary>Sets the current producer's validated authored levels without requesting another decode.</summary>
    /// <param name="levels">At most 32 unique level descriptions; copied and kept until source replacement or clearing.</param>
    /// <param name="selectedLevel">The currently presented level, or zero when clearing the options.</param>
    /// <exception cref="ArgumentException">The descriptions contain duplicates, null entries or omit the selected level.</exception>
    /// <remarks>
    ///     A single level is retained but does not expose an unnecessary selector. Language changes update
    ///     these same option objects without changing selection, pixels, or the host's active job.
    /// </remarks>
    public void SetMipLevels(IEnumerable<ImageMipOption> levels, int selectedLevel = 0)
    {
        ArgumentNullException.ThrowIfNull(levels);
        var options = levels.Take(33).ToArray();
        if (options.Length > 32 || options.Any(option => option is null) ||
            options.Select(option => option.Level).Distinct().Count() != options.Length ||
            (options.Length == 0 ? selectedLevel != 0 : !options.Any(option => option.Level == selectedLevel)))
        {
            throw new ArgumentException("Mip options require unique levels and an available selection.",
                nameof(levels));
        }

        _mipSelectionChanging = true;
        try
        {
            _mipOptions = options;
            SelectedMipLevel = selectedLevel;
            BindMipLabels();
            MipCombo.ItemsSource = options;
            MipCombo.SelectedItem = options.FirstOrDefault(option => option.Level == selectedLevel);
            MipCombo.Visibility = options.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _mipSelectionChanging = false;
        }

        UpdateToolbarLayout();
    }

    /// <summary>Selects an existing authored level and asks the host to run its cancellable decode operation.</summary>
    /// <param name="level">One of the identities supplied by SetMipLevels.</param>
    /// <exception cref="ArgumentOutOfRangeException">The current source has no such level.</exception>
    public void SetMipLevel(int level)
    {
        var option = _mipOptions.FirstOrDefault(candidate => candidate.Level == level) ??
                     throw new ArgumentOutOfRangeException(nameof(level));
        if (SelectedMipLevel == level)
        {
            return;
        }

        SelectedMipLevel = level;
        _mipSelectionChanging = true;
        try
        {
            MipCombo.SelectedItem = option;
        }
        finally
        {
            _mipSelectionChanging = false;
        }

        MipLevelChanged?.Invoke(this, level);
    }

    /// <summary>Routes native keyboard and pointer choices using invariant level identities.</summary>
    private void MipCombo_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_mipSelectionChanging && MipCombo.SelectedItem is ImageMipOption option)
        {
            SetMipLevel(option.Level);
        }
    }

    /// <summary>Updates retained mip captions without replacing options or restarting source work.</summary>
    private void BindMipLabels()
    {
        foreach (var option in _mipOptions)
        {
            if (_localization is { } owner)
            {
                owner.Bind(option, ImageMipOption.LabelProperty,
                    catalog => SharedStrings.Create(catalog.Culture, owner.Language.IsPseudoLocalized)
                        .Format("Image.MipLevel", option.Level, option.Width, option.Height));
            }
            else
            {
                option.Label = SharedStrings.Create()
                    .Format("Image.MipLevel", option.Level, option.Width, option.Height);
            }
        }
    }

    /// <summary>Publishes admitted source frame choices without requesting decoding or claiming an undiscovered total.</summary>
    /// <param name="frames">At most 4096 distinct frame identities, copied until source replacement or clearing.</param>
    /// <param name="selectedFrame">The currently displayed frame, or zero when clearing the options.</param>
    /// <exception cref="ArgumentNullException">The frame sequence is null.</exception>
    /// <exception cref="ArgumentException">Options contain nulls, duplicates, too many items or no selected identity.</exception>
    /// <remarks>
    ///     One option stays hidden. The host presents any discovery limit or failure separately; captions
    ///     use one-based frame numbers without presenting the admitted prefix length as the source's total.
    /// </remarks>
    public void SetFrames(IEnumerable<ImageFrameOption> frames, int selectedFrame = 0)
    {
        ArgumentNullException.ThrowIfNull(frames);
        var options = frames.Take(4097).ToArray();
        if (options.Length > 4096 || options.Any(option => option is null) ||
            options.Select(option => option.Index).Distinct().Count() != options.Length ||
            (options.Length == 0 ? selectedFrame != 0 : !options.Any(option => option.Index == selectedFrame)))
        {
            throw new ArgumentException("Frame options require unique identities and an available selection.",
                nameof(frames));
        }

        _frameSelectionChanging = true;
        try
        {
            _frameOptions = options;
            SelectedFrameIndex = selectedFrame;
            BindFrameLabels();
            FrameCombo.ItemsSource = options;
            FrameCombo.SelectedItem = options.FirstOrDefault(option => option.Index == selectedFrame);
            FrameCombo.Visibility = options.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _frameSelectionChanging = false;
        }

        UpdateToolbarLayout();
    }

    /// <summary>Selects an admitted frame and asks the source owner to decode it through its existing job.</summary>
    /// <param name="index">One of the zero-based source identities supplied by SetFrames.</param>
    /// <exception cref="ArgumentOutOfRangeException">The current source has no such admitted frame.</exception>
    public void SetFrame(int index)
    {
        var option = _frameOptions.FirstOrDefault(candidate => candidate.Index == index) ??
                     throw new ArgumentOutOfRangeException(nameof(index));
        if (SelectedFrameIndex == index)
        {
            return;
        }

        SelectedFrameIndex = index;
        _frameSelectionChanging = true;
        try
        {
            FrameCombo.SelectedItem = option;
        }
        finally
        {
            _frameSelectionChanging = false;
        }

        FrameChanged?.Invoke(this, index);
    }

    /// <summary>Routes pointer and keyboard selection through the stable source-frame identity.</summary>
    private void FrameCombo_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_frameSelectionChanging && FrameCombo.SelectedItem is ImageFrameOption option)
        {
            SetFrame(option.Index);
        }
    }

    /// <summary>Updates retained frame captions without replacing options, pixels or the host's active decode.</summary>
    private void BindFrameLabels()
    {
        foreach (var option in _frameOptions)
        {
            if (_localization is { } owner)
            {
                owner.Bind(option, ImageFrameOption.LabelProperty,
                    catalog => SharedStrings.Create(catalog.Culture, owner.Language.IsPseudoLocalized)
                        .Format("Image.Frame", (long)option.Index + 1));
            }
            else
            {
                option.Label = SharedStrings.Create().Format("Image.Frame", (long)option.Index + 1);
            }
        }
    }

    /// <summary>Selects a source channel while retaining zoom and the current pan position.</summary>
    /// <param name="channel">RGBA, opaque RGB or one opaque grayscale component.</param>
    /// <remarks>
    ///     The preference may be set before a normalized image is available. Bitmap-only sources
    ///     remain unchanged because their hidden RGB cannot be reconstructed.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The channel is not defined.</exception>
    public void SetChannel(ImageChannel channel)
    {
        if (!Enum.IsDefined(channel))
        {
            throw new ArgumentOutOfRangeException(nameof(channel));
        }

        if (SelectedChannel == channel)
        {
            return;
        }

        SelectedChannel = channel;
        _channelSelectionChanging = true;
        try
        {
            ChannelCombo.SelectedItem = _channelOptions.First(option => option.Channel == channel);
        }
        finally
        {
            _channelSelectionChanging = false;
        }

        if (_channelSource is not null)
        {
            QueueChannelConversion(true);
        }
    }

    /// <summary>Clears owned pixels and obsolete work while retaining the selected channel and zoom preference.</summary>
    public void Clear()
    {
        SetPalette(null);
        SetMipLevels([]);
        SetFrames([]);
        RetireChannelSource();
        ClearSurface();
        BindPlaceholder();
    }

    /// <summary>Cancels obsolete conversion and releases the latest source without disposing a worker's token early.</summary>
    private void RetireChannelSource()
    {
        _channelRequest++;
        _channelPending = false;
        _channelSource = null;
        _channelCancellation?.Cancel();
        ChannelError = null;
        ChannelCombo.Visibility = Visibility.Collapsed;
        UpdateToolbarLayout();
    }

    /// <summary>Removes displayed bitmaps while leaving source and channel scheduling under their existing owner.</summary>
    private void ClearSurface()
    {
        _panGesture.End();
        _bitmap = null;
        _scaledBitmap = null;
        _scaledSourceOf = null;
        _scaledScale = 0;
        PreviewImage.Source = null;
        PreviewImage.ClearValue(WidthProperty);
        PreviewImage.ClearValue(HeightProperty);
        TransparencyBackground.Visibility = Visibility.Collapsed;
        DimensionsText.Text = "";
        PlaceholderText.Visibility = Visibility.Visible;
        SetLoading(false);
    }

    private static bool IsOpaque(DecodedImage image)
    {
        var pixels = image.Pixels.Span;
        for (var i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] != 255)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Publishes one UI bitmap; replacing channels with the same dimensions does not change viewport geometry.</summary>
    private void ShowBitmap(WriteableBitmap bitmap, bool preserveViewport)
    {
        var retainGeometry = preserveViewport && _bitmap is { } previous &&
                             previous.PixelWidth == bitmap.PixelWidth && previous.PixelHeight == bitmap.PixelHeight;
        var previousScale = _scaledScale;
        _bitmap = bitmap;
        _scaledBitmap = null;
        _scaledSourceOf = null;
        _scaledScale = 0;
        TransparencyBackground.Visibility = CommandsBelow && _channelSource is { } pixels && IsOpaque(pixels)
            ? Visibility.Collapsed : Visibility.Visible;
        QueueCheckerboardUpdate();
        DimensionsText.Text = $"{bitmap.PixelWidth} × {bitmap.PixelHeight}";
        PlaceholderText.Visibility = Visibility.Collapsed;
        SetLoading(false);
        if (retainGeometry && !UseWidthFit)
        {
            PreviewImage.Source = !IsActualSize && !IsFilteringEnabled && previousScale > 1
                ? GetScaledBitmap(previousScale)
                : bitmap;
        }
        else
        {
            ApplyZoomMode();
        }
    }

    /// <summary>Coalesces every intermediate selection into the latest source and cancels the single active conversion.</summary>
    private void QueueChannelConversion(bool preserveViewport)
    {
        _channelRequest++;
        _channelPreservesViewport = preserveViewport;
        _channelPending = true;
        ChannelError = null;
        _channelCancellation?.Cancel();
        SetLoading(true);
        StartChannelWorker();
    }

    /// <summary>Starts one draining worker; new requests replace its pending value rather than starting another task.</summary>
    private void StartChannelWorker()
    {
        if (_channelWorkerRunning || _channelSuspended || !_channelPending)
        {
            return;
        }

        _channelWorkerRunning = true;
        ChannelUpdate = RunChannelConversionsAsync();
    }

    /// <summary>Converts one owned source at a time, publishing only the latest still-mounted request on the UI context.</summary>
    private async Task RunChannelConversionsAsync()
    {
        try
        {
            while (!_channelSuspended && _channelPending && _channelSource is { } source)
            {
                _channelPending = false;
                var request = _channelRequest;
                var channel = SelectedChannel;
                var preserveViewport = _channelPreservesViewport;
                using var cancellation = new CancellationTokenSource();
                _channelCancellation = cancellation;
                try
                {
                    var pixels = await Task.Run(() => ImageChannelConverter.ToPremultipliedBgra(
                        source.Pixels.Span, channel, cancellation.Token), cancellation.Token);
                    if (request != _channelRequest || cancellation.IsCancellationRequested ||
                        _channelSuspended)
                    {
                        continue;
                    }

                    ShowBitmap(BitmapHelper.CreateFromBgra(source.Width, source.Height, pixels), preserveViewport);
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                }
                catch (Exception error)
                {
                    if (request == _channelRequest && !cancellation.IsCancellationRequested && !_channelSuspended)
                    {
                        ReportChannelFailure(error);
                    }
                }
                finally
                {
                    if (ReferenceEquals(_channelCancellation, cancellation))
                    {
                        _channelCancellation = null;
                    }
                }
            }
        }
        catch (Exception error)
        {
            ReportChannelFailure(error);
        }
        finally
        {
            _channelWorkerRunning = false;
        }
    }

    /// <summary>Shows current failure text and records callback failures without faulting an unobserved UI worker.</summary>
    private void ReportChannelFailure(Exception error)
    {
        ChannelError = error;
        try
        {
            ClearSurface();
            BindPlaceholder();
        }
        catch (Exception presentationError)
        {
            error.Data["ImagePreviewControl.FailurePresentation"] = presentationError;
        }

        try
        {
            ChannelConversionFailed?.Invoke(this, error);
        }
        catch (Exception callbackError)
        {
            error.Data["ImagePreviewControl.FailureCallback"] = callbackError;
        }
    }

    /// <summary>Uses each option's invariant identity rather than its localized caption or list position.</summary>
    private void ChannelCombo_SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_channelSelectionChanging && ChannelCombo.SelectedItem is ImageChannelOption option)
        {
            SetChannel(option.Channel);
        }
    }

    /// <summary>Adapts the toolbar to this preview's available width, independently of the window's width.</summary>
    private void Toolbar_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        UpdateToolbarLayout();
    }

    /// <summary>
    ///     Places the picture above its size line and commands, on the Explore stage. The checkerboard then shows only
    ///     behind a picture with transparent pixels.
    /// </summary>
    public bool CommandsBelow
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }
            field = value;
            Grid.SetRow(Toolbar, value ? 1 : 0);
            Grid.SetRow(Stage, value ? 0 : 1);
            UpperRow.Height = GridLength.Auto;
            LowerRow.Height = value ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
            Loaded -= OnLoadedBelow;
            Unloaded -= OnUnloadedBelow;
            PreviewImage.SizeChanged -= ShowScale;
            if (value)
            {
                PreviewImage.SizeChanged += ShowScale;
                Loaded += OnLoadedBelow;
                Unloaded += OnUnloadedBelow;
                FitStage();
            }
            else
            {
                Stage.Height = double.NaN;
            }
            Stage.Style = (Style)Application.Current.Resources[value ? "ExploreAssetStageStyle" : "MultitoolCardBorderStyle"];
            Stage.Padding = new Thickness(value ? 0 : 4);
            UpdateToolbarLayout();
        }
    }

    /// <summary>What the size line says between the pixels and the zoom, such as the size in bytes, or null.</summary>
    public string? SizeDetail { get; set; }

    /// <summary>Adds a command behind the picture's own while <see cref="CommandsBelow" /> is on, such as saving it.</summary>
    /// <param name="command">The command.</param>
    public void AddCommand(FrameworkElement command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _commands.Add(command);
        Toolbar.Children.Add(command);
        UpdateToolbarLayout();
    }

    private void ShowScale(object sender, SizeChangedEventArgs args)
    {
        if (_bitmap is not { } shown || args.NewSize.Width <= 0)
        {
            return;
        }
        double scale = args.NewSize.Width * DeviceScale * Scroller.ZoomFactor / shown.PixelWidth;
        DimensionsText.Text = string.IsNullOrEmpty(SizeDetail) ? $"{shown.PixelWidth} × {shown.PixelHeight} · {scale:0%}"
            : $"{shown.PixelWidth} × {shown.PixelHeight} · {SizeDetail} · {scale:0%}";
    }

    private void OnLoadedBelow(object sender, RoutedEventArgs args)
    {
        _stageRoot = XamlRoot;
        _stageRoot.Changed += OnStageRootChanged;
        FitStage();
    }

    private void OnUnloadedBelow(object sender, RoutedEventArgs args)
    {
        if (_stageRoot is { } root)
        {
            root.Changed -= OnStageRootChanged;
        }
        _stageRoot = null;
    }

    private void OnStageRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => FitStage();

    private void FitStage() => Stage.Height = StageHeight(XamlRoot);

    /// <summary>The height of a picture in a side panel: a third of the window, so the commands and the file's details stay in view below it.</summary>
    internal static double StageHeight(XamlRoot? root) => Math.Round(Math.Clamp((root?.Size.Height ?? 900) * .32, 215, 410));

    /// <summary>The size line over the commands: one row in a wide pane, in a side panel two equal lists, filtering, the optional choices and the rest.</summary>
    private void PlaceCommandsBelow()
    {
        bool wide = Toolbar.ActualWidth >= WideCommands;
        foreach (FrameworkElement item in (FrameworkElement[])[ZoomModeCombo, ChannelCombo, MipCombo, FrameCombo, .. _commands])
        {
            item.HorizontalAlignment = wide ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        }
        if (wide)
        {
            PlaceCommandsInOneRow();
            return;
        }
        var row = 3;
        Place(DimensionsText, 0, 0, 2);
        DimensionsText.HorizontalAlignment = HorizontalAlignment.Left;
        (DimensionsText.FontSize, DimensionsText.LineHeight) = (12, 18);
        Place(ZoomModeCombo, 1, 0, 1);
        Place(WidthFitCheckbox, 1, 0, 1);
        Place(ChannelCombo, 1, 1, 1);
        Place(FilteringCheckbox, 2, 0, 2);
        Place(MipCombo, _mipOptions.Length > 1 ? row++ : 0, 0, 2);
        Place(FrameCombo, _frameOptions.Length > 1 ? row++ : 0, 0, 2);
        Place(PaletteButton, PaletteButton.Visibility == Visibility.Visible ? row++ : 0, 0, 2);
        for (var i = 0; i < _commands.Count; i++)
        {
            Place(_commands[i], row + (i / 2), i % 2, 1);
        }
        Shape(row + ((_commands.Count + 1) / 2), 2, new GridLength(1, GridUnitType.Star));
    }

    /// <summary>Every command at its own width; the choices only some pictures have stand under the first ones.</summary>
    private void PlaceCommandsInOneRow()
    {
        FrameworkElement zoom = UseWidthFit ? WidthFitCheckbox : ZoomModeCombo;
        FrameworkElement[] first = [zoom, ChannelCombo, FilteringCheckbox, .. _commands];
        FrameworkElement[] second = [.. ((FrameworkElement[])[MipCombo, FrameCombo, PaletteButton]).Where(static item => item.Visibility == Visibility.Visible)];
        int columns = Math.Max(first.Length, second.Length) + 1;
        Place(DimensionsText, 0, 0, columns);
        DimensionsText.HorizontalAlignment = HorizontalAlignment.Left;
        (DimensionsText.FontSize, DimensionsText.LineHeight) = (12, 18);
        for (var i = 0; i < first.Length; i++)
        {
            Place(first[i], 1, i, 1);
        }
        for (var i = 0; i < second.Length; i++)
        {
            Place(second[i], 2, i, 1);
        }
        Shape(second.Length > 0 ? 3 : 2, columns, GridLength.Auto);
    }

    private void Shape(int rows, int columns, GridLength width)
    {
        Toolbar.RowSpacing = 6;
        Toolbar.ColumnSpacing = 6;
        Toolbar.RowDefinitions.Clear();
        for (var i = 0; i < rows; i++)
        {
            Toolbar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        while (Toolbar.ColumnDefinitions.Count > columns)
        {
            Toolbar.ColumnDefinitions.RemoveAt(columns);
        }
        while (Toolbar.ColumnDefinitions.Count < columns)
        {
            Toolbar.ColumnDefinitions.Add(new ColumnDefinition());
        }
        foreach (var column in Toolbar.ColumnDefinitions)
        {
            column.Width = width;
        }
    }

    private static void Place(FrameworkElement item, int row, int column, int span)
    {
        Grid.SetRow(item, row);
        Grid.SetColumn(item, column);
        Grid.SetColumnSpan(item, span);
    }

    /// <summary>Gives dimensions a real layout cell and moves channel selection to a second row in narrow panes.</summary>
    private void UpdateToolbarLayout()
    {
        if (Toolbar is null || ChannelCombo is null || DimensionsText is null)
        {
            return;
        }
        if (CommandsBelow)
        {
            PlaceCommandsBelow();
            return;
        }

        var wide = Toolbar.ActualWidth >= 560;
        var stacked = UseWidthFit && Toolbar.ActualWidth < 240;
        var nextRow = wide ? 1 : stacked ? 4 : 2;
        Grid.SetRow(MipCombo, nextRow);
        if (_mipOptions.Length > 1)
        {
            nextRow++;
        }

        Grid.SetRow(FrameCombo, nextRow);
        if (_frameOptions.Length > 1)
        {
            nextRow++;
        }

        Grid.SetRow(PaletteButton, nextRow);
        if (PaletteButton.Visibility == Visibility.Visible)
        {
            nextRow++;
        }

        while (Toolbar.ColumnDefinitions.Count < 4)
        {
            Toolbar.ColumnDefinitions.Add(new ColumnDefinition());
        }
        var rowCount = Math.Max(2, nextRow);
        while (Toolbar.RowDefinitions.Count < rowCount)
        {
            Toolbar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        while (Toolbar.RowDefinitions.Count > rowCount)
        {
            Toolbar.RowDefinitions.RemoveAt(Toolbar.RowDefinitions.Count - 1);
        }

        Toolbar.ColumnDefinitions[0].Width = wide ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        Toolbar.ColumnDefinitions[1].Width = GridLength.Auto;
        Toolbar.ColumnDefinitions[2].Width = wide ? GridLength.Auto : new GridLength(0);
        Toolbar.ColumnDefinitions[3].Width = wide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Grid.SetColumnSpan(WidthFitCheckbox, stacked ? 2 : 1);
        Grid.SetRow(FilteringCheckbox, stacked ? 1 : 0);
        Grid.SetColumn(FilteringCheckbox, stacked ? 0 : 1);
        Grid.SetColumnSpan(FilteringCheckbox, stacked ? 2 : 1);
        Grid.SetRow(ChannelCombo, wide ? 0 : stacked ? 2 : 1);
        Grid.SetColumn(ChannelCombo, wide ? 2 : 0);
        Grid.SetColumnSpan(ChannelCombo, stacked ? 2 : 1);
        Grid.SetRow(DimensionsText, wide ? 0 : stacked ? 3 : 1);
        Grid.SetColumn(DimensionsText, wide ? 3 : stacked ? 0 : 1);
        Grid.SetColumnSpan(DimensionsText, stacked ? 2 : 1);
        Grid.SetColumnSpan(MipCombo, wide ? 4 : 2);
        Grid.SetColumnSpan(FrameCombo, wide ? 4 : 2);
        Grid.SetColumnSpan(PaletteButton, wide ? 4 : 2);
    }

    /// <summary>Exposes source palette facts separately from decoded pixels and channel inspection.</summary>
    /// <param name="palette">An immutable reader-supplied palette, or null when the current image has none.</param>
    /// <remarks>
    ///     Call after SetSource on the UI thread, after rejecting stale source results. Every SetSource and Clear
    ///     retires the previous palette, even when viewport state is preserved for another mip or frame.
    ///     Reader-expanded colors and transparent indices are inspectable; no source-specific rule is executed here.
    /// </remarks>
    public void SetPalette(ScenePalette? palette)
    {
        PalettePreview.SetPalette(palette);
        PaletteButton.Visibility = palette is { Entries.Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        UpdatePaletteView();
        UpdateToolbarLayout();
    }

    /// <summary>Swaps the image for the source palette, or back, at the user's request.</summary>
    private void PaletteButton_Click(object sender, RoutedEventArgs args)
    {
        _showPalette = PaletteButton.IsChecked == true;
        UpdatePaletteView();
    }

    /// <summary>Shows the palette in place of the image while the user asked for it and the image has one.</summary>
    /// <remarks>The choice is kept across images, so stepping through paletted textures stays in palette view.</remarks>
    private void UpdatePaletteView()
    {
        var available = PaletteButton.Visibility == Visibility.Visible;
        var palette = _showPalette && available;
        PaletteButton.IsChecked = palette;
        PalettePreview.Visibility = palette ? Visibility.Visible : Visibility.Collapsed;
        ImageSurface.Visibility = palette ? Visibility.Collapsed : Visibility.Visible;
        var key = palette ? "Image.ShowPreview" : "Image.ShowPalette";
        if (key == _paletteCaption)
        {
            return;
        }

        _paletteCaption = key;
        if (_localization is { } controller)
        {
            controller.Bind(PaletteButton, ContentControl.ContentProperty,
                catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized).GetString(key));
        }
        else
        {
            PaletteButton.Content = SharedStrings.Create().GetString(key);
        }
    }

    /// <summary>Shows or hides the existing progress indicator without changing the selected bitmap.</summary>
    public void SetLoading(bool loading)
    {
        LoadingRing.IsActive = loading;
        LoadingRing.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;

        if (loading)
        {
            PlaceholderText.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>Replaces the text shown when nothing is selected.</summary>
    public void SetPlaceholderKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        _placeholderKey = key;
        _placeholderRaw = null;
        BindPlaceholder();
    }

    /// <summary>Shows a caller-provided data message without interpreting it as a resource key.</summary>
    public void SetPlaceholder(string text)
    {
        _placeholderKey = null;
        _placeholderRaw = text;
        if (_localization is { } owner)
        {
            owner.SetRaw(PlaceholderText, TextBlock.TextProperty, text);
        }
        else
        {
            PlaceholderText.Text = text;
        }
    }

    /// <summary>Uses the window's shared localization owner without replacing image or zoom state.</summary>
    public void SetLocalization(LocalizationController controller)
    {
        ArgumentNullException.ThrowIfNull(controller);
        _localization = controller;
        PalettePreview.SetLocalization(controller);
        _paletteCaption = null;
        UpdatePaletteView();
        controller.Bind(PaletteButton, ToolTipService.ToolTipProperty,
            catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized)
                .GetString("Image.PaletteHelp"));
        controller.Bind(ZoomModeCombo, AutomationProperties.NameProperty,
            catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized)
                .GetString("Image.ZoomMode"));
        controller.Bind(FitModeItem, ImageZoomOption.LabelProperty,
            catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized)
                .GetString("Image.ZoomToFit"));
        controller.Bind(FilteringCheckbox, ContentControl.ContentProperty,
            catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized)
                .GetString("Image.Filtering"));
        controller.Bind(WidthFitCheckbox, ContentControl.ContentProperty,
            catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized)
                .GetString("Image.FitWidth"));
        BindFilteringHelp();
        controller.Bind(ChannelCombo, AutomationProperties.NameProperty,
            catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized)
                .GetString("Image.Channels"));
        controller.Bind(ChannelCombo, ToolTipService.ToolTipProperty,
            catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized)
                .GetString("Image.ChannelsHelp"));
        foreach (var option in _channelOptions)
        {
            controller.Bind(option, ImageChannelOption.LabelProperty,
                catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized)
                    .GetString("Image.Channel." + option.Channel));
        }

        controller.Bind(MipCombo, AutomationProperties.NameProperty,
            catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized)
                .GetString("Image.MipLevels"));
        controller.Bind(MipCombo, ToolTipService.ToolTipProperty,
            catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized)
                .GetString("Image.MipLevelsHelp"));
        BindMipLabels();
        controller.Bind(FrameCombo, AutomationProperties.NameProperty,
            catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized)
                .GetString("Image.Frames"));
        controller.Bind(FrameCombo, ToolTipService.ToolTipProperty,
            catalog => SharedStrings.Create(catalog.Culture, controller.Language.IsPseudoLocalized)
                .GetString("Image.FramesHelp"));
        BindFrameLabels();
        BindPlaceholder();
    }

    /// <summary>Applies the retained caller resource, data text, or default shared prompt.</summary>
    private void BindPlaceholder()
    {
        if (_localization is not { } owner)
        {
            var strings = SharedStrings.Create();
            PlaceholderText.Text = ChannelError is { } error
                ? strings.Format("Image.ChannelError", error.Message)
                : _placeholderRaw ?? strings.GetString("Image.Empty");
            return;
        }

        if (ChannelError is { } failure)
        {
            owner.Bind(PlaceholderText, TextBlock.TextProperty,
                catalog => SharedStrings.Create(catalog.Culture, owner.Language.IsPseudoLocalized)
                    .Format("Image.ChannelError", failure.Message));
        }
        else if (_placeholderKey is { } key)
        {
            owner.Bind(PlaceholderText, TextBlock.TextProperty, key);
        }
        else if (_placeholderRaw is { } text)
        {
            owner.SetRaw(PlaceholderText, TextBlock.TextProperty, text);
        }
        else
        {
            owner.Bind(PlaceholderText, TextBlock.TextProperty,
                catalog => SharedStrings.Create(catalog.Culture, owner.Language.IsPseudoLocalized)
                    .GetString("Image.Empty"));
        }
    }

    /// <summary>Builds a bounded opaque checkerboard without modifying source image pixels.</summary>
    private static WriteableBitmap CreateCheckerboard(int width, int height, int cellSize)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var light = (x / cellSize + y / cellSize) % 2 == 0;
                var value = light ? (byte)148 : (byte)96;
                var offset = (y * width + x) * 4;
                pixels[offset] = value;
                pixels[offset + 1] = value;
                pixels[offset + 2] = value;
                pixels[offset + 3] = byte.MaxValue;
            }
        }

        var bitmap = new WriteableBitmap(width, height);
        using (var stream = bitmap.PixelBuffer.AsStream())
        {
            stream.Write(pixels, 0, pixels.Length);
        }

        bitmap.Invalidate();
        return bitmap;
    }

    /// <summary>Attaches to the current display scale and inherited localization owner once.</summary>
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(_observedRoot, XamlRoot))
        {
            if (_observedRoot is not null)
            {
                _observedRoot.Changed -= OnXamlRootChanged;
            }

            _observedRoot = XamlRoot;
            if (_observedRoot is not null)
            {
                _observedRoot.Changed += OnXamlRootChanged;
            }
        }

        if (Localization.Localization.GetContext(this) is { } owner)
        {
            SetLocalization(owner);
        }

        ApplyZoomMode();
        _channelSuspended = false;
        StartChannelWorker();
    }

    /// <summary>
    ///     Cancels in-flight conversion and detaches display events while retaining pixels and channel preference for
    ///     remount.
    /// </summary>
    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_observedRoot is not null)
        {
            _observedRoot.Changed -= OnXamlRootChanged;
        }

        _observedRoot = null;
        _channelSuspended = true;
        if (_channelCancellation is not null)
        {
            _channelRequest++;
            _channelPending = _channelSource is not null;
            _channelCancellation.Cancel();
        }

        _panGesture.End();
    }

    /// <summary>Preserves device-pixel sizing when the window moves to a different display scale.</summary>
    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        ApplyZoomMode();
    }

    private void BindFilteringHelp()
    {
        string key = UseWidthFit ? "Image.WidthFilteringHelp" : "Image.FilteringHelp";
        if (_localization is { } owner)
        {
            owner.Bind(FilteringCheckbox, ToolTipService.ToolTipProperty,
                catalog => SharedStrings.Create(catalog.Culture, owner.Language.IsPseudoLocalized).GetString(key));
        }
        else
        {
            ToolTipService.SetToolTip(FilteringCheckbox, SharedStrings.Create().GetString(key));
        }
    }

    private void WidthFitCheckbox_Click(object sender, RoutedEventArgs e)
    {
        ZoomModeCombo.SelectedIndex = WidthFitCheckbox.IsChecked == true ? 0 : 1;
    }

    /// <summary>Applies the selected zoom mode to the retained bitmap.</summary>
    private void ZoomModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_selectingZoom)
        {
            return;
        }

        if (ZoomModeCombo.SelectedIndex <= 1)
        {
            ZoomFactor = 1;
        }
        else
        {
            ZoomFactor = _customZoomFactor;
        }

        _pendingZoomFactor = null;
        ApplyZoomMode();
    }

    /// <summary>Reflects native gesture zoom without selecting a second image or recursively resetting the viewport.</summary>
    private void Scroller_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
    {
        if (!ContinuousZoomEnabled || !IsActualSize || _bitmap is null)
        {
            return;
        }

        var factor = Scroller.ZoomFactor;
        if (_pendingZoomFactor is { } pending && Math.Abs(factor - pending) > 0.0001f)
        {
            return;
        }

        _pendingZoomFactor = null;
        ZoomFactor = factor;
        UpdateZoomCaption();
    }

    /// <summary>Retains a live custom percentage alongside the unchanged fit and 100% commands.</summary>
    private void UpdateZoomCaption()
    {
        if (UseWidthFit)
        {
            WidthFitCheckbox.IsChecked = false;
        }
        _selectingZoom = true;
        try
        {
            if (Math.Abs(ZoomFactor - 1) < 0.0001f)
            {
                ZoomModeCombo.SelectedItem = ActualSizeItem;
            }
            else
            {
                _customZoomFactor = ZoomFactor;
                _customZoomOption.Label = (ZoomFactor * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";
                if (!ZoomModeCombo.Items.Contains(_customZoomOption))
                {
                    ZoomModeCombo.Items.Add(_customZoomOption);
                }

                ZoomModeCombo.SelectedItem = _customZoomOption;
            }
        }
        finally
        {
            _selectingZoom = false;
        }
    }

    /// <summary>Retains the checkbox preference and redraws the existing image.</summary>
    private void FilteringCheckbox_Changed(object sender, RoutedEventArgs e)
    {
        if (FilteringCheckbox is null)
        {
            return;
        }

        SetValue(FilteringEnabledProperty, FilteringCheckbox.IsChecked == true);
        ApplyZoomMode();
    }

    /// <summary>Coalesces resize-driven integer-fit work on the presentation dispatcher.</summary>
    private void Scroller_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // The integer fit scale depends on the viewport, so recompute after a resize — coalescing
        // bursts of layout passes into one low-priority pass.
        if (_bitmap is null || IsActualSize || (IsFilteringEnabled && !UseWidthFit) || _rescalePending)
        {
            return;
        }

        _rescalePending = true;
        if (!DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                _rescalePending = false;
                ApplyZoomMode();
            }))
        {
            _rescalePending = false;
        }
    }

    /// <summary>Queues a visible background update when the allocated image surface changes size.</summary>
    private void ImageSurface_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (TransparencyBackground.Visibility == Visibility.Visible)
        {
            QueueCheckerboardUpdate();
        }
    }

    /// <summary>Queues at most one pending checkerboard update and tolerates dispatcher shutdown.</summary>
    private void QueueCheckerboardUpdate()
    {
        if (_checkerboardPending)
        {
            return;
        }

        _checkerboardPending = true;
        if (!DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                _checkerboardPending = false;
                UpdateCheckerboard();
            }))
        {
            _checkerboardPending = false;
        }
    }

    /// <summary>Reuses matching checkerboard geometry and limits its longest dimension to 1024 pixels.</summary>
    private void UpdateCheckerboard()
    {
        // The surface has an allocated size before the background has a source bitmap.
        var displayWidth = ImageSurface.ActualWidth;
        var displayHeight = ImageSurface.ActualHeight;
        if (!double.IsFinite(displayWidth) || !double.IsFinite(displayHeight) ||
            displayWidth < 1 || displayHeight < 1)
        {
            return;
        }

        // Match the pane's aspect ratio so Stretch=Fill scales both axes equally and the checks stay
        // square. The bitmap is capped so a maximized pane does not allocate a display-sized buffer
        // for what is only a repeating pattern.
        var divisor = Math.Max(
            1, Math.Max(displayWidth, displayHeight) / CheckerboardMaximumDimension);
        var width = Math.Max(1, (int)Math.Round(displayWidth / divisor));
        var height = Math.Max(1, (int)Math.Round(displayHeight / divisor));
        var cellSize = Math.Max(1, (int)Math.Round(CheckerboardCellSize / divisor));

        if (width == _checkerboardWidth &&
            height == _checkerboardHeight &&
            cellSize == _checkerboardCellSize)
        {
            return;
        }

        TransparencyBackground.Source = CreateCheckerboard(width, height, cellSize);
        _checkerboardWidth = width;
        _checkerboardHeight = height;
        _checkerboardCellSize = cellSize;
    }

    /// <summary>Applies actual pixels, filtered fit, or bounded integer enlargement to the current image.</summary>
    private void ApplyZoomMode()
    {
        // ZoomModeCombo's SelectedIndex="0" raises SelectionChanged during InitializeComponent,
        // before these later-declared elements exist.
        if (Scroller is null || PreviewImage is null)
        {
            return;
        }

        if (_bitmap is null)
        {
            PreviewImage.Source = null;
            return;
        }

        if (IsActualSize)
        {
            ShowAtDevicePixels(_bitmap, 1);
            SetScrollEnabled(true);
        }
        else if (UseWidthFit)
        {
            FitAcrossWidth(_bitmap);
        }
        else if (IsFilteringEnabled)
        {
            FitToViewport();
        }
        else
        {
            // Pixel-perfect fit: the largest whole scale that fits, upscaled nearest-neighbor on the
            // CPU because WinUI's Image offers no interpolation-mode control.
            var scale = ComputeIntegerFitScale();
            if (scale < 1)
            {
                // The image is bigger than the pane, so no whole scale fits. Shrink it smoothly:
                // nearest-neighbor minification only throws away pixels and aliases, and a "fit"
                // that leaves the image overflowing is not a fit.
                FitToViewport();
            }
            else
            {
                ShowAtDevicePixels(GetScaledBitmap(scale), 1);
                SetScrollEnabled(true);
            }
        }

        Scroller.ZoomMode = ContinuousZoomEnabled && IsActualSize ? ZoomMode.Enabled : ZoomMode.Disabled;
        var targetZoom = ContinuousZoomEnabled && IsActualSize ? ZoomFactor : 1;
        if (Math.Abs(Scroller.ZoomFactor - targetZoom) > 0.0001f)
        {
            _pendingZoomFactor = targetZoom;
            Scroller.ChangeView(null, null, targetZoom, true);
        }
    }

    /// <summary>
    ///     Scales the image to the pane along its tighter axis, shrinking or enlarging as needed. The
    ///     <see cref="ScrollViewer" /> constrains it, so nothing overflows and no scrollbars appear.
    /// </summary>
    private void FitToViewport()
    {
        PreviewImage.Source = _bitmap;
        PreviewImage.Stretch = Stretch.Uniform;
        PreviewImage.ClearValue(WidthProperty);
        PreviewImage.ClearValue(HeightProperty);
        SetScrollEnabled(false);
        Scroller.ChangeView(0, 0, null, true);
    }

    /// <summary>
    ///     Sizes the element so each bitmap pixel covers exactly <paramref name="perPixel" /> device
    ///     pixels, whatever the display scaling.
    /// </summary>
    private void ShowAtDevicePixels(WriteableBitmap bitmap, int perPixel)
    {
        var scale = DeviceScale;
        PreviewImage.Source = bitmap;

        // Stretch.None would ignore the explicit size below and draw at the bitmap's DIP size.
        PreviewImage.Stretch = Stretch.Uniform;
        PreviewImage.Width = bitmap.PixelWidth * perPixel / scale;
        PreviewImage.Height = bitmap.PixelHeight * perPixel / scale;
    }

    /// <summary>Changes both scrollbar visibility and input scrolling for the selected zoom mode.</summary>
    private void SetScrollEnabled(bool enabled)
    {
        Scroller.HorizontalScrollBarVisibility =
            enabled ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        Scroller.VerticalScrollBarVisibility =
            enabled ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        Scroller.HorizontalScrollMode = enabled ? ScrollMode.Enabled : ScrollMode.Disabled;
        Scroller.VerticalScrollMode = enabled ? ScrollMode.Enabled : ScrollMode.Disabled;
    }

    /// <summary>Finds a whole-pixel fit in device coordinates, returning zero when downscaling is required.</summary>
    private int ComputeIntegerFitScale()
    {
        if (_bitmap is null)
        {
            return 1;
        }

        // Device pixels, not DIPs: on a 150% display a viewport of 300 DIPs holds 450 real pixels,
        // and scaling to the DIP count would leave the image soft at a third of the sizes.
        var raster = DeviceScale;
        var viewportWidth = Scroller.ActualWidth * raster;
        var viewportHeight = Scroller.ActualHeight * raster;
        if (viewportWidth < 1 || viewportHeight < 1)
        {
            return 1;
        }

        var scale = (int)Math.Min(
            viewportWidth / _bitmap.PixelWidth, viewportHeight / _bitmap.PixelHeight);

        // Zero means the image does not fit even at 1:1; the caller shrinks it instead of clamping
        // up to 1 and letting it overflow the pane.
        return scale < 1 ? 0 : ClampScaleToBudget(scale);
    }

    /// <summary>Reduces enlargement until the cached bitmap fits the 64 MiB allocation limit.</summary>
    private int ClampScaleToBudget(int scale)
    {
        if (_bitmap is null)
        {
            return 1;
        }

        var pixels = (long)_bitmap.PixelWidth * _bitmap.PixelHeight * 4;
        while (scale > 1 && pixels * scale * scale > MaximumScaledBytes)
        {
            scale--;
        }

        return scale;
    }

    private void FitAcrossWidth(WriteableBitmap bitmap)
    {
        double scale = PixelWidthFit.Scale(bitmap.PixelWidth, Scroller.ActualWidth, DeviceScale, IsFilteringEnabled);
        if (IsFilteringEnabled)
        {
            PreviewImage.Source = bitmap;
            PreviewImage.Stretch = Stretch.Uniform;
            PreviewImage.Width = bitmap.PixelWidth * scale / DeviceScale;
            PreviewImage.Height = bitmap.PixelHeight * scale / DeviceScale;
        }
        else if (scale >= 1)
        {
            int factor = ClampScaleToBudget((int)Math.Min(scale, Math.Sqrt(MaximumScaledBytes / 4)));
            ShowAtDevicePixels(GetScaledBitmap(factor), 1);
        }
        else
        {
            int width = Math.Max(1, (int)Math.Round(bitmap.PixelWidth * scale, MidpointRounding.AwayFromZero));
            int height = Math.Max(1, (int)Math.Round(bitmap.PixelHeight * scale, MidpointRounding.AwayFromZero));
            if (_scaledBitmap == null || !ReferenceEquals(_scaledSourceOf, bitmap) ||
                _scaledBitmap.PixelWidth != width || _scaledBitmap.PixelHeight != height)
            {
                var pixels = PixelWidthFit.Reduce(bitmap.PixelBuffer.ToArray(), bitmap.PixelWidth, bitmap.PixelHeight,
                    width, height);
                _scaledBitmap = BitmapHelper.CreateFromBgra(width, height, pixels);
                _scaledSourceOf = bitmap;
                _scaledScale = 0;
            }
            ShowAtDevicePixels(_scaledBitmap, 1);
        }
        SetScrollEnabled(true);
    }

    /// <summary>Reuses or creates one nearest-neighbor enlargement of the unchanged source bitmap.</summary>
    private WriteableBitmap GetScaledBitmap(int scale)
    {
        if (_bitmap is null)
        {
            throw new InvalidOperationException("There is no image to scale.");
        }

        if (scale <= 1)
        {
            return _bitmap;
        }

        if (_scaledBitmap is not null && ReferenceEquals(_scaledSourceOf, _bitmap) && _scaledScale == scale)
        {
            return _scaledBitmap;
        }

        var sourceWidth = _bitmap.PixelWidth;
        var sourceHeight = _bitmap.PixelHeight;
        var source = _bitmap.PixelBuffer.ToArray();
        var targetWidth = sourceWidth * scale;
        var targetHeight = sourceHeight * scale;
        var target = new byte[targetWidth * targetHeight * 4];
        var targetRowBytes = targetWidth * 4;

        for (var y = 0; y < sourceHeight; y++)
        {
            // Build one horizontally replicated row, then stamp it `scale` times.
            var rowStart = y * scale * targetRowBytes;
            for (var x = 0; x < sourceWidth; x++)
            {
                var s = (y * sourceWidth + x) * 4;
                for (var r = 0; r < scale; r++)
                {
                    var d = rowStart + (x * scale + r) * 4;
                    target[d] = source[s];
                    target[d + 1] = source[s + 1];
                    target[d + 2] = source[s + 2];
                    target[d + 3] = source[s + 3];
                }
            }

            for (var r = 1; r < scale; r++)
            {
                Buffer.BlockCopy(target, rowStart, target, rowStart + r * targetRowBytes, targetRowBytes);
            }
        }

        var scaled = BitmapHelper.CreateFromBgra(targetWidth, targetHeight, target);
        _scaledBitmap = scaled;
        _scaledSourceOf = _bitmap;
        _scaledScale = scale;
        return scaled;
    }

    /// <summary>Starts drag-to-pan only when the actual-size surface can scroll.</summary>
    private void PreviewImage_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        // Native touch and pen manipulations must remain available for optical zoom and panning.
        if (ContinuousZoomEnabled && e.Pointer.PointerDeviceType != PointerDeviceType.Mouse)
        {
            return;
        }

        if (_bitmap is null || (!IsActualSize && IsFilteringEnabled && !UseWidthFit))
        {
            return;
        }

        _panGesture.Begin(PreviewImage, Scroller, e);
    }

    /// <summary>Moves the scroll position by the pointer delta while this control owns the drag.</summary>
    private void PreviewImage_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        _panGesture.Move(e);
    }

    /// <summary>Ends a completed, canceled or lost-capture drag and releases pointer ownership.</summary>
    private void PreviewImage_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        _panGesture.End();
    }
}
