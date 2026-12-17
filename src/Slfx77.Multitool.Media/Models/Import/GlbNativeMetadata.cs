using System.Text.Json;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Admits the shared exporter's versioned metadata without interpreting unrelated source extras.</summary>
internal static class GlbNativeMetadata
{
    /// <summary>Finds one exact protocol and checks its revision, bounded structure and duplicate fields.</summary>
    /// <param name="owner">The original root, node or material object.</param>
    /// <param name="name">The protocol key understood by the calling reader.</param>
    /// <param name="context">The current import's limits, budget and cancellation.</param>
    /// <param name="protocol">The borrowed supported versioned object when present.</param>
    /// <returns>False when the owner contains no such declaration.</returns>
    /// <exception cref="InvalidDataException">The known protocol has malformed or duplicated fields.</exception>
    /// <exception cref="NotSupportedException">The declared protocol revision is not supported.</exception>
    internal static bool TryRead(JsonElement owner, string name, GlbImportContext context, out JsonElement protocol)
    {
        protocol = default;
        context.Check();
        if (!owner.TryGetProperty("extras", out var extras) || extras.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var found = false;
        var index = 0;
        foreach (var extra in extras.EnumerateObject())
        {
            context.Check(index++);
            if (!extra.NameEquals(name))
            {
                continue;
            }

            if (found)
            {
                throw new InvalidDataException($"Duplicate native GLB protocol '{name}'.");
            }

            found = true;
            protocol = extra.Value;
        }

        if (!found)
        {
            return false;
        }

        ValidateStructure(protocol, context);
        if (protocol.ValueKind != JsonValueKind.Object || !protocol.TryGetProperty("version", out var value) ||
            value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var version) || version < 1)
        {
            throw new InvalidDataException($"Native GLB protocol '{name}' requires a positive integer version.");
        }

        if (version != 1 && !(name is "multitoolMatrixAnimations" or "multitoolNodeMatrices" && version == 2))
        {
            throw new NotSupportedException($"Native GLB protocol '{name}' version {version} is not supported.");
        }

        return true;
    }

    /// <summary>Allows known protocols only at their documented owning root or collection item.</summary>
    /// <param name="extras">Opaque source extras, inspected only for recognized direct keys.</param>
    /// <param name="ownerPath">The schema walk's exact owner path.</param>
    /// <param name="token">Cancellation while scanning metadata keys.</param>
    internal static void ValidatePlacement(JsonElement extras, string ownerPath, CancellationToken token)
    {
        if (extras.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var extra in extras.EnumerateObject())
        {
            token.ThrowIfCancellationRequested();
            var expected = extra.Name switch
            {
                "multitoolNodeMatrices" or "multitoolMatrixAnimations" or "multitoolPresentationAnimations" or
                    "multitoolTransformBases" => "$",
                "multitoolNodePresentation" => "nodes",
                "multitoolMaterialPresentation" => "materials",
                "multitoolPresentation" or "multitoolBlend" => throw new NotSupportedException(
                    $"The native GLB metadata protocol '{extra.Name}' is not supported."),
                _ => null
            };
            if (expected is null)
            {
                continue;
            }

            var valid = expected == "$"
                ? ownerPath == "$"
                : ownerPath.StartsWith("$." + expected + "[", StringComparison.Ordinal) &&
                  ownerPath.EndsWith(']') && ownerPath.LastIndexOf('.') == 1;
            if (!valid)
            {
                throw new InvalidDataException($"Native GLB protocol '{extra.Name}' is misplaced at {ownerPath}.");
            }
        }
    }

    /// <summary>Bounds protocol collections and refuses ambiguous fields without applying glTF schema rules to source extras.</summary>
    private static void ValidateStructure(JsonElement value, GlbImportContext context)
    {
        context.Check();
        if (value.ValueKind == JsonValueKind.Array)
        {
            if (value.GetArrayLength() > context.Limits.MaximumCollectionCount)
            {
                throw new InvalidDataException("Native GLB metadata exceeds its collection limit.");
            }

            foreach (var child in value.EnumerateArray())
            {
                ValidateStructure(child, context);
            }
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var member in value.EnumerateObject())
            {
                context.Budget.Add(64);
                if (!names.Add(member.Name))
                {
                    throw new InvalidDataException($"Duplicate native GLB metadata member '{member.Name}'.");
                }

                ValidateStructure(member.Value, context);
            }
        }
    }
}
