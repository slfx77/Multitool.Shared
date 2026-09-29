using System.Collections.Generic;
using SharpGLTF.Animations;

namespace SharpGLTF.Schema2;

/// <summary>
///     Represents an interface to a curve made of time-value points.
/// </summary>
/// <typeparam name="T">The curve point value type.</typeparam>
public interface IAnimationSampler<T>
{
    /// <summary>
    ///     Gets a value indicating the interpolation being used.
    ///     If the value is <see cref="AnimationInterpolationMode.STEP" /> or <see cref="AnimationInterpolationMode.LINEAR" />,
    ///     <see cref="GetLinearKeys" /> should be used.
    ///     If the value is <see cref="AnimationInterpolationMode.CUBICSPLINE" />, <see cref="GetCubicKeys" /> should be used.
    /// </summary>
    AnimationInterpolationMode InterpolationMode { get; }

    /// <summary>
    ///     Gets the linear animation entries for <see cref="AnimationInterpolationMode.STEP" /> and
    ///     <see cref="AnimationInterpolationMode.LINEAR" /> modes.
    /// </summary>
    /// <returns>A sequence of Time-Value keys.</returns>
    IEnumerable<(float Key, T Value)> GetLinearKeys();

    /// <summary>
    ///     Gets the cubic animation entries fot <see cref="AnimationInterpolationMode.CUBICSPLINE" /> mode.
    /// </summary>
    /// <returns>A sequence of Time-(TangentIn,Value,TangentOut) keys.</returns>
    IEnumerable<(float Key, (T TangentIn, T Value, T TangentOut) Value)> GetCubicKeys();

    /// <summary>
    ///     Creates an interpolation sampler that can be used to query the value of the curve at any time.
    /// </summary>
    /// <param name="isolateMemory">
    ///     If true, this call will do an internal copy of the curve data,
    ///     so it will not reference the source date in the original document.
    /// </param>
    /// <returns>An object that can be used to sample the curve at any time.</returns>
    /// <remarks>
    ///     When <paramref name="isolateMemory" /> is true, it also arranges the data so it's much
    ///     faster to query.
    /// </remarks>
    ICurveSampler<T> CreateCurveSampler(bool isolateMemory = false);
}
