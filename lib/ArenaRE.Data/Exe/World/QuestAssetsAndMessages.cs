namespace ArenaRE;

/// <summary>Quest UI messages, confirmation assets, and endgame asset filenames unpacked from the executable.</summary>
public readonly record struct QuestAssetsAndMessages(
    byte[] TextSkipMarker4Bytes,
    string TakeQuestItemFormat,
    string InformantDialogueFilename,
    string MainQuestAlreadyMetMessage,
    string InventoryFullMessage,
    string NotEnoughGoldMessage,
    string ConfirmPictureAsset,
    QuestEndgameAssets Endgame);
