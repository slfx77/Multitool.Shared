// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using SharpGLTF.Memory;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.ControlGallery;

// Optional fields in the private cartridge index. GBC maps only have the raster planes.
internal record AdvanceTerrainSource
{
    public int Columns { get; init; }
    public int Rows { get; init; }
    public int[] Origin { get; init; } = [];
    public GridData? Grid { get; init; }
    public Entity[] Entities { get; init; } = [];
    public Rail[] Rails { get; init; } = [];
    public int RailCells { get; init; }
    public sealed record GridData(int Length, string Sha256, string Heights, byte[] Gzip);
    public sealed record Entity(float X, float Y, float Z, string Name, string Category);
    public sealed record Rail(int X, int Y, float[][] Points);
}

// The review carries sampled heights, not cartridge code. Keep the units, UVs and
// face ownership in step with designs/explore/public/demo/neversoft-gba-surface.js.
internal sealed class AdvanceTerrainModel
{
    private static readonly int[] Palette =
    [
        0xa8aab0, 0xce986c, 0x76be84, 0xc07676, 0x8a96ca, 0xd4be76, 0x94caca, 0xca8abe,
        0x80ac76, 0xb6b680, 0x9e80c0, 0xdeac8a, 0x769eb6, 0xcaca9e, 0xac8a80, 0x8ac0ac,
        0xe87662, 0x969696, 0xbed494, 0x6c8ca2, 0xd49eca, 0x9eca76, 0xb6809e, 0x80c0ca,
        0xcab6b6, 0xacca8a, 0x90a6c4, 0xce907c, 0x7cc486, 0xc47c7c, 0xbaba86, 0x9a86c4,
        0x86a6ba, 0xcecea6, 0xb09086, 0x90c4b0, 0xec7c68
    ];

    private readonly record struct Vertex(Vector3 Point, Vector2 UV, bool Outside);
    private sealed record Cell(int Material, float[] Heights, bool Boundary);
    private readonly AdvanceTerrainSource _source;
    private readonly Cell[] _cells;
    private readonly int _width, _height;
    private readonly bool[]? _outside;
    private readonly byte[] _png;
    private readonly List<Vector3> _surface = [], _entities = [], _rails = [];
    private readonly List<Vector2> _uv = [];
    private readonly List<int> _owners = [], _railSegments = [];

    public Bounds3 Bounds { get; }
    public int Triangles => _owners.Count;
    public int EntityTriangles => _entities.Count / 3;
    public int RailTriangles => _rails.Count / 3;

    public AdvanceTerrainModel(AdvanceTerrainSource source, DecodedImage image, byte[] png,
        bool walls, bool entities, bool rails, CancellationToken token)
    {
        _source = source;
        _png = png;
        _width = image.Width;
        _height = image.Height;
        _cells = ReadGrid(source, token);
        _outside = OutsideArt(image, token);
        for (int index = 0; index < _cells.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (walls || !_cells[index].Boundary)
            {
                AddCell(index, walls);
            }
        }
        if (Triangles == 0)
        {
            throw new InvalidDataException("The level has no visible terrain.");
        }
        var min = _surface[0];
        var max = min;
        foreach (var p in _surface)
        {
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        Bounds = new Bounds3(min, max);
        if (entities)
        {
            foreach (var entity in source.Entities)
            {
                AddMarker(new Vector3(entity.Y, entity.Z, entity.X));
            }
        }
        if (rails)
        {
            for (int i = 0; i < source.Rails.Length; i++)
            {
                var points = source.Rails[i].Points;
                for (int j = 1; j < points.Length; j++)
                {
                    AddBar(i, new Vector3(points[j - 1]), new Vector3(points[j]));
                }
            }
        }
    }

    private static Cell[] ReadGrid(AdvanceTerrainSource source, CancellationToken token)
    {
        static string Digest(ReadOnlySpan<byte> data) => Convert.ToHexStringLower(SHA256.HashData(data));
        if (source is not { Grid: { } grid, Origin.Length: 2, Columns: > 0 and <= 256, Rows: > 0 and <= 256 } ||
            grid.Gzip.Length != grid.Length || Digest(grid.Gzip) != grid.Sha256)
        {
            throw new InvalidDataException("Missing or damaged collision grid.");
        }
        int count = source.Columns * source.Rows;
        var data = new byte[count * 101];
        using var buffer = new MemoryStream(grid.Gzip, false);
        using var gzip = new GZipStream(buffer, CompressionMode.Decompress);
        gzip.ReadExactly(data);
        if (gzip.ReadByte() != -1 || Digest(data.AsSpan(count)) != grid.Heights)
        {
            throw new InvalidDataException("Collision samples do not match the selected level.");
        }
        var result = new Cell[count];
        for (int i = 0; i < count; i++)
        {
            token.ThrowIfCancellationRequested();
            if (data[i] >= Palette.Length)
            {
                throw new InvalidDataException("Unknown terrain material.");
            }
            var h = new float[25];
            bool boundary = false;
            for (int j = 0; j < h.Length; j++)
            {
                h[j] = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(count + 4 * (25 * i + j))) / 4096f;
                boundary |= j % 5 % 2 == 0 && j / 5 % 2 == 0 && h[j] > 30;
            }
            result[i] = new Cell(data[i], h, boundary);
        }
        return result;
    }

    // Only remove black connected to the edge. Interior black pixels are painted details.
    private static bool[]? OutsideArt(DecodedImage image, CancellationToken token)
    {
        int w = image.Width, h = image.Height, size = w * h;
        var outside = new bool[size];
        var queue = new Queue<int>();
        void Visit(int i)
        {
            var pixel = image.Pixels.Span.Slice(i * 4, 3);
            if (!outside[i] && (pixel[0] | pixel[1] | pixel[2]) == 0)
            {
                outside[i] = true;
                queue.Enqueue(i);
            }
        }
        for (int x = 0; x < w; x++)
        {
            Visit(x);
            Visit(size - w + x);
        }
        for (int y = 0; y < size; y += w)
        {
            Visit(y);
            Visit(y + w - 1);
        }
        if (queue.Count == 0)
        {
            return null;
        }
        while (queue.TryDequeue(out int i))
        {
            token.ThrowIfCancellationRequested();
            if (i % w > 0)
            {
                Visit(i - 1);
            }
            if (i % w < w - 1)
            {
                Visit(i + 1);
            }
            if (i >= w)
            {
                Visit(i - w);
            }
            if (i < size - w)
            {
                Visit(i + w);
            }
        }
        return outside;
    }

    private void AddCell(int index, bool walls)
    {
        int columns = _source.Columns, x = index % columns, y = index / columns;
        var h = _cells[index].Heights;
        Vertex Point(int i, int j, float z)
        {
            int wx = (x * 4 + i) * 12, wy = (y * 4 + j) * 12;
            float u = (float)(_source.Origin[0] + wy - wx) / _width;
            float v = (_source.Origin[1] + (wx + wy) / 2 - z * 16) / _height;
            int px = (int)(u * _width), py = (int)(v * _height);
            bool blank = _outside is not null &&
                (px < 0 || py < 0 || px >= _width || py >= _height || _outside[py * _width + px]);
            return new Vertex(new Vector3(wy, z * 16, wx), new Vector2(u, v), blank);
        }

        Span<Vertex> points = stackalloc Vertex[25];
        for (int k = 0; k < points.Length; k++)
        {
            points[k] = Point(k % 5, k / 5, h[k]);
        }
        for (int j = 0; j < 4; j++)
        {
            for (int i = 0; i < 4; i++)
            {
                int k = j * 5 + i;
                Quad(index, points[k], points[k + 1], points[k + 6], points[k + 5]);
            }
        }

        // Close exposed height differences with a skirt, including edges against hidden walls.
        ReadOnlySpan<(int X, int Y)> directions = [(1, 0), (0, 1), (-1, 0), (0, -1)];
        foreach (var (dx, dy) in directions)
        {
            int next = index + dx + dy * columns;
            var neighbor = x + dx >= 0 && x + dx < columns && next >= 0 && next < _cells.Length
                && (walls || !_cells[next].Boundary) ? _cells[next].Heights : null;
            int offset = dy * 20 + dx * 4;
            for (int t = 0; t < 4; t++)
            {
                int i = dx == 0 ? t : dx > 0 ? 4 : 0, j = dy == 0 ? t : dy > 0 ? 4 : 0;
                int u = i + Math.Abs(dy), v = j + Math.Abs(dx);
                int p = j * 5 + i, q = v * 5 + u;
                float low = MathF.Min(h[p], h[q]) - .5f;
                float c = MathF.Min(h[q], neighbor?[q - offset] ?? low);
                float d = MathF.Min(h[p], neighbor?[p - offset] ?? low);
                if (h[p] - d >= .0001f || h[q] - c >= .0001f)
                {
                    Quad(index, points[p], points[q], Point(u, v, c), Point(i, j, d));
                }
            }
        }
    }

    private void Quad(int index, Vertex a, Vertex b, Vertex c, Vertex d)
    {
        if (!a.Outside || !b.Outside || !c.Outside || !d.Outside)
        {
            Triangle(index, a, b, c);
            Triangle(index, a, c, d);
        }
    }

    private void Triangle(int index, Vertex a, Vertex b, Vertex c)
    {
        if (Vector3.Cross(b.Point - a.Point, c.Point - a.Point) == Vector3.Zero)
        {
            return;
        }
        _surface.Add(a.Point);
        _surface.Add(b.Point);
        _surface.Add(c.Point);
        _uv.Add(a.UV);
        _uv.Add(b.UV);
        _uv.Add(c.UV);
        _owners.Add(index);
    }

    private void AddMarker(Vector3 foot)
    {
        const float radius = 5.6f;
        var center = foot + Vector3.UnitY * radius;
        var top = center + Vector3.UnitY * radius;
        var x = Vector3.UnitX * radius;
        var z = Vector3.UnitZ * radius;
        ReadOnlySpan<Vector3> ring = [center + x, center + z, center - x, center - z];
        for (int i = 0; i < 4; i++)
        {
            var a = ring[i];
            var b = ring[(i + 1) % 4];
            _entities.AddRange([top, b, a, a, b, foot]);
        }
    }

    private void AddBar(int rail, Vector3 start, Vector3 end)
    {
        if (start == end)
        {
            return;
        }
        var axis = Vector3.Normalize(end - start);
        var hint = MathF.Abs(axis.Y) > .9f ? Vector3.UnitX : Vector3.UnitY;
        var side = 1.28f * Vector3.Normalize(Vector3.Cross(axis, hint));
        var up = 1.28f * Vector3.Normalize(Vector3.Cross(side, axis));
        ReadOnlySpan<Vector3> ring = [-side - up, side - up, side + up, -side + up];
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => _rails.AddRange([a, b, c, a, c, d]);
        Face(start + ring[0], start + ring[1], start + ring[2], start + ring[3]);
        Face(end + ring[1], end + ring[0], end + ring[3], end + ring[2]);
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            Face(start + ring[i], end + ring[i], end + ring[j], start + ring[j]);
        }
        _railSegments.Add(rail);
    }

    public CameraNavigationState Frame(float aspect, bool top)
    {
        var direction = top ? Vector3.UnitY : Vector3.One;
        var camera = CameraFraming.Orthographic(Bounds, direction, top ? -Vector3.UnitZ : Vector3.UnitY, aspect, .01);
        float extent = 0;
        foreach (var point in _surface)
        {
            var v = point - Bounds.Center;
            extent = Math.Max(extent, Math.Max(Math.Abs(Vector3.Dot(v, camera.Pose.Right)) / aspect,
                Math.Abs(Vector3.Dot(v, camera.Pose.Up))));
        }
        var radius = Bounds.Radius;
        var lens = CameraLens.Orthographic(2.16f * extent, camera.Lens.Near, camera.Lens.Far);
        return new CameraNavigationState(camera.Pose.Position, Bounds.Center, camera.Pose.Up, lens,
            new CameraNavigationLimits(radius * .01, radius * 40, (float)(radius * .001), Math.Max((float)(radius * 40), lens.VerticalExtent)));
    }

    public sealed record Pick(string Label, string? Coordinates = null, int? Material = null, string? Heights = null,
        bool Boundary = false);

    public Pick? Inspect(int node, int triangle)
    {
        int x, y;
        string label = "";
        if (node == 0 && triangle >= 0 && triangle < Triangles)
        {
            int index = _owners[triangle];
            x = index % _source.Columns;
            y = index / _source.Columns;
        }
        else if (node == 1 && triangle >= 0 && triangle < EntityTriangles)
        {
            var entity = _source.Entities[triangle / 8];
            label = $"{entity.Name} · {entity.Category}";
            x = (int)MathF.Floor(entity.X / 48);
            y = (int)MathF.Floor(entity.Y / 48);
        }
        else if (node == (EntityTriangles > 0 ? 2 : 1) && triangle >= 0 && triangle < RailTriangles)
        {
            var rail = _source.Rails[_railSegments[triangle / 12]];
            label = "Rail · Grind surface";
            x = rail.X;
            y = rail.Y;
        }
        else
        {
            return null;
        }
        if (x < 0 || x >= _source.Columns || y < 0 || y >= _source.Rows)
        {
            return new Pick(label + " · Outside the collision grid");
        }
        var cell = _cells[y * _source.Columns + x];
        return new Pick(label, $"{x}, {y}", cell.Material, $"{cell.Heights.Min():F2} – {cell.Heights.Max():F2}", cell.Boundary);
    }

    // One mesh per switchable layer. Preserve triangle order for picks. Material
    // colors are a diagnostic view only. The saved GLB always uses the artwork.
    public byte[] BuildGlb(string name, bool tint, CancellationToken token)
    {
        var model = ModelRoot.CreateModel();
        var scene = model.UseScene(0);
        model.DefaultScene = scene;
        void Attribute<T>(MeshPrimitive primitive, string key, List<T> values, DimensionType type) where T : unmanaged
        {
            token.ThrowIfCancellationRequested();
            var bytes = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(values)).ToArray();
            var view = model.UseBufferView(bytes, target: BufferMode.ARRAY_BUFFER);
            var accessor = model.CreateAccessor();
            accessor.SetVertexData(view, 0, values.Count, new AttributeFormat(type, EncodingType.FLOAT, false));
            primitive.SetVertexAccessor(key, accessor);
        }
        MeshPrimitive Part(string title, List<Vector3> positions, Vector4 color, bool lit = false)
        {
            var material = model.CreateMaterial(title);
            if (lit)
            {
                material.InitializePBRMetallicRoughness();
                material.FindChannel("MetallicRoughness")!.Value.SetFactor("MetallicFactor", 0);
            }
            else
            {
                material.InitializeUnlit();
            }
            material.DoubleSided = true;
            var channel = material.FindChannel("BaseColor")!.Value;
            channel.Color = color;
            var mesh = model.CreateMesh(title);
            scene.CreateNode(title).Mesh = mesh;
            var part = mesh.CreatePrimitive();
            part.Material = material;
            Attribute(part, "POSITION", positions, DimensionType.VEC3);
            return part;
        }

        var surface = Part(name, _surface, Vector4.One, tint);
        if (tint)
        {
            var colors = new List<Vector3>(_surface.Count);
            var normals = new List<Vector3>(_surface.Count);
            for (int i = 0; i < _surface.Count; i += 3)
            {
                int rgb = Palette[_cells[_owners[i / 3]].Material];
                var color = new Vector3(rgb >> 16, rgb >> 8 & 255, rgb & 255) / 255;
                var normal = Vector3.Normalize(Vector3.Cross(_surface[i + 1] - _surface[i], _surface[i + 2] - _surface[i]));
                colors.AddRange([color, color, color]);
                normals.AddRange([normal, normal, normal]);
            }
            Attribute(surface, "COLOR_0", colors, DimensionType.VEC3);
            Attribute(surface, "NORMAL", normals, DimensionType.VEC3);
        }
        else
        {
            Attribute(surface, "TEXCOORD_0", _uv, DimensionType.VEC2);
            var channel = surface.Material.FindChannel("BaseColor")!.Value;
            channel.SetTexture(0, model.UseImage(new MemoryImage(_png)), ws: TextureWrapMode.CLAMP_TO_EDGE,
                wt: TextureWrapMode.CLAMP_TO_EDGE, min: TextureMipMapFilter.NEAREST, mag: TextureInterpolationFilter.NEAREST);
        }
        if (EntityTriangles > 0)
        {
            Part("Entities", _entities, new Vector4(1, .47932f, .08438f, 1));
        }
        if (RailTriangles > 0)
        {
            Part("Rails", _rails, new Vector4(.06125f, .78354f, 1, 1));
        }
        token.ThrowIfCancellationRequested();
        return model.WriteGLB().ToArray();
    }
}
