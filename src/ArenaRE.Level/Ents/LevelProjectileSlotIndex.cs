namespace ArenaRE;

/// <summary>Maintained ECS index mapping the 12 fixed projectile simulation slots (0..11) to live projectile Ents.</summary>
[Level]
public class LevelProjectileSlotIndex
{
    public const int SlotCount = 12;

    private readonly EntMutIdx[] slots = new EntMutIdx[SlotCount];

    /// <summary>Gets all 12 fixed projectile slots.</summary>
    public ReadOnlySpan<EntMutIdx> Slots => slots;

    /// <summary>Gets the projectile Ent currently occupying <paramref name="slot"/>, or <c>default</c> when unoccupied.</summary>
    public EntMutIdx this[int slot] => (uint)slot < SlotCount ? slots[slot] : default;

    /// <summary>Finds the lowest unoccupied projectile slot in 0..11.</summary>
    public bool TryFindFirstFree(out int slot)
    {
        for (var i = 0; i < SlotCount; i++)
        {
            if (!slots[i].IsAlive)
            {
                slot = i;
                return true;
            }
        }

        slot = -1;
        return false;
    }

    /// <summary>Synchronizes slot membership when a projectile's <c>ProjectileSlot</c> component changes.</summary>
    public void Update(EntMutIdx ent, in EntChange<int> change)
    {
        if (change.WasPresent && (uint)change.Before < SlotCount && slots[change.Before] == ent)
            slots[change.Before] = default;

        if (change.IsPresent && (uint)change.After < SlotCount)
            slots[change.After] = ent;
    }

    /// <summary>Removes a projectile Ent from its assigned slot on clear or disposal.</summary>
    public void Remove(EntMutIdx ent)
    {
        if (ent.HasProjectileSlot && (uint)ent.ProjectileSlot < SlotCount && slots[ent.ProjectileSlot] == ent)
            slots[ent.ProjectileSlot] = default;
    }
}
