namespace ArenaRE;

/// <summary>Dungeon floor entry placement for Artifact Quest chests and Stage 4/5/6 Palace quest flats.</summary>
[World]
public class WorldQuestDungeonPlacement(AppArenaContent content, WorldQuests quests)
{
    private QuestCatalog Tables => content.Catalog.Tables.Domains.WorldDomain.Quests;

    /// <summary>Places a quest flat word (<c>0x8200 | flatLow</c>) into <paramref name="wallPlane"/>.</summary>
    public ushort PlaceQuestFlat(ushort posXY, byte flatIndex, ReadOnlySpan<byte> questFlatTable, Span<ushort> wallPlane)
    {
        var posX = (byte)(posXY & 0xFF);
        var posY = (byte)(posXY >> 8);
        quests.Runtime.LastPlacedFlatTile = new(posX, posY);

        var square = QuestTableRules.PackTileSquare(posX, posY);
        var flatLow = flatIndex < questFlatTable.Length ? questFlatTable[flatIndex] : flatIndex;
        var cellIdx = square >> 1;

        if ((uint)cellIdx < (uint)wallPlane.Length)
            wallPlane[cellIdx] = (ushort)(0x8200 | flatLow);

        return square;
    }

    /// <summary>Places Artifact Quest chests and Palace quest flats upon entering a dungeon floor.</summary>
    public DungeonQuestPlacementResult OnLevelEnteredQuests(
        ArenaAreaKind areaKind,
        int locationKind,
        int currentProvince,
        byte currentLocationId,
        int currentFloor,
        int totalFloors,
        Span<ushort> targetCoords,
        ref int targetCount,
        ReadOnlySpan<byte> questFlatTable,
        byte artifactChestFlat,
        Span<ushort> wallPlane,
        Span<ushort> floorPlane,
        int mapWidth,
        int mapHeight)
    {
        var curLocal = (byte)(currentLocationId & 0x1F);
        var placedChest = TryPlaceArtifactChest(
            areaKind,
            currentProvince,
            curLocal,
            currentFloor,
            totalFloors,
            targetCoords,
            ref targetCount,
            artifactChestFlat,
            wallPlane,
            out var chestSquare);

        var placedSide = TryPlacePalaceDungeonFlats(
            areaKind,
            currentProvince,
            curLocal,
            targetCoords,
            targetCount,
            questFlatTable,
            wallPlane,
            mapWidth,
            mapHeight,
            out var primarySq,
            out var extraSq,
            out var hostageSq);

        ClearCreatureFlatsFromFloor(floorPlane, questFlatTable);
        var crystalTowerReload = locationKind == WorldGeography.LocationKindDungeon && curLocal == 0 && currentProvince == 4;
        return new(placedChest, chestSquare, placedSide, primarySq, extraSq, hostageSq, crystalTowerReload);
    }

    private bool TryPlaceArtifactChest(
        ArenaAreaKind areaKind,
        int currentProvince,
        byte curLocal,
        int currentFloor,
        int totalFloors,
        Span<ushort> targetCoords,
        ref int targetCount,
        byte artifactChestFlat,
        Span<ushort> wallPlane,
        out ushort? chestSquare)
    {
        chestSquare = null;

        if (areaKind != ArenaAreaKind.Dungeon || totalFloors <= 0 || currentFloor != totalFloors - 1 || targetCount <= 0)
            return false;

        ref var art = ref quests.ArtifactQuest;
        var matchesPrimary = currentProvince == art.Primary.Province && curLocal == art.Primary.Local;
        var matchesSecondary = currentProvince == art.Second.Province && curLocal == art.Second.Local;

        if (!matchesPrimary && !matchesSecondary)
            return false;

        targetCount--;
        var coord = targetCoords[targetCount];
        var sq = QuestTableRules.PackTileSquare((byte)(coord & 0xFF), (byte)(coord >> 8));
        var cellIdx = sq >> 1;

        if ((uint)cellIdx < (uint)wallPlane.Length)
            wallPlane[cellIdx] = (ushort)(0x8000 | artifactChestFlat);

        art.TargetOrPrice = sq;
        chestSquare = sq;
        return true;
    }

    private bool TryPlacePalaceDungeonFlats(
        ArenaAreaKind areaKind,
        int currentProvince,
        byte curLocal,
        Span<ushort> targetCoords,
        int targetCount,
        ReadOnlySpan<byte> questFlatTable,
        Span<ushort> wallPlane,
        int mapWidth,
        int mapHeight,
        out ushort? primarySq,
        out ushort? extraSq,
        out ushort? hostageSq)
    {
        primarySq = null;
        extraSq = null;
        hostageSq = null;

        if (areaKind != ArenaAreaKind.Dungeon || targetCount <= 0)
            return false;

        var activeTargets = targetCoords[..Math.Min(targetCount, targetCoords.Length)];
        var palaceQuests = quests.Slots.PalaceQuests;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            ref var rec = ref palaceQuests[i];

            if (rec.Header.Kind != QuestKind.Active
                || (rec.Endpoints.GiverLocationId >> 5) != currentProvince
                || (byte)(rec.Endpoints.Goal & 0xFFu) != curLocal)
            {
                continue;
            }

            if (rec.Header.Stage is QuestStage.Fetch or QuestStage.Guard)
                return PlaceFetchOrGuardFlats(
                    in rec,
                    activeTargets,
                    questFlatTable,
                    wallPlane,
                    mapWidth,
                    mapHeight,
                    out primarySq,
                    out extraSq);

            if (rec.Header.Stage == QuestStage.Rescue)
                return PlaceRescueFlats(
                    in rec,
                    activeTargets,
                    questFlatTable,
                    wallPlane,
                    mapWidth,
                    mapHeight,
                    out primarySq,
                    out hostageSq);
        }

        return false;
    }

    private bool PlaceFetchOrGuardFlats(
        in PalaceQuestRecord rec,
        Span<ushort> activeTargets,
        ReadOnlySpan<byte> questFlatTable,
        Span<ushort> wallPlane,
        int mapWidth,
        int mapHeight,
        out ushort? primarySq,
        out ushort? extraSq)
    {
        primarySq = null;
        extraSq = null;
        var first = QuestMapRules.PickQuestCandidate(rec.Header.Word0, activeTargets, wallPlane, mapWidth, mapHeight);

        if (!first.HasValue)
            return false;

        var idx = first.Value.TableByteOffset >> 1;
        var posXY = activeTargets[idx];
        activeTargets[idx] = 0xFFFF;
        primarySq = PlaceQuestFlat(posXY, rec.Detail.MonsterType, questFlatTable, wallPlane);

        if (rec.Header.Stage == QuestStage.Fetch)
        {
            var rotated = BitOperations.RotateLeft(rec.Header.Word0, 4);
            var second = QuestMapRules.PickQuestCandidate(rotated, activeTargets, wallPlane, mapWidth, mapHeight);

            if (second.HasValue)
            {
                var idx2 = second.Value.TableByteOffset >> 1;
                var posXY2 = activeTargets[idx2];
                activeTargets[idx2] = 0xFFFF;
                extraSq = PlaceQuestFlat(posXY2, rec.Detail.TargetClass, questFlatTable, wallPlane);
            }
        }

        return true;
    }

    private bool PlaceRescueFlats(
        in PalaceQuestRecord rec,
        Span<ushort> activeTargets,
        ReadOnlySpan<byte> questFlatTable,
        Span<ushort> wallPlane,
        int mapWidth,
        int mapHeight,
        out ushort? primarySq,
        out ushort? hostageSq)
    {
        primarySq = null;
        hostageSq = null;
        var cand = QuestMapRules.PickQuestCandidate(rec.Header.Word0, activeTargets, wallPlane, mapWidth, mapHeight);

        if (!cand.HasValue)
            return false;

        var idx = cand.Value.TableByteOffset >> 1;
        var posXY = activeTargets[idx];
        activeTargets[idx] = 0xFFFF;
        var nearby = QuestMapRules.FindNearbyEmptySquare(posXY, wallPlane, Tables);

        if (!nearby.HasValue)
            return false;

        var personIdx = QuestRules.QuestPersonFlatBaseIndex + rec.PersonSex;
        var personFlat = personIdx < questFlatTable.Length ? questFlatTable[personIdx] : (byte)personIdx;
        var cellIdx = nearby.Value >> 1;

        if ((uint)cellIdx < (uint)wallPlane.Length)
            wallPlane[cellIdx] = (ushort)(0x8000 | personFlat);

        hostageSq = nearby.Value;
        primarySq = PlaceQuestFlat(posXY, rec.Detail.MonsterType, questFlatTable, wallPlane);
        return true;
    }

    private static void ClearCreatureFlatsFromFloor(Span<ushort> floorPlane, ReadOnlySpan<byte> questFlatTable)
    {
        if (floorPlane.IsEmpty || questFlatTable.Length <= 1)
            return;

        var scanLen = Math.Min(0x40, questFlatTable.Length - 1);

        for (var c = 0; c < floorPlane.Length; c++)
        {
            var tileLow = (byte)(floorPlane[c] & 0xFF);

            if (tileLow == 0)
                continue;

            for (var s = 0; s < scanLen; s++)
            {
                if (questFlatTable[1 + s] == tileLow)
                {
                    floorPlane[c] &= 0xFF00;
                    break;
                }
            }
        }
    }
}
