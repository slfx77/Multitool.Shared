using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Generates metadata serialization without runtime reflection or application dependencies.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true,
    IncludeFields = true)]
[JsonSerializable(typeof(SceneUnits))]
[JsonSerializable(typeof(SceneSourceBasis))]
[JsonSerializable(typeof(ModelTextureInfo))]
[JsonSerializable(typeof(ModelMaterialPreparationInfo))]
[JsonSerializable(typeof(ModelSourceElement))]
[JsonSerializable(typeof(ModelSourceClassification))]
[JsonSerializable(typeof(ModelFidelityRow))]
[JsonSerializable(typeof(ModelMemoryUsage))]
internal partial class ModelInfoJsonContext : JsonSerializerContext;
