namespace ArenaRE;

/// <summary>Overland fast-travel route calculation result across Tamriel terrain and weather zones.</summary>
/// <param name="Days">Clamped overland journey duration in days (1..2000).</param>
/// <param name="DistanceKm">Octagonal overland distance in kilometers.</param>
/// <param name="Heading">0..511 compass heading from origin to destination.</param>
/// <param name="TravelMinutes">Total estimated travel time in Tamriel minutes.</param>
/// <param name="SampledPixels">Number of <c>TERRAIN.IMG</c> Bresenham line pixels sampled.</param>
/// <param name="DestinationClimate">Resolved destination climate class (0..6).</param>
public readonly record struct TravelRouteResult(
    ushort Days,
    ushort DistanceKm,
    ushort Heading,
    uint TravelMinutes,
    int SampledPixels,
    byte DestinationClimate);
