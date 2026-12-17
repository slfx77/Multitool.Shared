using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Small original-coordinate planes with literal color winners independently distinguish view-depth execution.</summary>
internal sealed class SceneViewDepthOffsetProbeInputs
{
    private static readonly Vector2[] Center = [new(.5f, .53f)];
    private static readonly Vector2[] SlopedLocations = [new(.46f, .55f), new(.5f, .55f), new(.54f, .55f)];
    private static readonly Vector2[] CrossingSides = [new(.46f, .55f), new(.54f, .55f)];
    private readonly float _distance;
    private readonly float _redSlope;

    /// <summary>Authors a red rear plane, a slightly nearer green plane and an optional genuinely nearer blue occluder.</summary>
    /// <param name="id">Unique evidence stem.</param><param name="distance">Original red-plane forward distance.</param>
    /// <param name="perspective">Uses perspective projection instead of the independent orthographic rule.</param>
    /// <param name="crossNode">Retains each primitive in a distinct original node for cross-node result ordering.</param>
    /// <param name="foreground">Adds the unadjusted blue occluder.</param><param name="samples">Required native sample count.</param>
    /// <param name="redSlope">Authored red-plane Z change per source X unit; other planes remain flat.</param>
    /// <param name="crossing">Uses exactly representable planes whose test depths cross at center-pixel X.</param>
    private SceneViewDepthOffsetProbeInputs(string id, float distance, bool perspective, bool crossNode,
        bool foreground = false, uint samples = 1, float redSlope = 0, bool crossing = false)
    {
        Id = id;
        _distance = distance;
        _redSlope = redSlope;
        CrossNode = crossNode;
        Foreground = foreground;
        Samples = samples;
        Crossing = crossing;
        Appearance = new NativeSceneAppearance(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            perspective ? CameraLens.Perspective(MathF.PI / 2, 1, 500) : CameraLens.Orthographic(2 * distance, 1, 500),
            Vector3.Zero, Vector3.UnitZ, 0, Vector3.Zero);
        var materials = new List<SceneMaterial>
        {
            Material("red-ranked", new Vector4(1, 0, 0, 1), 7, Bias(0)),
            Material("green-ranked", new Vector4(0, 1, 0, 1), 1, Bias(1))
        };
        if (foreground)
        {
            materials.Add(new SceneMaterial("blue-foreground", new Vector4(0, 0, 1, 1), unlit: true));
        }
        var primitives = Enumerable.Range(0, materials.Count).Select(Triangle).ToArray();
        var meshes = crossNode
            ? primitives.Select((primitive, index) => new SceneMesh("plane-" + index, [primitive])).ToArray()
            : [new SceneMesh("same-node-planes", primitives)];
        var nodes = Enumerable.Range(0, meshes.Length)
            .Select(index => new SceneNode("original-node-" + index, Matrix4x4.Identity, meshIndex: index)).ToArray();
        Document = new ModelDocument("native-view-depth-probe", id,
            [new SceneDefinition("planes", Enumerable.Range(0, nodes.Length))], nodes, meshes, materials,
            sourceIdentity: id);
    }

    /// <summary>Stable case and evidence identity.</summary>
    internal string Id { get; }
    /// <summary>Exact original geometry and material declarations transferred through native preparation.</summary>
    internal ModelDocument Document { get; }
    /// <summary>Explicit camera and unlit black-background profile.</summary>
    internal NativeSceneAppearance Appearance { get; }
    /// <summary>Whether each plane retains a separate original occurrence.</summary>
    internal bool CrossNode { get; }
    /// <summary>Whether the unadjusted blue foreground plane is present.</summary>
    internal bool Foreground { get; }
    /// <summary>Required actual sample count, with no fallback counted as four-sample evidence.</summary>
    internal uint Samples { get; }
    /// <summary>Whether two of the four standard samples must see each side of a center-pixel depth crossing.</summary>
    internal bool Crossing { get; }
    /// <summary>Interior pixel requests away from triangle and inter-plane crossing edges.</summary>
    internal IReadOnlyList<Vector2> Locations
    {
        get
        {
            if (Crossing)
            {
                return CrossingSides;
            }
            return _redSlope == 0 ? Center : SlopedLocations;
        }
    }

    /// <summary>Creates ten bounded cases without deriving expected color winners from rendered data.</summary>
    /// <returns>Near/mid/far perspective, orthographic, foreground and one/four-sample sloped fixtures.</returns>
    internal static SceneViewDepthOffsetProbeInputs[] Create() =>
    [
        new("view-depth-perspective-near", 2, true, false),
        new("view-depth-perspective-mid", 20, true, false),
        new("view-depth-perspective-far-cross-node", 200, true, true),
        new("view-depth-orthographic", 20, false, false),
        new("view-depth-orthographic-cross-node", 20, false, true),
        new("view-depth-perspective-foreground", 20, true, true, foreground: true),
        new("view-depth-orthographic-foreground", 20, false, true, foreground: true),
        new("view-depth-sloped-1x", 20, true, true, redSlope: .03f),
        new("view-depth-sloped-4x", 20, true, true, samples: 4, redSlope: .03f),
        new("view-depth-crossing-4x", 20, true, true, samples: 4, redSlope: .25f, crossing: true)
    ];

    /// <summary>Returns a literal original draw winner: blue foreground, green left of the slope crossing, otherwise red.</summary>
    /// <param name="locationIndex">Index into the fixed interior requests.</param><returns>Zero-based original instance.</returns>
    internal int Winner(int locationIndex)
    {
        if (Foreground)
        {
            return 2;
        }
        return _redSlope != 0 && locationIndex == 0 ? 1 : 0;
    }

    /// <summary>Solves the authored plane against the actual camera ray without consulting GPU depth or source triangles.</summary>
    /// <param name="camera">The actual native viewport frame.</param><param name="location">Exact physical pixel center.</param>
    /// <param name="instance">Original plane index.</param><returns>The independent posed hit point.</returns>
    internal Vector3 OriginalPoint(CameraFrame camera, Vector2 location, int instance)
    {
        var ray = camera.CreateRay(location);
        var slope = instance == 0 ? _redSlope : 0;
        var distance = (-PlaneDistance(instance) + slope * ray.Origin.X - ray.Origin.Z) /
            ((double)ray.Direction.Z - slope * ray.Direction.X);
        return ray.Origin + (float)distance * ray.Direction;
    }

    /// <summary>Projects the separately authored distance rule analytically using this camera's actual coefficients.</summary>
    /// <param name="camera">The actual native frame.</param><param name="point">Independent original plane hit.</param>
    /// <param name="instance">Original plane index.</param><returns>Expected normalized raster depth.</returns>
    internal double RasterDepth(CameraFrame camera, Vector3 point, int instance)
    {
        var bias = Bias(instance);
        var forwardDistance = -(double)point.Z;
        if (camera.Lens.IsPerspective)
        {
            var adjustedDistance = (1 - bias) * forwardDistance - bias;
            return -camera.Projection.M33 + camera.Projection.M43 / adjustedDistance;
        }
        return camera.Projection.M43 - camera.Projection.M33 * forwardDistance - .05 * bias;
    }

    /// <summary>Distinguishes declared adjustments from an ordinary foreground or crossing control.</summary>
    /// <param name="instance">Original plane identity.</param><returns>True only for a nonidentity authored offset.</returns>
    internal bool UsesOffset(int instance) => Bias(instance) != 0;

    /// <summary>Returns literal adjustment strengths, including the exactly representable crossing control.</summary>
    /// <param name="instance">Original plane identity.</param><returns>The independent source distance-separation constant.</returns>
    private double Bias(int instance)
    {
        if (Crossing)
        {
            return instance == 0 ? .125 : 0;
        }
        return instance switch { 0 => .0014, 1 => .0002, _ => 0 };
    }

    /// <summary>Retains fixed rank separation in source coordinates, including a blue gap much larger than either offset.</summary>
    /// <param name="instance">Original plane index.</param><returns>Plane distance before its optional X slope.</returns>
    private float PlaneDistance(int instance) => instance switch
    {
        0 => _distance,
        1 => Crossing ? 17.375f : _distance - .0005f * (1 + _distance),
        _ => _distance - .01f * (1 + _distance)
    };

    /// <summary>Authors the exact generic affine distance rule and separate normalized orthographic offset.</summary>
    /// <param name="name">Source material identity.</param><param name="color">Literal unlit winner color.</param>
    /// <param name="rank">Authored opaque priority.</param><param name="bias">Small declared rank separation.</param>
    /// <returns>A source-retained opaque material without textures or animation.</returns>
    private static SceneMaterial Material(string name, Vector4 color, int rank, double bias) => new(name, color, unlit: true)
    {
        RenderState = new SceneRenderState(drawOrder: new Slfx77.Multitool.Core.Models.SceneDrawOrder(rank),
            viewDepthOffset: bias == 0 ? null : new SceneViewDepthOffset(1 - bias, -bias, -.05 * bias))
    };

    /// <summary>Authors one camera-facing triangle with all query locations strictly inside its boundary.</summary>
    /// <param name="instance">Original plane, material and primitive identity.</param><returns>One original source triangle.</returns>
    private ScenePrimitive Triangle(int instance)
    {
        var extent = .75f * _distance;
        var distance = PlaneDistance(instance);
        var slope = instance == 0 ? _redSlope : 0;
        var normal = Vector3.Normalize(new Vector3(-slope, 0, 1));
        return new ScenePrimitive("plane-" + instance,
        [
            new(new Vector3(-extent, -extent, -distance - slope * extent), normal, Vector4.One, Vector2.Zero),
            new(new Vector3(extent, -extent, -distance + slope * extent), normal, Vector4.One, Vector2.UnitX),
            new(new Vector3(0, extent, -distance), normal, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], instance);
    }
}
