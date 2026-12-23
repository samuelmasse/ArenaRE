namespace ArenaRE;

/// <summary>Handles step-on @TEXT/@SOUND/riddle floor triggers and stair walk-in / floor-count transitions.</summary>
[Level]
public class LevelFloorTriggerService(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelSoundQueue sounds,
    LevelDoorState doorState)
{
    private bool stairTriggerLatched;
    private int cachedMaxFloors = -1;

    /// <summary>Resets transient door, trigger, riddle, and stair latch state during an in-place floor change.</summary>
    public void ResetForInPlaceFloorChange()
    {
        doorState.ActiveDoors.Clear();
        doorState.LastTriggerTextId = -1;
        doorState.LastTriggerSoundId = -1;
        doorState.PendingRiddle = null;
        doorState.PendingKeyDoorOpen = null;
        stairTriggerLatched = false;
    }

    /// <summary>Checks step-on TRIG squares under the current camera position for @TEXT, riddles, and @SOUND.</summary>
    public void CheckStepOnTriggers()
    {
        var cam = motor.CameraPosition;
        var pt = new Vec2i(cam.X >> 7, cam.Y >> 7);
        var triggers = grid.Annotations.Triggers;
        var matchedIdx = FindTriggerAtTile(triggers, pt);

        if (matchedIdx < 0)
        {
            doorState.LastTriggerTextId = -1;
            doorState.LastTriggerSoundId = -1;
            return;
        }

        if (grid.Annotations.FiredTriggers.Contains(pt))
            return;

        var trig = triggers[matchedIdx];

        if (trig.TextIndex >= 0 && trig.TextIndex != doorState.LastTriggerTextId)
        {
            doorState.LastTriggerTextId = trig.TextIndex;

            if (grid.Meta.Inf != null && grid.Meta.Inf.RawTextEntries.TryGetValue(trig.TextIndex, out var rawText))
                HandleTriggerText(pt, rawText);
            else if (grid.Meta.Inf != null
                && session.State.Carryover.Render.TryReadCarriedLevelText(trig.TextIndex, out var carriedText)
                && carriedText.Length > 0)
            {
                HandleTriggerText(pt, carriedText);
            }
            else if (grid.Meta.Inf != null)
                motor.Messages.ShowLevelText(string.Empty, pt);
        }

        if (trig.SoundIndex >= 0 && trig.SoundIndex != doorState.LastTriggerSoundId)
        {
            doorState.LastTriggerSoundId = trig.SoundIndex;
            PlayTriggerSound(pt, trig.SoundIndex, grid.Annotations.FiredTriggers.Contains(pt));
        }
    }

    /// <summary>Checks walk-in stair collisions detected by <see cref="LevelPlayerMotor"/>.</summary>
    public void CheckStairWalkIn()
    {
        if (doorState.PendingTransition.HasValue || grid.Meta.Inf == null || motor.Position.Z < LevelPlayerMotor.StandingEyeHeight)
        {
            stairTriggerLatched = false;
            return;
        }

        var stairDir = motor.ConsumePendingStairDirection();

        if (stairDir == 0)
        {
            stairTriggerLatched = false;
            return;
        }

        if (stairTriggerLatched)
            return;

        var dir = ((motor.Heading + 64) & 0x1FF) >> 7;
        var (dx, dy) = dir switch
        {
            0 => (0, 1),
            1 => (1, 0),
            2 => (0, -1),
            _ => (-1, 0),
        };
        var nx = motor.TileX + dx;
        var ny = motor.TileY + dy;

        if (!grid.InBounds(nx, ny))
            return;

        stairTriggerLatched = true;

        if (stairDir < 0)
            TriggerStairsUp(new(nx, ny));
        else
            TriggerStairsDown(new(nx, ny));
    }

    /// <summary>Returns whether a stair transition can reload a dungeon floor in-place rather than exiting.</summary>
    public bool CanPerformInPlaceFloorChange(LevelTransitionKind kind)
    {
        if (kind == LevelTransitionKind.StairsUp)
            return session.Geography.Place.CurrentFloorLevel > 0;

        if (kind == LevelTransitionKind.StairsDown)
        {
            return (session.State.Save.Meta.SavedLevelFlags & LevelDoorRules.LevelFlagNoDescend) == 0
                && session.Geography.Place.CurrentFloorLevel + 1 < ResolveMaxFloorCount();
        }

        return false;
    }

    /// <summary>Triggers ascending stairs or exiting floor 0 to the overworld, outside, or Travel Map.</summary>
    public bool TriggerStairsUp(Vec2i stairTile)
    {
        if (session.Geography.Place.CurrentFloorLevel > 0)
        {
            doorState.PendingTransition = LevelTransitionRequest.Simple(LevelTransitionKind.StairsUp, stairTile);
            return true;
        }

        return TriggerFloorExit(stairTile);
    }

    /// <summary>Triggers descending stairs or exiting the bottom floor of an inverted dungeon.</summary>
    public bool TriggerStairsDown(Vec2i stairTile)
    {
        if ((session.State.Save.Meta.SavedLevelFlags & LevelDoorRules.LevelFlagNoDescend) != 0)
            return false;

        if (session.Geography.Place.CurrentFloorLevel + 1 >= ResolveMaxFloorCount())
            return TriggerFloorExit(stairTile);

        doorState.PendingTransition = LevelTransitionRequest.Simple(LevelTransitionKind.StairsDown, stairTile);
        return true;
    }

    private bool TriggerFloorExit(Vec2i stairTile)
    {
        if (grid.Meta.AreaKind == ArenaAreaKind.StartDungeon)
        {
            doorState.PendingTransition = LevelTransitionRequest.Simple(LevelTransitionKind.ExitToOverworld, stairTile);
            return true;
        }

        if (grid.Meta.AreaKind == ArenaAreaKind.Interior)
        {
            doorState.PendingTransition = LevelTransitionRequest.Simple(LevelTransitionKind.ExitBuilding, stairTile);
            return true;
        }

        if (grid.Meta.AreaKind != ArenaAreaKind.Dungeon)
            return false;

        var returnToWild = (session.State.Flags.GameFlags & LevelDoorRules.GameFlagWildDungeon) != 0
            || (session.Geography.Outdoor.AreaKind == ArenaAreaKind.Wilderness && session.Geography.Outdoor.MifName.Length > 0);
        doorState.PendingTransition = LevelTransitionRequest.Simple(
            returnToWild ? LevelTransitionKind.ExitBuilding : LevelTransitionKind.OpenTravelMap,
            stairTile);
        return true;
    }

    private void HandleTriggerText(Vec2i tile, string rawText)
    {
        if (string.IsNullOrEmpty(rawText))
            return;

        var playerName = session.Player.Identity.Name;
        var tag = rawText[0];

        if (tag == '+')
        {
            HandleSpecialTriggerText(tile, rawText, playerName);
            return;
        }

        if (tag == '^')
        {
            if (LevelDoorRules.TryParseRiddleText(tile, rawText, playerName, out var riddle))
            {
                motor.Messages.ClearLevelText();
                doorState.PendingRiddle = riddle;
            }

            return;
        }

        if (tag == '~')
        {
            grid.Annotations.FiredTriggers.Add(tile);
            ShowExpandedTriggerText(tile, rawText[1..], playerName);
            return;
        }

        ShowExpandedTriggerText(tile, rawText, playerName);
    }

    private void HandleSpecialTriggerText(Vec2i tile, string rawText, string playerName)
    {
        var code = LevelDoorRules.ParseSignedPrefixInt(rawText, 1, out var nextPos);

        if (code != LevelDoorRules.SpecialTriggerTextCode)
            return;

        var crIdx = rawText.IndexOf('\r', Math.Min(nextPos, rawText.Length));
        var body = crIdx >= 0 && crIdx + 1 < rawText.Length ? rawText[(crIdx + 1)..] : string.Empty;
        grid.Annotations.FiredTriggers.Add(tile);
        ShowExpandedTriggerText(tile, body, playerName);
    }

    private void ShowExpandedTriggerText(Vec2i tile, string body, string playerName)
    {
        var expanded = LevelDoorRules.ExpandLevelText(body, playerName);

        if (expanded.Length > 0)
            motor.Messages.ShowLevelText(expanded, tile);
    }

    private void PlayTriggerSound(Vec2i tile, int soundId, bool clearedToSentinel)
    {
        var inf = grid.Meta.Inf;

        if (inf == null || inf.Sounds.Count == 0)
            return;

        var center = LevelDoorRules.TileCenter(tile.X, tile.Y);
        string? assetName = null;

        for (var i = 0; i < inf.Sounds.Count; i++)
        {
            if (inf.Sounds[i].SoundId == soundId)
            {
                assetName = inf.Sounds[i].AssetName;
                break;
            }
        }

        if (assetName == null && (uint)soundId < (uint)inf.Sounds.Count)
            assetName = inf.Sounds[soundId].AssetName;

        if (assetName == null)
            return;

        if (clearedToSentinel)
            sounds.EnqueueSpatial(assetName, center, 0.90f, LevelSoundQueue.AutoPriority, soundId, 0xFFFE);
        else sounds.EnqueueAtPlayer(assetName, center, 0.90f, LevelSoundQueue.AutoPriority, soundId);
    }

    private int ResolveMaxFloorCount()
    {
        if (cachedMaxFloors > 0)
            return cachedMaxFloors;

        if (content.IsLoaded
            && !string.IsNullOrWhiteSpace(session.Geography.Location.ActiveMifName)
            && content.Archive.TryReadAllBytes(session.Geography.Location.ActiveMifName, out var mifBytes))
        {
            cachedMaxFloors = Math.Max(1, MifMap.Parse(mifBytes).Levels.Count);
            return cachedMaxFloors;
        }

        cachedMaxFloors = grid.Meta.AreaKind == ArenaAreaKind.Dungeon ? 4 : 1;
        return cachedMaxFloors;
    }

    private static int FindTriggerAtTile(List<MifTrigger> triggers, Vec2i pt)
    {
        for (var i = 0; i < triggers.Count; i++)
        {
            if (triggers[i].X == pt.X && triggers[i].Y == pt.Y)
                return i;
        }

        return -1;
    }
}
