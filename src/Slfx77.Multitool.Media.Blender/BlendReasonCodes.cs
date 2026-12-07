// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The invariant reason codes the Blender admission emits; every fidelity row carries exactly one of these.</summary>
/// <remarks>
///     Codes are stable machine-readable identifiers, never display text. Explicit deferred Dropped codes
///     follow the <c>later-cut(1b|1c|2)</c> grammar. No code is derived from a native-state kind.
/// </remarks>
internal static class BlendReasonCodes
{
    /// <summary>Original package members survive in versioned persistent source texts, independently of native projection.</summary>
    public const string SourceCarrier = "source-carrier-v1";

    /// <summary>Original face order, corner identities and attribute bytes remain reconstructable metadata.</summary>
    public const string GeometrySourceCarrier = "geometry-source-carrier-v1";

    /// <summary>Every material identity and mapping is retained, including resources unused by geometry.</summary>
    public const string MaterialSourceCarrier = "material-source-carrier-v1";

    /// <summary>Every typed palette declaration, its original bytes and auxiliary tables remain retained source metadata.</summary>
    public const string PaletteSourceCarrier = "palette-source-carrier-v1";

    /// <summary>Qualified local Granny SRT expressions become bounded full matrix channels.</summary>
    public const string AnimationGrannySrtComponents = "animation-granny-srt-components";

    /// <summary>Qualified source arithmetic is bounded against its continuous reference.</summary>
    public const string AnimationGrannySrtRuntime = "animation-granny-srt-runtime";

    /// <summary>Analytic endpoint values have bounded Float32 storage loss.</summary>
    public const string AnimationGrannySrtStorage = "animation-granny-srt-storage";

    /// <summary>Analytic second derivatives bound each ordinary linear matrix span.</summary>
    public const string AnimationGrannySrtApproximation = "animation-granny-srt-approximation";

    /// <summary>Selector bridges carry a separate source-time displacement bound.</summary>
    public const string AnimationGrannySrtBoundaryTime = "animation-granny-srt-boundary-time";

    /// <summary>Selector bridges carry a complete value bound independent of the ordinary component allowance.</summary>
    public const string AnimationGrannySrtBoundaryValue = "animation-granny-srt-boundary-value";

    /// <summary>Retimed matrix cubics are replaced by analytically certified native LINEAR chords.</summary>
    public const string AnimationGrannySrtDestinationChord = "animation-granny-srt-destination-chord";

    /// <summary>Native Float32 scalar matrix interpolation has a separately bounded evaluation error.</summary>
    public const string AnimationGrannySrtDestinationEvaluation = "animation-granny-srt-destination-evaluation";

    /// <summary>Native frame rounding and fuzzy key selection displace evaluation time.</summary>
    public const string AnimationGrannySrtDestinationTime = "animation-granny-srt-destination-time";

    /// <summary>Smooth variation and all nearby STEP jumps bound fuzzy key-selection value loss.</summary>
    public const string AnimationGrannySrtDestinationSnap = "animation-granny-srt-destination-snap";

    /// <summary>Clock input STEP bridges are made LINEAR with their full endpoint variation disclosed.</summary>
    public const string AnimationGrannySrtClockPreparation = "animation-granny-srt-clock-preparation";

    /// <summary>The complete local runtime error combines source, clock, chord, evaluation and key-selection charges.</summary>
    public const string AnimationGrannySrtCompleteLocal = "animation-granny-srt-complete-local";

    /// <summary>Granny SRT matrix keys were placed by measured deviation and every probe met the 1e-6 target.</summary>
    public const string AnimationGrannySrtSampled = "animation-granny-srt-sampled";

    /// <summary>Sampled Granny SRT keys stayed above the target at lattice resolution: a stated measurement.</summary>
    public const string AnimationGrannySrtSampledMeasured = "animation-granny-srt-sampled-measured";

    /// <summary>The key bound stopped the sampled Granny SRT lowering, so the channel holds fewer keys than it asked.</summary>
    public const string AnimationGrannySrtSampledBudget = "animation-granny-srt-sampled-budget";

    /// <summary>An adjacent source interval has a time bound separate from polynomial component-storage error.</summary>
    internal const string AnimationGrannyIntervalTime = "animation-granny-interval-time";

    /// <summary>Retained Granny numeric controls become bounded native polynomial curves.</summary>
    public const string AnimationGrannyComponents = "animation-granny-components";

    /// <summary>Inclusive Granny boundaries retain Float32 ownership with an explicit source-time shift.</summary>
    public const string AnimationGrannyBoundaryTime = "animation-granny-boundary-time";

    /// <summary>Analytic source spline spans become bounded native component curves.</summary>
    public const string AnimationSplineComponents = "animation-spline-components";

    /// <summary>Numeric property curves drive native material, layer and inherited visibility destinations.</summary>
    public const string AnimationPropertyBindings = "animation-property-bindings";

    /// <summary>Authored hidden rest propagates through native visibility drivers while retaining controllers.</summary>
    public const string NodeHiddenRest = "node.hidden-rest";

    /// <summary>Full affine source curves become native parent-inverse matrix component actions.</summary>
    public const string AnimationMatrixComponents = "animation-matrix-components";

    /// <summary>
    ///     A complete-matrix curve whose every key keeps a camera-facing node's rest basis drives the node's decomposed
    ///     controller location from its translation lanes; the constant basis stays decomposed on the controller and its pivot
    ///     empty.
    /// </summary>
    public const string AnimationMatrixLocation = "animation-matrix-location";

    /// <summary>Rigid numeric channels become editable native actions on their independent grids.</summary>
    public const string AnimationNativeCurves = "animation-native-curves";

    /// <summary>Ordinary spherical rotation is lowered to bounded native component curves.</summary>
    public const string AnimationQuaternionComponents = "animation-quaternion-components";

    /// <summary>Raw component quaternion polynomials retain signs and amplitudes with bounded coefficient conversion.</summary>
    public const string AnimationQuaternionPolynomial = "animation-quaternion-polynomial";

    /// <summary>
    ///     Each negative-dot adjacent-Float32 LINEAR bridge reverses the sign of the quaternion keys after it, keeping
    ///     every key's orientation.
    /// </summary>
    public const string AnimationQuaternionSignContinuity = "animation-quaternion-sign-continuity";

    /// <summary>Controller clocks become bounded native component curves over the clip's playback window.</summary>
    public const string AnimationClockCurves = "animation-clock-curves";

    /// <summary>A clocked clip without an authored duration plays over its clocks' own declared window.</summary>
    public const string AnimationClockWindow = "animation-clock-window";

    /// <summary>
    ///     Spans of a rounding source clock follow the ideal affine time within the imperceptible time tier instead
    ///     of the engine's Float32 staircase; the row bounds that time difference in seconds.
    /// </summary>
    public const string AnimationClockTime = "animation-clock-time";

    /// <summary>Cubic derivatives whose Float32 handle ordinate rounds onto its key are written as zero and bounded.</summary>
    public const string AnimationNativeOrdinates = "animation-native-ordinates";

    /// <summary>Source-signed Gamebryo interpolation uses certified native component curves.</summary>
    public const string AnimationGamebryoQuaternion = "animation-gamebryo-quaternion";

    /// <summary>
    ///     Gamebryo Squad under either normalization policy becomes certified component-LINEAR quaternion keys under the Core
    ///     Squad certificate: the PC Float32 sampler, or the Xbox 360 unit-normalization center with the hardware-estimate
    ///     term.
    /// </summary>
    public const string AnimationGamebryoSquad = "animation-gamebryo-squad";

    /// <summary>Source timing, events and curve declarations remain metadata rather than executable engine policy.</summary>
    public const string AnimationSourceMetadata = "animation-source-metadata";

    /// <summary>Ordinary transmission factor and its optional linear-red texture feed Principled Transmission Weight.</summary>
    public const string OrdinaryTransmission = "ordinary-transmission-principled";

    /// <summary>Ordinary transmission requires a closure combination this importer does not implement.</summary>
    public const string OrdinaryTransmissionUnsupported = "ordinary-transmission-unsupported";

    /// <summary>Independent clearcoat factors, linear data maps and normal feed Principled coat inputs.</summary>
    public const string Clearcoat = "clearcoat-principled";

    /// <summary>The declared clearcoat cannot compose with the material's existing closure.</summary>
    public const string ClearcoatUnsupported = "clearcoat-unsupported";

    /// <summary>Every lit material uses the metallic-roughness model, or no lit material exists.</summary>
    public const string LightingMetallicRoughness = "lighting-metallic-roughness";

    /// <summary>A Lambert material maps to Principled with roughness one and no specular level.</summary>
    public const string LightingLambert = "lighting-lambert";

    /// <summary>A Phong or Blinn-Phong response has no exact Principled form; glossiness maps to roughness by sqrt(2/(g+2)).</summary>
    public const string LightingSpecularModel = "lighting-specular-model";

    /// <summary>The meters-per-unit factor times the output scale is applied once on the root empty, float32-rounded.</summary>
    public const string UnitsRoot = "units-root";

    /// <summary>The source up direction is rotated to Blender +Z once on the root empty.</summary>
    public const string BasisRoot = "basis-root";

    /// <summary>A left-handed source basis cannot be corrected by the root rotation alone.</summary>
    public const string BasisLeftHanded = "basis-left-handed";

    /// <summary>The source identity, format and name are carried as custom properties only.</summary>
    public const string SourceIdentity = "source-identity";

    /// <summary>A source layer set becomes a collection whose visibility follows the layer selection.</summary>
    public const string LayerSetCollection = "layer-set-collection";

    /// <summary>The original encoded bytes are packed unchanged; this row does not qualify decoded pixel values.</summary>
    public const string ImageOriginal = "image-original";

    /// <summary>A legacy PNG image is packed unchanged.</summary>
    public const string ImageLegacyPng = "image-original-png";

    /// <summary>The reader-declared lossless standard payload is packed instead of an unreadable original container.</summary>
    public const string ImageStandardPayload = "image-standard-payload";

    /// <summary>A produced image without an original is packed exactly as the reader produced it.</summary>
    public const string ImageDerived = "image-derived";

    /// <summary>The original cannot be read and only a recovery output with declared losses is available.</summary>
    public const string ImageRecovery = "image-recovery";

    /// <summary>The original container is not one Blender's image loader reads and no lossless substitute exists.</summary>
    public const string ImageContainerUnsupported = "image-container-unsupported";

    /// <summary>A measured DDS identity or malformed header has no admitted native pixel representation.</summary>
    public const string ImageFormatUnsupported = "image-format-unsupported";

    /// <summary>A supplied fallback passed structural selection but still needs original-source pixel qualification.</summary>
    public const string ImagePixelsUnqualified = "image-pixels-unqualified";

    /// <summary>A cube map is packed but not wired in cut 1.</summary>
    public const string ImageCubeMap = "image-cube-map";

    /// <summary>The image content is explicitly missing; only its manifest entry is written.</summary>
    public const string ImageMissing = "image-missing";

    /// <summary>Per-axis wrapping is reproduced by the shared sampler node group.</summary>
    public const string SamplerWrapGroup = "sampler-wrap-group";

    /// <summary>Linear or automatic filtering maps to linear image interpolation.</summary>
    public const string SamplerFilterLinear = "sampler-filter-linear";

    /// <summary>Nearest filtering maps to closest image interpolation.</summary>
    public const string SamplerFilterClosest = "sampler-filter-closest";

    /// <summary>Mixed or mip-specific filters are retained as sampler metadata; the image node has one interpolation.</summary>
    public const string SamplerFilterMetadata = "sampler-filter-metadata";

    /// <summary>Authored anisotropy survives as metadata without a qualified native image-node projection.</summary>
    public const string SamplerAnisotropyMetadata = "sampler-anisotropy-metadata";

    /// <summary>The exact source material values and layers are carried verbatim as a custom property.</summary>
    public const string MaterialSource = "material-source";

    /// <summary>An unlit material becomes an emission-only surface.</summary>
    public const string ShadingUnlit = "shading-unlit";

    /// <summary>A portable opaque material.</summary>
    public const string AlphaOpaque = "alpha-opaque";

    /// <summary>A portable mask material becomes a comparison against the cutoff.</summary>
    public const string AlphaMask = "alpha-mask";

    /// <summary>A portable blend material becomes the source-alpha graph.</summary>
    public const string AlphaBlend = "alpha-blend";

    /// <summary>A portable additive material becomes the graph with unit transmission.</summary>
    public const string AlphaAdditive = "alpha-additive";

    /// <summary>A portable subtractive material needs a negative emission term that the importer graph cannot draw.</summary>
    public const string AlphaSubtractiveUnsupported = "alpha-subtractive-unsupported";

    /// <summary>The declared blend state is disabled, so the surface is opaque.</summary>
    public const string BlendDisabled = "blend-disabled";

    /// <summary>Gamebryo's display-space result is affine in the linear destination, so the exact display fit reproduces it.</summary>
    public const string BlendDisplayExact = "blend-display-exact";

    /// <summary>The display-space fit's error bound is within one eight-bit step.</summary>
    public const string BlendDisplayApproximated = "blend-display-approximated";

    /// <summary>
    ///     The display-space fit's error bound exceeds one eight-bit step: Blender composites in scene-linear light and
    ///     cannot read the destination, while the source blends display-encoded values.
    /// </summary>
    public const string BlendDisplayDegraded = "blend-display-degraded";

    /// <summary>
    ///     A lit surface draws a lit curve, blind to the lit color, with its lit display error bound: a tabulated curve
    ///     (pinned bound) or the generic linear curve from the equation's own terms (grid-measured bound).
    /// </summary>
    public const string BlendDisplayLit = "blend-display-lit";

    /// <summary>A Min or Max operation, or a destination factor reading destination color, is not affine in the destination.</summary>
    public const string BlendNonAffine = "blend-nonaffine";

    /// <summary>A factor reads destination alpha, which no plan-time graph can evaluate.</summary>
    public const string BlendDestinationAlpha = "blend-destination-alpha";

    /// <summary>The alpha comparison is reproduced exactly against the undivided reference.</summary>
    public const string AlphaTestCompare = "alpha-test-compare";

    /// <summary>The declared alpha test is disabled.</summary>
    public const string AlphaTestDisabled = "alpha-test-disabled";

    /// <summary>A portable blend cutoff is carried but not yet compared by the importer, so fragments below it blend.</summary>
    public const string AlphaBlendCutoffUnapplied = "alpha-blend-cutoff-unapplied";

    /// <summary>A depth bias becomes a normal offset of half a millimeter at output scale plus a sort offset.</summary>
    public const string DepthBiasOffset = "depth-bias-offset";

    /// <summary>Depth testing is disabled on geometry that carries no bias.</summary>
    public const string DepthTestDisabled = "depth-test-disabled";

    /// <summary>The depth comparison is not the less or less-equal test Blender applies.</summary>
    public const string DepthCompareUnsupported = "depth-compare-unsupported";

    /// <summary>Ordinary depth testing and writing.</summary>
    public const string DepthState = "depth-state";

    /// <summary>Camera-dependent test-depth adjustment is retained as metadata without a Blender rendering equivalent.</summary>
    public const string ViewDepthOffsetUnrepresented = "view-depth-offset-unrepresented";

    /// <summary>Back faces lit with the reversed normal, which Blender's shading normal already does.</summary>
    public const string BackFaceLightingReversed = "back-face-lighting-reversed";

    /// <summary>Lighting both raster sides with the authored normal is retained as metadata without an importer graph.</summary>
    public const string BackFaceLightingUnrepresented = "back-face-lighting-unrepresented";

    /// <summary>Authored draw priority and sorting are retained as a custom property.</summary>
    public const string DrawOrder = "draw-order";

    /// <summary>The stencil draw mode becomes backface culling.</summary>
    public const string StencilDrawMode = "stencil-draw-mode";

    /// <summary>An explicit cull mode supersedes the retained stencil draw orientation.</summary>
    public const string StencilDrawModeOverridden = "stencil-draw-mode-overridden";

    /// <summary>An enabled stencil test has no Blender representation.</summary>
    public const string StencilTest = "stencil-test";

    /// <summary>The declared stencil test is disabled.</summary>
    public const string StencilTestDisabled = "stencil-test-disabled";

    /// <summary>Both faces are drawn.</summary>
    public const string CullNone = "cull-none";

    /// <summary>Back faces are culled through the material setting.</summary>
    public const string CullBack = "cull-back";

    /// <summary>Front-face culling is reproduced by reversing the winding under backface culling.</summary>
    public const string CullFront = "cull-front";

    /// <summary>Culling both orientations draws nothing and has no material representation.</summary>
    public const string CullFrontAndBack = "cull-front-and-back";

    /// <summary>The source reflection-culling declaration is retained independently of per-instance conversion.</summary>
    public const string ReflectedFacesDeclaration = "reflected-faces-declaration";

    /// <summary>Both-sided or nondrawn geometry needs no reflection visibility correction.</summary>
    public const string ReflectedFacesInapplicable = "reflected-faces-inapplicable";

    /// <summary>A missing material has no qualified reflection-culling default.</summary>
    public const string ReflectedFacesMissingMaterial = "reflected-faces-missing-material";

    /// <summary>Rigid authored-front culling uses Blender's native object-handedness compensation.</summary>
    public const string ReflectedFacesRigidAuthored = "reflected-faces-rigid-authored";

    /// <summary>Rigid drawn-winding culling compensates the evaluated object determinant beside base material winding.</summary>
    public const string ReflectedFacesRigidDrawn = "reflected-faces-rigid-drawn";

    /// <summary>Skinned drawn-winding culling compensates the evaluated mesh-object determinant after deformation.</summary>
    public const string ReflectedFacesSkinnedDrawn = "reflected-faces-skinned-drawn";

    /// <summary>Authored-front preservation through arbitrary skin deformation needs unsupported per-triangle analysis.</summary>
    public const string ReflectedFacesSkinnedAuthored = "reflected-faces-skinned-authored-unsupported";

    /// <summary>Reflection visibility conversion does not yet establish preserved normal directions or reflected shading.</summary>
    public const string ReflectedFaceNormals = "reflected-face-normals-unqualified";

    /// <summary>Vertex RGB routing and neutral scale are reproduced by an attribute node into the declared term.</summary>
    public const string VertexColorSource = "vertex-color-source";

    /// <summary>The view-angle ramp is reproduced by a Layer Weight node.</summary>
    public const string ViewAngleLayerWeight = "view-angle-layer-weight";

    /// <summary>The declared view-angle ramp is disabled.</summary>
    public const string ViewAngleDisabled = "view-angle-disabled";

    /// <summary>A base color layer.</summary>
    public const string LayerBaseColor = "layer-base-color";

    /// <summary>A normal layer with the declared green convention handled in nodes.</summary>
    public const string LayerNormal = "layer-normal";

    /// <summary>A scalar specular layer.</summary>
    public const string LayerSpecular = "layer-specular";

    /// <summary>A specular color layer into the Principled specular tint.</summary>
    public const string LayerSpecularColor = "layer-specular-color";

    /// <summary>A glow layer into emission.</summary>
    public const string LayerGlow = "layer-glow";

    /// <summary>A detail layer mixed on its own UV set.</summary>
    public const string LayerDetail = "layer-detail";

    /// <summary>A dark layer mixed on its own UV set.</summary>
    public const string LayerDark = "layer-dark";

    /// <summary>A decal layer mixed on its own UV set.</summary>
    public const string LayerDecal = "layer-decal";

    /// <summary>A light map multiplied on its own UV set.</summary>
    public const string LayerLightMap = "layer-light-map";

    /// <summary>An occlusion layer multiplied into the surface.</summary>
    public const string LayerOcclusion = "layer-occlusion";

    /// <summary>A packed metallic-roughness layer through its declared swizzle.</summary>
    public const string LayerMetallicRoughness = "layer-metallic-roughness";

    /// <summary>A red-channel transmission layer drives the independent Principled weight.</summary>
    public const string LayerTransmission = "layer-transmission";

    /// <summary>A parallax layer is packed but not wired.</summary>
    public const string LayerParallaxUnwired = "layer-parallax-unwired";

    /// <summary>An environment or environment-mask layer is packed but not wired in cut 1.</summary>
    public const string LayerEnvironmentUnwired = "layer-environment-unwired";

    /// <summary>A texture-coordinate transform becomes a Mapping node.</summary>
    public const string UvTransformMapping = "uv-transform-mapping";

    /// <summary>A portable texture binding is wired to its Principled input.</summary>
    public const string TextureSlot = "texture-slot";

    /// <summary>
    ///     A declared premultiplied base-color sample uses PREMUL on the portable blend route without an
    ///     established rendered color-error bound.
    /// </summary>
    public const string TexturePremultipliedPortable = "texture-premultiplied-portable";

    /// <summary>Triangles are created directly.</summary>
    public const string Triangles = "triangles";

    /// <summary>Source polygons are created as n-gons welded by point identity.</summary>
    public const string FacesNgon = "faces-ngon";

    /// <summary>Faces that repeat a vertex cannot exist in a Blender mesh and are omitted; triangles among them cover no area.</summary>
    public const string FacesRepeatVertex = "faces-repeat-vertex";

    /// <summary>A texture-coordinate set becomes one UV map.</summary>
    public const string UvMap = "uv-map";

    /// <summary>Eight-bit vertex colors are stored as BYTE_COLOR.</summary>
    public const string ColorByte = "color-byte";

    /// <summary>Floating-point vertex colors are stored as FLOAT_COLOR.</summary>
    public const string ColorFloat = "color-float";

    /// <summary>Sixteen-bit vertex colors are widened to FLOAT_COLOR, which round-trips every value.</summary>
    public const string ColorEncoding = "color-encoding";

    /// <summary>Vertex-color shading multiplies in the declared color space through the sRGB curve node group.</summary>
    public const string ColorShadingGraph = "color-shading-graph";

    /// <summary>A primary color attribute declares no color space, so the display-encoded multiplication is a guess.</summary>
    public const string ColorSpaceUnknown = "color-space-unknown";

    /// <summary>
    ///     A negative or non-finite sRGB sample is clamped at zero by the sRGB curve node group; the stored value is
    ///     kept.
    /// </summary>
    public const string ColorShadingClamped = "color-shading-clamped";

    /// <summary>Authored normals are set as custom normals and retained as an exact corner attribute.</summary>
    public const string NormalsCustom = "normals-custom";

    /// <summary>Flat shading derives normals from each polygon.</summary>
    public const string NormalsFlat = "normals-flat";

    /// <summary>Authored tangents are carried as a named attribute; Blender derives shading tangents from UVs.</summary>
    public const string TangentsAttribute = "tangents-attribute";

    /// <summary>A source attribute stream is stored as a named attribute of the same type.</summary>
    public const string AttributeNamed = "attribute-named";

    /// <summary>A narrow integer attribute is widened to a 32-bit integer attribute without changing values.</summary>
    public const string AttributeWidened = "attribute-widened";

    /// <summary>A source attribute has no Blender attribute type that holds its values.</summary>
    public const string AttributeUnrepresentable = "attribute-unrepresentable";

    /// <summary>A non-render primitive purpose is retained in the manifest and native metadata.</summary>
    public const string PrimitivePurpose = "primitive-purpose";

    /// <summary>Every influence lane becomes a vertex-group weight.</summary>
    public const string SkinVertexGroups = "skin-vertex-groups";

    /// <summary>Every vertex's weights sum to one.</summary>
    public const string WeightsNormalized = "weights-normalized";

    /// <summary>Weight sums deviate from one within the weight bound.</summary>
    public const string WeightsRenormalized = "weights-renormalized";

    /// <summary>Weight sums deviate from one beyond the weight bound.</summary>
    public const string WeightsUnnormalized = "weights-unnormalized";

    /// <summary>Animated Float32 weight sums within tolerance of one are divided out by Blender's armature normalization.</summary>
    public const string WeightsArmatureNormalized = "weights-armature-normalized";

    /// <summary>
    ///     A signed lane on an otherwise unused joint, admitted only where the lanes sum to one within the Float32
    ///     tolerance, is written as zero with the positive lanes rescaled; the skinned displacement is measured.
    /// </summary>
    public const string WeightsSignedEngineLane = "skin-weights-signed-engine-lane";

    /// <summary>
    ///     Welded copies of a source point whose lanes differ only by one engine residual (at most 3 x 2^-13) moved
    ///     between two joints take the point's first copy's lanes; the skinned displacement is measured.
    /// </summary>
    public const string WeightsWeldedLaneChoice = "skin-weights-welded-lane-choice";

    /// <summary>Absolute morph positions become shape-key coordinates unchanged.</summary>
    public const string MorphAbsolute = "morph-absolute";

    /// <summary>Integer base positions and deltas below 2^24 sum exactly in float32.</summary>
    public const string MorphRelativeInteger = "morph-relative-integer";

    /// <summary>Relative deltas are added to the base in float32 with at most half an ulp of rounding.</summary>
    public const string MorphRelativeSum = "morph-relative-sum";

    /// <summary>Authored normal deltas have no shape-key carrier.</summary>
    public const string MorphNormalDeltas = "morph-normal-deltas";

    /// <summary>Authored tangent deltas have no shape-key carrier.</summary>
    public const string MorphTangentDeltas = "morph-tangent-deltas";

    /// <summary>A joint-local identity skin takes its rest pose from the joint nodes.</summary>
    public const string BindJointLocalIdentity = "bind-joint-local-identity";

    /// <summary>Every inverse bind is rigid and becomes a bone rest pose.</summary>
    public const string BindRigid = "bind-rigid";

    /// <summary>Animated affine bind helpers use the actual stored native bone rest matrices.</summary>
    public const string BindAnimatedAffine = "bind-animated-affine";

    /// <summary>Near-rigid inverse binds use a measured static rest projection with evaluated-output verification.</summary>
    public const string BindProjected = "bind-rigid-projected";

    /// <summary>Non-rigid binds split into a bone rest pose and a helper empty carrying the remainder.</summary>
    public const string BindHelperEmpty = "bind-helper-empty";

    /// <summary>A non-rigid bind's helper decomposition exceeds the position bound.</summary>
    public const string BindNonRigid = "bind-non-rigid";

    /// <summary>An inverse bind matrix is singular and has no bind pose.</summary>
    public const string BindSingular = "bind-singular";

    /// <summary>Authored translation, rotation and scale are set directly.</summary>
    public const string NodeTrs = "node-trs";

    /// <summary>An authored matrix without shear or reflection is set as the local matrix.</summary>
    public const string NodeMatrix = "node-matrix";

    /// <summary>The node's native parent-composition arithmetic has no implemented bounded Blender conversion.</summary>
    public const string NodeWorldCompositionUnsupported = "node-world-composition-unsupported";

    /// <summary>
    ///     Complete rest and clip output-space matrix errors include source/native hierarchy and destination-root
    ///     arithmetic.
    /// </summary>
    public const string NodeWorldCompositionBounded = "node-world-composition-bounded";

    /// <summary>
    ///     Rest and the clips whose Granny SRT channels certified have the complete bound; the other clips' channels were
    ///     sampled and carry no local bound.
    /// </summary>
    public const string NodeWorldCompositionPartlyBounded = "node-world-composition-partly-bounded";

    /// <summary>A reflection is carried as negative scale.</summary>
    public const string NodeReflection = "node-reflection";

    /// <summary>Shear is carried through the children's parent-inverse matrices.</summary>
    public const string NodeShearParentInverse = "node-shear-parent-inverse";

    /// <summary>A non-transform node role is retained as a custom property.</summary>
    public const string NodeRole = "node-role";

    /// <summary>Sky and flipbook presentation are retained as custom properties.</summary>
    public const string PresentationProperties = "presentation-properties";

    /// <summary>A resolved billboard becomes a constraint that reproduces the aim at evaluation time.</summary>
    public const string BillboardConstraint = "billboard-constraint";

    /// <summary>An unresolved billboard mode gets no constraint; its raw mode stays in native metadata.</summary>
    public const string BillboardUnresolved = "billboard-unresolved";

    /// <summary>
    ///     A resolved billboard the importer can only approximate (a damped or locked track, or axes it cannot
    ///     reproduce exactly); no plan-time error exists, so it is reported degraded until the owner-run probe measures it.
    /// </summary>
    public const string BillboardApproximated = "billboard-approximated";

    /// <summary>
    ///     Typed stock constraints construct the declared ideal rule, but source arithmetic and degenerate cases lack a
    ///     tighter certificate.
    /// </summary>
    public const string BillboardEvaluationLimits = "billboard-evaluation-limits";

    /// <summary>
    ///     A camera-facing node under native animation: its controller object keeps the exact transform and actions,
    ///     and its presentation child carries the constraint, which Blender evaluates after the animated local transforms and
    ///     before the descendants. Source schedule provenance and evidence are retained independently as metadata.
    /// </summary>
    public const string BillboardAnimationOrder = "billboard-animation-order";

    /// <summary>
    ///     A clip rotates a constrained camera-facing node or an ancestor, or scales an ancestor non-uniformly: the
    ///     facing constraint overrides, turns or tracks on top of that basis in Blender, while the source's composition of a
    ///     pre-facing basis with its facing is not established; reported degraded with the hypothesis-free orientation bound.
    /// </summary>
    public const string BillboardAnimatedBasis = "billboard-animated-basis";

    /// <summary>
    ///     A typed billboard's document-space anchor is a COPY_LOCATION offset constraint in the root's space on the
    ///     presentation child, so it stays a document offset from the sampled node origin under any animated basis.
    /// </summary>
    public const string BillboardAnchorConstraint = "billboard-anchor-constraint";

    /// <summary>
    ///     A lit surface under a blend with no lit route (its terms do not factor into the lit color times m(As) beside a
    ///     transmission tau(As)) whose source term is not identically zero, or whose transmission reads the source color: the
    ///     importer draws the unlit color there, so lighting is lost.
    /// </summary>
    public const string BlendLitFallback = "blend-lit-fallback";

    /// <summary>Animation belongs to cut 1b.</summary>
    public const string LaterCut1b = "later-cut(1b)";

    /// <summary>XnGine content belongs to cut 1c.</summary>
    public const string LaterCut1c = "later-cut(1c)";

    /// <summary>The feature belongs to cut 2.</summary>
    public const string LaterCut2 = "later-cut(2)";

    /// <summary>Reserved for a row whose class depends on the located Blender; no cut-1a row uses it.</summary>
    public const string BlenderNotLocated = "blender-not-located";
}
