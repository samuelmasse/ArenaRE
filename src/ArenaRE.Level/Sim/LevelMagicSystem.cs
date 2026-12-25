namespace ArenaRE;

/// <summary>Level-scoped magic facade coordinating casting, spell effects, projectiles, timed buffs, and usable items.</summary>
[Level]
public class LevelMagicSystem(
    LevelMagicState state,
    LevelMagicTimedFlags timedFlags,
    LevelMagicEffectSlots effects,
    LevelMagicTicker ticker,
    LevelMagicCaster caster,
    LevelMagicItemUsage items)
{
    /// <summary>Gets the SP cost deducted by the most recent player spell cast.</summary>
    public int LastCastCost => state.Cast.LastCastCost;

    /// <summary>Gets whether a targeted player cast is awaiting target confirmation.</summary>
    public bool HasPendingCast => state.Cast.PendingCastSlot >= 0;

    /// <summary>Gets the pending cast target selection mode.</summary>
    public MagicCastTargetKind PendingTargetKind => state.Cast.PendingTargetKind;

    /// <summary>Gets the latest active status effect message while its banner timer is positive.</summary>
    public string LastEffectMessage =>
        state.World.EffectMessageTimerTicks > 0 ? state.LastEffectMessage : string.Empty;

    /// <summary>Gets the armed Open Lock spell power awaiting a targeted door click.</summary>
    public int OpenSpellPower => state.World.OpenSpellPower;

    /// <summary>Gets the 1-based caster level recorded for the armed Open Lock spell.</summary>
    public int OpenSpellCasterLevel => state.World.OpenSpellCasterLevel;

    /// <summary>Gets the armed Wizard Lock spell level awaiting a targeted door click.</summary>
    public int LockSpellLevel => state.World.LockSpellLevel;

    /// <summary>Gets or sets the active spell ID selected in the spellbook.</summary>
    public int SelectedSpellId
    {
        get => state.Cast.SelectedSpellId;
        set => state.Cast.SelectedSpellId = value;
    }

    /// <summary>Gets or sets the active wall-modification charge counter (&gt; 0 Create Wall, &lt; 0 Passwall).</summary>
    public int WallSpellCount
    {
        get => state.World.WallSpellCount;
        set => state.World.WallSpellCount = value;
    }

    /// <summary>Gets or sets the active floor-modification charge counter (&gt; 0 Create Floor, &lt; 0 Create Pit).</summary>
    public int FloorSpellCount
    {
        get => state.World.FloorSpellCount;
        set => state.World.FloorSpellCount = value;
    }

    /// <summary>Raised when Passwall or Create Wall modifies a map wall tile.</summary>
    public event Action<int, int, bool, int>? OnTempWallChanged
    {
        add => state.Events.OnTempWallChanged += value;
        remove => state.Events.OnTempWallChanged -= value;
    }

    /// <summary>Raised when the player casts a spell with its 0..4 element index.</summary>
    public event Action<int>? OnPlayerSpellCast
    {
        add => state.Events.OnPlayerSpellCast += value;
        remove => state.Events.OnPlayerSpellCast -= value;
    }

    /// <summary>Raised when Oghma Infinium is read, passing the permanent +50 attribute bonus points.</summary>
    public event Action<int>? OnOghmaInfiniumUsed
    {
        add => state.Events.OnOghmaInfiniumUsed += value;
        remove => state.Events.OnOghmaInfiniumUsed -= value;
    }

    /// <summary>Computes level-reduced SP casting cost for <paramref name="spell"/>.</summary>
    public int GetCastingCost(SpellDefinition spell) => caster.GetCastingCost(spell);

    /// <summary>Consumes and clears whether a scheduled city guard encounter timer has expired.</summary>
    public bool ConsumePendingGuardAlert() => state.ConsumePendingGuardAlert();

    /// <summary>Consumes and clears any pending spellbook cast error message awaiting modal display.</summary>
    public string? ConsumePendingCastErrorMessage() => state.ConsumePendingCastErrorMessage();

    /// <summary>Clears active projectiles, cast records, and waiting world spells on in-place floor change.</summary>
    public void ResetForInPlaceFloorChange() => ticker.ResetForInPlaceFloorChange();

    /// <summary>Snapshots active managed projectiles into <paramref name="dest"/> for classic building-exit carryover.</summary>
    public void CaptureCarriedProjectiles(List<CarriedProjectile> dest) => ticker.CaptureCarriedProjectiles(dest);

    /// <summary>Restores carried-over projectiles into the freshly mounted level and clears <paramref name="carried"/>.</summary>
    public void RestoreCarriedProjectiles(List<CarriedProjectile> carried) => ticker.RestoreCarriedProjectiles(carried);

    /// <summary>Casts <paramref name="spellId"/> from the player's spellbook, resolving immediately.</summary>
    public bool TryCastPlayerSpell(int spellId) => caster.CastSpellFromSpellbook(spellId, true);

    /// <summary>Begins a two-step targeted player cast awaiting target confirmation.</summary>
    public bool BeginTargetedPlayerCast(int spellId) => caster.CastSpellFromSpellbook(spellId, false);

    /// <summary>Resolves the currently pending cast straight ahead.</summary>
    public bool ResolvePendingCast() => caster.ResolvePendingCast(null, 160, 160);

    /// <summary>Resolves the currently pending cast on explicit touch target <paramref name="touchTarget"/>.</summary>
    public bool ResolvePendingCast(MagicSpellTarget touchTarget) => caster.ResolvePendingCast(touchTarget, 160, 160);

    /// <summary>Resolves the currently pending aimed cast using horizontal cursor position <paramref name="cursorX"/>.</summary>
    public bool ResolvePendingCast(int cursorX) => caster.ResolvePendingCast(null, cursorX, 159);

    /// <summary>
    /// Resolves the pending cast using <paramref name="touchTarget"/> for touch spells or <paramref name="cursorX"/> for aimed bolts.
    /// </summary>
    public bool ResolvePendingCast(MagicSpellTarget touchTarget, int cursorX) =>
        caster.ResolvePendingCast(touchTarget, cursorX, 159);

    /// <summary>Restores player weapon state, clears pending cast, and arms the post-cast cooldown.</summary>
    public void FinishCast() => caster.FinishCast();

    /// <summary>Cancels any pending targeted cast or armed world spell, refunding spell points when eligible.</summary>
    public bool CancelArmedSpell() => caster.CancelArmedSpell();

    /// <summary>Casts <paramref name="spellId"/> from a creature or humanoid actor.</summary>
    public bool TryActorCastSpell(EntMutIdx casterEnt, int spellId) => caster.TryActorCastSpell(casterEnt, spellId);

    /// <summary>Casts <paramref name="spellId"/> from a creature or humanoid actor, reporting whether it resolved as a self-cast.</summary>
    public bool TryActorCastSpell(EntMutIdx casterEnt, int spellId, out bool isSelfCast) =>
        caster.TryActorCastSpell(casterEnt, spellId, out isSelfCast);

    /// <summary>Displays the classic armed-spell failure banner.</summary>
    public void ShowSpellFailed() => caster.ShowSpellFailed();

    /// <summary>Applies Passwall or Create Wall at tile (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool TryApplyWallSpellAt(int tx, int ty) => caster.TryApplyWallSpellAt(tx, ty);

    /// <summary>Applies Create Pit or Create Floor at tile (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool TryApplyFloorSpellAt(int tx, int ty) => caster.TryApplyFloorSpellAt(tx, ty);

    /// <summary>Attempts to unlock a locked door at tile (<paramref name="tx"/>, <paramref name="ty"/>) with Open Lock.</summary>
    public bool TryApplyOpenSpellAt(int tx, int ty) => caster.TryApplyOpenSpellAt(tx, ty);

    /// <summary>Locks an unlocked door at tile (<paramref name="tx"/>, <paramref name="ty"/>) with Wizard Lock.</summary>
    public bool TryApplyLockSpellAt(int tx, int ty) => caster.TryApplyLockSpellAt(tx, ty);

    /// <summary>Advances projectiles, timers, and per-minute timed flags and active effect slots.</summary>
    public void StepTick(int elapsedMinutes) => ticker.StepTick(elapsedMinutes, true);

    /// <summary>Advances timers, optional projectiles, and per-minute timed flags and active effect slots.</summary>
    public void StepTick(int elapsedMinutes, bool stepProjectiles) => ticker.StepTick(elapsedMinutes, stepProjectiles);

    /// <summary>Advances all active projectiles and detonation animations.</summary>
    public void UpdateProjectiles() => ticker.UpdateProjectiles();

    /// <summary>Infects the player with disease index 0..13 or raw disease kind &gt;= 10.</summary>
    public MagicApplyEffectResult ContractDisease(int diseaseId) => effects.ContractDisease(diseaseId);

    /// <summary>Cures any active disease on the player.</summary>
    public void CureDisease() => effects.CureDisease();

    /// <summary>Captures the 16-entry player timed-spell duration and strength tables.</summary>
    public (ushort[] Durations, ushort[] Strengths) CapturePlayerTimedState() => timedFlags.CapturePlayerTimedState();

    /// <summary>Restores the 16-entry player timed-spell duration and strength tables.</summary>
    public void RestorePlayerTimedState(ReadOnlySpan<ushort> durations, ReadOnlySpan<ushort> strengths) =>
        timedFlags.RestorePlayerTimedState(durations, strengths);

    /// <summary>Captures an active actor's timed spell flag bitmask if present.</summary>
    public ushort? CaptureActorTimedFlags(EntMutIdx actor) => timedFlags.CaptureActorTimedFlags(actor);

    /// <summary>Restores an active actor's timed spell flag bitmask.</summary>
    public void RestoreActorTimedFlags(EntMutIdx actor, ushort timedFlagsValue) =>
        timedFlags.RestoreActorTimedFlags(actor, timedFlagsValue);

    /// <summary>Returns whether player inventory slot <paramref name="slotIndex"/> has an active usable effect.</summary>
    public bool ItemHasEffect(int slotIndex) => items.ItemHasEffect(slotIndex);

    /// <summary>Activates a potion, charged gear, spell accessory, or artifact in slot <paramref name="slotIndex"/>.</summary>
    public MagicUseItemOutcome TryUseInventoryItem(int slotIndex) => items.TryUseInventoryItem(slotIndex);

    /// <summary>Decrements a potion stack or removes and compacts the inventory slot at <paramref name="slotIndex"/>.</summary>
    public void RemovePlayerItem(int slotIndex) => items.RemovePlayerItem(slotIndex);

    /// <summary>Updates whether an item can be dropped at the player's current square.</summary>
    public bool CheckDropPlace() => items.CheckDropPlace();

    /// <summary>Builds the CR-delimited inspection description for inventory slot <paramref name="slotIndex"/>.</summary>
    public string BuildItemDescription(int slotIndex) => items.BuildItemDescription(slotIndex);
}
