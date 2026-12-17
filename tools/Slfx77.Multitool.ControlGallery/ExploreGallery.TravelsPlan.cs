// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Images;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record TourPoint(string Title, int X, int Y, string Kind);
    private sealed record TourMap(int Number, string Label, int Col, int Row, int[] Doors, string[] Rows,
        TourPoint[] Markers, int[] Neighbors);
    private sealed record TourFrame(int Map, int X, int Y, int Facing, int Yaw, string Art, string Scene, string Alt);
    private sealed record TourCatalog(string Id, string Name, TourMap[] Maps, TourFrame[] Frames);

    // Render the same recorded cell data used for picking and for the PNG. Layout slots are 35 cells.
    private sealed class TourPlan
    {
        private static readonly ScenePaletteEntry[] Palette =
        [
            new(22,26,33,255), new(150,158,170,255), new(64,200,208,255), new(240,176,64,255),
            new(238,113,122,255), new(96,205,255,255), new(0,0,0,255), new(255,255,255,255),
            new(255,0,0,255), new(0,0,255,255), new(204,0,255,255), new(39,48,58,255),
            new(117,214,164,255), new(240,144,85,255)
        ];
        private readonly byte[] _indices;
        private readonly int _size;

        public TourPlan(TourCatalog game, TourMap? map, TourFrame? pose, bool[] layers)
        {
            int scale = map is null ? 2 : 16;
            _size = (map?.Rows.Length ?? 385) * scale;
            _indices = new byte[_size * _size];
            if (map is null)
            {
                Array.Fill(_indices, (byte)6);
            }
            foreach (var m in game.Maps)
            {
                if (map is not null && m.Number != map.Number)
                {
                    continue;
                }
                int inset = m.Number == 1 ? 8 : 0;
                int x0 = map is null ? (m.Col + 5) * 35 + inset : 0;
                int y0 = map is null ? (m.Row + 5) * 35 + inset : 0;
                int n = m.Rows.Length;
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        var c = m.Rows[y][x];
                        byte ink = (byte)(layers[1]
                            ? c switch { '#' or 'P' => 6, 'W' or 'C' => 10, _ => 7 }
                            : !layers[0] ? (byte)11 : c switch { '#' => 0, 'P' => 3, 'W' or 'C' => 2, _ => 1 });
                        Rect((x0 + x) * scale, (y0 + y) * scale, scale, scale, ink);
                    }
                }
                foreach (var pin in m.Markers)
                {
                    if (!layers[2] && !layers[1])
                    {
                        continue;
                    }
                    byte ink = pin.Kind switch
                    {
                        "Monster" => layers[1] ? (byte)8 : (byte)4,
                        "Chest" => layers[1] ? (byte)9 : (byte)3,
                        _ => layers[1] ? (byte)6 : (byte)3
                    };
                    int gap = map is null || layers[1] ? 0 : 3;
                    Rect((x0 + pin.X) * scale + gap, (y0 + pin.Y) * scale + gap, scale - 2 * gap, scale - 2 * gap, ink);
                }
                for (int d = 0; d < 4; d++)
                {
                    int neighbor = m.Neighbors[d];
                    if (neighbor == 0 || !(neighbor < 0 ? layers[4] : layers[3]))
                    {
                        continue;
                    }
                    int x = x0 + (d == 1 ? n - 1 : d == 3 ? 0 : n / 2);
                    int y = y0 + (d == 2 ? n - 1 : d == 0 ? 0 : n / 2);
                    if (map is null)
                    {
                        int cx = (x0 + n / 2) * scale, cy = (y0 + n / 2) * scale;
                        int ex = cx + (d == 1 ? 35 : d == 3 ? -35 : 0);
                        int ey = cy + (d == 2 ? 35 : d == 0 ? -35 : 0);
                        Rect(Math.Min(cx, ex), Math.Min(cy, ey), Math.Abs(cx - ex) + 2, Math.Abs(cy - ey) + 2, neighbor < 0 ? (byte)13 : (byte)12);
                    }
                    else
                    {
                        Rect(x * scale, y * scale, scale, scale, neighbor < 0 ? (byte)13 : (byte)12);
                    }
                }
            }
            if (pose is not null && pose.Map == map?.Number)
            {
                Rect(pose.X * scale, pose.Y * scale, scale, scale, 6);
                Rect(pose.X * scale + 2, pose.Y * scale + 2, scale - 4, scale - 4, 5);
            }
        }

        private void Rect(int x, int y, int width, int height, byte ink)
        {
            for (int i = 0; i < height; i++)
            {
                Array.Fill(_indices, ink, (y + i) * _size + x, width);
            }
        }

        public byte[] Png() => ScenePaletteIndexImage.EncodePng(_size, _size, _indices, Palette);

        public WriteableBitmap Bitmap()
        {
            var rgb = new byte[3 * _indices.Length];
            int i = 0;
            foreach (byte key in _indices)
            {
                var c = Palette[key];
                rgb[i++] = c.R;
                rgb[i++] = c.G;
                rgb[i++] = c.B;
            }
            return BitmapHelper.CreateFromRgb(_size, _size, rgb);
        }
    }
}
