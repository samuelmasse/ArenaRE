namespace ArenaRE;

/// <summary>Resolved rumor dialogue outcome from NPC conversation.</summary>
/// <param name="Category">Requested rumor category.</param>
/// <param name="TemplateId">Resolved <c>TEMPLATE.DAT</c> template ID, or 0 for literal catalog messages.</param>
/// <param name="Text">Fully macro-expanded rumor text.</param>
/// <param name="QuestOffered">Whether an artifact or side quest offer was triggered.</param>
/// <param name="ClearedActiveQuest">Whether the transient active quest record was cleared.</param>
/// <param name="TargetTile">Associated quest or errand target tile coordinate, if any.</param>
/// <param name="TargetDistance">Octagonal distance to nearest errand target, or 0xFFFF when none.</param>
public readonly record struct NpcRumorResolution(
    NpcRumorCategory Category,
    int TemplateId,
    string Text,
    bool QuestOffered,
    bool ClearedActiveQuest,
    Vec2i TargetTile,
    int TargetDistance);
