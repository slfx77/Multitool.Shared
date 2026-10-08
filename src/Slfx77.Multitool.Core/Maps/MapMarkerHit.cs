// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>One marker found by <see cref="MapMarkerHitTest" />, with the layer it came from and how it was hit.</summary>
/// <param name="Marker">The marker, copied from the layer or its source.</param>
/// <param name="LayerId">The identity of the layer holding the marker.</param>
/// <param name="LayerIndex">The layer's index in the document.</param>
/// <param name="Distance">The distance in map units from the query point to the marker position.</param>
/// <param name="IsFootprintHit">True when the point lay inside the padded footprint rather than within a radius.</param>
public readonly record struct MapMarkerHit(
    MapMarker Marker,
    string LayerId,
    int LayerIndex,
    double Distance,
    bool IsFootprintHit);
