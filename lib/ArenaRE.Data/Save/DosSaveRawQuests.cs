namespace ArenaRE;

/// <summary>Raw binary DOS quest state tables inside a decrypted 0x0E4F-byte SAVEENGN game-state block.</summary>
public readonly record struct DosSaveRawQuests(
    byte[] MainQuest11,
    byte[] ArtifactQuest19,
    byte[] TavernErrands164,
    byte[] PalaceQuests208,
    byte[] FailedQuests48,
    byte[] ActiveFaces9,
    ushort ActiveQuestPtr)
{
    /// <summary>Default DOS DGROUP pointer value for an idle active quest pointer (0x0DCA).</summary>
    public const ushort DefaultActiveQuestPtr = 0x0DCA;
}
