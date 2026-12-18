namespace ArenaRE;

/// <summary>Extracts typed audio, paperdoll, renderer, and texture catalogs from an unpacked Arena executable.</summary>
public class ExeMediaExtractor
{
    private const ushort DgroupDefaultPaletteName = 0x1304;
    private const ushort DgroupNormalLightTableName = 0x1A6D;
    private const ushort DgroupFogLightTableName = 0x1A78;
    private const ushort DgroupGuardMurderSoundFile = 0x1A8E;
    private const ushort DgroupGuardCallSoundFile = 0x1A97;
    private const ushort DgroupEffectFlatList = 0x3B08;
    private const ushort DgroupHurtShakeHeavy = 0x3C42;
    private const ushort DgroupHurtShakeLight = 0x3C62;
    private const ushort DgroupTwilightLightLevels = 0x3D46;
    private const ushort DgroupTwilightLampColors = 0x3D66;
    private const ushort DgroupMaterialColorBases = 0x3EA0;
    private const ushort DgroupCreationSheetSong = 0x3ECF;
    private const ushort DgroupLightningFlashColors = 0x420C;
    private const ushort DgroupBoatProwImgName = 0x420F;
    private const ushort DgroupSongNight = 0x421C;
    private const ushort DgroupSongClear = 0x4226;
    private const ushort DgroupSongOvercast = 0x4233;
    private const ushort DgroupSongRain = 0x4240;
    private const ushort DgroupSongDrySnow = 0x424C;
    private const ushort DgroupSongHeavySnow = 0x4259;
    private const ushort DgroupSongWater = 0x4265;
    private const ushort DgroupSongCombat = 0x4272;
    private const ushort DgroupSongDungeon = 0x427E;
    private const ushort DgroupDitherMorningName = 0x428B;
    private const ushort DgroupDitherAfternoonName = 0x4296;
    private const ushort DgroupDrearySkyName = 0x42A2;
    private const ushort DgroupDaytimeSkyName = 0x42AD;
    private const ushort DgroupMountainSnowName = 0x42DE;
    private const ushort DgroupMountainDesertName = 0x42EB;
    private const ushort DgroupMountainTempName = 0x42F7;
    private const ushort DgroupCloudName = 0x4302;
    private const ushort DgroupTownSongNames = 0x4310;
    private const ushort DgroupFightSoundNames = 0x43D7;
    private const ushort DgroupSoundPriorities = 0x46F4;
    private const ushort DgroupIntroSong = 0x4D7A;
    private const ushort DgroupOpeningStorySong = 0x4D87;
    private const ushort DgroupAcCoordsMale = 0x5D8D;
    private const ushort DgroupAcCoordsFemale = 0x5DA9;
    private const ushort DgroupTownsfolkMenNames = 0x620A;
    private const ushort DgroupTownsfolkWomenDefaultName = 0x6231;
    private const ushort DgroupTownsfolkWomenDesertName = 0x623D;
    private const ushort DgroupTownsfolkWomenSnowName = 0x624A;
    private const ushort DgroupWeaponHandsNames = 0x674E;
    private const ushort DgroupDrawnWeaponClasses = 0x6997;
    private const ushort DgroupLookTags = 0x699A;
    private const ushort DgroupWalkTemplate = 0x69B6;
    private const ushort DgroupAttackTemplate = 0x69C3;
    private const ushort DgroupBowTemplate = 0x69D0;
    private const ushort DgroupMageAttackTemplates = 0x69DD;
    private const ushort DgroupMonkKickTemplate = 0x6A04;
    private const ushort DgroupWeaponNames = 0x6A11;
    private const ushort DgroupShieldNames = 0x6A7A;
    private const ushort DgroupFmtCreateWalls = 0x7A7E;
    private const ushort DgroupFmtDestroyWalls = 0x7A90;
    private const ushort DgroupFmtCreateFloor = 0x7AA3;
    private const ushort DgroupFmtDestroyFloor = 0x7AB6;
    private const ushort DgroupVolcanoNameList = 0x7BD3;
    private const ushort DgroupPersonBandTable = 0x7D10;
    private const ushort DgroupClimateTintDestTable = 0x7D20;
    private const ushort DgroupVisionSong = 0x809A;
    private const ushort DgroupEndSong = 0x80BD;
    private const ushort DgroupFogColRecip = 0x834A;
    private const ushort DgroupFogRayYScale = 0x8378;
    private const ushort DgroupFogCorners = 0x837C;
    private const ushort DgroupFogNoiseFileName = 0x83AE;
    private const ushort DgroupMusicPalace = 0x87B3;
    private const ushort DgroupMusicTemple = 0x87BE;
    private const ushort DgroupMusicMagic = 0x87C9;
    private const ushort DgroupMusicEquipment = 0x87D5;
    private const ushort DgroupMusicTavern = 0x87E2;
    private const ushort DgroupMusicSneaking = 0x87ED;
    private const ushort DgroupMusicSquare = 0x87FA;
    private const ushort DgroupMusicDungeon = 0x8805;
    private const ushort DgroupFlashModeNames = 0x8816;
    private const ushort DgroupWaterAnimName = 0xBA17;
    private const ushort DgroupLavaAnimName = 0xBA24;
    private const ushort DgroupAreaStarSeed = 0xCB6E;
    private const ushort DgroupRaisedTexVTable = 0xCC74;
    private const ushort DgroupRaisedTexHTable = 0xCC94;
    private const ushort DgroupProjScaleX = 0xCCF4;
    private const ushort DgroupProjScaleY = 0xCCF6;
    private const ushort DgroupWallCornerTable = 0xD74A;
    private const ushort DgroupSunAssetName = 0xD869;
    private const ushort DgroupMoon1AssetName = 0xD871;
    private const ushort DgroupMoon2AssetName = 0xD87C;
    private const ushort DgroupStarAssetName = 0xD890;
    private const ushort DgroupBoltAssetName = 0xD8A2;
    private const ushort DgroupMoonLatitudeOffset = 0xE052;
    private const ushort DgroupRainSpeedSlow = 0xE056;
    private const ushort DgroupRainSpeedMid = 0xE058;
    private const ushort DgroupRainSpeedFast = 0xE05A;
    private const ushort DgroupSnowSpeedSlow = 0xE2B6;
    private const ushort DgroupSnowSpeedMid = 0xE2B8;
    private const ushort DgroupSnowSpeedFast = 0xE2BA;
    private const ushort DataHelmetTintIndices = 0x5750;
    private const ushort DataHelmetTintTablePtrs = 0x576E;
    private const int SoundPriorityCount = 35;
    private const int HelmetTintCount = 30;
    private const int ArmorLocationCount = 7;
    private const int RaceCount = 8;
    private const int EffectFlatCount = 28;

    /// <summary>Extracts <see cref="MediaCatalog"/> from <paramref name="image"/>.</summary>
    public MediaCatalog Extract(AcdImage image) => new(
        ExtractAudio(image),
        ExtractPaperdoll(image),
        ExtractRenderer(image),
        ExtractTextures(image));

    private AudioCatalog ExtractAudio(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var outdoor = new OutdoorSongCatalog(
            image.ReadCString(dg, DgroupSongNight),
            image.ReadCString(dg, DgroupSongClear),
            image.ReadCString(dg, DgroupSongOvercast),
            image.ReadCString(dg, DgroupSongRain),
            image.ReadCString(dg, DgroupSongDrySnow),
            image.ReadCString(dg, DgroupSongHeavySnow),
            image.ReadCString(dg, DgroupSongWater),
            image.ReadNullSeparatedStrings(dg, DgroupTownSongNames, 6));
        var interior = new InteriorSongCatalog(
            image.ReadCString(dg, DgroupMusicPalace),
            image.ReadCString(dg, DgroupMusicTemple),
            image.ReadCString(dg, DgroupMusicMagic),
            image.ReadCString(dg, DgroupMusicEquipment),
            image.ReadCString(dg, DgroupMusicTavern),
            image.ReadCString(dg, DgroupMusicSneaking),
            image.ReadCString(dg, DgroupMusicSquare),
            image.ReadCString(dg, DgroupMusicDungeon));
        var sequence = new SequenceSongCatalog(
            image.ReadCString(dg, DgroupIntroSong),
            image.ReadCString(dg, DgroupOpeningStorySong),
            image.ReadCString(dg, DgroupCreationSheetSong),
            image.ReadCString(dg, DgroupVisionSong),
            image.ReadCString(dg, DgroupEndSong),
            image.ReadCString(dg, DgroupSongCombat),
            image.ReadCString(dg, DgroupSongDungeon));
        var effects = new SoundEffectCatalog(
            image.ReadBytes(dg, DgroupSoundPriorities, SoundPriorityCount),
            image.ReadNullSeparatedStrings(dg, DgroupFightSoundNames, SoundPriorityCount),
            image.ReadCString(dg, DgroupGuardMurderSoundFile),
            image.ReadCString(dg, DgroupGuardCallSoundFile));
        return new(outdoor, interior, sequence, effects);
    }

    private PaperdollCatalog ExtractPaperdoll(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort dt = AcdImage.DataSegment;
        var materialBases = image.ReadBytes(dg, DgroupMaterialColorBases, 8);
        var maleCoords = ReadCoordPairs(image, dg, DgroupAcCoordsMale, ArmorLocationCount);
        var femaleCoords = ReadCoordPairs(image, dg, DgroupAcCoordsFemale, ArmorLocationCount);
        var tintIndices = image.ReadBytes(dt, DataHelmetTintIndices, HelmetTintCount);
        var tintTables = new byte[]?[RaceCount];

        for (var race = 0; race < RaceCount; race++)
        {
            if (race is not (1 or 3 or 4))
                continue;

            var tableOff = image.ReadU16(dt, (ushort)(DataHelmetTintTablePtrs + race * 2));
            tintTables[race] = image.ReadBytes(dt, tableOff, HelmetTintCount);
        }

        return new(materialBases, maleCoords, femaleCoords, tintIndices, tintTables);
    }

    private RendererCatalog ExtractRenderer(AcdImage image) => new(
        ExtractVoxels(image),
        ExtractHudFormats(image),
        ExtractLighting(image),
        ExtractSkyAssets(image),
        ExtractSkyMotion(image));

    private VoxelRendererTables ExtractVoxels(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var wallCorners = image.ReadI16Array(dg, DgroupWallCornerTable, 48);
        var raisedV = image.ReadU16Array(dg, DgroupRaisedTexVTable, 24);

        for (var i = 0; i < raisedV.Length; i++)
            raisedV[i] = (ushort)(raisedV[i] & 0b0011_1111);

        var raisedH = image.ReadBytes(dg, DgroupRaisedTexHTable, 16);
        return new(wallCorners, raisedV, raisedH);
    }

    private HudCounterFormats ExtractHudFormats(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        return new(
            image.ReadCString(dg, DgroupFmtCreateWalls),
            image.ReadCString(dg, DgroupFmtDestroyWalls),
            image.ReadCString(dg, DgroupFmtCreateFloor),
            image.ReadCString(dg, DgroupFmtDestroyFloor));
    }

    private LightingTables ExtractLighting(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var fogCorners = new short[12];

        for (var c = 0; c < 4; c++)
        {
            var off = (ushort)(DgroupFogCorners + c * 12);
            fogCorners[c * 3] = image.ReadI16(dg, off);
            fogCorners[c * 3 + 1] = image.ReadI16(dg, (ushort)(off + 2));
            fogCorners[c * 3 + 2] = image.ReadI16(dg, (ushort)(off + 4));
        }

        var fog = new FogRendererTables(
            image.ReadCString(dg, DgroupFogNoiseFileName),
            fogCorners,
            image.ReadI16(dg, DgroupFogRayYScale),
            (int)image.ReadU32(dg, DgroupFogColRecip));
        return new(
            image.ReadCString(dg, DgroupDefaultPaletteName),
            image.ReadCString(dg, DgroupNormalLightTableName),
            image.ReadCString(dg, DgroupFogLightTableName),
            image.ReadCString(dg, DgroupDitherMorningName),
            image.ReadCString(dg, DgroupDitherAfternoonName),
            image.ReadU16Array(dg, DgroupTwilightLightLevels, 16),
            image.ReadBytes(dg, DgroupTwilightLampColors, 48),
            fog);
    }

    private SkyAssetNames ExtractSkyAssets(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var volcanoCursor = image.SkipCString(dg, DgroupVolcanoNameList);
        var volcanoNear = image.ReadCString(dg, volcanoCursor);
        volcanoCursor = image.SkipCString(dg, volcanoCursor);
        var volcanoFar = image.ReadCString(dg, volcanoCursor);
        var celestials = new SkyCelestialAssets(
            image.ReadCString(dg, DgroupSunAssetName),
            image.ReadCString(dg, DgroupMoon1AssetName),
            image.ReadCString(dg, DgroupMoon2AssetName),
            image.ReadCString(dg, DgroupStarAssetName),
            image.ReadCString(dg, DgroupBoltAssetName),
            volcanoNear,
            volcanoFar,
            image.ReadNullSeparatedStrings(dg, DgroupFlashModeNames, 3));
        return new(
            image.ReadCString(dg, DgroupDrearySkyName),
            image.ReadCString(dg, DgroupDaytimeSkyName),
            image.ReadCString(dg, DgroupMountainSnowName),
            image.ReadCString(dg, DgroupMountainDesertName),
            image.ReadCString(dg, DgroupMountainTempName),
            image.ReadCString(dg, DgroupCloudName),
            celestials);
    }

    private SkyMotionTables ExtractSkyMotion(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var projScale = new Vec2u16(image.ReadU16(dg, DgroupProjScaleX), image.ReadU16(dg, DgroupProjScaleY));
        var rain = new Vec3u16(
            image.ReadU16(dg, DgroupRainSpeedSlow),
            image.ReadU16(dg, DgroupRainSpeedMid),
            image.ReadU16(dg, DgroupRainSpeedFast));
        var snow = new Vec3u16(
            image.ReadU16(dg, DgroupSnowSpeedSlow),
            image.ReadU16(dg, DgroupSnowSpeedMid),
            image.ReadU16(dg, DgroupSnowSpeedFast));
        return new(
            image.ReadI16Array(dg, DgroupHurtShakeHeavy, 16),
            image.ReadI16Array(dg, DgroupHurtShakeLight, 16),
            image.ReadBytes(dg, DgroupLightningFlashColors, 3),
            image.ReadU32(dg, DgroupAreaStarSeed),
            projScale,
            image.ReadU16(dg, DgroupMoonLatitudeOffset),
            rain,
            snow);
    }

    private TextureCatalog ExtractTextures(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var worldFlats = new WorldFlatTextures(
            image.ReadDoubleNullTerminatedStrings(dg, DgroupEffectFlatList, EffectFlatCount),
            image.ReadCString(dg, DgroupBoatProwImgName),
            image.ReadCString(dg, DgroupWaterAnimName),
            image.ReadCString(dg, DgroupLavaAnimName));
        var townsfolk = new TownsfolkTextures(
            image.ReadNullSeparatedStrings(dg, DgroupTownsfolkMenNames, 3),
            image.ReadCString(dg, DgroupTownsfolkWomenDefaultName),
            image.ReadCString(dg, DgroupTownsfolkWomenDesertName),
            image.ReadCString(dg, DgroupTownsfolkWomenSnowName),
            image.ReadBytes(dg, DgroupPersonBandTable, 16),
            image.ReadBytes(dg, DgroupClimateTintDestTable, 10));
        var weapons = new WeaponTextures(
            image.ReadNullSeparatedStrings(dg, DgroupWeaponHandsNames, 10),
            image.ReadBytes(dg, DgroupDrawnWeaponClasses, 3),
            image.ReadNullSeparatedStrings(dg, DgroupWeaponNames, 12),
            image.ReadNullSeparatedStrings(dg, DgroupShieldNames, 2));
        var outfits = new OutfitTemplates(
            image.ReadNullSeparatedStrings(dg, DgroupLookTags, 7),
            image.ReadCString(dg, DgroupWalkTemplate),
            image.ReadCString(dg, DgroupAttackTemplate),
            image.ReadCString(dg, DgroupBowTemplate),
            image.ReadNullSeparatedStrings(dg, DgroupMageAttackTemplates, 2),
            image.ReadCString(dg, DgroupMonkKickTemplate));
        return new(worldFlats, townsfolk, weapons, outfits);
    }

    private Vec2i[] ReadCoordPairs(AcdImage image, ushort segment, ushort baseOffset, int count)
    {
        var result = new Vec2i[count];

        for (var i = 0; i < count; i++)
        {
            var off = (ushort)(baseOffset + i * 4);
            result[i] = new(image.ReadU16(segment, off), image.ReadU16(segment, (ushort)(off + 2)));
        }

        return result;
    }
}
