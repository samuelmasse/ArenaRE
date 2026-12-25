namespace ArenaRE;

/// <summary>Loads, reveals, pans, and persists active level automap visibility grids and user notes.</summary>
[Level]
public class LevelAutomapPersistence(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor)
{
    private const ushort MapFlagOutdoors = 0x0004;
    private const ushort LevelFlagWilderness = 0x0200;
    private const ushort GameFlagWildernessEntered = 0x4000;

    private AutomapStorageKind loadedStorageKind;
    private uint loadedAutomapKey;

    /// <summary>Records the latest classic inline-edit blink counter into world render carryover.</summary>
    public void RecordCarriedEditBlink(ushort blinkCounter) =>
        session.State.Carryover.Render.CarriedEditBlink = blinkCounter;

    /// <summary>Loads any persisted dungeon visibility grid and map notes for the newly entered level.</summary>
    public void LoadCurrentLevel()
    {
        var isWilderness = IsWildernessArea();
        var isOutdoors = IsOutdoorsArea();
        (loadedStorageKind, _) = AutomapRules.GetAutomapStorageKind(grid.Meta.AreaKind, isOutdoors, isWilderness);
        loadedAutomapKey = ComputeActiveAutomapKey(isOutdoors);

        if (loadedStorageKind == AutomapStorageKind.None || loadedAutomapKey == 0)
            return;

        if (grid.Meta.IsLoadedFromSave)
            return;

        var records = session.State.Archive.AutomapRecords;

        for (var i = 0; i < records.Count; i++)
        {
            var rec = records[i];

            if (rec.LocationKey != loadedAutomapKey)
                continue;

            if (loadedStorageKind == AutomapStorageKind.Dungeon && rec.Seen.Length >= DosSaveCodec.AutomapBufferBytes)
            {
                Span<byte> packed = stackalloc byte[DosSaveCodec.AutomapPackedBytes];
                var unpacked = new byte[DosSaveCodec.AutomapBufferBytes];
                DosAutomapCodec.PackAutomap(rec.Seen, packed);
                DosAutomapCodec.UnpackAutomap(packed, unpacked, false);
                MergeSeenCells(unpacked);
            }

            foreach (var (coord, text) in rec.Notes)
            {
                if (!string.IsNullOrWhiteSpace(text))
                    grid.Annotations.AutomapNotes[coord] = text;
            }

            break;
        }
    }

    /// <summary>Returns the unpacked compass pan/center button hitboxes for the automap screen.</summary>
    public AutomapButtonSpec[] GetCompassButtons() =>
        content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.Automap.CompassButtons : [];

    /// <summary>Returns whether user map notes may be placed or edited in the current area.</summary>
    public bool NotesAllowedInCurrentArea(bool isWilderness) =>
        grid.Meta.AreaKind != ArenaAreaKind.Interior && !isWilderness;

    /// <summary>Initializes visibility reveal, loads persisted notes and seen tiles, and computes initial viewport center.</summary>
    public void OpenAndLoad(
        List<AutomapNoteEntry> notes,
        out AutomapStorageKind storageKind,
        out uint automapKey,
        out bool isWilderness,
        out ushort centerX,
        out ushort centerY)
    {
        isWilderness = IsWildernessArea();
        var isOutdoors = IsOutdoorsArea();
        (storageKind, _) = AutomapRules.GetAutomapStorageKind(grid.Meta.AreaKind, isOutdoors, isWilderness);
        automapKey = ComputeActiveAutomapKey(isOutdoors);
        notes.Clear();

        if (grid.Meta.AreaKind != ArenaAreaKind.Dungeon && grid.Meta.AreaKind != ArenaAreaKind.StartDungeon)
            AutomapRules.RevealFullAutomap(grid.AutomapSeen);
        else if (content.IsLoaded)
        {
            AutomapRules.MarkAutomapAroundPlayer(
                grid.AutomapSeen, motor.TileX, motor.TileY, content.Catalog.Tables.Domains.UiScreens.Automap);
        }

        LoadPersistedRecord(notes, storageKind, automapKey);
        centerX = (ushort)Math.Clamp(motor.Position.X, 0, ushort.MaxValue);
        centerY = (ushort)Math.Clamp(motor.Position.Y, 0, ushort.MaxValue);
        AutomapRules.ClampAutomapCenter(grid.Meta.MapSize.X, grid.Meta.MapSize.Y, ref centerX, ref centerY);
        Persist(notes, storageKind, automapKey);
    }

    /// <summary>Applies a compass pan or re-center button action to <paramref name="centerX"/> and <paramref name="centerY"/>.</summary>
    public void ApplyCompassAction(ushort handlerOffset, ref ushort centerX, ref ushort centerY)
    {
        switch (handlerOffset)
        {
            case AutomapRules.ButtonHandlerPanUp:
                centerY = (ushort)(centerY - AutomapRules.PanStepUnits);
                break;

            case AutomapRules.ButtonHandlerPanDown:
                centerY = (ushort)(centerY + AutomapRules.PanStepUnits);
                break;

            case AutomapRules.ButtonHandlerPanDecX:
                centerX = (ushort)(centerX - AutomapRules.PanStepUnits);
                break;

            case AutomapRules.ButtonHandlerPanIncX:
                centerX = (ushort)(centerX + AutomapRules.PanStepUnits);
                break;

            case AutomapRules.ButtonHandlerCenter:
                centerX = (ushort)Math.Clamp(motor.Position.X, 0, ushort.MaxValue);
                centerY = (ushort)Math.Clamp(motor.Position.Y, 0, ushort.MaxValue);
                break;
        }

        AutomapRules.ClampAutomapCenter(grid.Meta.MapSize.X, grid.Meta.MapSize.Y, ref centerX, ref centerY);
    }

    /// <summary>
    /// Flushes the active level's automap seen grid and notes into <see cref="WorldSessionState"/> before leaving or saving.
    /// </summary>
    public void PersistCurrentLevel()
    {
        var storageKind = loadedStorageKind;
        var automapKey = loadedAutomapKey;

        if (storageKind == AutomapStorageKind.None || automapKey == 0)
        {
            var isWilderness = IsWildernessArea();
            var isOutdoors = IsOutdoorsArea();
            (storageKind, _) = AutomapRules.GetAutomapStorageKind(grid.Meta.AreaKind, isOutdoors, isWilderness);
            automapKey = ComputeActiveAutomapKey(isOutdoors);
        }

        if (storageKind == AutomapStorageKind.None || automapKey == 0)
            return;

        var target = FindOrAllocateSlotRecord(automapKey);
        grid.AutomapSeen.AsSpan(0, Math.Min(grid.AutomapSeen.Length, target.Seen.Length)).CopyTo(target.Seen);
        target.Notes.Clear();

        foreach (var (coord, text) in grid.Annotations.AutomapNotes)
        {
            if (target.Notes.Count >= AutomapRules.MaxNotes || string.IsNullOrWhiteSpace(text))
                continue;

            var rawX = (ushort)Math.Clamp(coord.X, 1, ushort.MaxValue);
            var y = (ushort)Math.Clamp(coord.Y, 0, ushort.MaxValue);
            target.Notes[new(rawX, y)] = text;
        }
    }

    /// <summary>Synchronizes notes back into <see cref="LevelVoxelGrid"/> and saves the active automap archive slot.</summary>
    public void Persist(List<AutomapNoteEntry> notes, AutomapStorageKind storageKind, uint automapKey)
    {
        grid.Annotations.AutomapNotes.Clear();

        for (var i = 0; i < notes.Count; i++)
        {
            var note = notes[i];

            if (note.IsOccupied && !string.IsNullOrWhiteSpace(note.Text))
                grid.Annotations.AutomapNotes[new(note.RawX, note.Y)] = note.Text;
        }

        if (storageKind == AutomapStorageKind.None || automapKey == 0)
            return;

        var target = FindOrAllocateSlotRecord(automapKey);
        grid.AutomapSeen.AsSpan(0, Math.Min(grid.AutomapSeen.Length, target.Seen.Length)).CopyTo(target.Seen);
        target.Notes.Clear();

        for (var i = 0; i < notes.Count && target.Notes.Count < AutomapRules.MaxNotes; i++)
        {
            var note = notes[i];

            if (note.IsOccupied && !string.IsNullOrWhiteSpace(note.Text))
                target.Notes[new(note.RawX, note.Y)] = note.Text;
        }
    }

    private bool IsOutdoorsArea() =>
        grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness
        || grid.Meta.IsOutdoorSky
        || (grid.Meta.AreaKind is not (ArenaAreaKind.Dungeon or ArenaAreaKind.StartDungeon or ArenaAreaKind.Interior)
            && (session.State.Save.Meta.SavedMapFlags & MapFlagOutdoors) != 0);

    private bool IsWildernessArea() =>
        grid.Meta.AreaKind == ArenaAreaKind.Wilderness
        || (IsOutdoorsArea() && (session.State.Save.Meta.SavedLevelFlags & LevelFlagWilderness) != 0);

    private uint ComputeActiveAutomapKey(bool isOutdoors)
    {
        var geo = session.Geography;
        var wildFineX = geo.Outdoor.AreaKind == ArenaAreaKind.Wilderness ? geo.Outdoor.Position.X : 0;
        var wildFineY = geo.Outdoor.AreaKind == ArenaAreaKind.Wilderness ? geo.Outdoor.Position.Y : 0;
        return DosAutomapCodec.ComputeAutomapKey(
            grid.Meta.AreaKind == ArenaAreaKind.StartDungeon,
            (int)grid.Meta.AreaKind,
            isOutdoors,
            geo.Location.LocationKind,
            geo.Location.ProvinceIndex,
            geo.Location.LocationId,
            geo.Place.CurrentFloorLevel,
            (session.State.Flags.GameFlags & GameFlagWildernessEntered) != 0,
            geo.Outdoor.WildBlockOrigin.X,
            geo.Outdoor.WildBlockOrigin.Y,
            wildFineX,
            wildFineY);
    }

    private void LoadPersistedRecord(List<AutomapNoteEntry> notes, AutomapStorageKind storageKind, uint key)
    {
        if (storageKind != AutomapStorageKind.None)
        {
            for (var i = 0; i < session.State.Archive.AutomapRecords.Count; i++)
            {
                var rec = session.State.Archive.AutomapRecords[i];

                if (rec.LocationKey != key)
                    continue;

                MergeNoteDictionary(notes, rec.Notes);
                break;
            }
        }

        MergeNoteDictionary(notes, grid.Annotations.AutomapNotes);
    }

    private void MergeSeenCells(byte[] savedSeen)
    {
        var len = Math.Min(savedSeen.Length, grid.AutomapSeen.Length);

        for (var cell = 0; cell < len; cell++)
        {
            if (savedSeen[cell] > grid.AutomapSeen[cell])
                grid.AutomapSeen[cell] = savedSeen[cell];
        }
    }

    private static void MergeNoteDictionary(List<AutomapNoteEntry> notes, Dictionary<Vec2i, string> source)
    {
        foreach (var (coord, text) in source)
        {
            if (notes.Count >= AutomapRules.MaxNotes || string.IsNullOrWhiteSpace(text))
                continue;

            var rawX = (ushort)Math.Clamp(coord.X, 1, ushort.MaxValue);
            var y = (ushort)Math.Clamp(coord.Y, 0, ushort.MaxValue);

            if (!AutomapRules.IsDuplicateNote(notes, rawX, y, text))
                notes.Add(new(rawX, y, text));
        }
    }

    private AutomapSlotRecord FindOrAllocateSlotRecord(uint automapKey)
    {
        var records = session.State.Archive.AutomapRecords;

        for (var i = 0; i < records.Count; i++)
        {
            if (records[i].LocationKey == automapKey)
                return records[i];
        }

        var created = new AutomapSlotRecord(automapKey);

        if (records.Count < AutomapSlotRecord.MaxArchiveSlots)
            records.Add(created);
        else records[session.State.Flags.AutomapNextSlot % AutomapSlotRecord.MaxArchiveSlots] = created;

        session.State.Flags.AutomapNextSlot = (byte)((session.State.Flags.AutomapNextSlot + 1) & 0x0F);
        return created;
    }
}
