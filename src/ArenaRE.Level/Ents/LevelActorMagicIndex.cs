namespace ArenaRE;

/// <summary>Maintained ECS index mapping actor magic record IDs to live actor Ents.</summary>
[Level]
public class LevelActorMagicIndex
{
    private readonly Dictionary<ushort, EntMutIdx> byRecordId = [];

    /// <summary>Looks up the live actor Ent owning <paramref name="recordId"/>.</summary>
    public bool TryGet(ushort recordId, out EntMutIdx ent)
    {
        if (byRecordId.TryGetValue(recordId, out ent) && ent.IsAlive)
            return true;

        ent = default;
        return false;
    }

    /// <summary>Synchronizes record-ID lookup when an actor's <c>MagicRecordId</c> component changes.</summary>
    public void Update(EntMutIdx ent, in EntChange<ushort> change)
    {
        if (change.WasPresent && change.Before != 0 && byRecordId.TryGetValue(change.Before, out var prev) && prev == ent)
            byRecordId.Remove(change.Before);

        if (change.IsPresent && change.After != 0)
            byRecordId[change.After] = ent;
    }

    /// <summary>Removes an actor's record ID on clear or disposal.</summary>
    public void Remove(EntMutIdx ent)
    {
        if (ent.HasMagicRecordId && ent.MagicRecordId != 0
            && byRecordId.TryGetValue(ent.MagicRecordId, out var prev) && prev == ent)
            byRecordId.Remove(ent.MagicRecordId);
    }
}
