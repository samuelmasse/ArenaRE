namespace ArenaRE;

/// <summary>Implemented by interactive menu or gameplay states that host active keyboard text entry.</summary>
public interface ITextEntryScreen
{
    /// <summary>Gets whether keyboard text entry is currently active and global overlay hotkeys must be suppressed.</summary>
    bool IsTextEntryActive { get; }
}
