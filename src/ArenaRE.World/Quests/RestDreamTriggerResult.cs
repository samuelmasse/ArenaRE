namespace ArenaRE;

/// <summary>Result of checking rest dream triggers for Ria Silmane's visions.</summary>
/// <param name="ShouldShowDream">Whether Ria Silmane's dream vision triggers on this rest.</param>
/// <param name="OpeningDreamTextId">Opening level-2 dream text ID, when player level is 1.</param>
/// <param name="StaffDreamTextId">Current Staff piece dream text ID.</param>
/// <param name="OpeningDreamColor">Opening dream VGA text color.</param>
/// <param name="StaffDreamColor">Staff dream VGA text color.</param>
public readonly record struct RestDreamTriggerResult(
    bool ShouldShowDream,
    ushort? OpeningDreamTextId,
    ushort? StaffDreamTextId,
    byte OpeningDreamColor,
    byte StaffDreamColor);
