using System.Numerics;
using Arch.Core;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Sim.Systems;

public sealed class CombatSystem : ISimSystem
{
    public void Update(in SimContext ctx)
    {
        ref var pose = ref ctx.World.Get<Pose>(ctx.Player);
        ref var arms = ref ctx.World.Get<Arms>(ctx.Player);
        var cursor = ctx.Input.AimWorld - pose.Position;
        if (cursor.LengthSquared() > 0.000001f)
        {
            var desired = MathF.Atan2(cursor.Y, cursor.X);
            var aimStep = ctx.TurnRateDegPerSec * 0.9f * (MathF.PI / 180f) * ctx.FixedDt;
            var viewStep = ctx.TurnRateDegPerSec * (MathF.PI / 180f) * ctx.FixedDt;
            pose.AimRadians = CombatRules.Approach(pose.AimRadians, desired, aimStep);
            pose.FacingRadians = CombatRules.Approach(pose.FacingRadians, pose.AimRadians, viewStep);
        }

        if (ctx.Input.SelectPrimary)
            arms.Weapon = 0;
        if (ctx.Input.SelectSecondary)
            arms.Weapon = 1;

        var direction = new Vector2(MathF.Cos(pose.FacingRadians), MathF.Sin(pose.FacingRadians));
        if (ctx.Input.Fire)
            TryShot(ctx, pose, ref arms, direction);
        if (ctx.Input.Kick)
            TryKick(ctx, pose, ref arms, direction);
    }

    private static void TryShot(in SimContext ctx, Pose pose, ref Arms arms, Vector2 direction)
    {
        var distance = ctx.Collision.Cast(pose.Position, direction, ctx.StanceRangeM);
        var end = pose.Position + direction * distance;
        if (!CombatRules.InSector(pose.FacingRadians, pose.Position, end, ctx.StanceHalfAngleDeg))
            return;
        arms.ShowShot = true;
        arms.ShotTo = end;
    }

    private static void TryKick(in SimContext ctx, Pose pose, ref Arms arms, Vector2 direction)
    {
        var distance = ctx.Collision.Cast(pose.Position, direction, ctx.KickContactM);
        arms.ShowKick = true;
        arms.KickTo = pose.Position + direction * distance;
    }
}
