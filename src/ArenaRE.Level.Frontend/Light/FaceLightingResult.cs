namespace ArenaRE;

/// <summary>Endpoint shade rows, signed delta, and dark-cull flag for a wall face.</summary>
public readonly record struct FaceLightingResult(int StartRow, int EndRow, int DeltaRow, bool Aborted);
