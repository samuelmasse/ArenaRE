namespace ArenaRE;

/// <summary>Records one Classic wall face that consumed a leaked pending temp-wall flat shade override.</summary>
public readonly record struct TempWallShadeLeak(int CellIndex, int SideDir, byte ShadeStep);
