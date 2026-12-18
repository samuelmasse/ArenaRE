namespace ArenaRE;

/// <summary>Applies parsed save companion files (logbook, automap, CITYDATA, spells, rooms, repairs, wild blocks).</summary>
[World]
public class WorldCompanionReader(WorldPlayer player, WorldSessionState state)
{
    /// <summary>Populates session archive, player logbook/rooms/repairs, and saved CITYDATA from <paramref name="companions"/>.</summary>
    public void Apply(DosCompanionFiles? companions)
    {
        if (companions == null)
            return;

        ApplyLogbook(companions.Logbook);
        ApplyAutomap(companions.Automap);
        ApplySpellsAndCityData(companions);
        ApplyWorkingMaps(companions);
    }

    private void ApplyLogbook(byte[]? logbookBytes)
    {
        if (logbookBytes == null)
            return;

        var logbook = state.Archive.Logbook;
        logbook.LoadFromBytes(logbookBytes);
        player.Pack.LogbookEntries.Clear();
        var parsed = logbook.ParseEntries();

        for (var i = 0; i < parsed.Count; i++)
        {
            var entry = parsed[i];
            player.Pack.LogbookEntries.Add(string.IsNullOrEmpty(entry.DateHeader)
                ? entry.Body
                : $"{entry.DateHeader}: {entry.Body}");
        }
    }

    private void ApplyAutomap(byte[]? automapBytes)
    {
        if (automapBytes == null)
            return;

        var records = state.Archive.AutomapRecords;
        records.Clear();
        var parsed = DosAutomapCodec.ParseAutomapFile(automapBytes);

        for (var i = 0; i < parsed.Count && i < AutomapSlotRecord.MaxArchiveSlots; i++)
        {
            var rec = parsed[i];
            var slot = new AutomapSlotRecord(rec.LocationKey);
            rec.Seen16384.AsSpan(0, Math.Min(slot.Seen.Length, rec.Seen16384.Length)).CopyTo(slot.Seen);

            for (var n = 0; n < rec.Notes.Count; n++)
                slot.Notes[new(rec.Notes[n].CoordX, rec.Notes[n].Y)] = rec.Notes[n].Text;

            records.Add(slot);
        }
    }

    private void ApplySpellsAndCityData(DosCompanionFiles companions)
    {
        if (companions.CityData is { Length: >= DosSaveCodec.CityDataFileBytes })
            state.Save.Meta.SavedCityData = CityDataTable.Parse(companions.CityData);

        if (companions.CustomSpells != null)
        {
            var customSpells = state.Archive.CustomSpells;
            customSpells.Clear();
            var parsed = DosCompanionCodec.ParseSpells(companions.CustomSpells);

            for (var i = 0; i < parsed.Count && i < DosSaveCodec.CustomSpellSlotCount; i++)
            {
                if (!parsed[i].IsDefined)
                    continue;

                while (customSpells.Count <= i)
                    customSpells.Add(default);

                customSpells[i] = parsed[i];
            }
        }

        if (companions.StandardSpells is { Length: >= SpellListDat.RecordBytes })
        {
            var standardSpells = state.Archive.StandardSpells;
            standardSpells.Clear();
            standardSpells.AddRange(DosCompanionCodec.ParseSpells(companions.StandardSpells));
        }
    }

    private void ApplyWorkingMaps(DosCompanionFiles companions)
    {
        var workingFiles = state.Archive.WorkingFiles;
        workingFiles.Clear();

        if (companions.States != null)
            workingFiles["STATES"] = [.. companions.States];

        var maps = companions.WorkingMaps;

        if (maps.TavernRooms != null)
        {
            foreach (var (key, bytes) in maps.TavernRooms)
            {
                workingFiles[key] = [.. bytes];
                var parsedRoom = DosCompanionCodec.ReadTavernRoom(bytes);

                if (parsedRoom.TimeLimitMinutes != 0 || parsedRoom.HoursLeft != 0)
                    player.Pack.RentedRooms.Add(new(ParseNumericSuffix(key, 2), -1, 0, parsedRoom.TimeLimitMinutes));
            }
        }

        if (maps.RepairJobs != null)
            ApplyRepairJobs(maps.RepairJobs, workingFiles);

        if (maps.WildBlocks != null)
        {
            foreach (var (key, bytes) in maps.WildBlocks)
                workingFiles[key] = [.. bytes];
        }
    }

    private void ApplyRepairJobs(IReadOnlyDictionary<string, byte[]> repairJobs, Dictionary<string, byte[]> workingFiles)
    {
        foreach (var (key, bytes) in repairJobs)
        {
            workingFiles[key] = [.. bytes];
            var locKey = ParseNumericSuffix(key, 2);
            var slots = DosCompanionCodec.ReadRepairJobs(bytes);

            for (var i = 0; i < slots.Length; i++)
            {
                if (!slots[i].IsOccupied)
                    continue;

                var item = WorldInventoryItemCodec.FromDosBytes(slots[i].RawItem19);
                player.Pack.RepairJobs.Add(new(locKey, -1, item, slots[i].ReadyTimeMinutes, 0));
            }
        }
    }

    private static uint ParseNumericSuffix(string key, int prefixLength)
    {
        if (key.Length <= prefixLength)
            return 0;

        var slice = Path.GetFileNameWithoutExtension(key).AsSpan(prefixLength);
        return uint.TryParse(slice, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }
}
