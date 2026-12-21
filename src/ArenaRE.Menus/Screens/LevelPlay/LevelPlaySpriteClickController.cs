namespace ArenaRE;

/// <summary>Resolves deferred actor, corpse, loot-pile, and static-flat clicks plus nearby townsfolk/loot fallback.</summary>
[Level]
public class LevelPlaySpriteClickController(
    LevelPlaySimulationHub sim,
    LevelPlayLootHub loot,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayInspector inspector,
    LevelPlayLootInteraction lootInteraction,
    LevelPlayStaffPickupHandler staffPickup,
    LevelPlayTransitionController transitions)
{
    private const int ObjectClickMaxDist = 0x00E6;
    private const int TalkMaxTileDist = 2;

    /// <summary>Returns whether a deferred click position hits a rendered sprite, actor, or static flat.</summary>
    public bool HasDeferredSpriteHit(Vec2i clickPos)
    {
        var r3d = renderHelper.RenderHub.Renderer3D;
        var hotClickPos = new Vec2i(clickPos.X + 4, clickPos.Y + 4);
        return r3d.TryPickSpriteAt(hotClickPos, out _, expandPx: 0)
            || r3d.TryPickSpriteAt(clickPos, out _, expandPx: 0)
            || r3d.TryPickSpriteAt(hotClickPos, out _, expandPx: 3);
    }

    /// <summary>Resolves a deferred sprite click queued during the previous frame's physics phase.</summary>
    public bool HandleDeferredActorOrObjectClick(Vec2i clickPos)
    {
        var r3d = renderHelper.RenderHub.Renderer3D;
        var hotClickPos = new Vec2i(clickPos.X + 4, clickPos.Y + 4);
        var hitSprite = r3d.TryPickSpriteAt(hotClickPos, out var spriteHit, expandPx: 0)
            || r3d.TryPickSpriteAt(clickPos, out spriteHit, expandPx: 0)
            || r3d.TryPickSpriteAt(hotClickPos, out spriteHit, expandPx: 3);

        if (!hitSprite)
            return false;

        var handled = TryHandlePickedSpriteClick(spriteHit);
        return handled || runtime.Core.Selection.Modal != ActivePlayModal.None || renderHelper.MenuHost.Dissolve.IsActive;
    }

    /// <summary>Opens nearby loot or corpse piles when triggered via keyboard Space.</summary>
    public bool TryOpenNearbyLootPile() => lootInteraction.TryOpenNearbyLootPile();

    /// <summary>Opens NPC dialogue with the nearest unobstructed townsfolk entity if one is within range.</summary>
    public bool TryTalkToNearbyTownsfolk()
    {
        if (!inspector.TryFindNearbyTownsfolk(out var target))
            return false;

        transitions.OpenNpcTalk(target);
        return true;
    }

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
        return ent.IsAlive && lootInteraction.TryInteractLootPileEnt(ent);
    }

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

            if (sim.Doors.IsPilferingArmed)
            {
                sim.Doors.DisarmLockpick();
                sim.Ai.TryPickpocketTownsfolk(ent);
                return true;
            }

            transitions.OpenNpcTalk(ent);
            return true;
        }

        var creatureName = LevelPlayWorldLookup.ResolveCreatureDisplayName(renderHelper.Content, ent.CreatureTypeId);
        sim.Motor.ShowMessage($"You see a {creatureName}...", 15);
        return false;
    }

    private bool HandlePickedStaticFlat(Classic3DPickHit hit, int dist)
    {
        if (sim.Grid.Meta.AreaKind != ArenaAreaKind.Interior && dist > ObjectClickMaxDist)
            return false;

        if (staffPickup.TryInteractStaffQuestFlat(hit.Tile.X, hit.Tile.Y, hit.FlatIndex))
            return true;

        return sim.Doors.TryInteractFlatAt(hit.Tile.X, hit.Tile.Y, hit.FlatIndex);
    }
}
