namespace ArenaRE;

/// <summary>Resolved pickpocket outcome when initiating dialogue with pilfering armed.</summary>
/// <param name="Succeeded">Whether the pickpocket roll succeeded.</param>
/// <param name="StolenGold">Gold pieces lifted (0..4).</param>
/// <param name="Caught">Whether a failed attempt was witnessed.</param>
/// <param name="GuardsAlerted">Whether city guards were alerted.</param>
/// <param name="TemplateId">Resolved BSA template ID, or 0 on failure.</param>
/// <param name="Message">Formatted status/dialogue message.</param>
public readonly record struct NpcPickpocketResolution(
    bool Succeeded,
    int StolenGold,
    bool Caught,
    bool GuardsAlerted,
    int TemplateId,
    string Message);
