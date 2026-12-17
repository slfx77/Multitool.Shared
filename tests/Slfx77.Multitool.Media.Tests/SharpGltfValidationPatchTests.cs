using System.Buffers.Binary;
using System.Numerics;
using System.Reflection;
using SharpGLTF.Memory;
using SharpGLTF.Scenes;
using SharpGLTF.Schema2;
using SharpGLTF.Validation;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises the patched dependency through the unchanged strict shared export boundary.</summary>
public sealed class SharpGltfValidationPatchTests
{
    /// <summary>Four through twelve complete influences retain every joint and raw weight after strict encoding and reading.</summary>
    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(10)]
    [InlineData(12)]
    public void FloatingPointInfluencesRoundTripWithoutNormalization(int count)
    {
        AssertRoundTrip(CreateDocument(EncodingType.FLOAT, count));
    }

    /// <summary>Normalized integer weight sets retain the exact 255/65535 raw-sum requirement across three sets.</summary>
    [Theory]
    [InlineData(EncodingType.UNSIGNED_BYTE)]
    [InlineData(EncodingType.UNSIGNED_SHORT)]
    public void IntegerInfluencesRoundTripAndRejectOneUnitSumError(EncodingType encoding)
    {
        var document = CreateDocument(encoding, 12);
        AssertRoundTrip(document);
        var accessor = document.Model.LogicalMeshes[0].Primitives[0].GetVertexAccessor("WEIGHTS_2");
        var content = accessor.SourceBufferView.Content;
        content.Array![content.Offset + accessor.ByteOffset]++;
        Assert.ThrowsAny<Exception>(() => GltfExporter.Encode(document, TestContext.Current.CancellationToken));
    }

    /// <summary>The third set receives all ordinary floating-point validity checks, not only a combined total.</summary>
    [Theory]
    [InlineData(-.125f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(1.25f)]
    [InlineData(.125f)]
    public void InvalidThirdSetWeightIsRejected(float value)
    {
        var document = CreateDocument(EncodingType.FLOAT, 10);
        var accessor = document.Model.LogicalMeshes[0].Primitives[0].GetVertexAccessor("WEIGHTS_2");
        BinaryPrimitives.WriteSingleLittleEndian(accessor.SourceBufferView.Content.AsSpan(accessor.ByteOffset), value);
        Assert.ThrowsAny<Exception>(() => GltfExporter.Encode(document, TestContext.Current.CancellationToken));
    }

    /// <summary>An out-of-range joint in the previously unchecked third set is rejected.</summary>
    [Fact]
    public void ThirdSetJointOutsideSkinPaletteIsRejected()
    {
        var document = CreateDocument(EncodingType.FLOAT, 10);
        var primitive = document.Model.LogicalMeshes[0].Primitives[0];
        primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array()[0] = new Vector4(.125f);
        primitive.GetVertexAccessor("WEIGHTS_1").AsVector4Array()[0] = new Vector4(.125f);
        primitive.GetVertexAccessor("WEIGHTS_2").AsVector4Array()[0] = Vector4.Zero;
        primitive.GetVertexAccessor("JOINTS_2").AsVector4Array()[0] = new Vector4(10, 9, 0, 0);
        Assert.ThrowsAny<Exception>(() => GltfExporter.Encode(document, TestContext.Current.CancellationToken));
    }

    /// <summary>A normalized first eight cannot conceal additional positive weights beyond that former validation boundary.</summary>
    [Fact]
    public void FirstEightSummingToOneDoesNotHideExtraWeights()
    {
        var document = CreateDocument(EncodingType.FLOAT, 10);
        var primitive = document.Model.LogicalMeshes[0].Primitives[0];
        primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array()[0] = new Vector4(.125f);
        primitive.GetVertexAccessor("WEIGHTS_1").AsVector4Array()[0] = new Vector4(.125f);
        Assert.ThrowsAny<Exception>(() => GltfExporter.Encode(document, TestContext.Current.CancellationToken));
    }

    /// <summary>The additional set must retain the ordinary component, normalization and vertex-count contracts.</summary>
    [Theory]
    [InlineData("encoding")]
    [InlineData("normalization")]
    [InlineData("dimension")]
    [InlineData("count")]
    public void MalformedThirdSetAccessorIsRejected(string fault)
    {
        var document = CreateDocument(EncodingType.FLOAT, 10);
        var accessor = document.Model.LogicalMeshes[0].Primitives[0].GetVertexAccessor("WEIGHTS_2");
        var encoding = fault is "encoding" or "normalization" ? EncodingType.UNSIGNED_BYTE : EncodingType.FLOAT;
        var dimensions = fault == "dimension" ? DimensionType.VEC3 : DimensionType.VEC4;
        accessor.SetVertexData(accessor.SourceBufferView, 0, fault == "count" ? 2 : 3,
            new AttributeFormat(dimensions, encoding, fault == "encoding"));
        Assert.ThrowsAny<Exception>(() => GltfExporter.Encode(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Missing partners or gaps in the declared numbered attribute domain fail instead of dropping the extra set.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MalformedExtraSetDomainIsRejected(bool gap)
    {
        var document = CreateDocument(EncodingType.FLOAT, 10);
        var primitive = document.Model.LogicalMeshes[0].Primitives[0];
        var joints = primitive.GetVertexAccessor("JOINTS_2");
        var weights = primitive.GetVertexAccessor("WEIGHTS_2");
        primitive.SetVertexAccessor("JOINTS_2", null);
        if (gap)
        {
            primitive.SetVertexAccessor("WEIGHTS_2", null);
            primitive.SetVertexAccessor("JOINTS_3", joints);
            primitive.SetVertexAccessor("WEIGHTS_3", weights);
        }

        Assert.ThrowsAny<Exception>(() => GltfExporter.Encode(document, TestContext.Current.CancellationToken));
    }

    /// <summary>The public Toolkit package resolves the single source-built Core assembly through Media's project reference.</summary>
    [Fact]
    public void OfficialToolkitBindsToTheIdentifiedPatchedCore()
    {
        var scene = new SceneBuilder();
        scene.AddNode(new NodeBuilder("package-node"));
        var model = scene.ToGltf2();
        Assert.Same(typeof(ModelRoot).Assembly, model.GetType().Assembly);
        Assert.Contains(model.LogicalNodes, node => node.Name == "package-node");
        var name = typeof(ModelRoot).Assembly.GetName();
        Assert.Equal(new Version(1, 0, 0, 0), name.Version);
        Assert.Equal("6F8B67557D279FE6", Convert.ToHexString(name.GetPublicKeyToken()!));
        Assert.Contains("multitool.validation.1", typeof(ModelRoot).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion,
            StringComparison.Ordinal);
        Assert.Equal("1.0.0.1", typeof(ModelRoot).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()!.Version);
        Assert.Single(AppDomain.CurrentDomain.GetAssemblies(), assembly => assembly.GetName().Name == "SharpGLTF.Core");
    }

    /// <summary>Checks strict defaults, complete primitive attributes, palette identities and raw source buffer immutability.</summary>
    private static void AssertRoundTrip(GltfDocument document)
    {
        Assert.Equal(ValidationMode.Strict, new WriteSettings().Validation);
        var primitive = document.Model.LogicalMeshes[0].Primitives[0];
        var before = primitive.VertexAccessors.ToDictionary(pair => pair.Key, pair =>
            pair.Value.SourceBufferView.Content.ToArray());
        var restored = ModelRoot.ParseGLB(GltfExporter.Encode(document, TestContext.Current.CancellationToken));
        var output = restored.LogicalMeshes[0].Primitives[0];
        Assert.Equal(primitive.VertexAccessors.Keys.Order(), output.VertexAccessors.Keys.Order());
        foreach (var (name, input) in primitive.VertexAccessors)
        {
            Assert.Equal(before[name], input.SourceBufferView.Content.ToArray());
            Assert.Equal(input.Encoding, output.GetVertexAccessor(name).Encoding);
            Assert.Equal(input.Normalized, output.GetVertexAccessor(name).Normalized);
            if (name == "POSITION")
            {
                Assert.Equal(input.AsVector3Array(), output.GetVertexAccessor(name).AsVector3Array());
            }
            else
            {
                Assert.Equal(input.AsVector4Array(), output.GetVertexAccessor(name).AsVector4Array());
            }
        }

        Assert.Equal(document.Model.LogicalSkins[0].JointsCount, restored.LogicalSkins[0].JointsCount);
        for (var joint = 0; joint < restored.LogicalSkins[0].JointsCount; joint++)
        {
            Assert.Equal(document.Model.LogicalSkins[0].GetJoint(joint).Joint.LogicalIndex,
                restored.LogicalSkins[0].GetJoint(joint).Joint.LogicalIndex);
        }
    }

    /// <summary>Builds an independently authored complete skin using public schema APIs and three repeated vertex weight rows.</summary>
    private static GltfDocument CreateDocument(EncodingType encoding, int count)
    {
        var model = ModelRoot.CreateModel();
        var scene = model.UseScene("scene");
        var root = scene.CreateNode("root");
        var joints = Enumerable.Range(0, count).Select(index => root.CreateNode("joint-" + index)).ToArray();
        var mesh = model.CreateMesh("triangle");
        var primitive = mesh.CreatePrimitive();
        primitive.DrawPrimitiveType = PrimitiveType.TRIANGLES;
        var positions = new byte[36];
        var positionArray = new Vector3Array(positions);
        positionArray[0] = Vector3.Zero;
        positionArray[1] = Vector3.UnitX;
        positionArray[2] = Vector3.UnitY;
        primitive.SetVertexAccessor("POSITION",
            Attribute(model, positions, DimensionType.VEC3, EncodingType.FLOAT, false));
        var weightRow = new float[count];
        var total = encoding == EncodingType.UNSIGNED_BYTE ? 255 : encoding == EncodingType.UNSIGNED_SHORT ? 65535 : 1;
        var small = encoding == EncodingType.UNSIGNED_BYTE ? 16 :
            encoding == EncodingType.UNSIGNED_SHORT ? 4096 :
            count <= 8 ? 1f / count : .0625f;
        Array.Fill(weightRow, small);
        weightRow[^1] = total - small * (count - 1);
        if (count == 10 && encoding == EncodingType.FLOAT)
        {
            weightRow[8] = .25f;
            weightRow[9] = .25f;
        }

        for (var set = 0; set < (count + 3) / 4; set++)
        {
            using var jointBytes = new MemoryStream();
            using var weightBytes = new MemoryStream();
            using var jointWriter = new BinaryWriter(jointBytes);
            using var weightWriter = new BinaryWriter(weightBytes);
            for (var vertex = 0; vertex < 3; vertex++)
            for (var slot = 0; slot < 4; slot++)
            {
                var index = set * 4 + slot;
                jointWriter.Write((ushort)(index < count ? index : 0));
                var value = index < count ? weightRow[index] : 0;
                if (encoding == EncodingType.UNSIGNED_BYTE)
                {
                    weightWriter.Write((byte)value);
                }
                else if (encoding == EncodingType.UNSIGNED_SHORT)
                {
                    weightWriter.Write((ushort)value);
                }
                else
                {
                    weightWriter.Write(value);
                }
            }

            primitive.SetVertexAccessor("JOINTS_" + set,
                Attribute(model, jointBytes.ToArray(), DimensionType.VEC4, EncodingType.UNSIGNED_SHORT, false));
            primitive.SetVertexAccessor("WEIGHTS_" + set,
                Attribute(model, weightBytes.ToArray(), DimensionType.VEC4, encoding, encoding != EncodingType.FLOAT));
        }

        var instance = scene.CreateNode("instance");
        instance.Mesh = mesh;
        var skin = model.CreateSkin("skin");
        skin.BindJoints(joints.Select(joint => (joint, Matrix4x4.Identity)).ToArray());
        skin.Skeleton = root;
        instance.Skin = skin;
        return new GltfDocument(model, "synthetic", "all weight sets", GltfExportIntent.Interchange);
    }

    /// <summary>Associates the supplied exact bytes with a complete three-vertex attribute.</summary>
    private static Accessor Attribute(ModelRoot model, byte[] bytes, DimensionType dimensions, EncodingType encoding,
        bool normalized)
    {
        var accessor = model.CreateAccessor();
        accessor.SetVertexData(model.UseBufferView(bytes, target: BufferMode.ARRAY_BUFFER), 0, 3,
            new AttributeFormat(dimensions, encoding, normalized));
        return accessor;
    }
}
