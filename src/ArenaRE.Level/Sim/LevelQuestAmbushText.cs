namespace ArenaRE;

/// <summary>Expands and wraps quest ambush encounter text templates with active quest and opponent context.</summary>
public static class LevelQuestAmbushText
{
    /// <summary>Expands and wraps the ambush message template for <paramref name="ambush"/> using session RNG.</summary>
    public static string? ExpandAndWrap(AppArenaContent content, WorldSession session, in RolledEncounterInfo ambush)
    {
        if (!content.IsLoaded || !session.TextEngine.IsLoaded || ambush.AmbushTextId <= 0)
            return null;

        var ctx = new TextExpansionContext();
        ctx.Npc.SubjectGender = session.Player.Identity.IsFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.World.CityRulerSeed = session.Geography.Place.LocationNameSeed != 0
            ? session.Geography.Place.LocationNameSeed
            : session.Geography.Location.LocationSeed;
        ctx.World.ClockTotalMinutes = session.Clock.TotalMinutes;

        var activeSlot = FindFirstActivePalaceQuestSlot(session.Quests);
        var savedCompleted = session.Quests.Runtime.HasCompletedPalaceQuest;
        session.Quests.Runtime.HasCompletedPalaceQuest = false;

        try
        {
            if (activeSlot >= 0)
            {
                var binder = new WorldQuestTextBinder(content, session.Rng, session.Quests, session.TextEngine);
                binder.PopulatePalaceQuestTextContext(ctx, activeSlot, session.Clock.TotalMinutes, null);
                ctx.Quest.Actors.RecordMode = 0;
            }

            ctx.Quest.Extra.OpponentName = ResolveOpponentName(content, ambush.CreatureType);
            var expanded = session.TextEngine.GetRandomExpandedText(ambush.AmbushTextId, session.Rng, ctx);
            return string.IsNullOrEmpty(expanded)
                ? null
                : TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
        }
        finally
        {
            session.Quests.Runtime.HasCompletedPalaceQuest = savedCompleted;
        }
    }

    private static int FindFirstActivePalaceQuestSlot(WorldQuests quests)
    {
        var slots = quests.Slots.PalaceQuests;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            if (slots[i].Header.Kind == QuestKind.Active)
                return i;
        }

        return -1;
    }

    private static string ResolveOpponentName(AppArenaContent content, int creatureType) =>
        ArenaCreatureCatalog.IsHumanoidCreatureType(creatureType)
            ? ArenaCreatureCatalog.GetHumanoidClassEnemyInfo(content.Catalog, creatureType).Identity.Name
            : ArenaCreatureCatalog.GetCreatureFromExe(content.Catalog.Tables, creatureType).Name;
}
