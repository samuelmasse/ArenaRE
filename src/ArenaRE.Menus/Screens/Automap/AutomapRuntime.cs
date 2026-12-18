namespace ArenaRE;

/// <summary>Mutable runtime container combining automap fade timer, notes, buttons, viewport, cursor, and note-edit states.</summary>
public class AutomapRuntime
{
    private readonly ClassicPaletteFade fade = new();
    private readonly List<AutomapNoteEntry> notes = [];
    private AutomapButtonSpec[] compassButtons = [];
    private AutomapViewportState viewport;
    private AutomapCursorState cursor;
    private AutomapNoteEditState noteEdit;

    /// <summary>Gets the VGA palette fade timer.</summary>
    public ClassicPaletteFade Fade => fade;

    /// <summary>Gets the live list of automap note entries for the current area.</summary>
    public List<AutomapNoteEntry> Notes => notes;

    /// <summary>Gets or sets the unpacked compass pan/center button hitboxes.</summary>
    public AutomapButtonSpec[] CompassButtons
    {
        get => compassButtons;
        set => compassButtons = value;
    }

    /// <summary>Gets mutable reference access to viewport pan and persistence state.</summary>
    public ref AutomapViewportState Viewport => ref viewport;

    /// <summary>Gets mutable reference access to cursor and caret timing state.</summary>
    public ref AutomapCursorState Cursor => ref cursor;

    /// <summary>Gets mutable reference access to inline note editing state.</summary>
    public ref AutomapNoteEditState NoteEdit => ref noteEdit;
}
