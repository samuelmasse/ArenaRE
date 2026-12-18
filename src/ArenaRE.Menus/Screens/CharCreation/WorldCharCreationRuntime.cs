namespace ArenaRE;

/// <summary>World-scoped mutable runtime state shared across character creation wizard controllers.</summary>
[World]
public class WorldCharCreationRuntime
{
    private readonly CharacterCreationDraft draft = new();
    private readonly ClassicPaletteFade fade = new();
    private CharCreationFlowState flow;
    private CharCreationQuizState quiz;
    private CharCreationSheetState sheet;
    private CharCreationScrollAnimState scrollAnim;
    private CharCreationEditState edit;
    private CharCreationTransitionFlags transitions;

    /// <summary>Gets the mutable character creation draft.</summary>
    public CharacterCreationDraft Draft => draft;

    /// <summary>Gets the classic palette fade controller.</summary>
    public ClassicPaletteFade Fade => fade;

    /// <summary>Gets a reference to the stage flow and class-list selection state.</summary>
    public ref CharCreationFlowState Flow => ref flow;

    /// <summary>Gets a reference to the 10-question quiz state.</summary>
    public ref CharCreationQuizState Quiz => ref quiz;

    /// <summary>Gets a reference to the character sheet and race-bio state.</summary>
    public ref CharCreationSheetState Sheet => ref sheet;

    /// <summary>Gets a reference to the parchment unroll animation state.</summary>
    public ref CharCreationScrollAnimState ScrollAnim => ref scrollAnim;

    /// <summary>Gets a reference to the line-edit caret and inline rename state.</summary>
    public ref CharCreationEditState Edit => ref edit;

    /// <summary>Gets a reference to the dissolve, fade, and palette-wait flags.</summary>
    public ref CharCreationTransitionFlags Transitions => ref transitions;

    /// <summary>Resets all wizard state and draft fields for a fresh character creation run.</summary>
    public void Reset(bool awaitingMouseRelease)
    {
        draft.Reset();
        fade.Reset();
        flow = new()
        {
            Stage = CharCreationStage.ChooseMode,
            Overlay = CharCreationOverlayKind.None,
            CursorPos = new(ClassicFramebuffer.Width / 2, ClassicFramebuffer.Height / 2),
            AwaitingMouseRelease = awaitingMouseRelease,
        };
        quiz = default;
        sheet = default;
        scrollAnim = default;
        edit = new() { CaretVisible = true };
        transitions = new() { HideInitialMenuDuringFade = true };
    }
}
