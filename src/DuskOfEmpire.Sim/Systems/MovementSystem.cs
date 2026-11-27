using System.Numerics;
using Arch.Core;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Sim.Systems;

public sealed class MovementSystem : ISimSystem
{
    public void Update(in SimContext ctx)
    {
        ref var vital = ref ctx.World.Get<Vital>(ctx.Player);
        if (vital.Gone)
            return;
        var locked = NpcRules.WalkLocked(vital);
        NpcRules.TickStun(ref vital, ctx.FixedDt);
        ref var pose = ref ctx.World.Get<Pose>(ctx.Player);
        var move = locked ? Vector2.Zero : ctx.Input.Move;
        if (move.LengthSquared() > 1f)
            move = Vector2.Normalize(move);
        var half = new Vector2(ctx.PlayerHalfM, ctx.PlayerHalfM);
        pose.Position = ctx.Collision.Move(pose.Position, half, move * ctx.MoveSpeedMps * ctx.FixedDt);
    }
}
