namespace DuskOfEmpire.Core.Config;

public interface IMatchConfig
{
    GameConfig Snapshot { get; }
    int FriendlyFirePct { get; }
    int RespawnPvpveSec { get; }
    float GroundCleanupSec { get; }
    float TopLootWindowSec { get; }
    float ShooterConsumableCooldownSec { get; }
    float PlayerHalfM { get; }
    float MoveSpeedMps { get; }
    float RoofHideRadiusM { get; }
    float PeekRadiusM { get; }
    float TurnRateDegPerSec { get; }
    float StanceHalfAngleDeg { get; }
    float StanceRangeM { get; }
    float KickRangeM { get; }
    float KickContactM { get; }
    float KickDamage { get; }
    float PlayerMassKg { get; }
    float CrateMassKg { get; }
    float NearSightM { get; }
    float PrimaryRangeM { get; }
    float SecondaryRangeM { get; }
    float MemoryClearSec { get; }
    float MemoryLightSec { get; }
    float MemoryStrongSec { get; }
    float MemorySilhouetteSec { get; }
    float MemoryClassShiftSec { get; }
}

public sealed class MatchConfig : IMatchConfig
{
    public MatchConfig(GameConfig snapshot) => Snapshot = snapshot;

    public GameConfig Snapshot { get; }
    public int FriendlyFirePct => Snapshot.FriendlyFirePct;
    public int RespawnPvpveSec => Snapshot.RespawnPvpveSec;
    public float GroundCleanupSec => Snapshot.Loot.GroundCleanupSec;
    public float TopLootWindowSec => Snapshot.Loot.TopLootWindowSec;
    public float ShooterConsumableCooldownSec => Snapshot.Loot.ShooterConsumableCooldownSec;
    public float PlayerHalfM => Snapshot.PlayerHalfM;
    public float MoveSpeedMps => Snapshot.MoveSpeedMps;
    public float RoofHideRadiusM => Snapshot.RoofHideRadiusM;
    public float PeekRadiusM => Snapshot.PeekRadiusM;
    public float TurnRateDegPerSec => Snapshot.TurnRateDegPerSec;
    public float StanceHalfAngleDeg => Snapshot.StanceHalfAngleDeg;
    public float StanceRangeM => Snapshot.StanceRangeM;
    public float KickRangeM => Snapshot.KickRangeM;
    public float KickContactM => Snapshot.KickContactM;
    public float KickDamage => Snapshot.KickDamage;
    public float PlayerMassKg => Snapshot.PlayerMassKg;
    public float CrateMassKg => Snapshot.CrateMassKg;
    public float NearSightM => Snapshot.NearSightM;
    public float PrimaryRangeM => Snapshot.PrimaryRangeM;
    public float SecondaryRangeM => Snapshot.SecondaryRangeM;
    public float MemoryClearSec => Snapshot.Memory.MemoryClearSec;
    public float MemoryLightSec => Snapshot.Memory.MemoryLightSec;
    public float MemoryStrongSec => Snapshot.Memory.MemoryStrongSec;
    public float MemorySilhouetteSec => Snapshot.Memory.MemorySilhouetteSec;
    public float MemoryClassShiftSec => Snapshot.Memory.MemoryClassShiftSec;
}
