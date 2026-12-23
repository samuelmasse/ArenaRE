namespace ArenaRE;

/// <summary>Renders the 320x200 Tamriel world map, province maps, settlement icons, markers, and hover labels.</summary>
[World]
public class WorldTravelMapRenderer(
    AppArenaContent content,
    AppMenuHost host,
    AppScreenHandoffState handoff,
    AppTravelMapAssets travelAssets,
    WorldSession session,
    WorldTravelMapRuntime runtime,
    WorldTravelMapOverlayRenderer overlays)
{
    /// <summary>VGA palette index for province map label shadow.</summary>
    public const byte LabelShadowColor = 0xCE;
    /// <summary>VGA palette index for province map label foreground.</summary>
    public const byte LabelMainColor = 0xDF;
    /// <summary>VGA palette index for travel map parchment dialog text.</summary>
    public const byte MapDefaultTextColor = 0xEE;
    /// <summary>VGA palette index for travel refusal dialog text.</summary>
    public const byte RefusalTextColor = 0x60;
    /// <summary>Staff dungeon marker remap pixel target.</summary>
    public const byte StaffMarkerRemapIndex = 0xDC;
    /// <summary>Staff dungeon marker remap replacement when at current location.</summary>
    public const byte StaffMarkerColorHere = 0xC2;
    /// <summary>Staff dungeon marker remap replacement for other destinations.</summary>
    public const byte StaffMarkerColorOther = 0xDF;

    private TravelMapCatalog TravelCat => content.Catalog.Tables.Domains.UiScreens.TravelMap;

    /// <summary>Uploads only the <c>TAMRIEL.MNU</c> palette to the framebuffer.</summary>
    public void ApplyWorldMapPaletteOnly() => travelAssets.ApplyWorldMapPaletteOnly();

    /// <summary>Uploads only the active province map palette to the framebuffer.</summary>
    public void ApplyProvincePaletteOnly() => travelAssets.ApplyProvincePaletteOnly(runtime.View.SelectedProvince);

    /// <summary>Updates outdoor sky and street-lamp entries on a hotkey travel tail palette using post-travel clock time.</summary>
    public void ApplyOutdoorTailPalette(in TravelHotkeyTailFrame tail)
    {
        if (!tail.IsOutdoor || !content.IsLoaded)
            return;

        var skyTime = (ushort)Math.Clamp(session.Clock.SkyTime, 0, 1023);
        var skyAssets = content.Catalog.Tables.Domains.Media.Renderer.SkyAssets;
        var colName = tail.IsClearWeather ? skyAssets.DaytimeSky : skyAssets.DrearySky;
        var skyPal = host.Assets.TryGetPalette(colName);

        if (skyPal != null)
        {
            var windowOff = skyTime > LevelSkyConstants.SunriseSkyTime && skyTime < LevelSkyConstants.SunsetSkyTime
                ? ((skyTime - LevelSkyConstants.SunriseSkyTime) >> 1) * 3
                : 0;
            var baseOff = Math.Min(windowOff, LevelSkyConstants.SkyColorTableBytes);

            for (var i = 0; i < LevelSkyConstants.SkyPaletteEntryCount; i++)
            {
                var src = (baseOff + i * 3) % LevelSkyConstants.SkyColorTableBytes;
                var dst = (LevelSkyConstants.SkyPaletteStartIndex + i) * 3;
                tail.PaletteRgb6[dst] = skyPal.Rgb6[src];
                tail.PaletteRgb6[dst + 1] = skyPal.Rgb6[src + 1];
                tail.PaletteRgb6[dst + 2] = skyPal.Rgb6[src + 2];
            }
        }

        const int lampOff = LevelSkyConstants.StreetLampPaletteIndex * 3;

        if (skyTime < LevelSkyConstants.SunriseSkyTime || skyTime > LevelSkyConstants.SunsetSkyTime)
        {
            tail.PaletteRgb6[lampOff] = 0x3F;
            tail.PaletteRgb6[lampOff + 1] = 0x29;
            tail.PaletteRgb6[lampOff + 2] = 0x00;
        }
        else if (skyTime < LevelSkyConstants.DayStartSkyTime || skyTime > LevelSkyConstants.DayEndSkyTime)
        {
            var isDusk = skyTime > LevelSkyConstants.DayEndSkyTime;
            var stepIndex = Math.Clamp(
                isDusk ? (LevelSkyConstants.SunsetSkyTime - skyTime) : (skyTime - LevelSkyConstants.SunriseSkyTime),
                0,
                15);
            var lampRgb = content.Catalog.Tables.Domains.Media.Renderer.Lighting.TwilightLampRgb6;
            tail.PaletteRgb6[lampOff] = lampRgb[stepIndex * 3];
            tail.PaletteRgb6[lampOff + 1] = lampRgb[stepIndex * 3 + 1];
            tail.PaletteRgb6[lampOff + 2] = lampRgb[stepIndex * 3 + 2];
        }
        else
        {
            tail.PaletteRgb6[lampOff] = tail.IsOutdoorFog ? (byte)0x22 : (byte)0x00;
            tail.PaletteRgb6[lampOff + 1] = tail.IsOutdoorFog ? (byte)0x22 : (byte)0x00;
            tail.PaletteRgb6[lampOff + 2] = tail.IsOutdoorFog ? (byte)0x25 : (byte)0x00;
        }
    }

    /// <summary>Renders cleared black VRAM while applying the active world, province, or 3D level palette.</summary>
    public void RenderHoldBlackVram()
    {
        host.Screen.Clear(0);

        if (runtime.Transition.HoldWorldPalette && host.Assets.WorldPalette != null)
            host.Screen.SetPalette(host.Assets.WorldPalette);
        else if (runtime.View.Phase == TravelPhase.ProvinceMap)
            ApplyProvincePaletteOnly();
        else ApplyWorldMapPaletteOnly();
    }

    /// <summary>Renders only the clean Tamriel/Province map backdrop (no classic modals or dissolves) for Modern UI.</summary>
    public void RenderCleanMapForModern()
    {
        if (runtime.View.Phase is TravelPhase.ProvinceMap or TravelPhase.SearchInput
            or TravelPhase.SearchList or TravelPhase.JourneySummary or TravelPhase.UnwellConfirm)
            RenderProvinceMap(true);
        else if (runtime.View.Phase is TravelPhase.WorldMap or TravelPhase.RefusalNotice)
            RenderWorldMap();
        else RenderActivePhase(runtime.View.CursorPos, false, false);
    }

    /// <summary>Renders the active non-dissolve travel phase and cursor into the classic framebuffer.</summary>
    public void RenderActivePhase(Vec2i drawCursorPos, bool isFadingIn, bool isBlackHold)
    {
        switch (runtime.View.Phase)
        {
            case TravelPhase.RefusalNotice:
                if (runtime.View.SelectedProvince >= 0)
                    RenderProvinceMap(true);
                else RenderWorldMap();

                host.Ui.DrawMessageBox(
                    host.Screen,
                    host.Ui.ParchTiles,
                    runtime.View.SelectedProvince >= 0 ? host.Ui.ArenaFont : host.Ui.FontA,
                    runtime.Modal.NoticeText,
                    runtime.View.SelectedProvince >= 0 ? MapDefaultTextColor : RefusalTextColor,
                    5,
                    true,
                    true,
                    0,
                    0,
                    0,
                    ClassicFramebuffer.Height);
                DrawCursorIf(!isFadingIn, drawCursorPos);
                break;
            case TravelPhase.WorldMap:
                RenderWorldMap();
                DrawCursorIf(!isFadingIn, drawCursorPos);
                break;
            case TravelPhase.ProvinceMap:
                RenderProvinceMap(true);
                DrawCursorIf(!isFadingIn, drawCursorPos);
                break;
            case TravelPhase.SearchInput:
                RenderProvinceMap(true);
                overlays.RenderSearchInputModal();
                DrawCursorIf(true, drawCursorPos);
                break;
            case TravelPhase.SearchList:
                RenderProvinceMap(true);
                overlays.RenderSearchListWindow();
                DrawCursorIf(true, drawCursorPos);
                break;
            case TravelPhase.UnwellConfirm:
                RenderProvinceMap(true);
                overlays.RenderUnwellConfirmMenu();
                DrawCursorIf(true, drawCursorPos);
                break;
            case TravelPhase.Traveling:
                overlays.RenderTravelingFrame();
                break;
            case TravelPhase.ArrivalNotice:
                overlays.RenderArrivalNotice();
                DrawCursorIf(true, drawCursorPos);
                break;
            case TravelPhase.DungeonSplash:
                overlays.RenderDungeonSplash();
                DrawCursorIf(!isFadingIn && !isBlackHold, drawCursorPos);
                break;
        }
    }

    private void DrawCursorIf(bool visible, Vec2i cursorPos)
    {
        if (visible && !host.Overlay.IsModernUiOwningScreen)
            host.Ui.DrawCursor(host.Screen, cursorPos);
    }

    /// <summary>Renders the selected province map, settlement icons, buttons, markers, and hovered location label.</summary>
    public void RenderProvinceMap(bool drawDestinationBlink)
    {
        var provIdx = Math.Clamp(runtime.View.SelectedProvince, 0, WorldTravelLocationRules.ImperialProvinceIndex);
        var imgName = MainQuestCatalog.ProvinceMapImages[provIdx];
        var bg = host.Assets.TryGetImage(imgName) ?? host.Assets.TryGetImage(TravelCat.Assets.TamrielMnuName);

        if (bg != null)
        {
            if (bg.Palette != null)
                host.Screen.SetPalette(bg.Palette);

            host.Screen.DrawImage(bg);
        }

        var prov = GetProvinceData(provIdx);

        if (prov != null)
            DrawProvinceMapIcons(prov.Value, provIdx);

        var mapBtns = host.Assets.TryGetImage(TravelCat.Assets.MapBtnsMnuName);

        if (mapBtns != null)
            host.Screen.DrawImageAt(mapBtns, mapBtns.Offset, true);

        if (prov == null)
            return;

        DrawCurrentLocationMarker(provIdx);
        DrawHoveredLocationLabel(prov.Value);
        DrawDestinationBlinkMarker(provIdx, drawDestinationBlink);
    }

    private void RenderWorldMap()
    {
        host.Screen.Clear(0);
        var map = host.Assets.TryGetImage(TravelCat.Assets.TamrielMnuName);

        if (map != null)
        {
            if (map.Palette != null)
                host.Screen.SetPalette(map.Palette);

            host.Screen.DrawImage(map);
            ApplyPendingSavedHudBorderPatch();
        }

        var outProv = host.Assets.TryGetCif(TravelCat.Assets.ProvinceOutlineCifName);
        var currentProv = Math.Clamp(session.Geography.Location.ProvinceIndex, 0, WorldTravelLocationRules.ImperialProvinceIndex);

        if (outProv != null && (uint)currentProv < (uint)outProv.Frames.Count)
            host.Screen.DrawImage(outProv.Frames[currentProv]);
    }

    private void ApplyPendingSavedHudBorderPatch()
    {
        if (host.IsModernUiActive
            || handoff.PendingTravelCursorHandoff is not { SavedHudCursorPatch: { } patch, SavedHudCursorPos: var pos })
        {
            return;
        }

        var pixels = host.Screen.Pixels;

        for (var py = 0; py < 16; py++)
        {
            var dy = pos.Y + py;

            if ((uint)dy >= ClassicFramebuffer.Height)
                continue;

            for (var px = 0; px < 16; px++)
            {
                var dx = pos.X + px;

                if ((uint)dx >= ClassicFramebuffer.Width)
                    continue;

                var dstIdx = dy * ClassicFramebuffer.Width + dx;

                if (pixels[dstIdx] == 0)
                    pixels[dstIdx] = patch[py * 16 + px];
            }
        }
    }

    private void DrawProvinceMapIcons(ProvinceRecord prov, int provIdx)
    {
        var icons = TravelCat.Icons;
        var cityIcon = host.Assets.TryGetImage(icons.CityIconName);
        var townIcon = host.Assets.TryGetImage(icons.TownIconName);
        var villageIcon = host.Assets.TryGetImage(icons.VillageIconName);
        var dungeonIcon = host.Assets.TryGetImage(icons.DungeonIconName);
        var staffDungeonCif = host.Assets.TryGetCif(TravelCat.Assets.StaffDungeonCifName);
        var locs = prov.Locations;
        var cityLimit = provIdx == WorldTravelLocationRules.ImperialProvinceIndex ? 1 : 8;

        for (var i = 0; i < cityLimit && i < locs.Count; i++)
            DrawCenteredIcon(cityIcon, locs[i].Position, 16, 11);

        for (var i = WorldTravelLocationRules.ProvincePlaceCount + 1; i < locs.Count; i++)
        {
            if ((locs[i].Flags & WorldTravelLocationRules.DungeonKnownBit) != 0)
                DrawCenteredIcon(dungeonIcon, locs[i].Position, 14, 8);
        }

        if (locs.Count > WorldTravelLocationRules.ProvincePlaceCount
            && (locs[WorldTravelLocationRules.ProvincePlaceCount].Flags & WorldTravelLocationRules.DungeonKnownBit) != 0)
        {
            if (staffDungeonCif != null && (uint)provIdx < (uint)staffDungeonCif.Frames.Count)
                host.Screen.DrawImage(staffDungeonCif.Frames[provIdx]);
            else DrawCenteredIcon(dungeonIcon, locs[WorldTravelLocationRules.ProvincePlaceCount].Position, 14, 8);
        }

        if (provIdx != WorldTravelLocationRules.ImperialProvinceIndex)
        {
            for (var i = 8; i < 16 && i < locs.Count; i++)
                DrawCenteredIcon(townIcon, locs[i].Position, 9, 10);

            for (var i = 16; i < WorldTravelLocationRules.ProvincePlaceCount && i < locs.Count; i++)
                DrawCenteredIcon(villageIcon, locs[i].Position, 8, 8);
        }
    }

    private void DrawCurrentLocationMarker(int provIdx)
    {
        var geo = session.Geography;

        if (provIdx != geo.Location.ProvinceIndex)
            return;

        var outMarker = host.Assets.TryGetCif(TravelCat.Assets.OutMarkerName);
        var hereCoords = WorldTravelLocationRules.ResolveCurrentLocationCoords(geo, session.ActiveCityData);
        DrawMapMarker(hereCoords, geo.Location.LocationKind, geo.Location.LocationId, true, outMarker);
    }

    private void DrawDestinationBlinkMarker(int provIdx, bool drawDestinationBlink)
    {
        if (!drawDestinationBlink
            || !runtime.Destination.Chosen
            || (runtime.View.BlinkCounter & 3) == 0
            || provIdx != runtime.Destination.Province)
        {
            return;
        }

        var geo = session.Geography;
        var blinkMarker = host.Assets.TryGetCif(TravelCat.Assets.BlinkMarkerName);
        var isHere = runtime.Destination.Province == geo.Location.ProvinceIndex
            && runtime.Destination.LocationIdx == (geo.Location.LocationId & 0xFF);
        DrawMapMarker(
            runtime.Destination.LocalPos, runtime.Destination.Kind, runtime.Destination.LocationIdx, isHere, blinkMarker);
    }

    private void DrawMapMarker(Vec2i mapPos, int locationKind, int pickIndex, bool isCurrentLocation, CifGraphic? markerCif)
    {
        if (locationKind == WorldGeography.LocationKindDungeon && (pickIndex % 64) == 32)
        {
            var replacement = isCurrentLocation ? StaffMarkerColorHere : StaffMarkerColorOther;
            RemapRectSingleColor(mapPos.X - 8, mapPos.Y - 10, 22, 17, StaffMarkerRemapIndex, replacement);
            return;
        }

        if (markerCif != null && (uint)locationKind < (uint)markerCif.Frames.Count)
        {
            var frame = markerCif.Frames[locationKind];
            var drawX = mapPos.X - (frame.Size.X >> 1);
            var drawY = mapPos.Y - (frame.Size.Y >> 1);
            host.Screen.DrawBufferAt(frame.Pixels, frame.Size, new(drawX, drawY), true);
            return;
        }

        var color = isCurrentLocation ? StaffMarkerColorHere : StaffMarkerColorOther;
        host.Screen.DrawRect(new(new(mapPos.X - 5, mapPos.Y - 5), new(mapPos.X + 6, mapPos.Y + 6)), color);
    }

    private void DrawHoveredLocationLabel(ProvinceRecord prov)
    {
        var font = host.Ui.ArenaFont;
        var isImperial = runtime.View.SelectedProvince == WorldTravelLocationRules.ImperialProvinceIndex;
        var labelLocIdx = isImperial ? 0 : runtime.View.HoveredLocationIdx;

        if (font == null || (uint)labelLocIdx >= (uint)prov.Locations.Count)
            return;

        var loc = prov.Locations[labelLocIdx];

        if (string.IsNullOrWhiteSpace(loc.Name))
            return;

        var dosLabelKind = runtime.View.HoveredLocationIdx >= WorldTravelLocationRules.ProvincePlaceCount ? 3
            : runtime.View.HoveredLocationIdx >= 16 ? 2
            : runtime.View.HoveredLocationIdx < 8 ? 1 : 0;
        var labelAbove = TravelCat.Icons.LabelAboveOffsets[Math.Clamp(dosLabelKind, 0, 3)];
        var halfW = font.MeasureText(loc.Name) >> 1;
        var labelX = loc.Position.X - halfW;
        var labelY = loc.Position.Y - labelAbove;

        if (labelY < 0)
            labelY = 2;

        if (labelX < 0)
            labelX = 2;
        else
        {
            var evenW = halfW << 1;

            if (labelX + evenW >= ClassicFramebuffer.Width)
                labelX = 0x013E - evenW;
        }

        host.Screen.DrawText(font, loc.Name, new(labelX + 1, labelY), LabelShadowColor);
        host.Screen.DrawText(font, loc.Name, new(labelX, labelY), LabelMainColor);
    }

    private void DrawCenteredIcon(ImgGraphic? icon, Vec2i pos, int fallbackW, int fallbackH)
    {
        if (icon != null)
        {
            host.Screen.DrawImageAt(icon, new(pos.X - (icon.Size.X >> 1), pos.Y - (icon.Size.Y >> 1)), true);
            return;
        }

        var hw = fallbackW >> 1;
        var hh = fallbackH >> 1;
        host.Screen.FillRect(new(new(pos.X - hw, pos.Y - hh), new(pos.X + hw, pos.Y + hh)), LabelMainColor);
    }

    private void RemapRectSingleColor(int x, int y, int width, int height, byte targetColor, byte replacementColor)
    {
        var pixels = host.Screen.Pixels;
        var minX = Math.Clamp(x, 0, ClassicFramebuffer.Width);
        var maxX = Math.Clamp(x + width, 0, ClassicFramebuffer.Width);
        var minY = Math.Clamp(y, 0, ClassicFramebuffer.Height);
        var maxY = Math.Clamp(y + height, 0, ClassicFramebuffer.Height);

        for (var py = minY; py < maxY; py++)
        {
            var rowOff = py * ClassicFramebuffer.Width;

            for (var px = minX; px < maxX; px++)
            {
                if (pixels[rowOff + px] == targetColor)
                    pixels[rowOff + px] = replacementColor;
            }
        }
    }

    private ProvinceRecord? GetProvinceData(int provinceIndex)
    {
        var table = session.ActiveCityData;
        return table != null && (uint)provinceIndex < (uint)table.Provinces.Count ? table.Provinces[provinceIndex] : null;
    }
}
