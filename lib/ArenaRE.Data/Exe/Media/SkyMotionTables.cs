namespace ArenaRE;

/// <summary>Sky projection, weather speed, lightning flash, and view-shake tables unpacked from the Arena executable.</summary>
public readonly record struct SkyMotionTables(
    short[] HurtShakeHeavy,
    short[] HurtShakeLight,
    byte[] LightningFlashColors,
    uint AreaStarSeed,
    Vec2u16 ProjScale,
    ushort MoonLatitudeOffset,
    Vec3u16 RainSpeeds,
    Vec3u16 SnowSpeeds);
