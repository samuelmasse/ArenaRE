namespace ArenaRE;

/// <summary>Raw monster-class equipment restriction lookup tables unpacked from the Arena executable.</summary>
public readonly record struct MonsterEquipRawTable(
    ushort[] WeaponListOffsets,
    ushort[] ShieldListOffsets,
    byte[] MinArmorKinds,
    byte[] DataSegmentBytes);
