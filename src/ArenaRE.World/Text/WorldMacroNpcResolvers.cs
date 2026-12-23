namespace ArenaRE;

/// <summary>NPC, player, quest figure, occupation, monster, and relation macro resolvers.</summary>
[World]
public class WorldMacroNpcResolvers(
    AppArenaContent content,
    WorldPlayer player,
    WorldGeography geography,
    WorldNameGenerator names,
    WorldTemplateCatalog templates)
{
    /// <summary>Expands NPC occupation description (%doc).</summary>
    public string ExpandDoc(TextExpansionContext ctx)
    {
        ctx.World.QuestFigureSeedHigh = 0;
        var rawSeed = ctx.Npc.ClickedActorSlotOffset != 0 ? ctx.Npc.ClickedActorSlotOffset : ctx.Npc.NpcSeed;
        var roll = ArenaRng.FromSeed(rawSeed).Range(0, 100);
        var textRng = ArenaRng.FromSeed(ctx.Npc.NpcOccupationRollSeed);
        return TextFormattingRules.ReplaceNewlinesWithSpaces(templates.LoadNestedBsaTemplate(0x0107 + roll, textRng));
    }

    /// <summary>Expands active NPC's first name (%fn).</summary>
    public string ExpandFn(TextExpansionContext ctx)
    {
        ctx.World.QuestFigureSeedHigh = 0;

        if (!string.IsNullOrEmpty(ctx.Npc.NpcName))
            return TextFormattingRules.ExtractFirstWordTruncating(ctx.Npc.NpcName);

        var race = ctx.Npc.NpcRaceIndex ?? geography.Location.ProvinceIndex;
        var isFemale = ctx.Npc.SubjectGender == SubjectGender.Female;
        return TextFormattingRules.ExtractFirstWordTruncating(
            names.GenerateNpcName(race, isFemale, (uint)(ctx.Npc.NpcSeed & 0x7FFF)));
    }

    /// <summary>Expands quest giver's first name and updates subject gender (%fq).</summary>
    public string ExpandFq(TextExpansionContext ctx)
    {
        var isFemale = ArenaSprintfFormatter.IsRulerFemale((byte)(ctx.Quest.Payload.Seed & 0xFF));
        ctx.Npc.SubjectGender = isFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.World.QuestFigureSeedHigh = (ushort)(ctx.Quest.Payload.Seed >> 16);

        if (!string.IsNullOrEmpty(ctx.Quest.Text.QuestGiverName))
            return TextFormattingRules.ExtractFirstWordTruncating(ctx.Quest.Text.QuestGiverName);

        var race = ctx.Quest.Payload.GiverLocationId >> 5;
        return TextFormattingRules.ExtractFirstWordTruncating(names.GenerateNpcName(race, isFemale, ctx.Quest.Payload.Seed));
    }

    /// <summary>Expands random tavern/citizen joke (%jok).</summary>
    public string ExpandJok(TextExpansionContext ctx) =>
        TextFormattingRules.ReplaceNewlinesWithSpaces(
            templates.LoadNestedBsaTemplate(0x016B, ArenaRng.FromSeed(ctx.Npc.NpcOccupationRollSeed)));

    /// <summary>Expands quest monster personal name and sets subject gender to neuter (%mn).</summary>
    public string ExpandMn(TextExpansionContext ctx)
    {
        ctx.Npc.SubjectGender = SubjectGender.Neuter;
        ctx.World.QuestFigureSeedHigh = (ushort)(ctx.Quest.Header.RecordWord0 >> 16);

        if (!string.IsNullOrEmpty(ctx.Quest.Text.QuestMonsterName))
            return ctx.Quest.Text.QuestMonsterName;

        return names.GenerateNpcName((byte)(9 + ctx.Quest.Actors.MonsterType), false, ctx.Quest.Header.RecordWord0);
    }

    /// <summary>Expands active NPC full name and updates subject gender (%n).</summary>
    public string ExpandN(TextExpansionContext ctx)
    {
        ctx.Npc.SubjectGender = ctx.Npc.NpcIsFemale ? SubjectGender.Female : SubjectGender.Male;

        if (!string.IsNullOrEmpty(ctx.Npc.NpcName))
        {
            ctx.World.QuestFigureSeedHigh = 0;
            return ctx.Npc.NpcName;
        }

        uint seed;

        if (ctx.Npc.NpcSeed == 0xFFFF)
        {
            ctx.Npc.SubjectGender = SubjectGender.Male;
            seed = ((uint)(ushort)ctx.Place.TargetPlace.X << 16) | (ushort)ctx.Place.TargetPlace.Y;
        }
        else seed = (uint)(ctx.Npc.NpcSeed & 0x7FFF);

        ctx.World.QuestFigureSeedHigh = (ushort)(seed >> 16);
        var race = ctx.Npc.NpcRaceIndex ?? geography.Location.ProvinceIndex;
        return names.GenerateNpcName(race, ctx.Npc.SubjectGender == SubjectGender.Female, seed);
    }

    /// <summary>Expands quest contact person's full name and sets subject gender to male (%nc).</summary>
    public string ExpandNc(TextExpansionContext ctx)
    {
        ctx.Npc.SubjectGender = SubjectGender.Male;

        if (!string.IsNullOrEmpty(ctx.Quest.Text.QuestGiverName)
            && ctx.Quest.Payload.Seed == 1u
            && ctx.Quest.Header.StartMinutes == 0)
        {
            return ctx.Quest.Text.QuestGiverName;
        }

        var race = ctx.Quest.Payload.GiverLocationId >> 5;
        var seed32 = ctx.Quest.Payload.Seed + ctx.Quest.Header.StartMinutes;
        var seed16 = (ushort)((ushort)seed32 + ctx.Quest.Header.SubValue);
        var seed8 = (byte)((byte)seed16 + ctx.Quest.Actors.TargetClass);
        var finalSeed = (seed32 & 0xFFFF_0000u) | ((uint)seed16 & 0xFF00u) | seed8;
        ctx.World.QuestFigureSeedHigh = (ushort)(finalSeed >> 16);
        return names.GenerateNpcName(race, false, finalSeed);
    }

    /// <summary>Expands quest escort/other NPC name and updates subject gender (%ne / %nr).</summary>
    public string ExpandNe(TextExpansionContext ctx)
    {
        if (!string.IsNullOrEmpty(ctx.Quest.Extra.NearestEnemy))
        {
            ctx.Npc.SubjectGender = ctx.Quest.Actors.PersonSex != 0 ? SubjectGender.Female : SubjectGender.Male;
            return ctx.Quest.Extra.NearestEnemy;
        }

        var race = ctx.Quest.Payload.GiverLocationId >> 5;
        var sex = ctx.Quest.Actors.PersonSex;
        var seed32 = ctx.Quest.Payload.Seed + ctx.Quest.Header.StartMinutes;
        var seed16 = (ushort)((ushort)seed32 + ctx.Quest.Header.SubValue + ctx.Quest.Actors.Word26);
        var finalSeed = (seed32 & 0xFFFF_0000u) | seed16;
        ctx.World.QuestFigureSeedHigh = (ushort)(finalSeed >> 16);
        ctx.Npc.SubjectGender = (SubjectGender)Math.Min(sex, (byte)2);
        return names.GenerateNpcName(race, sex != 0, finalSeed);
    }

    /// <summary>Expands active NPC occupation (%oc).</summary>
    public string ExpandOc(TextExpansionContext ctx)
    {
        var rawSeed = ctx.Npc.ClickedActorSlotOffset != 0 ? ctx.Npc.ClickedActorSlotOffset : ctx.Npc.NpcSeed;
        return templates.LoadNestedBsaTemplate(0x0106, ArenaRng.FromSeed((uint)(rawSeed & 0x7FFF)));
    }

    /// <summary>Expands active combat opponent name (%opp).</summary>
    public string ExpandOpp(TextExpansionContext ctx) =>
        !string.IsNullOrEmpty(ctx.Quest.Extra.OpponentName) ? ctx.Quest.Extra.OpponentName : names.GetClassName(0);

    /// <summary>Expands player first or full name and updates subject gender (%pcf / %pcn).</summary>
    public string ExpandPlayerName(TextExpansionContext ctx, bool firstOnly)
    {
        ctx.Npc.SubjectGender = player.Identity.IsFemale ? SubjectGender.Female : SubjectGender.Male;
        return firstOnly ? player.Identity.FirstName : player.Identity.Name;
    }

    /// <summary>Expands quest figure ruler title and first name (%qf).</summary>
    public string ExpandQf(TextExpansionContext ctx)
    {
        var titleHash = ctx.Quest.Payload.Seed + ctx.Quest.Payload.SeedModifier;
        var isFemale = ArenaSprintfFormatter.IsRulerFemale((byte)(titleHash & 0xFFu));
        ctx.Npc.SubjectGender = isFemale ? SubjectGender.Female : SubjectGender.Male;

        if (!string.IsNullOrEmpty(ctx.Quest.Text.QuestGiverName))
            return ctx.Quest.Text.QuestGiverName;

        var modeMasked = ctx.Quest.Actors.RecordMode <= 1 ? (uint)ctx.Quest.Actors.RecordMode : 0u;
        var titleIndex = (int)((titleHash >> 8) & 0xFFu);
        var title = string.Empty;

        if (content.IsLoaded)
        {
            var titles = isFemale
                ? content.Catalog.Tables.Text.RulerTitlesFemale
                : content.Catalog.Tables.Text.RulerTitlesMale;

            if (titles.Length > 0)
                title = titles[titleIndex % titles.Length];
        }

        var race = ctx.Quest.Payload.TargetLocationId >> 5;
        var nameSeed = ((uint)ctx.World.QuestFigureSeedHigh << 16) | modeMasked;
        var firstName = TextFormattingRules.ExtractFirstWord(names.GenerateNpcName(race, isFemale, nameSeed));
        return string.IsNullOrEmpty(title) ? firstName : $"{title} {firstName}";
    }

    /// <summary>Expands quest recipient relation and updates subject gender (%r).</summary>
    public string ExpandR(TextExpansionContext ctx)
    {
        ctx.Npc.SubjectGender = (SubjectGender)Math.Min(ctx.Quest.Actors.PersonSex, (byte)2);

        if (!string.IsNullOrEmpty(ctx.Quest.Text.QuestRecipientName))
            return ctx.Quest.Text.QuestRecipientName;

        return TextFormattingRules.GetIndexed(
            content.Catalog.Tables.Domains.WorldDomain.TextMacros.Quests.QuestRelationNames,
            ctx.Quest.Actors.RelationIndex);
    }

    /// <summary>Expands serpent/familiar name (%sn).</summary>
    public string ExpandSn(TextExpansionContext ctx)
    {
        ctx.World.QuestFigureSeedHigh = 0;
        var rawSnSeed = ctx.Npc.ClickedActorSlotOffset != 0 ? ctx.Npc.ClickedActorSlotOffset : ctx.Npc.NpcSeed;
        return names.GenerateNpcName(0x15, false, (uint)(rawSnSeed & 0x7FFF));
    }

    /// <summary>Expands quest giver's ruler title and updates subject gender (%tq).</summary>
    public string ExpandTq(TextExpansionContext ctx)
    {
        var seed = ctx.Quest.Payload.Seed;
        var localRng = ArenaRng.FromSeed(seed);
        var isFemale = ArenaSprintfFormatter.IsRulerFemale((byte)(seed & 0xFF));
        ctx.Npc.SubjectGender = isFemale ? SubjectGender.Female : SubjectGender.Male;

        var settlementKind = (ctx.Quest.Payload.GiverLocationId & 0x1F) >> 3;

        if (settlementKind == 3)
            settlementKind = 2;

        return names.LookupRulerTitle(geography.Location.ProvinceIndex, settlementKind, isFemale, localRng);
    }
}
