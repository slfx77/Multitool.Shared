// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Small JSON navigation helpers shared by exact dump assertions; no serialization oracle is generated.</summary>
internal static class ModelDumpJsonTestHelper
{
    /// <summary>Writes a model with the current test token and parses the captured bytes into a JSON document.</summary>
    /// <param name="document">The model to serialize through the production writer.</param>
    /// <returns>The parsed document, which the caller must dispose.</returns>
    internal static JsonDocument Dump(ModelDocument document)
    {
        using var output = new MemoryStream();
        ModelDocumentJsonWriter.Write(output, document, TestContext.Current.CancellationToken);
        return JsonDocument.Parse(output.ToArray());
    }

    /// <summary>Selects the first primitive of the first mesh in the dumped document.</summary>
    /// <param name="json">The owning parsed dump document.</param>
    /// <returns>The primitive element, valid while its owning document remains alive.</returns>
    internal static JsonElement Primitive(JsonDocument json)
    {
        return json.RootElement.GetProperty("document").GetProperty("meshes")[0].GetProperty("primitives")[0];
    }

    /// <summary>Materializes a JSON array as signed 32-bit integers for exact sequence comparisons.</summary>
    /// <param name="array">The JSON numeric array.</param>
    /// <returns>A new integer array in the original element order.</returns>
    internal static int[] Integers(JsonElement array)
    {
        return array.EnumerateArray().Select(value => value.GetInt32()).ToArray();
    }

    /// <summary>Compares expected and parsed single-precision values by their exact IEEE bit patterns.</summary>
    /// <param name="expected">The expected float sequence.</param>
    /// <param name="array">The JSON values to read as single-precision numbers.</param>
    internal static void Singles(float[] expected, JsonElement array)
    {
        Assert.Equal(expected.Select(BitConverter.SingleToInt32Bits),
            array.EnumerateArray().Select(value => BitConverter.SingleToInt32Bits(value.GetSingle())));
    }
}
