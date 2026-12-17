// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using Windows.System;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class BethesdaMapSample
    {
        private sealed partial class Atlas
        {
            private const double ZoomStep = 1.15;
            private readonly HashSet<VirtualKey> _panKeys = [];
            private readonly DispatcherTimer _panTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
            private readonly TextBlock _cursorPosition = Label("", "ExploreMetadataStyle");
            private readonly List<(float X, float Y, int Offset)> _visibleReferences = [];
            private (double X, double Y, double Zoom)? _worldCamera;
            private (double X, double Y, double Width, double Height) _room;
            private Point? _cursor;

            private Grid MapFooter()
            {
                var bar = new Grid { Margin = new Thickness(8, 0, 8, 4), ColumnSpacing = 8 };
                bar.ColumnDefinitions.Add(new ColumnDefinition());
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                _caption.TextWrapping = TextWrapping.NoWrap;
                _caption.TextTrimming = TextTrimming.CharacterEllipsis;
                _cursorPosition.TextWrapping = TextWrapping.NoWrap;
                Grid.SetColumn(_cursorPosition, 1);
                AutomationProperties.SetAutomationId(_cursorPosition, "Map.World.Coordinates");
                bar.Children.Add(_caption);
                bar.Children.Add(_cursorPosition);
                return bar;
            }

            // Both views use north-up cell units. Interior coordinates are local to the cell.
            // Keep the full sample extent stable as filters and the current selection change.
            private void ChangeExtent(WorldCell? previous)
            {
                if (_cell?.Interior == true)
                {
                    if (previous?.Id == _cell.Id)
                    {
                        return;
                    }
                    _worldCamera ??= (_centerX, _centerY, _zoom);
                    if (_objects.Length > 0)
                    {
                        double x = _objects.Min(o => o.X), y = _objects.Min(o => o.Y);
                        double w = _objects.Max(o => o.X) - x, h = _objects.Max(o => o.Y) - y;
                        _room = ((x + w / 2) / 4096, (y + h / 2) / 4096,
                            Math.Max(w, 256) / 4096, Math.Max(h, 256) / 4096);
                    }
                    else
                    {
                        _room = (0, 0, 1, 1);
                    }
                    Fit();
                }
                else if (_worldCamera is { } saved)
                {
                    (_centerX, _centerY, _zoom) = saved;
                    _worldCamera = null;
                }
            }

            private void BindNavigation()
            {
                AutomationProperties.SetHelpText(_canvas,
                    "Drag or use WASD to pan. Scroll to zoom. R fits the current map. Escape clears the object.");
                _panTimer.Tick += (_, _) => Pan();
                _canvas.KeyDown += (_, e) =>
                {
                    if (_area == null)
                    {
                        return;
                    }
                    switch (e.Key)
                    {
                        case VirtualKey.W or VirtualKey.A or VirtualKey.S or VirtualKey.D:
                            if (_panKeys.Add(e.Key) && !_panTimer.IsEnabled) { Pan(); _panTimer.Start(); }
                            break;
                        case VirtualKey.R: Fit(); break;
                        case VirtualKey.Escape: DeselectPoint(); break;
                        default: return;
                    }
                    e.Handled = true;
                };
                _canvas.KeyUp += (_, e) =>
                {
                    if (!_panKeys.Remove(e.Key))
                    {
                        return;
                    }
                    e.Handled = true;
                    if (_panKeys.Count == 0)
                    {
                        _panTimer.Stop();
                    }
                };
                _canvas.LostFocus += (_, _) => StopPan();
            }

            private void StopPan()
            {
                _panTimer.Stop();
                _panKeys.Clear();
            }

            private void Pan()
            {
                if (_drag != null || !_active || _closed)
                {
                    return;
                }
                double Step(VirtualKey key) => _panKeys.Contains(key) ? 22 / _scale : 0;
                _centerX += Step(VirtualKey.D) - Step(VirtualKey.A);
                _centerY += Step(VirtualKey.W) - Step(VirtualKey.S);
                Invalidate();
            }

            private void DeselectPoint()
            {
                if (_point != null)
                {
                    Inspect(_cell, null, false, reveal: false);
                }
            }

            private WorldPoint? Hit(Point p)
            {
                // Full object samples and map symbols take priority over the small point layer.
                WorldPoint? closest = null;
                double best = 81;
                foreach (var (x, y, point) in _hits)
                {
                    double dx = p.X - x, dy = p.Y - y;
                    double distance = dx * dx + dy * dy;
                    if (distance > best)
                    {
                        continue;
                    }
                    best = distance;
                    closest = point;
                }
                if (closest != null)
                {
                    return closest;
                }
                best = 25;
                int offset = -1;
                foreach (var (x, y, index) in _visibleReferences)
                {
                    double dx = p.X - x, dy = p.Y - y;
                    double distance = dx * dx + dy * dy;
                    if (distance > best)
                    {
                        continue;
                    }
                    best = distance;
                    offset = index;
                }
                if (offset < 0)
                {
                    return null;
                }
                var sample = _references.AsSpan(offset);
                string id = BinaryPrimitives.ReadUInt32LittleEndian(sample[12..]).ToString("X8", System.Globalization.CultureInfo.InvariantCulture);
                var px = BinaryPrimitives.ReadInt32LittleEndian(sample);
                var py = BinaryPrimitives.ReadInt32LittleEndian(sample[4..]);
                if (CellAt(px, py) is { } cell && _index!.Objects.TryGetValue(cell.Id, out var objects) &&
                    objects.FirstOrDefault(o => o.Id == id) is { } known)
                {
                    return known;
                }
                var category = _inks.Keys.ElementAt(sample[16]);
                return new WorldPoint(id, category + " · " + id, px, py, BinaryPrimitives.ReadInt32LittleEndian(sample[8..]),
                    category, sample[17] != 0);
            }

            private void UpdateHover()
            {
                if (_area == null)
                {
                    return;
                }
                var summary = _cell?.Interior == true ? _cell.Title : _area.Name + " · " + _area.Editor;
                if (_cursor is not { } p)
                {
                    _cursorPosition.Text = "";
                    _caption.Text = summary;
                    return;
                }
                double x = (_centerX + (p.X - _canvas.ActualWidth / 2) / _scale) * 4096;
                double y = (_centerY - (p.Y - _canvas.ActualHeight / 2) / _scale) * 4096;
                _cursorPosition.Text = $"X {x:F0}   Y {y:F0}";
                if (_drag == null && Hit(p) is { } obj)
                {
                    var title = obj.Type == null ? obj.Name : $"{obj.Name} · {obj.Type}";
                    _caption.Text = $"{title} ({obj.X}, {obj.Y}, {obj.Z})";
                }
                else if (_cell?.Interior != true && _coordinates.TryGetValue(GridAt(p), out var cell))
                {
                    _caption.Text = $"{cell.Title} · {cell.Id} · {cell.GridText}";
                }
                else
                {
                    _caption.Text = summary;
                }
            }
        }
    }
}
