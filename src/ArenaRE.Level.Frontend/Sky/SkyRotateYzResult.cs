namespace ArenaRE;

/// <summary>Result of YZ celestial rotation preserving the low product word passed as X by lunar orbit projection.</summary>
/// <param name="LeftoverLowWord">Low 16 bits of <c>signed_mul(2 * posZ, cos(angle))</c>.</param>
/// <param name="RotatedY">Rotated Y coordinate.</param>
/// <param name="RotatedZ">Rotated Z coordinate.</param>
public readonly record struct SkyRotateYzResult(ushort LeftoverLowWord, ushort RotatedY, ushort RotatedZ);
