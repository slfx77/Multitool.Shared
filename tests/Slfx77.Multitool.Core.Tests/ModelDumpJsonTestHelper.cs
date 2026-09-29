// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Small JSON navigation helpers shared by exact dump assertions; no serialization oracle is generated.</summary>
internal static class ModelDumpJsonTestHelper
{
    internal static JsonDocument Dump(ModelDocument document)
    {
        using var output = new MemoryStream();
        ModelDocumentJsonWriter.Write(output, document, TestContext.Current.CancellationToken);
        return JsonDocument.Parse(output.ToArray());
    }

    internal static JsonElement Primitive(JsonDocument json)
    {
        return json.RootElement.GetProperty("document").GetProperty("meshes")[0].GetProperty("primitives")[0];
    }

    internal static int[] Integers(JsonElement array)
    {
        return array.EnumerateArray().Select(value => value.GetInt32()).ToArray();
    }

    internal static void Singles(float[] expected, JsonElement array)
    {
        Assert.Equal(expected.Select(BitConverter.SingleToInt32Bits),
            array.EnumerateArray().Select(value => BitConverter.SingleToInt32Bits(value.GetSingle())));
    }
}
