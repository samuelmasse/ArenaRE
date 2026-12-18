namespace ArenaRE;

/// <summary>Scans actors within the player's melee arc and falls back to bashing walls or doors when no target is struck.</summary>
[Level]
public class LevelCombatSwingScanner(
    LevelPlayerMotor motor,
    LevelActorBag actors,
    LevelActorSlotIndex actorSlots,
    LevelCombatDamageRoller roller,
    LevelCombatStrikeService strike,
    LevelCombatBashService bash)
{
    /// <summary>Refreshes and returns the player's cached 0..9 weapon animation class.</summary>
    public byte UpdateWeaponClass() => roller.UpdateWeaponClass();

    /// <summary>Scans unslotted actors then fixed actor slots inside melee range and half-arc, or bashes ahead.</summary>
    public void ResolveMeleeHits()
    {
        if (motor.Position.Z <= 0)
            return;

        var ents = actors.Ents;
        var hitAny = false;
        var camPos = motor.CameraPosition;
        var pHeading = (ushort)(motor.Heading & 0x1FF);
        Span<EntMutIdx> ordered = ents.Length <= 64 ? stackalloc EntMutIdx[ents.Length] : new EntMutIdx[ents.Length];
        var orderedCount = CollectOrderedTargets(ents, ordered);

        for (var oi = 0; oi < orderedCount; oi++)
        {
            var ent = ordered[oi];

            if (!IsWithinMeleeArc(ent, camPos, pHeading))
                continue;

            hitAny = true;

            if (ent.Kind == LevelEntKind.Townsfolk)
                strike.StrikePerson(ent, false);
            else strike.ResolvePlayerHitActor(ent, false);
        }

        if (!hitAny)
            bash.BashWallOrDoor();
    }

    private int CollectOrderedTargets(ReadOnlySpan<EntMutIdx> ents, Span<EntMutIdx> ordered)
    {
        var count = 0;

        for (var i = 0; i < ents.Length; i++)
        {
            if (!ents[i].HasActorSlot)
                ordered[count++] = ents[i];
        }

        var slotSpan = actorSlots.Slots;

        for (var slot = 0; slot < slotSpan.Length; slot++)
        {
            if (slotSpan[slot].IsAlive && count < ordered.Length)
                ordered[count++] = slotSpan[slot];
        }

        return count;
    }

    private static bool IsWithinMeleeArc(EntMutIdx ent, Vec3i camPos, ushort pHeading)
    {
        if (!ent.IsAlive || (ent.Flags & (LevelEntFlags.Dead | LevelEntFlags.Surrendered)) != 0)
            return false;

        if (LevelCombatMath.ApproxDistance(camPos.X, camPos.Y, ent.Position.X, ent.Position.Y)
            > LevelCombatRules.MeleeRangeUnits)
        {
            return false;
        }

        var headingTo = LevelCombatMath.ComputeHeading(camPos.X, camPos.Y, ent.Position.X, ent.Position.Y);
        var diff = LevelCombatMath.AbsSigned16((ushort)(headingTo - pHeading));

        if (diff >= 0x0100)
            diff = (ushort)(0x0200u - diff);

        return diff <= LevelCombatRules.MeleeHalfArc;
    }
}
