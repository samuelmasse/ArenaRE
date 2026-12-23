namespace ArenaRE;

/// <summary>Handles Modern UI center-crosshair inspection (actors, loot piles, buildings, doors, and armed cancel feedback).</summary>
[Level]
public class ModernViewportInspector(
    AppArenaContent content,
    LevelPlaySimulationHub sim,
    LevelPlayLootHub loot,
    ModernTileInspector tileInspector)
{
    /// <summary>Cancels armed spell/pilfer mode with Modern toast feedback, or raycasts ahead to describe the target.</summary>
    public void HandleCrosshairInspect()
    {
        var motor = sim.Motor;

        if (sim.Magic.CancelArmedSpell())
        {
            motor.ShowMessage("Spell cancelled.", 40);
            return;
        }

        if (sim.Doors.IsPilferingArmed)
        {
            sim.Doors.DisarmLockpick();
            motor.ShowMessage("Lockpicking cancelled.", 40);
            return;
        }

        var aimHeading = motor.Heading & 0x01FF;
        var angleRad = aimHeading * (Math.PI * 2.0 / 512.0);
        var rx = Math.Sin(angleRad);
        var ry = Math.Cos(angleRad);
        var origin = motor.Position;

        if (TryFindInspectedActor(origin, rx, ry, out var actorMsg, out var actorDist)
            && tileInspector.TraceFirstSolidWallDistance(origin, rx, ry, actorDist) >= actorDist - 32.0)
        {
            motor.ShowMessage(actorMsg, 55);
            return;
        }

        if (TryFindInspectedLootPile(origin, rx, ry, out var lootMsg, out var lootDist)
            && tileInspector.TraceFirstSolidWallDistance(origin, rx, ry, lootDist) >= lootDist - 32.0)
        {
            motor.ShowMessage(lootMsg, 55);
            return;
        }

        tileInspector.InspectTilesAlongRay(origin, rx, ry);
    }

    private bool TryFindInspectedActor(Vec3i origin, double rx, double ry, out string description, out double bestDist)
    {
        description = string.Empty;
        bestDist = 512.0;
        var found = false;
        var ents = loot.ActorBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive || (ent.Flags & LevelEntFlags.Invisible) != 0)
                continue;

            if (ent.Kind is not (LevelEntKind.Creature or LevelEntKind.Townsfolk))
                continue;

            var dx = ent.Position.X - origin.X;
            var dy = ent.Position.Y - origin.Y;
            var dist = Math.Sqrt((double)dx * dx + (double)dy * dy);

            if (dist < 16.0 || dist >= bestDist)
                continue;

            var dot = (dx * rx + dy * ry) / dist;

            if (dot < (dist < 128.0 ? 0.80 : 0.92))
                continue;

            bestDist = dist;
            found = true;
            description = DescribeInspectedActor(ent);
        }

        return found;
    }

    private string DescribeInspectedActor(EntMutIdx ent)
    {
        if (ent.Kind == LevelEntKind.Creature)
        {
            var name = LevelPlayWorldLookup.ResolveCreatureDisplayName(content, ent.CreatureTypeId);
            var article = LevelPlayWorldLookup.StartsWithVowel(name) ? "an" : "a";
            var health = LevelPlayWorldLookup.DescribeCreatureHealthState(ent);
            return $"You see {article} {name} ({health}).";
        }

        if ((ent.Flags & LevelEntFlags.Guard) != 0)
            return "You see a city guard.";

        return (ent.Flags & LevelEntFlags.Female) != 0 ? "You see a townswoman." : "You see a townsman.";
    }

    private bool TryFindInspectedLootPile(Vec3i origin, double rx, double ry, out string description, out double bestDist)
    {
        description = string.Empty;
        bestDist = 320.0;
        var found = false;
        var ents = loot.LootBag.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive)
                continue;

            var pile = loot.LootRegistry.TryGetRaw(ent.LootBagIndex);

            if (pile == null || (!pile.IsUnrolledMapPile && pile.IsEmpty))
                continue;

            var dx = ent.Position.X - origin.X;
            var dy = ent.Position.Y - origin.Y;
            var dist = Math.Sqrt((double)dx * dx + (double)dy * dy);

            if (dist < 12.0 || dist >= bestDist || (dx * rx + dy * ry) / dist < 0.85)
                continue;

            bestDist = dist;
            found = true;
            description = DescribeInspectedPile(pile);
        }

        return found;
    }

    private static string DescribeInspectedPile(LootPileData pile)
    {
        if (pile.IsCorpse && !string.IsNullOrWhiteSpace(pile.CorpseName))
        {
            var article = LevelPlayWorldLookup.StartsWithVowel(pile.CorpseName) ? "an" : "a";
            return $"You see the corpse of {article} {pile.CorpseName}.";
        }

        return pile.KeyId > 0 ? "You see a dungeon key." : "You see a pile of treasure.";
    }
}
