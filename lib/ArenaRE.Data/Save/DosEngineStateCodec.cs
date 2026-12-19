namespace ArenaRE;

/// <summary>Decodes and encodes the 0x0DE7-byte DOS SAVEGAME engine level-state block.</summary>
public static class DosEngineStateCodec
{
    private const int MaxLevelLights = 256;
    private const int MaxTargets = 64;
    private const int MovingLightWords = 96;
    private const int TempWallWords = 32;
    private const int SoundSlotBytes = 64;

    private const int EngWeatherType = 0x001;
    private const int EngCurrentFloor = 0x002;
    private const int EngLevelOverride = 0x003;
    private const int EngMovingLightSlots = 0x004;
    private const int EngLevelLightCount = 0x186;
    private const int EngLevelLights = 0x188;
    private const int EngLevelName = 0x78C;
    private const int EngSavedInfName = 0x7AD;
    private const int EngTempWalls = 0x7BA;
    private const int EngMifHeader = 0x83A;
    private const int EngMapWidth = 0x84F;
    private const int EngMapDepth = 0x851;
    private const int EngLevelFile = 0x877;
    private const int EngFlatBase = 0x886;
    private const int EngWalkSpeed = 0x888;
    private const int EngTurnSpeed = 0x88A;
    private const int EngDrawReach = 0x88C;
    private const int EngLightReach = 0x88E;
    private const int EngMapFlags = 0x890;
    private const int EngLevelFlags = 0x892;
    private const int EngViewClipRect = 0x894;
    private const int EngPaletteDefaults = 0x8B4;
    private const int EngPlayerX = 0x8C8;
    private const int EngPlayerZ = 0x8CA;
    private const int EngPlayerY = 0x8CC;
    private const int EngViewCenterX = 0x8CE;
    private const int EngHorizonY = 0x8D0;
    private const int EngPlayerHeading = 0x8D2;
    private const int EngNearLightCount = 0x8D4;
    private const int EngNearLight0 = 0x8D6;
    private const int EngLocksTable = 0xB1C;
    private const int EngLockCount = 0xBDC;
    private const int EngTargetsTable = 0xBDD;
    private const int EngTargetCount = 0xC5D;
    private const int EngTriggersTable = 0xC5E;
    private const int EngTriggerCount = 0xD5E;
    private const int EngSoundSlots = 0xD5F;
    private const int EngLightRowLimit = 0xDDF;
    private const int EngLightRowDark = 0xDE1;
    private const int EngLightRowFar = 0xDE3;
    private const int EngNearLightKey = 0xDE5;

    private const ushort ClassicMapFlagActive = 0x0002;
    private const ushort ClassicLevelFlagActive = 0x0442;
    private const ushort LevelFlagFogActive = 0x0020;
    private const int EngFogFillColorOffset = EngPaletteDefaults + 10;
    private const int EngBackgroundColorOffset = EngPaletteDefaults + 11;
    private const ushort ClassicFlatBase = 0x001C;
    private const ushort ClassicViewRight = 319;
    private const ushort ClassicViewBottom = 146;
    private const ushort ClassicViewCenterX = 159;
    private const ushort ClassicHorizonY = 73;

    private static ReadOnlySpan<byte> ClassicPaletteDefaultBytes =>
        [0x05, 0xFF, 0xFF, 0xFF, 0x06, 0x0E, 0x0F, 0xFF, 0x00, 0x01, 0x70, 0x70, 0xFF, 0x0E, 0x0F, 0xFF];

    /// <summary>Decodes the 0x0DE7-byte engine state block into level metadata, pose, lights, locks, targets, and triggers.</summary>
    public static DosSaveEngineLevelData Read(ReadOnlySpan<byte> eng)
    {
        var mapSize = new Vec2i(
            BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngMapWidth, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngMapDepth, 2)));
        var playerPos = new Vec3i(
            BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngPlayerX, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngPlayerY, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngPlayerZ, 2)));
        var pose = new DosSaveEnginePose(
            playerPos,
            BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngPlayerHeading, 2)),
            mapSize,
            BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngMapFlags, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngLevelFlags, 2)));

        return new(
            eng[EngWeatherType],
            eng[EngCurrentFloor],
            DosGameStateCodec.ReadNullAscii(eng.Slice(EngSavedInfName, 13)),
            pose,
            ReadLocks(eng),
            ReadTriggers(eng),
            ReadViewData(eng));
    }

    /// <summary>Encodes structured engine level state into a classic-compatible 0x0DE7-byte DOS SAVEGAME buffer.</summary>
    public static byte[] Write(DosSaveEngineLevelData data)
    {
        var eng = new byte[DosSaveCodec.EngineLevelStateBytes];
        WriteClassicDefaults(eng);

        eng[EngWeatherType] = data.WeatherType;
        eng[EngCurrentFloor] = data.CurrentFloor;

        if (!string.IsNullOrEmpty(data.InfName))
            DosGameStateCodec.WriteNullAscii(data.InfName, eng.AsSpan(EngSavedInfName, 13));

        WritePoseAndView(eng, data.Pose, data.View);
        WriteAnnotations(eng, data.Locks, data.View.Targets, data.Triggers);
        return eng;
    }

    private static DosSaveEngineViewData ReadViewData(ReadOnlySpan<byte> eng)
    {
        var lights = ReadLights(eng);
        var targets = ReadTargets(eng);
        var mifHeader = eng.Slice(EngMifHeader, DosSaveEngineViewData.MifHeaderBytes).ToArray();
        var nearCount = BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngNearLightCount, 2));
        var playerLightRadius = nearCount > 0
            ? BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngNearLight0 + 4, 2))
            : DosSaveEngineLimits.Default.PlayerLightRadius;
        var limits = new DosSaveEngineLimits(
            BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngWalkSpeed, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngTurnSpeed, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngDrawReach, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngLightReach, 2)),
            playerLightRadius);
        return new(
            DosGameStateCodec.ReadNullAscii(eng.Slice(EngLevelName, 33)),
            DosGameStateCodec.ReadNullAscii(eng.Slice(EngLevelFile, 13)),
            mifHeader,
            limits,
            lights,
            targets);
    }

    private static List<MifLight> ReadLights(ReadOnlySpan<byte> eng)
    {
        var count = Math.Min((int)BinaryPrimitives.ReadUInt16LittleEndian(eng.Slice(EngLevelLightCount, 2)), MaxLevelLights);
        var lights = new List<MifLight>(count);

        for (var i = 0; i < count; i++)
        {
            var src = eng.Slice(EngLevelLights + i * 6, 6);
            lights.Add(new(
                BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(0, 2)),
                BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(2, 2)),
                BinaryPrimitives.ReadUInt16LittleEndian(src.Slice(4, 2))));
        }

        return lights;
    }

    private static List<MifLock> ReadLocks(ReadOnlySpan<byte> eng)
    {
        var lockCount = Math.Min((int)eng[EngLockCount], DosSaveCodec.StatesMaxLocks);
        var locks = new List<MifLock>(lockCount);

        for (var i = 0; i < lockCount; i++)
        {
            var l = eng.Slice(EngLocksTable + i * 3, 3);
            locks.Add(new(l[0], l[1], l[2]));
        }

        return locks;
    }

    private static List<Vec2i> ReadTargets(ReadOnlySpan<byte> eng)
    {
        var count = Math.Min((int)eng[EngTargetCount], MaxTargets);
        var targets = new List<Vec2i>(count);

        for (var i = 0; i < count; i++)
        {
            var t = eng.Slice(EngTargetsTable + i * 2, 2);
            targets.Add(new(t[0], t[1]));
        }

        return targets;
    }

    private static List<MifTrigger> ReadTriggers(ReadOnlySpan<byte> eng)
    {
        var triggerCount = Math.Min((int)eng[EngTriggerCount], DosSaveCodec.StatesMaxTriggers);
        var triggers = new List<MifTrigger>(triggerCount);

        for (var i = 0; i < triggerCount; i++)
        {
            var t = eng.Slice(EngTriggersTable + i * 4, 4);
            triggers.Add(new(t[0], t[1], (sbyte)t[2], (sbyte)t[3]));
        }

        return triggers;
    }

    private static void WriteClassicDefaults(Span<byte> eng)
    {
        eng[EngLevelOverride] = 0xFF;

        for (var i = 0; i < MovingLightWords; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngMovingLightSlots + i * 2, 2), 0x8000);

        for (var i = 0; i < TempWallWords; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngTempWalls + i * 2, 2), 0xFFFF);

        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngFlatBase, 2), ClassicFlatBase);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngViewClipRect, 2), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngViewClipRect + 2, 2), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngViewClipRect + 4, 2), ClassicViewRight);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngViewClipRect + 6, 2), ClassicViewBottom);
        ClassicPaletteDefaultBytes.CopyTo(eng.Slice(EngPaletteDefaults, ClassicPaletteDefaultBytes.Length));
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngViewCenterX, 2), ClassicViewCenterX);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngHorizonY, 2), ClassicHorizonY);
        eng.Slice(EngSoundSlots, SoundSlotBytes).Fill(0xFF);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngLightRowLimit, 2), 14);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngLightRowDark, 2), 13);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngLightRowFar, 2), 14);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngNearLightKey, 2), 0xFFFF);
    }

    private static void WritePoseAndView(Span<byte> eng, DosSaveEnginePose pose, DosSaveEngineViewData view)
    {
        var defaults = DosSaveEngineLimits.Default;
        var lim = view.Limits;
        var walkSpeed = lim.DefaultWalkSpeed > 0 ? lim.DefaultWalkSpeed : defaults.DefaultWalkSpeed;
        var turnSpeed = lim.TurnSpeed > 0 ? lim.TurnSpeed : defaults.TurnSpeed;
        var drawReach = lim.DrawReach > 0 ? lim.DrawReach : defaults.DrawReach;
        var lightReach = lim.LightReach > 0 ? lim.LightReach : defaults.LightReach;
        var playerRadius = lim.PlayerLightRadius > 0 ? lim.PlayerLightRadius : defaults.PlayerLightRadius;

        WriteLights(eng, view.LevelLights);
        DosGameStateCodec.WriteNullAscii(view.LevelName, eng.Slice(EngLevelName, 33));
        DosGameStateCodec.WriteNullAscii(view.LevelFile, eng.Slice(EngLevelFile, 13));

        if (view.MifHeader is { Length: > 0 } hdr)
            hdr.AsSpan(0, Math.Min(DosSaveEngineViewData.MifHeaderBytes, hdr.Length)).CopyTo(eng.Slice(EngMifHeader));

        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngMapWidth, 2), (ushort)Math.Clamp(pose.MapSize.X, 0, ushort.MaxValue));
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngMapDepth, 2), (ushort)Math.Clamp(pose.MapSize.Y, 0, ushort.MaxValue));
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngWalkSpeed, 2), walkSpeed);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngTurnSpeed, 2), turnSpeed);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngDrawReach, 2), drawReach);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngLightReach, 2), lightReach);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngMapFlags, 2), (ushort)(pose.MapFlags | ClassicMapFlagActive));
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngLevelFlags, 2), (ushort)(pose.LevelFlags | ClassicLevelFlagActive));

        if ((pose.LevelFlags & LevelFlagFogActive) != 0)
        {
            eng[EngFogFillColorOffset] = LightTable.FogFillColor;
            eng[EngBackgroundColorOffset] = LightTable.FogFillColor;
        }

        var px = (ushort)pose.PlayerPos.X;
        var py = (ushort)pose.PlayerPos.Y;
        var pz = (ushort)pose.PlayerPos.Z;
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngPlayerX, 2), px);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngPlayerZ, 2), pz);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngPlayerY, 2), py);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngPlayerHeading, 2), (ushort)(pose.PlayerHeading & 0x1FF));

        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngNearLightCount, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngNearLight0, 2), px);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngNearLight0 + 2, 2), py);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngNearLight0 + 4, 2), playerRadius);
    }

    private static void WriteLights(Span<byte> eng, List<MifLight>? lights)
    {
        if (lights == null || lights.Count == 0)
            return;

        var count = Math.Min(lights.Count, MaxLevelLights);
        BinaryPrimitives.WriteUInt16LittleEndian(eng.Slice(EngLevelLightCount, 2), (ushort)count);

        for (var i = 0; i < count; i++)
        {
            var lt = lights[i];
            var dst = eng.Slice(EngLevelLights + i * 6, 6);
            BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(0, 2), (ushort)Math.Clamp(lt.X, 0, ushort.MaxValue));
            BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(2, 2), (ushort)Math.Clamp(lt.Y, 0, ushort.MaxValue));
            BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(4, 2), (ushort)Math.Clamp(lt.Radius, 0, ushort.MaxValue));
        }
    }

    private static void WriteAnnotations(
        Span<byte> eng,
        List<MifLock> locks,
        List<Vec2i>? targets,
        List<MifTrigger> triggers)
    {
        var lockCount = Math.Min(locks.Count, DosSaveCodec.StatesMaxLocks);
        eng[EngLockCount] = (byte)lockCount;

        for (var i = 0; i < lockCount; i++)
        {
            var l = locks[i];
            var dst = eng.Slice(EngLocksTable + i * 3, 3);
            dst[0] = (byte)l.X;
            dst[1] = (byte)l.Y;
            dst[2] = (byte)l.LockLevel;
        }

        if (targets != null)
        {
            var targetCount = Math.Min(targets.Count, MaxTargets);
            eng[EngTargetCount] = (byte)targetCount;

            for (var i = 0; i < targetCount; i++)
            {
                var pt = targets[i];
                var dst = eng.Slice(EngTargetsTable + i * 2, 2);
                dst[0] = (byte)pt.X;
                dst[1] = (byte)pt.Y;
            }
        }

        var triggerCount = Math.Min(triggers.Count, DosSaveCodec.StatesMaxTriggers);
        eng[EngTriggerCount] = (byte)triggerCount;

        for (var i = 0; i < triggerCount; i++)
        {
            var t = triggers[i];
            var dst = eng.Slice(EngTriggersTable + i * 4, 4);
            dst[0] = (byte)t.X;
            dst[1] = (byte)t.Y;
            dst[2] = (byte)t.TextIndex;
            dst[3] = (byte)t.SoundIndex;
        }
    }
}
