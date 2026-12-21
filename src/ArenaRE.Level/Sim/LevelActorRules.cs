namespace ArenaRE;

/// <summary>Pure ECS queries over humanoid and actor Ent components shared across combat, magic, and AI.</summary>
public static class LevelActorRules
{
    /// <summary>Resolves humanoid defender Agility modifier and per-location armor rating directly from ECS components.</summary>
    public static bool TryResolveHumanoidDefense(
        EntMutIdx ent,
        int hitLocation,
        byte[][] shieldCoverageMasks,
        out int agilityMod,
        out int armorAt)
    {
        if (ent.IsAlive && ent.HasActorAttributes && (ent.Flags & LevelEntFlags.Humanoid) != 0)
        {
            var attrs = ent.ActorAttributes;
            var equip = ent.ActorEquipment;
            var combatAgi = attrs.CombatAgility != 0 ? attrs.CombatAgility : attrs.Agility;
            agilityMod = (combatAgi > 0 ? combatAgi : 128) - 128;
            var pieceRating = (uint)hitLocation < 7u && (equip.ArmorPieceMask & (1 << hitLocation)) != 0
                ? equip.ArmorPieceRating
                : 0;
            var shieldRating = equip.ShieldType is >= 7 and <= 10
                && LevelCombatInventoryRules.IsShieldCoveringLocation(equip.ShieldType, hitLocation, shieldCoverageMasks)
                ? equip.ShieldRating
                : 0;
            armorAt = pieceRating + shieldRating;
            return true;
        }

        agilityMod = 0;
        armorAt = 0;
        return false;
    }

    /// <summary>Returns rolled humanoid attributes, class byte, and race index directly from ECS components.</summary>
    public static bool TryGetHumanoidMagicStats(
        EntMutIdx ent, out byte[] attrs256, out byte classByte, out byte raceIndex)
    {
        if (ent.IsAlive && ent.HasActorAttributes && (ent.Flags & LevelEntFlags.Humanoid) != 0)
        {
            var attrs = ent.ActorAttributes;
            attrs256 =
            [
                attrs.Strength > 0 ? attrs.Strength : (byte)128,
                attrs.Intel > 0 ? attrs.Intel : (byte)128,
                attrs.Willpower > 0 ? attrs.Willpower : (byte)128,
                attrs.Agility > 0 ? attrs.Agility : (byte)128,
                attrs.Speed > 0 ? attrs.Speed : (byte)128,
                128,
                128,
                128,
            ];
            classByte = (byte)ent.NpcClassId;
            raceIndex = ent.ActorIdentity.RaceIndex;
            return true;
        }

        attrs256 = [];
        classByte = 0;
        raceIndex = 0;
        return false;
    }

    /// <summary>Returns the runtime race index (0..7) for humanoid actor <paramref name="ent"/>.</summary>
    public static byte GetActorRaceIndex(EntMutIdx ent) =>
        ent.IsAlive && ent.HasActorIdentity ? ent.ActorIdentity.RaceIndex : (byte)0;

    /// <summary>Reads the current AI attack, sight, and death-sound flags for <paramref name="ent"/>.</summary>
    public static (bool IsAttacking, bool SeesPlayer, bool DeathSoundPlayed) GetActorCombatFlags(EntMutIdx ent)
    {
        if (!ent.IsAlive || !ent.HasActorFlags)
            return (false, false, false);

        var flags = ent.ActorFlags;
        return (
            (flags & ActorBehaviorFlags.IsAttacking) != 0,
            (flags & ActorBehaviorFlags.SeesPlayer) != 0,
            (flags & ActorBehaviorFlags.DeathSoundPlayed) != 0);
    }

    /// <summary>Reads the original wall-plane flat source byte and tile key for <paramref name="ent"/>.</summary>
    public static (byte FlatSourceByte, int FlatSourceTileKey) GetActorFlatSource(EntMutIdx ent) =>
        ent.IsAlive && ent.HasActorSpawnOrigin
            ? (ent.ActorSpawnOrigin.FlatSourceByte, ent.ActorSpawnOrigin.FlatSourceTileKey)
            : ((byte)0, 0);
}
