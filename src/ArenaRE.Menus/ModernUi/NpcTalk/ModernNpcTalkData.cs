namespace ArenaRE;

/// <summary>Live data model and KBM/Controller input controller for Modern NPC Dialogue over the 3D street.</summary>
[App]
public class ModernNpcTalkData(AppModernControls modernControls, ModernMenuFocus menuFocus)
{
    /// <summary>Maximum visible choices displayed simultaneously in the stacked marble menu.</summary>
    public const int MaxVisibleChoices = 7;

    private readonly List<string> allChoices = [];
    private readonly string[] visibleChoices = new string[MaxVisibleChoices];
    private TalkViewState view = new()
    {
        LastMode = (NpcTalkMenuMode)(-1),
        SpeakerName = string.Empty,
        DialogueBody = string.Empty,
        MenuTitle = "ASK ABOUT ?",
        ScrollRangeLabel = string.Empty,
    };
    private TalkScrollState scroll;

    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => view.IsGamepadActive;
    /// <summary>Gets the speaking townsfolk NPC's display name.</summary>
    public string SpeakerName => view.SpeakerName;
    /// <summary>Gets the active greeting, direction, or rumor dialogue text.</summary>
    public string DialogueBody => view.DialogueBody;
    /// <summary>Gets the right-hand choice panel heading.</summary>
    public string MenuTitle => view.MenuTitle;
    /// <summary>Gets the visible range summary when choices exceed one page (e.g. <c>1-7 / 10</c>).</summary>
    public string ScrollRangeLabel => view.ScrollRangeLabel;
    /// <summary>Gets whether Escape/Cancel steps back to a parent talk menu rather than leaving conversation.</summary>
    public bool IsInSubmenu => view.LastMode is NpcTalkMenuMode.WhereIsCategory
        or NpcTalkMenuMode.WhereIsSpecific
        or NpcTalkMenuMode.RumorsMenu;
    /// <summary>Gets whether the NPC conversation is showing a text reply awaiting Continue.</summary>
    public bool IsTextReply => view.LastMode == NpcTalkMenuMode.TextReply;
    /// <summary>Gets the total number of choices in the active menu.</summary>
    public int TotalCount => scroll.TotalCount;
    /// <summary>Gets the count of visible dialogue choice rows.</summary>
    public int VisibleCount => scroll.VisibleCount;
    /// <summary>Gets the highlighted visible slot index (0..MaxVisibleChoices-1).</summary>
    public int SelectedSlot => scroll.SelectedSlot;
    /// <summary>Gets the top scrolled choice index.</summary>
    public int ScrollOffset => scroll.ScrollOffset;
    /// <summary>Gets the maximum valid <see cref="ScrollOffset"/> for the active menu.</summary>
    public int MaxScrollOffset => Math.Max(0, scroll.TotalCount - MaxVisibleChoices);
    /// <summary>Gets whether the active choice list has more entries than fit on one page.</summary>
    public bool CanScroll => scroll.TotalCount > MaxVisibleChoices;
    /// <summary>Gets whether the choice list can scroll upward.</summary>
    public bool CanScrollUp => scroll.ScrollOffset > 0;
    /// <summary>Gets whether the choice list can scroll downward.</summary>
    public bool CanScrollDown => scroll.ScrollOffset < MaxScrollOffset;

    /// <summary>Gets the display text for visible choice slot <paramref name="slot"/>.</summary>
    public string GetChoiceLabel(int slot) =>
        (uint)slot < (uint)visibleChoices.Length ? visibleChoices[slot] ?? string.Empty : string.Empty;

    /// <summary>Refreshes speaker text and dialogue choices while polling Modern menu controls.</summary>
    public void Update(NpcTalkState talk) => Update(talk, true);

    /// <summary>Refreshes speaker text, dialogue choices, and optionally processes Modern menu controls.</summary>
    public void Update(NpcTalkState talk, bool pollInput)
    {
        SyncFromTalk(talk);

        if (pollInput && PollControls(talk))
            SyncFromTalk(talk);
    }

    /// <summary>Activates visible choice <paramref name="slot"/>.</summary>
    public void ActivateSlot(int slot)
    {
        if (view.Talk == null || (uint)slot >= (uint)scroll.VisibleCount)
            return;

        scroll.SelectedSlot = slot;
        view.Talk.ModernSelectChoice(scroll.ScrollOffset + slot);
    }

    /// <summary>Scrolls the choice window by <paramref name="delta"/> rows without wrapping.</summary>
    public void ScrollBy(int delta)
    {
        if (delta == 0 || !CanScroll)
            return;

        SetScrollOffset(scroll.ScrollOffset + delta);
    }

    /// <summary>Scrolls the choice window from a mouse wheel or trackpad vertical delta.</summary>
    public void ScrollByWheel(float wheelY)
    {
        if (wheelY == 0f || !CanScroll)
            return;

        scroll.WheelRemainder -= wheelY;
        var steps = (int)MathF.Truncate(scroll.WheelRemainder);

        if (steps == 0)
            return;

        scroll.WheelRemainder -= steps;
        var before = scroll.ScrollOffset;
        SetScrollOffset(before + steps);

        if (scroll.ScrollOffset == before)
            scroll.WheelRemainder = 0f;
    }

    /// <summary>Positions the scroll window at normalized track fraction <paramref name="fraction"/> in [0, 1].</summary>
    public void SetScrollFraction(float fraction)
    {
        var maxOff = MaxScrollOffset;

        if (maxOff <= 0)
            return;

        var clamped = Math.Clamp(fraction, 0f, 1f);
        SetScrollOffset((int)MathF.Round(clamped * maxOff));
    }

    /// <summary>Steps back one dialogue sub-menu or closes the conversation.</summary>
    public void Back() => view.Talk?.ModernBack();

    /// <summary>Clears cached dialogue references on unmount.</summary>
    public void Reset()
    {
        view.Talk = null;
        view.LastMode = (NpcTalkMenuMode)(-1);
        view.ScrollRangeLabel = string.Empty;
        scroll = default;
    }

    private void SyncFromTalk(NpcTalkState talk)
    {
        view.Talk = talk;
        view.IsGamepadActive = menuFocus.IsGamepadActive;
        view.SpeakerName = !string.IsNullOrWhiteSpace(talk.NpcDisplayName) ? talk.NpcDisplayName : "Citizen";
        view.MenuTitle = Clean(talk.ModernGetMenuTitle()).ToUpperInvariant();
        var cleanBody = Clean(talk.DialogueText);
        view.DialogueBody = !string.IsNullOrWhiteSpace(cleanBody)
            ? cleanBody
            : $"Greetings, traveler. What would you ask of {view.SpeakerName}?";

        if (talk.CurrentMode != view.LastMode)
        {
            view.LastMode = talk.CurrentMode;
            scroll.ScrollOffset = 0;
            scroll.SelectedSlot = 0;
            scroll.WheelRemainder = 0f;
        }

        talk.ModernGetChoices(allChoices);
        RefreshVisibleWindow();
    }

    private void SetScrollOffset(int targetOffset)
    {
        var selectedAbs = scroll.ScrollOffset + scroll.SelectedSlot;
        scroll.ScrollOffset = Math.Clamp(targetOffset, 0, MaxScrollOffset);

        if (allChoices.Count > 0)
        {
            var lastVisible = Math.Min(allChoices.Count - 1, scroll.ScrollOffset + MaxVisibleChoices - 1);
            var clampedAbs = Math.Clamp(selectedAbs, scroll.ScrollOffset, lastVisible);
            scroll.SelectedSlot = clampedAbs - scroll.ScrollOffset;
        }

        RefreshVisibleWindow();
    }

    private void RefreshVisibleWindow()
    {
        scroll.TotalCount = allChoices.Count;
        scroll.ScrollOffset = Math.Clamp(scroll.ScrollOffset, 0, MaxScrollOffset);
        var count = Math.Min(MaxVisibleChoices, Math.Max(0, scroll.TotalCount - scroll.ScrollOffset));

        for (var i = 0; i < count; i++)
            visibleChoices[i] = Clean(allChoices[scroll.ScrollOffset + i]);

        scroll.VisibleCount = count;
        scroll.SelectedSlot = Math.Clamp(scroll.SelectedSlot, 0, Math.Max(0, count - 1));
        view.ScrollRangeLabel = CanScroll
            ? $"{scroll.ScrollOffset + 1}-{scroll.ScrollOffset + count} / {scroll.TotalCount}"
            : string.Empty;
    }

    private bool PollControls(NpcTalkState talk)
    {
        if (modernControls.MenuCancel.WasPressed)
        {
            talk.ModernBack();
            return true;
        }

        var changed = false;
        var nav = modernControls.MenuNavigate.DigitalStep;

        if (nav.Y != 0 && scroll.TotalCount > 0)
        {
            if (menuFocus.JustActivatedKeyboardNav)
                scroll.SelectedSlot = nav.Y > 0 ? 0 : Math.Max(0, scroll.VisibleCount - 1);
            else StepSelection(nav.Y);

            changed = true;
        }

        if (CanScroll && MathF.Abs(modernControls.MenuScroll.Value.Y) >= 0.35f)
        {
            scroll.StickAccum += modernControls.MenuScroll.Value.Y * (8.5f / 60f);
            var steps = (int)MathF.Truncate(scroll.StickAccum);

            if (steps != 0)
            {
                scroll.StickAccum -= steps;
                SetScrollOffset(scroll.ScrollOffset + steps);
                changed = true;
            }
        }
        else scroll.StickAccum = 0f;

        if (modernControls.MenuConfirm.WasPressed && scroll.VisibleCount > 0 && (IsTextReply || menuFocus.ShowFocusHighlight))
        {
            ActivateSlot(scroll.SelectedSlot);
            return true;
        }

        return changed;
    }

    private void StepSelection(int deltaY)
    {
        var nextAbs = Math.Clamp(scroll.ScrollOffset + scroll.SelectedSlot + deltaY, 0, scroll.TotalCount - 1);

        if (nextAbs < scroll.ScrollOffset)
            scroll.ScrollOffset = nextAbs;
        else if (nextAbs >= scroll.ScrollOffset + MaxVisibleChoices)
            scroll.ScrollOffset = nextAbs - MaxVisibleChoices + 1;

        scroll.SelectedSlot = nextAbs - scroll.ScrollOffset;
        RefreshVisibleWindow();
    }

    private static string Clean(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        var sb = new StringBuilder(raw.Length);

        for (var i = 0; i < raw.Length; i++)
        {
            var ch = raw[i];

            if (ch == '\t')
            {
                if (i + 1 < raw.Length)
                    i++;

                continue;
            }

            if (ch == '\x0C')
                continue;

            sb.Append(ch is '\r' or '\n' ? ' ' : ch);
        }

        return sb.ToString().Trim();
    }

    private struct TalkViewState
    {
        public NpcTalkState? Talk;
        public NpcTalkMenuMode LastMode;
        public string SpeakerName;
        public string DialogueBody;
        public string MenuTitle;
        public string ScrollRangeLabel;
        public bool IsGamepadActive;
    }

    private struct TalkScrollState
    {
        public int TotalCount;
        public int VisibleCount;
        public int SelectedSlot;
        public int ScrollOffset;
        public float WheelRemainder;
        public float StickAccum;
    }
}
