using System.Numerics;
using Arch.Core;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Sim.Systems;

public sealed class CombatSystem : ISimSystem
{
    private readonly QueryDescription _npcs = new QueryDescription().WithAll<Npc, Pose>();
    private readonly List<Entity> _dead = new();

    public void Update(in SimContext ctx)
    {
        if (ctx.World.Get<Vital>(ctx.Player).Gone)
        {
            ref var deadArms = ref ctx.World.Get<Arms>(ctx.Player);
            deadArms.ShowShot = false;
            deadArms.ShotFlying = false;
            deadArms.ShowKick = false;
            return;
        }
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
        if (ctx.Input.Fire && !arms.ShotFlying && CombatRules.InSector(pose.FacingRadians, pose.Position, pose.Position + direction, ctx.StanceHalfAngleDeg))
        {
            arms.ShotFlying = true;
            arms.ShotFrom = pose.Position;
            arms.ShotDir = direction;
            arms.ShotTraveled = 0f;
        }

        if (arms.ShotFlying)
            AdvanceShot(ctx, pose, ref arms);
        if (ctx.Input.Kick)
            TryKick(ctx, pose, ref arms, direction);
    }

    private void AdvanceShot(in SimContext ctx, Pose pose, ref Arms arms)
    {
        if (!CombatRules.InSector(pose.FacingRadians, pose.Position, pose.Position + arms.ShotDir, ctx.StanceHalfAngleDeg))
        {
            arms.ShotFlying = false;
            return;
        }

        var remain = ctx.StanceRangeM - arms.ShotTraveled;
        var step = MathF.Min(NpcRules.RayStep(ctx.StanceRangeM, ctx.TickRate, ctx.FixedDt), remain);
        if (step <= 0.0001f)
        {
            arms.ShotFlying = false;
            return;
        }

        var start = arms.ShotFrom + arms.ShotDir * arms.ShotTraveled;
        var world = ctx.World;
        var best = ctx.Collision.Cast(start, arms.ShotDir, step);
        Entity struck = default;
        var struckAny = false;
        var direction = arms.ShotDir;
        world.Query(in _npcs, (Entity entity, ref Npc npc, ref Pose body) =>
        {
            if (!NpcRules.BodyDistance(start, direction, best, body.Position, NpcRules.Half(npc.Kind), out var distance))
                return;
            best = distance;
            struck = entity;
            struckAny = true;
        });

        arms.ShotTraveled += best;
        arms.ShotTo = arms.ShotFrom + arms.ShotDir * arms.ShotTraveled;
        arms.ShowShot = true;
        arms.ShotLife = 0.2f;
        if (struckAny)
        {
            ref var npc = ref world.Get<Npc>(struck);
            npc.Health = NpcRules.AfterRay(npc.Health);
            if (npc.Health == 0)
            {
                if (npc.Kind == NpcKind.Barrel)
                {
                    ref var vital = ref world.Get<Vital>(ctx.Player);
                    var at = world.Get<Pose>(struck).Position;
                    NpcRules.ArmPoison(ref vital, Vector2.Distance(pose.Position, at));
                }

                _dead.Add(struck);
            }
            arms.ShotFlying = false;
        }
        else if (best < step - 0.0001f || arms.ShotTraveled >= ctx.StanceRangeM - 0.0001f)
        {
            arms.ShotFlying = false;
        }

        for (var i = 0; i < _dead.Count; i++)
            world.Destroy(_dead[i]);
        _dead.Clear();
    }

    private static void TryKick(in SimContext ctx, Pose pose, ref Arms arms, Vector2 direction)
    {
        var distance = ctx.Collision.Cast(pose.Position, direction, ctx.KickContactM);
        arms.ShowKick = true;
        arms.KickTo = pose.Position + direction * distance;
    }
}
