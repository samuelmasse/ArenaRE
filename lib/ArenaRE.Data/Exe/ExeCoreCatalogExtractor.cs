namespace ArenaRE;

/// <summary>Extracts BSA encryption, title sequence, trig tables, fonts, classes, races, and calendar catalogs.</summary>
internal class ExeCoreCatalogExtractor
{
    private const ushort DataRaceBaseAttrs = 0x3A63;
    private const ushort DataClassWeaponPtrs = 0x3C25;
    private const ushort DataClassShieldPtrs = 0x3C71;
    private const ushort DataClassMinArmor = 0x3CA4;
    private const ushort DataClassBaseXp = 0x47AE;
    private const ushort DataStatAllocRegions = 0x5312;
    private const ushort DataProvinceRegions = 0x5B80;
    private const ushort DataPortraitRegions = 0x5E90;
    private const ushort DataClassSpKind = 0x6150;
    private const ushort DataMainMenuRegions = 0x6300;
    private const int ControlRecordStride = 0x0062;
    private const ushort ControlHotkeyOffset = 0x0059;

    private const ushort DgroupPaletteName = 0x1304;
    private const ushort DgroupClassIds = 0x2A50;
    private const ushort DgroupClassNames = 0x2A62;
    private const ushort DgroupClassUiOrder = 0x2AEE;
    private const ushort DgroupRacePlurals = 0x2B49;
    private const ushort DgroupRaceNames = 0x2B94;
    private const ushort DgroupClassHitDie = 0x2BD5;
    private const ushort DgroupProvinceNames = 0x2F06;
    private const ushort DgroupMonthPtrs = 0x3180;
    private const ushort DgroupWeekdayPtrs = 0x3220;
    private const ushort DgroupHolidayDays = 0x33AD;
    private const ushort DgroupIntroSong = 0x4D7A;
    private const ushort DgroupOpeningStorySong = 0x4D87;
    private const ushort DgroupIntroScrollTable = 0x4D94;
    private const ushort DgroupStoryPictureTable = 0x4DA0;
    private const ushort DgroupQuoteImgName = 0x4DDD;
    private const ushort DgroupScrollMovieName = 0x4DE7;
    private const ushort DgroupMenuImgName = 0x4E0D;
    private const ushort DgroupIntroMovieName = 0x4E23;
    private const ushort DgroupTitleImgName = 0x4E2D;
    private const ushort DgroupOrdinals = 0x4FE6;
    private const ushort DgroupBsaEncryptedExts = 0x9188;
    private const ushort DgroupBsaXorKey = 0x91A4;
    private const ushort DgroupBsaArchiveName = 0x91FA;
    private const ushort DgroupSinTable = 0xB03C;
    private const ushort DgroupCosTable = 0xB13C;

    private const int ClassCount = 18;
    private const int RaceCount = 8;
    private const int TitleHoldRetraces = 0x0118;
    private const int QuoteHoldRetraces = 0x01A4;
    private const int IntroScrollCount = 3;
    private const int StoryPictureCount = 9;
    private const int TrigTableEntries = 512;

    internal string ExtractBsaArchiveName(AcdImage image) => image.ReadCString(AcdImage.DgroupSegment, DgroupBsaArchiveName);

    internal BsaEncryptionConfig ExtractBsaEncryption(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var ext0 = image.ReadCString(dg, DgroupBsaEncryptedExts);
        var ext1 = image.ReadCString(dg, (ushort)(DgroupBsaEncryptedExts + 4));
        return new([ext0, ext1], image.ReadBytes(dg, DgroupBsaXorKey, 8));
    }

    internal TitleSequenceCatalog ExtractTitleSequence(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        return new(
            image.ReadCString(dg, DgroupIntroMovieName),
            image.ReadCString(dg, DgroupIntroSong),
            image.ReadCString(dg, DgroupTitleImgName),
            image.ReadCString(dg, DgroupQuoteImgName),
            image.ReadCString(dg, DgroupScrollMovieName),
            image.ReadCString(dg, DgroupMenuImgName),
            image.ReadCString(dg, DgroupOpeningStorySong),
            image.ReadCString(dg, DgroupPaletteName),
            TitleHoldRetraces,
            QuoteHoldRetraces,
            ExtractSlideTable(image, DgroupIntroScrollTable, IntroScrollCount),
            ExtractSlideTable(image, DgroupStoryPictureTable, StoryPictureCount),
            ExtractMainMenuRegions(image));
    }

    internal ArenaTrigTables ExtractTrigTables(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        return new(
            image.ReadI16Array(dg, DgroupCosTable, TrigTableEntries),
            image.ReadI16Array(dg, DgroupSinTable, TrigTableEntries));
    }

    internal CharacterCatalog ExtractCharacters(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var classes = ExtractClasses(image);
        var alphaOrder = new List<int>(ClassCount);

        for (var i = 0; i < ClassCount; i++)
            alphaOrder.Add(image.ReadU8(dg, (ushort)(DgroupClassUiOrder + i)) & 0x1F);

        var races = ExtractRaces(image);
        var statRegions = ExeReadHelpers.ReadControlRegionBounds(image, DataStatAllocRegions, 11);
        var portraitRegions = ExeReadHelpers.ReadControlRegionBounds(image, DataPortraitRegions, 2);
        return new(classes, alphaOrder, races, statRegions, portraitRegions);
    }

    internal CalendarCatalog ExtractCalendar(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        return new(
            image.ReadNearPtrStrings(dg, DgroupMonthPtrs, 12),
            image.ReadNearPtrStrings(dg, DgroupWeekdayPtrs, 7),
            image.ReadNearPtrStrings(dg, DgroupOrdinals, 10),
            image.ReadI16Array(dg, DgroupHolidayDays, 15));
    }

    internal List<string> ExtractFontNames(AcdImage image)
    {
        var dgroup = image.ReadSlice(
            AcdImage.DgroupSegment,
            0,
            AcdImage.ExpectedUnpackedLength - AcdImage.LinearOffset(AcdImage.DgroupSegment, 0));
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < dgroup.Length - 4; i++)
        {
            if (dgroup[i] != (byte)'.' || !IsDatExtension(dgroup, i))
                continue;

            var start = i - 1;

            while (start >= 0 && IsFilenameChar(dgroup[start]))
                start--;

            start++;
            var candidate = Encoding.ASCII.GetString(dgroup.Slice(start, i + 4 - start));

            if (IsFontFilename(candidate) && seen.Add(candidate))
                names.Add(candidate);
        }

        return names;
    }

    private static List<ClassDef> ExtractClasses(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort ds = AcdImage.DataSegment;
        var classNames = image.ReadNullSeparatedStrings(dg, DgroupClassNames, ClassCount);
        var classes = new List<ClassDef>(ClassCount);

        for (var i = 0; i < ClassCount; i++)
        {
            var classId = image.ReadU8(dg, (ushort)(DgroupClassIds + i));
            int hitDie = image.ReadU8(dg, (ushort)(DgroupClassHitDie + i));
            var spKind = image.ReadU8(ds, (ushort)(DataClassSpKind + i));
            var baseXp = image.ReadU16(ds, (ushort)(DataClassBaseXp + i * 2));
            var minArmor = image.ReadU8(ds, (ushort)(DataClassMinArmor + i));
            var weaponPtr = image.ReadU16(ds, (ushort)(DataClassWeaponPtrs + i * 2));
            var shieldPtr = image.ReadU16(ds, (ushort)(DataClassShieldPtrs + i * 2));
            var weapons = weaponPtr == 0 ? [] : ExeReadHelpers.ReadTerminatedByteList(image, ds, weaponPtr);
            var shields = shieldPtr == 0 ? [] : ExeReadHelpers.ReadTerminatedByteList(image, ds, shieldPtr);
            classes.Add(new(
                i,
                classId,
                classNames[i],
                hitDie,
                spKind,
                baseXp,
                minArmor,
                (classId & 0x20) != 0,
                (classId & 0x40) != 0,
                (classId & 0x80) != 0,
                weapons,
                shields));
        }

        return classes;
    }

    private static List<RaceDef> ExtractRaces(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort ds = AcdImage.DataSegment;
        var names = image.ReadNullSeparatedStrings(dg, DgroupRaceNames, RaceCount);
        var plurals = image.ReadNullSeparatedStrings(dg, DgroupRacePlurals, RaceCount);
        var provinces = image.ReadNullSeparatedStrings(dg, DgroupProvinceNames, RaceCount + 1);
        var bounds = ExeReadHelpers.ReadControlRegionBounds(image, DataProvinceRegions, RaceCount);
        var races = new List<RaceDef>(RaceCount);

        for (var i = 0; i < RaceCount; i++)
        {
            var male = image.ReadBytes(ds, (ushort)(DataRaceBaseAttrs + i * 16), 8);
            var female = image.ReadBytes(ds, (ushort)(DataRaceBaseAttrs + i * 16 + 8), 8);
            races.Add(new(i, names[i], plurals[i], provinces[i], male, female, bounds[i]));
        }

        return races;
    }

    private static List<DissolveSlideEntry> ExtractSlideTable(AcdImage image, ushort tableOffset, int count)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var entries = new List<DissolveSlideEntry>(count);

        for (var i = 0; i < count; i++)
        {
            var entryOffset = (ushort)(tableOffset + i * 4);
            var nameOffset = image.ReadU16(dg, entryOffset);
            var holdRetraces = image.ReadU16(dg, (ushort)(entryOffset + 2));
            var baseName = image.ReadCString(dg, nameOffset);
            entries.Add(new(ApplySlideDigit(baseName, i + 1), holdRetraces));
        }

        return entries;
    }

    private static string ApplySlideDigit(string templateName, int oneBasedIndex)
    {
        var dot = templateName.IndexOf('.');

        if (dot <= 0)
            return templateName;

        var digitPos = dot - 1;
        var chars = templateName.ToCharArray();

        if (chars[digitPos] >= '0' && chars[digitPos] <= '9')
            chars[digitPos] = (char)('0' + oneBasedIndex);

        return new(chars);
    }

    private static List<TitleMenuRegion> ExtractMainMenuRegions(AcdImage image)
    {
        var bounds = ExeReadHelpers.ReadControlRegionBounds(image, DataMainMenuRegions, 3);
        var regions = new List<TitleMenuRegion>(3);

        for (var i = 0; i < 3; i++)
        {
            var off = (ushort)(DataMainMenuRegions + i * ControlRecordStride);
            var hotkey = (char)image.ReadU8(AcdImage.DataSegment, (ushort)(off + ControlHotkeyOffset));
            regions.Add(new((MainMenuAction)i, bounds[i], hotkey));
        }

        return regions;
    }

    private static bool IsDatExtension(ReadOnlySpan<byte> bytes, int dotIndex) =>
        dotIndex + 4 <= bytes.Length
        && (bytes[dotIndex + 1] == (byte)'D' || bytes[dotIndex + 1] == (byte)'d')
        && (bytes[dotIndex + 2] == (byte)'A' || bytes[dotIndex + 2] == (byte)'a')
        && (bytes[dotIndex + 3] == (byte)'T' || bytes[dotIndex + 3] == (byte)'t')
        && (dotIndex + 4 == bytes.Length || bytes[dotIndex + 4] == 0);

    private static bool IsFilenameChar(byte value) =>
        (value >= (byte)'A' && value <= (byte)'Z')
        || (value >= (byte)'a' && value <= (byte)'z')
        || (value >= (byte)'0' && value <= (byte)'9')
        || value == (byte)'_';

    private static bool IsFontFilename(string name) =>
        name.Contains("FNT", StringComparison.OrdinalIgnoreCase)
        || name.Contains("FONT", StringComparison.OrdinalIgnoreCase);
}
