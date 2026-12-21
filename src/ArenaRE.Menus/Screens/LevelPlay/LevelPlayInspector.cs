namespace ArenaRE;

/// <summary>Handles HUD right-click info banners, actor/loot look-at raycasts, and nearby townsfolk lookups.</summary>
[Level]
public class LevelPlayInspector(
    AppArenaContent content,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayLootHub loot,
    LevelPlayModalRenderer modalRenderer,
    LevelPlayTileInspector tileInspector)
{
    /// <summary>Displays contextual HUD right-click status banners or resolves a touch self-cast on portrait.</summary>
    public void HandleHudRightClickInfo(HudButtonId button)
    {
        var p = session.Player;
        var motor = sim.Motor;

        switch (button)
        {
            case HudButtonId.Portrait:
                HandlePortraitRightClick(p, motor);
                break;
            case HudButtonId.Weapon:
                ShowWeaponRightClickInfo(p);
                break;
            case HudButtonId.Thief:
                motor.ShowMessage(
                    sim.Doors.IsPilferingArmed
                        ? "Lockpick / Pilfer armed (click door or NPC)."
                        : "Thief / Pilfer (P): Lockpick & steal.",
                    45);
                break;
            case HudButtonId.Status:
                var maxFat = Math.Max(1, p.Vitals.Derived.Tiers.MaxFatigue);
                var fatPct = Math.Clamp((p.Vitals.Fatigue * 100) / maxFat, 0, 100);
                motor.ShowMessage(
                    $"HP:{p.Vitals.Hp}/{p.Vitals.MaxHp}  SP:{p.Vitals.Sp}/{p.Vitals.MaxSp}  Fatigue:{fatPct}%  Gold:{p.Status.Gold}",
                    55);
                break;
            case HudButtonId.Logbook:
                var entryCount = session.State.Archive.Logbook.IsEmpty ? 0 : session.State.Archive.Logbook.ParseEntries().Count;
                motor.ShowMessage($"Logbook (L): {entryCount} {(entryCount == 1 ? "entry" : "entries")}.", 45);
                break;
            case HudButtonId.UseItem:
                ShowUsableItemCount(p);
                break;
            case HudButtonId.Camp:
                ShowCampLegalityBanner();
                break;
        }
    }

    private void HandlePortraitRightClick(WorldPlayer p, LevelPlayerMotor motor)
    {
        if (sim.Magic.HasPendingCast && sim.Magic.PendingTargetKind == MagicCastTargetKind.Touch)
        {
            sim.Magic.ResolvePendingCast(MagicSpellTarget.Player);
            return;
        }

        motor.ShowMessage(
            $"{p.Identity.Name} (Lvl {p.Identity.Level + 1})  HP:{p.Vitals.Hp}/{p.Vitals.MaxHp}  "
            + $"SP:{p.Vitals.Sp}/{p.Vitals.MaxSp}  Gold:{p.Status.Gold}",
            60);
    }

    /// <summary>Cancels pending cast/pilfer mode, or raycasts to describe the actor, pile, building, or door under cursor.</summary>
    public void HandleInspectViewport(Vec2i clickCursor)
    {
        var motor = sim.Motor;

        if (sim.Magic.HasPendingCast)
        {
            var refund = sim.Magic.LastCastCost;

            if (refund > 0)
                session.Player.Vitals.Sp = Math.Min(session.Player.Vitals.MaxSp, session.Player.Vitals.Sp + refund);

            sim.Magic.FinishCast();
            motor.ShowMessage("Spell cancelled.", 40);
            return;
        }

        if (sim.Doors.IsPilferingArmed)
        {
            sim.Doors.DisarmLockpick();
            motor.ShowMessage("Lockpicking cancelled.", 40);
            return;
        }

        var aimHeading = (motor.Heading + ((clickCursor.X - 160) >> 1)) & 0x01FF;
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

    /// <summary>Finds the nearest unobstructed non-hostile townsfolk entity within talk range.</summary>
    public bool TryFindNearbyTownsfolk(out EntMutIdx target)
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

    private void ShowWeaponRightClickInfo(WorldPlayer p)
    {
        var weapon = p.Pack.GetEquippedWeapon();
        var stance = sim.Motor.IsWeaponDrawn ? "Drawn" : "Sheathed";

        if (weapon.IsOccupied)
        {
            var name = ItemNamingRules.GetDisplayName(weapon, content.Catalog.Tables);
            sim.Motor.ShowMessage($"{name} ({weapon.Durability.Condition}/{weapon.Durability.MaxCondition}) - {stance}", 50);
            return;
        }

        sim.Motor.ShowMessage($"Unarmed - {stance}", 45);
    }

    private void ShowUsableItemCount(WorldPlayer p)
    {
        var usable = 0;

        for (var i = 0; i < p.Pack.Inventory.Length; i++)
        {
            if (modalRenderer.IsInventorySlotUsable(i))
                usable++;
        }

        sim.Motor.ShowMessage($"Use Item (U): {usable} usable {(usable == 1 ? "item" : "items")}.", 45);
    }

    private void ShowCampLegalityBanner()
    {
        var legality = sim.ClockAndRest.EvaluateRestLegality();
        var tag = legality.IsTavernRoom
            ? "Tavern room (legal)"
            : legality.IsIllegalCityRest
                ? "Illegal city loitering"
                : legality.CanRest
                    ? "Legal camp area"
                    : legality.BlockReason;
        sim.Motor.ShowMessage($"Camp / Rest (R): {tag}.", 50);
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
