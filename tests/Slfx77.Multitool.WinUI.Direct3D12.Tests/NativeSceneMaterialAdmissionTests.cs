using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using SceneDrawOrder = Slfx77.Multitool.Core.Models.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks native material admission against real validated documents and selected scene domains.</summary>
public sealed class NativeSceneMaterialAdmissionTests
{
    /// <summary>Prepared UV occurrences retain their exact native sidedness under ordinary glTF raster declarations.</summary>
    /// <param name="cull">The retained portable culling declaration, or no source declaration.</param>
    /// <param name="frontFace">
    ///     The canonical front orientation, or unspecified where no orientation-specific culling is
    ///     declared.
    /// </param>
    [Theory]
    [InlineData(null, null)]
    [InlineData(null, SceneFaceWinding.CounterClockwise)]
    [InlineData(SceneCullMode.None, null)]
    [InlineData(SceneCullMode.None, SceneFaceWinding.CounterClockwise)]
    [InlineData(SceneCullMode.Back, SceneFaceWinding.CounterClockwise)]
    public void AnimatedSourceAcceptsPortableCulling(SceneCullMode? cull, SceneFaceWinding? frontFace)
    {
        var material = AnimatedSourceRaster(cull, frontFace);
        var state = material.RenderState;
        var source = material.Source;
        NativeSceneMaterialAdmission.Validate(Document(material), 0, TestContext.Current.CancellationToken);
        Assert.Equal(cull == SceneCullMode.None, material.DoubleSided);
        Assert.Equal(0,
            SceneAnimatedMaterialSource.ResolveLayer(material, material.Texture, SceneTextureLayerRole.BaseColor));
        Assert.Same(state, material.RenderState);
        Assert.Same(source, material.Source);
    }

    /// <summary>Canonical UV layer metadata does not admit source raster behavior that the native pipeline cannot reproduce.</summary>
    /// <param name="difference">An explicit unsupported raster declaration.</param>
    [Theory]
    [InlineData("front cull")]
    [InlineData("clockwise back")]
    [InlineData("clockwise none")]
    [InlineData("depth")]
    [InlineData("stencil")]
    public void AnimatedSourceStillRejectsNonportableRaster(string difference)
    {
        var material = difference switch
        {
            "front cull" => AnimatedSourceRaster(SceneCullMode.Front, SceneFaceWinding.CounterClockwise),
            "clockwise back" => AnimatedSourceRaster(SceneCullMode.Back, SceneFaceWinding.Clockwise),
            "clockwise none" => AnimatedSourceRaster(SceneCullMode.None, SceneFaceWinding.Clockwise),
            _ => AnimatedSourceRaster(SceneCullMode.Back, SceneFaceWinding.CounterClockwise, difference)
        };
        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(Document(material), 0, TestContext.Current.CancellationToken));
        Assert.Contains("raster declarations", failure.Message, StringComparison.Ordinal);
        Assert.NotNull(material.Source);
        Assert.NotNull(material.RenderState);
    }

    /// <summary>Exact source modulation keeps its admitted authored priority without replacing source state.</summary>
    [Fact]
    public void SourceOrderingRetainsExactMaterialIdentity()
    {
        var material = AnimatedSourceRaster(SceneCullMode.Back, SceneFaceWinding.CounterClockwise, "ordering");
        var document = Document(material);
        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
        Assert.Same(material, document.Materials[0]);
        Assert.Equal(1, material.RenderState!.DrawOrder!.Priority);
        Assert.Equal(SceneDrawSort.Authored, material.RenderState.DrawOrder.Sort);
    }

    /// <summary>
    ///     Selected unresolved source interpretation reports its exact material and requirement before legacy pose
    ///     construction.
    /// </summary>
    /// <param name="sceneIndex">The selected scene and corresponding material identity in the fixture.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SelectedSourcePreparationReportsExactRequirement(int sceneIndex)
    {
        var material = RequiringSourcePreparation();
        var requirement = material.Source!.RequiredPreparation!;
        var document = sceneIndex == 0
            ? Document(material)
            : Document(new SceneMaterial("ready", Vector4.One), material);
        var vertices = document.Meshes[sceneIndex].Primitives[0].Vertices;
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);

        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(document, sceneIndex, TestContext.Current.CancellationToken));

        Assert.Contains($"material {sceneIndex} ('pending appearance')", failure.Message, StringComparison.Ordinal);
        Assert.Contains(requirement.Code, failure.Message, StringComparison.Ordinal);
        Assert.Contains(requirement.Reason, failure.Message, StringComparison.Ordinal);
        Assert.Same(material, document.Materials[sceneIndex]);
        Assert.Same(requirement, document.Materials[sceneIndex].Source!.RequiredPreparation);
        Assert.Same(vertices, document.Meshes[sceneIndex].Primitives[0].Vertices);
    }

    /// <summary>Unused and other-scene requirements remain intact without blocking selected material capability admission.</summary>
    /// <param name="unreferenced">Whether no primitive references the material, rather than only another scene referencing it.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnselectedSourcePreparationDoesNotBlockSelectedMaterialAdmission(bool unreferenced)
    {
        var material = RequiringSourcePreparation();
        var requirement = material.Source!.RequiredPreparation;
        var document = unreferenced
            ? Document(material, omitMaterial: true)
            : Document(new SceneMaterial("ready", Vector4.One), material);

        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);

        Assert.Same(material, document.Materials[unreferenced ? 0 : 1]);
        Assert.Same(requirement, material.Source!.RequiredPreparation);
    }

    /// <summary>Material admission traverses selected descendants instead of checking only geometry attached to scene roots.</summary>
    [Fact]
    public void SelectedDescendantRetainsItsPreparationRequirement()
    {
        var material = RequiringSourcePreparation();
        var original = Document(material);
        var document = new ModelDocument(original.SourceFormat, original.Name, [new SceneDefinition("selected", [1])],
            [original.Nodes[0], new SceneNode("parent", Matrix4x4.Identity, [0])], original.Meshes,
            original.Materials, original.Images, original.Samplers);

        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken));

        Assert.Contains("material 0 ('pending appearance')", failure.Message, StringComparison.Ordinal);
        Assert.Contains(material.Source!.RequiredPreparation!.Code, failure.Message, StringComparison.Ordinal);
        Assert.Same(material, document.Materials[0]);
    }

    /// <summary>Cancellation wins over unresolved preparation and leaves the same requirement available for a later retry.</summary>
    [Fact]
    public void CanceledSourcePreparationAdmissionCanRetryWithoutMutation()
    {
        var material = RequiringSourcePreparation();
        var document = Document(material);
        var requirement = material.Source!.RequiredPreparation;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        var canceled = Assert.ThrowsAny<OperationCanceledException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 0, cancellation.Token));
        var retry = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken));

        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Contains(requirement!.Code, retry.Message, StringComparison.Ordinal);
        Assert.Same(requirement, material.Source!.RequiredPreparation);
    }

    /// <summary>Document admission rejects invalid scene indices before traversing selected geometry.</summary>
    /// <param name="sceneIndex">A negative or out-of-range scene index.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void DocumentAdmissionRequiresAnExistingScene(int sceneIndex)
    {
        var document = Document(new SceneMaterial("ready", Vector4.One));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NativeSceneMaterialAdmission.Validate(document, sceneIndex, TestContext.Current.CancellationToken));
    }

    /// <summary>Missing source ownership is rejected explicitly by the document overload.</summary>
    [Fact]
    public void DocumentAdmissionRejectsNullDocument()
    {
        Assert.Throws<ArgumentNullException>(() =>
            NativeSceneMaterialAdmission.Validate(null!, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Admits explicit PBR factors and all shared lighting-map channels without evaluating a pose.</summary>
    [Fact]
    public void ExplicitMetallicRoughnessUsesTheImplementedLightingProfile()
    {
        var binding = new SceneTextureBinding(0, 0);
        var material = new SceneMaterial("PBR", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            IndexOfRefraction = 2.4f,
            MetallicFactor = 0.75f, RoughnessFactor = 0.25f, SpecularFactor = 0.5f,
            MetallicRoughnessTexture = binding, SpecularTexture = binding,
            SpecularColorTexture = binding, SpecularColorFactor = new Vector3(2, 0.25f, 50),
            EmissiveTexture = binding, EmissiveFactor = new Vector3(0.2f),
            NormalTexture = binding, OcclusionTexture = binding
        };
        var pose = Workspace(Document(material, authoredTangents: true));
        NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken);
        Assert.False(pose.HasPose);
        Assert.Same(material, pose.Document.Materials[0]);
    }

    /// <summary>Lambert transmission remains unsupported only when its material enters the selected draw domain.</summary>
    /// <param name="mapped">Whether the unsupported declaration is a binding with a zero factor.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LambertTransmissionRequiresExplicitLightingConversion(bool mapped)
    {
        var material = new SceneMaterial("transmission", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.Lambert, TransmissionFactor = mapped ? 0 : .5f,
            TransmissionTexture = mapped ? new SceneTextureBinding(0, 0) : null
        };
        var document = Document(new SceneMaterial("selected", Vector4.One), material);

        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
        NativeSceneMaterialAdmission.Validate(Workspace(document), TestContext.Current.CancellationToken);
        var pose = Workspace(document, 1);
        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken));
        var documentFailure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 1, TestContext.Current.CancellationToken));

        Assert.Equal(documentFailure.Message, failure.Message);
        Assert.Contains("surface transmission in the Lambert profile", failure.Message, StringComparison.Ordinal);
        Assert.Contains("material 1 ('transmission')", failure.Message, StringComparison.Ordinal);
        Assert.Same(material, pose.Document.Materials[1]);
        Assert.False(pose.HasPose);
    }

    /// <summary>PBR transmission retains its independent scalar and optional map without sampling or changing the document.</summary>
    /// <param name="factor">Zero, partial or complete thin-surface transmission.</param>
    /// <param name="mapped">Whether a real image and sampler modulate transmission.</param>
    [Theory]
    [InlineData(0f, false)]
    [InlineData(0f, true)]
    [InlineData(0.5f, false)]
    [InlineData(0.5f, true)]
    [InlineData(1f, false)]
    [InlineData(1f, true)]
    public void MetallicRoughnessTransmissionIsAdmitted(float factor, bool mapped)
    {
        var material = new SceneMaterial("transmission", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            TransmissionFactor = factor,
            TransmissionTexture = mapped ? new SceneTextureBinding(0, 0) : null
        };
        var document = Document(material);
        var pose = Workspace(document);

        NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
        NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken);

        Assert.Same(material, pose.Document.Materials[0]);
        Assert.Equal(factor, material.TransmissionFactor);
        Assert.Equal(mapped, material.TransmissionTexture is not null);
        Assert.False(pose.HasPose);
    }

    /// <summary>A zero factor cannot hide an invalid image, sampler or authored coordinate domain.</summary>
    /// <param name="image">The supplied image index.</param>
    /// <param name="sampler">The supplied sampler index.</param>
    /// <param name="coordinates">The supplied coordinate-set index.</param>
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(0, 1, 0)]
    [InlineData(0, 0, 1)]
    public void InactiveTransmissionStillRequiresValidBindings(int image, int sampler, int coordinates)
    {
        var material = new SceneMaterial("invalid transmission", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            TransmissionFactor = 0,
            TransmissionTexture = new SceneTextureBinding(image, sampler) { TextureCoordinateSet = coordinates }
        };
        var document = Document(material);

        Assert.Throws<InvalidDataException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => Workspace(document));
    }

    /// <summary>Unlit surfaces cannot silently consume or discard a transmission declaration.</summary>
    /// <param name="mapped">Whether a zero-factor texture carries the lighting input instead of an active scalar.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnlitTransmissionRemainsRejected(bool mapped)
    {
        var document = Document(new SceneMaterial("unlit transmission", Vector4.One)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            TransmissionFactor = mapped ? 0 : 0.5f,
            TransmissionTexture = mapped ? new SceneTextureBinding(0, 0) : null
        });

        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken));
        Assert.Contains("unlit", failure.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => Workspace(document));
    }

    /// <summary>Direct and inherited sky draws reject active transmission but retain a structurally valid inactive map.</summary>
    /// <param name="inherited">Whether the sky declaration belongs to the mesh node's parent.</param>
    /// <param name="factor">Inactive or active transmission on the sky draw.</param>
    [Theory]
    [InlineData(false, 0f)]
    [InlineData(true, 0f)]
    [InlineData(false, 0.5f)]
    [InlineData(true, 0.5f)]
    public void SkyCannotSampleAnUnavailablePriorScene(bool inherited, float factor)
    {
        var original = Document(new SceneMaterial("sky transmission", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            TransmissionFactor = factor,
            TransmissionTexture = new SceneTextureBinding(0, 0)
        });
        SceneNode[] nodes = inherited
            ?
            [
                original.Nodes[0], new SceneNode("sky parent", Matrix4x4.Identity, [0],
                    presentation: new SceneNodePresentation(true))
            ]
            :
            [
                new SceneNode("sky mesh", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(true))
            ];
        var document = new ModelDocument(original.SourceFormat, original.Name,
            [new SceneDefinition("sky", [inherited ? 1 : 0])], nodes, original.Meshes,
            original.Materials, original.Images, original.Samplers);
        var pose = Workspace(document);

        if (factor == 0)
        {
            NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
            NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken);
        }
        else
        {
            var documentFailure = Assert.Throws<NotSupportedException>(() =>
                NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken));
            var poseFailure = Assert.Throws<NotSupportedException>(() =>
                NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken));
            Assert.Equal(documentFailure.Message, poseFailure.Message);
            Assert.Contains("sky node 0", documentFailure.Message, StringComparison.Ordinal);
        }

        Assert.False(pose.HasPose);
    }

    /// <summary>Preserves the existing diffuse and Lambert/unlit alpha profiles without sampling a pose.</summary>
    /// <param name="unlit">Whether lighting is baked into the material.</param>
    /// <param name="alpha">One of the four implemented alpha modes.</param>
    [Theory]
    [InlineData(true, SceneAlphaMode.Opaque)]
    [InlineData(true, SceneAlphaMode.Mask)]
    [InlineData(true, SceneAlphaMode.Blend)]
    [InlineData(true, SceneAlphaMode.Additive)]
    [InlineData(false, SceneAlphaMode.Opaque)]
    [InlineData(false, SceneAlphaMode.Mask)]
    [InlineData(false, SceneAlphaMode.Blend)]
    [InlineData(false, SceneAlphaMode.Additive)]
    public void DiffuseProfilesRemainAdmitted(bool unlit, SceneAlphaMode alpha)
    {
        var material = new SceneMaterial("diffuse", new Vector4(0.25f, 0.5f, 0.75f, 0.5f),
            new SceneTextureBinding(0, 0), alpha, 0.25f, true, unlit);
        var pose = Workspace(Document(material));

        NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken);

        Assert.False(pose.HasPose);
        Assert.Equal(0, pose.Version);
        Assert.Same(material, pose.Document.Materials[0]);
        Assert.Equal(new SceneTextureBinding(0, 0), material.Texture);
    }

    /// <summary>Rejects each lighting-map channel that would otherwise be silently discarded.</summary>
    /// <param name="channel">The independent unsupported source channel.</param>
    /// <param name="diagnostic">The feature description expected in the preparation failure.</param>
    [Theory]
    [InlineData("metallic-roughness", "metallic-roughness texture mapping")]
    [InlineData("specular", "specular texture mapping")]
    [InlineData("specular-color", "specular color texture mapping")]
    public void LightingMapsReportTheirUnsupportedChannel(string channel, string diagnostic)
    {
        var material = WithMap(channel);
        var pose = Workspace(Document(material));

        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken));

        Assert.Contains("material 0 ('mapped')", failure.Message, StringComparison.Ordinal);
        Assert.Contains(diagnostic, failure.Message, StringComparison.Ordinal);
        Assert.Same(material, pose.Document.Materials[0]);
        Assert.True(material.HasLightingMaps);
        Assert.False(pose.HasPose);
    }

    /// <summary>Admits mapped rigid geometry while retaining its authored tangent basis.</summary>
    [Fact]
    public void AuthoredRigidNormalAndOcclusionMapsAreAdmitted()
    {
        var material = new SceneMaterial("mapped", Vector4.One, unlit: false)
        {
            NormalTexture = new SceneTextureBinding(0, 0), NormalScale = 0.5f,
            OcclusionTexture = new SceneTextureBinding(0, 0), OcclusionStrength = 0.25f
        };
        NativeSceneMaterialAdmission.Validate(Workspace(Document(material, authoredTangents: true)),
            TestContext.Current.CancellationToken);
        NativeSceneMaterialAdmission.Validate(Workspace(Document(WithMap("occlusion"))),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Admits normal maps with no authored basis without modifying source geometry or evaluating a pose.</summary>
    /// <param name="model">Either implemented lighting profile.</param>
    [Theory]
    [InlineData(SceneLightingModel.Lambert)]
    [InlineData(SceneLightingModel.MetallicRoughness)]
    public void MissingTangentsUseTheDerivativeNormalProfile(SceneLightingModel model)
    {
        var material = new SceneMaterial("mapped", Vector4.One, unlit: false)
        {
            LightingModel = model, NormalTexture = new SceneTextureBinding(0, 0), NormalScale = 0.5f
        };
        var source = Document(material);
        var primitive = source.Meshes[0].Primitives[0];
        var pose = Workspace(source);

        NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken);

        Assert.Same(material, pose.Document.Materials[0]);
        Assert.Same(primitive, pose.Document.Meshes[0].Primitives[0]);
        Assert.Null(primitive.Tangents);
        Assert.False(pose.HasPose);
        Assert.Equal(0, pose.Version);
    }

    /// <summary>Admits an independent normal-map coordinate set without inventing or changing source tangents.</summary>
    [Fact]
    public void MissingTangentsRetainTheSelectedNormalCoordinateSet()
    {
        var material = new SceneMaterial("mapped", Vector4.One, new SceneTextureBinding(0, 0), unlit: false)
        {
            NormalTexture = new SceneTextureBinding(0, 0) { TextureCoordinateSet = 1 }
        };
        var source = Document(material);
        var original = source.Meshes[0].Primitives[0];
        var coordinates = new SceneTextureCoordinates([Vector2.Zero, -Vector2.UnitX, Vector2.UnitY]);
        var primitive = new ScenePrimitive("mapped", original.Vertices, original.Indices, 0,
            additionalTextureCoordinates: [coordinates]);
        var document = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes,
            [new SceneMesh("mesh", [primitive])], source.Materials, source.Images, source.Samplers);
        var pose = Workspace(document);

        NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken);

        Assert.Equal(0, material.Texture!.Value.TextureCoordinateSet);
        Assert.Equal(1, material.NormalTexture!.Value.TextureCoordinateSet);
        Assert.Same(coordinates, primitive.AdditionalTextureCoordinates[0]);
        Assert.Null(primitive.Tangents);
        Assert.False(pose.HasPose);
    }

    /// <summary>Admits deformed normal maps with either retained authored bases or geometry-derived bases.</summary>
    /// <param name="skinned">True for joint deformation, false for morph-capable geometry.</param>
    /// <param name="authoredTangents">Whether the source carries a tangent basis.</param>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void DeformedNormalMapsAreAdmitted(bool skinned, bool authoredTangents)
    {
        var source = Document(WithMap("normal"), authoredTangents: authoredTangents);
        var original = source.Meshes[0].Primitives[0];
        var primitive = new ScenePrimitive("deformed", original.Vertices, original.Indices, 0,
            morphTargets: skinned ? null : [new SceneMorphTarget("shape", [Vector3.Zero, Vector3.UnitY, Vector3.Zero])],
            skinInfluences: skinned ? new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]) : null,
            tangents: original.Tangents);
        var nodes = skinned
            ? new[]
            {
                new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("joint", Matrix4x4.Identity)
            }
            : new[] { new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0) };
        var scenes = new[] { new SceneDefinition("selected", skinned ? [0, 1] : [0]) };
        var skins = skinned ? new[] { new SceneSkin("skin", [1], [Matrix4x4.Identity]) } : null;
        var mapped = new ModelDocument("test", "deformed", scenes, nodes, [new SceneMesh("mesh", [primitive])],
            source.Materials, source.Images, source.Samplers, skins: skins);
        NativeSceneMaterialAdmission.Validate(Workspace(mapped), TestContext.Current.CancellationToken);
        var unmapped = new ModelDocument("test", "deformed", scenes, nodes, mapped.Meshes,
            [new SceneMaterial("plain", Vector4.One, unlit: false)], skins: skins);
        NativeSceneMaterialAdmission.Validate(Workspace(unmapped), TestContext.Current.CancellationToken);
    }

    /// <summary>Rejects scalar lighting requests that differ from the existing Lambert defaults.</summary>
    /// <param name="factor">The nondefault active factor.</param>
    [Theory]
    [InlineData("MetallicFactor")]
    [InlineData("RoughnessFactor")]
    [InlineData("SpecularFactor")]
    [InlineData("SpecularColorFactor")]
    [InlineData("IndexOfRefraction")]
    public void NondefaultLitFactorsRequireAnotherRenderer(string factor)
    {
        var material = factor switch
        {
            "MetallicFactor" => new SceneMaterial("metal", Vector4.One, unlit: false) { MetallicFactor = 0.5f },
            "RoughnessFactor" => new SceneMaterial("smooth", Vector4.One, unlit: false) { RoughnessFactor = 0.5f },
            "SpecularFactor" => new SceneMaterial("specular", Vector4.One, unlit: false) { SpecularFactor = 0.5f },
            "SpecularColorFactor" => new SceneMaterial("colored", Vector4.One, unlit: false)
                { SpecularColorFactor = new Vector3(1, 0, 0) },
            "IndexOfRefraction" => new SceneMaterial("refractive", Vector4.One, unlit: false) { IndexOfRefraction = 0 },
            _ => throw new ArgumentOutOfRangeException(nameof(factor))
        };

        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(Workspace(Document(material)),
                TestContext.Current.CancellationToken));

        Assert.Contains(factor, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>The existing emission path remains available when its strength uses the compatible default.</summary>
    /// <param name="model">Either implemented lit profile.</param>
    [Theory]
    [InlineData(SceneLightingModel.Lambert)]
    [InlineData(SceneLightingModel.MetallicRoughness)]
    public void DefaultEmissiveStrengthRemainsAdmitted(SceneLightingModel model)
    {
        var material = new SceneMaterial("emission", Vector4.One, unlit: false)
        {
            LightingModel = model, EmissiveFactor = new Vector3(0.25f, 0.5f, 0.75f)
        };
        var pose = Workspace(Document(material));

        NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken);

        Assert.Equal(1f, material.EmissiveStrength);
        Assert.Same(material, pose.Document.Materials[0]);
        Assert.False(pose.HasPose);
    }

    /// <summary>Admits scaled emission with and without a texture while retaining the original source material.</summary>
    /// <param name="model">Either implemented lit profile.</param>
    /// <param name="strength">A valid zero, fractional or HDR source multiplier.</param>
    /// <param name="mapped">Whether emission includes an image binding.</param>
    [Theory]
    [InlineData(SceneLightingModel.Lambert, 0f, false)]
    [InlineData(SceneLightingModel.Lambert, 0.5f, false)]
    [InlineData(SceneLightingModel.Lambert, 32f, false)]
    [InlineData(SceneLightingModel.Lambert, 0f, true)]
    [InlineData(SceneLightingModel.Lambert, 0.5f, true)]
    [InlineData(SceneLightingModel.Lambert, 32f, true)]
    [InlineData(SceneLightingModel.MetallicRoughness, 0f, false)]
    [InlineData(SceneLightingModel.MetallicRoughness, 0.5f, false)]
    [InlineData(SceneLightingModel.MetallicRoughness, 32f, false)]
    [InlineData(SceneLightingModel.MetallicRoughness, 0f, true)]
    [InlineData(SceneLightingModel.MetallicRoughness, 0.5f, true)]
    [InlineData(SceneLightingModel.MetallicRoughness, 32f, true)]
    public void NondefaultEmissiveStrengthIsAdmitted(SceneLightingModel model, float strength, bool mapped)
    {
        var material = new SceneMaterial("emission", Vector4.One, unlit: false)
        {
            LightingModel = model, EmissiveFactor = new Vector3(0.25f), EmissiveStrength = strength,
            EmissiveTexture = mapped ? new SceneTextureBinding(0, 0) : null
        };
        var pose = Workspace(Document(material));

        NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken);

        Assert.Equal(strength, material.EmissiveStrength);
        Assert.Equal(new Vector3(0.25f), material.EmissiveFactor);
        Assert.Equal(mapped, material.EmissiveTexture is not null);
        Assert.Same(material, pose.Document.Materials[0]);
        Assert.False(pose.HasPose);
    }

    /// <summary>Nondefault strength with a black factor remains admissible when switching selected scene domains.</summary>
    [Fact]
    public void InactiveEmissiveStrengthRemainsAdmittedAcrossSceneSelection()
    {
        var material = new SceneMaterial("inactive emission", Vector4.One, unlit: false) { EmissiveStrength = 16f };
        var document = Document(new SceneMaterial("selected", Vector4.One), material);

        NativeSceneMaterialAdmission.Validate(Workspace(document), TestContext.Current.CancellationToken);
        NativeSceneMaterialAdmission.Validate(Workspace(document, 1), TestContext.Current.CancellationToken);

        Assert.Equal(Vector3.Zero, material.EmissiveFactor);
        Assert.Equal(16f, material.EmissiveStrength);
        Assert.Same(material, document.Materials[1]);
    }

    /// <summary>Malformed strength cannot reach native admission because pose creation validates its source document.</summary>
    /// <param name="strength">A negative or nonfinite multiplier.</param>
    [Theory]
    [InlineData(-0.001f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void InvalidEmissiveStrengthCannotCreateANativeWorkspace(float strength)
    {
        var material = new SceneMaterial("invalid emission", Vector4.One, unlit: false)
            { EmissiveStrength = strength };

        var failure = Assert.Throws<InvalidDataException>(() => Workspace(Document(material)));

        Assert.Contains("Emissive strength", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Native support for scaled emission does not bypass the source contract's unlit prohibition.</summary>
    /// <param name="strength">A valid nondefault multiplier on an unlit material with no active emission.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(2f)]
    public void UnlitNondefaultEmissiveStrengthCannotCreateANativeWorkspace(float strength)
    {
        var material = new SceneMaterial("unlit emission", Vector4.One) { EmissiveStrength = strength };

        var failure = Assert.Throws<InvalidDataException>(() => Workspace(Document(material)));

        Assert.Contains("unlit", failure.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Retains scalar values that cannot affect an unlit surface with no lighting maps.</summary>
    [Fact]
    public void InactiveUnlitFactorsDoNotInventALightingRequirement()
    {
        var material = new SceneMaterial("baked", Vector4.One)
        {
            MetallicFactor = 0.5f, RoughnessFactor = 0.5f, SpecularFactor = 0.5f,
            NormalScale = 0.25f, OcclusionStrength = 0.25f
        };

        NativeSceneMaterialAdmission.Validate(Workspace(Document(material)), TestContext.Current.CancellationToken);
    }

    /// <summary>Normal and occlusion scales do not activate absent maps on a default lit material.</summary>
    [Fact]
    public void AbsentMapScalesDoNotChangeTheDefaultLitProfile()
    {
        var material = new SceneMaterial("lit", Vector4.One, unlit: false)
        {
            NormalScale = 0.25f, OcclusionStrength = 0.25f
        };

        NativeSceneMaterialAdmission.Validate(Workspace(Document(material)), TestContext.Current.CancellationToken);
    }

    /// <summary>A valid unsupported material in another scene must not prevent the selected scene from opening.</summary>
    [Fact]
    public void SceneSelectionControlsWhichMaterialsRequireAdmission()
    {
        var document = Document(new SceneMaterial("selected", Vector4.One), WithMap("metallic-roughness"));

        NativeSceneMaterialAdmission.Validate(Workspace(document), TestContext.Current.CancellationToken);
        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(Workspace(document, 1), TestContext.Current.CancellationToken));

        Assert.Contains("material 1 ('mapped')", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Geometry without a material uses the existing fallback and does not inspect unused materials.</summary>
    [Fact]
    public void MissingMaterialRetainsTheWhiteFallback()
    {
        var document = Document(WithMap("metallic-roughness"), omitMaterial: true);

        NativeSceneMaterialAdmission.Validate(Workspace(document), TestContext.Current.CancellationToken);
    }

    /// <summary>Different documents with identical labels remain independent through their actual pose owners.</summary>
    [Fact]
    public void AdmissionUsesThePosesOwnDocument()
    {
        var supported = Workspace(Document(new SceneMaterial("mapped", Vector4.One, unlit: false)));
        var unsupported = Workspace(Document(WithMap("metallic-roughness")));

        NativeSceneMaterialAdmission.Validate(supported, TestContext.Current.CancellationToken);
        Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(unsupported, TestContext.Current.CancellationToken));
        NativeSceneMaterialAdmission.Validate(supported, TestContext.Current.CancellationToken);
    }

    /// <summary>All existing sampler combinations remain admissible without narrowing the accepted native profile.</summary>
    [Fact]
    public void ExistingWrapAndFilterPoliciesRemainAdmitted()
    {
        var material = new SceneMaterial("sampled", Vector4.One, new SceneTextureBinding(0, 0));
        foreach (var wrapU in Enum.GetValues<SceneTextureWrap>())
        foreach (var wrapV in Enum.GetValues<SceneTextureWrap>())
        foreach (var min in Enum.GetValues<SceneTextureFilter>())
        foreach (var mag in new[]
                     { SceneTextureFilter.Automatic, SceneTextureFilter.Nearest, SceneTextureFilter.Linear })
        {
            var sampler = new SceneSampler(wrapU, wrapV, min, mag);
            NativeSceneMaterialAdmission.Validate(Workspace(Document(material, sampler: sampler)),
                TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Cancellation takes precedence over an unsupported-material report and does not poison retries.</summary>
    [Fact]
    public void CanceledAdmissionCanRetryWithoutChangingTheSource()
    {
        var pose = Workspace(Document(WithMap("metallic-roughness")));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            NativeSceneMaterialAdmission.Validate(pose, cancellation.Token));
        Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(pose, TestContext.Current.CancellationToken));
        Assert.False(pose.HasPose);
    }

    /// <summary>Rejects a missing domain explicitly before reading selected draw identities.</summary>
    [Fact]
    public void MissingPoseIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() =>
            NativeSceneMaterialAdmission.Validate(null!, TestContext.Current.CancellationToken));
    }

    /// <summary>Derives a consistent source summary while retaining the reader's unresolved texture and alpha interpretation.</summary>
    /// <returns>An immutable source material whose required preparation must remain explicit.</returns>
    private static SceneMaterial RequiringSourcePreparation()
    {
        return SceneMaterial.FromSource("pending appearance",
            new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert,
                requiredPreparation: new SceneMaterialPreparationRequirement("fixture.texture-interpretation-required",
                    "Texture selection and alpha classification require source-reader preparation.")));
    }

    /// <summary>Builds an exact prepared modulation occurrence with independently declared alpha and raster state.</summary>
    /// <param name="cull">Source face exclusion, including deliberate unsupported test values.</param>
    /// <param name="frontFace">The original winding declaration.</param>
    /// <param name="difference">An optional nonportable depth, stencil or ordering declaration.</param>
    /// <returns>A source-bearing material whose summary retains the original layer and sidedness.</returns>
    private static SceneMaterial AnimatedSourceRaster(SceneCullMode? cull, SceneFaceWinding? frontFace,
        string? difference = null)
    {
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        var multiply = new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One,
            SceneBlendInput.DestinationColor), SceneBlendTerm.Zero, clamp: false);
        var layer = new SceneTextureLayer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 0),
            SceneTextureSwizzle.Identity, multiply, multiply, Vector4.One, Vector4.One);
        var state = new SceneRenderState(new SceneBlendState(replace, replace, false),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false),
            difference == "depth" ? new SceneDepthState(false, false, SceneCompareFunction.Always) : null,
            difference == "stencil" ? new SceneStencilState(SceneStencilDrawMode.Both) : null,
            cull, frontFace,
            difference == "ordering" ? new SceneDrawOrder(1) : null);
        return SceneMaterial.FromSource("animated portable raster", new SceneMaterialSource(Vector4.One,
            true, SceneLightingModel.Lambert, [layer]), state);
    }

    /// <summary>Creates an independently mapped material with a real valid document-relative binding.</summary>
    /// <param name="channel">The lighting channel to populate.</param>
    /// <returns>A lit material carrying only that lighting map.</returns>
    private static SceneMaterial WithMap(string channel)
    {
        var binding = new SceneTextureBinding(0, 0);
        return channel switch
        {
            "normal" => new SceneMaterial("mapped", Vector4.One, unlit: false) { NormalTexture = binding },
            "metallic-roughness" => new SceneMaterial("mapped", Vector4.One, unlit: false)
                { MetallicRoughnessTexture = binding },
            "specular" => new SceneMaterial("mapped", Vector4.One, unlit: false) { SpecularTexture = binding },
            "specular-color" => new SceneMaterial("mapped", Vector4.One, unlit: false)
                { SpecularColorTexture = binding },
            "occlusion" => new SceneMaterial("mapped", Vector4.One, unlit: false) { OcclusionTexture = binding },
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
    }

    /// <summary>Builds a small real scene with an optional second scene and independently indexed material.</summary>
    /// <param name="material">The material available to the selected triangle.</param>
    /// <param name="other">Optional material used only by the second scene.</param>
    /// <param name="omitMaterial">Whether the selected triangle uses the existing unbound fallback.</param>
    /// <param name="sampler">Optional explicit diffuse sampling policy.</param>
    /// <param name="authoredTangents">Whether selected geometry carries an authored tangent basis.</param>
    /// <returns>An owned document with complete geometry and a one-pixel PNG image.</returns>
    private static ModelDocument Document(SceneMaterial material, SceneMaterial? other = null,
        bool omitMaterial = false, SceneSampler? sampler = null, bool authoredTangents = false)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var meshes = new List<SceneMesh>
        {
            new("selected", [
                new ScenePrimitive("triangle", vertices, [0, 1, 2], omitMaterial ? null : 0,
                    tangents: authoredTangents
                        ? new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, 1), 3))
                        : null)
            ])
        };
        var nodes = new List<SceneNode> { new("selected", Matrix4x4.Identity, meshIndex: 0) };
        var scenes = new List<SceneDefinition> { new("selected", [0]) };
        var materials = new List<SceneMaterial> { material };
        if (other is not null)
        {
            materials.Add(other);
            meshes.Add(new SceneMesh("other", [new ScenePrimitive("triangle", vertices, [0, 1, 2], 1)]));
            nodes.Add(new SceneNode("other", Matrix4x4.Identity, meshIndex: 1));
            scenes.Add(new SceneDefinition("other", [1]));
        }

        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg==");
        return new ModelDocument("test", "native-material-admission", scenes, nodes, meshes, materials,
            [new SceneImage("pixel", png)],
            [sampler ?? new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge)]);
    }

    /// <summary>Uses the actual evaluator's validated selected-instance domain without requiring pose publication.</summary>
    /// <param name="document">The exact source document to retain.</param>
    /// <param name="sceneIndex">The selected scene.</param>
    /// <returns>An unsampled real workspace for material admission.</returns>
    private static ScenePoseWorkspace Workspace(ModelDocument document, int sceneIndex = 0)
    {
        var token = TestContext.Current.CancellationToken;
        return new ScenePoseEvaluator(document, token).CreateWorkspace(sceneIndex, token);
    }
}
