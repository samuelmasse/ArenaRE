namespace ArenaRE;

/// <summary>Transient state for a multi-step provincial palace radiant quest audience over 3D play.</summary>
public struct PlayPalaceQuestState
{
    /// <summary>Current Yes/No stage of the provincial palace radiant quest prompt.</summary>
    public PlayPalaceQuestPhase Phase;

    /// <summary>Palace quest slot index (0..3) currently being offered, or -1 when idle.</summary>
    public int SlotIndex;

    /// <summary>Template text ID for the detailed quest offer prompt.</summary>
    public ushort OfferTextId;

    /// <summary>Expanded dungeon name cached for Person-goal palace quest offers.</summary>
    public string? ExpandedDungeonName;

    /// <summary>Target settlement or dungeon world map coordinate for compass-direction macro expansion.</summary>
    public Vec2i TargetWorldPos;

    /// <summary>Classic viewport cursor coordinate captured when the radiant quest prompt chain opened.</summary>
    public Vec2i PromptOpenCursorPos;

    /// <summary>Gets whether a provincial palace radiant quest Yes/No prompt is currently open.</summary>
    public readonly bool IsPromptActive => Phase != PlayPalaceQuestPhase.None;

    /// <summary>Clears all active provincial palace radiant quest prompt state.</summary>
    public void Reset()
    {
        Phase = PlayPalaceQuestPhase.None;
        SlotIndex = -1;
        OfferTextId = 0;
        ExpandedDungeonName = null;
        TargetWorldPos = default;
        PromptOpenCursorPos = default;
    }
}
