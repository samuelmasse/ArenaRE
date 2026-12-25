namespace ArenaRE;

/// <summary>Facade coordinating voxel doors, lockpicking, *MENU building transit, step-on triggers, riddles, and stairs.</summary>
[Level]
public class LevelDoorSystem(
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelDoorState doorState,
    LevelLockService locks,
    LevelDoorAnimator animator,
    LevelBuildingMenuDispatch transit,
    LevelFloorTriggerService triggers,
    LevelLootLockInteract lootInteract)
{
    /// <summary>Gets whether pilfering / lockpicking is currently armed.</summary>
    public bool IsPilferingArmed => locks.IsPilferingArmed;

    /// <summary>Gets whether a floor, interior, gate, or shop transition is pending.</summary>
    public bool HasPendingTransition => doorState.PendingTransition.HasValue;

    /// <summary>Gets whether a key-unlocked door is waiting to open once its key modal closes.</summary>
    public bool HasPendingKeyDoorOpen => doorState.PendingKeyDoorOpen.HasValue;

    /// <summary>Gets or sets the active 3D detail-ring reach used when stepping doors.</summary>
    public int DetailRings
    {
        get => animator.DetailRings;
        set => animator.DetailRings = value;
    }

    /// <summary>Gets or sets active Open spell power awaiting a door or building lock.</summary>
    public int OpenSpellPower
    {
        get => doorState.OpenSpellPower;
        set => doorState.OpenSpellPower = value;
    }

    /// <summary>Gets or sets the last fired step-on floor trigger text ID (-1 when off a trigger square).</summary>
    public int LastTriggerTextId
    {
        get => doorState.LastTriggerTextId;
        set => doorState.LastTriggerTextId = value;
    }

    /// <summary>Gets or sets the last fired step-on floor trigger sound ID (-1 when off a trigger square).</summary>
    public int LastTriggerSoundId
    {
        get => doorState.LastTriggerSoundId;
        set => doorState.LastTriggerSoundId = value;
    }

    /// <summary>Maps an interior building kind code to its corresponding <see cref="ArenaShopKind"/>.</summary>
    public static ArenaShopKind BuildingKindToShopKind(int buildingKind) =>
        LevelDoorRules.BuildingKindToShopKind(buildingKind);

    /// <summary>Returns whether a stair transition can reload a dungeon floor in-place rather than exiting.</summary>
    public bool CanPerformInPlaceFloorChange(LevelTransitionKind kind) => triggers.CanPerformInPlaceFloorChange(kind);

    /// <summary>Gets and clears any pending floor, interior, gate, or shop transition.</summary>
    public LevelTransitionRequest? ConsumePendingTransition()
    {
        var req = doorState.PendingTransition;
        doorState.PendingTransition = null;
        return req;
    }

    /// <summary>Gets and clears any pending riddle prompt triggered by stepping onto a riddle square.</summary>
    public RiddlePromptState? ConsumePendingRiddle()
    {
        var riddle = doorState.PendingRiddle;
        doorState.PendingRiddle = null;
        return riddle;
    }

    /// <summary>Gets and clears any pending key pickup or unlock modal message.</summary>
    public string? ConsumePendingModalMessage()
    {
        var msg = doorState.PendingModalMessage;
        doorState.PendingModalMessage = null;
        return msg;
    }

    /// <summary>Opens any door whose key-unlock modal was just dismissed.</summary>
    public void CompletePendingKeyDoorOpen() => animator.CompletePendingKeyDoorOpen();

    /// <summary>Gets and clears whether a witnessed break-in triggered a city guard alert.</summary>
    public bool ConsumePendingGuardAlert() => locks.ConsumePendingGuardAlert();

    /// <summary>Gets and clears whether a wall trigger dispatched during the current tick.</summary>
    public bool ConsumeWallTriggerDispatched()
    {
        var dispatched = doorState.WallTriggerDispatched;
        doorState.WallTriggerDispatched = false;
        return dispatched;
    }

    /// <summary>Arms pilfering/lockpicking mode.</summary>
    public void ArmPilfering() => locks.ArmPilfering();

    /// <summary>Disarms pilfering/lockpicking mode.</summary>
    public void DisarmLockpick() => locks.DisarmLockpick();

    /// <summary>Evaluates lockpick probability and d100 roll against <paramref name="lockLevel"/>.</summary>
    public LockpickRollResult RollLockpick(int lockLevel) => locks.RollLockpick(lockLevel);

    /// <summary>Formats the key pickup or door-unlock message.</summary>
    public string FormatKeyMessage(int keyId, bool isFound) => locks.FormatKeyMessage(keyId, isFound);

    /// <summary>Formats the 3D building interior .MIF filename for <paramref name="buildingKind"/>.</summary>
    public string FormatInteriorFilename(int buildingKind, int variantIndex) =>
        transit.FormatInteriorFilename(buildingKind, variantIndex);

    /// <summary>Returns whether building <paramref name="buildingKind"/> is currently closed.</summary>
    public bool IsBuildingClosed(int buildingKind) => transit.IsBuildingClosed(buildingKind);

    /// <summary>Dispatches a *MENU wall trigger at (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool DispatchWallTrigger(int tx, int ty, ushort wall) => transit.DispatchWallTrigger(tx, ty, wall);

    /// <summary>Handles a screen-picked door click at (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool TryInteractDoorAt(int tx, int ty)
    {
        if (!grid.InBounds(tx, ty) || Math.Abs(motor.TileX - tx) >= 2 || Math.Abs(motor.TileY - ty) >= 2)
            return false;

        var wall = grid.GetWall(tx, ty);
        return LevelVoxelGrid.ClassifyWall(wall) == VoxelWallKind.Door
            && (transit.DispatchWallTrigger(tx, ty, wall) || animator.InteractDoor(tx, ty, wall));
    }

    /// <summary>Handles a screen-picked wall or door click at (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public bool TryInteractWallAt(int tx, int ty)
    {
        if (!grid.InBounds(tx, ty) || !LevelDoorRules.WithinTriggerDistance(motor.Position, tx, ty))
            return false;

        var wall = grid.GetWall(tx, ty);
        var kind = LevelVoxelGrid.ClassifyWall(wall);

        if (kind == VoxelWallKind.Door)
            return transit.DispatchWallTrigger(tx, ty, wall) || animator.InteractDoor(tx, ty, wall);

        if (kind is VoxelWallKind.SolidWall or VoxelWallKind.EdgeBarrier or VoxelWallKind.Fence or VoxelWallKind.DiagonalWall)
            return transit.DispatchWallTrigger(tx, ty, wall);

        return false;
    }

    /// <summary>Handles static-flat interaction for keepers, palace rulers, dungeon mounds, and boats.</summary>
    public bool TryInteractFlatAt(int tx, int ty, int flatIdx)
    {
        if (!grid.InBounds(tx, ty))
            return false;

        if (transit.TryInteractFlat(tx, ty, flatIdx))
            return true;

        var inf = grid.Meta.Inf;

        if (grid.Meta.AreaKind == ArenaAreaKind.Wilderness
            && inf != null
            && inf.ItemFlats.TryGetValue(LevelPlayerMotor.BoatFlatItemId, out var boatFlat)
            && (flatIdx == boatFlat || flatIdx == ((boatFlat + 1) & 0xFF)))
        {
            motor.IsInBoat = true;
            grid.SetWall(tx, ty, 0);
            motor.ShowMessage("You board the boat.", 45);
            return true;
        }

        return false;
    }

    /// <summary>Attempts to unlock a locked chest loot pile via Open spell or armed lockpick.</summary>
    public bool TryUnlockChestAt(EntMutIdx lootEnt, LootPileData pile) => lootInteract.TryUnlockChestAt(lootEnt, pile);

    /// <summary>Collects a key from a floor/ledge loot pile at <paramref name="tile"/>.</summary>
    public bool TryCollectKeyPileAt(Vec2i tile) => lootInteract.TryCollectKeyPileAt(tile);

    /// <summary>Awards a dungeon key carried on a creature corpse mark and formats its pickup message.</summary>
    public string CollectCorpseKeyMark(byte keyId) => lootInteract.CollectCorpseKeyMark(keyId);

    /// <summary>Relocates a special (+123) creature mark trigger onto the player's current tile.</summary>
    public void RelocateCorpseTriggerMark(int triggerIndex, Vec2i playerTile) =>
        lootInteract.RelocateCorpseTriggerMark(triggerIndex, playerTile);

    /// <summary>Attempts to interact with the tile or interior keeper directly ahead of the player.</summary>
    public bool TryInteractAhead()
    {
        var (fx, fy) = motor.GetForwardVector();
        var tx = (motor.Position.X + (int)Math.Round(fx * 116.0)) >> 7;
        var ty = (motor.Position.Y + (int)Math.Round(fy * 116.0)) >> 7;

        if (!grid.InBounds(tx, ty))
            return false;

        var wall = grid.GetWall(tx, ty);
        var kind = LevelVoxelGrid.ClassifyWall(wall);

        if (kind == VoxelWallKind.Door)
            return transit.DispatchWallTrigger(tx, ty, wall) || animator.InteractDoor(tx, ty, wall);

        if (kind == VoxelWallKind.FlatSprite && transit.TryInteractFlat(tx, ty, wall & 0xFF))
            return true;

        if (kind is VoxelWallKind.SolidWall or VoxelWallKind.EdgeBarrier or VoxelWallKind.Fence or VoxelWallKind.DiagonalWall)
            return InteractSpecialWall(tx, ty, wall);

        return kind is VoxelWallKind.RaisedBlock or VoxelWallKind.Empty && TryInteractAcrossCounter(fx, fy, tx, ty);
    }

    /// <summary>Runs pre-render door stepping and step-on floor triggers before physics moves the player.</summary>
    public void StepPreRender()
    {
        animator.StepActiveDoors();
        triggers.CheckStepOnTriggers();
    }

    /// <summary>Rebuilds tracked active doors from open/animating door voxels in the grid.</summary>
    public void RebuildActiveDoorsFromGrid() => animator.RebuildActiveDoorsFromGrid();

    /// <summary>Resets transient door, trigger, and riddle state during an in-place floor change.</summary>
    public void ResetForInPlaceFloorChange() => triggers.ResetForInPlaceFloorChange();

    /// <summary>Steps active door animations, step-on TRIG chunks, and stair walk-in.</summary>
    public void StepTick() => StepTick(true);

    /// <summary>Steps stair walk-in and optionally active doors and step-on TRIG chunks.</summary>
    public void StepTick(bool stepDoorsAndTriggers)
    {
        if (stepDoorsAndTriggers)
        {
            animator.StepActiveDoors();
            triggers.CheckStepOnTriggers();
        }

        triggers.CheckStairWalkIn();
    }

    /// <summary>Evaluates a player's answer to a riddle prompt and unlocks tagged doors.</summary>
    public RiddleSubmitResult SubmitRiddleAnswer(RiddlePromptState riddle, string answer)
    {
        var candidate = answer.Trim();
        var matched = false;

        for (var i = 0; i < riddle.AcceptedAnswers.Count; i++)
        {
            if (string.Equals(candidate, riddle.AcceptedAnswers[i], StringComparison.OrdinalIgnoreCase))
            {
                matched = true;
                break;
            }
        }

        var fixedStartY = riddle.ShownTextHeightPx > 0 ? Math.Max(0, 146 - riddle.ShownTextHeightPx) : (int?)null;

        if (matched)
        {
            var unlocked = animator.UnlockRiddleDoors(riddle.RightLockTag);
            grid.Annotations.FiredTriggers.Add(riddle.Tile);

            if (riddle.CorrectText.Length > 0)
                motor.Messages.ShowLevelText(riddle.CorrectText, riddle.Tile, 40, fixedStartY);
            else
                motor.Messages.ClearLevelText();

            return new(true, riddle.CorrectText, unlocked);
        }

        var penaltyUnlocked = animator.UnlockRiddleDoors(riddle.WrongLockTag);

        if (riddle.WrongText.Length > 0)
            motor.Messages.ShowLevelText(riddle.WrongText, riddle.Tile, 40, fixedStartY);
        else
            motor.Messages.ClearLevelText();

        return new(false, riddle.WrongText, penaltyUnlocked);
    }

    private bool TryInteractAcrossCounter(double fx, double fy, int nearTx, int nearTy)
    {
        var farTx = (motor.Position.X + (int)Math.Round(fx * 212.0)) >> 7;
        var farTy = (motor.Position.Y + (int)Math.Round(fy * 212.0)) >> 7;

        if ((farTx == nearTx && farTy == nearTy) || !grid.InBounds(farTx, farTy))
            return false;

        var farWall = grid.GetWall(farTx, farTy);
        var farKind = LevelVoxelGrid.ClassifyWall(farWall);

        if (farKind == VoxelWallKind.FlatSprite && transit.TryInteractFlat(farTx, farTy, farWall & 0xFF))
            return true;

        if (!LevelDoorRules.WithinTriggerDistance(motor.Position, farTx, farTy))
            return false;

        if (farKind == VoxelWallKind.Door)
            return animator.InteractDoor(farTx, farTy, farWall);

        if (farKind is VoxelWallKind.SolidWall or VoxelWallKind.EdgeBarrier or VoxelWallKind.Fence)
            return InteractSpecialWall(farTx, farTy, farWall);

        return false;
    }

    private bool InteractSpecialWall(int tx, int ty, ushort wall)
    {
        var inf = grid.Meta.Inf;

        if (inf == null)
            return false;

        var texId = wall & 0x3F;
        var meta = inf.Metadata;

        if (texId == meta.LevelUpTextureId && meta.LevelUpTextureId >= 0)
            return triggers.TriggerStairsUp(new(tx, ty));

        if (texId == meta.LevelDownTextureId && meta.LevelDownTextureId >= 0)
            return triggers.TriggerStairsDown(new(tx, ty));

        return transit.DispatchWallTrigger(tx, ty, wall);
    }
}
