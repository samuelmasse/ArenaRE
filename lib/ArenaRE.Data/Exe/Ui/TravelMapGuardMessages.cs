namespace ArenaRE;

/// <summary>Travel guard refusals, search prompt, and settlement kind labels unpacked from the executable.</summary>
public readonly record struct TravelMapGuardMessages(
    string CannotTravelHere,
    string EnemiesNear,
    string CannotTravelBoat,
    string SearchPrompt,
    string UnwellPrompt,
    string ImperialCityPhrase,
    string[] PlaceKindNames);
