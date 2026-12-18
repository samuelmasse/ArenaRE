namespace ArenaRE;

/// <summary>Orchestrates spellbook casting, item-triggered casting, city magic crime checks, and cast resolution.</summary>
[Level]
public class LevelMagicCaster(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelMagicState state,
    LevelMagicWorldSpells worldSpells,
    LevelMagicCastCore castCore)
{
    /// <summary>Computes level-reduced SP casting cost for <paramref name="spell"/>.</summary>
    public int GetCastingCost(SpellDefinition spell) => spell.Cost / Math.Max(1, session.Player.Identity.Level + 1);

    /// <summary>Casts <paramref name="spellId"/> from the player's spellbook with silence, SP cost, and city crime checks.</summary>
    public bool CastSpellFromSpellbook(int spellId, bool resolveImmediately)
    {
        if (!TryValidateSpellbookCast(spellId, out var spell, out var cost))
            return false;

        session.Player.Vitals.Sp -= cost;
        state.Cast.LastCastCost = cost;
        state.Cast.SelectedSpellId = spellId;

        var (castSlot, selfCast) = castCore.PlayerCastSpell(MagicSpellTarget.Player, spellId);

        if (castSlot < 0)
            return false;

        if (selfCast)
            worldSpells.TryApplyImmediateWorldSpellAhead();
        else if (resolveImmediately && state.Cast.PendingCastSlot >= 0)
            castCore.ResolvePendingCastAutoAhead();

        if (grid.Meta.AreaKind == ArenaAreaKind.City && (sbyte)spell.TargetType > 0 && RollCityCrimeSeen())
        {
            if (state.World.GuardTimerTicks == 0)
                state.World.GuardTimerTicks = LevelMagicConstants.DefaultGuardTimerTicks;
        }

        return true;
    }

    private bool TryValidateSpellbookCast(int spellId, out SpellDefinition spell, out int cost)
    {
        spell = default;
        cost = 0;
        var player = session.Player;
        var msgs = content.Catalog.Tables.Domains.LevelSim.RestAndVision.MagicMessages;

        if (!player.Identity.CanCastSpells)
        {
            motor.ShowMessage("Your class cannot cast spells.", 45);
            return false;
        }

        if ((player.Status.TimedSpellFlags & LevelMagicConstants.TimedFlagSilence) != 0
            || (player.Status.StatusFlags & LevelMagicConstants.TimedFlagSilence) != 0)
        {
            ShowCastError(msgs.SilencedError);
            return false;
        }

        worldSpells.ClearWaitingWorldSpells();
        var spellOpt = session.State.Archive.TryGetSpell(spellId);

        if (spellOpt == null)
            return false;

        spell = spellOpt.Value;
        cost = GetCastingCost(spell);

        if (player.Vitals.Sp >= cost)
            return true;

        ShowCastError(msgs.LowSpError);
        return false;
    }

    /// <summary>Temporarily sets player level to <c>castLevel - 1</c>, invokes <paramref name="spellId"/>, and restores level.</summary>
    public void CastItemSpell(byte spellId, byte castLevel, bool autoResolve)
    {
        var player = session.Player;
        var savedLevel = player.Identity.Level;
        player.Identity.Level = Math.Max(0, castLevel - 1);

        var (castSlot, selfCast) = castCore.PlayerCastSpell(MagicSpellTarget.Player, spellId);

        if (castSlot >= 0)
        {
            if (selfCast)
                worldSpells.TryApplyImmediateWorldSpellAhead();
            else if (autoResolve && state.Cast.PendingCastSlot >= 0)
                castCore.ResolvePendingCastAutoAhead();
        }

        player.Identity.Level = savedLevel;
    }

    /// <summary>Resolves the currently pending cast.</summary>
    public bool ResolvePendingCast(MagicSpellTarget? touchTarget, int cursorX, int viewCenterX) =>
        castCore.ResolvePendingCast(touchTarget, cursorX, viewCenterX);

    /// <summary>Restores player weapon state, clears pending cast, and arms the post-cast cooldown.</summary>
    public void FinishCast() => castCore.FinishCast();

    /// <summary>Casts <paramref name="spellId"/> from a creature or humanoid actor.</summary>
    public bool TryActorCastSpell(EntMutIdx caster, int spellId) => castCore.TryActorCastSpell(caster, spellId);

    private bool RollCityCrimeSeen()
    {
        var threshold = (ushort)(100u - (ushort)(session.Player.Identity.Level * 10u));

        if (threshold < 50)
            threshold = 50;

        return LevelMagicRules.RollPercent(session.Rng) < threshold;
    }

    private void ShowCastError(string message)
    {
        if (message.Length > 0)
            motor.ShowMessage(message, 45);
    }
}
