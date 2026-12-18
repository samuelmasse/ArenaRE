namespace ArenaRE;

/// <summary>Recursive macro scanner and 81-code macro token dispatcher for <see cref="WorldTextEngine"/>.</summary>
[World]
public class WorldMacroDispatcher(
    AppArenaContent content,
    WorldPlayer player,
    WorldGeography geography,
    WorldNameGenerator names,
    WorldMacroPlaceResolvers placeMacros,
    WorldMacroBuildingResolvers buildingMacros,
    WorldMacroNpcResolvers npcMacros,
    WorldMacroQuestResolvers questMacros)
{
    /// <summary>Recursively expands all known macro tokens in <paramref name="text"/> up to depth/substitution caps.</summary>
    public string ExpandRecursive(
        string text,
        TextExpansionContext ctx,
        ArenaRng rng,
        int depth,
        ref int totalSubs)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('%') || depth > WorldTextEngine.MaxRecursionDepth)
            return text;

        var sb = new StringBuilder(text.Length + 32);

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '%' || i + 1 >= text.Length)
            {
                sb.Append(text[i]);
                continue;
            }

            if (totalSubs >= WorldTextEngine.MaxTotalSubstitutions)
            {
                sb.Append(text, i, text.Length - i);
                break;
            }

            if (TryMatchMacroToken(text, i, out var token, out var consumedLen))
            {
                totalSubs++;
                var replacement = ResolveMacroToken(token, ctx, rng);

                if (replacement.Length > 0 && replacement.Contains('%') && depth < WorldTextEngine.MaxRecursionDepth)
                    replacement = ExpandRecursive(replacement, ctx, rng, depth + 1, ref totalSubs);

                sb.Append(replacement);
                i += consumedLen - 1;
                continue;
            }

            sb.Append(text[i]);
        }

        return sb.ToString();
    }

    private string ResolveMacroToken(string code, TextExpansionContext ctx, ArenaRng rng)
    {
        if (TryResolvePlaceMacro(code, ctx, rng, out var result))
            return result;

        if (TryResolveQuestMacro(code, ctx, out result))
            return result;

        return ResolveNpcOrWordMacro(code, ctx);
    }

    private bool TryResolvePlaceMacro(string code, TextExpansionContext ctx, ArenaRng rng, out string result)
    {
        if (TryResolvePlaceNameMacro(code, ctx, out result))
            return true;

        var macros = content.Catalog.Tables.Domains.WorldDomain.TextMacros;
        result = code switch
        {
            "ct" => TextFormattingRules.GetIndexed(macros.Pronouns.SettlementKindNames, geography.Location.LocationKind),
            "di" => placeMacros.ExpandDi(ctx),
            "ef" => placeMacros.ExpandEf(ctx),
            "en" => placeMacros.ExpandEn(ctx),
            "hc" => placeMacros.ResolveCityName(player.Identity.HomeLocationId),
            "hod" => buildingMacros.ExpandHod(ctx),
            "lp" => geography.GetProvinceName(geography.Location.ProvinceIndex),
            "mpr" => !string.IsNullOrEmpty(ctx.Quest.Text.QuestProvinceName)
                ? ctx.Quest.Text.QuestProvinceName
                : geography.GetProvinceName(ctx.Artifact.MapDungeonProvinceIndex),
            "nh" => buildingMacros.ExpandNh(ctx),
            "nhd" => buildingMacros.ExpandNhd(ctx),
            "nt" => buildingMacros.ExpandNt(ctx, rng),
            "oth" => buildingMacros.ExpandOth(rng),
            "qc" => !string.IsNullOrEmpty(ctx.Quest.Text.QuestTownName)
                ? ctx.Quest.Text.QuestTownName
                : placeMacros.ResolveCityName(ctx.Quest.Payload.GiverLocationId),
            "rcn" => buildingMacros.ExpandRcn(rng),
            "rf" => buildingMacros.ExpandRf(ctx),
            "rpn" => geography.GetProvinceName(rng.Next() & 7),
            "st" => buildingMacros.ExpandSt(),
            "t" => buildingMacros.ExpandT(ctx),
            "tc" => !string.IsNullOrEmpty(ctx.Quest.Text.QuestTownName)
                ? ctx.Quest.Text.QuestTownName
                : placeMacros.ResolveCityName(ctx.Quest.Payload.TargetLocationId),
            "tem" => buildingMacros.ExpandTem(ctx),
            "tl" => placeMacros.ExpandTl(ctx),
            _ => string.Empty,
        };
        return code is "ct" or "di" or "ef" or "en" or "hc" or "hod" or "lp" or "mpr" or "nh" or "nhd" or "nt" or "oth"
            or "qc" or "rcn" or "rf" or "rpn" or "st" or "t" or "tc" or "tem" or "tl";
    }

    private bool TryResolvePlaceNameMacro(string code, TextExpansionContext ctx, out string result)
    {
        var macros = content.Catalog.Tables.Domains.WorldDomain.TextMacros;
        result = code switch
        {
            "adn" => placeMacros.ExpandArtifactDungeon(ctx, false),
            "amn" => placeMacros.ExpandArtifactDungeon(ctx, true),
            "an" => placeMacros.ExpandAn(ctx),
            "apr" => !string.IsNullOrEmpty(ctx.Quest.Text.QuestProvinceName)
                ? ctx.Quest.Text.QuestProvinceName
                : geography.GetProvinceName(ctx.Artifact.ArtifactProvinceIndex),
            "at" => placeMacros.ExpandAt(ctx),
            "ccs" => !string.IsNullOrEmpty(ctx.Quest.Extra.MainQuestTown)
                ? ctx.Quest.Extra.MainQuestTown
                : TextFormattingRules.GetIndexed(macros.Quests.MainQuestContactCities, ctx.Artifact.MainQuestStage),
            "cll" => !string.IsNullOrEmpty(ctx.Quest.Extra.MainQuestContact)
                ? ctx.Quest.Extra.MainQuestContact
                : !string.IsNullOrEmpty(ctx.Quest.Text.QuestDungeonName)
                    ? ctx.Quest.Text.QuestDungeonName
                    : TextFormattingRules.GetIndexed(macros.Quests.MainQuestDungeons, ctx.Artifact.MainQuestStage),
            "cn" => placeMacros.ExpandCn(),
            "cn2" => placeMacros.ExpandCn2(ctx),
            "cp" => placeMacros.ExpandCp(ctx),
            _ => string.Empty,
        };
        return code is "adn" or "amn" or "an" or "apr" or "at" or "ccs" or "cll" or "cn" or "cn2" or "cp";
    }

    private bool TryResolveQuestMacro(string code, TextExpansionContext ctx, out string result)
    {
        if (TryResolveQuestHeaderMacro(code, ctx, out result))
            return true;

        var macros = content.Catalog.Tables.Domains.WorldDomain.TextMacros;
        result = code switch
        {
            "mi" => !string.IsNullOrEmpty(ctx.Quest.Text.QuestItemName)
                ? ctx.Quest.Text.QuestItemName
                : TextFormattingRules.GetIndexed(macros.Quests.QuestMessageItems, ctx.Quest.Header.SubValue),
            "mn" => npcMacros.ExpandMn(ctx),
            "mqt" or "qt" => TextFormattingRules.GetIndexed(macros.Quests.QuestTaskNames, (ctx.Quest.Header.Flags & 0x0E00) >> 9),
            "mt" or "qmn" => !string.IsNullOrEmpty(ctx.Quest.Text.QuestMonsterName)
                ? ctx.Quest.Text.QuestMonsterName
                : names.GetCreatureName(ctx.Quest.Actors.MonsterType),
            "nap" or "oap" => ArenaSprintfFormatter.FormatUInt16Decimal(
                ctx.Artifact.Informant.Price > 0
                    ? ctx.Artifact.Informant.Price
                    : (ushort)Math.Min(ushort.MaxValue, ctx.Haggle.OfferPrice)),
            "nc" => npcMacros.ExpandNc(ctx),
            "ne" or "nr" => npcMacros.ExpandNe(ctx),
            "o" => questMacros.ExpandO(ctx),
            "oc" => npcMacros.ExpandOc(ctx),
            "omq" => questMacros.ExpandOmq(ctx),
            "opp" => npcMacros.ExpandOpp(ctx),
            "qf" => npcMacros.ExpandQf(ctx),
            "r" => npcMacros.ExpandR(ctx),
            "ta" => questMacros.ExpandTan(ctx, true),
            "tan" => questMacros.ExpandTan(ctx, false),
            "tg" => questMacros.ExpandTg(ctx),
            "tq" => npcMacros.ExpandTq(ctx),
            "tt" => !string.IsNullOrEmpty(ctx.Quest.Extra.PlayerTitle)
                ? ctx.Quest.Extra.PlayerTitle
                : names.GetClassName((byte)(ctx.Quest.Actors.TargetClass - 0x18) & 0x1F),
            _ => string.Empty,
        };
        return code is "mi" or "mn" or "mqt" or "qt" or "mt" or "qmn" or "nap" or "oap" or "nc" or "ne" or "nr"
            or "o" or "oc" or "omq" or "opp" or "qf" or "r" or "ta" or "tan" or "tg" or "tq" or "tt";
    }

    private bool TryResolveQuestHeaderMacro(string code, TextExpansionContext ctx, out string result)
    {
        var macros = content.Catalog.Tables.Domains.WorldDomain.TextMacros;
        result = code switch
        {
            "a" => ArenaSprintfFormatter.FormatUInt32Decimal(ctx.Quest.Header.RewardGold),
            "art" => !string.IsNullOrEmpty(ctx.Quest.Extra.QuestArtifactName)
                ? ctx.Quest.Extra.QuestArtifactName
                : TextFormattingRules.GetIndexed(macros.Quests.ArtifactQuestNames, ctx.Artifact.QuestArtifactIndex),
            "arc" => !string.IsNullOrEmpty(ctx.Quest.Extra.QuestArtifactName)
                ? ctx.Quest.Extra.QuestArtifactName
                : TextFormattingRules.GetIndexed(
                    content.IsLoaded ? content.Catalog.Tables.Items.ArtifactNames : null,
                    ctx.Artifact.WornArtifactIndex),
            "ba" => ArenaSprintfFormatter.FormatUInt32Decimal(ctx.Quest.Header.BonusGold),
            "da" => questMacros.ExpandDa(ctx),
            "de" => questMacros.ExpandDe(ctx),
            "dit" => questMacros.ExpandDit(ctx),
            "dnl" => TextFormattingRules.ExtractFirstWord(npcMacros.ExpandNc(ctx)),
            "doc" => npcMacros.ExpandDoc(ctx),
            "ds" => questMacros.ExpandDs(ctx),
            "du" or "ti" => questMacros.ExpandDu(ctx),
            "fq" => npcMacros.ExpandFq(ctx),
            "jok" => npcMacros.ExpandJok(ctx),
            _ => string.Empty,
        };
        return code is "a" or "art" or "arc" or "ba" or "da" or "de" or "dit" or "dnl" or "doc" or "ds" or "du" or "ti"
            or "fq" or "jok";
    }

    private string ResolveNpcOrWordMacro(string code, TextExpansionContext ctx)
    {
        var macros = content.Catalog.Tables.Domains.WorldDomain.TextMacros;
        return code switch
        {
            "adv" => questMacros.PickQuestWord(macros.Words.AdvWords, ctx),
            "adj" => questMacros.PickQuestWord(macros.Words.AdjWords, ctx),
            "des" => questMacros.PickQuestWord(macros.Words.DesWords, ctx),
            "pre" => questMacros.PickQuestWord(macros.Words.PreWords, ctx),
            "suf" => questMacros.PickQuestWord(macros.Words.SufWords, ctx),
            "cl" => names.GetClassName(player.Identity.ClassIndex),
            "fn" => npcMacros.ExpandFn(ctx),
            "g" => GetPronoun(macros.Pronouns.PronounsSubject, ctx.Npc.SubjectGender),
            "g2" => GetPronoun(macros.Pronouns.PronounsObject, ctx.Npc.SubjectGender),
            "g3" => GetPronoun(macros.Pronouns.PronounsPossessive, ctx.Npc.SubjectGender),
            "n" => npcMacros.ExpandN(ctx),
            "ncl" => names.GetClassName(ctx.Npc.NpcClassIndex & 0x1F),
            "non" => string.Empty,
            "pcf" => npcMacros.ExpandPlayerName(ctx, true),
            "pcn" => npcMacros.ExpandPlayerName(ctx, false),
            "ra" => names.GetRaceName(player.Identity.RaceIndex),
            "sn" => npcMacros.ExpandSn(ctx),
            _ => string.Empty,
        };
    }

    private static bool TryMatchMacroToken(string text, int percentIndex, out string token, out int consumedLength)
    {
        var start = percentIndex + 1;
        var avail = text.Length - start;

        if (avail <= 0 || text[start] is not (>= 'a' and <= 'z'))
        {
            token = string.Empty;
            consumedLength = 0;
            return false;
        }

        for (var len = Math.Min(3, avail); len >= 1; len--)
        {
            var end = start + len;

            if (end < text.Length && text[end] is >= 'a' and <= 'z')
                continue;

            var candidate = text.Substring(start, len);

            if (IsKnownMacroCode(candidate))
            {
                token = candidate;
                consumedLength = 1 + len;
                return true;
            }
        }

        token = string.Empty;
        consumedLength = 0;
        return false;
    }

    private static bool IsKnownMacroCode(string code) => code switch
    {
        "a" or "adj" or "adn" or "adv" or "amn" or "an" or "apr" or "arc" or "art" or "at" => true,
        "ba" => true,
        "ccs" or "cl" or "cll" or "cn" or "cn2" or "cp" or "ct" => true,
        "da" or "de" or "des" or "di" or "dit" or "dnl" or "doc" or "ds" or "du" => true,
        "ef" or "en" => true,
        "fn" or "fq" => true,
        "g" or "g2" or "g3" => true,
        "hc" or "hod" => true,
        "jok" => true,
        "lp" => true,
        "mi" or "mn" or "mpr" or "mqt" or "mt" => true,
        "n" or "nap" or "nc" or "ncl" or "ne" or "nh" or "nhd" or "non" or "nr" or "nt" => true,
        "o" or "oap" or "oc" or "omq" or "opp" or "oth" => true,
        "pcf" or "pcn" or "pre" => true,
        "qc" or "qf" or "qmn" or "qt" => true,
        "r" or "ra" or "rcn" or "rf" or "rpn" => true,
        "sn" or "st" or "suf" => true,
        "t" or "ta" or "tan" or "tc" or "tem" or "tg" or "ti" or "tl" or "tq" or "tt" => true,
        _ => false,
    };

    private static string GetPronoun(string[] table, SubjectGender gender) =>
        table[Math.Clamp((int)gender, 0, table.Length - 1)];
}
