namespace ArenaRE;

/// <summary>Optional inline edit, message-box, and open-cursor payloads passed alongside <see cref="PlayModalRenderContext"/>.</summary>
/// <param name="RiddlePrompt">Active parsed riddle prompt when rendering <see cref="ActivePlayModal.RiddlePrompt"/>.</param>
/// <param name="RiddleEdit">Live inline line editor for <see cref="ActivePlayModal.RiddlePrompt"/>.</param>
/// <param name="CampHoursEdit">Live numeric line editor for <see cref="ActivePlayModal.CampHoursPrompt"/>.</param>
/// <param name="MessageBox">Optional message-box formatting data when rendering <see cref="ActivePlayModal.MessageBox"/>.</param>
/// <param name="ModalOpenCursorPos">Raw cursor coordinate captured when the active modal opened.</param>
/// <param name="PromptUsesQuestOfferStyle">Whether an active Yes/No prompt uses Arena font and quest-offer button entries.</param>
public readonly record struct PlayModalEditContext(
    RiddlePromptState? RiddlePrompt,
    ClassicLineEdit? RiddleEdit,
    ClassicLineEdit? CampHoursEdit,
    PlayMessageBoxData? MessageBox,
    Vec2i ModalOpenCursorPos,
    bool PromptUsesQuestOfferStyle)
{
    /// <summary>Creates a modal edit context using default prompt styling.</summary>
    public PlayModalEditContext(
        RiddlePromptState? riddlePrompt,
        ClassicLineEdit? riddleEdit,
        ClassicLineEdit? campHoursEdit,
        PlayMessageBoxData? messageBox,
        Vec2i modalOpenCursorPos)
        : this(riddlePrompt, riddleEdit, campHoursEdit, messageBox, modalOpenCursorPos, false)
    {
    }
}
