using System.Numerics;
using Arch.Core;

namespace DuskOfEmpire.Core.Ecs;

public enum NpcKind : byte
{
    Zombie,
    Womb,
    Crab,
    Herder,
    Wailer,
    RoamingWailer,
    Barrel,
    Beast,
    Modest,
    Stalker,
    Hunter,
}

public struct Npc
{
    public NpcKind Kind;
    public int Health;
    public float Clock;
    public int Brought;
    public Entity Owner;
    public bool Held;
    public bool ShotFlying;
    public float ShotTraveled;
    public Vector2 ShotFrom;
    public Vector2 ShotDir;
    public float ShotWait;
    public int Clip;
    public float ClipTime;
    public bool Spent;
    public bool Touched;
    public float Flee;
    public bool Flashing;
    public float Travel;
    public FigureLook Look;
    public byte Alert;
    public Vector2 LastHeard;
    public float SearchClock;
    public bool Horde;
}

public readonly struct FigureLook
{
    public FigureLook(
        byte head,
        byte chest,
        byte pelvis,
        byte arms,
        byte legs,
        byte weapon,
        byte stripCount,
        byte strip0,
        byte strip1,
        byte strip2)
    {
        Head = head;
        Chest = chest;
        Pelvis = pelvis;
        Arms = arms;
        Legs = legs;
        Weapon = weapon;
        StripCount = stripCount;
        Strip0 = strip0;
        Strip1 = strip1;
        Strip2 = strip2;
    }

    public byte Head { get; }
    public byte Chest { get; }
    public byte Pelvis { get; }
    public byte Arms { get; }
    public byte Legs { get; }
    public byte Weapon { get; }
    public byte StripCount { get; }
    public byte Strip0 { get; }
    public byte Strip1 { get; }
    public byte Strip2 { get; }

    public int Slot(string name) => name switch
    {
        "head" => Head,
        "chest" => Chest,
        "pelvis" => Pelvis,
        "arms" => Arms,
        "legs" => Legs,
        "weapon" => Weapon,
        _ => 0,
    };

    public static FigureLook For(NpcKind kind, int n)
    {
        if (kind is NpcKind.Barrel or NpcKind.Crab)
            return new FigureLook(0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        byte Pick(int count) => (byte)((n & int.MaxValue) % count);
        return new FigureLook(
            0,
            0,
            0,
            0,
            0,
            kind == NpcKind.Hunter ? Pick(2) : (byte)0,
            (byte)(n % 4),
            Pick(6),
            (byte)((n + 2) % 6),
            (byte)((n + 4) % 6));
    }
}

public readonly record struct NpcView(
    NpcKind Kind,
    Vector2 Position,
    float FacingRadians,
    float Half,
    float Travel,
    int Clip,
    bool Tracer,
    Vector2 TracerAt,
    float ClipTime,
    bool Flashing,
    float FlashTime,
    int Health,
    float Speed,
    FigureLook Look);
