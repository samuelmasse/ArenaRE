namespace ArenaRE;

/// <summary>Parsed multi-column row values for a Modern Shop catalog or service menu entry.</summary>
public readonly record struct ModernShopRow(string Name, string Spec1, string Spec2, string Price);
