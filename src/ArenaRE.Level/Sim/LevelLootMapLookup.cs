namespace ArenaRE;

/// <summary>Pure INF flat sprite and floor-trigger key ID lookups for level loot piles.</summary>
public static class LevelLootMapLookup
{
    /// <summary>Resolves the flat index for a map item slot, falling back to the default treasure flat.</summary>
    public static int ResolveItemFlatId(InfDescriptor? inf, int itemSlot)
    {
        if (inf != null && inf.ItemFlats.TryGetValue(itemSlot, out var flat))
            return flat;

        return ResolveLootFlatIndex(inf);
    }

    /// <summary>Resolves the default treasure bag flat sprite index for an INF descriptor.</summary>
    public static int ResolveLootFlatIndex(InfDescriptor? inf)
    {
        if (inf == null)
            return 0;

        if (inf.ItemFlats.TryGetValue(4, out var treasureFlat))
            return treasureFlat;

        if (inf.ItemFlats.TryGetValue(3, out var equipFlat))
            return equipFlat;

        if (inf.ItemFlats.TryGetValue(2, out var bodyFlat))
            return bodyFlat;

        return 0;
    }

    /// <summary>Resolves the 1-based dungeon key ID placed at tile (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public static byte ResolveKeyIdAt(
        InfDescriptor? inf, IReadOnlyList<MifTrigger> triggers, ArenaAreaKind areaKind, int tx, int ty)
    {
        for (var i = 0; i < triggers.Count; i++)
        {
            var trig = triggers[i];

            if (trig.X != tx || trig.Y != ty || trig.TextIndex < 0 || inf == null)
                continue;

            if (inf.TextEntries.TryGetValue(trig.TextIndex, out var raw))
            {
                var clean = raw.Trim();

                if (clean.Length > 1 && clean[0] == '+'
                    && byte.TryParse(clean.AsSpan(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                {
                    return parsed;
                }
            }
        }

        return areaKind == ArenaAreaKind.StartDungeon ? (byte)10 : (byte)1;
    }
}
