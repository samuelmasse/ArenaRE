namespace ArenaRE;

/// <summary>Behavioral state bitflags for a live actor Ent in <see cref="LevelEntArena"/>.</summary>
[Flags]
public enum ActorBehaviorFlags : ushort
{
    None = 0,
    IsActiveSlot = 1 << 0,
    HasDrawnWeaponLayer = 1 << 1,
    IsBusy = 1 << 2,
    IsMirror = 1 << 3,
    IsAttacking = 1 << 4,
    SeesPlayer = 1 << 5,
    DeathSoundPlayed = 1 << 6,
    IsFleeing = 1 << 7,
    DroppedWeaponOnSurrender = 1 << 8,
}
