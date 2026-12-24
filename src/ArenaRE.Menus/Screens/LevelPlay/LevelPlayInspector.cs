namespace ArenaRE;

/// <summary>Handles classic viewport right-click armed-mode cancellation and outdoor building sign inspection.</summary>
[Level]
public class LevelPlayInspector(
    AppArenaContent content,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRenderHub render)
{
    private const int LookBannerTicks = 20;
    private const int MaxTriggerCount = 16;
    private const int MagesGuildMenuSlot = 2;
    private const byte WildTriggerIgnored = 0xFF;
    private const byte WildTriggerNone = 2;
    private const byte WildTriggerTemple = 5;

    /// <summary>Cancels armed spells/pilfering silently and inspects outdoor building signs on center-region right-clicks.</summary>
    public void HandleRightClickViewport(Vec2i clickCursor)
    {
        sim.Magic.CancelArmedSpell();
        sim.Doors.DisarmLockpick();

        if (render.Input.LastInspectWasCenterRegion)
            LookAtViewportTile(clickCursor);
    }

    private void LookAtViewportTile(Vec2i clickCursor)
    {
        var hitFound = (uint)clickCursor.X < LevelRenderConstants.ViewportWidth
            ? render.Renderer3D.TryPickWallOrDoorAt(clickCursor, out var hit)
            : LevelModernPicker.TryPickWallOrDoorAt(sim.Grid, sim.Motor, clickCursor, render.Renderer3D.DetailRings, out hit);

        if (!hitFound)
            return;

        if (!sim.Grid.InBounds(hit.Tile.X, hit.Tile.Y))
            return;

        var areaKind = sim.Grid.Meta.AreaKind;

        if (areaKind == ArenaAreaKind.Wilderness)
            TryLookAtWildernessTile(hit.Tile);
        else if (areaKind == ArenaAreaKind.City)
            TryLookAtCityTile(hit.Tile);
    }

    private void TryLookAtWildernessTile(Vec2i tile)
    {
        var inf = sim.Grid.Meta.Inf;

        if (inf == null)
            return;

        var wall = sim.Grid.GetWall(tile.X, tile.Y);
        var wallLo = (byte)(wall & 0xFF);
        var wallHi = (byte)(wall >> 8);

        if ((short)wall <= 0 || wallHi != wallLo)
            return;

        var wallId = wallLo & 0x3F;
        var menuIds = inf.Metadata.MenuTextureIds;
        var triggerIdx = MaxTriggerCount - 1;

        for (var i = 0; i < MaxTriggerCount && i < menuIds.Length; i++)
        {
            if (menuIds[i] == wallId)
            {
                triggerIdx = i;
                break;
            }
        }

        var wildKinds = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.CombatTriggers.WildTriggerKinds;
        var kind = (uint)triggerIdx < (uint)wildKinds.Length ? wildKinds[triggerIdx] : WildTriggerIgnored;

        if (kind == WildTriggerIgnored || kind == WildTriggerNone)
            return;

        var template = kind == WildTriggerTemple ? "%tem" : "%nt";
        var expanded = session.TextEngine.ExpandMacros(template);

        if (!string.IsNullOrWhiteSpace(expanded))
            sim.Motor.ShowMessage(expanded, LookBannerTicks);
    }

    private void TryLookAtCityTile(Vec2i tile)
    {
        var name = ResolveCityBuildingLookName(tile);

        if (string.IsNullOrWhiteSpace(name))
            return;

        sim.Motor.ShowMessage(name, LookBannerTicks);
        TryRecordCityAutomapNote(tile, name);
    }

    private string ResolveCityBuildingLookName(Vec2i tile)
    {
        var buildings = session.Geography.CityBuildings;

        for (var i = 0; i < buildings.Count; i++)
        {
            var b = buildings[i];

            if (b.Tile != tile || string.IsNullOrWhiteSpace(b.GeneratedName))
                continue;

            if (b.BuildingKind is WorldGeography.BuildingKindTavern
                or WorldGeography.BuildingKindTemple
                or WorldGeography.BuildingKindEquipmentStore)
            {
                if (b.BuildingKind == WorldGeography.BuildingKindEquipmentStore)
                    session.Geography.Place.LastWayTile = b.Tile;

                return b.GeneratedName;
            }
        }

        var inf = sim.Grid.Meta.Inf;

        if (inf == null || inf.Metadata.MenuTextureIds.Length <= MagesGuildMenuSlot)
            return string.Empty;

        var wallId = sim.Grid.GetWall(tile.X, tile.Y) & 0x3F;
        return wallId == inf.Metadata.MenuTextureIds[MagesGuildMenuSlot]
            ? content.Catalog.Tables.Domains.UiScreens.PlayUi.Hud.LookMagesGuildName
            : string.Empty;
    }

    private void TryRecordCityAutomapNote(Vec2i tile, string noteText)
    {
        if (sim.Grid.Annotations.AutomapNotes.ContainsKey(tile)
            || sim.Grid.Annotations.AutomapNotes.Count >= LevelVoxelGrid.MaxAutomapNotes)
        {
            return;
        }

        sim.Grid.Annotations.AutomapNotes[tile] = noteText;
    }
}
