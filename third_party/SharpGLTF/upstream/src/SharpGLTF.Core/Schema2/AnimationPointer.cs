using System;
using System.Globalization;

namespace SharpGLTF.Schema2;

/// <summary>
///     Extends <see cref="AnimationChannelTarget" /> with extra targets
/// </summary>
/// <remarks>
///     <see href="https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_animation_pointer">
///         KHR_animation_pointer
///         specification
///     </see>
/// </remarks>
internal sealed partial class AnimationPointer
{
    #region properties

    public string Pointer
    {
        get => _pointer;
        set => _pointer = value;
    }

    #endregion

    #region lifecycle

    public AnimationPointer(AnimationChannelTarget parent)
    {
        _LogicalParent = parent;
    }

    private AnimationChannelTarget _LogicalParent;

    #endregion

    #region API

    /// <summary>
    ///     Parses the pointer path to see if it can be converted to a standard nodeIndex-PropertyPath path.
    /// </summary>
    /// <param name="pointerPath">The path to try parse.</param>
    /// <param name="nodeIndex">the logical index of the node.</param>
    /// <param name="property">the transformation property.</param>
    /// <returns>true if the parsing succeeded.</returns>
    public static bool TryParseNodeTransform(string pointerPath, out int nodeIndex, out PropertyPath property)
    {
        property = PropertyPath.pointer;

        if (!TryParseNodeIndex(pointerPath, out nodeIndex)) return false;

        pointerPath = pointerPath.Substring(7);
        var next = pointerPath.IndexOf('/', StringComparison.Ordinal);
        if (next < 0) return false;

        var tail = pointerPath.Substring(next + 1);
        switch (tail)
        {
            case "scale":
                property = PropertyPath.scale;
                return true;
            case "rotation":
                property = PropertyPath.rotation;
                return true;
            case "translation":
                property = PropertyPath.translation;
                return true;
            case "weights":
                property = PropertyPath.weights;
                return true;
        }

        return false;
    }

    public static bool TryParseNodeIndex(string pointerPath, out int nodeIndex)
    {
        nodeIndex = -1;

        if (pointerPath == null || !pointerPath.StartsWith("/nodes/")) return false;

        pointerPath = pointerPath.Substring(7);
        var next = pointerPath.IndexOf('/', StringComparison.Ordinal);
        if (next < 0) next = pointerPath.Length;

        return int.TryParse(pointerPath.Substring(0, next), NumberStyles.Integer, CultureInfo.InvariantCulture,
            out nodeIndex);
    }

    #endregion
}
