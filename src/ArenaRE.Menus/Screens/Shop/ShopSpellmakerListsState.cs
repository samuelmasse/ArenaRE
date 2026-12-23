namespace ArenaRE;

/// <summary>Mutable picker lists, scroll offsets, and message-box buffers for Spellmaker.</summary>
public class ShopSpellmakerListsState
{
    private readonly List<int> pickerValueMap = [];
    private readonly List<string> pickerLabels = [];
    private string statusLine = string.Empty;
    private int listScroll;
    private int listSelected;
    private string messageBoxText = string.Empty;
    private bool pendingBuyCommit;
    private bool nameEditExitHideCursor;

    /// <summary>Gets the integer value payload mapped to each row of <see cref="PickerLabels"/>.</summary>
    public List<int> PickerValueMap => pickerValueMap;

    /// <summary>Gets the display strings for the active Spellmaker picker list.</summary>
    public List<string> PickerLabels => pickerLabels;

    /// <summary>Gets or sets the Spellmaker feedback status line.</summary>
    public string StatusLine
    {
        get => statusLine;
        set => statusLine = value;
    }

    /// <summary>Gets or sets the top scroll index of the Spellmaker picker list.</summary>
    public int ListScroll
    {
        get => listScroll;
        set => listScroll = value;
    }

    /// <summary>Gets or sets the highlighted row index of the Spellmaker picker list.</summary>
    public int ListSelected
    {
        get => listSelected;
        set => listSelected = value;
    }

    /// <summary>Gets or sets the Spellmaker centered marble message box body text.</summary>
    public string MessageBoxText
    {
        get => messageBoxText;
        set => messageBoxText = value;
    }

    /// <summary>Gets or sets whether dismissing the Spellmaker message box commits the crafted spell.</summary>
    public bool PendingBuyCommit
    {
        get => pendingBuyCommit;
        set => pendingBuyCommit = value;
    }

    /// <summary>Gets or sets whether classic Spellmaker holds cursor display until the next canvas poll after name entry.</summary>
    public bool NameEditExitHideCursor
    {
        get => nameEditExitHideCursor;
        set => nameEditExitHideCursor = value;
    }

    /// <summary>Resets all picker lists and message state for a fresh load or Spellmaker entry.</summary>
    public void Reset()
    {
        pickerValueMap.Clear();
        pickerLabels.Clear();
        statusLine = string.Empty;
        listScroll = 0;
        listSelected = 0;
        messageBoxText = string.Empty;
        pendingBuyCommit = false;
        nameEditExitHideCursor = false;
    }
}
