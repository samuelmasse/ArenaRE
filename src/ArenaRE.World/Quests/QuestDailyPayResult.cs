namespace ArenaRE;

/// <summary>Result of rolling Escort or Rescue daily pay rate and escort rank.</summary>
/// <param name="PayPerDay">Daily gold per (level + 1) byte.</param>
/// <param name="EscortFlag">Person gender/escort flag byte.</param>
/// <param name="PayRankByte">Relation or pay-rank byte.</param>
/// <param name="AmountWord">Amount word stored on the quest header.</param>
public readonly record struct QuestDailyPayResult(byte PayPerDay, byte EscortFlag, byte PayRankByte, ushort AmountWord);
