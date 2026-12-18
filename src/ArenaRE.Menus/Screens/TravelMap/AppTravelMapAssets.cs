namespace ArenaRE;

/// <summary>Loads and caches Tamriel/province .MNU 1-bit hit masks, <c>TERRAIN.IMG</c>, and travel animation sprites.</summary>
[App]
public class AppTravelMapAssets(AppArenaContent content, AppMenuHost host)
{
    private RegionMaskEntry[] worldRegions = [];
    private RegionMaskEntry[] provButtonRegions = [];
    private byte[] terrainImgRaw = [];
    private TravelAnimAsset travelAnim;

    /// <summary>Gets the raw <c>TERRAIN.IMG</c> bytes (including its 12-byte header).</summary>
    public ReadOnlySpan<byte> TerrainImgRaw => terrainImgRaw;

    /// <summary>Gets the decoded <c>HORSE.DFA</c> overland travel animation if available.</summary>
    public DfaGraphic? TravelHorseDfa => travelAnim.HorseDfa;

    /// <summary>Gets the fallback <c>TRAVEL.CFA</c> animation if <c>HORSE.DFA</c> is unavailable.</summary>
    public CfaGraphic? TravelFallbackCfa => travelAnim.FallbackCfa;

    /// <summary>Loads the world map and province button 1-bit masks plus <c>TERRAIN.IMG</c>.</summary>
    public void LoadMenuMasksAndTerrain()
    {
        var tc = content.Catalog.Tables.Domains.UiScreens.TravelMap;
        worldRegions = ParseMnuRegions(tc.Assets.TamrielMnuName, tc.Icons.WorldWindowRects);
        provButtonRegions = ParseMnuRegions(tc.Assets.MapBtnsMnuName, tc.Icons.ProvinceWindowRects);
        terrainImgRaw = content.IsLoaded && content.Archive.TryReadAllBytes(tc.Assets.TerrainImageName, out var raw)
            ? raw
            : [];
    }

    /// <summary>Loads <c>HORSE.DFA</c> (or fallback <c>TRAVEL.CFA</c>) for overland travel playback.</summary>
    public void LoadTravelAnimationAsset()
    {
        travelAnim = default;

        if (!content.IsLoaded)
            return;

        var dfaName = content.Catalog.Tables.Domains.UiScreens.TravelMap.Assets.TravelAnimName;

        if (content.Archive.TryReadAllBytes(dfaName, out var dfaBytes) && DfaGraphic.TryParse(dfaBytes, out var horse))
        {
            travelAnim.HorseDfa = horse;
            return;
        }

        if (content.Archive.TryReadAllBytes("TRAVEL.CFA", out var cfaBytes) && CfaGraphic.TryParse(cfaBytes, out var cfa))
            travelAnim.FallbackCfa = cfa;
    }

    /// <summary>Hit-tests the 10 <c>TAMRIEL.MNU</c> regions (0..8 provinces, 9 Exit) at <paramref name="cursor"/>.</summary>
    public int HitTestWorldRegion(Vec2i cursor) => HitTestRegions(worldRegions, cursor);

    /// <summary>Hit-tests the <c>MAPBTNS.MNU</c> bottom buttons (1 Travel, 2 Exit, 3 Find) at <paramref name="cursor"/>.</summary>
    public int HitTestProvinceButton(Vec2i cursor) => HitTestRegions(provButtonRegions, cursor);

    /// <summary>Uploads only the <c>TAMRIEL.MNU</c> palette to the classic framebuffer.</summary>
    public void ApplyWorldMapPaletteOnly()
    {
        var map = host.Assets.TryGetImage(content.Catalog.Tables.Domains.UiScreens.TravelMap.Assets.TamrielMnuName);

        if (map != null && map.Palette != null)
            host.Screen.SetPalette(map.Palette);
    }

    /// <summary>Uploads only the selected province map palette to the classic framebuffer.</summary>
    public void ApplyProvincePaletteOnly(int selectedProvince)
    {
        var provIdx = Math.Clamp(selectedProvince, 0, WorldTravelLocationRules.ImperialProvinceIndex);
        var imgName = MainQuestCatalog.ProvinceMapImages[provIdx];
        var bg = host.Assets.TryGetImage(imgName)
            ?? host.Assets.TryGetImage(content.Catalog.Tables.Domains.UiScreens.TravelMap.Assets.TamrielMnuName);

        if (bg != null && bg.Palette != null)
            host.Screen.SetPalette(bg.Palette);
    }

    private RegionMaskEntry[] ParseMnuRegions(string mnuAssetName, Box2i[] rects)
    {
        var entries = new RegionMaskEntry[rects.Length];
        ReadOnlySpan<byte> maskStream = [];

        if (content.IsLoaded
            && content.Archive.TryReadAllBytes(mnuAssetName, out var raw)
            && ImgGraphic.TryParseHeadered(raw, out _, out var consumed)
            && consumed < raw.Length)
            maskStream = raw.AsSpan(consumed);

        var cursor = 0;

        for (var i = 0; i < rects.Length; i++)
        {
            var r = rects[i];
            var rowBytes = (r.Max.X + 7) >> 3;
            var maskBytes = Math.Max(0, rowBytes * r.Max.Y);
            byte[] mask = [];

            if (maskBytes > 0 && cursor + maskBytes <= maskStream.Length)
            {
                mask = maskStream.Slice(cursor, maskBytes).ToArray();
                cursor += maskBytes;
            }

            entries[i] = new(r, mask);
        }

        return entries;
    }

    private static int HitTestRegions(RegionMaskEntry[] regions, Vec2i cursor)
    {
        var hit = -1;

        for (var i = 0; i < regions.Length; i++)
        {
            if (WorldTravelLocationRules.HitTestRegionMask(cursor.X, cursor.Y, regions[i].Rect, regions[i].MaskBits))
                hit = i;
        }

        return hit;
    }
}
