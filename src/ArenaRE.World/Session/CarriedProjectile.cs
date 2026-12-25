namespace ArenaRE;

/// <summary>Snapshot of an active in-flight projectile retained across a classic building exit transition.</summary>
public readonly record struct CarriedProjectile(
    int Slot,
    Vec3i Position,
    Vec3i Velocity,
    int Heading,
    int FlatIndex,
    ushort EntFlags,
    CarriedProjectileFlight Flight,
    CarriedProjectileCast Cast);
