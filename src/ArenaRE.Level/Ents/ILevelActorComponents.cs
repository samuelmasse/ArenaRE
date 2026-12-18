namespace ArenaRE;

/// <summary>Actor-specific ECS components for creatures, guards, and townsfolk in <see cref="LevelEntArena"/>.</summary>
[Components]
public interface ILevelActorComponents
{
    int ActorSlot { get; set; }
    int CreatureTypeId { get; set; }
    int ActorLevel { get; set; }
    int NpcClassId { get; set; }
    int SpellPoints { get; set; }
    int ArmorRating { get; set; }
    int DamageBonus { get; set; }
    int Hp { get; set; }
    int MaxHp { get; set; }
    int AiState { get; set; }
    int AttackCooldown { get; set; }
    ushort PaletteSeed { get; set; }
    ActorBehaviorFlags ActorFlags { get; set; }
    ActorIdentity ActorIdentity { get; set; }
    ActorAttributes ActorAttributes { get; set; }
    ActorEquipment ActorEquipment { get; set; }
    ActorBehavior ActorBehavior { get; set; }
    ActorSpawnOrigin ActorSpawnOrigin { get; set; }
    int[] InnateSpells { get; set; }
    ushort MagicRecordId { get; set; }
    ActorMagicState ActorMagic { get; set; }
}
