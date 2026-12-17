// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;

namespace Slfx77.Multitool.ControlGallery.Worlds;

// The sample follows BMT's cell-aligned export convention. Row zero is at
// minimum world Y, even though PNG scanlines start at the north edge.
internal readonly record struct ReviewGrid(int X0, int X1, int Y0, int Y1)
{
    public int Width => X1 - X0 + 1;
    public int Height => Y1 - Y0 + 1;
    public int LongEdge => Math.Max(Width, Height);
}

internal sealed record ReviewMapPlan(ReviewGrid Grid, int Layer, int LongEdge, bool Tiled, int TileLimit)
{
    public static readonly string[] Names = ["Heightmap", "Vertex colors", "Terrain regions", "Terrain textures", "Slope / hillshade"];
    private static readonly string[] Ids = ["Heightmap", "VertexColors", "TerrainRegions", "TerrainTextures", "Slope"];
    public int Native => Layer == 3 ? 132 : 33;
    public int Requested => Math.Clamp(LongEdge / Grid.LongEdge, 1, Layer == 3 ? 1056 : 132);
    public int Density => Tiled ? Math.Min(Requested, TileLimit) : Math.Min(Requested, 16384 / Grid.LongEdge);
    public int Stride => Tiled ? TileLimit / Density : Grid.LongEdge;
    public int Columns => (Grid.Width + Stride - 1) / Stride;
    public int Rows => (Grid.Height + Stride - 1) / Stride;
    public int Width => Grid.Width * Density;
    public int Height => Grid.Height * Density;
    public int Preset(double scale) => Math.Clamp((int)Math.Round(Native * scale) * Grid.LongEdge, 32, 131072);

    public ReviewGrid Tile(int row, int column)
    {
        int x = Grid.X0 + column * Stride, y = Grid.Y0 + row * Stride;
        return new(x, Math.Min(x + Stride - 1, Grid.X1), y, Math.Min(y + Stride - 1, Grid.Y1));
    }

    public async Task SaveAsync(string target, Func<ReviewGrid, ReviewMapPlan, CancellationToken, byte[]> encode,
        IProgress<int> progress, CancellationToken token)
    {
        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var stem = Path.GetFileNameWithoutExtension(target);
        try
        {
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using var archive = Tiled ? new ZipArchive(output, ZipArchiveMode.Create, true) : null;
                var tiles = new List<object>();
                for (int row = 0; row < Rows; row++)
                {
                    for (int col = 0; col < Columns; col++)
                    {
                        token.ThrowIfCancellationRequested();
                        var tile = Tile(row, col);
                        var png = encode(tile, this, token);
                        if (archive is null) { await output.WriteAsync(png, token); }
                        else
                        {
                            string file = $"{stem}_r{row}_c{col}.png";
                            await using var part = await archive.CreateEntry(file, CompressionLevel.NoCompression).OpenAsync(token);
                            await part.WriteAsync(png, token);
                            tiles.Add(new
                            {
                                row,
                                col,
                                file,
                                gridX0 = tile.X0,
                                gridX1 = tile.X1,
                                gridY0 = tile.Y0,
                                gridY1 = tile.Y1,
                                imageW = tile.Width * Density,
                                imageH = tile.Height * Density
                            });
                        }
                        progress.Report(row * Columns + col + 1);
                    }
                }
                if (archive is not null)
                {
                    await using var file = await archive.CreateEntry(stem + "_manifest.json").OpenAsync(token);
                    await JsonSerializer.SerializeAsync(file, new
                    {
                        format = "BethesdaMultitool.WorldMapTileManifest",
                        version = 1,
                        layer = Ids[Layer],
                        pixelsPerCell = Density,
                        tilesWide = Columns,
                        tilesTall = Rows,
                        gridX0 = Grid.X0,
                        gridX1 = Grid.X1,
                        gridY0 = Grid.Y0,
                        gridY1 = Grid.Y1,
                        tiles
                    }, cancellationToken: token);
                }
            }
            token.ThrowIfCancellationRequested();
            File.Move(temporary, target, overwrite: true);
        }
        finally { if (File.Exists(temporary)) { File.Delete(temporary); } }
    }
}

// Encode rows as they are sampled. A 16,384-square tile must not allocate a
// gigabyte-sized intermediate bitmap just to pass it to the platform encoder.
internal sealed record ReviewMapPixels(ReviewGrid Land, byte[] Rgb, (double X, double Y)[] Points, bool GridLines)
{
    public byte[] Image(ReviewGrid tile, ReviewMapPlan plan, CancellationToken token)
    {
        int density = plan.Density, width = tile.Width * density, height = tile.Height * density;
        var markers = Points.Select(p => (X: (int)Math.Floor((p.X - tile.X0) * density),
            Y: (int)Math.Floor((tile.Y1 + 1 - p.Y) * density))).ToArray();
        using var png = new MemoryStream();
        png.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        Span<byte> header = stackalloc byte[13];
        header.Clear();
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 8; header[9] = 2;
        Chunk(png, "IHDR"u8, header);
        using var data = new MemoryStream();
        using (var zip = new ZLibStream(data, CompressionLevel.Fastest, true))
        {
            var scan = new byte[width * 3 + 1];
            for (int y = 0; y < height; y++)
            {
                token.ThrowIfCancellationRequested();
                int sy = (Land.Y1 - tile.Y1) * 8 + (2 * y + 1) * 4 / density;
                for (int x = 0; x < width; x++)
                {
                    int sx = (tile.X0 - Land.X0) * 8 + (2 * x + 1) * 4 / density;
                    int i = 1 + 3 * x;
                    Sample(sx, sy, scan.AsSpan(i, 3));
                    if (GridLines && density >= 4 && (x % density == 0 || y % density == 0))
                    { for (int c = 0; c < 3; c++) { scan[i + c] = (byte)((scan[i + c] * 4 + 192) / 5); } }
                }
                foreach (var m in markers)
                {
                    int dy = y - m.Y;
                    if (Math.Abs(dy) > 4) { continue; }
                    for (int x = Math.Max(0, m.X - 4); x <= Math.Min(width - 1, m.X + 4); x++)
                    {
                        int r = (x - m.X) * (x - m.X) + dy * dy;
                        if (r > 16) { continue; }
                        int i = 1 + x * 3;
                        scan[i] = r <= 9 ? (byte)244 : (byte)74;
                        scan[i + 1] = r <= 9 ? (byte)190 : (byte)48;
                        scan[i + 2] = r <= 9 ? (byte)96 : (byte)24;
                    }
                }
                zip.Write(scan);
            }
        }
        Chunk(png, "IDAT"u8, data.GetBuffer().AsSpan(0, (int)data.Length));
        Chunk(png, "IEND"u8, []);
        return png.ToArray();
    }

    public byte[] Preview(ReviewMapPlan plan)
    {
        int width = Math.Max(1, 320 * plan.Width / plan.Height), height = 320;
        var pixels = new byte[width * height * 4];
        var grid = plan.Grid;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int sx = (grid.X0 - Land.X0) * 8 + x * grid.Width * 8 / width;
                int sy = (Land.Y1 - grid.Y1) * 8 + y * grid.Height * 8 / height;
                int i = (y * width + x) * 4;
                Sample(sx, sy, pixels.AsSpan(i, 3));
                pixels[i + 3] = 255;
                if (GridLines && plan.Density >= 4 && width >= grid.Width * 2 && height >= grid.Height * 2 &&
                    (x * grid.Width % width < grid.Width || y * grid.Height % height < grid.Height))
                { for (int c = 0; c < 3; c++) { pixels[i + c] = (byte)((pixels[i + c] * 4 + 192) / 5); } }
            }
        }
        foreach (var point in Points)
        {
            int x = (int)Math.Floor((point.X - grid.X0) * width / grid.Width);
            int y = (int)Math.Floor((grid.Y1 + 1 - point.Y) * height / grid.Height);
            if ((uint)x < width && (uint)y < height)
            {
                int i = (y * width + x) * 4;
                pixels[i] = 244; pixels[i + 1] = 190; pixels[i + 2] = 96;
            }
        }
        void Guide(int x, int y)
        {
            int i = (y * width + x) * 4;
            pixels[i] = 91; pixels[i + 1] = 214; pixels[i + 2] = 255;
        }
        for (int i = 1; i < plan.Columns; i++)
        { for (int y = 0; y < height; y++) { Guide(i * plan.Stride * width / grid.Width, y); } }
        for (int i = 1; i < plan.Rows; i++)
        { for (int x = 0; x < width; x++) { Guide(x, height - 1 - i * plan.Stride * height / grid.Height); } }
        return Slfx77.Multitool.Media.Images.PngExporter.WritePngToMemory(width, height, pixels);
    }

    private void Sample(int x, int y, Span<byte> pixel)
    {
        if ((uint)x < Land.Width * 8 && (uint)y < Land.Height * 8)
        { Rgb.AsSpan(3 * (y * Land.Width * 8 + x), 3).CopyTo(pixel); }
        else { pixel[0] = 25; pixel[1] = 27; pixel[2] = 32; }
    }

    private static void Chunk(Stream target, ReadOnlySpan<byte> tag, ReadOnlySpan<byte> body)
    {
        Span<byte> field = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(field, body.Length);
        target.Write(field); target.Write(tag); target.Write(body);
        uint crc = Update(Update(uint.MaxValue, tag), body);
        BinaryPrimitives.WriteUInt32BigEndian(field, ~crc);
        target.Write(field);
        static uint Update(uint crc, ReadOnlySpan<byte> items)
        {
            foreach (var item in items)
            {
                crc ^= item;
                for (int i = 0; i < 8; i++) { crc = (crc >> 1) ^ ((crc & 1) == 1 ? 0xedb88320u : 0); }
            }
            return crc;
        }
    }
}
