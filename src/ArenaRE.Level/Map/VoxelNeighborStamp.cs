namespace ArenaRE;

/// <summary>Sub-tile collision neighbor offset, shift, and default fill byte used when stamping 16x16 masks.</summary>
public readonly record struct VoxelNeighborStamp(int Dx, int Dy, int ColShift, int RowShift, byte DefaultFill);
