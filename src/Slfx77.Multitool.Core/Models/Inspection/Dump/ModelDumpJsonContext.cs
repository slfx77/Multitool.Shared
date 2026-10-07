// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Declares the entire model graph and closed converter set without runtime serialization discovery.</summary>
/// <remarks>
///     The source-generator partial declaration is the only partial type in the dump writer.
///     List elements and manually traversed children are explicit roots because their converters intentionally
///     hide implementation storage from ordinary property discovery.
/// </remarks>
[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never, MaxDepth = 128,
    Converters = new[]
    {
        typeof(ModelDumpStringJsonConverter),
        typeof(ModelDumpImageJsonConverter),
        typeof(ModelDumpImageMipJsonConverter),
        typeof(ModelDumpImagePayloadJsonConverter),
        typeof(ModelDumpPaletteJsonConverter),
        typeof(ModelDumpPaletteTableJsonConverter),
        typeof(ModelDumpAttributeJsonConverter),
        typeof(ModelDumpNativeStateJsonConverter),
        typeof(ModelDumpAssetReferenceJsonConverter),
        typeof(ModelDumpDisplayTransformJsonConverter),
        typeof(ModelDumpDocumentTextJsonConverter),
        typeof(ModelDumpVector2JsonConverter),
        typeof(ModelDumpVector3JsonConverter),
        typeof(ModelDumpVector4JsonConverter),
        typeof(ModelDumpQuaternionJsonConverter),
        typeof(ModelDumpMatrix4x4JsonConverter),
        typeof(ModelDumpListJsonConverter<int>),
        typeof(ModelDumpListJsonConverter<short>),
        typeof(ModelDumpListJsonConverter<float>),
        typeof(ModelDumpListJsonConverter<Vector2>),
        typeof(ModelDumpListJsonConverter<Vector3>),
        typeof(ModelDumpListJsonConverter<Vector4>),
        typeof(ModelDumpListJsonConverter<Matrix4x4>),
        typeof(ModelDumpListJsonConverter<SceneDefinition>),
        typeof(ModelDumpListJsonConverter<SceneNode>),
        typeof(ModelDumpListJsonConverter<SceneCamera>),
        typeof(ModelDumpListJsonConverter<SceneMesh>),
        typeof(ModelDumpListJsonConverter<SceneMaterial>),
        typeof(ModelDumpListJsonConverter<SceneImage>),
        typeof(ModelDumpListJsonConverter<ScenePalette>),
        typeof(ModelDumpListJsonConverter<ScenePaletteEntry>),
        typeof(ModelDumpListJsonConverter<ScenePaletteTable>),
        typeof(ModelDumpListJsonConverter<SceneSampler>),
        typeof(ModelDumpListJsonConverter<SceneAnimation>),
        typeof(ModelDumpListJsonConverter<SceneAnimationEvent>),
        typeof(ModelDumpListJsonConverter<SceneSkin>),
        typeof(ModelDumpListJsonConverter<SceneDiagnostic>),
        typeof(ModelDumpListJsonConverter<SceneNativeState>),
        typeof(ModelDumpListJsonConverter<SceneLayerSet>),
        typeof(ModelDumpListJsonConverter<ScenePrimitive>),
        typeof(ModelDumpListJsonConverter<SceneVertex>),
        typeof(ModelDumpListJsonConverter<SceneMorphTarget>),
        typeof(ModelDumpListJsonConverter<SceneTextureCoordinates>),
        typeof(ModelDumpListJsonConverter<SceneAttributeStream>),
        typeof(ModelDumpListJsonConverter<SceneMorphTrack>),
        typeof(ModelDumpListJsonConverter<SceneTransformTrack>),
        typeof(ModelDumpListJsonConverter<SceneEulerRotationTrack>),
        typeof(ModelDumpListJsonConverter<ScenePropertyTrack>),
        typeof(ModelDumpListJsonConverter<SceneMorphTargetTrack>),
        typeof(ModelDumpListJsonConverter<SceneTbcParameters>),
        typeof(ModelDumpListJsonConverter<SceneMatrixTrack>),
        typeof(ModelDumpListJsonConverter<SceneGrannyCurve>),
        typeof(ModelDumpListJsonConverter<SceneTransformBasis>),
        typeof(ModelDumpListJsonConverter<SceneTextureLayer>),
        typeof(ModelDumpListJsonConverter<SceneImageMipLevel>),
        typeof(ModelDumpListJsonConverter<SceneTextureMip>),
        typeof(ModelDumpListJsonConverter<SceneImageDisplayTransform>)
    })]
[JsonSerializable(typeof(ModelDocument))]
[JsonSerializable(typeof(SceneReflectedFaces))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(DocumentText))]
[JsonSerializable(typeof(AssetReference))]
[JsonSerializable(typeof(SceneImagePayload))]
[JsonSerializable(typeof(SceneImageSource))]
[JsonSerializable(typeof(SceneSourceLocation))]
[JsonSerializable(typeof(SceneElementRef))]
[JsonSerializable(typeof(Vector2))]
[JsonSerializable(typeof(Vector3))]
[JsonSerializable(typeof(Vector4))]
[JsonSerializable(typeof(Quaternion))]
[JsonSerializable(typeof(Matrix4x4))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(short))]
[JsonSerializable(typeof(float))]
[JsonSerializable(typeof(SceneDefinition))]
[JsonSerializable(typeof(SceneNode))]
[JsonSerializable(typeof(SceneRigidSkinBinding))]
[JsonSerializable(typeof(SceneCamera))]
[JsonSerializable(typeof(ScenePerspectiveCamera))]
[JsonSerializable(typeof(SceneOrthographicCamera))]
[JsonSerializable(typeof(SceneRestPoseProvenance))]
[JsonSerializable(typeof(SceneMesh))]
[JsonSerializable(typeof(SceneMaterial))]
[JsonSerializable(typeof(SceneImage))]
[JsonSerializable(typeof(ScenePalette))]
[JsonSerializable(typeof(ScenePaletteEntry))]
[JsonSerializable(typeof(ScenePaletteRule))]
[JsonSerializable(typeof(ScenePaletteTable))]
[JsonSerializable(typeof(SceneSampler))]
[JsonSerializable(typeof(SceneAnimation))]
[JsonSerializable(typeof(SceneAnimationSourcePolicy))]
[JsonSerializable(typeof(SceneAnimationTrackSourcePolicy))]
[JsonSerializable(typeof(SceneAnimationAccumulationRoot))]
[JsonSerializable(typeof(SceneAnimationClock))]
[JsonSerializable(typeof(SceneAnimationTiming))]
[JsonSerializable(typeof(SceneAnimationEvent))]
[JsonSerializable(typeof(SceneSkin))]
[JsonSerializable(typeof(SceneDiagnostic))]
[JsonSerializable(typeof(SceneNativeState))]
[JsonSerializable(typeof(SceneLayerSet))]
[JsonSerializable(typeof(ScenePrimitive))]
[JsonSerializable(typeof(SceneVertex))]
[JsonSerializable(typeof(SceneMorphTarget))]
[JsonSerializable(typeof(SceneTextureCoordinates))]
[JsonSerializable(typeof(SceneAttributeStream))]
[JsonSerializable(typeof(SceneMorphTrack))]
[JsonSerializable(typeof(SceneTransformTrack))]
[JsonSerializable(typeof(SceneCurve))]
[JsonSerializable(typeof(SceneEulerRotationTrack))]
[JsonSerializable(typeof(ScenePropertyTrack))]
[JsonSerializable(typeof(ScenePropertyTarget))]
[JsonSerializable(typeof(SceneMorphTargetTrack))]
[JsonSerializable(typeof(SceneTbcParameters))]
[JsonSerializable(typeof(SceneTbcEndpointTangents))]
[JsonSerializable(typeof(SceneBSplineCurve))]
[JsonSerializable(typeof(SceneGrannyCurve))]
[JsonSerializable(typeof(SceneMatrixTrack))]
[JsonSerializable(typeof(SceneGranny1SrtCurve))]
[JsonSerializable(typeof(SceneGranny2SrtCurve))]
[JsonSerializable(typeof(SceneGranny2Frame))]
[JsonSerializable(typeof(SceneLinearTrs))]
[JsonSerializable(typeof(SceneGrannySrt))]
[JsonSerializable(typeof(SceneTransformBasis))]
[JsonSerializable(typeof(SceneTextureLayer))]
[JsonSerializable(typeof(SceneImageMipLevel))]
[JsonSerializable(typeof(SceneTextureMip))]
[JsonSerializable(typeof(SceneImageDisplayTransform))]
[JsonSerializable(typeof(IReadOnlyList<int>))]
[JsonSerializable(typeof(IReadOnlyList<short>))]
[JsonSerializable(typeof(IReadOnlyList<float>))]
[JsonSerializable(typeof(IReadOnlyList<Vector2>))]
[JsonSerializable(typeof(IReadOnlyList<Vector3>))]
[JsonSerializable(typeof(IReadOnlyList<Vector4>))]
[JsonSerializable(typeof(IReadOnlyList<Matrix4x4>))]
[JsonSerializable(typeof(IReadOnlyList<SceneDefinition>))]
[JsonSerializable(typeof(IReadOnlyList<SceneNode>))]
[JsonSerializable(typeof(IReadOnlyList<SceneCamera>))]
[JsonSerializable(typeof(IReadOnlyList<SceneMesh>))]
[JsonSerializable(typeof(IReadOnlyList<SceneMaterial>))]
[JsonSerializable(typeof(IReadOnlyList<SceneImage>))]
[JsonSerializable(typeof(IReadOnlyList<ScenePalette>))]
[JsonSerializable(typeof(IReadOnlyList<ScenePaletteEntry>))]
[JsonSerializable(typeof(IReadOnlyList<ScenePaletteTable>))]
[JsonSerializable(typeof(IReadOnlyList<SceneSampler>))]
[JsonSerializable(typeof(IReadOnlyList<SceneAnimation>))]
[JsonSerializable(typeof(IReadOnlyList<SceneAnimationEvent>))]
[JsonSerializable(typeof(IReadOnlyList<SceneSkin>))]
[JsonSerializable(typeof(IReadOnlyList<SceneDiagnostic>))]
[JsonSerializable(typeof(IReadOnlyList<SceneNativeState>))]
[JsonSerializable(typeof(IReadOnlyList<SceneLayerSet>))]
[JsonSerializable(typeof(IReadOnlyList<ScenePrimitive>))]
[JsonSerializable(typeof(IReadOnlyList<SceneVertex>))]
[JsonSerializable(typeof(IReadOnlyList<SceneMorphTarget>))]
[JsonSerializable(typeof(IReadOnlyList<SceneTextureCoordinates>))]
[JsonSerializable(typeof(IReadOnlyList<SceneAttributeStream>))]
[JsonSerializable(typeof(IReadOnlyList<SceneMorphTrack>))]
[JsonSerializable(typeof(IReadOnlyList<SceneTransformTrack>))]
[JsonSerializable(typeof(IReadOnlyList<SceneEulerRotationTrack>))]
[JsonSerializable(typeof(IReadOnlyList<ScenePropertyTrack>))]
[JsonSerializable(typeof(IReadOnlyList<SceneMorphTargetTrack>))]
[JsonSerializable(typeof(IReadOnlyList<SceneTbcParameters>))]
[JsonSerializable(typeof(IReadOnlyList<SceneMatrixTrack>))]
[JsonSerializable(typeof(IReadOnlyList<SceneGrannyCurve>))]
[JsonSerializable(typeof(IReadOnlyList<SceneTransformBasis>))]
[JsonSerializable(typeof(IReadOnlyList<SceneTextureLayer>))]
[JsonSerializable(typeof(IReadOnlyList<SceneImageMipLevel>))]
[JsonSerializable(typeof(IReadOnlyList<SceneTextureMip>))]
[JsonSerializable(typeof(IReadOnlyList<SceneImageDisplayTransform>))]
internal sealed partial class ModelDumpJsonContext : JsonSerializerContext;
