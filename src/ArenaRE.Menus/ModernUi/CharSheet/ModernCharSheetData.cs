namespace ArenaRE;

/// <summary>
/// Live data model and input handler for the Modern 3-column Character Sheet uniting
/// stats/level-up allocation, live paperdoll with +AC numbers, and Equipment/Spells/Quests.
/// </summary>
[App]
public class ModernCharSheetData(
    AppFramebuffer appFramebuffer,
    AppModernControls modernControls,
    RootUiCursor uiCursor,
    ArenaRetroDynamicSprites dynamicSprites,
    ModernCharSheetListBuilder listBuilder)
{
    /// <summary>Maximum visible list rows displayed at once in the right-hand stone panel.</summary>
    public const int MaxVisibleRows = 10;

    private static readonly string[] AttrNames = ["STR", "INT", "WIL", "AGI", "SPD", "END", "PER", "LCK"];

    private readonly string[] attrValues = new string[WorldPlayer.AttributeCount];
    private readonly int[] attrTones = new int[WorldPlayer.AttributeCount];
    private readonly string[] rowLabels = new string[MaxVisibleRows];
    private readonly bool[] rowEquipped = new bool[MaxVisibleRows];
    private readonly bool[] rowMagic = new bool[MaxVisibleRows];
    private readonly int[] rowRawIndices = new int[MaxVisibleRows];
    private ModernCharSheetSnap snap = ModernCharSheetSnap.CreateEmpty();

    /// <summary>Gets the active right-panel tab.</summary>
    public ModernCharSheetTab ActiveTab => snap.ActiveTab;
    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => snap.IsGamepadActive;
    /// <summary>Gets the player's character name (or inline rename draft with caret).</summary>
    public string Name => snap.Name;
    /// <summary>Gets the formatted race and class subtitle.</summary>
    public string RaceClass => snap.RaceClass;
    /// <summary>Gets the formatted level and bonus-points badge text.</summary>
    public string LevelLine => snap.LevelLine;
    /// <summary>Gets the formatted Health readout.</summary>
    public string HpText => snap.HpText;
    /// <summary>Gets the formatted Fatigue readout.</summary>
    public string FatigueText => snap.FatigueText;
    /// <summary>Gets the formatted Spell Points readout.</summary>
    public string SpText => snap.SpText;
    /// <summary>Gets the formatted Gold readout.</summary>
    public string GoldText => snap.GoldText;
    /// <summary>Gets the formatted Experience Points readout.</summary>
    public string XpText => snap.XpText;
    /// <summary>Gets the formatted Weight / Max Weight readout.</summary>
    public string WeightText => snap.WeightText;
    /// <summary>Gets the first derived combat modifier summary line.</summary>
    public string ModLine1 => snap.ModLine1;
    /// <summary>Gets the second derived combat modifier summary line.</summary>
    public string ModLine2 => snap.ModLine2;
    /// <summary>Gets the live cropped 160x200 paperdoll texture with +AC numbers.</summary>
    public Texture2D? PaperdollTex => snap.PaperdollTex;
    /// <summary>Gets whether level-up bonus point allocation is currently active.</summary>
    public bool InLevelUpMode => snap.InLevelUpMode;
    /// <summary>Gets the selected attribute index (0..7) during level-up allocation.</summary>
    public int SelectedAttr => snap.SelectedAttr;
    /// <summary>Gets the count of visible list rows on the current right-hand tab.</summary>
    public int VisibleRowCount => snap.ListScroll.VisibleCount;
    /// <summary>Gets the highlighted visible row slot (0..MaxVisibleRows-1).</summary>
    public int SelectedSlot => snap.ListScroll.SelectedSlot;
    /// <summary>Gets the live scroll state for the right-hand list.</summary>
    public ModernListScroll ListScroll => snap.ListScroll;
    /// <summary>Gets whether the current right-hand list requires scrolling.</summary>
    public bool CanScroll => snap.ListScroll.CanScroll;
    /// <summary>Gets the formatted visible range badge (e.g. <c>1-10 / 24</c>).</summary>
    public string RangeLabel => snap.ListScroll.FormatRange();
    /// <summary>Gets whether the currently selected Equipment row is already equipped.</summary>
    public bool IsSelectedEquipped => VisibleRowCount > 0 && IsRowEquipped(SelectedSlot);
    /// <summary>Gets whether the player's class can cast spells.</summary>
    public bool CanCastSpells => snap.CanCastSpells;
    /// <summary>Gets the bottom panel feedback or item summary text.</summary>
    public string FeedbackText => snap.FeedbackText;
    /// <summary>Gets the formatted Quest &amp; Staff of Chaos summary shown on the Quests tab.</summary>
    public string QuestSummary => snap.QuestSummary;
    /// <summary>Gets whether an inspection notice or drop confirmation modal is visible.</summary>
    public bool HasModal => snap.HasModal;
    /// <summary>Gets whether the active modal is a Yes/No drop confirmation dialog.</summary>
    public bool IsConfirmModal => snap.IsConfirmModal;
    /// <summary>Gets the text displayed in the active modal dialog.</summary>
    public string ModalText => snap.ModalText;

    /// <summary>Gets the 3-letter abbreviation for attribute <paramref name="index"/>.</summary>
    public static string GetAttrName(int index) => (uint)index < (uint)AttrNames.Length ? AttrNames[index] : string.Empty;
    /// <summary>Gets the formatted numeric value for attribute <paramref name="index"/>.</summary>
    public string GetAttrValue(int index) => (uint)index < (uint)attrValues.Length ? attrValues[index] ?? string.Empty : string.Empty;
    /// <summary>Gets the tone for attribute <paramref name="index"/> (-1 drained, 0 normal, +1 buffed).</summary>
    public int GetAttrTone(int index) => (uint)index < (uint)attrTones.Length ? attrTones[index] : 0;
    /// <summary>Gets the display label for visible right-panel slot <paramref name="slot"/>.</summary>
    public string GetRowLabel(int slot) => (uint)slot < (uint)rowLabels.Length ? rowLabels[slot] ?? string.Empty : string.Empty;
    /// <summary>Gets whether visible slot <paramref name="slot"/> is currently equipped.</summary>
    public bool IsRowEquipped(int slot) => (uint)slot < (uint)rowEquipped.Length && rowEquipped[slot];
    /// <summary>Gets whether visible slot <paramref name="slot"/> is an enchanted/magic item.</summary>
    public bool IsRowMagic(int slot) => (uint)slot < (uint)rowMagic.Length && rowMagic[slot];

    /// <summary>Refreshes character stats, paperdoll texture, list rows, and optionally polls Modern controls.</summary>
    public void Update(CharSheetState sheet, bool pollInput = true)
    {
        snap.Sheet = sheet;
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        RefreshPlayerStats(sheet);
        snap.FeedbackText = sheet.Runtime.PanelLines.Count > 0 ? string.Join("  ", sheet.Runtime.PanelLines) : string.Empty;
        snap.QuestSummary = sheet.BuildQuestProgressText();
        listBuilder.PopulateRows(
            sheet, snap.ActiveTab, ref snap.ListScroll, rowLabels, rowEquipped, rowMagic, rowRawIndices);
        RefreshModals(sheet);
        sheet.ModernDrawPixels();
        snap.PaperdollTex = dynamicSprites.UpdateCroppedClassicView(appFramebuffer.Screen, 172, 0, 148, 200);

        if (!pollInput || sheet.IsTextEntryActive)
            return;

        PollControls(sheet);
    }

    /// <summary>Switches the active right-hand panel tab.</summary>
    public void SetTab(ModernCharSheetTab tab)
    {
        if (tab == ModernCharSheetTab.Spells && !snap.CanCastSpells)
            return;

        snap.ActiveTab = tab;
        snap.ListScroll.Reset(MaxVisibleRows);
    }

    /// <summary>Selects and activates (equip/unequip or select spell) visible slot <paramref name="slot"/>.</summary>
    public void ActivateSlot(int slot)
    {
        if (snap.Sheet == null || (uint)slot >= (uint)snap.ListScroll.VisibleCount || snap.ActiveTab == ModernCharSheetTab.Quests)
            return;

        snap.ListScroll.SelectedSlot = slot;
        snap.Sheet.ModernActivateRow(snap.ActiveTab == ModernCharSheetTab.Spells, rowRawIndices[slot]);
    }

    /// <summary>Scrolls the active right-hand list by <paramref name="delta"/> rows.</summary>
    public void ScrollBy(int delta)
    {
        if (snap.ListScroll.ScrollBy(delta) && snap.Sheet != null)
            listBuilder.PopulateRows(snap.Sheet, snap.ActiveTab, ref snap.ListScroll, rowLabels, rowEquipped, rowMagic, rowRawIndices);
    }

    /// <summary>Applies mouse wheel scrolling to the active right-hand list.</summary>
    public void ScrollByWheel(float wheelY)
    {
        if (snap.ListScroll.ScrollByWheel(wheelY) && snap.Sheet != null)
            listBuilder.PopulateRows(snap.Sheet, snap.ActiveTab, ref snap.ListScroll, rowLabels, rowEquipped, rowMagic, rowRawIndices);
    }

    /// <summary>Sets right-hand list scroll offset from a normalized scrollbar track fraction.</summary>
    public void SetScrollFraction(float fraction)
    {
        if (snap.ListScroll.SetFraction(fraction) && snap.Sheet != null)
            listBuilder.PopulateRows(snap.Sheet, snap.ActiveTab, ref snap.ListScroll, rowLabels, rowEquipped, rowMagic, rowRawIndices);
    }

    /// <summary>Uses the currently selected inventory item (potion/scroll/magic item).</summary>
    public void UseSelected()
    {
        if (snap.Sheet != null && snap.ActiveTab == ModernCharSheetTab.Equipment && (uint)SelectedSlot < (uint)VisibleRowCount)
            snap.Sheet.ModernUseRow(rowRawIndices[SelectedSlot]);
    }

    /// <summary>Requests dropping the currently selected inventory item.</summary>
    public void DropSelected()
    {
        if (snap.Sheet != null && snap.ActiveTab == ModernCharSheetTab.Equipment && (uint)SelectedSlot < (uint)VisibleRowCount)
            snap.Sheet.ModernRequestDropRow(rowRawIndices[SelectedSlot]);
    }

    /// <summary>Opens the classic detailed inspection description for the currently selected item or spell.</summary>
    public void InspectSelected()
    {
        if (snap.Sheet != null && snap.ActiveTab != ModernCharSheetTab.Quests && (uint)SelectedSlot < (uint)VisibleRowCount)
            snap.Sheet.ModernInspectRow(snap.ActiveTab == ModernCharSheetTab.Spells, rowRawIndices[SelectedSlot]);
    }

    /// <summary>Spends or refunds one level-up bonus point on attribute <paramref name="attrIndex"/>.</summary>
    public void AdjustBonusAttr(int attrIndex, int delta)
    {
        if (snap.Sheet == null || !snap.InLevelUpMode)
            return;

        snap.SelectedAttr = Math.Clamp(attrIndex, 0, WorldPlayer.AttributeCount - 1);

        if (delta > 0)
            snap.Sheet.LevelUp.TrySpendPoint(snap.SelectedAttr);
        else if (delta < 0)
            snap.Sheet.LevelUp.TryUndoPoint(snap.SelectedAttr);
    }

    /// <summary>Begins inline renaming of the character.</summary>
    public void BeginRename() => snap.Sheet?.ModernBeginRename();

    /// <summary>Resolves the active modal (confirm/cancel drop or dismiss info box).</summary>
    public void ResolveModal(bool confirm)
    {
        if (snap.Sheet == null)
            return;

        if (snap.IsConfirmModal)
            snap.Sheet.ModernConfirmDrop(confirm);
        else snap.Sheet.ModernDismissModal();
    }

    /// <summary>Closes the Character Sheet and resumes gameplay.</summary>
    public void Close() => snap.Sheet?.ModernClose();

    /// <summary>Clears cached sheet references on unmount.</summary>
    public void Reset()
    {
        snap.Sheet = null;
        snap.ListScroll.Reset(MaxVisibleRows);
        snap.ActiveTab = ModernCharSheetTab.Equipment;
    }

    private void RefreshPlayerStats(CharSheetState sheet)
    {
        var p = sheet.Session.Player;
        snap.CanCastSpells = p.Identity.CanCastSpells;
        snap.InLevelUpMode = sheet.LevelUp.InLevelUpMode || sheet.LevelUp.BonusPoints > 0;
        snap.Name = sheet.Runtime.NameEdit.IsEditing ? $"{sheet.Runtime.NameEdit.DraftName}_" : p.Identity.Name;
        snap.RaceClass = listBuilder.ResolveRaceClass(p);
        snap.LevelLine = snap.InLevelUpMode
            ? $"LEVEL {p.Identity.Level + 1} - {sheet.LevelUp.BonusPoints} BONUS PTS"
            : $"LEVEL {p.Identity.Level + 1}";

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            var cur = p.Attributes.Attrs256[i];
            var bas = p.Attributes.BaseAttrs256[i];
            attrValues[i] = ArenaRng.Attr256ToPercent(cur).ToString(CultureInfo.InvariantCulture);
            attrTones[i] = snap.InLevelUpMode ? 0 : (cur > bas ? 1 : (cur < bas ? -1 : 0));
        }

        var d = p.Vitals.Derived;
        var atk = ArenaRng.Scale256ToPercentSigned(d.Combat.AttackMod) / 5;
        var def = ArenaRng.Scale256ToPercentSigned(d.Combat.DefenceMod) / 5;
        var mdef = -(ArenaRng.Scale256ToPercentSigned(d.Vitals.MagicDef) / 5);
        var pers = ArenaRng.Scale256ToPercentSigned(d.Vitals.PersonalityMod) / 5;
        snap.ModLine1 = $"DMG {FmtSign(d.Combat.DamageMod)}  |  ATK {FmtSign(atk)}  |  DEF {FmtSign(def)}";
        snap.ModLine2 = $"M.DEF {FmtSign(mdef)}  |  HEAL {FmtSign(d.Vitals.HealMod)}  |  PERS {FmtSign(pers)}";

        var curFat = ArenaRng.Scale256ToPercentUnsigned(p.Vitals.Fatigue >> 6);
        var maxFat = ArenaRng.Scale256ToPercentUnsigned(p.Attributes.Attrs256[0] + p.Attributes.Attrs256[5]);
        var maxW = ArenaRng.Scale256ToPercentUnsigned(d.Vitals.MaxWeight);
        var curW = ModernCharSheetListBuilder.ComputeCarriedWeightKg(p.Pack.Inventory);
        snap.HpText = $"{p.Vitals.Hp} / {p.Vitals.MaxHp}";
        snap.FatigueText = $"{curFat} / {maxFat}";
        snap.SpText = $"{p.Vitals.Sp} / {p.Vitals.MaxSp}";
        snap.GoldText = $"{p.Status.Gold} gp";
        snap.XpText = $"{p.Status.Xp} XP";
        snap.WeightText = $"{curW:F1} / {maxW} kg";
    }

    private void RefreshModals(CharSheetState sheet)
    {
        if (!string.IsNullOrEmpty(sheet.Runtime.Modal.ConfirmPrompt))
        {
            snap.HasModal = true;
            snap.IsConfirmModal = true;
            snap.ModalText = sheet.Runtime.Modal.ConfirmPrompt;
        }
        else if (!string.IsNullOrEmpty(sheet.Runtime.Modal.ModalMessage))
        {
            snap.HasModal = true;
            snap.IsConfirmModal = false;
            snap.ModalText = sheet.Runtime.Modal.ModalMessage;
        }
        else
        {
            snap.HasModal = false;
            snap.IsConfirmModal = false;
            snap.ModalText = string.Empty;
        }
    }

    private void PollControls(CharSheetState sheet)
    {
        if (snap.HasModal)
        {
            if (modernControls.MenuConfirm.WasPressed)
                ResolveModal(true);
            else if (modernControls.MenuCancel.WasPressed)
                ResolveModal(false);

            return;
        }

        if (modernControls.MenuCancel.WasPressed || modernControls.MenuCloseSheet.WasPressed)
        {
            Close();
            return;
        }

        if (snap.InLevelUpMode)
        {
            var navLvl = modernControls.MenuNavigate.DigitalStep;
            var adj = modernControls.MenuAdjust.DigitalStep;

            if (navLvl.Y != 0)
                snap.SelectedAttr = Math.Clamp(snap.SelectedAttr + navLvl.Y, 0, WorldPlayer.AttributeCount - 1);

            if (navLvl.X > 0 || adj > 0)
                AdjustBonusAttr(snap.SelectedAttr, 1);
            else if (navLvl.X < 0 || adj < 0)
                AdjustBonusAttr(snap.SelectedAttr, -1);
            else if (modernControls.MenuConfirm.WasPressed)
                Close();

            return;
        }

        if (modernControls.MenuTabNext.WasPressed)
            CycleTab(1);
        else if (modernControls.MenuTabPrev.WasPressed)
            CycleTab(-1);

        var nav = modernControls.MenuNavigate.DigitalStep;
        var moved = (nav.Y != 0 && snap.ListScroll.StepSelection(nav.Y))
            | snap.ListScroll.ScrollByStick(modernControls.MenuScroll.Value.Y, 1f / 60f);

        if (moved)
            listBuilder.PopulateRows(sheet, snap.ActiveTab, ref snap.ListScroll, rowLabels, rowEquipped, rowMagic, rowRawIndices);

        if (modernControls.MenuConfirm.WasPressed)
            ActivateSlot(SelectedSlot);
        else if (modernControls.MenuSecondary.WasPressed)
            UseSelected();
        else if (modernControls.MenuTertiary.WasPressed)
            DropSelected();
        else if (modernControls.MenuInspect.WasPressed)
            InspectSelected();
    }

    private void CycleTab(int dir)
    {
        var next = ((int)snap.ActiveTab + dir + 3) % 3;

        if ((ModernCharSheetTab)next == ModernCharSheetTab.Spells && !snap.CanCastSpells)
            next = (next + dir + 3) % 3;

        SetTab((ModernCharSheetTab)next);
    }

    private static string FmtSign(int v) => v >= 0 ? $"+{v}" : v.ToString(CultureInfo.InvariantCulture);
}
