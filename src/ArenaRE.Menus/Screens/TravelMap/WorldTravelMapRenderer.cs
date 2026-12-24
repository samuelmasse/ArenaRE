namespace ArenaRE;

/// <summary>Renders the 320x200 Tamriel world map, outdoor tail palettes, and phase-specific travel overlays.</summary>
[World]
public class WorldTravelMapRenderer(
    AppArenaContent content,
    AppMenuHost host,
    AppScreenHandoffState handoff,
    AppTravelMapAssets travelAssets,
    WorldSession session,
    WorldTravelMapRuntime runtime,
    WorldTravelMapOverlayRenderer overlays,
    WorldTravelProvinceRenderer provinceRenderer)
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

    /// <summary>Renders the selected province map, settlement icons, buttons, markers, and hovered location label.</summary>
    public void RenderProvinceMap(bool drawDestinationBlink) => provinceRenderer.RenderProvinceMap(drawDestinationBlink);

    /// <summary>Renders the overland traveling backdrop and current horse animation frame.</summary>
    public void RenderTravelingFrame() => overlays.RenderTravelingFrame();

    /// <summary>Updates outdoor sky and street-lamp entries on a hotkey travel tail palette using post-travel clock time.</summary>
    public void ApplyOutdoorTailPalette(in TravelHotkeyTailFrame tail)
    {
        if (!tail.IsOutdoor || !content.IsLoaded)
            return;

        var skyTime = (ushort)Math.Clamp(session.Clock.SkyTime, 0, 1023);
        ApplyOutdoorTailSkyBand(in tail, skyTime);
        ApplyOutdoorTailLampColor(in tail, skyTime);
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
            provinceRenderer.RenderProvinceMap(true);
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
                RenderRefusalNotice(drawCursorPos, isFadingIn);
                break;
            case TravelPhase.WorldMap:
                RenderWorldMap();
                DrawCursorIf(!isFadingIn, drawCursorPos);
                break;
            case TravelPhase.ProvinceMap:
                provinceRenderer.RenderProvinceMap(true);
                DrawCursorIf(!isFadingIn, drawCursorPos);
                break;
            case TravelPhase.SearchInput:
                provinceRenderer.RenderProvinceMap(true);
                overlays.RenderSearchInputModal();
                DrawCursorIf(true, drawCursorPos);
                break;
            case TravelPhase.SearchList:
                provinceRenderer.RenderProvinceMap(true);
                overlays.RenderSearchListWindow();
                DrawCursorIf(true, drawCursorPos);
                break;
            case TravelPhase.UnwellConfirm:
                provinceRenderer.RenderProvinceMap(true);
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

    private void RenderRefusalNotice(Vec2i drawCursorPos, bool isFadingIn)
    {
        if (runtime.View.SelectedProvince >= 0)
            provinceRenderer.RenderProvinceMap(true);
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
    }

    private void ApplyOutdoorTailSkyBand(in TravelHotkeyTailFrame tail, ushort skyTime)
    {
        var skyAssets = content.Catalog.Tables.Domains.Media.Renderer.SkyAssets;
        var colName = tail.IsClearWeather ? skyAssets.DaytimeSky : skyAssets.DrearySky;
        var skyPal = host.Assets.TryGetPalette(colName);

        if (skyPal == null)
            return;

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

    private void ApplyOutdoorTailLampColor(in TravelHotkeyTailFrame tail, ushort skyTime)
    {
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

    private void DrawCursorIf(bool visible, Vec2i cursorPos)
    {
        if (visible && !host.Overlay.IsModernUiOwningScreen)
            host.Ui.DrawCursor(host.Screen, cursorPos);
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
}
