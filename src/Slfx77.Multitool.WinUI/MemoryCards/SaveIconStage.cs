// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Styles;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.MemoryCards;
using Windows.System;

namespace Slfx77.Multitool.WinUI.MemoryCards;

/// <summary>The square a save's icon is drawn in: a model that turns under the pointer or the arrow keys, or a still picture.</summary>
internal sealed partial class SaveIconStage : UserControl
{
    /// <summary>The side of the drawn square in effective pixels.</summary>
    internal const double Side = 256;

    private const float TurnPerPixel = 0.012f;
    private const float TurnPerKey = MathF.PI / 12;
    private readonly Image _image = new() { Stretch = Stretch.Uniform };
    private WriteableBitmap? _bitmap;
    private ImageSource[] _enlarged = [];
    private IReadOnlyList<DecodedImage> _pictures = [];
    private int _picture;
    private double _grabbedAt;
    private float _grabbedTurn;
    private byte[] _pixels = [];
    private Ps2IconRenderer? _renderer;
    private Ps2IconView _view;

    internal SaveIconStage()
    {
        IsTabStop = true;
        UseSystemFocusVisuals = true;
        Content = new Border
        {
            Width = Side + 2,
            Height = Side + 2,
            BorderThickness = new Thickness(1),
            Child = _image
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush").Paint(Border.BackgroundProperty, "ExploreSceneBrush");
        PointerPressed += OnPressed;
        PointerMoved += OnMoved;
        PointerReleased += (_, args) => ReleasePointerCapture(args.Pointer);
        KeyDown += OnKeyDown;
        // A window moved to a screen of another scale is drawn at that screen's pixels.
        Loaded += (_, _) =>
        {
            XamlRoot.Changed += OnRootChanged;
            OnRootChanged(XamlRoot, null);
        };
        Unloaded += (_, _) =>
        {
            if (XamlRoot is { } root)
            {
                root.Changed -= OnRootChanged;
            }
        };
    }

    /// <summary>How the model is looked at. Setting it draws the model again.</summary>
    internal Ps2IconView View
    {
        get => _view;
        set
        {
            _view = value;
            Draw();
        }
    }

    /// <summary>Shows a model.</summary>
    internal void Show(Ps2IconRenderer renderer, Ps2IconView view)
    {
        _renderer = renderer;
        View = view;
    }

    /// <summary>Takes pictures to show one at a time, at the largest whole-number scale that fits and without smoothing.</summary>
    internal void Show(IReadOnlyList<DecodedImage> pictures)
    {
        _renderer = null;
        _pictures = pictures;
        Enlarge();
        ShowPicture(0);
    }

    /// <summary>Shows one of the pictures.</summary>
    internal void ShowPicture(int index)
    {
        _picture = index;
        _image.Source = _enlarged[index];
        _image.Width = _image.Height = Side;
    }

    /// <summary>Shows nothing.</summary>
    internal void Clear()
    {
        _renderer = null;
        _bitmap = null;
        _pictures = [];
        _enlarged = [];
        _image.Source = null;
    }

    private int PixelSide => SaveIconThumbnail.Pixels(Side, XamlRoot?.RasterizationScale ?? 1);

    private void Enlarge()
    {
        var side = PixelSide;
        _enlarged = [.. _pictures.Select(picture => SaveIconThumbnail.Create(picture, side))];
    }

    private void Draw()
    {
        if (_renderer is null)
        {
            return;
        }

        var side = PixelSide;
        if (_bitmap?.PixelWidth != side)
        {
            _bitmap = new WriteableBitmap(side, side);
            _pixels = new byte[side * side * 4];
        }

        _renderer.Draw(_pixels, side, side, _view);
        SaveIconThumbnail.ToBitmapOrder(_pixels);
        _pixels.CopyTo(_bitmap.PixelBuffer);
        _bitmap.Invalidate();
        _image.Source = _bitmap;
        _image.Width = _image.Height = Side;
    }

    private void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs? args)
    {
        if (_bitmap is { } bitmap && bitmap.PixelWidth != PixelSide)
        {
            Draw();
        }
        else if (_enlarged.Length > 0 && _enlarged[0] is WriteableBitmap picture && picture.PixelWidth != PixelSide)
        {
            Enlarge();
            ShowPicture(_picture);
        }
    }

    private void OnPressed(object sender, PointerRoutedEventArgs args)
    {
        Focus(FocusState.Pointer);
        if (_renderer is null || !CapturePointer(args.Pointer))
        {
            return;
        }

        _grabbedAt = args.GetCurrentPoint(this).Position.X;
        _grabbedTurn = _view.Turn;
        args.Handled = true;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs args)
    {
        if (_renderer is not null && PointerCaptures is { Count: > 0 })
        {
            View = _view with { Turn = _grabbedTurn + (float)(args.GetCurrentPoint(this).Position.X - _grabbedAt) * TurnPerPixel };
        }
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (_renderer is null || args.Key is not (VirtualKey.Left or VirtualKey.Right))
        {
            return;
        }

        View = _view with { Turn = _view.Turn + (args.Key == VirtualKey.Left ? -TurnPerKey : TurnPerKey) };
        args.Handled = true;
    }
}
