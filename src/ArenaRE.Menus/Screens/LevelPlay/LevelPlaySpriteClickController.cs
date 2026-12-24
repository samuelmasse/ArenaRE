namespace ArenaRE;

/// <summary>Resolves deferred actor, corpse, loot-pile, and static-flat clicks plus nearby townsfolk/loot fallback.</summary>
[Level]
public class LevelPlaySpriteClickController(
    LevelPlaySimulationHub sim,
    LevelPlayLootHub loot,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayLootInteraction lootInteraction,
    LevelPlayStaffPickupHandler staffPickup,
    LevelPlayTransitionController transitions)
{
    private const int CursorHotspotOffset = 4;
    private const int ModernUiPickExpandPx = 3;
    private const int ObjectClickMaxDist = 0x00E6;
    private const int TalkMaxTileDist = 2;

    /// <summary>Returns whether a deferred click position hits a rendered sprite, actor, or static flat.</summary>
    public bool HasDeferredSpriteHit(Vec2i clickPos) =>
        TryPickDeferredSprite(clickPos, out var hit) && hit.Kind != Classic3DPickKind.None;

    /// <summary>Resolves a deferred sprite click queued during the previous frame's physics phase.</summary>
    public bool HandleDeferredActorOrObjectClick(Vec2i clickPos)
    {
        if (!TryPickDeferredSprite(clickPos, out var spriteHit))
            return false;

        var handled = TryHandlePickedSpriteClick(spriteHit);
        return handled || runtime.Core.Selection.Modal != ActivePlayModal.None || renderHelper.MenuHost.Dissolve.IsActive;
    }

    /// <summary>Opens nearby loot or corpse piles when triggered via Modern UI interact.</summary>
    public bool TryOpenNearbyLootPile() => lootInteraction.TryOpenNearbyLootPile(OpenOghmaCharSheet);

    /// <summary>Opens NPC dialogue with the nearest unobstructed townsfolk entity when triggered via Modern UI interact.</summary>
    public bool TryTalkToNearbyTownsfolk()
    {
        if (!TryFindNearbyTownsfolk(out var target))
            return false;

        transitions.OpenNpcTalk(target);
        return true;
    }

    private bool TryFindNearbyTownsfolk(out EntMutIdx target)
    {
        target = default;
        var ents = loot.ActorBag.Ents;
        var playerPos = sim.Motor.Position;
        var (fx, fy) = sim.Motor.GetForwardVector();
        var bestDistSq = 220L * 220L;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive || ent.Kind != LevelEntKind.Townsfolk)
                continue;

            if ((ent.Flags & (LevelEntFlags.Dead | LevelEntFlags.Hostile)) != 0)
                continue;

            var dx = (long)(ent.Position.X - playerPos.X);
            var dy = (long)(ent.Position.Y - playerPos.Y);
            var distSq = (dx * dx) + (dy * dy);

            if (distSq > bestDistSq)
                continue;

            if (distSq > 96L * 96L && ((dx * fx) + (dy * fy)) / Math.Sqrt(distSq) < 0.35)
                continue;

            var midX = ((playerPos.X + ent.Position.X) >> 1) >> 7;
            var midY = ((playerPos.Y + ent.Position.Y) >> 1) >> 7;

            if (sim.Grid.IsTileBlocked(midX, midY, 0))
                continue;

            bestDistSq = distSq;
            target = ent;
        }

        return target != default;
    }

    private bool TryPickDeferredSprite(Vec2i clickPos, out Classic3DPickHit hit)
    {
        var r3d = renderHelper.RenderHub.Renderer3D;
        var hotClickPos = new Vec2i(clickPos.X + CursorHotspotOffset, clickPos.Y + CursorHotspotOffset);

        if (TryPickSprite(r3d, hotClickPos, 0, out hit))
            return true;

        if (!renderHelper.MenuHost.IsModernUiActive)
            return false;

        if (TryPickSprite(r3d, clickPos, 0, out hit))
            return true;

        return TryPickSprite(r3d, hotClickPos, ModernUiPickExpandPx, out hit);
    }

    private bool TryPickSprite(LevelClassic3DRenderer r3d, Vec2i pos, int expandPx, out Classic3DPickHit hit) =>
        (uint)pos.X < LevelRenderConstants.ViewportWidth
            ? r3d.TryPickSpriteAt(pos, out hit, expandPx)
            : LevelModernPicker.TryPickSpriteAt(
                sim.Grid,
                sim.Motor,
                renderHelper.RenderHub.Textures,
                loot.ActorBag,
                loot.LootBag,
                loot.FlatBag,
                pos,
                r3d.DetailRings,
                expandPx,
                out hit);

    private bool TryHandlePickedSpriteClick(Classic3DPickHit hit)
    {
        var dist = LevelPlayWorldLookup.ComputeOctagonalDistance(
            hit.WorldPos.X - sim.Motor.Position.X,
            hit.WorldPos.Y - sim.Motor.Position.Y);

        switch (hit.Kind)
        {
            case Classic3DPickKind.LootPile:
                return HandlePickedLootPile(hit, dist);

            case Classic3DPickKind.Actor:
                return HandlePickedActor(hit, dist);

            case Classic3DPickKind.StaticFlat:
                return HandlePickedStaticFlat(hit, dist);

            default:
                return false;
        }
    }

    private bool HandlePickedLootPile(Classic3DPickHit hit, int dist)
    {
        if (dist > ObjectClickMaxDist || (uint)hit.BagIndex >= (uint)loot.LootBag.Ents.Length)
            return false;

        var ent = loot.LootBag.Ents[hit.BagIndex];
        return ent.IsAlive && lootInteraction.TryInteractLootPileEnt(ent, OpenOghmaCharSheet);
    }

    private void OpenOghmaCharSheet() =>
        transitions.FadeToCharSheet(
            QuestRules.OghmaBonusAttributePoints,
            ClassicPaletteFade.DefaultFadeOutSteps,
            ClassicPaletteFade.FastFadeRetraces);

    private bool HandlePickedActor(Classic3DPickHit hit, int dist)
    {
        if ((uint)hit.BagIndex >= (uint)loot.ActorBag.Ents.Length)
            return false;

        var ent = loot.ActorBag.Ents[hit.BagIndex];

        if (!ent.IsAlive)
            return false;

        var isDead = (ent.Flags & LevelEntFlags.Dead) != 0 || ent.Hp <= 0;

        if (isDead)
            return dist <= ObjectClickMaxDist && lootInteraction.TryInteractCorpseEnt(ent);

        if (ent.Kind == LevelEntKind.Townsfolk && (ent.Flags & LevelEntFlags.Hostile) == 0)
        {
            var tileDist = LevelPlayWorldLookup.ComputeOctagonalDistance(
                (ent.Position.X >> 7) - sim.Motor.TileX,
                (ent.Position.Y >> 7) - sim.Motor.TileY);

            if (tileDist > TalkMaxTileDist)
                return false;

            transitions.OpenNpcTalk(ent);
            return true;
        }

        var actorTileDist = LevelPlayWorldLookup.ComputeOctagonalDistance(
            (ent.Position.X >> 7) - (sim.Motor.Position.X >> 7),
            (ent.Position.Y >> 7) - (sim.Motor.Position.Y >> 7));

        if (actorTileDist <= 1
            && sim.Magic.HasPendingCast
            && sim.Magic.ResolvePendingCast(MagicSpellTarget.ForActor(ent), renderHelper.RenderHub.Input.CursorPosition.X))
        {
            return false;
        }

        var creatureName = LevelPlayWorldLookup.ResolveCreatureDisplayName(renderHelper.Content, ent.CreatureTypeId);
        sim.Motor.ShowMessage($"You see a {creatureName}...", 15);
        return false;
    }

    private bool HandlePickedStaticFlat(Classic3DPickHit hit, int dist)
    {
        if (sim.Grid.Meta.AreaKind != ArenaAreaKind.Interior
            && staffPickup.TryInteractRescueHostageFlat(hit.Tile.X, hit.Tile.Y, hit.FlatIndex))
        {
            return true;
        }

        if (sim.Grid.Meta.AreaKind != ArenaAreaKind.Interior && dist > ObjectClickMaxDist)
            return false;

        if (staffPickup.TryInteractStaffQuestFlat(hit.Tile.X, hit.Tile.Y, hit.FlatIndex))
            return true;

        if (sim.Grid.Meta.AreaKind != ArenaAreaKind.Wilderness
            && sim.Grid.Meta.Inf is { ItemFlats.Count: > 0 } inf)
        {
            var tileDist = LevelPlayWorldLookup.ComputeOctagonalDistance(
                hit.Tile.X - sim.Motor.TileX, hit.Tile.Y - sim.Motor.TileY);

            if (tileDist <= TalkMaxTileDist)
            {
                for (var kind = 0; kind < LevelNpcTalkRules.PeopleFlatCount; kind++)
                {
                    if (inf.ItemFlats.TryGetValue(16 + kind, out var flatIdx) && flatIdx == hit.FlatIndex)
                    {
                        transitions.OpenNpcTalkFlat(hit.Tile, kind);
                        return true;
                    }
                }
            }
        }

        return sim.Doors.TryInteractFlatAt(hit.Tile.X, hit.Tile.Y, hit.FlatIndex);
    }
}
