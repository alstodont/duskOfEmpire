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
    public bool Flashing;
    public float Travel;
}

public readonly record struct NpcView(NpcKind Kind, Vector2 Position, float FacingRadians, float Half, float Travel, int Clip, bool Tracer, Vector2 TracerAt);
