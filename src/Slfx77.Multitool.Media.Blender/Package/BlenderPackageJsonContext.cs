// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Source-generated serialization for <c>manifest.json</c>: camelCase names, omitted nulls, compact output.</summary>
/// <remarks>
///     Property order is declaration order, so two writes of one document produce identical bytes. The partial
///     declaration is required by the System.Text.Json source generator, as for the shared <c>SceneJsonContext</c>.
///     Verbatim payloads are written through <see cref="BlenderPackageRawJsonConverter" />, never through typed
///     properties.
/// </remarks>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = false,
    Converters = new[] { typeof(BlenderPackageDoubleConverter), typeof(BlenderPackageSingleConverter) })]
[JsonSerializable(typeof(BlenderPackageManifest))]
[JsonSerializable(typeof(BlenderPackageMeshManifest))]
[JsonSerializable(typeof(BlenderPackageFidelityManifest))]
public sealed partial class BlenderPackageJsonContext : JsonSerializerContext;
