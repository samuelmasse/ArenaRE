namespace ArenaRE;

/// <summary>Records one solid MAP1 wall cell whose horizontal top cap was drawn on the current Classic frame.</summary>
public readonly record struct ClassicSolidCapRecord(int CellIndex, int TextureId);
