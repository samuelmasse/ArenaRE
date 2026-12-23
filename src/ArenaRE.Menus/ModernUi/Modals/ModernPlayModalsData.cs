namespace ArenaRE;

/// <summary>
/// Live data model and KBM/Controller input controller for Modern Spell Picker, Use Item Picker,
/// Corpse/Loot Window, MessageBox, Dungeon Riddle Prompt, Palace Main-Quest Prompt, and Death Screen.
/// </summary>
[App]
public class ModernPlayModalsData(
    AppArenaContent content,
    AppModernControls modernControls,
    RootUiCursor uiCursor)
{
    /// <summary>Maximum visible picker rows rendered at once.</summary>
    public const int MaxVisibleRows = 9;

    private readonly string[] rowLabels = new string[MaxVisibleRows];
    private readonly int[] rowPayloads = new int[MaxVisibleRows];
    private ModernListScroll listScroll;
    private ModalSnap snap = new()
    {
        Title = string.Empty,
        BodyText = string.Empty,
        RiddleAnswer = string.Empty,
        PrimaryBtn = "CONTINUE [Enter]",
        SecondaryBtn = string.Empty,
    };

    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => snap.IsGamepadActive;
    /// <summary>Gets the active gameplay modal kind.</summary>
    public ActivePlayModal Modal => snap.Modal;
    /// <summary>Gets whether the active modal uses the scrollable picker layout (Spells, Use Item, Loot).</summary>
    public bool IsPickerLayout => snap.Modal is ActivePlayModal.SpellPicker or ActivePlayModal.UseItemPicker or ActivePlayModal.LootWindow;
    /// <summary>Gets the active modal heading.</summary>
    public string Title => snap.Title;
    /// <summary>Gets the dialog body text (MessageBox, Riddle Question, Palace Prompt, or Death Screen).</summary>
    public string BodyText => snap.BodyText;
    /// <summary>Gets the adaptive horizontal width for compact notices and wide narrative message boxes.</summary>
    public float NoticeCardWidth => snap.NoticeCardWidth;
    /// <summary>Gets the adaptive text alignment for notices (centered) vs multi-sentence story boxes (left-aligned).</summary>
    public Alignment NoticeAlignment => snap.NoticeAlignment;
    /// <summary>Gets the adaptive horizontal width for Riddle and Main-Quest dialog cards.</summary>
    public float DialogCardWidth => snap.Modal == ActivePlayModal.MainQuestPrompt ? 780f : 640f;
    /// <summary>Gets the text alignment for Riddle (centered verse) vs Main-Quest dialog (left-aligned prose).</summary>
    public Alignment DialogAlignment => snap.Modal == ActivePlayModal.MainQuestPrompt
        ? Alignment.Left | Alignment.Top
        : Alignment.Center;
    /// <summary>Gets the live typed dungeon riddle answer with caret.</summary>
    public string RiddleAnswer => snap.RiddleAnswer;
    /// <summary>Gets the primary dialog button text.</summary>
    public string PrimaryBtn => snap.PrimaryBtn;
    /// <summary>Gets the secondary dialog button text (empty if single button).</summary>
    public string SecondaryBtn => snap.SecondaryBtn;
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

    /// <summary>Refreshes active gameplay modal data and optionally processes Modern KBM/Controller controls.</summary>
    public void Update(LevelPlayState play, bool pollInput = true)
    {
        snap.Play = play;
        snap.Modal = play.CurrentModal;
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;

        if (snap.Modal != snap.LastModal)
        {
            snap.LastModal = snap.Modal;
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
        if (snap.Play == null || (uint)slot >= (uint)listScroll.VisibleCount)
            return;

        listScroll.SelectedSlot = slot;
        var payload = rowPayloads[slot];
        var picker = snap.Play.ModalDispatcher.Picker;

        if (snap.Modal == ActivePlayModal.SpellPicker)
            picker.ModernCastSpellIndex(payload);
        else if (snap.Modal == ActivePlayModal.UseItemPicker)
            picker.ModernUseInventorySlot(payload);
        else if (snap.Modal == ActivePlayModal.LootWindow)
            picker.ModernCollectLootRow(payload);
    }

    /// <summary>Scrolls the active picker list by <paramref name="delta"/> rows.</summary>
    public void ScrollBy(int delta)
    {
        if (listScroll.ScrollBy(delta) && snap.Play != null && IsPickerLayout)
            PopulatePicker(snap.Play);
    }

    /// <summary>Applies mouse wheel scrolling to the active picker list.</summary>
    public void ScrollByWheel(float wheelY)
    {
        if (listScroll.ScrollByWheel(wheelY) && snap.Play != null && IsPickerLayout)
            PopulatePicker(snap.Play);
    }

    /// <summary>Sets picker scroll offset from a normalized scrollbar track fraction.</summary>
    public void SetScrollFraction(float fraction)
    {
        if (listScroll.SetFraction(fraction) && snap.Play != null && IsPickerLayout)
            PopulatePicker(snap.Play);
    }

    /// <summary>Collects all remaining gold and items from an open Loot Window.</summary>
    public void TakeAllLoot() => snap.Play?.ModalDispatcher.Picker.ModernTakeAllLoot();

    /// <summary>Closes an active picker modal.</summary>
    public void ClosePicker() => snap.Play?.ModalDispatcher.Picker.ModernClose();

    /// <summary>Executes primary (true) or secondary/cancel (false) button on the active dialog modal.</summary>
    public void ResolveDialog(bool primary)
    {
        if (snap.Play == null)
            return;

        switch (snap.Modal)
        {
            case ActivePlayModal.MessageBox:
                snap.Play.ModalDispatcher.MessageBox.ModernDismiss();
                break;
            case ActivePlayModal.RiddlePrompt:
                if (primary)
                    snap.Play.ModalDispatcher.Riddle.ModernSubmit();
                else snap.Play.ModalDispatcher.Riddle.ModernCancel();
                break;
            case ActivePlayModal.MainQuestPrompt:
                snap.Play.ModalDispatcher.Palace.ModernResolveMainQuestPrompt(primary);
                break;
            case ActivePlayModal.DeathScreen:
                snap.Play.ModalDispatcher.OptionsSave.FadeToDefeatEnding();
                break;
            default:
                snap.Play.Runtime.Core.Selection.Modal = ActivePlayModal.None;
                break;
        }
    }

    /// <summary>Clears cached modal state on unmount.</summary>
    public void Reset()
    {
        snap.Play = null;
        listScroll.Reset(MaxVisibleRows);
        snap.LastModal = ActivePlayModal.None;
    }

    private void PopulatePicker(LevelPlayState play)
    {
        var tables = content.IsLoaded ? content.Catalog.Tables : default;
        var labels = new List<string>();
        var payloads = new List<int>();

        if (snap.Modal == ActivePlayModal.SpellPicker)
        {
            snap.Title = "CAST SPELL";
            var known = play.Session.Player.Pack.KnownSpellIds;

            for (var i = 0; i < known.Count; i++)
            {
                var sp = play.Session.State.Archive.TryGetSpell(known[i]);
                var cost = sp != null ? play.Sim.Magic.GetCastingCost(sp.Value) : 0;
                labels.Add(sp != null ? $"{sp.Value.Name}  ({cost} SP)" : $"Spell #{known[i]}");
                payloads.Add(i);
            }
        }
        else if (snap.Modal == ActivePlayModal.UseItemPicker)
        {
            snap.Title = "USE MAGIC ITEM / POTION";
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
        else if (snap.Modal == ActivePlayModal.LootWindow)
        {
            snap.Title = "LOOT PILE";
            var pile = play.ModalDispatcher.Picker.ModernGetActiveLootPile();

            if (pile != null)
            {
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
        }

        listScroll.SyncTotal(labels.Count, MaxVisibleRows);

        for (var i = 0; i < listScroll.VisibleCount; i++)
        {
            rowLabels[i] = labels[listScroll.ScrollOffset + i];
            rowPayloads[i] = payloads[listScroll.ScrollOffset + i];
        }
    }

    private void PopulateDialog(LevelPlayState play)
    {
        snap.RiddleAnswer = string.Empty;
        snap.SecondaryBtn = string.Empty;

        switch (snap.Modal)
        {
            case ActivePlayModal.MessageBox:
                snap.Title = string.Empty;
                snap.BodyText = ArenaRetroTextHelper.ReflowDosText(play.ActiveMessageBoxText, preserveLineBreaks: false);
                snap.PrimaryBtn = snap.IsGamepadActive ? "OK (A)" : "OK [Enter]";
                break;
            case ActivePlayModal.RiddlePrompt:
                snap.Title = "DUNGEON RIDDLE";
                var riddle = play.Runtime.Modal.ModalCursor.ActiveRiddle;
                snap.BodyText = riddle.HasValue
                    ? ArenaRetroTextHelper.ReflowDosText(riddle.Value.QuestionText, preserveLineBreaks: true)
                    : string.Empty;
                snap.RiddleAnswer = $"{play.Runtime.ModalBuffers.RiddleEdit.Text}_";
                snap.PrimaryBtn = snap.IsGamepadActive ? "ANSWER (Start)" : "ANSWER [Enter]";
                snap.SecondaryBtn = snap.IsGamepadActive ? "CANCEL (B)" : "CANCEL [Esc]";
                break;
            case ActivePlayModal.MainQuestPrompt:
                snap.Title = "ROYAL AUDIENCE";
                var questPrompt = play.Runtime.Modal.StoryState.ActiveMainQuestPromptText
                    ?? "Will you accept this quest?";
                snap.BodyText = ArenaRetroTextHelper.ReflowDosText(questPrompt, preserveLineBreaks: false);
                snap.PrimaryBtn = snap.IsGamepadActive ? "YES, ACCEPT (A)" : "YES, ACCEPT [Enter]";
                snap.SecondaryBtn = snap.IsGamepadActive ? "DECLINE (B)" : "DECLINE [Esc]";
                break;
            case ActivePlayModal.DeathScreen:
                snap.Title = "YOU HAVE DIED";
                snap.BodyText = "You have died.";
                snap.PrimaryBtn = snap.IsGamepadActive ? "CONTINUE (A)" : "CONTINUE [Enter]";
                break;
            default:
                snap.Title = "ARENA";
                snap.BodyText = string.Empty;
                snap.PrimaryBtn = snap.IsGamepadActive ? "CLOSE (B)" : "CLOSE [Esc]";
                break;
        }

        snap.NoticeCardWidth = ArenaRetroTextHelper.ResolveNoticeWidth(snap.BodyText);
        snap.NoticeAlignment = ArenaRetroTextHelper.ResolveNoticeAlignment(snap.BodyText);
    }

    private void PollControls(LevelPlayState play)
    {
        if (snap.Modal == ActivePlayModal.RiddlePrompt)
            return;

        if (IsPickerLayout)
        {
            if (modernControls.MenuCancel.WasPressed)
            {
                ClosePicker();
                return;
            }

            if (snap.Modal == ActivePlayModal.LootWindow && modernControls.MenuSecondary.WasPressed)
            {
                TakeAllLoot();
                return;
            }

            var navY = modernControls.MenuNavigate.DigitalStep.Y;
            var moved = (navY != 0 && listScroll.StepSelection(navY))
                | listScroll.ScrollByStick(modernControls.MenuScroll.Value.Y, 1f / 60f);

            if (moved)
                PopulatePicker(play);

            if (modernControls.MenuConfirm.WasPressed && listScroll.VisibleCount > 0)
                ActivatePickerRow(listScroll.SelectedSlot);

            return;
        }

        if (modernControls.MenuConfirm.WasPressed)
            ResolveDialog(true);
        else if (modernControls.MenuCancel.WasPressed)
            ResolveDialog(false);
    }

    private struct ModalSnap
    {
        public LevelPlayState? Play;
        public ActivePlayModal Modal;
        public ActivePlayModal LastModal;
        public string Title;
        public string BodyText;
        public string RiddleAnswer;
        public string PrimaryBtn;
        public string SecondaryBtn;
        public float NoticeCardWidth;
        public Alignment NoticeAlignment;
        public bool IsGamepadActive;
    }
}
