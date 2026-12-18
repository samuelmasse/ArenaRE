namespace ArenaRE;

/// <summary>Optional inline edit and message-box payloads passed alongside <see cref="PlayModalRenderContext"/>.</summary>
/// <param name="RiddlePrompt">Active parsed riddle prompt when rendering <see cref="ActivePlayModal.RiddlePrompt"/>.</param>
/// <param name="RiddleEdit">Live inline line editor for <see cref="ActivePlayModal.RiddlePrompt"/>.</param>
/// <param name="CampHoursEdit">Live numeric line editor for <see cref="ActivePlayModal.CampHoursPrompt"/>.</param>
/// <param name="MessageBox">Optional message-box formatting data when rendering <see cref="ActivePlayModal.MessageBox"/>.</param>
public readonly record struct PlayModalEditContext(
    RiddlePromptState? RiddlePrompt,
    ClassicLineEdit? RiddleEdit,
    ClassicLineEdit? CampHoursEdit,
    PlayMessageBoxData? MessageBox);
