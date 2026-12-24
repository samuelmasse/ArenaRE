namespace ArenaRE;

/// <summary>
/// Live data model and KBM/Controller input controller for Modern Spell Picker, Use Item Picker,
/// Corpse/Loot Window, MessageBox, Dungeon Riddle Prompt, Palace Main-Quest Prompt, and Death Screen.
/// </summary>
[App]
public class ModernPlayModalsData(
    AppArenaContent content,
    AppModernControls modernControls,
    ModernMenuFocus menuFocus)
{
    /// <summary>Maximum visible picker rows rendered at once.</summary>
    public const int MaxVisibleRows = 9;

    private readonly string[] rowLabels = new string[MaxVisibleRows];
    private readonly int[] rowPayloads = new int[MaxVisibleRows];
    private ModernListScroll listScroll;
    private ModalModeState mode;
    private ModalTextState text = new()
    {
        Title = string.Empty,
        BodyText = string.Empty,
        RiddleAnswer = string.Empty,
        PrimaryBtn = "CONTINUE [Enter]",
        SecondaryBtn = string.Empty,
    };

    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => mode.IsGamepadActive;
    /// <summary>Gets the active gameplay modal kind.</summary>
    public ActivePlayModal Modal => mode.Modal;
    /// <summary>Gets whether the active modal uses the scrollable picker layout (Spells, Use Item, Loot).</summary>
    public bool IsPickerLayout => mode.Modal is ActivePlayModal.SpellPicker or ActivePlayModal.UseItemPicker or ActivePlayModal.LootWindow;
    /// <summary>Gets the active modal heading.</summary>
    public string Title => text.Title;
    /// <summary>Gets the dialog body text (MessageBox, Riddle Question, Palace Prompt, or Death Screen).</summary>
    public string BodyText => text.BodyText;
    /// <summary>Gets the adaptive horizontal width for compact notices and wide narrative message boxes.</summary>
    public float NoticeCardWidth => mode.NoticeCardWidth;
    /// <summary>Gets the adaptive text alignment for notices (centered) vs multi-sentence story boxes (left-aligned).</summary>
    public Alignment NoticeAlignment => mode.NoticeAlignment;
    /// <summary>Gets the adaptive horizontal width for Riddle and Main-Quest dialog cards.</summary>
    public float DialogCardWidth => mode.Modal == ActivePlayModal.MainQuestPrompt ? 780f : 640f;
    /// <summary>Gets the text alignment for Riddle (centered verse) vs Main-Quest dialog (left-aligned prose).</summary>
    public Alignment DialogAlignment => mode.Modal == ActivePlayModal.MainQuestPrompt ? Alignment.Left | Alignment.Top : Alignment.Center;
    /// <summary>Gets the live typed dungeon riddle answer with caret.</summary>
    public string RiddleAnswer => text.RiddleAnswer;
    /// <summary>Gets the primary dialog button text.</summary>
    public string PrimaryBtn => text.PrimaryBtn;
    /// <summary>Gets the secondary dialog button text (empty if single button).</summary>
    public string SecondaryBtn => text.SecondaryBtn;
    /// <summary>Gets the count of visible picker rows.</summary>
    public int VisibleRowCount => listScroll.VisibleCount;
    /// <summary>Gets the highlighted visible picker row index (0..MaxVisibleRows-1).</summary>
    public int SelectedSlot => listScroll.SelectedSlot;
    /// <summary>Gets the live scroll state for active picker lists.</summary>
    public ModernListScroll ListScroll => listScroll;
    /// <summary>Gets whether the active picker list requires scrolling.</summary>
    public bool CanScroll => listScroll.CanScroll;
    /// <summary>Gets the visible range badge (e.g. <c>1-9 / 14</c>) for active picker lists.</summary>
    public string RangeLabel => listScroll.FormatRange();

    /// <summary>Gets the display label for visible picker row <paramref name="slot"/>.</summary>
    public string GetRowLabel(int slot) => (uint)slot < (uint)rowLabels.Length ? rowLabels[slot] ?? string.Empty : string.Empty;

    /// <summary>Refreshes active gameplay modal data and processes Modern KBM/Controller controls.</summary>
    public void Update(LevelPlayState play) => Update(play, true);

    /// <summary>Refreshes active gameplay modal data and optionally processes Modern KBM/Controller controls.</summary>
    public void Update(LevelPlayState play, bool pollInput)
    {
        mode.Play = play;
        mode.Modal = play.CurrentModal;
        mode.IsGamepadActive = menuFocus.IsGamepadActive;

        if (mode.Modal != mode.LastModal)
        {
            mode.LastModal = mode.Modal;
            listScroll.Reset(MaxVisibleRows);
        }

        if (IsPickerLayout)
            PopulatePicker(play);
        else PopulateDialog(play);

        if (pollInput)
            PollControls(play);
    }

    /// <summary>Activates visible picker slot <paramref name="slot"/>.</summary>
    public void ActivatePickerRow(int slot)
    {
        if (mode.Play == null || (uint)slot >= (uint)listScroll.VisibleCount)
            return;

        listScroll.SelectedSlot = slot;
        var payload = rowPayloads[slot];
        var picker = mode.Play.ModalDispatcher.Picker;

        if (mode.Modal == ActivePlayModal.SpellPicker)
            picker.ModernCastSpellIndex(payload);
        else if (mode.Modal == ActivePlayModal.UseItemPicker)
            picker.ModernUseInventorySlot(payload);
        else if (mode.Modal == ActivePlayModal.LootWindow)
            picker.ModernCollectLootRow(payload);
    }

    /// <summary>Scrolls the active picker list by <paramref name="delta"/> rows.</summary>
    public void ScrollBy(int delta)
    {
        if (listScroll.ScrollBy(delta) && mode.Play != null && IsPickerLayout)
            PopulatePicker(mode.Play);
    }

    /// <summary>Applies mouse wheel scrolling to the active picker list.</summary>
    public void ScrollByWheel(float wheelY)
    {
        if (listScroll.ScrollByWheel(wheelY) && mode.Play != null && IsPickerLayout)
            PopulatePicker(mode.Play);
    }

    /// <summary>Sets picker scroll offset from a normalized scrollbar track fraction.</summary>
    public void SetScrollFraction(float fraction)
    {
        if (listScroll.SetFraction(fraction) && mode.Play != null && IsPickerLayout)
            PopulatePicker(mode.Play);
    }

    /// <summary>Collects all remaining gold and items from an open Loot Window.</summary>
    public void TakeAllLoot() => mode.Play?.ModalDispatcher.Picker.ModernTakeAllLoot();

    /// <summary>Closes an active picker modal.</summary>
    public void ClosePicker() => mode.Play?.ModalDispatcher.Picker.ModernClose();

    /// <summary>Executes primary (true) or secondary/cancel (false) button on the active dialog modal.</summary>
    public void ResolveDialog(bool primary)
    {
        if (mode.Play == null)
            return;

        switch (mode.Modal)
        {
            case ActivePlayModal.MessageBox:
                mode.Play.ModalDispatcher.MessageBox.ModernDismiss();
                break;
            case ActivePlayModal.RiddlePrompt:
                if (primary)
                    mode.Play.ModalDispatcher.Riddle.ModernSubmit();
                else mode.Play.ModalDispatcher.Riddle.ModernCancel();
                break;
            case ActivePlayModal.MainQuestPrompt:
                mode.Play.ModalDispatcher.Palace.ModernResolveMainQuestPrompt(primary);
                break;
            case ActivePlayModal.CampRoomHoursConfirm:
                mode.Play.ModalDispatcher.Camp.ModernResolveRoomHoursConfirm(primary);
                break;
            case ActivePlayModal.DeathScreen:
                mode.Play.ModalDispatcher.OptionsSave.FadeToDefeatEnding();
                break;
            default:
                mode.Play.Runtime.Core.Selection.Modal = ActivePlayModal.None;
                break;
        }
    }

    /// <summary>Clears cached modal state on unmount.</summary>
    public void Reset()
    {
        mode.Play = null;
        listScroll.Reset(MaxVisibleRows);
        mode.LastModal = ActivePlayModal.None;
    }

    private void PopulatePicker(LevelPlayState play)
    {
        var tables = content.IsLoaded ? content.Catalog.Tables : default;
        var labels = new List<string>();
        var payloads = new List<int>();

        if (mode.Modal == ActivePlayModal.SpellPicker)
        {
            text.Title = "CAST SPELL";
            var known = play.Session.Player.Pack.KnownSpellIds;

            for (var i = 0; i < known.Count; i++)
            {
                var sp = play.Session.State.Archive.TryGetSpell(known[i]);
                var cost = sp != null ? play.Sim.Magic.GetCastingCost(sp.Value) : 0;
                labels.Add(sp != null ? $"{sp.Value.Name}  ({cost} SP)" : $"Spell #{known[i]}");
                payloads.Add(i);
            }
        }
        else if (mode.Modal == ActivePlayModal.UseItemPicker)
            CollectUsableItems(play, tables, labels, payloads);
        else if (mode.Modal == ActivePlayModal.LootWindow)
            CollectLootRows(play, tables, labels, payloads);

        listScroll.SyncTotal(labels.Count, MaxVisibleRows);

        for (var i = 0; i < listScroll.VisibleCount; i++)
        {
            rowLabels[i] = labels[listScroll.ScrollOffset + i];
            rowPayloads[i] = payloads[listScroll.ScrollOffset + i];
        }
    }

    private void CollectUsableItems(LevelPlayState play, ExeGameTables tables, List<string> labels, List<int> payloads)
    {
        text.Title = "USE MAGIC ITEM / POTION";
        var inv = play.Session.Player.Pack.Inventory;

        for (var i = 0; i < inv.Length; i++)
        {
            if (!play.RenderHelper.ModalRenderer.IsInventorySlotUsable(i))
                continue;

            var item = inv[i];
            var name = ItemNamingRules.GetDisplayName(item, tables);
            labels.Add(item.DosCategory == InventoryItem.DosCategoryStack ? $"{name} ({item.StackCount})" : name);
            payloads.Add(i);
        }
    }

    private void CollectLootRows(LevelPlayState play, ExeGameTables tables, List<string> labels, List<int> payloads)
    {
        text.Title = "LOOT PILE";
        var pile = play.ModalDispatcher.Picker.ModernGetActiveLootPile();

        if (pile == null)
            return;

        var row = 0;

        if (pile.Gold > 0)
        {
            labels.Add($"{pile.Gold} Gold Pieces");
            payloads.Add(row++);
        }

        for (var i = 0; i < pile.Items.Count; i++)
        {
            labels.Add(ItemNamingRules.GetDisplayName(pile.Items[i], tables));
            payloads.Add(row++);
        }
    }

    private void PopulateDialog(LevelPlayState play)
    {
        text.RiddleAnswer = string.Empty;
        text.SecondaryBtn = string.Empty;

        switch (mode.Modal)
        {
            case ActivePlayModal.MessageBox:
                text.Title = string.Empty;
                text.BodyText = ArenaRetroTextHelper.ReflowDosText(play.ActiveMessageBoxText);
                text.PrimaryBtn = mode.IsGamepadActive ? "OK (A)" : "OK [Enter]";
                break;
            case ActivePlayModal.RiddlePrompt:
                text.Title = "DUNGEON RIDDLE";
                var riddle = play.Runtime.Modal.ModalCursor.ActiveRiddle;
                text.BodyText = riddle.HasValue ? ArenaRetroTextHelper.ReflowDosText(riddle.Value.QuestionText, true) : string.Empty;
                text.RiddleAnswer = $"{play.Runtime.ModalBuffers.RiddleEdit.Text}_";
                text.PrimaryBtn = mode.IsGamepadActive ? "ANSWER (Start)" : "ANSWER [Enter]";
                text.SecondaryBtn = mode.IsGamepadActive ? "CANCEL (B)" : "CANCEL [Esc]";
                break;
            case ActivePlayModal.MainQuestPrompt:
                text.Title = "ROYAL AUDIENCE";
                var questPrompt = play.Runtime.Modal.StoryState.MainQuestPrompt.ActivePromptText ?? "Will you accept this quest?";
                text.BodyText = ArenaRetroTextHelper.ReflowDosText(questPrompt);
                text.PrimaryBtn = mode.IsGamepadActive ? "YES, ACCEPT (A)" : "YES, ACCEPT [Enter]";
                text.SecondaryBtn = mode.IsGamepadActive ? "DECLINE (B)" : "DECLINE [Esc]";
                break;
            case ActivePlayModal.CampRoomHoursConfirm:
                text.Title = "REST";
                text.BodyText = ArenaRetroTextHelper.ReflowDosText(play.Runtime.Modal.RestState.PendingRoomConfirmPrompt);
                text.PrimaryBtn = mode.IsGamepadActive ? "YES (A)" : "YES [Enter]";
                text.SecondaryBtn = mode.IsGamepadActive ? "NO (B)" : "NO [Esc]";
                break;
            case ActivePlayModal.DeathScreen:
                text.Title = "YOU HAVE DIED";
                text.BodyText = "You have died.";
                text.PrimaryBtn = mode.IsGamepadActive ? "CONTINUE (A)" : "CONTINUE [Enter]";
                break;
            default:
                text.Title = "ARENA";
                text.BodyText = string.Empty;
                text.PrimaryBtn = mode.IsGamepadActive ? "CLOSE (B)" : "CLOSE [Esc]";
                break;
        }

        mode.NoticeCardWidth = ArenaRetroTextHelper.ResolveNoticeWidth(text.BodyText);
        mode.NoticeAlignment = ArenaRetroTextHelper.ResolveNoticeAlignment(text.BodyText);
    }

    private void PollControls(LevelPlayState play)
    {
        if (mode.Modal == ActivePlayModal.RiddlePrompt)
            return;

        if (IsPickerLayout)
        {
            if (modernControls.MenuCancel.WasPressed)
            {
                ClosePicker();
                return;
            }

            if (mode.Modal == ActivePlayModal.LootWindow && modernControls.MenuSecondary.WasPressed)
            {
                TakeAllLoot();
                return;
            }

            var navY = modernControls.MenuNavigate.DigitalStep.Y;
            var moved = (navY != 0 && menuFocus.StepList(ref listScroll, navY))
                | listScroll.ScrollByStick(modernControls.MenuScroll.Value.Y, 1f / 60f);

            if (moved)
                PopulatePicker(play);

            if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight && listScroll.VisibleCount > 0)
                ActivatePickerRow(listScroll.SelectedSlot);

            return;
        }

        if (modernControls.MenuConfirm.WasPressed)
            ResolveDialog(true);
        else if (modernControls.MenuCancel.WasPressed)
            ResolveDialog(false);
    }

    private struct ModalModeState
    {
        public LevelPlayState? Play;
        public ActivePlayModal Modal, LastModal;
        public float NoticeCardWidth;
        public Alignment NoticeAlignment;
        public bool IsGamepadActive;
    }

    private struct ModalTextState
    {
        public string Title, BodyText, RiddleAnswer, PrimaryBtn, SecondaryBtn;
    }
}
