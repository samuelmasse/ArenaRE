namespace ArenaRE;

/// <summary>Handles interactive loot-window dispatch, corpse opening, key naming, and entry label formatting.</summary>
[Level]
public class LevelLootWindowService(
    AppArenaContent content,
    WorldSession session,
    LevelLootStore store,
    LevelLootPileRoller pileRoller,
    LevelLootPileSpawner spawner)
{
    private LootWindowState windowState;

    /// <summary>Gets the most recent loot window click classification.</summary>
    public LootClickKind LastClickKind => windowState.ClickKind;

    /// <summary>Gets the most recent clicked loot tile square.</summary>
    public Vec2i LastLootTile => windowState.Tile;

    /// <summary>Initializes loot window click state for a tile interaction.</summary>
    public void InitLootWindowState(LootClickKind clickKind, byte clickValue, int tx, int ty)
    {
        windowState = new()
        {
            ClickKind = clickKind,
            ClickValue = clickValue,
            Tile = new(tx, ty),
            CorpseGoldShown = false,
        };
    }

    /// <summary>Resolves the named dungeon key prefix for 1-based <paramref name="keyId"/>.</summary>
    public string ResolveKeyName(byte keyId)
    {
        if (keyId == 0)
            return "Key";

        var keyNames = content.Catalog.Tables.Items.KeyNames;
        return keyNames.Length >= LevelLootRules.KeyNameCount
            ? keyNames[(keyId - 1) % LevelLootRules.KeyNameCount]
            : $"Key #{keyId}";
    }

    /// <summary>Formats the key found or door unlock message for <paramref name="keyId"/>.</summary>
    public string FormatKeyMessage(byte keyId, bool found)
    {
        var keyName = ResolveKeyName(keyId);
        var doors = content.Catalog.Tables.Domains.LevelSim.Doors;
        var fmt = found ? doors.KeyFoundFormat : doors.KeyOpenDoorFormat;
        return !string.IsNullOrEmpty(fmt) ? LevelLootRules.FormatSingleStringPrintf(fmt, keyName) : keyName;
    }

    /// <summary>Formats the empty corpse message for <paramref name="corpseName"/>.</summary>
    public string FormatCorpseEmptyMessage(string corpseName)
    {
        var fmt = content.Catalog.Tables.Domains.LevelSim.Loot.Messages.CorpseEmptyFormat;
        return !string.IsNullOrEmpty(fmt) ? LevelLootRules.FormatSingleStringPrintf(fmt, corpseName) : corpseName;
    }

    /// <summary>Opens a fallen corpse pile, auto-awarding corpse gold and returning remaining item labels.</summary>
    public bool OpenCorpseLoot(int pileIndex, out int goldAwarded, out string statusMessage, out List<string> itemLabels)
    {
        goldAwarded = 0;
        statusMessage = string.Empty;
        itemLabels = [];

        var pile = spawner.TryGet(pileIndex);

        if (pile == null)
            return false;

        if (pile.Gold > 0)
        {
            goldAwarded = pile.Gold;
            pile.Gold = 0;
            session.Player.Status.Gold += (uint)goldAwarded;
            store.UpdateEntGold(pileIndex, 0);
            windowState.CorpseGoldShown = true;
            var fmt = content.Catalog.Tables.Domains.LevelSim.Loot.Messages.CorpseGoldFormat;
            statusMessage = LevelLootRules.FormatSingleUintPrintf(fmt, (uint)goldAwarded);
        }

        itemLabels = ListCorpseItems(pile);

        if (itemLabels.Count == 0 && !windowState.CorpseGoldShown)
            statusMessage = FormatCorpseEmptyMessage(string.IsNullOrEmpty(pile.CorpseName) ? pile.Title : pile.CorpseName);

        if (pile.IsEmpty)
            store.RemovePileEnt(pileIndex);

        return true;
    }

    /// <summary>Dispatches a dungeon key pickup, fallen corpse click, or floor treasure pile inspection.</summary>
    public LootWindowResult OpenLootWindow(LootClickKind clickKind, byte clickValue, int tx, int ty)
    {
        InitLootWindowState(clickKind, clickValue, tx, ty);

        if (clickKind == LootClickKind.Key)
        {
            session.Player.Pack.TryAddKey(clickValue);
            return new(clickKind, -1, 0, clickValue, FormatKeyMessage(clickValue, true), [], null);
        }

        var nothingMsg = content.Catalog.Tables.Domains.LevelSim.Loot.Messages.NothingHere;

        if (clickKind is LootClickKind.CreatureCorpse or LootClickKind.PersonCorpse)
            return new(clickKind, -1, 0, 0, nothingMsg, [], null);

        var pileIdx = ResolveOrGenerateFloorPile(tx, ty);

        if (pileIdx < 0)
            return new(clickKind, -1, 0, 0, nothingMsg, [], null);

        var entryLabels = BuildPileEntryLabels(pileIdx);
        var status = entryLabels.Count == 0 ? nothingMsg : string.Empty;
        return new(clickKind, pileIdx, 0, 0, status, entryLabels, null);
    }

    private int ResolveOrGenerateFloorPile(int tx, int ty)
    {
        if (!store.HasPileAtSquare(tx, ty))
            return spawner.GenerateSquareTreasurePile(tx, ty, session.Rng);

        var matches = new List<int>();
        store.ListPilesAtSquare(tx, ty, pileRoller.DeterminePilePlaceKind(), matches);
        return matches.Count > 0 ? matches[0] : -1;
    }

    private List<string> BuildPileEntryLabels(int pileIndex)
    {
        var labels = new List<string>();
        var pile = spawner.TryGet(pileIndex);

        if (pile == null || pile.IsEmpty)
            return labels;

        var tables = content.Catalog.Tables;

        if (pile.Gold > 0)
            labels.Add(FormatGoldLabel(pile.Gold));

        for (var i = 0; i < pile.Items.Count; i++)
            labels.Add(ItemNamingRules.GetDisplayName(pile.Items[i], tables));

        return labels;
    }

    /// <summary>Formats a floor pile gold count using the catalog's singular or plural gold string.</summary>
    public string FormatGoldLabel(int gold)
    {
        var clampedGold = (ushort)Math.Clamp(gold, 1, DosFloorPileRecord.NoGoldSentinel - 1);
        var msgs = content.Catalog.Tables.Domains.LevelSim.Loot.Messages;
        var fmt = clampedGold == 1 ? msgs.GoldSingleFormat : msgs.GoldPluralFormat;
        return !string.IsNullOrEmpty(fmt)
            ? LevelLootRules.FormatSingleUintPrintf(fmt, clampedGold)
            : clampedGold.ToString(CultureInfo.InvariantCulture);
    }

    private List<string> ListCorpseItems(LootPileData corpsePile)
    {
        var tables = content.Catalog.Tables;
        var labels = new List<string>(corpsePile.Items.Count);

        for (var i = 0; i < corpsePile.Items.Count; i++)
        {
            if (!corpsePile.Items[i].IsOccupied)
                break;

            labels.Add(ItemNamingRules.GetDisplayName(corpsePile.Items[i], tables));
        }

        return labels;
    }
}
