namespace ArenaRE;

/// <summary>Shop popup menu title and entry labels unpacked from the executable.</summary>
public readonly record struct ShopMenuOptions(
    string Title,
    string[] Entries);
