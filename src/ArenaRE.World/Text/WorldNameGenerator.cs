namespace ArenaRE;

/// <summary>Procedural NPC, monster, ruler title, tavern, temple, and raw store name generator backed by NAMECHNK.DAT.</summary>
[World]
public class WorldNameGenerator(AppArenaContent content)
{
    private const int ImperialProvinceIndex = 8;

    private NameChunkTable? nameChunks;

    /// <summary>Gets whether NAMECHNK.DAT syllable chunk records have been loaded.</summary>
    public bool AreNameChunksLoaded => nameChunks != null;

    /// <summary>Loads NAMECHNK.DAT syllable chunk records from the active archive if not yet loaded.</summary>
    public void EnsureLoaded()
    {
        if (nameChunks != null || !content.IsLoaded)
            return;

        var fileName = content.Catalog.Tables.Text.NamesDatFilename;

        if (string.IsNullOrEmpty(fileName))
            fileName = "NAMECHNK.DAT";

        if (!content.Archive.TryReadAllBytes(fileName, out var raw)
            && !content.Archive.TryReadAllBytes("NAMECHNK.DAT", out raw))
        {
            return;
        }

        nameChunks = NameChunkTable.Parse(raw);
    }

    /// <summary>Resolves a ruler title from unpacked male/female title tables for province and settlement kind.</summary>
    public string LookupRulerTitle(int provinceIndex, int settlementKind, bool isFemale, ArenaRng rng)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var textTables = content.Catalog.Tables.Text;
        var table = isFemale ? textTables.RulerTitlesFemale : textTables.RulerTitlesMale;

        if (table.Length == 0)
            return string.Empty;

        var titleIndex = provinceIndex == ImperialProvinceIndex
            ? 6
            : settlementKind == WorldGeography.LocationKindCity
                ? 5
                : settlementKind == WorldGeography.LocationKindVillage
                    ? 0
                    : rng.Range(1, 5);

        return table[Math.Clamp(titleIndex, 0, table.Length - 1)];
    }

    /// <summary>Procedurally generates an NPC, monster, or serpent name from NAMECHNK.DAT.</summary>
    public string GenerateNpcName(ArenaRng rng, int raceIndex, bool isFemale)
    {
        EnsureLoaded();

        if (nameChunks == null || !nameChunks.HasRecords)
            return string.Empty;

        var kind = (byte)(raceIndex & 0xFF);
        var sb = new StringBuilder(32);

        if (kind <= 7)
            AppendRaceName(sb, rng, kind, isFemale);
        else if (kind <= 0x10)
            AppendBeastOrDungeonName(sb, rng);
        else if (kind <= 0x15)
            AppendDemonOrSerpentName(sb, rng, kind);
        else
            AppendUndeadLordName(sb, rng, kind);

        return sb.ToString();
    }

    /// <summary>Generates an NPC or monster name deterministically from <paramref name="seed"/> without mutating caller RNG.</summary>
    public string GenerateNpcName(int nameKind, bool isFemale, uint seed) =>
        GenerateNpcName(ArenaRng.FromSeed(seed), nameKind, isFemale);

    /// <summary>Generates a tavern name from <paramref name="seed"/> for walled or plain settlements.</summary>
    public string GenerateTavernName(int seed, bool isWalled)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var rng = ArenaRng.FromSeed((uint)seed);
        var textTables = content.Catalog.Tables.Text;
        var prefixIdx = rng.Range(0, textTables.TavernPrefixes.Length);
        var suffixList = isWalled ? textTables.TavernWalledSuffixes : textTables.TavernPlainSuffixes;
        var suffixIdx = rng.Range(0, suffixList.Length);
        return FormatTavernName(prefixIdx, suffixIdx, isWalled);
    }

    /// <summary>Formats a tavern name from explicit prefix and suffix indices.</summary>
    public string FormatTavernName(int prefixIndex, int suffixIndex, bool isWalled)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var textTables = content.Catalog.Tables.Text;
        var prefixes = textTables.TavernPrefixes;
        var suffixes = isWalled ? textTables.TavernWalledSuffixes : textTables.TavernPlainSuffixes;

        if (prefixes.Length == 0 || suffixes.Length == 0)
            return string.Empty;

        var prefix = prefixes[Math.Clamp(prefixIndex, 0, prefixes.Length - 1)];
        var suffix = suffixes[Math.Clamp(suffixIndex, 0, suffixes.Length - 1)];
        return $"{prefix} {suffix}";
    }

    /// <summary>Generates a temple name from <paramref name="seed"/> using unpacked temple prefix and suffix lists.</summary>
    public string GenerateTempleName(int seed)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var textTables = content.Catalog.Tables.Text;

        if (textTables.TemplePrefixes.Length == 0 || textTables.TempleSuffixes.Length == 0)
            return string.Empty;

        var rng = ArenaRng.FromSeed((uint)seed);
        var prefixIdx = rng.Range(0, textTables.TemplePrefixes.Length);
        var suffixGroup = textTables.TempleSuffixes[Math.Clamp(prefixIdx, 0, textTables.TempleSuffixes.Length - 1)];
        var suffixIdx = suffixGroup.Length > 0 ? rng.Range(0, suffixGroup.Length) : 0;
        return FormatTempleName(prefixIdx, suffixIdx);
    }

    /// <summary>Formats a temple name from explicit prefix and suffix indices.</summary>
    public string FormatTempleName(int prefixIndex, int suffixIndex)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var textTables = content.Catalog.Tables.Text;
        var prefixes = textTables.TemplePrefixes;
        var suffixLists = textTables.TempleSuffixes;

        if (prefixes.Length == 0 || suffixLists.Length == 0)
            return string.Empty;

        var clampedPrefix = Math.Clamp(prefixIndex, 0, Math.Min(prefixes.Length, suffixLists.Length) - 1);
        var suffixList = suffixLists[clampedPrefix];
        var suffix = suffixList.Length > 0 ? suffixList[Math.Clamp(suffixIndex, 0, suffixList.Length - 1)] : string.Empty;
        return prefixes[clampedPrefix] + suffix;
    }

    /// <summary>Formats an unexpanded equipment store name template from prefix and suffix indices.</summary>
    public string FormatRawStoreName(int prefixIndex, int suffixIndex)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var textTables = content.Catalog.Tables.Text;
        var prefixes = textTables.StorePrefixes;
        var suffixes = textTables.StoreSuffixes;

        if (prefixes.Length == 0 || suffixes.Length == 0)
            return string.Empty;

        var prefix = prefixes[Math.Clamp(prefixIndex, 0, prefixes.Length - 1)];
        var suffix = suffixes[Math.Clamp(suffixIndex, 0, suffixes.Length - 1)];
        return $"{prefix} {suffix}";
    }

    /// <summary>Resolves a race display name by index.</summary>
    public string GetRaceName(int raceIndex)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var races = content.Catalog.Characters.Races;
        return races.Count == 0 ? string.Empty : races[Math.Clamp(raceIndex, 0, races.Count - 1)].Name;
    }

    /// <summary>Resolves a character class display name by index.</summary>
    public string GetClassName(int classIndex)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var classes = content.Catalog.Characters.Classes;
        return classes.Count == 0 ? string.Empty : classes[Math.Clamp(classIndex, 0, classes.Count - 1)].Name;
    }

    /// <summary>Resolves a creature display name by index.</summary>
    public string GetCreatureName(int creatureIndex)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var creatures = content.Catalog.Tables.Text.CreatureNames;
        return creatures.Length == 0 ? string.Empty : creatures[Math.Clamp(creatureIndex, 0, creatures.Length - 1)];
    }

    private void AppendRaceName(StringBuilder sb, ArenaRng rng, byte kind, bool isFemale)
    {
        var skipCounts = content.Catalog.Tables.Text.NpcNameSkipCounts;
        var cursor = 0;

        if (kind >= 1)
        {
            byte skipTotal = 0;

            for (var i = 0; i < kind && i < skipCounts.Length; i++)
                skipTotal = (byte)(skipTotal + skipCounts[i]);

            cursor += skipTotal;
        }

        if (kind == 1)
        {
            AppendRedguardName(sb, rng, isFemale, ref cursor);
            return;
        }

        if (!isFemale)
        {
            nameChunks!.AppendChunk(sb, rng, ref cursor);
            nameChunks.AppendChunk(sb, rng, ref cursor);
            cursor += 2;
        }
        else
        {
            cursor += 2;
            nameChunks!.AppendChunk(sb, rng, ref cursor);
            nameChunks.AppendChunk(sb, rng, ref cursor);
        }

        sb.Append(' ');
        nameChunks.AppendChunk(sb, rng, ref cursor);
        nameChunks.AppendChunk(sb, rng, ref cursor);

        if (kind == 2)
            sb.Append(content.IsLoaded ? content.Catalog.Tables.Text.NpcNameTitleSuffix : "sen");
    }

    private void AppendRedguardName(StringBuilder sb, ArenaRng rng, bool isFemale, ref int cursor)
    {
        nameChunks!.AppendChunk(sb, rng, ref cursor);
        nameChunks.AppendChunk(sb, rng, ref cursor);
        nameChunks.AppendChunk(sb, rng, ref cursor);
        var extra = 0;

        if ((short)rng.Range(0, 100) <= 75)
            extra++;
        else
            cursor++;

        if (isFemale)
            extra++;

        for (var i = 0; i < extra; i++)
            nameChunks.AppendChunk(sb, rng, ref cursor);
    }

    private void AppendBeastOrDungeonName(StringBuilder sb, ArenaRng rng)
    {
        var cursor = 0x2F;
        nameChunks!.AppendChunk(sb, rng, ref cursor);
        var extra = 1;

        if ((short)rng.Range(0, 100) <= 75)
            extra = 2;
        else
            cursor++;

        for (var i = 0; i < extra; i++)
            nameChunks.AppendChunk(sb, rng, ref cursor);
    }

    private void AppendDemonOrSerpentName(StringBuilder sb, ArenaRng rng, byte kind)
    {
        var cursor = 0x32;
        nameChunks!.AppendChunk(sb, rng, ref cursor);

        if (kind == 0x15)
        {
            cursor++;
            nameChunks.AppendChunk(sb, rng, ref cursor);
            nameChunks.AppendChunk(sb, rng, ref cursor);
            return;
        }

        var extra = 1;

        if ((short)rng.Range(0, 100) <= 75)
            extra = 2;
        else
            cursor++;

        for (var i = 0; i < extra; i++)
            nameChunks.AppendChunk(sb, rng, ref cursor);
    }

    private void AppendUndeadLordName(StringBuilder sb, ArenaRng rng, byte kind)
    {
        var cursor = 0x36;

        if (kind == 0x16 && (short)rng.Range(0, 100) <= 25)
        {
            nameChunks!.AppendChunk(sb, rng, ref cursor);
            sb.Append(' ');
        }
        else
            cursor++;

        nameChunks!.AppendChunk(sb, rng, ref cursor);
        nameChunks.AppendChunk(sb, rng, ref cursor);
        nameChunks.AppendChunk(sb, rng, ref cursor);
    }
}
