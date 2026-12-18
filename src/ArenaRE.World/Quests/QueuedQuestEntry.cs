namespace ArenaRE;

/// <summary>Queued quest dialogue entry awaiting presentation to the player.</summary>
/// <param name="RawTextWord">Queued text ID word (negative low byte = turn-in message; positive = offer text).</param>
/// <param name="IsErrand">Whether the referenced record lives in the Tavern Errand table.</param>
/// <param name="SlotIndex">Slot index (0..3) inside the respective table.</param>
public readonly record struct QueuedQuestEntry(ushort RawTextWord, bool IsErrand, int SlotIndex);
