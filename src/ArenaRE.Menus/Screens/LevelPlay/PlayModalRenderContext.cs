namespace ArenaRE;

/// <summary>Core modal display parameters passed to <see cref="LevelPlayModalRenderer.Render"/>.</summary>
/// <param name="Modal">Active modal overlay kind.</param>
/// <param name="ActiveLootIndex">Loot registry index when rendering <see cref="ActivePlayModal.LootWindow"/>.</param>
/// <param name="ListScroll">Top scroll offset for list modals.</param>
/// <param name="ListSelected">Highlighted row index for list modals.</param>
/// <param name="CursorPos">Classic 320x200 mouse cursor coordinate.</param>
/// <param name="DetailRings">Live 3D detail rings (<c>6..26</c>), or <c>-1</c> to read audio detail level.</param>
/// <param name="DrawCursor">Whether to draw the mouse cursor over eligible modals.</param>
/// <param name="PromptText">Optional body text for main-quest prompts or message boxes.</param>
public readonly record struct PlayModalRenderContext(
    ActivePlayModal Modal,
    int ActiveLootIndex,
    int ListScroll,
    int ListSelected,
    Vec2i CursorPos,
    int DetailRings,
    bool DrawCursor,
    string? PromptText);
