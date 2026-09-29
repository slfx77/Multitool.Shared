// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises the Core dump boundary in the existing reflection-disabled application test host.</summary>
public sealed class ModelDocumentJsonWriterReflectionTests
{
    /// <summary>The explicit writer supports retained geometry and diagnostic scalar types without serializer reflection.</summary>
    [Fact]
    public void WritesExactModelWithoutReflectionSerialization()
    {
        Assert.False(JsonSerializer.IsReflectionEnabledByDefault);
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var source = new ModelDocument("fixture", "triangle", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("primitive", vertices, [0, 1, 2])])],
            diagnostics: [new SceneDiagnostic("fixture.message", DocumentText.Resource("exact.key", ulong.MaxValue))]);
        using var output = new MemoryStream();
        ModelDocumentJsonWriter.Write(output, source, TestContext.Current.CancellationToken);
        using var json = JsonDocument.Parse(output.ToArray());
        var document = json.RootElement.GetProperty("document");
        Assert.Equal(1, json.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("triangle", document.GetProperty("name").GetString());
        Assert.Equal(new[] { 0, 1, 2 }, document.GetProperty("meshes")[0].GetProperty("primitives")[0]
            .GetProperty("indices").EnumerateArray().Select(value => value.GetInt32()));
        var message = document.GetProperty("diagnostics")[0].GetProperty("message");
        Assert.Equal("resource", message.GetProperty("kind").GetString());
        Assert.Equal("exact.key", message.GetProperty("value").GetString());
        Assert.Equal("uint64", message.GetProperty("arguments")[0].GetProperty("type").GetString());
        Assert.Equal("18446744073709551615", message.GetProperty("arguments")[0].GetProperty("value").GetString());
        Assert.True(output.CanWrite);
    }
}
