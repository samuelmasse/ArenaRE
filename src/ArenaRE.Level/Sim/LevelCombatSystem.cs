namespace ArenaRE;

/// <summary>Level-scoped combat facade coordinating melee swings, bow fire, bashing, hit rolls, and actor death.</summary>
[Level]
public class LevelCombatSystem(
    LevelCombatState state,
    LevelCombatEffects effects,
    LevelCombatDamageRoller roller,
    LevelCombatBashService bash,
    LevelCombatPlayerDefense defense,
    LevelCombatStrikeService strike,
    LevelCombatSwingController swing)
{
    /// <summary>Gets whether the player's current HP is at or below 10% of MaxHp.</summary>
    public bool IsPlayerLowHp => state.IsPlayerLowHp;

    /// <summary>Gets the low-HP HUD redraw serial counter.</summary>
    public int LowHpRedrawSerial => state.Cooldowns.LowHpRedrawSerial;

    /// <summary>Gets the most recently rolled hit location (<c>0..6</c>).</summary>
    public int LastHitLocation => state.Telemetry.LastHitLocation;

    /// <summary>Gets the most recently evaluated final to-hit chance.</summary>
    public ushort LastHitChance => state.Telemetry.LastHitChance;

    /// <summary>Gets the cached weapon animation and damage class (<c>0..9</c>).</summary>
    public byte ActiveWeaponClass => state.Telemetry.ActiveWeaponClass;

    /// <summary>Gets the starting weapon animation frame selected for the active 16-sector swing.</summary>
    public byte CurrentSwingStartFrame => state.Telemetry.CurrentSwingStartFrame;

    /// <summary>Gets remaining bow reload ticks.</summary>
    public int BowCooldownTicks => state.Cooldowns.BowCooldownTicks;

    /// <summary>Gets remaining post-hit attack cooldown ticks.</summary>
    public int AttackCooldownTicks => state.Cooldowns.AttackCooldownTicks;

    /// <summary>Gets or sets whether a witnessed crime or townsperson murder has alerted city guards.</summary>
    public bool PendingGuardAlert
    {
        get => state.PendingGuardAlert;
        set => state.PendingGuardAlert = value;
    }

    /// <summary>Gets or sets whether blood effect animations are stepped by the renderer rather than in tick updates.</summary>
    public bool DeferBloodSteppingToRenderer
    {
        get => state.DeferBloodSteppingToRenderer;
        set => state.DeferBloodSteppingToRenderer = value;
    }

    /// <summary>Gets whether a quest target surrender modal message is queued for presentation.</summary>
    public bool HasPendingSurrenderMessage => state.HasPendingSurrenderMessage;

    /// <summary>Gets and clears the count of pending combat level-ups (deferred via clock check).</summary>
    public int ConsumePendingLevelUps() => 0;

    /// <summary>Gets and clears whether a crime or murder triggered a city guard alert.</summary>
    public bool ConsumePendingGuardAlert() => state.ConsumePendingGuardAlert();

    /// <summary>Gets and clears whether a crime or murder triggered a city guard alert and whether it was murder.</summary>
    public bool ConsumePendingGuardAlert(out bool isMurder) => state.ConsumePendingGuardAlert(out isMurder);

    /// <summary>Gets and clears any pending quest target surrender message queued during combat.</summary>
    public string? ConsumePendingSurrenderMessage() => state.ConsumePendingSurrenderMessage();

    /// <summary>Starts a melee swing or fires a straight-ahead bow arrow.</summary>
    public void TriggerPlayerAttack(int swingSector) => swing.TriggerPlayerAttack(swingSector, 160);

    /// <summary>Starts a melee swing or fires a cursor-aimed bow arrow.</summary>
    public void TriggerPlayerAttack(int swingSector, int cursorX) => swing.TriggerPlayerAttack(swingSector, cursorX);

    /// <summary>Advances bow reload, cooldowns, blood flats, guard timer, and melee swings by one tick.</summary>
    public void StepTick() => swing.StepTick();

    /// <summary>Steps a classic weapon draw, sheath, bow shot, or 16-sector directional swing frame-by-frame.</summary>
    public int StepDosWeaponFrame(
        ref int dosWeaponFrame, ref bool isSwinging, bool rightButtonDown, int mouseDeltaX, int mouseDeltaY) =>
        swing.StepDosWeaponFrame(ref dosWeaponFrame, ref isSwinging, rightButtonDown, mouseDeltaX, mouseDeltaY);

    /// <summary>Steps a classic weapon draw, sheath, cursor-aimed bow shot, or 16-sector directional swing.</summary>
    public int StepDosWeaponFrame(
        ref int dosWeaponFrame,
        ref bool isSwinging,
        bool rightButtonDown,
        int mouseDeltaX,
        int mouseDeltaY,
        int cursorX,
        bool bowAimReady) =>
        swing.StepDosWeaponFrame(
            ref dosWeaponFrame, ref isSwinging, rightButtonDown, mouseDeltaX, mouseDeltaY, cursorX, bowAimReady);

    /// <summary>Applies a monster melee strike onto the player.</summary>
    public void ResolveCreatureStrikePlayer(EntMutIdx attacker) =>
        defense.ResolveCreatureStrikePlayer(attacker, null);

    /// <summary>Applies a humanoid melee strike onto the player using <paramref name="profile"/>.</summary>
    public void ResolveCreatureStrikePlayer(EntMutIdx attacker, in HumanoidStrikeProfile profile) =>
        defense.ResolveCreatureStrikePlayer(attacker, profile);

    /// <summary>Resolves a player melee or ranged attack hitting <paramref name="target"/>.</summary>
    public void ResolvePlayerHitActor(EntMutIdx target, bool isRanged) => strike.ResolvePlayerHitActor(target, isRanged);

    /// <summary>Spawns a one-shot actor effect flat such as cast sparkles at <paramref name="position"/>.</summary>
    public void SpawnActorEffect(Vec3i position, int flatIndex, int ownerActorSlot) =>
        effects.SpawnBloodEffect(position, flatIndex, ownerActorSlot, false);

    /// <summary>Rolls full player strike damage against <paramref name="target"/>.</summary>
    public int ApplyDamageToCreature(EntMutIdx target, bool isRanged) => strike.ApplyDamageToCreature(target, isRanged);

    /// <summary>Applies an explicit raw damage amount to <paramref name="target"/>.</summary>
    public int ApplyDamageToCreature(EntMutIdx target, int rawDamage) =>
        strike.ApplyDamageToCreature(target, rawDamage);

    /// <summary>Kills an actor defeated by magic.</summary>
    public void KillActorFromMagic(EntMutIdx target) => strike.KillActor(target);

    /// <summary>Checks whether a damaged humanoid quest target yields below half HP for a Stage 4 Fetch quest.</summary>
    public bool TryQuestTargetYield(EntMutIdx target) => strike.TryQuestTargetYield(target);

    /// <summary>Removes any active blood effect flat attached to actor slot <paramref name="actorSlot"/>.</summary>
    public void RemoveBloodEffectForActorSlot(int actorSlot) => effects.RemoveBloodEffectForActorSlot(actorSlot);

    /// <summary>Attempts to bash a closed building wall, breakable flat, or locked door ahead of the player.</summary>
    public CombatBashObjectOutcome BashWallOrDoor() => bash.BashWallOrDoor();

    /// <summary>Rolls a body hit location in <c>0..6</c>.</summary>
    public int RollHitLocation() => roller.RollHitLocation();

    /// <summary>Tests whether <paramref name="weapon"/> satisfies Golem material requirements.</summary>
    public CombatMaterialCheckResult CheckGolemMaterial(int creatureTypeId, bool isCreature, InventoryItem weapon) =>
        LevelCombatMath.CheckGolemMaterial(creatureTypeId, isCreature, weapon);

    /// <summary>Exact integer 0..511 heading angle from <c>(originX, originY)</c> to <c>(targetX, targetY)</c>.</summary>
    public static ushort ComputeHeading(int originX, int originY, int targetX, int targetY) =>
        LevelCombatMath.ComputeHeading(originX, originY, targetX, targetY);

    /// <summary>Octagonal approximate distance <c>(min(dx, dy) &gt;&gt; 2) + max(dx, dy)</c>.</summary>
    public static int ApproxDistance(int x0, int y0, int x1, int y1) =>
        LevelCombatMath.ApproxDistance(x0, y0, x1, y1);
}
