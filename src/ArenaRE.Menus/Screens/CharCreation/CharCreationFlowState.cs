namespace ArenaRE;

/// <summary>Active wizard stage, overlay, cursor, and class-list selection state.</summary>
public struct CharCreationFlowState
{
    /// <summary>Active wizard stage.</summary>
    public CharCreationStage Stage;
    /// <summary>Active modal overlay or animation sub-phase.</summary>
    public CharCreationOverlayKind Overlay;
    /// <summary>Classic 320x200 mouse cursor coordinate.</summary>
    public Vec2i CursorPos;
    /// <summary>Whether the player arrived at name entry via the quiz rather than the class list.</summary>
    public bool CameFromQuiz;
    /// <summary>Whether mouse button release must be observed before accepting another click.</summary>
    public bool AwaitingMouseRelease;
    /// <summary>Whether character creation finished and transitioned into the intro vision.</summary>
    public bool Completed;
    /// <summary>Top scroll offset in the 18-class list.</summary>
    public int ClassScroll;
    /// <summary>Selected row index in the 18-class list.</summary>
    public int SelectedClassRow;
}
