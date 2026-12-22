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
        ref var arms = ref ctx.World.Get<Arms>(ctx.Player);
        var move = locked ? Vector2.Zero : ctx.Input.Move;
        if (move.LengthSquared() > 1f)
            move = Vector2.Normalize(move);
        var half = new Vector2(ctx.PlayerHalfM, ctx.PlayerHalfM);
        var before = pose.Position;
        pose.Position = ctx.Collision.Move(pose.Position, half, move * ctx.MoveSpeedMps * ctx.FixedDt);
        var walked = pose.Position - before;
        arms.Travel += walked.Length();
        if (walked.LengthSquared() > 0.0000001f)
            arms.MoveRadians = MathF.Atan2(walked.Y, walked.X);
    }
}
