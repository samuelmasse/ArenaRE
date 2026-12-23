namespace ArenaRE;

/// <summary>Extracts typed UI screen catalogs (automap, chargen, charsheet, HUD, save/log, dialogue, shops, travel).</summary>
public class ExeUiScreenExtractor
{
    private const ushort DataClassMethodFmt = 0x3520;
    private const ushort DataQuizIntroText = 0x3547;
    private const ushort DataNamePromptFmt = 0x35F8;
    private const ushort DataSexPromptFmt = 0x3614;
    private const ushort DataProvinceMapPromptFmt = 0x362A;
    private const ushort DataQuizConfirmFmt = 0x3651;
    private const ushort DataProvinceConfirmFmt = 0x369F;
    private const ushort DataProvinceBioFmt = 0x36EC;
    private const ushort DataProvinceAcceptFmt = 0x3742;
    private const ushort DataProvinceContinueText = 0x3780;
    private const ushort DataAttrNoteText = 0x37C5;
    private const ushort DataFaceIntroText = 0x3824;
    private const ushort DataClassTraitTable = 0x38D4;
    private const ushort DataRerollPromptFmt = 0x3A43;
    private const ushort DataCantUseFmt = 0x3BEB;
    private const ushort DataDropItemConfirmFmt = 0x3C08;
    private const ushort DataDiseasesList = 0x4878;
    private const ushort DataDropLostPrompt = 0x5A24;
    private const ushort DataNoRoomToDropMsg = 0x5A4F;
    private const ushort DataAccessoryClashFmt = 0x5A74;
    private const ushort DataCantUseHere = 0x5A90;
    private const ushort DataCantDropQuestMsg = 0x5AAE;
    private const ushort DataDropWhat = 0x5ACB;
    private const ushort DataCantCastSpellsMsg = 0x5AD7;
    private const ushort DataQuestItemDesc = 0x5AF3;
    private const ushort DataStaffDescFmt = 0x5B36;
    private const ushort DataStackCountFmt = 0x5B6D;

    private const ushort DgroupCharStatImage = 0x3DE2;
    private const ushort DgroupBonusImage = 0x3DFC;
    private const ushort DgroupSpendRemainingText = 0x3E17;
    private const ushort DgroupThiefClassName = 0x3E82;
    private const ushort DgroupPromptPrepend = 0x3EAA;
    private const int DgroupPromptPrependLength = 0x13;
    private const ushort DgroupNoExitImage = 0x3EC4;
    private const ushort DgroupStartGameImage = 0x3ED9;
    private const ushort DgroupProvinceMapImage = 0x3EE6;
    private const ushort DgroupScrollDfa = 0x3F16;
    private const ushort DgroupMatchMalePhrase = 0x3F1E;
    private const ushort DgroupReplaceFemalePhrase = 0x3F27;
    private const ushort DgroupSpendPointsNotice = 0x3F2B;
    private const ushort DgroupClassListTitle = 0x3F56;
    private const ushort DgroupQuizMenuKeys = 0x3F6A;
    private const ushort DgroupQuizMenuOpts = 0x3F6D;
    private const ushort DgroupSexKeys = 0x3F85;
    private const ushort DgroupSexOpts = 0x3F88;
    private const ushort DgroupRerollKeys = 0x3F9C;
    private const ushort DgroupRerollOpts = 0x3F9F;
    private const ushort DgroupQuizShades = 0x40DA;
    private const ushort DgroupQuizDacBase = 0x40E4;
    private const ushort DgroupQuizRollers0 = 0x4104;
    private const ushort DgroupQuizRollers1 = 0x4111;
    private const ushort DgroupQuizFigureMovies = 0x4142;
    private const ushort DgroupQuizAnswerSound = 0x4167;
    private const ushort DgroupCampTitle = 0x4934;
    private const ushort DgroupCampForAWhile = 0x494E;
    private const ushort DgroupCampUntilHealed = 0x4967;
    private const ushort DgroupCampHoursPrompt = 0x4984;
    private const ushort DgroupRestNoNeedMsg = 0x4A05;
    private const ushort DgroupConfirmTitle = 0x4B50;
    private const ushort DgroupConfirmKeys = 0x4B60;
    private const ushort DgroupConfirmOpts = 0x4B63;
    private const ushort DgroupLevelNoticeText = 0x4F25;
    private const ushort DgroupLowDiskSpaceMsg = 0x5214;
    private const ushort DgroupSaveRefusedMsg = 0x5ED1;
    private const ushort DgroupMissingSaveMsg = 0x5F0F;
    private const ushort DgroupLoadingBannerMsg = 0x5F26;
    private const ushort DgroupAutomapBackdrop = 0x6646;
    private const ushort DgroupAutomapPointer = 0x6668;
    private const ushort DgroupAutomapMarks = 0x6674;
    private const ushort DgroupAutomapButtonRects = 0x66CA;
    private const ushort DgroupAutomapButtonHandlers = 0x66F2;
    private const ushort DgroupConditionsList = 0x6862;
    private const ushort DgroupLogMoreLabel = 0x78DF;
    private const ushort DgroupLogEmptyMsg = 0x78EF;
    private const ushort DgroupLookMagesGuildName = 0x7AD3;
    private const ushort DgroupConfirmYes = 0x825F;
    private const ushort DgroupConfirmNo = 0x8268;
    private const ushort DgroupDebugCoordsFmt = 0x8703;
    private const ushort DgroupF4ToggleMsg = 0x8911;
    private const ushort DgroupGameSpeedFasterMsg = 0x8925;
    private const ushort DgroupGameSpeedSlowerMsg = 0x8938;

    /// <summary>Extracts <see cref="UiScreenCatalog"/> from <paramref name="image"/>.</summary>
    public UiScreenCatalog Extract(AcdImage image)
    {
        var dialogueAndTravel = new ExeUiDialogueTravelExtractor();
        return new(
            ExtractAutomap(image),
            ExtractCharCreation(image),
            ExtractCharSheet(image),
            ExtractPlayUi(image),
            dialogueAndTravel.ExtractNpcTalk(image),
            dialogueAndTravel.ExtractShopUi(image),
            dialogueAndTravel.ExtractTravelMap(image));
    }

    private AutomapCatalog ExtractAutomap(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var buttons = new AutomapButtonSpec[5];

        for (var i = 0; i < buttons.Length; i++)
        {
            var rectOff = (ushort)(DgroupAutomapButtonRects + i * 8);
            var minX = image.ReadI16(dg, rectOff);
            var minY = image.ReadI16(dg, (ushort)(rectOff + 2));
            var maxX = image.ReadI16(dg, (ushort)(rectOff + 4));
            var maxY = image.ReadI16(dg, (ushort)(rectOff + 6));
            var handler = image.ReadU16(dg, (ushort)(DgroupAutomapButtonHandlers + i * 2));
            buttons[i] = new(new(new(minX, minY), new(maxX, maxY)), handler);
        }

        return new(
            image.ReadCString(dg, DgroupAutomapBackdrop).ToUpperInvariant(),
            image.ReadCString(dg, DgroupAutomapPointer).ToUpperInvariant(),
            image.ReadBytes(dg, DgroupAutomapMarks, 81),
            buttons);
    }

    private CharCreationCatalog ExtractCharCreation(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort ds = AcdImage.DataSegment;
        var figureMovies = image.ReadNearPtrStrings(dg, DgroupQuizFigureMovies, 3);

        for (var i = 0; i < figureMovies.Length; i++)
            figureMovies[i] = figureMovies[i].ToUpperInvariant();

        var prompts = new CharCreationPrompts(
            ReadClean(image, ds, DataClassMethodFmt),
            ReadClean(image, ds, DataQuizIntroText),
            ReadClean(image, ds, DataNamePromptFmt),
            ReadClean(image, ds, DataSexPromptFmt),
            ReadClean(image, ds, DataProvinceMapPromptFmt),
            ReadClean(image, ds, DataQuizConfirmFmt),
            ReadClean(image, ds, DataProvinceConfirmFmt),
            ReadClean(image, ds, DataProvinceBioFmt));
        var flow = new CharCreationFlowTexts(
            Encoding.ASCII.GetString(image.ReadSlice(dg, DgroupPromptPrepend, DgroupPromptPrependLength)),
            ReadClean(image, ds, DataProvinceAcceptFmt),
            ReadClean(image, ds, DataProvinceContinueText),
            ReadClean(image, ds, DataAttrNoteText),
            ReadClean(image, ds, DataFaceIntroText),
            ReadClean(image, ds, DataRerollPromptFmt),
            ReadClean(image, dg, DgroupSpendPointsNotice),
            ReadClean(image, dg, DgroupClassListTitle));
        var genderAndConfirm = new CharCreationGenderAndConfirm(
            ReadClean(image, dg, DgroupConfirmTitle),
            image.ReadCString(dg, DgroupMatchMalePhrase),
            image.ReadCString(dg, DgroupReplaceFemalePhrase),
            image.ReadNullSeparatedStrings(ds, DataClassTraitTable, 18),
            figureMovies,
            image.ReadBytes(dg, DgroupQuizShades, 10),
            image.ReadBytes(dg, DgroupQuizDacBase, 3));
        var assets = ExtractCharCreationAssets(image);
        var menus = new CharCreationMenus(
            ReadMenuOption(image, DgroupQuizMenuOpts, DgroupQuizMenuKeys),
            ReadMenuOption(image, DgroupSexOpts, DgroupSexKeys),
            ReadMenuOption(image, DgroupRerollOpts, DgroupRerollKeys),
            ReadMenuOption(image, DgroupConfirmOpts, DgroupConfirmKeys),
            image.ReadCString(dg, DgroupQuizAnswerSound).ToUpperInvariant());
        return new(prompts, flow, genderAndConfirm, assets, menus);
    }

    private static CharCreationAssets ExtractCharCreationAssets(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        return new(
            image.ReadCString(dg, DgroupStartGameImage).ToUpperInvariant(),
            image.ReadCString(dg, DgroupProvinceMapImage).ToUpperInvariant(),
            image.ReadCString(dg, DgroupNoExitImage).ToUpperInvariant(),
            image.ReadCString(dg, DgroupCharStatImage).ToUpperInvariant(),
            image.ReadCString(dg, DgroupBonusImage).ToUpperInvariant(),
            image.ReadCString(dg, DgroupScrollDfa).ToUpperInvariant(),
            image.ReadCString(dg, DgroupQuizRollers0).ToUpperInvariant(),
            image.ReadCString(dg, DgroupQuizRollers1).ToUpperInvariant());
    }

    private CharSheetCatalog ExtractCharSheet(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort ds = AcdImage.DataSegment;
        var messages = new CharSheetMessages(
            image.ReadCString(dg, DgroupSpendRemainingText),
            image.ReadCString(dg, DgroupThiefClassName),
            image.ReadCString(ds, DataCantUseFmt),
            image.ReadCString(ds, DataDropItemConfirmFmt),
            image.ReadCString(ds, DataDropLostPrompt),
            image.ReadCString(ds, DataNoRoomToDropMsg),
            image.ReadCString(ds, DataAccessoryClashFmt),
            image.ReadCString(ds, DataCantUseHere));
        var extra = new CharSheetExtraMessages(
            image.ReadCString(ds, DataCantDropQuestMsg),
            image.ReadCString(ds, DataDropWhat),
            image.ReadCString(ds, DataCantCastSpellsMsg),
            image.ReadCString(ds, DataQuestItemDesc),
            image.ReadCString(ds, DataStaffDescFmt),
            image.ReadCString(ds, DataStackCountFmt));
        return new(messages, extra);
    }

    private PlayUiCatalog ExtractPlayUi(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort ds = AcdImage.DataSegment;
        var hud = new PlayHudMessages(
            image.ReadCString(dg, DgroupDebugCoordsFmt),
            image.ReadCString(dg, DgroupF4ToggleMsg),
            image.ReadCString(dg, DgroupGameSpeedFasterMsg),
            image.ReadCString(dg, DgroupGameSpeedSlowerMsg),
            image.ReadCString(dg, DgroupLevelNoticeText),
            image.ReadCString(dg, DgroupLookMagesGuildName),
            image.ReadCString(dg, DgroupRestNoNeedMsg),
            image.ReadCString(dg, DgroupLowDiskSpaceMsg));
        var modals = new PlayModalStrings(
            image.ReadCString(dg, DgroupCampTitle),
            image.ReadCString(dg, DgroupCampForAWhile),
            image.ReadCString(dg, DgroupCampUntilHealed),
            image.ReadCString(dg, DgroupCampHoursPrompt),
            image.ReadCString(dg, DgroupConfirmYes),
            image.ReadCString(dg, DgroupConfirmNo),
            image.ReadNullSeparatedStrings(dg, DgroupConditionsList, 23),
            image.ReadNullSeparatedStrings(ds, DataDiseasesList, 18));
        var saveAndLog = new SaveAndLogMessages(
            image.ReadCString(dg, DgroupSaveRefusedMsg),
            image.ReadCString(dg, DgroupMissingSaveMsg),
            image.ReadCString(dg, DgroupLoadingBannerMsg),
            image.ReadCString(dg, DgroupLogMoreLabel),
            image.ReadCString(dg, DgroupLogEmptyMsg));
        return new(hud, modals, saveAndLog);
    }

    private static string ReadClean(AcdImage image, ushort seg, ushort off) =>
        image.ReadCString(seg, off).TrimEnd('\r', '\n');

    private static CharCreationMenuOption ReadMenuOption(AcdImage image, ushort ptrTableOff, ushort keysOff)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var p0 = image.ReadU16(dg, ptrTableOff);
        var p1 = image.ReadU16(dg, (ushort)(ptrTableOff + 2));
        string[] options =
        [
            ReadClean(image, dg, p0),
            ReadClean(image, dg, p1),
        ];
        char[] keys =
        [
            char.ToUpperInvariant((char)image.ReadU8(dg, keysOff)),
            char.ToUpperInvariant((char)image.ReadU8(dg, (ushort)(keysOff + 1))),
        ];
        return new(options, keys);
    }
}
