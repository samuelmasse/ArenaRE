namespace ArenaRE;

/// <summary>Unified read/write access over player and creature magic records, vitals, attributes, and timed flags.</summary>
[Level]
public class LevelMagicTargetAccess(
    WorldSession session,
    LevelActorMagicIndex actorMagicIndex,
    LevelMagicCreatureRecords creatures)
{
    /// <summary>Returns or initializes the ECS <see cref="ActorMagicState"/> record for <paramref name="actor"/>.</summary>
    public ActorMagicState GetOrCreateCreatureRecord(EntMutIdx actor) => creatures.GetOrCreate(actor);

    /// <summary>Resolves the (offset, segment) target address encoded into an active effect slot.</summary>
    public (ushort Offset, ushort Segment) ResolveTargetAddress(MagicSpellTarget target) =>
        target.IsPlayer
            ? (ActiveEffectSlot.PlayerTargetOffset, ActiveEffectSlot.PlayerTargetSegment)
            : (creatures.GetOrCreate(target.Actor).Profile.RecordId, LevelMagicConstants.CreatureTargetSegment);

    /// <summary>Returns whether <paramref name="slot"/> addresses the player record.</summary>
    public bool IsPlayerSlot(ActiveEffectSlot slot) =>
        slot.Target.Offset == ActiveEffectSlot.PlayerTargetOffset
        || slot.Target.Segment == ActiveEffectSlot.PlayerTargetSegment;

    /// <summary>Resolves the live target referenced by <paramref name="slot"/>.</summary>
    public bool TryResolveSlotTarget(ActiveEffectSlot slot, out MagicSpellTarget target)
    {
        if (IsPlayerSlot(slot))
        {
            target = MagicSpellTarget.Player;
            return true;
        }

        if (slot.Target.Segment == LevelMagicConstants.CreatureTargetSegment
            && actorMagicIndex.TryGet(slot.Target.Offset, out var ent)
            && ent.IsAlive)
        {
            target = MagicSpellTarget.ForActor(ent);
            return true;
        }

        target = default;
        return false;
    }

    /// <summary>Resolves the display name of the creature or humanoid referenced by <paramref name="slot"/>.</summary>
    public string ResolveSlotTargetName(ActiveEffectSlot slot) =>
        slot.Target.Segment == LevelMagicConstants.CreatureTargetSegment
        && actorMagicIndex.TryGet(slot.Target.Offset, out var actor)
            ? creatures.ResolveActorDisplayName(actor)
            : "Target";

    /// <summary>Clears active effect slot <paramref name="slotIndex"/> and dirties the player portrait.</summary>
    public void ClearEffectSlot(int slotIndex)
    {
        if ((uint)slotIndex < ActiveEffectSlot.SlotCount)
        {
            session.Player.Attributes.ActiveEffects[slotIndex].Clear();
            session.Player.Hud.HudPortraitDirty = true;
        }
    }

    /// <summary>Clears all active effect slots belonging to <paramref name="target"/>.</summary>
    public void ClearAllEffectsOnTarget(MagicSpellTarget target)
    {
        var (wantOff, wantSeg) = ResolveTargetAddress(target);
        var slots = session.Player.Attributes.ActiveEffects;

        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i].Identity.IsActive && slots[i].Target.Offset == wantOff && slots[i].Target.Segment == wantSeg)
                ClearEffectSlot(i);
        }

        SetStatusFlags(target, (ushort)(GetStatusFlags(target) & 0xFF00));
    }

    /// <summary>Mirrors whether the player's Magic Shield is non-zero into player status flags.</summary>
    public void SyncPlayerShieldStatusBit()
    {
        var player = session.Player;

        if (player.Vitals.MagicShield > 0)
            player.Status.StatusFlags |= LevelMagicConstants.StatusFlagShieldMirror;
        else
            player.Status.StatusFlags = (ushort)(player.Status.StatusFlags & ~LevelMagicConstants.StatusFlagShieldMirror);
    }

    /// <summary>Reads current 0..255 attribute <paramref name="idx"/> on <paramref name="target"/>.</summary>
    public byte GetAttr(MagicSpellTarget target, int idx) =>
        target.IsPlayer ? session.Player.Attributes.Attrs256[idx] : creatures.GetOrCreate(target.Actor).Profile.Attrs256[idx];

    /// <summary>Reads base 0..255 attribute <paramref name="idx"/> on <paramref name="target"/>.</summary>
    public byte GetBaseAttr(MagicSpellTarget target, int idx) =>
        target.IsPlayer
            ? session.Player.Attributes.BaseAttrs256[idx]
            : creatures.GetOrCreate(target.Actor).Profile.BaseAttrs256[idx];

    /// <summary>Writes current 0..255 attribute <paramref name="idx"/> on <paramref name="target"/>.</summary>
    public void SetAttr(MagicSpellTarget target, int idx, byte val)
    {
        if (target.IsPlayer)
            session.Player.Attributes.Attrs256[idx] = val;
        else
            creatures.GetOrCreate(target.Actor).Profile.Attrs256[idx] = val;
    }

    /// <summary>Recomputes derived stat tiers for <paramref name="target"/>.</summary>
    public void RecomputeDerived(MagicSpellTarget target)
    {
        if (target.IsPlayer)
            creatures.RecomputePlayerDerived();
        else
            creatures.RecomputeDerived(target.Actor);
    }

    /// <summary>Reads current HP on <paramref name="target"/>.</summary>
    public int GetHp(MagicSpellTarget target) => target.IsPlayer ? session.Player.Vitals.Hp : target.Actor.Hp;

    /// <summary>Reads max HP on <paramref name="target"/>.</summary>
    public int GetMaxHp(MagicSpellTarget target) => target.IsPlayer ? session.Player.Vitals.MaxHp : target.Actor.MaxHp;

    /// <summary>Reads current SP on <paramref name="target"/>.</summary>
    public int GetSp(MagicSpellTarget target) => target.IsPlayer ? session.Player.Vitals.Sp : target.Actor.SpellPoints;

    /// <summary>Reads max SP on <paramref name="target"/>.</summary>
    public int GetMaxSp(MagicSpellTarget target) =>
        target.IsPlayer ? session.Player.Vitals.MaxSp : Math.Max(target.Actor.SpellPoints, 100);

    /// <summary>Reads current fatigue on <paramref name="target"/>.</summary>
    public int GetFatigue(MagicSpellTarget target) =>
        target.IsPlayer ? session.Player.Vitals.Fatigue : creatures.GetOrCreate(target.Actor).Fatigue;

    /// <summary>Writes current HP on <paramref name="target"/>.</summary>
    public void SetHp(MagicSpellTarget target, int hp)
    {
        if (target.IsPlayer)
            session.Player.Vitals.Hp = hp;
        else
        {
            var actor = target.Actor;
            actor.Hp = hp;
        }
    }

    /// <summary>Writes max HP on <paramref name="target"/>.</summary>
    public void SetMaxHp(MagicSpellTarget target, int maxHp)
    {
        if (target.IsPlayer)
            session.Player.Vitals.MaxHp = Math.Max(1, maxHp);
        else
        {
            var actor = target.Actor;
            actor.MaxHp = maxHp;
        }
    }

    /// <summary>Writes current SP on <paramref name="target"/>.</summary>
    public void SetSp(MagicSpellTarget target, int sp)
    {
        if (target.IsPlayer)
            session.Player.Vitals.Sp = sp;
        else
        {
            var actor = target.Actor;
            actor.SpellPoints = Math.Max(0, sp);
        }
    }

    /// <summary>Adds <paramref name="add"/> spell points to <paramref name="target"/>, clamped to max SP.</summary>
    public void AddSpClamped(MagicSpellTarget target, ushort add) =>
        SetSp(target, Math.Min(GetMaxSp(target), GetSp(target) + add));

    /// <summary>Writes fatigue on <paramref name="target"/>.</summary>
    public void SetFatigue(MagicSpellTarget target, int fatigue)
    {
        if (target.IsPlayer)
            session.Player.Vitals.Fatigue = fatigue;
        else
            creatures.GetOrCreate(target.Actor).Fatigue = Math.Max(0, fatigue);
    }

    /// <summary>Reads zero-based level of <paramref name="target"/>.</summary>
    public int GetLevel(MagicSpellTarget target) =>
        target.IsPlayer
            ? session.Player.Identity.Level
            : target.Actor.ActorLevel > 0
                ? target.Actor.ActorLevel
                : ArenaCreatureCatalog.GetCreature(target.Actor.CreatureTypeId).Combat.Level;

    /// <summary>Reads raw class byte of <paramref name="target"/>.</summary>
    public byte GetClassByte(MagicSpellTarget target) =>
        target.IsPlayer ? session.Player.Identity.ClassByte : creatures.GetOrCreate(target.Actor).Profile.ClassByte;

    /// <summary>Reads race index (for humanoids/player) or creature type byte (for monsters).</summary>
    public byte GetRaceOrType(MagicSpellTarget target) =>
        target.IsPlayer
            ? (byte)session.Player.Identity.RaceIndex
            : creatures.GetOrCreate(target.Actor).Profile.RaceOrType;

    /// <summary>Reads status flags of <paramref name="target"/> with player-like bit applied for the player.</summary>
    public ushort GetStatusFlags(MagicSpellTarget target) =>
        target.IsPlayer
            ? (ushort)(session.Player.Status.StatusFlags | LevelMagicConstants.StatusFlagPlayerLike)
            : creatures.GetOrCreate(target.Actor).StatusFlags;

    /// <summary>Writes status flags on <paramref name="target"/> and syncs mirrored actor flags.</summary>
    public void SetStatusFlags(MagicSpellTarget target, ushort flags)
    {
        if (target.IsPlayer)
        {
            session.Player.Status.StatusFlags = (ushort)(flags & ~LevelMagicConstants.StatusFlagPlayerLike);
            SyncPlayerShieldStatusBit();
            return;
        }

        var actor = target.Actor;
        var rec = creatures.GetOrCreate(actor);
        rec.StatusFlags = (ushort)(flags | LevelMagicConstants.StatusFlagCreature);

        if ((rec.StatusFlags & LevelMagicConstants.StatusFlagParalysis) != 0)
            actor.Flags |= LevelEntFlags.Paralyzed;
        else
            actor.Flags &= ~LevelEntFlags.Paralyzed;
    }

    /// <summary>Reads timed spell flag bitmask on <paramref name="target"/>.</summary>
    public ushort GetTimedFlags(MagicSpellTarget target) =>
        target.IsPlayer ? session.Player.Status.TimedSpellFlags : creatures.GetOrCreate(target.Actor).TimedSpellFlags;

    /// <summary>Returns the 16-entry timed duration array for <paramref name="target"/>.</summary>
    public ushort[] GetTimedDurations(MagicSpellTarget target) =>
        target.IsPlayer ? session.Player.SpellTimers.TimedDurations : creatures.GetOrCreate(target.Actor).Timers.TimedDurations;

    /// <summary>Returns the 16-entry timed strength array for <paramref name="target"/>.</summary>
    public ushort[] GetTimedStrengths(MagicSpellTarget target) =>
        target.IsPlayer ? session.Player.SpellTimers.TimedStrengths : creatures.GetOrCreate(target.Actor).Timers.TimedStrengths;

    /// <summary>Returns the 11-entry effect refcount array for <paramref name="target"/>.</summary>
    public byte[] GetEffectCounts(MagicSpellTarget target) =>
        target.IsPlayer ? session.Player.SpellTimers.EffectCounts : creatures.GetOrCreate(target.Actor).Timers.EffectCounts;

    /// <summary>Sets timed spell flag bit, duration, and optional strength on <paramref name="target"/>.</summary>
    public void SetTimedFlag(MagicSpellTarget target, ushort flagBit, int bitIndex, ushort duration, ushort? strength)
    {
        if (target.IsPlayer)
            session.Player.Status.TimedSpellFlags |= flagBit;
        else
        {
            var rec = creatures.GetOrCreate(target.Actor);
            rec.TimedSpellFlags |= flagBit;
            LevelMagicCreatureRecords.SyncCreatureTimedEntFlags(target.Actor, rec.TimedSpellFlags);
        }

        if ((uint)bitIndex < LevelMagicConstants.TimedFlagBitCount)
        {
            GetTimedDurations(target)[bitIndex] = duration;

            if (strength.HasValue)
                GetTimedStrengths(target)[bitIndex] = strength.Value;
        }
    }

    /// <summary>Clears timed spell flag bit on <paramref name="target"/>.</summary>
    public void ClearTimedFlagBit(MagicSpellTarget target, ushort flagBit)
    {
        if (target.IsPlayer)
            session.Player.Status.TimedSpellFlags = (ushort)(session.Player.Status.TimedSpellFlags & ~flagBit);
        else
        {
            var rec = creatures.GetOrCreate(target.Actor);
            rec.TimedSpellFlags = (ushort)(rec.TimedSpellFlags & ~flagBit);
            LevelMagicCreatureRecords.SyncCreatureTimedEntFlags(target.Actor, rec.TimedSpellFlags);
        }
    }

    /// <summary>Reads current Magic Shield amount on <paramref name="target"/>.</summary>
    public ushort GetMagicShield(MagicSpellTarget target) =>
        target.IsPlayer
            ? (ushort)Math.Clamp(session.Player.Vitals.MagicShield, 0, ushort.MaxValue)
            : creatures.GetOrCreate(target.Actor).MagicShield;

    /// <summary>Writes current Magic Shield amount on <paramref name="target"/>.</summary>
    public void SetMagicShield(MagicSpellTarget target, ushort shield)
    {
        if (target.IsPlayer)
        {
            session.Player.Vitals.MagicShield = shield;
            SyncPlayerShieldStatusBit();
        }
        else
            creatures.GetOrCreate(target.Actor).MagicShield = shield;
    }

    /// <summary>Returns the elemental saving-throw threshold tier for <paramref name="element"/>.</summary>
    public byte GetElementSaveThreshold(MagicSpellTarget target, byte element)
    {
        var d = target.IsPlayer ? session.Player.Vitals.Derived : creatures.GetOrCreate(target.Actor).Derived;
        return element switch
        {
            0 => d.Tiers.TierA1,
            1 => d.Tiers.TierA2,
            2 => d.Tiers.TierB,
            3 => d.Tiers.TierA3,
            _ => d.Tiers.TierC,
        };
    }
}
