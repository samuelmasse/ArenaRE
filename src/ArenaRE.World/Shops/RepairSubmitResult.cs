namespace ArenaRE;

/// <summary>Equipment Store repair submission outcome.</summary>
/// <param name="Succeeded">Whether the item was accepted into the 5-slot repair queue.</param>
/// <param name="Reason">Failure reason when <paramref name="Succeeded"/> is false.</param>
/// <param name="Job">Submitted repair job record when <paramref name="Succeeded"/> is true.</param>
/// <param name="QueueIndex">0..4 repair queue index at this store, or -1 on failure.</param>
public readonly record struct RepairSubmitResult(
    bool Succeeded,
    string Reason,
    RepairJobRecord Job,
    int QueueIndex);
