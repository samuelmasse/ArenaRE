namespace ArenaRE;

/// <summary>Live data model and KBM/Controller input controller for Modern NPC Dialogue over the 3D street.</summary>
[App]
public class ModernNpcTalkData(AppModernControls modernControls, RootUiCursor uiCursor)
{
    /// <summary>Maximum visible choices displayed simultaneously in the stacked marble menu.</summary>
    public const int MaxVisibleChoices = 7;

    private readonly List<string> allChoices = [];
    private readonly string[] visibleChoices = new string[MaxVisibleChoices];
    private TalkSnap snap = new()
    {
        SpeakerName = string.Empty,
        DialogueBody = string.Empty,
        MenuTitle = "ASK ABOUT ?",
    };

    /// <summary>Gets whether a gamepad is currently active.</summary>
    public bool IsGamepadActive => snap.IsGamepadActive;
    /// <summary>Gets the speaking townsfolk NPC's display name.</summary>
    public string SpeakerName => snap.SpeakerName;
    /// <summary>Gets the active greeting, direction, or rumor dialogue text.</summary>
    public string DialogueBody => snap.DialogueBody;
    /// <summary>Gets the right-hand choice panel heading.</summary>
    public string MenuTitle => snap.MenuTitle;
    /// <summary>Gets the count of visible dialogue choice rows.</summary>
    public int VisibleCount => snap.VisibleCount;
    /// <summary>Gets the highlighted visible slot index (0..MaxVisibleChoices-1).</summary>
    public int SelectedSlot => snap.SelectedSlot;

    /// <summary>Gets the display text for visible choice slot <paramref name="slot"/>.</summary>
    public string GetChoiceLabel(int slot) =>
        (uint)slot < (uint)visibleChoices.Length ? visibleChoices[slot] ?? string.Empty : string.Empty;

    /// <summary>Refreshes speaker text, dialogue choices, and optionally processes Modern menu controls.</summary>
    public void Update(NpcTalkState talk, bool pollInput = true)
    {
        snap.Talk = talk;
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        snap.SpeakerName = !string.IsNullOrWhiteSpace(talk.NpcDisplayName) ? talk.NpcDisplayName : "Citizen";
        snap.MenuTitle = Clean(talk.ModernGetMenuTitle()).ToUpperInvariant();
        var cleanBody = Clean(talk.DialogueText);
        snap.DialogueBody = !string.IsNullOrWhiteSpace(cleanBody)
            ? cleanBody
            : $"Greetings, traveler. What would you ask of {snap.SpeakerName}?";

        if (talk.CurrentMode != snap.LastMode)
        {
            snap.LastMode = talk.CurrentMode;
            snap.ScrollOffset = 0;
            snap.SelectedSlot = 0;
        }

        talk.ModernGetChoices(allChoices);
        var maxOff = Math.Max(0, allChoices.Count - MaxVisibleChoices);
        snap.ScrollOffset = Math.Clamp(snap.ScrollOffset, 0, maxOff);
        var count = Math.Min(MaxVisibleChoices, Math.Max(0, allChoices.Count - snap.ScrollOffset));

        for (var i = 0; i < count; i++)
            visibleChoices[i] = Clean(allChoices[snap.ScrollOffset + i]);

        snap.VisibleCount = count;
        snap.SelectedSlot = Math.Clamp(snap.SelectedSlot, 0, Math.Max(0, count - 1));

        if (pollInput)
            PollControls(talk);
    }

    /// <summary>Activates visible choice <paramref name="slot"/>.</summary>
    public void ActivateSlot(int slot)
    {
        if (snap.Talk == null || (uint)slot >= (uint)snap.VisibleCount)
            return;

        snap.SelectedSlot = slot;
        snap.Talk.ModernSelectChoice(snap.ScrollOffset + slot);
    }

    /// <summary>Steps back one dialogue sub-menu or closes the conversation.</summary>
    public void Back() => snap.Talk?.ModernBack();

    /// <summary>Clears cached dialogue references on unmount.</summary>
    public void Reset()
    {
        snap.Talk = null;
        snap.ScrollOffset = 0;
        snap.SelectedSlot = 0;
        snap.LastMode = (NpcTalkMenuMode)(-1);
    }

    private void PollControls(NpcTalkState talk)
    {
        if (modernControls.MenuCancel.WasPressed)
        {
            talk.ModernBack();
            return;
        }

        var nav = modernControls.MenuNavigate.DigitalStep;

        if (nav.Y != 0 && snap.VisibleCount > 0)
        {
            var next = snap.SelectedSlot + nav.Y;

            if (next < 0)
            {
                snap.ScrollOffset = Math.Max(0, snap.ScrollOffset - 1);
                snap.SelectedSlot = 0;
            }
            else if (next >= snap.VisibleCount)
            {
                snap.ScrollOffset++;
                snap.SelectedSlot = Math.Max(0, snap.VisibleCount - 1);
            }
            else snap.SelectedSlot = next;
        }

        if (modernControls.MenuConfirm.WasPressed && snap.VisibleCount > 0)
            ActivateSlot(snap.SelectedSlot);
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

    private struct TalkSnap
    {
        public NpcTalkState? Talk;
        public NpcTalkMenuMode LastMode;
        public string SpeakerName;
        public string DialogueBody;
        public string MenuTitle;
        public int VisibleCount;
        public int SelectedSlot;
        public int ScrollOffset;
        public bool IsGamepadActive;
    }
}
