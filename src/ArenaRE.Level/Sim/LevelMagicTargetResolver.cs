namespace ArenaRE;

/// <summary>Resolves single, touch, and 21-tile area spell targets before invoking <see cref="LevelMagicSpellDispatcher"/>.</summary>
[Level]
public class LevelMagicTargetResolver(
    AppArenaContent content,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelActorBag actors,
    LevelActorSlotIndex actorSlots,
    LevelMagicState state,
    LevelMagicSpellDispatcher dispatcher,
    LevelCombatSystem combat)
{
    /// <summary>Spawns the classic touch-spell sparkle flash flat on <paramref name="actor"/>.</summary>
    public void SpawnTouchActorFlash(EntMutIdx actor)
    {
        if (actor.IsAlive)
            combat.SpawnActorEffect(actor.Position, LevelCombatRules.SpellCastSparkleSprite, actor.HasActorSlot ? actor.ActorSlot : -1);
    }

    /// <summary>Invokes <see cref="LevelMagicSpellDispatcher.CastApply"/> for <paramref name="castSlot"/>.</summary>
    public bool CastApply(int castSlot) => dispatcher.CastApply(castSlot);

    /// <summary>Resolves single or 21-tile area targets for cast record <paramref name="castSlot"/> and applies effects.</summary>
    public void ApplySpellImpact(
        int castSlot, int posX, int posY, bool isCreatureShot, EntMutIdx? directHitActor, bool? directHitPlayer)
    {
        if ((uint)castSlot >= LevelMagicConstants.CastRecordCount)
            return;

        var spell = state.CastRecords[castSlot].Spell;
        var targetType = (byte)(spell.TargetType & 0xFF);
        var active = state.Targets.Active;
        active.Clear();

        if (targetType is 3 or 4)
            CollectAreaTargets(posX, posY);
        else if (isCreatureShot)
        {
            if (!TrySelectCreatureShotTarget(posX, posY, directHitPlayer, active))
            {
                state.CastRecords[castSlot].Flags = (ushort)(state.CastRecords[castSlot].Flags & ~LevelMagicConstants.CastFlagInUse);
                return;
            }
        }
        else if (directHitActor != null)
            active.Add(MagicSpellTarget.ForActor(directHitActor.Value));
        else
        {
            var found = FindLivingActorAtOrNear(new(posX, posY, 48), posX >> 7, posY >> 7, 64);

            if (found == null)
            {
                state.CastRecords[castSlot].Flags = (ushort)(state.CastRecords[castSlot].Flags & ~LevelMagicConstants.CastFlagInUse);
                return;
            }

            active.Add(MagicSpellTarget.ForActor(found.Value));
        }

        dispatcher.CastApply(castSlot);
    }

    /// <summary>Collects the player and living actors within the 21-tile area footprint.</summary>
    public void CollectAreaTargets(int posX, int posY)
    {
        var active = state.Targets.Active;
        active.Clear();
        var centerTx = posX >> 7;
        var centerTy = posY >> 7;
        var areaOffsets = content.Catalog.Tables.Magic.AreaSpellOffsets;
        var playerTile = GetActivePlayerTile();

        if (LevelMagicRules.IsInAreaFootprint(areaOffsets, centerTx, centerTy, playerTile.X, playerTile.Y))
            active.Add(MagicSpellTarget.Player);

        for (var slot = LevelActorSlotIndex.TownsfolkSlotCount; slot < LevelActorSlotIndex.SlotCount; slot++)
        {
            if (!actorSlots.TryGet(slot, out var ent) || (ent.Flags & LevelEntFlags.Dead) != 0)
                continue;

            if (LevelMagicRules.IsInAreaFootprint(areaOffsets, centerTx, centerTy, ent.Position.X >> 7, ent.Position.Y >> 7))
                active.Add(MagicSpellTarget.ForActor(ent));
        }

        var actorList = actors.Ents;

        for (var i = 0; i < actorList.Length; i++)
        {
            var ent = actorList[i];

            if (!ent.IsAlive || (ent.Flags & LevelEntFlags.Dead) != 0
                || ent.Kind == LevelEntKind.Townsfolk
                || (ent.HasActorSlot && ent.ActorSlot < LevelActorSlotIndex.SlotCount))
                continue;

            if (LevelMagicRules.IsInAreaFootprint(areaOffsets, centerTx, centerTy, ent.Position.X >> 7, ent.Position.Y >> 7))
                active.Add(MagicSpellTarget.ForActor(ent));
        }
    }

    /// <summary>Finds a living actor ahead of the player for a touch-range spell.</summary>
    public MagicSpellTarget? FindActorAheadForTouch()
    {
        var (fx, fy) = motor.GetForwardVector();
        var probe = new Vec3i(motor.Position.X + (int)(fx * 116), motor.Position.Y + (int)(fy * 116), motor.Position.Z);
        var hit = FindLivingActorAtOrNear(probe, probe.X >> 7, probe.Y >> 7, 120);
        return hit != null ? MagicSpellTarget.ForActor(hit.Value) : null;
    }

    /// <summary>Finds a living actor on (<paramref name="tx"/>, <paramref name="ty"/>) or within <paramref name="maxDist"/>.</summary>
    public EntMutIdx? FindLivingActorAtOrNear(Vec3i pos, int tx, int ty, int maxDist)
    {
        var list = actors.Ents;
        EntMutIdx? best = null;
        var bestDist = maxDist + 1;

        for (var i = 0; i < list.Length; i++)
        {
            var ent = list[i];

            if (!ent.IsAlive || (ent.Flags & LevelEntFlags.Dead) != 0)
                continue;

            if ((ent.Position.X >> 7) == tx && (ent.Position.Y >> 7) == ty)
                return ent;

            var dist = LevelMagicRules.ApproxDist(pos, ent.Position);

            if (dist <= maxDist && dist < bestDist)
            {
                bestDist = dist;
                best = ent;
            }
        }

        return best;
    }

    /// <summary>Returns the player tile synchronized with rendered camera pose.</summary>
    public Vec2i GetActivePlayerTile() =>
        motor.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics) || motor.Pose.RenderedPlayerTile != default
            ? motor.Pose.RenderedPlayerTile
            : new(motor.TileX, motor.TileY);

    private bool TrySelectCreatureShotTarget(int posX, int posY, bool? directHitPlayer, List<MagicSpellTarget> active)
    {
        var occupant = grid.Meta.DosOccupant;

        if (occupant == ActiveEffectSlot.PlayerTargetOffset || directHitPlayer == true)
        {
            active.Add(MagicSpellTarget.Player);
            return true;
        }

        if (occupant is >= 15 and < 23 && actorSlots.TryGet(occupant, out var ent) && (ent.Flags & LevelEntFlags.Dead) == 0)
        {
            active.Add(MagicSpellTarget.ForActor(ent));
            return true;
        }

        if (directHitPlayer == null)
        {
            var activeTile = GetActivePlayerTile();

            if ((posX >> 7) == activeTile.X && (posY >> 7) == activeTile.Y)
            {
                active.Add(MagicSpellTarget.Player);
                return true;
            }
        }

        return false;
    }
}
