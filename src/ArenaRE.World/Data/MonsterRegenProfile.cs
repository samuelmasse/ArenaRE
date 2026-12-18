namespace ArenaRE;

/// <summary>Monster innate regeneration and resurrection parameters.</summary>
/// <param name="RegenPerTick">HP restored per regeneration tick (Troll = 1, Vampire = 1, Lich = 2, others = 0).</param>
/// <param name="PeriodMinutes">Effect duration or period in game minutes (Vampire = 1, Troll = 2, Lich = 3).</param>
/// <param name="ResurrectableOnDeath">Whether the creature keeps regeneration after death and revives while MaxHp &gt; 0.</param>
public readonly record struct MonsterRegenProfile(int RegenPerTick, int PeriodMinutes, bool ResurrectableOnDeath);
