// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains the Media interval API while sharing every outward arithmetic operation with Core.</summary>
internal readonly struct ModelGltfQuaternionInterval
{
    private readonly SceneClockInterval _core;

    /// <summary>Wraps an already enclosed shared interval.</summary>
    private ModelGltfQuaternionInterval(SceneClockInterval core) => _core = core;
    /// <summary>The inclusive lower endpoint.</summary>
    internal double Low => _core.Low;
    /// <summary>The inclusive upper endpoint.</summary>
    internal double High => _core.High;
    /// <summary>Represents an exact binary64 constant.</summary>
    internal static ModelGltfQuaternionInterval Exact(double value) => new(SceneClockInterval.Exact(value));
    /// <summary>Includes the supplied extraction error using the shared outward enclosure.</summary>
    internal static ModelGltfQuaternionInterval Around(double center, double error) => new(SceneClockInterval.Around(center, error));
    /// <summary>Selects the unchanged deterministic center of the interval.</summary>
    internal double Center() => _core.Center();
    /// <summary>Bounds absolute magnitude, including intervals containing zero.</summary>
    internal double Magnitude() => _core.Magnitude();
    /// <summary>Encloses a sum through the shared outward operation.</summary>
    public static ModelGltfQuaternionInterval operator +(ModelGltfQuaternionInterval a, ModelGltfQuaternionInterval b) => new(a._core + b._core);
    /// <summary>Encloses a difference through the shared outward operation.</summary>
    public static ModelGltfQuaternionInterval operator -(ModelGltfQuaternionInterval a, ModelGltfQuaternionInterval b) => new(a._core - b._core);
    /// <summary>Encloses a product through the shared outward operation.</summary>
    public static ModelGltfQuaternionInterval operator *(ModelGltfQuaternionInterval a, ModelGltfQuaternionInterval b) => new(a._core * b._core);
    /// <summary>Encloses division by an interval proved strictly positive.</summary>
    public static ModelGltfQuaternionInterval operator /(ModelGltfQuaternionInterval a, ModelGltfQuaternionInterval b) => new(a._core / b._core);
    /// <summary>Encloses the square without assuming two independent operands.</summary>
    internal ModelGltfQuaternionInterval Square() => new(_core.Square());
    /// <summary>Encloses the nonnegative square root with the shared outward arithmetic.</summary>
    internal ModelGltfQuaternionInterval Sqrt() => new(_core.Sqrt());
}
