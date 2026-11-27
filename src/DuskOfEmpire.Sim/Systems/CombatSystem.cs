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
            pose.FacingRadians = desired;
            var aimStep = ctx.TurnRateDegPerSec * (MathF.PI / 180f) * ctx.FixedDt;
            pose.AimRadians = CombatRules.Approach(pose.AimRadians, pose.FacingRadians, aimStep);
        }

        if (arms.ShotLife > 0f)
        {
            arms.ShotLife = MathF.Max(0f, arms.ShotLife - ctx.FixedDt);
            arms.ShowShot = arms.ShotLife > 0f;
        }

        if (ctx.Input.SelectPrimary)
            arms.Weapon = 0;
        if (ctx.Input.SelectSecondary)
            arms.Weapon = 1;

        var direction = new Vector2(MathF.Cos(pose.AimRadians), MathF.Sin(pose.AimRadians));
        if (ctx.Input.Fire)
            TryShot(ctx, pose, ref arms, direction);
        if (ctx.Input.Kick)
            TryKick(ctx, pose, ref arms, direction);
    }

    private static void TryShot(in SimContext ctx, Pose pose, ref Arms arms, Vector2 direction)
    {
        var range = arms.Weapon == 0 ? ctx.PrimaryRangeM : ctx.SecondaryRangeM;
        // shortcut: tracer stays 0.2 s so the full range can be seen; no named duration yet
        arms.ShotLife = 0.2f;
        arms.ShowShot = true;
        arms.ShotTo = pose.Position + direction * range;
    }

    private static void TryKick(in SimContext ctx, Pose pose, ref Arms arms, Vector2 direction)
    {
        var distance = ctx.Collision.Cast(pose.Position, direction, ctx.KickContactM);
        arms.ShowKick = true;
        arms.KickTo = pose.Position + direction * distance;
    }
}
