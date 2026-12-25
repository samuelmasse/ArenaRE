namespace ArenaRE;

/// <summary>Evaluates rest legality, rented tavern rooms, full-recovery hour projections, and Ria Silmane sleep dreams.</summary>
[Level]
public class LevelRestRooms(
    AppArenaContent content,
    WorldSession session,
    WorldPlayerProgression progression,
    WorldPlayerRest rest,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelEncounterRoller encounters)
{
    /// <summary>Evaluates complete rest legality including tavern rooms, city loitering, hazards, and ailments.</summary>
    public RestLegalityResult EvaluateRestLegality()
    {
        var player = session.Player;
        var restMsgs = content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;

        if (player.IsDead)
            return new(false, false, 0, false, false, restMsgs.NotHere);

        if (encounters.HasHostileEnemiesNearby())
            return new(false, false, 0, false, false, restMsgs.EnemiesNear);

        if (motor.IsInWater)
            return new(false, false, 0, false, false, restMsgs.NotHere);

        return EvaluateAreaRestLegality(restMsgs);
    }

    /// <summary>Locates the active rented tavern room for the current inn if more than 60 minutes remain.</summary>
    public bool TryLoadActiveRentedRoom(out RentedRoomRecord room, out int remainingHours)
    {
        var rooms = session.Player.Pack.RentedRooms;
        var now = session.Clock.TotalMinutes;
        var currentLocKey = ComputeCurrentRoomLocationKey();
        var activeBuilding = session.Geography.Place.ActiveBuildingIndex;

        for (var i = rooms.Count - 1; i >= 0; i--)
        {
            var candidate = rooms[i];
            var matchesLocation = candidate.LocationKey == 0
                || candidate.LocationKey == currentLocKey
                || (activeBuilding >= 0 && candidate.BuildingIndex == activeBuilding);

            if (!matchesLocation)
                continue;

            var remainingMinutes = (int)(candidate.ExpiresAtMinute - now);

            if (remainingMinutes <= WorldClock.MinutesPerHour)
            {
                rooms.RemoveAt(i);
                continue;
            }

            remainingHours = (remainingMinutes + WorldClock.MinutesPerHour - 1) / WorldClock.MinutesPerHour;
            room = candidate;
            return true;
        }

        room = default;
        remainingHours = 0;
        return false;
    }

    /// <summary>Reads the paid remaining room hours from the active tavern working file (<c>IN*.0x</c>).</summary>
    public bool TryReadPaidRoomHours(RentedRoomRecord room, out ushort paidHours)
    {
        var key = $"IN{room.LocationKey}";

        if (session.State.Archive.WorkingFiles.TryGetValue(key, out var raw)
            && raw.Length >= DosSaveCodec.TavernRoomFileBytes)
        {
            paidHours = DosCompanionCodec.ReadTavernRoom(raw).HoursLeft;
            return true;
        }

        var remMin = (int)(room.ExpiresAtMinute - session.Clock.TotalMinutes);
        paidHours = remMin > 0 ? (ushort)((remMin + WorldClock.MinutesPerHour - 1) / WorldClock.MinutesPerHour) : (ushort)0;
        return false;
    }

    /// <summary>Clears an expired rented room record and removes its working file.</summary>
    public void ClearExpiredRentedRoom(RentedRoomRecord room)
    {
        session.Player.Pack.RentedRooms.RemoveAll(r => r.LocationKey == room.LocationKey);
        session.State.Archive.WorkingFiles.Remove($"IN{room.LocationKey}");
    }

    /// <summary>Decrements paid room hours and removes an expired rented room record after an hour of resting.</summary>
    public bool UpdateRentedRoomAfterHour()
    {
        var rooms = session.Player.Pack.RentedRooms;
        var now = session.Clock.TotalMinutes;
        var currentLocKey = ComputeCurrentRoomLocationKey();
        var activeBuilding = session.Geography.Place.ActiveBuildingIndex;

        for (var i = rooms.Count - 1; i >= 0; i--)
        {
            var r = rooms[i];
            var matchesLocation = r.LocationKey == 0
                || r.LocationKey == currentLocKey
                || (activeBuilding >= 0 && r.BuildingIndex == activeBuilding);

            if (!matchesLocation)
                continue;

            var key = $"IN{r.LocationKey}";

            if (session.State.Archive.WorkingFiles.TryGetValue(key, out var raw)
                && raw.Length >= DosSaveCodec.TavernRoomFileBytes)
            {
                var rec = DosCompanionCodec.ReadTavernRoom(raw);
                var nextHours = rec.HoursLeft > 0 ? (ushort)(rec.HoursLeft - 1) : (ushort)0;

                if (nextHours == 0)
                {
                    session.State.Archive.WorkingFiles.Remove(key);
                    rooms.RemoveAt(i);
                    return true;
                }

                session.State.Archive.WorkingFiles[key] = DosCompanionCodec.WriteTavernRoom(new(nextHours, rec.TimeLimitMinutes));
                return false;
            }

            if ((int)(r.ExpiresAtMinute - now) <= 0)
            {
                rooms.RemoveAt(i);
                return true;
            }

            return false;
        }

        return true;
    }

    /// <summary>Simulates hourly rest recovery without mutating player state to compute hours until fully healed.</summary>
    public int ComputeHoursToFullRecovery(bool isTavernRoom, int roomTier)
    {
        if (rest.IsRestFullyRecovered())
            return 0;

        var player = session.Player;
        Span<byte> simAttrs = stackalloc byte[WorldPlayer.AttributeCount];
        player.Attributes.Attrs256.CopyTo(simAttrs);
        var baseAttrs = player.Attributes.BaseAttrs256;

        var simHp = player.Vitals.Hp;
        var maxHp = Math.Clamp(player.Vitals.MaxHp, 1, ushort.MaxValue);
        var simSp = player.Vitals.Sp;
        var maxSp = Math.Clamp(player.Vitals.MaxSp, 0, ushort.MaxValue);
        var simFatigue = player.Vitals.Fatigue;
        var classByte = player.Identity.ClassByte;
        var regensSp = player.Identity.CanCastSpells && classByte != WorldPlayer.ClassByteSorcerer;
        var healerBonus = classByte == WorldPlayer.ClassByteHealer ? (ushort)WorldPlayer.HealerRestBonus : (ushort)0;
        var regenKind = isTavernRoom ? session.State.Carryover.RestRegenKind : (byte)0;
        var regenBonuses = content.Catalog.Tables.Domains.WorldDomain.ClockAndPlayer.RegenKindBonuses;
        var kindBonus = regenKind < regenBonuses.Length ? regenBonuses[regenKind] : (sbyte)0;
        var classDef = GetPlayerClassDef();

        for (var hour = 1; hour <= LevelClockRules.MaxSimulatedRecoveryHours; hour++)
        {
            StepSimulatedRecoveryHour(
                simAttrs,
                baseAttrs,
                classDef,
                classByte,
                regensSp,
                healerBonus,
                kindBonus,
                maxHp,
                ref maxSp,
                ref simHp,
                ref simSp,
                ref simFatigue,
                out var fullyRecovered);

            if (fullyRecovered)
                return hour;
        }

        return LevelClockRules.MaxSimulatedRecoveryHours;
    }

    /// <summary>Places the player at a randomly chosen dream or tavern bedroom spawn target tile.</summary>
    public bool PlaceDreamSpawn()
    {
        var targets = grid.Annotations.Targets;

        if (targets.Count == 0)
            return false;

        var tile = targets[session.Rng.Range(0, targets.Count)];
        motor.TeleportDreamSpawn((tile.X << 7) + LevelVoxelGrid.TileHalfUnits, (tile.Y << 7) + LevelVoxelGrid.TileHalfUnits);
        return true;
    }

    /// <summary>Checks Main Quest Ria Silmane sleep dream eligibility, arms it if due, and places dream spawn.</summary>
    public RestDreamInfo EvaluateAndArmRiaDream()
    {
        var quests = session.Quests;
        ref var mq = ref quests.MainQuest;

        if (mq.DreamShown)
            return default;

        var eligible = mq.Active
            || (quests.EscapedStartDungeon && progression.CanStartStaffPieceQuest(mq.Active, quests.StaffPiecesCollected));

        if (!eligible)
            return default;

        mq.Active = true;
        mq.DreamShown = true;

        var firstId = session.Player.Identity.Level == 1 ? LevelClockRules.DreamFirstTextIdValue : 0;
        var dreamId = LevelClockRules.DreamBaseTextIdValue + quests.StaffPiecesCollected;
        var restAndVision = content.Catalog.Tables.Domains.LevelSim.RestAndVision;
        var movie = session.Player.Identity.Level == 1 ? restAndVision.VisionFirstMovie : restAndVision.VisionDefaultMovie;
        var song = content.Catalog.Tables.Domains.Media.Audio.SequenceSongs.Vision;
        return new(true, firstId, dreamId, movie, song);
    }

    private RestLegalityResult EvaluateAreaRestLegality(RestMessagesCatalog restMsgs)
    {
        var geo = session.Geography;
        var areaKind = geo.Location.AreaKind;

        if (areaKind == ArenaAreaKind.City)
            return new(false, false, 0, true, true, restMsgs.NotHere);

        if (areaKind != ArenaAreaKind.Interior)
            return new(true, false, 0, false, false, string.Empty);

        if (geo.Place.BuildingKind is WorldGeography.BuildingKindCrypt or WorldGeography.BuildingKindTower || geo.Place.IsBrokenIn)
            return new(true, false, 0, false, false, string.Empty);

        if (geo.Place.BuildingKind == WorldGeography.BuildingKindTavern)
        {
            return TryLoadActiveRentedRoom(out var room, out var remHours) && remHours > 0
                ? new(true, true, room.RoomTier, false, false, string.Empty)
                : new(false, false, 0, false, false, restMsgs.NoRoom);
        }

        return new(false, false, 0, true, true, restMsgs.NotHere);
    }

    private static void StepSimulatedRecoveryHour(
        Span<byte> simAttrs,
        ReadOnlySpan<byte> baseAttrs,
        ClassDef? classDef,
        byte classByte,
        bool regensSp,
        ushort healerBonus,
        sbyte kindBonus,
        int maxHp,
        ref int maxSp,
        ref int simHp,
        ref int simSp,
        ref int simFatigue,
        out bool fullyRecovered)
    {
        RecoverSimulatedAttributes(simAttrs, baseAttrs, classDef, ref maxSp);

        var healMod = (ushort)(short)PlayerDerivedStats.Compute(simAttrs).Vitals.HealMod;
        var healRate = (ushort)((ushort)(healMod * 5u) + WorldPlayer.RestHpBaseFactor + healerBonus);
        var hpGain = (ushort)Math.Min(((uint)(ushort)maxHp * healRate) / WorldPlayer.RestDivisor, ushort.MaxValue);
        ushort perHourBonus = classByte == WorldPlayer.ClassByteBarbarian && (short)healMod > 0 ? healMod : (ushort)0;
        hpGain = (ushort)(hpGain + (ushort)(perHourBonus + (ushort)(short)kindBonus));

        if ((short)hpGain <= 0)
            hpGain = 1;

        var nextHp = (ushort)(hpGain + (ushort)(short)simHp);
        simHp = (short)((short)nextHp > (short)(ushort)maxHp ? (ushort)maxHp : nextHp);

        var fatigueLimit = (ushort)((simAttrs[(int)PlayerAttribute.Strength] + simAttrs[(int)PlayerAttribute.Endurance]) << 6);
        var fatQuotient = (ushort)Math.Min((uint)fatigueLimit / WorldPlayer.RestDivisor, ushort.MaxValue);
        var fatRate = (ushort)((ushort)(healMod * 5u) + WorldPlayer.RestFatigueBaseFactor);
        var nextFatigue = (ushort)((ushort)simFatigue + (ushort)(fatQuotient * fatRate));
        simFatigue = nextFatigue > fatigueLimit ? fatigueLimit : nextFatigue;

        if (regensSp && simSp < maxSp)
            simSp = Math.Min(maxSp, simSp + ((ushort)maxSp >> 3));

        var fatigueOk = (ushort)((ushort)simFatigue + WorldPlayer.FatigueRestThreshold) >= fatigueLimit;
        fullyRecovered = fatigueOk && simHp >= maxHp && (!regensSp || simSp >= maxSp);
    }

    private static void RecoverSimulatedAttributes(
        Span<byte> simAttrs, ReadOnlySpan<byte> baseAttrs, ClassDef? classDef, ref int maxSp)
    {
        var attrStep = (byte)(simAttrs[(int)PlayerAttribute.Endurance] / 10);

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            if (simAttrs[i] < baseAttrs[i])
            {
                var sum = simAttrs[i] + attrStep;
                simAttrs[i] = sum > 0xFF || sum > baseAttrs[i] ? baseAttrs[i] : (byte)sum;
            }
        }

        if (classDef.HasValue)
        {
            var intelPct = ArenaRng.Scale256ToPercentSigned(simAttrs[(int)PlayerAttribute.Intelligence]);
            maxSp = Math.Clamp(PlayerXpRules.ComputeMaxSpellPoints(classDef.Value, intelPct), 0, ushort.MaxValue);
        }
    }

    private ClassDef? GetPlayerClassDef()
    {
        if (!content.IsLoaded)
            return null;

        var classes = content.Catalog.Characters.Classes;
        return classes[Math.Clamp(session.Player.Identity.ClassIndex, 0, classes.Count - 1)];
    }

    private uint ComputeCurrentRoomLocationKey()
    {
        var geo = session.Geography;
        var bld = Math.Max(0, geo.Place.ActiveBuildingIndex) & 0xFF;
        return (uint)((geo.Location.ProvinceIndex << 16) | (geo.Location.LocationId << 8) | bld);
    }
}
