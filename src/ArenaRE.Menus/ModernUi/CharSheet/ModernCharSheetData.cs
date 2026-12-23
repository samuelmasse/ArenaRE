namespace ArenaRE;

/// <summary>
/// Live data model and input handler for the Modern 3-column Character Sheet uniting
/// stats/level-up allocation, live paperdoll with +AC numbers, and Equipment/Spells/Quests.
/// </summary>
[App]
public class ModernCharSheetData(
    AppFramebuffer appFramebuffer,
    AppModernControls modernControls,
    ModernMenuFocus menuFocus,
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
    public ModernCharSheetTab ActiveTab => snap.Bind.ActiveTab;
    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => snap.Bind.IsGamepadActive;
    /// <summary>Gets the player's character name (or inline rename draft with caret).</summary>
    public string Name => snap.Stats.Name;
    /// <summary>Gets the formatted race and class subtitle.</summary>
    public string RaceClass => snap.Stats.RaceClass;
    /// <summary>Gets the formatted level and bonus-points badge text.</summary>
    public string LevelLine => snap.Stats.LevelLine;
    /// <summary>Gets the formatted Health readout.</summary>
    public string HpText => snap.Stats.HpText;
    /// <summary>Gets the formatted Fatigue readout.</summary>
    public string FatigueText => snap.Stats.FatigueText;
    /// <summary>Gets the formatted Spell Points readout.</summary>
    public string SpText => snap.Stats.SpText;
    /// <summary>Gets the formatted Gold readout.</summary>
    public string GoldText => snap.Stats.GoldText;
    /// <summary>Gets the formatted Experience Points readout.</summary>
    public string XpText => snap.Stats.XpText;
    /// <summary>Gets the formatted Weight / Max Weight readout.</summary>
    public string WeightText => snap.Info.WeightText;
    /// <summary>Gets the first derived combat modifier summary line.</summary>
    public string ModLine1 => snap.Info.ModLine1;
    /// <summary>Gets the second derived combat modifier summary line.</summary>
    public string ModLine2 => snap.Info.ModLine2;
    /// <summary>Gets the live cropped 160x200 paperdoll texture with +AC numbers.</summary>
    public Texture2D? PaperdollTex => snap.Bind.PaperdollTex;
    /// <summary>Gets whether level-up bonus point allocation is currently active.</summary>
    public bool InLevelUpMode => snap.Mode.InLevelUpMode;
    /// <summary>Gets the selected attribute index (0..7) during level-up allocation.</summary>
    public int SelectedAttr => snap.Bind.SelectedAttr;
    /// <summary>Gets the count of visible list rows on the current right-hand tab.</summary>
    public int VisibleRowCount => snap.Bind.ListScroll.VisibleCount;
    /// <summary>Gets the highlighted visible row slot (0..MaxVisibleRows-1).</summary>
    public int SelectedSlot => snap.Bind.ListScroll.SelectedSlot;
    /// <summary>Gets the live scroll state for the right-hand list.</summary>
    public ModernListScroll ListScroll => snap.Bind.ListScroll;
    /// <summary>Gets whether the current right-hand list requires scrolling.</summary>
    public bool CanScroll => snap.Bind.ListScroll.CanScroll;
    /// <summary>Gets the formatted visible range badge (e.g. <c>1-10 / 24</c>).</summary>
    public string RangeLabel => snap.Bind.ListScroll.FormatRange();
    /// <summary>Gets whether the currently selected Equipment row is already equipped.</summary>
    public bool IsSelectedEquipped => VisibleRowCount > 0 && IsRowEquipped(SelectedSlot);
    /// <summary>Gets whether the player's class can cast spells.</summary>
    public bool CanCastSpells => snap.Mode.CanCastSpells;
    /// <summary>Gets the bottom panel feedback or item summary text.</summary>
    public string FeedbackText => snap.Info.FeedbackText;
    /// <summary>Gets the formatted Quest &amp; Staff of Chaos summary shown on the Quests tab.</summary>
    public string QuestSummary => snap.Info.QuestSummary;
    /// <summary>Gets whether an inspection notice or drop confirmation modal is visible.</summary>
    public bool HasModal => snap.Mode.HasModal;
    /// <summary>Gets whether the active modal is a Yes/No drop confirmation dialog.</summary>
    public bool IsConfirmModal => snap.Mode.IsConfirmModal;
    /// <summary>Gets the text displayed in the active modal dialog.</summary>
    public string ModalText => snap.Info.ModalText;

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

    /// <summary>Refreshes character stats, paperdoll texture, list rows, and polls Modern controls.</summary>
    public void Update(CharSheetState sheet) => Update(sheet, true);

    /// <summary>Refreshes character stats, paperdoll texture, list rows, and optionally polls Modern controls.</summary>
    public void Update(CharSheetState sheet, bool pollInput)
    {
        snap.Bind.Sheet = sheet;
        snap.Bind.IsGamepadActive = menuFocus.IsGamepadActive;
        RefreshPlayerStats(sheet);
        snap.Info.FeedbackText = sheet.Runtime.PanelLines.Count > 0 ? string.Join("  ", sheet.Runtime.PanelLines) : string.Empty;
        snap.Info.QuestSummary = sheet.BuildQuestProgressText();
        listBuilder.PopulateRows(
            sheet, snap.Bind.ActiveTab, ref snap.Bind.ListScroll, rowLabels, rowEquipped, rowMagic, rowRawIndices);
        RefreshModals(sheet);
        sheet.ModernDrawPixels();
        snap.Bind.PaperdollTex = dynamicSprites.UpdateCroppedClassicView(appFramebuffer.Screen, 172, 0, 148, 200);

        if (!pollInput || sheet.IsTextEntryActive)
            return;

        PollControls(sheet);
    }

    /// <summary>Switches the active right-hand panel tab.</summary>
    public void SetTab(ModernCharSheetTab tab)
    {
        if (tab == ModernCharSheetTab.Spells && !snap.Mode.CanCastSpells)
            return;

        snap.Bind.ActiveTab = tab;
        snap.Bind.ListScroll.Reset(MaxVisibleRows);
    }

    /// <summary>Selects and activates (equip/unequip or select spell) visible slot <paramref name="slot"/>.</summary>
    public void ActivateSlot(int slot)
    {
        var invalidSlot = (uint)slot >= (uint)snap.Bind.ListScroll.VisibleCount;

        if (snap.Bind.Sheet == null || invalidSlot || snap.Bind.ActiveTab == ModernCharSheetTab.Quests)
            return;

        snap.Bind.ListScroll.SelectedSlot = slot;
        snap.Bind.Sheet.ModernActivateRow(snap.Bind.ActiveTab == ModernCharSheetTab.Spells, rowRawIndices[slot]);
    }

    /// <summary>Scrolls the active right-hand list by <paramref name="delta"/> rows.</summary>
    public void ScrollBy(int delta) => RefreshListIfMoved(snap.Bind.ListScroll.ScrollBy(delta));

    /// <summary>Applies mouse wheel scrolling to the active right-hand list.</summary>
    public void ScrollByWheel(float wheelY) => RefreshListIfMoved(snap.Bind.ListScroll.ScrollByWheel(wheelY));

    /// <summary>Sets right-hand list scroll offset from a normalized scrollbar track fraction.</summary>
    public void SetScrollFraction(float fraction) => RefreshListIfMoved(snap.Bind.ListScroll.SetFraction(fraction));

    /// <summary>Uses the currently selected inventory item (potion/scroll/magic item).</summary>
    public void UseSelected()
    {
        if (snap.Bind.Sheet != null && snap.Bind.ActiveTab == ModernCharSheetTab.Equipment && (uint)SelectedSlot < (uint)VisibleRowCount)
            snap.Bind.Sheet.ModernUseRow(rowRawIndices[SelectedSlot]);
    }

    /// <summary>Requests dropping the currently selected inventory item.</summary>
    public void DropSelected()
    {
        if (snap.Bind.Sheet != null && snap.Bind.ActiveTab == ModernCharSheetTab.Equipment && (uint)SelectedSlot < (uint)VisibleRowCount)
            snap.Bind.Sheet.ModernRequestDropRow(rowRawIndices[SelectedSlot]);
    }

    /// <summary>Opens the classic detailed inspection description for the currently selected item or spell.</summary>
    public void InspectSelected()
    {
        if (snap.Bind.Sheet != null && snap.Bind.ActiveTab != ModernCharSheetTab.Quests && (uint)SelectedSlot < (uint)VisibleRowCount)
            snap.Bind.Sheet.ModernInspectRow(snap.Bind.ActiveTab == ModernCharSheetTab.Spells, rowRawIndices[SelectedSlot]);
    }

    /// <summary>Spends or refunds one level-up bonus point on attribute <paramref name="attrIndex"/>.</summary>
    public void AdjustBonusAttr(int attrIndex, int delta)
    {
        if (snap.Bind.Sheet == null || !snap.Mode.InLevelUpMode)
            return;

        snap.Bind.SelectedAttr = Math.Clamp(attrIndex, 0, WorldPlayer.AttributeCount - 1);

        if (delta > 0)
            snap.Bind.Sheet.LevelUp.TrySpendPoint(snap.Bind.SelectedAttr);
        else if (delta < 0)
            snap.Bind.Sheet.LevelUp.TryUndoPoint(snap.Bind.SelectedAttr);
    }

    /// <summary>Begins inline renaming of the character.</summary>
    public void BeginRename() => snap.Bind.Sheet?.ModernBeginRename();

    /// <summary>Resolves the active modal (confirm/cancel drop or dismiss info box).</summary>
    public void ResolveModal(bool confirm)
    {
        if (snap.Bind.Sheet == null)
            return;

        if (snap.Mode.IsConfirmModal)
            snap.Bind.Sheet.ModernConfirmDrop(confirm);
        else snap.Bind.Sheet.ModernDismissModal();
    }

    /// <summary>Closes the Character Sheet and resumes gameplay.</summary>
    public void Close() => snap.Bind.Sheet?.ModernClose();

    /// <summary>Clears cached sheet references on unmount.</summary>
    public void Reset()
    {
        snap.Bind.Sheet = null;
        snap.Bind.ListScroll.Reset(MaxVisibleRows);
        snap.Bind.ActiveTab = ModernCharSheetTab.Equipment;
    }

    private void RefreshListIfMoved(bool moved)
    {
        if (moved && snap.Bind.Sheet != null)
            listBuilder.PopulateRows(
                snap.Bind.Sheet, snap.Bind.ActiveTab, ref snap.Bind.ListScroll, rowLabels, rowEquipped, rowMagic, rowRawIndices);
    }

    private void RefreshPlayerStats(CharSheetState sheet)
    {
        var p = sheet.Session.Player;
        snap.Mode.CanCastSpells = p.Identity.CanCastSpells;
        snap.Mode.InLevelUpMode = sheet.LevelUp.InLevelUpMode || sheet.LevelUp.BonusPoints > 0;
        snap.Stats.Name = sheet.Runtime.NameEdit.IsEditing ? $"{sheet.Runtime.NameEdit.DraftName}_" : p.Identity.Name;
        snap.Stats.RaceClass = listBuilder.ResolveRaceClass(p);
        snap.Stats.LevelLine = snap.Mode.InLevelUpMode
            ? $"LEVEL {p.Identity.Level + 1} - {sheet.LevelUp.BonusPoints} BONUS PTS"
            : $"LEVEL {p.Identity.Level + 1}";

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            var cur = p.Attributes.Attrs256[i];
            var bas = p.Attributes.BaseAttrs256[i];
            attrValues[i] = ArenaRng.Attr256ToPercent(cur).ToString(CultureInfo.InvariantCulture);
            attrTones[i] = snap.Mode.InLevelUpMode ? 0 : (cur > bas ? 1 : (cur < bas ? -1 : 0));
        }

        var d = p.Vitals.Derived;
        var atk = ArenaRng.Scale256ToPercentSigned(d.Combat.AttackMod) / 5;
        var def = ArenaRng.Scale256ToPercentSigned(d.Combat.DefenceMod) / 5;
        var mdef = -(ArenaRng.Scale256ToPercentSigned(d.Vitals.MagicDef) / 5);
        var pers = ArenaRng.Scale256ToPercentSigned(d.Vitals.PersonalityMod) / 5;
        snap.Info.ModLine1 = $"DMG {FmtSign(d.Combat.DamageMod)}  |  ATK {FmtSign(atk)}  |  DEF {FmtSign(def)}";
        snap.Info.ModLine2 = $"M.DEF {FmtSign(mdef)}  |  HEAL {FmtSign(d.Vitals.HealMod)}  |  PERS {FmtSign(pers)}";

        var curFat = ArenaRng.Scale256ToPercentUnsigned(p.Vitals.Fatigue >> 6);
        var maxFat = ArenaRng.Scale256ToPercentUnsigned(p.Attributes.Attrs256[0] + p.Attributes.Attrs256[5]);
        var maxW = ArenaRng.Scale256ToPercentUnsigned(d.Vitals.MaxWeight);
        var curW = ModernCharSheetListBuilder.ComputeCarriedWeightKg(p.Pack.Inventory);
        snap.Stats.HpText = $"{p.Vitals.Hp} / {p.Vitals.MaxHp}";
        snap.Stats.FatigueText = $"{curFat} / {maxFat}";
        snap.Stats.SpText = $"{p.Vitals.Sp} / {p.Vitals.MaxSp}";
        snap.Stats.GoldText = $"{p.Status.Gold} gp";
        snap.Stats.XpText = $"{p.Status.Xp} XP";
        snap.Info.WeightText = $"{curW:F1} / {maxW} kg";
    }

    private void RefreshModals(CharSheetState sheet)
    {
        var confirm = sheet.Runtime.Modal.ConfirmPrompt;
        var message = sheet.Runtime.Modal.ModalMessage;
        snap.Mode.IsConfirmModal = !string.IsNullOrEmpty(confirm);
        snap.Mode.HasModal = snap.Mode.IsConfirmModal || !string.IsNullOrEmpty(message);
        snap.Info.ModalText = snap.Mode.IsConfirmModal ? confirm! : (message ?? string.Empty);
    }

    private void PollControls(CharSheetState sheet)
    {
        if (snap.Mode.HasModal)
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

        if (snap.Mode.InLevelUpMode)
        {
            PollLevelUpControls();
            return;
        }

        if (modernControls.MenuTabNext.WasPressed)
            CycleTab(1);
        else if (modernControls.MenuTabPrev.WasPressed)
            CycleTab(-1);

        var nav = modernControls.MenuNavigate.DigitalStep;
        var moved = (nav.Y != 0 && menuFocus.StepList(ref snap.Bind.ListScroll, nav.Y))
            | snap.Bind.ListScroll.ScrollByStick(modernControls.MenuScroll.Value.Y, 1f / 60f);

        if (moved)
            listBuilder.PopulateRows(
                sheet, snap.Bind.ActiveTab, ref snap.Bind.ListScroll, rowLabels, rowEquipped, rowMagic, rowRawIndices);

        if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight)
            ActivateSlot(SelectedSlot);
        else if (modernControls.MenuSecondary.WasPressed)
            UseSelected();
        else if (modernControls.MenuTertiary.WasPressed)
            DropSelected();
        else if (modernControls.MenuInspect.WasPressed)
            InspectSelected();
    }

    private void PollLevelUpControls()
    {
        var navLvl = modernControls.MenuNavigate.DigitalStep;
        var adj = modernControls.MenuAdjust.DigitalStep;

        if (navLvl.Y != 0)
            snap.Bind.SelectedAttr = menuFocus.StepClamped(snap.Bind.SelectedAttr, navLvl.Y, WorldPlayer.AttributeCount);

        if (navLvl.X > 0 || adj > 0)
            AdjustBonusAttr(snap.Bind.SelectedAttr, 1);
        else if (navLvl.X < 0 || adj < 0)
            AdjustBonusAttr(snap.Bind.SelectedAttr, -1);
        else if (modernControls.MenuConfirm.WasPressed)
            Close();
    }

    private void CycleTab(int dir)
    {
        var next = ((int)snap.Bind.ActiveTab + dir + 3) % 3;

        if ((ModernCharSheetTab)next == ModernCharSheetTab.Spells && !snap.Mode.CanCastSpells)
            next = (next + dir + 3) % 3;

        SetTab((ModernCharSheetTab)next);
    }

    private static string FmtSign(int v) => v >= 0 ? $"+{v}" : v.ToString(CultureInfo.InvariantCulture);
}
