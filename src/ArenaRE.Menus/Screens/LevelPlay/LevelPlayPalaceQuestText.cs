namespace ArenaRE;

/// <summary>Builds text-expansion contexts, RNG-guarded expansions, and logbook entries for palace radiant quests.</summary>
[Level]
public class LevelPlayPalaceQuestText(WorldSession session)
{
    /// <summary>Creates a fresh <see cref="WorldPalaceQuests"/> evaluator bound to the active session.</summary>
    public WorldPalaceQuests CreatePalaceQuests() =>
        new(session.Content, session.Quests, new WorldQuestRolls(session.Content, session.Rng, session.Quests, session.State));

    /// <summary>Creates the base text-expansion context populated with player gender, ruler seed, clock, and tiles.</summary>
    public TextExpansionContext BuildBasePalaceContext(Vec2i playerPos, Vec2i targetPos)
    {
        var ctx = new TextExpansionContext();
        ctx.Npc.SubjectGender = session.Player.Identity.IsFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.World.CityRulerSeed = session.Geography.Place.LocationNameSeed != 0
            ? session.Geography.Place.LocationNameSeed
            : session.Geography.Location.LocationSeed;
        ctx.World.ClockTotalMinutes = session.Clock.TotalMinutes;
        ctx.Place.PlayerTile = playerPos;
        ctx.Place.TargetPlace = targetPos;
        return ctx;
    }

    /// <summary>Populates a full quest or tavern-errand text context with <c>HasCompletedPalaceQuest</c> temporarily cleared.</summary>
    public TextExpansionContext BuildPalaceQuestContext(
        int slotIndex,
        bool isErrand,
        string? dungeonName,
        Vec2i playerPos,
        Vec2i targetPos)
    {
        var ctx = BuildBasePalaceContext(playerPos, targetPos);
        var binder = new WorldQuestTextBinder(session.Content, session.Rng, session.Quests, session.TextEngine);
        RunWithCompletedFlagCleared(() =>
        {
            if (isErrand)
                binder.PopulateTavernErrandTextContext(ctx, slotIndex, session.Clock.TotalMinutes);
            else binder.PopulatePalaceQuestTextContext(ctx, slotIndex, session.Clock.TotalMinutes, dungeonName);

            return 0;
        });
        ctx.Quest.Actors.RecordMode = 0;
        return ctx;
    }

    /// <summary>Expands a Person-goal dungeon name with <c>HasCompletedPalaceQuest</c> temporarily cleared.</summary>
    public string ExpandPersonDungeonNameGuarded(int slotIndex, Vec2i playerPos, Vec2i targetPos)
    {
        var ctx = BuildBasePalaceContext(playerPos, targetPos);
        var binder = new WorldQuestTextBinder(session.Content, session.Rng, session.Quests, session.TextEngine);
        return RunWithCompletedFlagCleared(() => binder.ExpandPersonDungeonName(slotIndex, ctx));
    }

    /// <summary>Expands <paramref name="textId"/> with <c>HasCompletedPalaceQuest</c> temporarily cleared.</summary>
    public string ExpandTextGuarded(int textId, TextExpansionContext ctx) =>
        RunWithCompletedFlagCleared(() => session.TextEngine.GetRandomExpandedText(textId, session.Rng, ctx));

    /// <summary>Expands <paramref name="textId"/> using a temporary RNG seed and restores the prior seed afterward.</summary>
    public string ExpandTextGuardedWithSeed(uint temporarySeed, int textId, TextExpansionContext ctx)
    {
        var savedSeed = session.Rng.Seed;
        session.Rng.Seed = temporarySeed;
        var expanded = ExpandTextGuarded(textId, ctx);
        session.Rng.Seed = savedSeed;
        return expanded;
    }

    /// <summary>Expands and appends a palace radiant quest acceptance entry to the player's logbook.</summary>
    public void AppendPalaceQuestLogEntry(
        int logTextId,
        int slotIndex,
        string? dungeonName,
        Vec2i playerPos,
        Vec2i targetPos)
    {
        var logCtx = BuildPalaceQuestContext(slotIndex, false, dungeonName, playerPos, targetPos);
        var dateHeader = session.TextEngine.FormatOrdinalDate(session.Clock.TotalMinutes, includeYear: true);
        var logBody = ExpandTextGuarded(logTextId, logCtx);
        QuestRules.AppendQuestLogEntry(session.State.Archive.Logbook, dateHeader, logBody);
    }

    private T RunWithCompletedFlagCleared<T>(Func<T> action)
    {
        var savedCompleted = session.Quests.Runtime.HasCompletedPalaceQuest;
        session.Quests.Runtime.HasCompletedPalaceQuest = false;
        var result = action();
        session.Quests.Runtime.HasCompletedPalaceQuest = savedCompleted;
        return result;
    }
}
