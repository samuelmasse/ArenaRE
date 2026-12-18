namespace ArenaRE;

/// <summary>Mutable runtime container combining title menu buffers, UI state, and completed action.</summary>
public class TitleMenuRuntime
{
    private readonly TitleMenuBuffers buffers = new();
    private TitleMenuUiState ui;
    private MainMenuAction? completedAction;

    /// <summary>Gets owned fade and dissolve scratch buffers.</summary>
    public TitleMenuBuffers Buffers => buffers;

    /// <summary>Gets or sets the completed title menu action once exit fade finishes.</summary>
    public MainMenuAction? CompletedAction
    {
        get => completedAction;
        set => completedAction = value;
    }

    /// <summary>Gets mutable reference access to the title menu UI state.</summary>
    public ref TitleMenuUiState Ui => ref ui;
}
