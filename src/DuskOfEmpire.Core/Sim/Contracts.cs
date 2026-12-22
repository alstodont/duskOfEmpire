using System.Numerics;
using Arch.Core;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Map;
using DuskOfEmpire.Core.Math;

namespace DuskOfEmpire.Core.Sim;

public interface ISimClock
{
    float TickRate { get; }
    int TickIndex { get; }
    void Step(float fixedDt);
}

public interface ISimSystem
{
    void Update(in SimContext ctx);
}

public interface IRenderSystem
{
    void Render(in RenderContext ctx);
}

public readonly record struct MapMark(int X, int Y);

public interface IClientMemory
{
    int StageAt(Vector2 point);
    bool HasPhantom { get; }
    Vector2 PhantomPosition { get; }
    float PhantomFacing { get; }
    bool PhantomSwing { get; }
    bool PhantomShot { get; }
    bool PhantomHidden { get; }
    int PhantomClip { get; }
    float PhantomClipTime { get; }
    FigureLook PhantomLook { get; }
    IReadOnlyList<MapMark> Visited { get; }
}

public readonly struct InputFrame
{
    public InputFrame(
        Vector2 move,
        Vector2 aimWorld,
        bool fire = false,
        bool kick = false,
        bool selectPrimary = false,
        bool selectSecondary = false)
    {
        Move = move;
        AimWorld = aimWorld;
        Fire = fire;
        Kick = kick;
        SelectPrimary = selectPrimary;
        SelectSecondary = selectSecondary;
    }

    public Vector2 Move { get; }
    public Vector2 AimWorld { get; }
    public bool Fire { get; }
    public bool Kick { get; }
    public bool SelectPrimary { get; }
    public bool SelectSecondary { get; }
}

public interface IInputSource
{
    InputFrame Current { get; }
}

public sealed class Passage
{
    public Vector2 Center;
    public Vector2 Half;

    public void Shove(Vector2 direction, float distance)
    {
        var length = direction.Length();
        if (length < 0.0001f || distance <= 0f)
            return;
        Center += direction / length * distance;
    }
}

public interface ICollisionWorld
{
    Vector2 Move(Vector2 position, Vector2 halfExtents, Vector2 delta);
    float Cast(Vector2 origin, Vector2 direction, float length);
}

public readonly struct SimContext
{
    public float FixedDt { get; init; }
    public float TickRate { get; init; }
    public InputFrame Input { get; init; }
    public World World { get; init; }
    public Entity Player { get; init; }
    public ICollisionWorld Collision { get; init; }
    public float PlayerHalfM { get; init; }
    public float MoveSpeedMps { get; init; }
    public float TurnRateDegPerSec { get; init; }
    public float StanceHalfAngleDeg { get; init; }
    public float StanceRangeM { get; init; }
    public float KickContactM { get; init; }
    public float PrimaryRangeM { get; init; }
    public float SecondaryRangeM { get; init; }
    public float KickDamage { get; init; }
    public Passage? Passage { get; init; }
    public IReadOnlyList<ICollider> Walls { get; init; }
    public IReadOnlyList<NoiseEvent> Noises { get; init; }
}

public readonly record struct NoiseEvent(Vector2 At, float RadiusM);

public readonly struct RenderContext
{
    public Vector2 PlayerPosition { get; init; }
    public float PlayerFacingRadians { get; init; }
    public float PlayerAimRadians { get; init; }
    public float PlayerHalfM { get; init; }
    public float RoofHideRadiusM { get; init; }
    public float PeekRadiusM { get; init; }
    public float NearSightM { get; init; }
    public float StanceRangeM { get; init; }
    public float StanceHalfAngleDeg { get; init; }
    public bool LampOn { get; init; }
    public bool ShowShot { get; init; }
    public Vector2 ShotFrom { get; init; }
    public Vector2 ShotTo { get; init; }
    public bool ShowKick { get; init; }
    public Vector2 KickTo { get; init; }
    public IReadOnlyList<ICollider> Colliders { get; init; }
    public IReadOnlyList<HouseView> Houses { get; init; }
    public IClientMemory Memory { get; init; }
    public float MapCellM { get; init; }
    public IReadOnlyList<NpcView> Bodies { get; init; }
    public float MoveSpeedMps { get; init; }
    public bool PlayerPresent { get; init; }
    public int Weapon { get; init; }
    public float PlayerTravel { get; init; }
    public float PlayerMoveRadians { get; init; }
    public bool ShotFlying { get; init; }
    public Vector2 Cabinet { get; init; }
    public Vector2 CabinetHalf { get; init; }
    public bool PlayerFlashing { get; init; }
    public float PlayerFlashTime { get; init; }
    public bool PlayerKicking { get; init; }
    public float PlayerKickTime { get; init; }
    public float PlayerDown { get; init; }
    public float PlayerRise { get; init; }
    public IReadOnlyList<Vector2> Allies { get; init; }
    public IReadOnlyList<Aabb> Blocks { get; init; }
    public Vector2 Capture0 { get; init; }
    public Vector2 Capture1 { get; init; }
    public Vector2 Capture2 { get; init; }
    public float CaptureRadiusM { get; init; }
    public int NodesCaptured { get; init; }
}
