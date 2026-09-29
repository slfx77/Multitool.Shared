using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SharpGLTF.Collections;
using SharpGLTF.Reflection;

namespace SharpGLTF.Schema2;

/// <summary>
///     The root object for a glTF asset.
/// </summary>
#if NET6_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicConstructors |
                            DynamicallyAccessedMemberTypes.PublicConstructors)]
#endif
[GeneratedCode("SharpGLTF.CodeGen", "1.0.0.0")]
partial class ModelRoot : ExtraProperties
{
    #region reflection

    public new const string SCHEMANAME = "glTF";

    protected override string GetSchemaName()
    {
        return SCHEMANAME;
    }

    protected override IEnumerable<string> ReflectFieldsNames()
    {
        yield return "asset";
        yield return "extensionsRequired";
        yield return "extensionsUsed";
        yield return "accessors";
        yield return "animations";
        yield return "bufferViews";
        yield return "buffers";
        yield return "cameras";
        yield return "images";
        yield return "materials";
        yield return "meshes";
        yield return "nodes";
        yield return "samplers";
        yield return "scene";
        yield return "scenes";
        yield return "skins";
        yield return "textures";
        foreach (var f in base.ReflectFieldsNames()) yield return f;
    }

    protected override bool TryReflectField(string name, out FieldInfo value)
    {
        switch (name)
        {
            case "asset":
                value = FieldInfo.From("asset", this, instance => instance._asset);
                return true;
            case "extensionsRequired":
                value = FieldInfo.From("extensionsRequired", this, instance => instance._extensionsRequired);
                return true;
            case "extensionsUsed":
                value = FieldInfo.From("extensionsUsed", this, instance => instance._extensionsUsed);
                return true;
            case "accessors":
                value = FieldInfo.From("accessors", this, instance => instance._accessors);
                return true;
            case "animations":
                value = FieldInfo.From("animations", this, instance => instance._animations);
                return true;
            case "bufferViews":
                value = FieldInfo.From("bufferViews", this, instance => instance._bufferViews);
                return true;
            case "buffers":
                value = FieldInfo.From("buffers", this, instance => instance._buffers);
                return true;
            case "cameras":
                value = FieldInfo.From("cameras", this, instance => instance._cameras);
                return true;
            case "images":
                value = FieldInfo.From("images", this, instance => instance._images);
                return true;
            case "materials":
                value = FieldInfo.From("materials", this, instance => instance._materials);
                return true;
            case "meshes":
                value = FieldInfo.From("meshes", this, instance => instance._meshes);
                return true;
            case "nodes":
                value = FieldInfo.From("nodes", this, instance => instance._nodes);
                return true;
            case "samplers":
                value = FieldInfo.From("samplers", this, instance => instance._samplers);
                return true;
            case "scene":
                value = FieldInfo.From("scene", this, instance => instance._scene);
                return true;
            case "scenes":
                value = FieldInfo.From("scenes", this, instance => instance._scenes);
                return true;
            case "skins":
                value = FieldInfo.From("skins", this, instance => instance._skins);
                return true;
            case "textures":
                value = FieldInfo.From("textures", this, instance => instance._textures);
                return true;
            default: return base.TryReflectField(name, out value);
        }
    }

    #endregion

    #region data

    private Asset _asset;

    private const int _extensionsRequiredMinItems = 1;
    private readonly List<string> _extensionsRequired;

    private const int _extensionsUsedMinItems = 1;
    private readonly List<string> _extensionsUsed;

    private const int _accessorsMinItems = 1;
    private readonly ChildrenList<Accessor, ModelRoot> _accessors;

    private const int _animationsMinItems = 1;
    private readonly ChildrenList<Animation, ModelRoot> _animations;

    private const int _bufferViewsMinItems = 1;
    private readonly ChildrenList<BufferView, ModelRoot> _bufferViews;

    private const int _buffersMinItems = 1;
    private readonly ChildrenList<Buffer, ModelRoot> _buffers;

    private const int _camerasMinItems = 1;
    private readonly ChildrenList<Camera, ModelRoot> _cameras;

    private const int _imagesMinItems = 1;
    private readonly ChildrenList<Image, ModelRoot> _images;

    private const int _materialsMinItems = 1;
    private readonly ChildrenList<Material, ModelRoot> _materials;

    private const int _meshesMinItems = 1;
    private readonly ChildrenList<Mesh, ModelRoot> _meshes;

    private const int _nodesMinItems = 1;
    private readonly ChildrenList<Node, ModelRoot> _nodes;

    private const int _samplersMinItems = 1;
    private readonly ChildrenList<TextureSampler, ModelRoot> _samplers;

    private int? _scene;

    private const int _scenesMinItems = 1;
    private readonly ChildrenList<Scene, ModelRoot> _scenes;

    private const int _skinsMinItems = 1;
    private readonly ChildrenList<Skin, ModelRoot> _skins;

    private const int _texturesMinItems = 1;
    private readonly ChildrenList<Texture, ModelRoot> _textures;

    #endregion

    #region serialization

    protected override void SerializeProperties(Utf8JsonWriter writer)
    {
        base.SerializeProperties(writer);
        SerializePropertyObject(writer, "asset", _asset);
        SerializeProperty(writer, "extensionsRequired", _extensionsRequired, _extensionsRequiredMinItems);
        SerializeProperty(writer, "extensionsUsed", _extensionsUsed, _extensionsUsedMinItems);
        SerializeProperty(writer, "accessors", _accessors, _accessorsMinItems);
        SerializeProperty(writer, "animations", _animations, _animationsMinItems);
        SerializeProperty(writer, "bufferViews", _bufferViews, _bufferViewsMinItems);
        SerializeProperty(writer, "buffers", _buffers, _buffersMinItems);
        SerializeProperty(writer, "cameras", _cameras, _camerasMinItems);
        SerializeProperty(writer, "images", _images, _imagesMinItems);
        SerializeProperty(writer, "materials", _materials, _materialsMinItems);
        SerializeProperty(writer, "meshes", _meshes, _meshesMinItems);
        SerializeProperty(writer, "nodes", _nodes, _nodesMinItems);
        SerializeProperty(writer, "samplers", _samplers, _samplersMinItems);
        SerializeProperty(writer, "scene", _scene);
        SerializeProperty(writer, "scenes", _scenes, _scenesMinItems);
        SerializeProperty(writer, "skins", _skins, _skinsMinItems);
        SerializeProperty(writer, "textures", _textures, _texturesMinItems);
    }

    protected override void DeserializeProperty(string jsonPropertyName, ref Utf8JsonReader reader)
    {
        switch (jsonPropertyName)
        {
            case "asset": DeserializePropertyValue(ref reader, this, out _asset); break;
            case "extensionsRequired": DeserializePropertyList(ref reader, this, _extensionsRequired); break;
            case "extensionsUsed": DeserializePropertyList(ref reader, this, _extensionsUsed); break;
            case "accessors": DeserializePropertyList(ref reader, this, _accessors); break;
            case "animations": DeserializePropertyList(ref reader, this, _animations); break;
            case "bufferViews": DeserializePropertyList(ref reader, this, _bufferViews); break;
            case "buffers": DeserializePropertyList(ref reader, this, _buffers); break;
            case "cameras": DeserializePropertyList(ref reader, this, _cameras); break;
            case "images": DeserializePropertyList(ref reader, this, _images); break;
            case "materials": DeserializePropertyList(ref reader, this, _materials); break;
            case "meshes": DeserializePropertyList(ref reader, this, _meshes); break;
            case "nodes": DeserializePropertyList(ref reader, this, _nodes); break;
            case "samplers": DeserializePropertyList(ref reader, this, _samplers); break;
            case "scene": DeserializePropertyValue(ref reader, this, out _scene); break;
            case "scenes": DeserializePropertyList(ref reader, this, _scenes); break;
            case "skins": DeserializePropertyList(ref reader, this, _skins); break;
            case "textures": DeserializePropertyList(ref reader, this, _textures); break;
            default: base.DeserializeProperty(jsonPropertyName, ref reader); break;
        }
    }

    #endregion
}
