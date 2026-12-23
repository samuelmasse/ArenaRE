namespace ArenaRE;

/// <summary>Renders the classic gameplay Status Detail popup with location, calendar, weight, afflictions, and spells.</summary>
[Level]
public class LevelPlayStatusModalRenderer(
    AppArenaContent content,
    AppMenuHost menuHost,
    WorldSession session)
{
    /// <summary>Builds the formatted multi-line status summary text shared by Classic and Modern Status modals.</summary>
    public string BuildStatusSummaryText()
    {
        var p = session.Player;
        var tables = content.Catalog.Tables;
        var modals = tables.Domains.UiScreens.PlayUi.Modals;
        var clockCat = tables.Domains.WorldDomain.ClockAndPlayer;
        var kg = p.Pack.ComputeCarriedWeightKg();
        var maxKg = p.Vitals.Derived.Vitals.MaxWeightKg;
        var timeOfDay = session.Clock.FormatTimeOfDay(clockCat);
        var date = content.IsLoaded
            ? session.Clock.FormatDate(content.Catalog.Calendar)
            : $"Day {session.Clock.Day + 1}, Month {session.Clock.Month + 1}, 3E {session.Clock.Year}";

        var lines = new List<string>
        {
            $"You are in {session.Geography.Location.LocationName}.",
            $"It is {timeOfDay}.",
            $"The date is {date}",
            $"You are currently carrying {kg} kg out of {maxKg} kg.",
        };

        var hasAffliction = AppendAfflictionLines(lines, p, modals);

        if (HasActiveSpellOnPlayer(p))
            AppendSpellConditionLines(lines, p, modals);

        if (!hasAffliction)
            lines.Add(FormatConditionLine(modals.ConditionNames, 0));

        if ((p.Status.StatusFlags & WorldPlayer.StatusFlagFortified) != 0)
            AppendFortifiedAttributeLines(lines, p, tables.Items.AttributeNames, !menuHost.IsModernUiActive);

        return string.Join('\n', lines);
    }

    /// <summary>Draws the status detail marble message box clipped above the classic HUD strip.</summary>
    public void DrawStatusDetail() => DrawStatusDetail(menuHost.Screen);

    /// <summary>Draws the status detail marble message box onto <paramref name="target"/> clipped above the classic HUD strip.</summary>
    public void DrawStatusDetail(ClassicFramebuffer target)
    {
        var ui = menuHost.Ui;
        var body = BuildStatusSummaryText().Replace('\n', '\r') + '\r';
        var font = ui.ArenaFont ?? ui.TeenyFont;
        ui.DrawMessageBox(target, ui.MarbleTiles, font, body, 0xFC, 5, true, true, 0, 0, 0, LevelClassicHudRenderer.HudTopY);
    }

    private static bool AppendAfflictionLines(List<string> lines, WorldPlayer p, PlayModalStrings modals)
    {
        var hasAffliction = false;
        var flags = p.Status.StatusFlags;

        if ((flags & WorldPlayer.StatusFlagDiseased) != 0 || p.Status.ActiveDiseaseId >= 0)
        {
            lines.Add($"You have {ResolveActiveDiseaseName(p, modals.DiseaseNames)}.");
            hasAffliction = true;
        }

        if ((flags & WorldPlayer.StatusFlagPoisoned) != 0)
        {
            lines.Add(FormatConditionLine(modals.ConditionNames, 2));
            hasAffliction = true;
        }

        if ((flags & WorldPlayer.StatusFlagDrunk) != 0 || p.Hud.DrinkCount > 0)
        {
            lines.Add(FormatConditionLine(modals.ConditionNames, 4));
            hasAffliction = true;
        }

        if ((flags & WorldPlayer.StatusFlagParalyzed) != 0)
        {
            lines.Add(FormatConditionLine(modals.ConditionNames, 0x14));
            hasAffliction = true;
        }

        if ((flags & WorldPlayer.StatusFlagCursed) != 0)
        {
            lines.Add(FormatConditionLine(modals.ConditionNames, 0x15));
            hasAffliction = true;
        }

        if ((flags & WorldPlayer.StatusFlagDrained) != 0)
        {
            lines.Add(FormatConditionLine(modals.ConditionNames, 0x16));
            hasAffliction = true;
        }

        if (p.Vitals.MaxHp > 0 && p.Vitals.Hp <= p.Vitals.MaxHp / 10)
        {
            lines.Add(FormatConditionLine(modals.ConditionNames, 3));
            hasAffliction = true;
        }

        return hasAffliction;
    }

    private static bool HasActiveSpellOnPlayer(WorldPlayer p)
    {
        var flags = p.Status.StatusFlags;
        var blockedByAffliction = (flags & (WorldPlayer.StatusFlagDiseased
            | WorldPlayer.StatusFlagPoisoned
            | WorldPlayer.StatusFlagDrunk)) != 0;

        if (!blockedByAffliction)
        {
            var slots = p.Attributes.ActiveEffects;

            for (var i = 0; i < slots.Length; i++)
            {
                if (slots[i].Identity.IsActive && slots[i].Target.Offset == ActiveEffectSlot.PlayerTargetOffset)
                    return true;
            }
        }

        return p.Status.TimedSpellFlags != 0 || p.Vitals.MagicShield > 0;
    }

    private static void AppendSpellConditionLines(List<string> lines, WorldPlayer p, PlayModalStrings modals)
    {
        var spellBits = p.Status.TimedSpellFlags;

        if (spellBits != 0)
        {
            for (var bit = 0; bit < 13; bit++)
            {
                var condIdx = 5 + bit;

                if ((spellBits & (1 << bit)) != 0 && condIdx != 0x0D)
                    lines.Add(FormatConditionLine(modals.ConditionNames, condIdx));
            }
        }

        if (p.Vitals.MagicShield > 0)
            lines.Add(FormatConditionLine(modals.ConditionNames, 0x12));

        if ((p.Status.StatusFlags & WorldPlayer.StatusFlagRegenerating) != 0)
            lines.Add(FormatConditionLine(modals.ConditionNames, 0x13));
    }

    private static string ResolveActiveDiseaseName(WorldPlayer player, string[] diseaseNames)
    {
        var diseaseIdx = -1;
        var slots = player.Attributes.ActiveEffects;

        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];

            if (slot.Identity.IsActive && slot.Identity.EffectKind >= ActiveEffectSlot.FirstDiseaseKind)
            {
                diseaseIdx = slot.Identity.EffectKind - ActiveEffectSlot.FirstDiseaseKind;
                break;
            }
        }

        if (diseaseIdx < 0)
            diseaseIdx = player.Status.ActiveDiseaseId;

        return (uint)diseaseIdx < (uint)diseaseNames.Length ? diseaseNames[diseaseIdx] : "a disease";
    }

    private static string FormatConditionLine(string[] conditionNames, int conditionIndex) =>
        $"You are {conditionNames[conditionIndex]}.";

    private static void AppendFortifiedAttributeLines(
        List<string> lines,
        WorldPlayer player,
        string[] attributeNames,
        bool stopAfterFirstSlot)
    {
        var slots = player.Attributes.ActiveEffects;
        var printedAny = false;

        for (var i = 0; i < slots.Length; i++)
        {
            if (printedAny && stopAfterFirstSlot)
                break;

            var slot = slots[i];

            if (!slot.Identity.IsActive
                || slot.Target.Offset != ActiveEffectSlot.PlayerTargetOffset
                || slot.Identity.EffectKind != ActiveEffectSlot.DrainKind)
                continue;

            for (var a = 0; a < WorldPlayer.AttributeCount; a++)
            {
                if (slot.PhaseA.AttrDeltas[a] != 0)
                {
                    printedAny = true;
                    lines.Add($"Your {attributeNames[a]} is fortified.");
                }
            }
        }
    }
}
