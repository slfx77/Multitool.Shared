// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One placement of a touched primitive in one recorded frame: what a corner source evaluates and writes.</summary>
/// <remarks>
///     <para>
///         Borrowed for one synchronous <see cref="INativeScenePs1CornerSource.Write" /> call on the route's host
///         thread: <see cref="Corners" /> is the route's scratch and <see cref="Pose" /> the host's published pose, and
///         neither may be retained. The values describe the draw exactly as the route records it:
///         <see cref="ViewProjection" /> is the draw's world-to-clip transform (Shared's sky projection for a sky node)
///         and <see cref="World" /> is the placing node's posed world matrix.
///     </para>
///     <para>
///         <see cref="World" /> times <see cref="ViewProjection" /> places the primitive's authored corners for a rigid
///         placement only. A skinned or morphed placement takes its posed data from <see cref="Pose" />:
///         <see cref="ScenePoseWorkspace.GetWorldPositions" /> of <see cref="InstanceIndex" /> gives the posed world
///         positions Shared draws for a channel the source does not replace;
///         <see cref="ScenePoseWorkspace.Instances" /> at <see cref="InstanceIndex" /> gives the
///         <see cref="ScenePoseInstance.SkinIndex" /> whose palette <see cref="ScenePoseWorkspace.GetSkinMatrices" />
///         returns; <see cref="ScenePoseWorkspace.GetMorphWeights" /> of <see cref="NodeIndex" /> gives the morph
///         weights; and <see cref="ScenePoseWorkspace.ClipIndex" /> with
///         <see cref="ScenePoseWorkspace.SampleTimeSeconds" /> names the drawn clip and its sampled time. The pose
///         holds no posed normals: a source that lights them derives them from the primitive's normals, the palette and
///         the morph weights itself.
///     </para>
/// </remarks>
public readonly ref struct ScenePs1CornerFrame
{
    /// <summary>Describes one placement.</summary>
    /// <param name="document">The route's document.</param>
    /// <param name="placement">The draw's placement, pose and view.</param>
    /// <param name="channels">The target's replaced channels.</param>
    /// <param name="corners">One cleared corner per vertex of the primitive.</param>
    internal ScenePs1CornerFrame(ModelDocument document, in ScenePs1CornerPlacement placement,
        ScenePs1CornerChannels channels, Span<ScenePs1Corner> corners)
    {
        Document = document;
        InstanceIndex = placement.InstanceIndex;
        NodeIndex = placement.NodeIndex;
        MeshIndex = placement.MeshIndex;
        PrimitiveIndex = placement.PrimitiveIndex;
        Pose = placement.Pose;
        PresentationTimeSeconds = placement.PresentationTimeSeconds;
        World = placement.World;
        ViewProjection = placement.ViewProjection;
        IsPerspective = placement.IsPerspective;
        ViewDirection = placement.ViewDirection;
        Framing = placement.Framing;
        Channels = channels;
        Corners = corners;
    }

    /// <summary>Gets the route's document.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the pose instance's ordinal: inspection reports it, and it indexes the pose's instances.</summary>
    public int InstanceIndex { get; }

    /// <summary>Gets the placing node.</summary>
    public int NodeIndex { get; }

    /// <summary>Gets the primitive's mesh.</summary>
    public int MeshIndex { get; }

    /// <summary>Gets the primitive's ordinal in its mesh.</summary>
    public int PrimitiveIndex { get; }

    /// <summary>Gets the touched primitive.</summary>
    public ScenePrimitive Primitive => Document.Meshes[MeshIndex].Primitives[PrimitiveIndex];

    /// <summary>Gets the channels the target replaces; the source writes these of every corner.</summary>
    public ScenePs1CornerChannels Channels { get; }

    /// <summary>
    ///     Gets the host's published pose the draw is recorded from, borrowed: valid only during
    ///     <see cref="INativeScenePs1CornerSource.Write" />; neither it nor the memory it returns may be kept.
    /// </summary>
    public ScenePoseWorkspace Pose { get; }

    /// <summary>
    ///     Gets the presentation clock in seconds, which keeps running across clip loops (Shared's
    ///     <see cref="ScenePoseWorkspace.PresentationTimeSeconds" />).
    /// </summary>
    public double PresentationTimeSeconds { get; }

    /// <summary>Gets the placing node's posed row-vector world matrix.</summary>
    public Matrix4x4 World { get; }

    /// <summary>Gets the draw's row-vector world-to-clip matrix, presentation correction included.</summary>
    public Matrix4x4 ViewProjection { get; }

    /// <summary>Gets whether the frame camera uses a perspective lens.</summary>
    public bool IsPerspective { get; }

    /// <summary>Gets the corrected eye (W one, perspective) or direction toward the eye (W zero).</summary>
    public Vector4 ViewDirection { get; }

    /// <summary>Gets the content rectangle in the visible surface's pixels.</summary>
    public SceneViewportFraming Framing { get; }

    /// <summary>Gets one corner per vertex of the primitive, in vertex order, cleared before the call.</summary>
    public Span<ScenePs1Corner> Corners { get; }
}
