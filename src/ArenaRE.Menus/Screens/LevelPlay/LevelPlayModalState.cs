namespace ArenaRE;

/// <summary>Groups modal dissolve, modal cursor, rest transition, and story-event structs for gameplay.</summary>
[Level]
public class LevelPlayModalState
{
    private PlayModalDissolveFlags dissolveFlags = new()
    {
        ModalSavedCursorRegion = -1,
    };
    private PlayModalCursorState modalCursor = new()
    {
        ModalOpenCursorRegion = -1,
        CampRestOpenCursorRegion = -1,
    };
    private PlayRestTransitionState restState;
    private PlayStoryEventState storyState = new()
    {
        PendingJagarEncounterTableRow = -1,
        MainQuestPrompt = new()
        {
            SavedCursorRegion = -1,
        },
    };
    private PlayPalaceQuestState palaceQuestState = new()
    {
        SlotIndex = -1,
    };

    /// <summary>Gets a mutable reference to the modal pixel-dissolve flags and continuation callback.</summary>
    public ref PlayModalDissolveFlags DissolveFlags => ref dissolveFlags;

    /// <summary>Gets a mutable reference to the modal cursor poses, active message box, and active riddle.</summary>
    public ref PlayModalCursorState ModalCursor => ref modalCursor;

    /// <summary>Gets a mutable reference to the pending rest ticks, tavern rest countdown, and camp legality.</summary>
    public ref PlayRestTransitionState RestState => ref restState;

    /// <summary>Gets a mutable reference to the pending vision return hooks and main-quest page state.</summary>
    public ref PlayStoryEventState StoryState => ref storyState;

    /// <summary>Gets a mutable reference to the active provincial palace radiant quest prompt state.</summary>
    public ref PlayPalaceQuestState PalaceQuestState => ref palaceQuestState;
}
