namespace ArenaRE;

/// <summary>Mutable runtime container combining load/save buffers, UI state, and label edit state.</summary>
public class LoadSaveSession
{
    private readonly LoadSaveBuffers buffers = new();
    private LoadSaveUiState ui;
    private LoadSaveEditState edit;

    /// <summary>Gets owned fade, pixel scratch, and slot buffers.</summary>
    public LoadSaveBuffers Buffers => buffers;

    /// <summary>Gets mutable reference access to the load/save UI state.</summary>
    public ref LoadSaveUiState Ui => ref ui;

    /// <summary>Gets mutable reference access to the label editing state.</summary>
    public ref LoadSaveEditState Edit => ref edit;
}
