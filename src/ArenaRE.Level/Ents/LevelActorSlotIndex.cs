namespace ArenaRE;

/// <summary>Maintained ECS index mapping the 23 fixed actor simulation slots (0..14 townsfolk, 15..22 creatures) to live Ents.</summary>
[Level]
public class LevelActorSlotIndex
{
    public const int TownsfolkSlotCount = 15;
    public const int CreatureSlotCount = 8;
    public const int SlotCount = TownsfolkSlotCount + CreatureSlotCount;

    private readonly EntMutIdx[] slots = new EntMutIdx[SlotCount];

    /// <summary>Gets all 23 fixed actor slots.</summary>
    public ReadOnlySpan<EntMutIdx> Slots => slots;

    /// <summary>Gets the actor Ent currently occupying <paramref name="slot"/>, or <c>default</c> when unoccupied.</summary>
    public EntMutIdx this[int slot] => (uint)slot < SlotCount ? slots[slot] : default;

    /// <summary>Looks up the live actor Ent assigned to <paramref name="slot"/>.</summary>
    public bool TryGet(int slot, out EntMutIdx ent)
    {
        if ((uint)slot < SlotCount && slots[slot].IsAlive)
        {
            ent = slots[slot];
            return true;
        }

        ent = default;
        return false;
    }

    /// <summary>Finds the lowest unoccupied slot in [<paramref name="start"/>, <paramref name="endExclusive"/>).</summary>
    public bool TryFindFirstFree(int start, int endExclusive, out int slot)
    {
        var lo = Math.Clamp(start, 0, SlotCount);
        var hi = Math.Clamp(endExclusive, lo, SlotCount);

        for (var i = lo; i < hi; i++)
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

    /// <summary>Synchronizes slot membership when an actor's <c>ActorSlot</c> component changes.</summary>
    public void Update(EntMutIdx ent, in EntChange<int> change)
    {
        if (change.WasPresent && (uint)change.Before < SlotCount && slots[change.Before] == ent)
            slots[change.Before] = default;

        if (change.IsPresent && (uint)change.After < SlotCount)
            slots[change.After] = ent;
    }

    /// <summary>Removes an actor Ent from its assigned slot on clear or disposal.</summary>
    public void Remove(EntMutIdx ent)
    {
        if (ent.HasActorSlot && (uint)ent.ActorSlot < SlotCount && slots[ent.ActorSlot] == ent)
            slots[ent.ActorSlot] = default;
    }
}
