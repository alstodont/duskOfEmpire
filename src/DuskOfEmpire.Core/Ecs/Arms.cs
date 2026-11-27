using System.Numerics;

namespace DuskOfEmpire.Core.Ecs;

public struct Arms
{
    public int Weapon;
    public bool ShowShot;
    public float ShotLife;
    public Vector2 ShotTo;
    public bool ShowKick;
    public Vector2 KickTo;
}
