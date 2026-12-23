namespace ArenaRE;

/// <summary>Describes an active text-entry prompt bound to the shared retro on-screen virtual keyboard.</summary>
public readonly record struct ModernTextInputTarget(
    string Title,
    Func<string> GetText,
    Action<char> AppendChar,
    Action Backspace,
    Action Clear,
    Action Confirm,
    Action Cancel,
    Action? Randomize);
