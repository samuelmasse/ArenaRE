namespace ArenaRE;

/// <summary>Validated destination parameters supplied to <see cref="WorldTravelExecutor"/>.</summary>
/// <param name="DestProvince">0..8 destination province index.</param>
/// <param name="DestLocationIdx">0..47 destination slot index inside the province.</param>
/// <param name="DestKind">Canonical location kind (city, town, village, or dungeon).</param>
/// <param name="DestName">Resolved display name of the destination.</param>
/// <param name="DestLocalPos">Province-local map pixel coordinates.</param>
/// <param name="HereClicked">Whether the player clicked the current settlement from surrounding wilderness.</param>
/// <param name="DestinationClimate">Resolved destination terrain climate class.</param>
public readonly record struct TravelDestinationRequest(
    int DestProvince,
    int DestLocationIdx,
    int DestKind,
    string DestName,
    Vec2i DestLocalPos,
    bool HereClicked,
    byte DestinationClimate);
