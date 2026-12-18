namespace ArenaRE;

/// <summary>Scrollable list payload for <see cref="ShopOverlayKind.List"/>.</summary>
/// <param name="Title">Optional list heading.</param>
/// <param name="Kind">Classic <see cref="ArenaListKind"/> skin.</param>
/// <param name="Items">Items rendered in the list window.</param>
/// <param name="Scroll">Top scroll offset.</param>
/// <param name="Selected">Highlighted item index.</param>
public readonly record struct ShopListView(
    string? Title,
    ArenaListKind Kind,
    IReadOnlyList<string>? Items,
    int Scroll,
    int Selected);
