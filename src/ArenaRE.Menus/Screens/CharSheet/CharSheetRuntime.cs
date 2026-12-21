namespace ArenaRE;

/// <summary>Mutable runtime container combining Character Sheet fade timer, lists, cursor, and UI sub-states.</summary>
public class CharSheetRuntime
{
    private readonly ClassicPaletteFade fade = new();
    private readonly List<CharSheetQuestLine> questLines = [];
    private readonly List<string> panelLines = [];
    private Vec2i cursorPos;
    private CharSheetPageState page;
    private CharSheetModalState modal;
    private CharSheetNameEditState nameEdit;
    private CharSheetAttrDelayState attrDelay;

    /// <summary>Gets the VGA palette fade and hold timer.</summary>
    public ClassicPaletteFade Fade => fade;

    /// <summary>Gets the active quest and Staff of Chaos lines appended on Page 2.</summary>
    public List<CharSheetQuestLine> QuestLines => questLines;

    /// <summary>Gets the active lower-left info panel lines on Page 2.</summary>
    public List<string> PanelLines => panelLines;

    /// <summary>Gets or sets the 320x200 classic cursor position.</summary>
    public Vec2i CursorPos
    {
        get => cursorPos;
        set => cursorPos = value;
    }

    /// <summary>Gets mutable reference access to page navigation state.</summary>
    public ref CharSheetPageState Page => ref page;

    /// <summary>Gets mutable reference access to modal and confirmation state.</summary>
    public ref CharSheetModalState Modal => ref modal;

    /// <summary>Gets mutable reference access to inline name edit state.</summary>
    public ref CharSheetNameEditState NameEdit => ref nameEdit;

    /// <summary>Gets mutable reference access to delayed level-up arrow click state.</summary>
    public ref CharSheetAttrDelayState AttrDelay => ref attrDelay;
}
