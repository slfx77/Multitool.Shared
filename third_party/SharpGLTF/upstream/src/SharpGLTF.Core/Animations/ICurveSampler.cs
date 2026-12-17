namespace SharpGLTF.Animations;

/// <summary>
///     Defines a curve that can be sampled at any point.
/// </summary>
/// <typeparam name="T">The type of a point in the curve.</typeparam>
public interface ICurveSampler<T>
{
    /// <summary>
    ///     Samples the curve at the given offset.
    /// </summary>
    /// <param name="offset">The curve offset to sample.</param>
    /// <returns>The value of the curve at <paramref name="offset" />.</returns>
    T GetPoint(float offset);
}
