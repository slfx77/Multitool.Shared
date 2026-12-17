using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Fixed-size bounds accumulation shared by selection outlines and the existing triangle query scan.</summary>
internal struct SceneSelectionBoundsAccumulator
{
    private readonly Matrix4x4 _inverseNode;
    private readonly Matrix4x4 _transform;
    private readonly Matrix4x4 _correction;
    private readonly bool _initialized;
    private bool _oriented;
    private bool _hasPoints;
    private Vector3 _localMinimum;
    private Vector3 _localMaximum;
    private Vector3 _worldMinimum;
    private Vector3 _worldMaximum;

    /// <summary>Prepares an exact source-node basis and its post-camera transform without copying vertices.</summary>
    /// <param name="nodeWorld">The sampled source-node world matrix, before camera presentation.</param>
    /// <param name="correction">The shared presentation correction, or identity for ordinary geometry.</param>
    /// <exception cref="ArgumentException">Either supplied matrix is nonfinite or nonaffine.</exception>
    internal SceneSelectionBoundsAccumulator(Matrix4x4 nodeWorld, Matrix4x4 correction)
    {
        if (!SceneAffineTransform.IsFiniteAffine(nodeWorld))
        {
            throw new ArgumentException("The source-node matrix must be finite affine.", nameof(nodeWorld));
        }

        if (!SceneAffineTransform.IsFiniteAffine(correction))
        {
            throw new ArgumentException("The presentation correction must be finite affine.", nameof(correction));
        }

        _correction = correction;
        _transform = nodeWorld * correction;
        _oriented = SceneAffineTransform.TryInvert(nodeWorld, out _inverseNode) &&
                    SceneAffineTransform.TryInvert(_transform, out _);
        _localMinimum = _worldMinimum = new Vector3(float.PositiveInfinity);
        _localMaximum = _worldMaximum = new Vector3(float.NegativeInfinity);
        _hasPoints = false;
        _initialized = true;
    }

    /// <summary>Includes one referenced posed-world point, retaining both oriented and actual world fallback bounds.</summary>
    /// <param name="posedWorldPosition">An existing pose-buffer position before the camera correction.</param>
    /// <exception cref="InvalidOperationException">This accumulator was not initialized with a source basis.</exception>
    /// <exception cref="ArithmeticException">Source or presented geometry contains a nonfinite coordinate.</exception>
    internal void Add(Vector3 posedWorldPosition)
    {
        if (!_initialized)
        {
            throw new InvalidOperationException("Selection bounds accumulation requires an initialized source basis.");
        }

        if (!SceneSelectionBounds.IsFinite(posedWorldPosition))
        {
            throw new ArithmeticException("Selection geometry contains a nonfinite source point.");
        }

        var world = _correction == Matrix4x4.Identity
            ? posedWorldPosition
            : Vector3.Transform(posedWorldPosition, _correction);
        if (!SceneSelectionBounds.IsFinite(world))
        {
            throw new ArithmeticException("Selection geometry contains a nonfinite presented point.");
        }

        _worldMinimum = Vector3.Min(_worldMinimum, world);
        _worldMaximum = Vector3.Max(_worldMaximum, world);
        if (_oriented)
        {
            var local = Vector3.Transform(posedWorldPosition, _inverseNode);
            if (!SceneSelectionBounds.IsFinite(local))
            {
                _oriented = false;
            }
            else
            {
                _localMinimum = Vector3.Min(_localMinimum, local);
                _localMaximum = Vector3.Max(_localMaximum, local);
            }
        }

        _hasPoints = true;
    }

    /// <summary>
    ///     Creates an immutable box, falling back only when actual local reconstruction or its corners are
    ///     unrepresentable.
    /// </summary>
    /// <param name="bounds">The owned box, or null when no indexed point was supplied.</param>
    /// <returns>Whether real source geometry produced bounds.</returns>
    internal readonly bool TryBuild([NotNullWhen(true)] out SceneSelectionBounds? bounds)
    {
        bounds = null;
        if (!_hasPoints)
        {
            return false;
        }

        var oriented = _oriented &&
                       SceneSelectionGeometry.CanTransformCorners(_localMinimum, _localMaximum, _transform);
        bounds = oriented
            ? new SceneSelectionBounds(new Bounds3(_localMinimum, _localMaximum), _transform, false)
            : new SceneSelectionBounds(new Bounds3(_worldMinimum, _worldMaximum), Matrix4x4.Identity, true);
        return true;
    }
}
