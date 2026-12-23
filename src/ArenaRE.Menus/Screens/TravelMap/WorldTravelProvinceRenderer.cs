namespace ArenaRE;

/// <summary>Renders selected Tamriel province maps, settlement icons, map buttons, location markers, and hover labels.</summary>
[World]
public class WorldTravelProvinceRenderer(
    AppArenaContent content,
    AppMenuHost host,
    WorldSession session,
    WorldTravelMapRuntime runtime)
{
    private TravelMapCatalog TravelCat => content.Catalog.Tables.Domains.UiScreens.TravelMap;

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
            var replacement = isCurrentLocation
                ? WorldTravelMapRenderer.StaffMarkerColorHere
                : WorldTravelMapRenderer.StaffMarkerColorOther;
            RemapRectSingleColor(
                mapPos.X - 8, mapPos.Y - 10, 22, 17, WorldTravelMapRenderer.StaffMarkerRemapIndex, replacement);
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

        var color = isCurrentLocation
            ? WorldTravelMapRenderer.StaffMarkerColorHere
            : WorldTravelMapRenderer.StaffMarkerColorOther;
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

        host.Screen.DrawText(font, loc.Name, new(labelX + 1, labelY), WorldTravelMapRenderer.LabelShadowColor);
        host.Screen.DrawText(font, loc.Name, new(labelX, labelY), WorldTravelMapRenderer.LabelMainColor);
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
        host.Screen.FillRect(
            new(new(pos.X - hw, pos.Y - hh), new(pos.X + hw, pos.Y + hh)),
            WorldTravelMapRenderer.LabelMainColor);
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
