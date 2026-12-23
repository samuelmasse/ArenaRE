namespace ArenaRE;

/// <summary>Resolves incoming monster and humanoid melee strikes against the player.</summary>
[Level]
public class LevelCombatPlayerDefense(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelSoundQueue sounds,
    LevelCombatEffects effects,
    LevelCombatDamageRoller roller,
    LevelCombatAfflictions afflictions)
{
    /// <summary>Applies an enemy melee strike onto the player with 7-location hit roll, wear, afflictions, and shield.</summary>
    public void ResolveCreatureStrikePlayer(EntMutIdx attacker, in HumanoidStrikeProfile? profile)
    {
        var player = session.Player;

        if (player.IsDead || !attacker.IsAlive || (attacker.Flags & LevelEntFlags.Dead) != 0)
            return;

        session.State.Flags.CharSheetPointsOffered = false;
        var hitLoc = roller.RollHitLocation();
        var isCreature = (attacker.Flags & LevelEntFlags.Humanoid) == 0;
        var attLevel = effects.ResolveActorLevel(attacker, isCreature);
        var attMod = !isCreature && profile.HasValue
            ? profile.Value.AgilityMod
            : effects.ResolveActorAgilityMod(attacker, isCreature);
        var masks = content.Catalog.Tables.Combat.ShieldCoverageMasks;
        var defArmorAt = LevelCombatInventoryRules.ComputePlayerArmorAt(player.Pack.Inventory, hitLoc, masks);

        var hitRoll = roller.RollToHit(
            attLevel,
            player.Identity.Level,
            50,
            player.Vitals.Derived.Combat.LuckMod,
            attMod,
            player.Vitals.Derived.Combat.DefenceMod,
            defArmorAt,
            isCreature,
            isCreature ? 0 : profile?.RaceIndex ?? 0,
            false,
            player.Identity.ClassByte,
            hitLoc);

        if (!hitRoll.Hit)
        {
            afflictions.UpdatePlayerLowHpFlag();
            return;
        }

        ApplyEnemyStrikeHit(attacker, hitLoc, isCreature, profile);
    }

    private void ApplyEnemyStrikeHit(
        EntMutIdx attacker, int hitLocation, bool isCreature, in HumanoidStrikeProfile? profile)
    {
        var player = session.Player;
        sounds.Enqueue("EHIT.VOC", 0.95f, LevelSoundQueue.AutoPriority, 10, 0);
        ushort damage;

        if (isCreature)
        {
            afflictions.ResolveCreatureSpecialAttack(attacker);
            damage = roller.RollCreatureDamage(attacker.CreatureTypeId);
        }
        else
            damage = roller.RollHumanoidNpcDamage(attacker, profile);

        damage = ApplyDefenderArmorWear(hitLocation, damage, attacker.CreatureTypeId, isCreature);
        motor.Feedback.HurtFlashTicks = damage >= LevelCombatRules.HurtHeavyThreshold ? 6 : 3;

        var through = afflictions.AbsorbMagicShieldDamage(damage);

        if (through == 0 && damage > 0)
        {
            afflictions.UpdatePlayerLowHpFlag();
            return;
        }

        player.Vitals.Hp -= (short)through;

        if (player.Vitals.Hp <= 0)
            afflictions.KillPlayer(effects.ResolveActorDisplayName(attacker));

        afflictions.UpdatePlayerLowHpFlag();
    }

    private ushort ApplyDefenderArmorWear(
        int hitLocation, ushort damage, int attackerCreatureTypeId, bool attackerIsCreature)
    {
        var inv = session.Player.Pack.Inventory;
        var masks = content.Catalog.Tables.Combat.ShieldCoverageMasks;
        var wornSlot = LevelCombatInventoryRules.FindCoveringShieldSlot(inv, hitLocation, masks);

        if (wornSlot < 0)
            wornSlot = LevelCombatInventoryRules.FindEquippedSlot(inv, hitLocation, InventoryItem.DosCategoryArmor);

        if (wornSlot < 0)
            return damage;

        var (adjusted, _) = roller.ApplyItemWear(wornSlot, damage, attackerCreatureTypeId, attackerIsCreature, false);
        return adjusted;
    }
}
