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

// Demo starters: CONCEPT does not name these radii or timers.
public sealed class NoiseSection
{
    public float StepRadiusM { get; set; } = 7f;
    public float ShotRadiusM { get; set; } = 32f;
    public float WallHearShare { get; set; } = 0.4f;
    public float SightM { get; set; } = 10f;
    public float SearchSec { get; set; } = 3f;
    public float LoseSec { get; set; } = 2f;
}

// Demo starters: three capture pads on the quarter, waves 2/2/3.
public sealed class HordeSection
{
    public float CaptureX { get; set; } = 6f;
    public float CaptureY { get; set; } = 0.4f;
    public float Node2X { get; set; } = 10f;
    public float Node2Y { get; set; } = 26f;
    public float Node3X { get; set; } = 10f;
    public float Node3Y { get; set; } = 40f;
    public float CaptureRadiusM { get; set; } = 2.2f;
    public float CaptureSec { get; set; } = 8f;
    public float Node3CaptureSec { get; set; } = 14f;
    public int Wave1Count { get; set; } = 3;
    public int Wave2Count { get; set; } = 4;
    public int Node2Wave1Count { get; set; } = 3;
    public int Node2Wave2Count { get; set; } = 4;
    public int Node3Wave1Count { get; set; } = 3;
    public int Node3Wave2Count { get; set; } = 4;
    public int Node3Wave3Count { get; set; } = 5;
    public float WaveGapSec { get; set; } = 6f;
    public float WaveSpawnM { get; set; } = 14f;
    public float SeparateM { get; set; } = 0.9f;
    public float CoverX { get; set; } = 6f;
    public float CoverY { get; set; } = 10.2f;
    public int CoverCount { get; set; } = 3;
    public float Node1FromX { get; set; } = 6f;
    public float Node1FromY { get; set; } = 16f;
    public float Node2FromX { get; set; } = -6f;
    public float Node2FromY { get; set; } = 22f;
    public float Node3FromX { get; set; } = 10f;
    public float Node3FromY { get; set; } = 56f;
    public float WombX { get; set; } = 14f;
    public float WombY { get; set; } = 26f;
    public float StalkerX { get; set; } = 5.5f;
    public float StalkerY { get; set; } = 42f;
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
    public NoiseSection Noise { get; set; } = new();
    public HordeSection Horde { get; set; } = new();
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
