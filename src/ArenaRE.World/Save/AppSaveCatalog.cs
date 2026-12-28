namespace ArenaRE;

/// <summary>
/// Reads and writes classic-compatible Arena save slots (NAMES.DAT, SAVEGAME.0x, SAVEENGN.0x, and companion files)
/// across <c>My Games/ArenaRE/Saves</c> and the installed <c>ARENA</c> folder.
/// </summary>
[App]
public class AppSaveCatalog(GameUserPaths userPaths, AppArenaContent content)
{
    /// <summary>
    /// Returns whether saving is permitted in the active area and building.
    /// Saving is refused inside Taverns (4), Temples (5), and Equipment Stores (6).
    /// </summary>
    public static bool CanSaveInBuilding(ArenaAreaKind areaKind, int buildingKind) =>
        !(areaKind == ArenaAreaKind.Interior && buildingKind is 4 or 5 or 6);

    /// <summary>Lists all 10 save slots, preferring ArenaRE's Saves directory and falling back to installed saves.</summary>
    public SaveSlotSummary[] ListSlots()
    {
        var userNames = ReadNamesFromDirectory(userPaths.SavesDirectory);
        var installNames = content.IsLoaded ? ReadNamesFromDirectory(content.GameDirectory) : null;
        var results = new SaveSlotSummary[DosSaveCodec.SlotCount];

        for (var i = 0; i < DosSaveCodec.SlotCount; i++)
        {
            if (SlotFilesExist(userPaths.SavesDirectory, i))
            {
                var label = userNames != null ? userNames[i] : $"Slot {i + 1}";
                results[i] = new(i, label, true, userPaths.SavesDirectory);
            }
            else if (content.IsLoaded && SlotFilesExist(content.GameDirectory, i))
            {
                var label = installNames != null ? installNames[i] : $"Classic Slot {i + 1}";
                results[i] = new(i, label, true, content.GameDirectory);
            }
            else results[i] = new(i, "EMPTY", false, userPaths.SavesDirectory);
        }

        return results;
    }

    /// <summary>Attempts to read a full save snapshot (SAVEGAME, SAVEENGN, and companion files) for <paramref name="summary"/>.</summary>
    public bool TryReadSlot(SaveSlotSummary summary, [NotNullWhen(true)] out DosSaveSnapshot? snapshot)
    {
        snapshot = null;
        var ext = DosSaveCodec.FormatSlotExtension(summary.SlotIndex);
        var sgPath = ArenaArchive.FindFileCaseInsensitive(summary.SourceDirectory, $"SAVEGAME.{ext}");
        var sePath = ArenaArchive.FindFileCaseInsensitive(summary.SourceDirectory, $"SAVEENGN.{ext}");

        if (sgPath == null || sePath == null)
            return false;

        var sgBytes = File.ReadAllBytes(sgPath);
        var seBytes = File.ReadAllBytes(sePath);

        if (sgBytes.Length < DosSaveCodec.SaveGameBytes || seBytes.Length < DosSaveCodec.SaveEngnBytes)
            return false;

        var companions = ReadCompanionFilesFromDirectory(summary.SourceDirectory, summary.SlotIndex);
        snapshot = DosSaveCodec.ReadSlot(summary.SlotIndex, summary.Label, sgBytes, seBytes, companions);
        return true;
    }

    /// <summary>Writes <paramref name="snapshot"/> (including NAMES.DAT and companion files) into <paramref name="slotIndex"/>.</summary>
    public void WriteSlot(int slotIndex, string slotLabel, DosSaveSnapshot snapshot)
    {
        ValidateSlotIndex(slotIndex);
        userPaths.EnsureCreated();
        Directory.CreateDirectory(userPaths.SavesDirectory);
        var ext = DosSaveCodec.FormatSlotExtension(slotIndex);
        var (sgBytes, seBytes) = DosSaveCodec.WriteSlot(snapshot);
        File.WriteAllBytes(Path.Combine(userPaths.SavesDirectory, $"SAVEGAME.{ext}"), sgBytes);
        File.WriteAllBytes(Path.Combine(userPaths.SavesDirectory, $"SAVEENGN.{ext}"), seBytes);

        if (snapshot.Companions != null)
            WriteCompanionFilesToDirectory(userPaths.SavesDirectory, slotIndex, snapshot.Companions);

        var clampedLabel = slotLabel.Length > DosSaveCodec.MaxSlotNameLength
            ? slotLabel[..DosSaveCodec.MaxSlotNameLength]
            : slotLabel;
        var names = ReadNamesFromDirectory(userPaths.SavesDirectory)
            ?? (content.IsLoaded ? ReadNamesFromDirectory(content.GameDirectory) : null)
            ?? CreateEmptyNames();
        names[slotIndex] = clampedLabel;
        File.WriteAllBytes(Path.Combine(userPaths.SavesDirectory, "NAMES.DAT"), DosSaveCodec.SerializeNames(names));
    }

    private static DosCompanionFiles? ReadCompanionFilesFromDirectory(string directory, int slotIndex)
    {
        if (!Directory.Exists(directory))
            return null;

        var ext = DosSaveCodec.FormatSlotExtension(slotIndex);
        var workingMaps = ReadWorkingMapCompanions(directory, "." + ext);
        var bundle = new DosCompanionFiles
        {
            Automap = TryReadCaseInsensitive(directory, $"AUTOMAP.{ext}"),
            Logbook = TryReadCaseInsensitive(directory, $"LOG.{ext}") ?? TryReadCaseInsensitive(directory, $"LOGBOOK.{ext}"),
            CityData = TryReadCaseInsensitive(directory, $"CITYDATA.{ext}"),
            CustomSpells = TryReadCaseInsensitive(directory, $"SPELLS.{ext}"),
            StandardSpells = TryReadCaseInsensitive(directory, $"SPELLSG.{ext}"),
            States = TryReadCaseInsensitive(directory, $"STATES.{ext}") ?? TryReadCaseInsensitive(directory, $"STATE.{ext}"),
            WorkingMaps = workingMaps,
        };

        return bundle.HasAnyFiles ? bundle : null;
    }

    private static DosCompanionWorkingMaps ReadWorkingMapCompanions(string directory, string dotExt)
    {
        Dictionary<string, byte[]>? tavernRooms = null;
        Dictionary<string, byte[]>? repairJobs = null;
        Dictionary<string, byte[]>? wildBlocks = null;

        foreach (var filePath in Directory.EnumerateFiles(directory))
        {
            var fileName = Path.GetFileName(filePath);

            if (!fileName.EndsWith(dotExt, StringComparison.OrdinalIgnoreCase))
                continue;

            var stem = fileName[..^dotExt.Length].ToUpperInvariant();

            if (IsWildBlockStem(stem))
            {
                wildBlocks ??= [with(StringComparer.OrdinalIgnoreCase)];
                wildBlocks[stem] = File.ReadAllBytes(filePath);
            }
            else if (stem.StartsWith("IN", StringComparison.OrdinalIgnoreCase))
            {
                tavernRooms ??= [with(StringComparer.OrdinalIgnoreCase)];
                tavernRooms[stem] = File.ReadAllBytes(filePath);
            }
            else if (stem.StartsWith("RE", StringComparison.OrdinalIgnoreCase))
            {
                repairJobs ??= [with(StringComparer.OrdinalIgnoreCase)];
                repairJobs[stem] = File.ReadAllBytes(filePath);
            }
        }

        return new(tavernRooms, repairJobs, wildBlocks);
    }

    private static void WriteCompanionFilesToDirectory(string directory, int slotIndex, DosCompanionFiles companions)
    {
        var ext = DosSaveCodec.FormatSlotExtension(slotIndex);
        DeleteSlotMatchingPrefix(directory, slotIndex, "RE");
        DeleteSlotMatchingPrefix(directory, slotIndex, "IN");

        WriteIfPresent(directory, $"AUTOMAP.{ext}", companions.Automap);
        WriteIfPresent(directory, $"LOG.{ext}", companions.Logbook);
        WriteIfPresent(directory, $"CITYDATA.{ext}", companions.CityData);
        WriteIfPresent(directory, $"SPELLS.{ext}", companions.CustomSpells);
        WriteIfPresent(directory, $"SPELLSG.{ext}", companions.StandardSpells);
        WriteIfPresent(directory, $"STATES.{ext}", companions.States);

        WriteCompanionMap(directory, ext, companions.WorkingMaps.TavernRooms);
        WriteCompanionMap(directory, ext, companions.WorkingMaps.RepairJobs);
        WriteCompanionMap(directory, ext, companions.WorkingMaps.WildBlocks);
    }

    private static void WriteIfPresent(string directory, string fileName, byte[]? bytes)
    {
        if (bytes != null)
            File.WriteAllBytes(Path.Combine(directory, fileName), bytes);
    }

    private static void WriteCompanionMap(string directory, string ext, IReadOnlyDictionary<string, byte[]>? map)
    {
        if (map == null)
            return;

        foreach (var (key, bytes) in map)
        {
            var stem = Path.GetFileNameWithoutExtension(Path.GetFileName(key)).ToUpperInvariant();

            if (stem.Length > 0)
                File.WriteAllBytes(Path.Combine(directory, $"{stem}.{ext}"), bytes);
        }
    }

    private static bool IsWildBlockStem(string stem) =>
        stem.Length == 7
        && stem.StartsWith("WILD00", StringComparison.OrdinalIgnoreCase)
        && stem[6] is >= '1' and <= '4';

    private static void DeleteSlotMatchingPrefix(string directory, int slotIndex, string prefix)
    {
        if (!Directory.Exists(directory))
            return;

        var dotExt = "." + DosSaveCodec.FormatSlotExtension(slotIndex);

        foreach (var filePath in Directory.EnumerateFiles(directory))
        {
            var fileName = Path.GetFileName(filePath);

            if (fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && fileName.EndsWith(dotExt, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(filePath);
            }
        }
    }

    private static byte[]? TryReadCaseInsensitive(string directory, string fileName)
    {
        var path = ArenaArchive.FindFileCaseInsensitive(directory, fileName);
        return path == null ? null : File.ReadAllBytes(path);
    }

    private static void ValidateSlotIndex(int slotIndex)
    {
        if ((uint)slotIndex >= DosSaveCodec.SlotCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(slotIndex),
                slotIndex,
                $"Save slot index must be in 0..{DosSaveCodec.SlotCount - 1}.");
        }
    }

    private static string[]? ReadNamesFromDirectory(string directory)
    {
        var path = ArenaArchive.FindFileCaseInsensitive(directory, "NAMES.DAT");
        return path == null ? null : DosSaveCodec.ParseNames(File.ReadAllBytes(path));
    }

    private static bool SlotFilesExist(string directory, int slotIndex)
    {
        var ext = DosSaveCodec.FormatSlotExtension(slotIndex);
        return ArenaArchive.FindFileCaseInsensitive(directory, $"SAVEGAME.{ext}") != null
            && ArenaArchive.FindFileCaseInsensitive(directory, $"SAVEENGN.{ext}") != null;
    }

    private static string[] CreateEmptyNames()
    {
        var arr = new string[DosSaveCodec.SlotCount];
        arr.AsSpan().Fill("EMPTY");
        return arr;
    }
}
