namespace ArenaRE;

/// <summary>Maintained ECS index mapping floor loot pile registry indices to their live <c>IsLootPile</c> Ents.</summary>
[Level]
public class LevelLootIndex
{
    private readonly Dictionary<int, EntMutIdx> byPileIndex = [];

    /// <summary>Gets all currently indexed floor loot pile entries.</summary>
    public IReadOnlyDictionary<int, EntMutIdx> Entries => byPileIndex;

    /// <summary>Looks up the live floor loot pile Ent for <paramref name="pileIndex"/>.</summary>
    public bool TryGet(int pileIndex, out EntMutIdx ent)
    {
        if (byPileIndex.TryGetValue(pileIndex, out ent) && ent.IsAlive)
            return true;

        ent = default;
        return false;
    }

    /// <summary>Updates floor pile indexing when an Ent's <c>LootBagIndex</c> component changes.</summary>
    public void OnIndexChanged(EntMutIdx ent, in EntChange<int> change)
    {
        if (change.WasPresent && byPileIndex.TryGetValue(change.Before, out var prev) && prev == ent)
            byPileIndex.Remove(change.Before);

        if (change.IsPresent && ent.HasIsLootPile && ent.IsLootPile && change.After >= 0)
            byPileIndex[change.After] = ent;
    }

    /// <summary>Updates floor pile indexing when an Ent's <c>IsLootPile</c> marker changes.</summary>
    public void OnMarkerChanged(EntMutIdx ent, in EntChange<bool> change)
    {
        if (!ent.HasLootBagIndex || ent.LootBagIndex < 0)
            return;

        if (change.IsPresent && change.After)
            byPileIndex[ent.LootBagIndex] = ent;
        else if (byPileIndex.TryGetValue(ent.LootBagIndex, out var prev) && prev == ent)
            byPileIndex.Remove(ent.LootBagIndex);
    }

    /// <summary>Removes a floor loot pile Ent from the index on clear or disposal.</summary>
    public void Remove(EntMutIdx ent)
    {
        if (ent.HasLootBagIndex && byPileIndex.TryGetValue(ent.LootBagIndex, out var prev) && prev == ent)
            byPileIndex.Remove(ent.LootBagIndex);
    }
}
