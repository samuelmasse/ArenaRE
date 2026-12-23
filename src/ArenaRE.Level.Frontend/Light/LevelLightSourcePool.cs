namespace ArenaRE;

/// <summary>Manages static level lights, player personal light radius, near-light spatial cache, and dynamic lights.</summary>
[Level]
public class LevelLightSourcePool(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelLightState state)
{
    /// <summary>Updates player personal light radius from base radius, active Light spell, torch bonus, and fog clamp.</summary>
    public int UpdatePlayerLightRadius()
    {
        ref var range = ref state.Range;
        var radius = LevelLightConstants.DefaultPlayerLightRadius + range.CustomTorchBonusRadius;

        if ((session.Player.Status.TimedSpellFlags & LevelLightConstants.TimedSpellFlagLight) != 0)
        {
            var strength = FindActiveLightSpellStrength();
            radius = Math.Max(radius, (strength << 8) + LevelLightConstants.SpellLightBaseRadius);
        }

        range.PlayerLightRadius = Math.Clamp(radius, 0, ushort.MaxValue);
        SyncPlayerLightSlot();
        return range.PlayerLightRadius;
    }

    /// <summary>Copies the active static level light table as packed <c>[x, y, radius, ...]</c> triples.</summary>
    public ushort[] CopyLevelLightsPacked()
    {
        var count = state.Lists.LevelLightCount;
        var packed = new ushort[count * 3];

        for (var i = 0; i < count; i++)
        {
            var light = state.Lists.LevelLights[i];
            packed[i * 3] = light.X;
            packed[i * 3 + 1] = light.Y;
            packed[i * 3 + 2] = light.Radius;
        }

        return packed;
    }

    /// <summary>Restores a previously captured static level light table and rebuilds the near-light cache.</summary>
    public void RestoreLevelLightsPacked(ReadOnlySpan<ushort> packed)
    {
        ref var lists = ref state.Lists;
        var count = Math.Min(packed.Length / 3, LevelLightConstants.MaxLevelLights);
        lists.LevelLightCount = count;

        for (var i = 0; i < count; i++)
            lists.LevelLights[i] = new(packed[i * 3], packed[i * 3 + 1], packed[i * 3 + 2]);

        state.Range.NearLightCoarseKey = LevelLightState.InvalidKey;
        RebuildNearLights(false);
    }

    /// <summary>Loads static level lights directly from level annotations without rescanning map flats.</summary>
    public void LoadStaticLightsOnly()
    {
        ref var lists = ref state.Lists;
        lists.LevelLightCount = 0;
        var mifLights = grid.Annotations.StaticLights;

        for (var i = 0; i < mifLights.Count && lists.LevelLightCount < LevelLightConstants.MaxLevelLights; i++)
        {
            var ml = mifLights[i];

            if (ml.Radius > 0)
                lists.LevelLights[lists.LevelLightCount++] = new((ushort)ml.X, (ushort)ml.Y, (ushort)ml.Radius);
        }

        state.Range.NearLightCoarseKey = LevelLightState.InvalidKey;
    }

    /// <summary>Rebuilds the static level light list from static lights and light-emitting flats across floor and wall planes.</summary>
    public void RebuildFlatLights(InfDescriptor? flatLightInfOverride)
    {
        LoadStaticLightsOnly();

        var flats = (flatLightInfOverride ?? grid.Meta.Inf)?.Flats;

        if (flats != null && flats.Count > 0)
            ScanFlatLights(flats);

        state.Range.NearLightCoarseKey = LevelLightState.InvalidKey;
    }

    /// <summary>Rebuilds the near-light spatial cache around the player using exact 5/8 radius scaling.</summary>
    public void RebuildNearLights(bool force)
    {
        SyncPlayerLightSlot();

        if (state.DayCycle.IsFullDaylight)
            return;

        ref var lists = ref state.Lists;
        var px = state.Camera.HasCameraLightPosOverride ? state.Camera.CameraLightX : (ushort)motor.Position.X;
        var py = state.Camera.HasCameraLightPosOverride ? state.Camera.CameraLightY : (ushort)motor.Position.Y;
        var coarseKey = (ushort)((px >> 9) + (py >> 9));

        if (!force && state.Range.NearLightCoarseKey == coarseKey)
            return;

        state.Range.NearLightCoarseKey = coarseKey;
        lists.NearLightCount = 1;
        var reach = state.Range.LightReach;

        for (var i = 0; i < lists.LevelLightCount && lists.NearLightCount < LevelLightConstants.MaxNearLights; i++)
        {
            var src = lists.LevelLights[i];

            if (LevelLightMath.ApproxLightDistance(src.X, src.Y, px, py) < reach)
            {
                var quarter = (ushort)(src.Radius >> 2);
                var scaledRadius = (ushort)(src.Radius - quarter - (quarter >> 1));
                lists.NearLights[lists.NearLightCount++] = new(src.X, src.Y, scaledRadius);
            }
        }
    }

    /// <summary>Allocates a transient dynamic moving light slot and packs active moving lights.</summary>
    public int AddDynamicLight(int worldX, int worldY, int radius)
    {
        var slots = state.Lists.MovingLightSlots;

        for (var slot = 0; slot < LevelLightConstants.MaxMovingLightSlots; slot++)
        {
            if (slots[slot].X != LevelLightState.MovingSlotFreeX)
                continue;

            var safeX = (ushort)worldX;

            if (safeX == LevelLightState.MovingSlotFreeX)
                safeX = 0x8001;

            slots[slot] = new(safeX, (ushort)worldY, (ushort)Math.Clamp(radius, 0, ushort.MaxValue));
            PackMovingLights();
            return slot;
        }

        return -1;
    }

    /// <summary>Updates position and radius of an active dynamic light slot.</summary>
    public void UpdateDynamicLight(int slot, int worldX, int worldY, int radius)
    {
        var slots = state.Lists.MovingLightSlots;

        if ((uint)slot >= LevelLightConstants.MaxMovingLightSlots || slots[slot].X == LevelLightState.MovingSlotFreeX)
            return;

        var safeX = (ushort)worldX;

        if (safeX == LevelLightState.MovingSlotFreeX)
            safeX = 0x8001;

        slots[slot] = new(safeX, (ushort)worldY, (ushort)Math.Clamp(radius, 0, ushort.MaxValue));
        PackMovingLights();
    }

    /// <summary>Frees a dynamic light slot and repacks active moving lights.</summary>
    public void RemoveDynamicLight(int slot)
    {
        if ((uint)slot >= LevelLightConstants.MaxMovingLightSlots)
            return;

        state.Lists.MovingLightSlots[slot] = new(LevelLightState.MovingSlotFreeX, 0, 0);
        PackMovingLights();
    }

    /// <summary>Clears all 32 dynamic transient moving light slots.</summary>
    public void ClearDynamicLights()
    {
        ref var lists = ref state.Lists;

        for (var i = 0; i < LevelLightConstants.MaxMovingLightSlots; i++)
            lists.MovingLightSlots[i] = new(LevelLightState.MovingSlotFreeX, 0, 0);

        lists.PackedMovingLightCount = 0;
    }

    /// <summary>Compacts all occupied dynamic light slots into the packed moving light list.</summary>
    public void PackMovingLights()
    {
        ref var lists = ref state.Lists;
        lists.PackedMovingLightCount = 0;

        for (var slot = 0; slot < LevelLightConstants.MaxMovingLightSlots; slot++)
        {
            var entry = lists.MovingLightSlots[slot];

            if (entry.X != LevelLightState.MovingSlotFreeX)
                lists.PackedMovingLights[lists.PackedMovingLightCount++] = entry;
        }
    }

    /// <summary>Refreshes slot 0 of the near-light list with the active player or camera eye light.</summary>
    public void SyncPlayerLightSlot()
    {
        var px = state.Camera.HasCameraLightPosOverride ? state.Camera.CameraLightX : (ushort)motor.Position.X;
        var py = state.Camera.HasCameraLightPosOverride ? state.Camera.CameraLightY : (ushort)motor.Position.Y;
        var radius = (ushort)Math.Clamp(state.Range.PlayerLightRadius, 0, ushort.MaxValue);
        ref var lists = ref state.Lists;
        lists.NearLights[0] = new(px, py, radius);

        if (lists.NearLightCount < 1)
            lists.NearLightCount = 1;
    }

    private void ScanFlatLights(IReadOnlyList<InfFlatEntry> flats)
    {
        ref var lists = ref state.Lists;
        var width = Math.Clamp(grid.Meta.MapSize.X, 1, LevelVoxelGrid.GridDim);
        var height = Math.Clamp(grid.Meta.MapSize.Y, 1, LevelVoxelGrid.GridDim);
        var floorPlane = grid.FloorPlane;
        var wallPlane = grid.WallPlane;

        for (var row = 0; row < height && lists.LevelLightCount < LevelLightConstants.MaxLevelLights; row++)
        {
            var worldY = (ushort)(row * LevelVoxelGrid.TileUnits + LevelVoxelGrid.TileHalfUnits);
            var rowBase = row * LevelVoxelGrid.GridDim;

            for (var col = 0; col < width && lists.LevelLightCount < LevelLightConstants.MaxLevelLights; col++)
            {
                var flatIndex = ResolveLightFlatIndex(floorPlane[rowBase + col], wallPlane[rowBase + col]);

                if ((uint)flatIndex >= (uint)flats.Count)
                    continue;

                var lightByte = flats[flatIndex].LightRadius;

                if (lightByte == 0)
                    continue;

                var worldX = (ushort)(col * LevelVoxelGrid.TileUnits + LevelVoxelGrid.TileHalfUnits);
                lists.LevelLights[lists.LevelLightCount++] = new(worldX, worldY, (ushort)(lightByte << 8));
            }
        }
    }

    private static int ResolveLightFlatIndex(ushort floorWord, ushort wallWord)
    {
        var floorFlat = (byte)(floorWord & 0xFF);

        if (floorFlat != 0)
            return floorFlat - 1;

        return (wallWord >> 8) == LevelLightConstants.WallFlatMarker ? wallWord & 0xFF : -1;
    }

    private int FindActiveLightSpellStrength()
    {
        var effects = session.Player.Attributes.ActiveEffects;
        var bestStrength = 0;

        for (var i = 0; i < effects.Length; i++)
        {
            var slot = effects[i];

            if (!slot.Identity.IsActive)
                continue;

            var isLight = (slot.Identity.Flags & LevelLightConstants.TimedSpellFlagLight) != 0 || slot.Identity.EffectKind == 8;

            if (isLight)
                bestStrength = Math.Max(bestStrength, Math.Max(1, (int)slot.Identity.SubKind));
        }

        return bestStrength > 0 ? bestStrength : 1;
    }
}
