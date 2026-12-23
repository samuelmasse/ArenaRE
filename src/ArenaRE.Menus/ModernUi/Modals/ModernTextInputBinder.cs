namespace ArenaRE;

/// <summary>
/// Resolves any active text-entry screen across <see cref="RootState"/> into a unified
/// <see cref="ModernTextInputTarget"/> for the shared controller on-screen virtual keyboard.
/// </summary>
[App]
public class ModernTextInputBinder(ModernCharGenData charGenData)
{
    /// <summary>Attempts to bind <paramref name="current"/> when inline text entry is active.</summary>
    public bool TryResolve(State? current, out ModernTextInputTarget target)
    {
        switch (current)
        {
            case LevelPlayState play when play.CurrentModal == ActivePlayModal.RiddlePrompt:
                target = BindRiddle(play);
                return true;
            case LoadSaveState loadSave when loadSave.Session.Edit.EditingLabel:
                target = BindSaveLabel(loadSave);
                return true;
            case CharCreationState charGen when charGen.CurrentStage == CharCreationStage.EnterName:
                target = BindCharGenName(charGen);
                return true;
            case AutomapState automap when automap.Runtime.NoteEdit.EditingNote:
                target = BindAutomapNote(automap);
                return true;
            case TravelMapState travel when travel.Runtime.View.Phase == TravelPhase.SearchInput:
                target = BindTravelSearch(travel);
                return true;
            case ShopServiceState shop when shop.CurrentOverlay == ShopOverlayKind.Spellmaker
                && shop.Runtime.Submodals.SpellmakerEditor.EditingName:
                target = BindSpellmakerName(shop);
                return true;
            case CharSheetState sheet when sheet.Runtime.NameEdit.IsEditing:
                target = BindCharSheetRename(sheet);
                return true;
            default:
                target = default;
                return false;
        }
    }

    private static ModernTextInputTarget BindRiddle(LevelPlayState play) => new(
        "ANSWER DUNGEON RIDDLE",
        () => play.Runtime.ModalBuffers.RiddleEdit.Text,
        ch => play.Runtime.ModalBuffers.RiddleEdit.TryInsertChar(ch),
        () => play.Runtime.ModalBuffers.RiddleEdit.Backspace(),
        () => play.Runtime.ModalBuffers.RiddleEdit.Clear(),
        () => play.ModalDispatcher.Riddle.ModernSubmit(),
        () => play.ModalDispatcher.Riddle.ModernCancel(),
        null);

    private static ModernTextInputTarget BindSaveLabel(LoadSaveState loadSave) => new(
        "ENTER SAVE GAME NAME",
        () => loadSave.Session.Edit.DraftLabel ?? string.Empty,
        ch => AppendToSaveLabel(loadSave, ch),
        () => BackspaceSaveLabel(loadSave),
        () =>
        {
            loadSave.Session.Edit.DraftLabel = string.Empty;
            loadSave.Session.Edit.CaretPos = 0;
        },
        loadSave.ModernCommitSaveEdit,
        loadSave.ModernCancelEdit,
        null);

    private ModernTextInputTarget BindCharGenName(CharCreationState charGen) => new(
        "ENTER HERO NAME",
        () => charGen.Draft.Identity.Name ?? string.Empty,
        ch => AppendToCharGenName(charGen, ch),
        () => BackspaceCharGenName(charGen),
        () =>
        {
            charGen.Draft.Identity.Name = string.Empty;
            charGen.Runtime.Edit.NameCaret = 0;
        },
        charGen.ModernCommitName,
        charGen.ModernBackFromIdentity,
        charGenData.TriggerRandomName);

    private static ModernTextInputTarget BindAutomapNote(AutomapState automap) => new(
        "ENTER MAP NOTE",
        () => automap.Runtime.NoteEdit.DraftNote ?? string.Empty,
        ch => AppendToAutomapNote(automap, ch),
        () => BackspaceAutomapNote(automap),
        () =>
        {
            automap.Runtime.NoteEdit.DraftNote = string.Empty;
            automap.Runtime.NoteEdit.EditCaret = 0;
        },
        automap.ModernCommitNote,
        automap.ModernCancelNote,
        null);

    private static ModernTextInputTarget BindTravelSearch(TravelMapState travel) => new(
        "FIND LOCATION",
        () => travel.Runtime.Modal.SearchQuery ?? string.Empty,
        ch =>
        {
            var cur = travel.Runtime.Modal.SearchQuery ?? string.Empty;

            if (cur.Length < WorldTravelMapSearchController.SearchMaxChars)
                travel.Runtime.Modal.SearchQuery = cur + ch;
        },
        () =>
        {
            var cur = travel.Runtime.Modal.SearchQuery ?? string.Empty;

            if (cur.Length > 0)
                travel.Runtime.Modal.SearchQuery = cur[..^1];
        },
        () => travel.Runtime.Modal.SearchQuery = string.Empty,
        travel.ModernSubmitSearch,
        travel.ModernCancelActivePhase,
        null);

    private static ModernTextInputTarget BindSpellmakerName(ShopServiceState shop) => new(
        "ENTER SPELL NAME",
        () => shop.Runtime.Data.InputBuffer.ToString(),
        ch =>
        {
            var cur = shop.Runtime.Data.InputBuffer.ToString();

            if (cur.Length < SpellmakerDraft.MaxSpellNameLength)
                shop.ModernSpellmakerSetName(cur + ch);
        },
        () =>
        {
            var cur = shop.Runtime.Data.InputBuffer.ToString();

            if (cur.Length > 0)
                shop.ModernSpellmakerSetName(cur[..^1]);
        },
        () => shop.ModernSpellmakerSetName(string.Empty),
        () => shop.ModernSpellmakerFinishNameEdit(true),
        () => shop.ModernSpellmakerFinishNameEdit(false),
        null);

    private static ModernTextInputTarget BindCharSheetRename(CharSheetState sheet) => new(
        "RENAME CHARACTER",
        () => sheet.Runtime.NameEdit.DraftName ?? string.Empty,
        ch => AppendToCharSheetName(sheet, ch),
        () => BackspaceCharSheetName(sheet),
        () =>
        {
            sheet.Runtime.NameEdit.DraftName = string.Empty;
            sheet.Runtime.NameEdit.CaretPos = 0;
        },
        sheet.ModernCommitRename,
        sheet.ModernCancelRename,
        null);

    private static void AppendToSaveLabel(LoadSaveState loadSave, char ch)
    {
        var cur = loadSave.Session.Edit.DraftLabel ?? string.Empty;

        if (string.Equals(cur, "EMPTY", StringComparison.Ordinal))
            cur = string.Empty;

        if (cur.Length >= DosSaveCodec.MaxSlotNameLength)
            return;

        loadSave.Session.Edit.DraftLabel = cur + ch;
        loadSave.Session.Edit.CaretPos = loadSave.Session.Edit.DraftLabel.Length;
    }

    private static void BackspaceSaveLabel(LoadSaveState loadSave)
    {
        var cur = loadSave.Session.Edit.DraftLabel ?? string.Empty;

        if (cur.Length <= 0)
            return;

        loadSave.Session.Edit.DraftLabel = cur[..^1];
        loadSave.Session.Edit.CaretPos = loadSave.Session.Edit.DraftLabel.Length;
    }

    private static void AppendToCharGenName(CharCreationState charGen, char ch)
    {
        var cur = charGen.Draft.Identity.Name ?? string.Empty;

        if (cur.Length >= CharCreationInputHelper.MaxCharacterNameLength)
            return;

        charGen.Draft.Identity.Name = cur + ch;
        charGen.Runtime.Edit.NameCaret = charGen.Draft.Identity.Name.Length;
    }

    private static void BackspaceCharGenName(CharCreationState charGen)
    {
        var cur = charGen.Draft.Identity.Name ?? string.Empty;

        if (cur.Length <= 0)
            return;

        charGen.Draft.Identity.Name = cur[..^1];
        charGen.Runtime.Edit.NameCaret = charGen.Draft.Identity.Name.Length;
    }

    private static void AppendToAutomapNote(AutomapState automap, char ch)
    {
        var cur = automap.Runtime.NoteEdit.DraftNote ?? string.Empty;
        var max = Math.Max(16, automap.Runtime.Cursor.EditMaxChars);

        if (cur.Length >= max)
            return;

        automap.Runtime.NoteEdit.DraftNote = cur + ch;
        automap.Runtime.NoteEdit.EditCaret = automap.Runtime.NoteEdit.DraftNote.Length;
    }

    private static void BackspaceAutomapNote(AutomapState automap)
    {
        var cur = automap.Runtime.NoteEdit.DraftNote ?? string.Empty;

        if (cur.Length <= 0)
            return;

        automap.Runtime.NoteEdit.DraftNote = cur[..^1];
        automap.Runtime.NoteEdit.EditCaret = automap.Runtime.NoteEdit.DraftNote.Length;
    }

    private static void AppendToCharSheetName(CharSheetState sheet, char ch)
    {
        var cur = sheet.Runtime.NameEdit.DraftName ?? string.Empty;

        if (cur.Length >= CharSheetLayout.MaxCharacterNameChars)
            return;

        sheet.Runtime.NameEdit.DraftName = cur + ch;
        sheet.Runtime.NameEdit.CaretPos = sheet.Runtime.NameEdit.DraftName.Length;
    }

    private static void BackspaceCharSheetName(CharSheetState sheet)
    {
        var cur = sheet.Runtime.NameEdit.DraftName ?? string.Empty;

        if (cur.Length <= 0)
            return;

        sheet.Runtime.NameEdit.DraftName = cur[..^1];
        sheet.Runtime.NameEdit.CaretPos = sheet.Runtime.NameEdit.DraftName.Length;
    }
}
