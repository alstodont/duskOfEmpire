using System.Numerics;

namespace DuskOfEmpire.Core.Ecs;

public struct Arms
{
    public int Weapon;
    public bool ShowShot;
    public float ShotLife;
    public Vector2 ShotFrom;
    public Vector2 ShotDir;
    public float ShotTraveled;
    public bool ShotFlying;
    public Vector2 ShotTo;
    public bool ShowKick;
    public Vector2 KickTo;
    public bool Flashing;
    public float FlashTime;
    public bool FireWaiting;
    public bool KickPlaying;
    public float KickTime;
    public bool KickSpent;
    public float Travel;
    public float MoveRadians;
}
