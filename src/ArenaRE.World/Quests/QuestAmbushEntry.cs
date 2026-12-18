namespace ArenaRE;

/// <summary>Single creature ambush spawn entry decoded from the ambush encounter table.</summary>
/// <param name="CreatureType">Arena creature type byte.</param>
/// <param name="Count">Number of creatures to spawn.</param>
/// <param name="Level">Creature or NPC class level byte.</param>
public readonly record struct QuestAmbushEntry(byte CreatureType, byte Count, byte Level);
