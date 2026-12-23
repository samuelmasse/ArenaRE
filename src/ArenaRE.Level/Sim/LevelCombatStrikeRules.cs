namespace ArenaRE;

/// <summary>Pure weapon eligibility, artifact vampiric heal, door corpse nudge, and actor effect cleanup rules.</summary>
public static class LevelCombatStrikeRules
{
    /// <summary>Returns whether <paramref name="equippedWeapon"/> can harm <paramref name="target"/> by material rules.</summary>
    public static bool CanPlayerWeaponHurtTarget(
        InventoryItem equippedWeapon, EntMutIdx target, bool isCreature, byte[] materialNeededTable)
    {
        var golemCheck = LevelCombatMath.CheckGolemMaterial(target.CreatureTypeId, isCreature, equippedWeapon);

        if (golemCheck.CanHurt)
            return true;

        if (golemCheck.Detail != -1)
            return false;

        var highCheck = LevelCombatMath.CheckHighCreatureMaterial(
            target.CreatureTypeId, isCreature, equippedWeapon, materialNeededTable);
        return highCheck.CanHurt || highCheck.Detail == -1;
    }

    /// <summary>Applies Ebony Blade vampiric HP restoration on player melee or ranged hits.</summary>
    public static void ApplyVampiricHeal(ReadOnlySpan<InventoryItem> inventory, PlayerVitals vitals, ushort damage)
    {
        if (LevelCombatInventoryRules.FindEquippedRawType(inventory, LevelCombatRules.ArtifactEbonyBlade) < 0)
            return;

        var heal = (short)damage >> 1;
        vitals.Hp = Math.Min(vitals.MaxHp, vitals.Hp + heal);
    }

    /// <summary>Computes the shifted position to move a fallen corpse off a door tile.</summary>
    public static Vec3i ComputeDoorShiftedCorpsePosition(Vec3i pos, bool hasNorthWall)
    {
        if (hasNorthWall)
        {
            var x = pos.X;
            var shiftedX = (x & 0x7F) >= 0x40 ? (x & ~0x7F) + 0xC0 : (x & ~0x7F) - 0x40;
            return new(shiftedX, pos.Y, pos.Z);
        }

        var y = pos.Y;
        var shiftedY = (y & 0x7F) >= 0x40 ? (y & ~0x7F) + 0xC0 : (y & ~0x7F) - 0x40;
        return new(pos.X, shiftedY, pos.Z);
    }

    /// <summary>Clears any active player effect slots targeting <paramref name="actor"/> and marks HUD portrait dirty.</summary>
    public static void ClearPlayerEffectSlotsForActor(ActiveEffectSlot[] activeSlots, PlayerHudAndDrinkState hud, EntMutIdx actor)
    {
        ushort recordId;

        if (actor.HasActorSlot && actor.ActorSlot >= LevelAiRules.MaxTownsfolkSlots)
            recordId = (ushort)((actor.ActorSlot - LevelAiRules.MaxTownsfolkSlots) * 0x041E);
        else if (actor.HasActorMagic)
            recordId = actor.ActorMagic.Profile.RecordId;
        else return;

        for (var i = 0; i < activeSlots.Length; i++)
        {
            var slot = activeSlots[i];

            if (slot.Identity.IsActive
                && slot.Target.Offset == recordId
                && slot.Target.Segment == LevelMagicConstants.CreatureTargetSegment)
            {
                slot.Clear();
                hud.HudPortraitDirty = true;
            }
        }
    }

    /// <summary>Clears active effect slots, magic status flags, and affliction Ent flags on <paramref name="target"/>.</summary>
    public static void ClearAllEffectsOnTarget(ActiveEffectSlot[] activeSlots, PlayerHudAndDrinkState hud, EntMutIdx target)
    {
        ClearPlayerEffectSlotsForActor(activeSlots, hud, target);

        if (target.HasActorMagic)
            target.ActorMagic.StatusFlags = (ushort)(target.ActorMagic.StatusFlags & 0xFF00);

        target.Flags &= ~(LevelEntFlags.Paralyzed | LevelEntFlags.Silenced | LevelEntFlags.Invisible);
    }

    /// <summary>Creates the base <see cref="TextExpansionContext"/> for formatting a quest target surrender banner.</summary>
    public static TextExpansionContext BuildSurrenderContext(bool isFemale, uint rulerSeed, uint totalMinutes)
    {
        var ctx = new TextExpansionContext();
        ctx.Npc.SubjectGender = isFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.World.CityRulerSeed = rulerSeed;
        ctx.World.ClockTotalMinutes = totalMinutes;
        return ctx;
    }
}
