namespace DuskOfEmpire.Core.Config;

public sealed class MemorySection
{
    public float MemoryClearSec { get; set; } = 20f;
    public float MemoryLightSec { get; set; } = 30f;
    public float MemoryStrongSec { get; set; } = 45f;
    public float MemorySilhouetteSec { get; set; } = 45f;
    public float MemoryClassShiftSec { get; set; } = 5f;
}

public sealed class PvpveSection;

public sealed class WombSection
{
    public float PeriodSec { get; set; } = 20f;
    public int Litter { get; set; } = 3;
    public int CapFull { get; set; } = 20;
    public int CapHurt { get; set; } = 50;
}

public sealed class HerderSection
{
    public float FirstSec { get; set; } = 30f;
    public float RepeatSec { get; set; } = 60f;
}

public sealed class ItemSection;

public sealed class SlotSection;

public sealed class LootSection
{
    public float GroundCleanupSec { get; init; } = 300f;
    public float TopLootWindowSec { get; init; } = 600f;
    public float ShooterConsumableCooldownSec { get; init; } = 30f;
}

public sealed class GameConfig
{
    public MemorySection Memory { get; init; } = new();
    public PvpveSection Pvpve { get; init; } = new();
    public WombSection Womb { get; init; } = new();
    public HerderSection Herder { get; init; } = new();
    public ItemSection Item { get; init; } = new();
    public SlotSection Slots { get; init; } = new();
    public LootSection Loot { get; init; } = new();
    public int FriendlyFirePct { get; init; } = 10;
    public int RespawnPvpveSec { get; init; } = 30;
    public float PlayerHalfM { get; init; } = 0.4f;
    public float MoveSpeedMps { get; init; } = 6f;
    public float RoofHideRadiusM { get; init; } = 1.5f;
    public float PeekRadiusM { get; init; } = 4f;
    public float TurnRateDegPerSec { get; init; } = 180f;
    public float StanceHalfAngleDeg { get; init; } = 30f;
    public float StanceRangeM { get; init; } = 4f;
    public float KickRangeM { get; init; } = 1f;
    public float KickContactM { get; init; } = 0.75f;
    public float KickDamage { get; init; } = 1f;
    public float PlayerMassKg { get; init; } = 80f;
    public float CrateMassKg { get; init; } = 15f;
    public float NearSightM { get; init; } = 0.75f;
    public float PrimaryRangeM { get; init; } = 12f;
    public float SecondaryRangeM { get; init; } = 6f;
}
