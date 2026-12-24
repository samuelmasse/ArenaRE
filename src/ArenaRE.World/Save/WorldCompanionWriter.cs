namespace ArenaRE;

/// <summary>Serializes session logbook, automap archive, CITYDATA, spells, rooms, repairs, and wild blocks.</summary>
[World]
public class WorldCompanionWriter(
    AppArenaContent content,
    WorldClock clock,
    WorldPlayer player,
    WorldGeography geography,
    WorldSessionState state)
{
    /// <summary>Builds a complete classic-compatible <see cref="DosCompanionFiles"/> bundle from the active session state.</summary>
    public DosCompanionFiles Build()
    {
        var archive = state.Archive;
        return new()
        {
            Automap = BuildAutomapBytes(archive.AutomapRecords),
            Logbook = BuildLogbookBytes(archive.Logbook),
            CityData = BuildCityDataBytes(),
            CustomSpells = DosCompanionCodec.SerializeSpells(archive.CustomSpells, DosSaveCodec.CustomSpellSlotCount),
            StandardSpells = BuildStandardSpellsBytes(archive.StandardSpells),
            States = BuildStatesBytes(archive.WorkingFiles),
            WorkingMaps = BuildWorkingMaps(archive.WorkingFiles),
        };
    }

    private byte[] BuildCityDataBytes()
    {
        var activeCityData = state.Save.Meta.SavedCityData ?? geography.CityData;

        if (activeCityData != null)
            return DosCompanionCodec.SerializeCityData(activeCityData);

        if (content.IsLoaded
            && (content.Archive.TryReadAllBytes("CITYDATA.65", out var raw)
                || content.Archive.TryReadAllBytes("CITYDATA.64", out raw))
            && raw.Length >= DosSaveCodec.CityDataFileBytes)
        {
            return raw[..DosSaveCodec.CityDataFileBytes];
        }

        return new byte[DosSaveCodec.CityDataFileBytes];
    }

    private byte[] BuildStandardSpellsBytes(List<SpellDefinition> standardSpells)
    {
        if (standardSpells.Count > 0)
            return DosCompanionCodec.SerializeSpells(standardSpells, DosSaveCodec.StandardSpellSlotCount);

        if (content.IsLoaded
            && (content.Archive.TryReadAllBytes("SPELLSG.65", out var raw)
                || content.Archive.TryReadAllBytes("SPELLSG.64", out raw))
            && raw.Length >= DosSaveCodec.StandardSpellsFileBytes)
        {
            return raw[..DosSaveCodec.StandardSpellsFileBytes];
        }

        return new byte[DosSaveCodec.StandardSpellsFileBytes];
    }

    private static byte[] BuildStatesBytes(Dictionary<string, byte[]> workingFiles)
    {
        if (workingFiles.TryGetValue("STATES", out var existing) && existing.Length >= DosSaveCodec.StatesFileBytes)
            return [.. existing[..DosSaveCodec.StatesFileBytes]];

        if (workingFiles.TryGetValue("STATE", out existing) && existing.Length >= DosSaveCodec.StatesFileBytes)
            return [.. existing[..DosSaveCodec.StatesFileBytes]];

        return new byte[DosSaveCodec.StatesFileBytes];
    }

    private static byte[] BuildAutomapBytes(List<AutomapSlotRecord> automapRecords)
    {
        var count = Math.Min(DosSaveCodec.AutomapSlotCount, automapRecords.Count);
        var records = new List<DosAutomapRecord>(count);

        for (var i = 0; i < count; i++)
        {
            var rec = automapRecords[i];
            var notes = new List<DosAutomapNote>(rec.Notes.Count);

            foreach (var (tile, text) in rec.Notes)
            {
                var rawX = (ushort)Math.Clamp(tile.X, 1, ushort.MaxValue);
                var y = (ushort)Math.Clamp(tile.Y, 0, ushort.MaxValue);
                notes.Add(new(rawX, y, text));
            }

            records.Add(new(rec.LocationKey, rec.Seen, notes));
        }

        return DosAutomapCodec.SerializeAutomapFile(records);
    }

    private byte[] BuildLogbookBytes(LogbookDocument logbook)
    {
        if (!logbook.IsEmpty)
            return logbook.ToBytes();

        if (player.Pack.LogbookEntries.Count == 0)
            return [];

        var tempLog = new LogbookDocument();
        var dateHeader = content.IsLoaded
            ? LogbookDocument.FormatLogDate(clock, content.Catalog.Calendar)
            : $"3E {clock.Year}";

        for (var i = 0; i < player.Pack.LogbookEntries.Count; i++)
            tempLog.AddEntry(dateHeader, player.Pack.LogbookEntries[i]);

        return tempLog.ToBytes();
    }

    private DosCompanionWorkingMaps BuildWorkingMaps(Dictionary<string, byte[]> workingFiles)
    {
        Dictionary<string, byte[]>? tavernRooms = null;
        Dictionary<string, byte[]>? repairJobs = null;
        Dictionary<string, byte[]>? wildBlocks = null;

        foreach (var (key, bytes) in workingFiles)
        {
            var stem = Path.GetFileNameWithoutExtension(key).ToUpperInvariant();

            if (stem.Length == 7 && stem.StartsWith("WILD00", StringComparison.Ordinal) && stem[6] is >= '1' and <= '4')
            {
                wildBlocks ??= [with(StringComparer.OrdinalIgnoreCase)];
                wildBlocks[stem] = [.. bytes];
            }
            else if (stem.StartsWith("IN", StringComparison.Ordinal) && stem.Length >= 2)
            {
                tavernRooms ??= [with(StringComparer.OrdinalIgnoreCase)];
                tavernRooms[stem] = [.. bytes];
            }
            else if (stem.StartsWith("RE", StringComparison.Ordinal) && stem.Length >= 2)
            {
                repairJobs ??= [with(StringComparer.OrdinalIgnoreCase)];
                repairJobs[stem] = [.. bytes];
            }
        }

        AppendRentedRooms(ref tavernRooms);
        AppendRepairJobs(ref repairJobs);
        return new(tavernRooms, repairJobs, wildBlocks);
    }

    private void AppendRentedRooms(ref Dictionary<string, byte[]>? tavernRooms)
    {
        for (var i = 0; i < player.Pack.RentedRooms.Count; i++)
        {
            var room = player.Pack.RentedRooms[i];
            var key = $"IN{room.LocationKey}";
            tavernRooms ??= [with(StringComparer.OrdinalIgnoreCase)];

            if (tavernRooms.ContainsKey(key))
                continue;

            var remHours = room.ExpiresAtMinute > clock.TotalMinutes
                ? (ushort)Math.Min(ushort.MaxValue, (room.ExpiresAtMinute - clock.TotalMinutes + 59u) / 60u)
                : (ushort)0;
            tavernRooms[key] = DosCompanionCodec.WriteTavernRoom(new(remHours, room.ExpiresAtMinute));
        }
    }

    private void AppendRepairJobs(ref Dictionary<string, byte[]>? repairJobs)
    {
        if (player.Pack.RepairJobs.Count == 0)
            return;

        var grouped = new Dictionary<uint, List<RepairJobRecord>>();

        for (var i = 0; i < player.Pack.RepairJobs.Count; i++)
        {
            var job = player.Pack.RepairJobs[i];

            if (!grouped.TryGetValue(job.LocationKey, out var list))
            {
                list = [];
                grouped[job.LocationKey] = list;
            }

            list.Add(job);
        }

        foreach (var (locKey, jobs) in grouped)
        {
            var key = $"RE{locKey}";
            repairJobs ??= [with(StringComparer.OrdinalIgnoreCase)];

            if (repairJobs.ContainsKey(key))
                continue;

            repairJobs[key] = SerializeRepairSlotGroup(jobs);
        }
    }

    private static byte[] SerializeRepairSlotGroup(List<RepairJobRecord> jobs)
    {
        var slots = new DosRepairSlotRecord[DosSaveCodec.RepairSlotCount];

        for (var s = 0; s < DosSaveCodec.RepairSlotCount; s++)
        {
            if (s < jobs.Count)
            {
                var rawItem = new byte[InventoryItem.DosRecordBytes];
                WorldInventoryItemCodec.WriteDosBytes(jobs[s].Item, rawItem);
                slots[s] = new(true, jobs[s].ReadyAtMinute, rawItem);
            }
            else slots[s] = new(false, 0, new byte[InventoryItem.DosRecordBytes]);
        }

        return DosCompanionCodec.WriteRepairJobs(slots);
    }
}
