// SPDX-License-Identifier: 0BSD
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;

namespace Slfx77.Multitool.ControlGallery;

// Exercise the gallery's real exporter and importer without a graphics device.
// Reference values come from neversoft-gba-surface.js on the private review levels.
// The digest is SHA-256 over the four binary SHA-256 values of the Float32 position
// and UV arrays, first without and then with boundary walls.
internal static class AdvanceTerrainChecks
{
    private static readonly Dictionary<string, (int Open, int Walls, string Digest)> Reference = new(StringComparer.Ordinal)
    {
        ["Hangar"] = (14739, 21363, "25f4ff5307429688675dc05c9db334fd91e55023dac0b48febc60f4c1064b261"),
        ["School II"] = (52753, 56181, "f78226e12e9a74dfa2aaafe27bce7570b662530e4ef7ddabf6b775bf3390db8b"),
        ["Marseille"] = (62755, 68633, "521a7b9d5b919602eef8354578bdf7f87c49be2e89d6b231e57fb32ea9650bd9"),
        ["Warehouse"] = (21608, 26184, "ce0bca23133ba72ee271453b708a94d06fde4dd15264894f536b00f414712cf0"),
        ["NY City"] = (61716, 68548, "86bca78d9abe8fada5a3e6a7dbd27b49438c625c7cca58657b8ceaa205e7d132"),
        ["Skate Street"] = (29462, 33438, "56a856b77c39bd0913f5dda0d6e14c77771e452a4cb9ac5861517f9e19b6e841"),
        ["Rooftops"] = (10310, 11800, "8389e215674beb5985c6aeaf086145c806a7f10d3a98c44ea7c1615bf94ba2a0"),
        ["Wind Tunnel"] = (3350, 5462, "40ce8b14044565810295b79173cfad345cc135470cb794b933bf8fcb10435adb"),
        ["pool"] = (3074, 3728, "99d9d051c80e2f46a124d9b30f7eb2069eb46ba93e13ea02ab3be6979021d004"),
    };

    public static void Run(string reportPath, string directory)
    {
        using var report = new StreamWriter(new FileStream(reportPath, FileMode.CreateNew, FileAccess.Write));
        using var file = File.OpenRead(Path.Combine(directory, "maps.bin"));
        using var index = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "index.json")));
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in index.RootElement.GetProperty("games")[0].GetProperty("levels").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString()!;
            if (!seen.Add(name) || !Reference.TryGetValue(name, out var expected))
            {
                throw new InvalidDataException("Unexpected level " + name);
            }
            var source = item.Deserialize<AdvanceTerrainSource>(JsonSerializerOptions.Web)!;
            var art = item.GetProperty("states")[0].GetProperty("art");
            file.Position = art.GetProperty("start").GetInt32();
            byte[] png = new byte[art.GetProperty("length").GetInt32()];
            file.ReadExactly(png);
            if (Convert.ToHexStringLower(SHA256.HashData(png)) != art.GetProperty("sha256").GetString())
            {
                throw new InvalidDataException(name + " artwork changed.");
            }
            using var stream = new MemoryStream(png, false);
            var image = ImageThumbnailDecoder.Decode(stream, 16 * 1024 * 1024, 16384, default);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (bool walls in new[] { false, true })
            {
                var model = new AdvanceTerrainModel(source, image, png, walls, true, true, default);
                if (model.Triangles != (walls ? expected.Walls : expected.Open) ||
                    model.EntityTriangles != source.Entities.Length * 8 || model.RailTriangles != source.Rails.Length * 48 ||
                    model.Inspect(0, model.Triangles - 1)?.Material is null ||
                    model.Inspect(1, 0)?.Label.Contains(source.Entities[0].Name, StringComparison.Ordinal) != true ||
                    (model.RailTriangles > 0 && model.Inspect(2, model.RailTriangles - 1)?.Label.StartsWith("Rail", StringComparison.Ordinal) != true))
                {
                    throw new InvalidDataException(name + " surface or overlay mapping changed.");
                }
                _ = model.Frame(.65f, false);
                _ = model.Frame(1.6f, true);
                foreach (bool tint in new[] { false, true })
                {
                    var glb = model.BuildGlb(name, tint, default);
                    var result = SceneGlbImporter.Read(glb, name + ".glb");
                    var surface = result.Meshes[0].Primitives.Single();
                    if (result.Meshes.Count != (model.RailTriangles > 0 ? 3 : 2) ||
                        surface.Indices.Count != model.Triangles * 3 || result.Images.Count != (tint ? 0 : 1))
                    {
                        throw new InvalidDataException(name + " GLB did not round-trip.");
                    }
                    if (!tint)
                    {
                        for (int projection = 0; projection < 3; projection++)
                        for (int direction = 0; direction < 4; direction++)
                        {
                            var view = new LevelRenderView(projection, direction, 1536);
                            var request = view.Frame(result, default);
                            if (Math.Max(request.Width, request.Height) != view.Size || request.BackgroundAlpha != 0)
                                throw new InvalidDataException(name + view.Suffix + " render framing failed.");
                        }
                        var vertices = surface.Vertices;
                        hash.AppendData(SHA256.HashData(MemoryMarshal.AsBytes(vertices.Select(v => v.Position).ToArray().AsSpan())));
                        hash.AppendData(SHA256.HashData(MemoryMarshal.AsBytes(vertices.Select(v => v.TexCoord).ToArray().AsSpan())));
                    }
                }
            }
            string digest = Convert.ToHexStringLower(hash.GetHashAndReset());
            report.WriteLine(JsonSerializer.Serialize(new { name, expected.Open, expected.Walls, digest, match = digest == expected.Digest }));
            if (digest != expected.Digest)
            {
                throw new InvalidDataException(name + " vertices or UVs differ from the browser.");
            }
        }
        if (seen.Count != Reference.Count)
        {
            throw new InvalidDataException("The terrain check needs all nine levels.");
        }
    }
}
