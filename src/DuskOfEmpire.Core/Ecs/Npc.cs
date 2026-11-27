using System.Numerics;
using Arch.Core;

namespace DuskOfEmpire.Core.Ecs;

public enum NpcKind : byte
{
    Zombie,
    Womb,
    Crab,
    Herder,
}

public struct Npc
{
    public NpcKind Kind;
    public int Health;
    public float Clock;
    public int Brought;
    public Entity Owner;
}

public readonly record struct NpcView(NpcKind Kind, Vector2 Position, float FacingRadians, float Half);
