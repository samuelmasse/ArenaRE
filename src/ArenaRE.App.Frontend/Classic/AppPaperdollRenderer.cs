namespace ArenaRE;

/// <summary>Classic 320x200 character paperdoll and HUD portrait compositor.</summary>
[App]
public class AppPaperdollRenderer(AppArenaContent content, AppAssetCache assets)
{
    private const int ArmorLocationCount = 7;
    private const byte NoMaterialRecolorByte = 0xFF;
    private const byte EquipItemGreavesType = 2;
    private const byte EquipItemHelmetType = 5;
    private const int RaceRedguard = 1;
    private const int RaceDarkElf = 3;
    private const int RaceHighElf = 4;
    private const int RaceArgonian = 7;
    private const ushort StatusOverlayMask = 0b0000_0000_0100_0111;
    private const ushort StatusPoisonBit = 0b0000_0000_0000_0010;
    private const ushort StatusCurseBit = 0b0000_0000_0000_0100;

    /// <summary>Renders body backdrop, face, base clothes, equipped gear, and optional uniform AC numbers.</summary>
    public void DrawPaperdoll(
        ClassicFramebuffer fb,
        int raceIndex,
        bool isFemale,
        bool isCaster,
        int faceIndex,
        ReadOnlySpan<PaperdollEquipEntry> equipped,
        bool drawAcNumbers,
        int baseArmorClass,
        ArenaFont? acFont)
    {
        Span<int> uniformAcs = stackalloc int[ArmorLocationCount];
        uniformAcs.Fill(baseArmorClass);
        DrawPaperdollInternal(fb, raceIndex, isFemale, isCaster, faceIndex, equipped, drawAcNumbers, uniformAcs, acFont, true);
    }

    /// <summary>Renders paperdoll layers over an existing backdrop without clearing the framebuffer first.</summary>
    public void DrawPaperdollOverBackdrop(
        ClassicFramebuffer fb,
        int raceIndex,
        bool isFemale,
        bool isCaster,
        int faceIndex,
        ReadOnlySpan<PaperdollEquipEntry> equipped,
        bool drawAcNumbers,
        int baseArmorClass,
        ArenaFont? acFont)
    {
        Span<int> uniformAcs = stackalloc int[ArmorLocationCount];
        uniformAcs.Fill(baseArmorClass);
        DrawPaperdollInternal(fb, raceIndex, isFemale, isCaster, faceIndex, equipped, drawAcNumbers, uniformAcs, acFont, false);
    }

    /// <summary>Renders body, face, base clothes, equipped gear, helmet overlays, recoloring, and 7-location AC numbers.</summary>
    public void DrawPaperdoll(
        ClassicFramebuffer fb,
        int raceIndex,
        bool isFemale,
        bool isCaster,
        int faceIndex,
        ReadOnlySpan<PaperdollEquipEntry> equipped,
        bool drawAcNumbers,
        ReadOnlySpan<int> armorClasses,
        ArenaFont? acFont) =>
        DrawPaperdollInternal(fb, raceIndex, isFemale, isCaster, faceIndex, equipped, drawAcNumbers, armorClasses, acFont, true);

    private void DrawPaperdollInternal(
        ClassicFramebuffer fb,
        int raceIndex,
        bool isFemale,
        bool isCaster,
        int faceIndex,
        ReadOnlySpan<PaperdollEquipEntry> equipped,
        bool drawAcNumbers,
        ReadOnlySpan<int> armorClasses,
        ArenaFont? acFont,
        bool clearBeforeDraw)
    {
        var paperdollTables = content.Catalog.Tables.Domains.Media.Paperdoll;
        var race = Math.Clamp(raceIndex, 0, 7);
        var bg = assets.TryGetImage(isFemale ? $"CHRBKF0{race}.IMG" : $"CHARBK0{race}.IMG");
        var pal = assets.TryGetPalette("CHARSHT.COL") ?? bg?.Palette ?? assets.WorldPalette;

        if (pal != null)
            fb.SetPalette(pal);

        if (clearBeforeDraw)
            fb.Clear(0);

        if (bg != null)
            fb.DrawImage(bg);

        if (!ClassicPaperdollMath.HasEquippedArmorSlot(equipped, EquipItemHelmetType))
            DrawEmbeddedFace(fb, race, isFemale, faceIndex);

        var pants = assets.TryGetImage(isFemale ? "FPANTS.IMG" : "MPANTS.IMG");

        if (pants != null)
            fb.DrawImage(pants);

        var equipCif = assets.TryGetCif(isFemale ? "1EQUIP.CIF" : "0EQUIP.CIF");
        DrawEquippedSlotPass(fb, equipCif, equipped, race, isFemale, true, paperdollTables);

        var shirt = TryGetShirtImage(isFemale, isCaster);

        if (shirt != null)
            fb.DrawImage(shirt);

        DrawEquippedSlotPass(fb, equipCif, equipped, race, isFemale, false, paperdollTables);

        if (drawAcNumbers && acFont != null && armorClasses.Length >= ArmorLocationCount)
            ClassicPaperdollMath.DrawPlayerArmorClass(fb, acFont, isFemale, armorClasses, paperdollTables);
    }

    /// <summary>Loads the base shirt graphic for the specified paperdoll sex and spellcasting profile.</summary>
    public ImgGraphic? TryGetShirtImage(bool isFemale, bool isCaster)
    {
        var shirtName = isFemale
            ? (isCaster ? "FRSHIRT.IMG" : "FSSHIRT.IMG")
            : (isCaster ? "MRSHIRT.IMG" : "MSSHIRT.IMG");
        return assets.TryGetImage(shirtName);
    }

    /// <summary>Draws a character face from FACES1r/FACESF1r at its embedded CIF header offset.</summary>
    public void DrawEmbeddedFace(ClassicFramebuffer fb, int raceIndex, bool isFemale, int faceIndex)
    {
        var race = Math.Clamp(raceIndex, 0, 7);
        var cif = assets.TryGetCif(isFemale ? $"FACESF1{race}.CIF" : $"FACES1{race}.CIF");

        if (cif == null || cif.Frames.Count == 0)
            return;

        var frame = cif.Frames[((faceIndex % cif.Frames.Count) + cif.Frames.Count) % cif.Frames.Count];
        fb.DrawImageAt(frame, frame.Offset, true);
    }

    /// <summary>Draws the HUD portrait and STATUS.CIF overlay at screen coordinate (14, 166).</summary>
    public void DrawHudPortrait(ClassicFramebuffer fb, int raceIndex, bool isFemale, int faceIndex, ushort statusFlags)
    {
        var race = Math.Clamp(raceIndex, 0, 7);
        var cif = assets.TryGetCif(isFemale ? $"FACESF0{race}.CIF" : $"FACES0{race}.CIF");

        if (cif != null && cif.Frames.Count > 0)
        {
            var frame = cif.Frames[((faceIndex % cif.Frames.Count) + cif.Frames.Count) % cif.Frames.Count];
            fb.DrawImageAt(frame, new(14, 166), true);
        }

        if ((statusFlags & StatusOverlayMask) == 0)
            return;

        var statusCif = assets.TryGetCif("STATUS.CIF");

        if (statusCif == null || statusCif.Frames.Count == 0)
            return;

        var frameIdx = (statusFlags & StatusPoisonBit) != 0 ? 1 : (statusFlags & StatusCurseBit) != 0 ? 2 : 0;
        fb.DrawCifFrame(statusCif, Math.Min(frameIdx, statusCif.Frames.Count - 1), new(14, 166), true);
    }

    private void DrawEquippedSlotPass(
        ClassicFramebuffer fb,
        CifGraphic? equipCif,
        ReadOnlySpan<PaperdollEquipEntry> equipped,
        int race,
        bool isFemale,
        bool greavesOnly,
        PaperdollCatalog tables)
    {
        if (equipCif == null)
            return;

        for (var i = 0; i < equipped.Length; i++)
        {
            var item = equipped[i];

            if (item.IsAccessory)
                continue;

            var isGreaves = !item.IsWeapon && item.SubType == EquipItemGreavesType;

            if (greavesOnly != isGreaves)
                continue;

            DrawWornDollItem(fb, equipCif, item, race, isFemale, tables);
        }
    }

    private void DrawWornDollItem(
        ClassicFramebuffer fb,
        CifGraphic equipCif,
        PaperdollEquipEntry item,
        int race,
        bool isFemale,
        PaperdollCatalog tables)
    {
        var frameIdx = ClassicPaperdollMath.ResolveEquipFrameIndex(item, out var armorKind);

        if ((uint)frameIdx < (uint)equipCif.Frames.Count)
        {
            var frame = equipCif.Frames[frameIdx];

            if (item.IsEnchanted && item.Material != NoMaterialRecolorByte)
            {
                ClassicPaperdollMath.DrawRecoloredDollItem(fb, frame, item.Material, tables);
                return;
            }

            fb.DrawImageAt(frame, frame.Offset, true);
        }

        var isPlainHelmet = !item.IsWeapon && !item.IsAccessory
            && (item.RawType == EquipItemHelmetType || (item.RawType == 0 && item.SubType == EquipItemHelmetType));

        if (isPlainHelmet)
            ApplyDollHelmetOverlay(fb, race, isFemale, armorKind, tables);
    }

    private void ApplyDollHelmetOverlay(
        ClassicFramebuffer fb,
        int race,
        bool isFemale,
        int armorKind,
        PaperdollCatalog tables)
    {
        if (race == RaceArgonian)
        {
            var prefix = isFemale ? "FLIZ" : "MLIZ";
            var snout = assets.TryGetImage($"{prefix}{Math.Clamp(armorKind, 0, 2)}.IMG");

            if (snout != null)
                fb.DrawImageAt(snout, snout.Offset, true);

            return;
        }

        if (race is not (RaceRedguard or RaceDarkElf or RaceHighElf))
            return;

        var tintTable = tables.HelmetTintTablesByRace[race];

        if (tintTable == null)
            return;

        Span<byte> lut = stackalloc byte[256];

        for (var i = 0; i < 256; i++)
            lut[i] = (byte)i;

        var indices = tables.HelmetTintIndices;

        for (var idx = 0; idx < indices.Length; idx++)
            lut[indices[idx]] = tintTable[idx];

        var rectX = isFemale ? 0x00EC : 0x00F4;
        var rectY = isFemale ? 0x0012 : 0x0013;
        var rectW = isFemale ? 0x000F : 0x0013;
        var rectH = isFemale ? 0x000F : 0x0017;
        ClassicPaperdollMath.RemapFramebufferRect(fb, rectX, rectY, rectW, rectH, lut);
    }
}
