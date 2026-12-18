namespace ArenaRE;

/// <summary>Loads and caches character creation .DFA animations, backdrops, and Tamriel 1-bit province hit-masks.</summary>
[App]
public class AppCharCreationAssets(AppArenaContent content, AppMenuHost host)
{
    private CharCreationDfaSet dfas;
    private ProvinceHitMaskTable hitMasks;
    private bool initialized;

    /// <summary>Gets the Tamriel parchment unroll roller animation if present.</summary>
    public DfaGraphic? TopUnrollDfa
    {
        get
        {
            EnsureLoaded();
            return dfas.TopUnroll;
        }
    }

    /// <summary>Gets the first quiz parchment roller animation (<c>SCROLL01.DFA</c>) if present.</summary>
    public DfaGraphic? QuizRoller0Dfa
    {
        get
        {
            EnsureLoaded();
            return dfas.QuizRoller0;
        }
    }

    /// <summary>Gets the second quiz parchment roller animation (<c>SCROLL02.DFA</c>) if present.</summary>
    public DfaGraphic? QuizRoller1Dfa
    {
        get
        {
            EnsureLoaded();
            return dfas.QuizRoller1;
        }
    }

    /// <summary>Gets whether the Tamriel map unroll roller animation is available.</summary>
    public bool HasProvinceUnrollDfa
    {
        get
        {
            EnsureLoaded();
            return dfas.TopUnroll != null && dfas.TopUnroll.Frames.Count > 0;
        }
    }

    /// <summary>Gets the frame count of optional <c>SCROLL.DFA</c>, or 0 when absent.</summary>
    public int GenericScrollDfaFrameCount
    {
        get
        {
            EnsureLoaded();
            return dfas.GenericScroll != null ? dfas.GenericScroll.Frames.Count : 0;
        }
    }

    /// <summary>Gets whether the animated class quiz scroll rollers are available.</summary>
    public bool HasQuizRollerDfas
    {
        get
        {
            EnsureLoaded();
            return dfas.QuizRoller0 != null && dfas.QuizRoller0.Frames.Count > 0;
        }
    }

    /// <summary>Hit-tests Tamriel province 0..7 at classic coordinate <paramref name="point"/> using embedded 1-bit masks.</summary>
    public int HitTestProvince(Vec2i point)
    {
        EnsureLoaded();

        if (!content.IsLoaded)
            return -1;

        var races = content.Catalog.Characters.Races;
        var hit = -1;

        for (var i = 0; i < races.Count; i++)
        {
            var bounds = races[i].ProvinceMapBounds;

            if (!AppMenuHost.ContainsInclusive(bounds, point))
                continue;

            if (HitTestProvinceMask(i, bounds, point))
                hit = i;
        }

        return hit;
    }

    /// <summary>Draws the <c>STARTGAM.MNU</c> backdrop and applies its palette.</summary>
    public void DrawStartBackdrop()
    {
        var assetNames = content.Catalog.Tables.Domains.UiScreens.CharCreation.Assets;
        var bg = host.Assets.TryGetImage(assetNames.StartGameImageName)
            ?? host.Assets.TryGetImage("STARTGAM.MNU")
            ?? host.Assets.TryGetImage("MENU.IMG");

        if (bg != null)
        {
            ApplyImagePalette(bg);
            host.Screen.DrawImage(bg);
        }
        else if (host.Assets.WorldPalette != null)
            host.Screen.SetPalette(host.Assets.WorldPalette);
    }

    /// <summary>Draws the <c>TAMRIEL.MNU</c> map backdrop, <c>NOEXIT.IMG</c>, and optional province highlight.</summary>
    public void DrawProvinceMapBase(int hoveredProvince)
    {
        var assetNames = content.Catalog.Tables.Domains.UiScreens.CharCreation.Assets;
        var map = host.Assets.TryGetImage(assetNames.ProvinceMapImageName) ?? host.Assets.TryGetImage("TAMRIEL.MNU");

        if (map != null)
        {
            ApplyImagePalette(map);
            host.Screen.DrawImage(map);
        }
        else if (host.Assets.WorldPalette != null)
            host.Screen.SetPalette(host.Assets.WorldPalette);

        var noExit = host.Assets.TryGetImage(assetNames.NoExitImageName) ?? host.Assets.TryGetImage("NOEXIT.IMG");

        if (noExit != null)
            host.Screen.DrawImageAt(noExit, new(277, 187), true);

        if (hoveredProvince >= 0)
        {
            var outProv = host.Assets.TryGetCif("OUTPROV.CIF");

            if (outProv != null && hoveredProvince < outProv.Frames.Count)
                host.Screen.DrawImage(outProv.Frames[hoveredProvince]);
        }
    }

    /// <summary>Draws one frame of optional <c>SCROLL.DFA</c> if present.</summary>
    public bool TryDrawGenericScrollFrame(int frameIndex)
    {
        EnsureLoaded();

        if (dfas.GenericScroll == null || dfas.GenericScroll.Frames.Count == 0)
            return false;

        var idx = Math.Clamp(frameIndex, 0, dfas.GenericScroll.Frames.Count - 1);
        host.Screen.DrawBufferAt(dfas.GenericScroll.Frames[idx], dfas.GenericScroll.Size, dfas.GenericScroll.Offset, true);
        return true;
    }

    /// <summary>Applies <paramref name="image"/>'s embedded palette, or falls back to the world palette.</summary>
    public void ApplyImagePalette(ImgGraphic image)
    {
        if (image.Palette != null)
            host.Screen.SetPalette(image.Palette);
        else if (host.Assets.WorldPalette != null)
            host.Screen.SetPalette(host.Assets.WorldPalette);
    }

    private bool HitTestProvinceMask(int provinceIndex, Box2i bounds, Vec2i point)
    {
        if (hitMasks.Masks == null || provinceIndex >= hitMasks.Masks.Length || hitMasks.RowBytes == null)
            return true;

        var mask = hitMasks.Masks[provinceIndex];
        var rowBytes = hitMasks.RowBytes[provinceIndex];
        var relX = point.X - bounds.Min.X;
        var relY = point.Y - bounds.Min.Y;

        if (relX < 0 || relY < 0 || rowBytes <= 0)
            return false;

        var byteIdx = relY * rowBytes + (relX >> 3);

        if ((uint)byteIdx >= (uint)mask.Length)
            return false;

        var bitMask = (byte)(0x80 >> (relX & 7));
        return (mask[byteIdx] & bitMask) != 0;
    }

    private void EnsureLoaded()
    {
        if (initialized)
            return;

        initialized = true;

        if (!content.IsLoaded)
            return;

        var assetNames = content.Catalog.Tables.Domains.UiScreens.CharCreation.Assets;
        dfas.TopUnroll = TryLoadDfa(assetNames.UnrollDfaName) ?? TryLoadDfa("SCROLL.DFA");
        dfas.GenericScroll = TryLoadDfa("SCROLL.DFA");
        dfas.QuizRoller0 = TryLoadDfa(assetNames.QuizRoller0DfaName);
        dfas.QuizRoller1 = TryLoadDfa(assetNames.QuizRoller1DfaName);
        LoadProvinceHitMasks(assetNames.ProvinceMapImageName);
    }

    private DfaGraphic? TryLoadDfa(string assetName)
    {
        if (string.IsNullOrWhiteSpace(assetName) || !content.Archive.TryReadAllBytes(assetName, out var raw))
            return null;

        return DfaGraphic.TryParse(raw, out var parsed) ? parsed : null;
    }

    private void LoadProvinceHitMasks(string mapFileName)
    {
        if (!content.Archive.TryReadAllBytes(mapFileName, out var raw)
            && !content.Archive.TryReadAllBytes("TAMRIEL.MNU", out raw))
            return;

        if (!ImgGraphic.TryParseHeadered(raw, out _, out var maskOffset))
            return;

        var races = content.Catalog.Characters.Races;
        var masks = new byte[races.Count][];
        var rowBytesTable = new int[races.Count];
        var cursor = maskOffset;

        for (var i = 0; i < races.Count; i++)
        {
            var b = races[i].ProvinceMapBounds;
            var width = Math.Max(0, b.Max.X - b.Min.X);
            var height = Math.Max(0, b.Max.Y - b.Min.Y);
            var rowBytes = (width + 7) >> 3;
            var maskBytes = rowBytes * height;

            if (cursor + maskBytes > raw.Length)
                return;

            masks[i] = raw.AsSpan(cursor, maskBytes).ToArray();
            rowBytesTable[i] = rowBytes;
            cursor += maskBytes;
        }

        hitMasks.Masks = masks;
        hitMasks.RowBytes = rowBytesTable;
    }
}
