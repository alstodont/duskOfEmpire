using System.Numerics;
using Arch.Core;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Sim.Systems;

public sealed class CombatSystem : ISimSystem
{
    private readonly QueryDescription _npcs = new QueryDescription().WithAll<Npc, Pose>();
    private readonly List<Entity> _dead = new();
    private readonly CueBoard? _cues;
    private bool _shotCued;

    public CombatSystem(CueBoard? cues = null) => _cues = cues;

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
        if (CombatRules.TakeFire(ctx.Input.Fire, arms.Flashing || arms.ShotFlying, ref arms.FireWaiting))
            arms.Flashing = true;
        if (arms.Flashing)
        {
            var before = arms.FlashTime;
            arms.FlashTime += ctx.FixedDt;
            if (StrikeRules.Flash(before, arms.FlashTime, StrikeRules.FlashAt)
                && !arms.ShotFlying
                && CombatRules.InSector(pose.FacingRadians, pose.Position, pose.Position + direction, ctx.StanceHalfAngleDeg))
            {
                arms.ShotFlying = true;
                arms.ShotFrom = pose.Position;
                arms.ShotDir = direction;
                arms.ShotTraveled = 0f;
                if (!_shotCued)
                {
                    _cues?.Add(CueKind.Shot);
                    _shotCued = true;
                }
            }

            if (arms.FlashTime >= 1f / FrameRules.MaxCycles)
            {
                arms.Flashing = false;
                arms.FlashTime = 0f;
                _shotCued = false;
            }
        }

        if (arms.ShotFlying)
            AdvanceShot(ctx, pose, ref arms);
        StepKick(ctx, pose, ref arms, direction);
    }

    private void AdvanceShot(in SimContext ctx, Pose pose, ref Arms arms)
    {
        var remain = ctx.StanceRangeM - arms.ShotTraveled;
        var step = MathF.Min(NpcRules.RayStep(ctx.StanceRangeM, ctx.TickRate, ctx.FixedDt), remain);
        if (step <= 0.0001f)
        {
            arms.ShotFlying = false;
            return;
        }

        var start = arms.ShotFrom + arms.ShotDir * arms.ShotTraveled;
        step = ClipToSector(pose, start, arms.ShotDir, step, ctx.StanceRangeM, ctx.StanceHalfAngleDeg);
        if (step <= 0.0001f)
        {
            arms.ShotFlying = false;
            return;
        }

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
        var inside = Sight.InCone(pose.Position, pose.FacingRadians, arms.ShotTo, ctx.StanceRangeM + 0.02f, ctx.StanceHalfAngleDeg);
        if (struckAny && inside)
        {
            ref var npc = ref world.Get<Npc>(struck);
            npc.Health = NpcRules.AfterRay(npc.Health);
            _cues?.Add(CueKind.Hit);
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
        else if (!inside || best < step - 0.0001f || arms.ShotTraveled >= ctx.StanceRangeM - 0.0001f)
        {
            arms.ShotFlying = false;
        }

        for (var i = 0; i < _dead.Count; i++)
            world.Destroy(_dead[i]);
        _dead.Clear();
    }

    private void StepKick(in SimContext ctx, Pose pose, ref Arms arms, Vector2 direction)
    {
        if (ctx.Input.Kick && !arms.KickPlaying)
        {
            arms.KickPlaying = true;
            arms.KickTime = 0f;
            arms.KickSpent = false;
        }

        if (!arms.KickPlaying)
            return;
        if (!arms.KickSpent)
        {
            var reach = ctx.Collision.Cast(pose.Position, direction, ctx.KickContactM);
            arms.KickSpent = ApplyKick(ctx, pose.Position, direction, reach);
            arms.KickTo = pose.Position + direction * reach;
        }

        arms.ShowKick = true;
        arms.KickTime += ctx.FixedDt;
        if (arms.KickTime >= 1f / FrameRules.MaxCycles)
            arms.KickPlaying = false;
    }

    private bool ApplyKick(in SimContext ctx, Vector2 origin, Vector2 direction, float reach)
    {
        var facing = MathF.Atan2(direction.Y, direction.X);
        var world = ctx.World;
        var damage = (int)ctx.KickDamage;
        var hit = false;
        world.Query(in _npcs, (Entity entity, ref Npc npc, ref Pose body) =>
        {
            if (npc.Health <= 0)
                return;
            if (!StrikeRules.FrontHit(origin, facing, body.Position, NpcRules.Half(npc.Kind), reach, StrikeRules.FrontHalf))
                return;
            npc.Health -= damage;
            if (npc.Health < 0)
                npc.Health = 0;
            hit = true;
            _cues?.Add(CueKind.Strike);
            if (npc.Health == 0)
                _dead.Add(entity);
        });
        for (var i = 0; i < _dead.Count; i++)
            world.Destroy(_dead[i]);
        _dead.Clear();

        var passage = ctx.Passage;
        if (passage is not null && StrikeRules.FrontHit(origin, facing, passage.Center, passage.Half.X, reach, StrikeRules.FrontHalf))
        {
            passage.Shove(direction, FrameRules.KickShift(80f, 90f, ctx.MoveSpeedMps));
            hit = true;
        }

        return hit;
    }

    private static float ClipToSector(
        Pose pose,
        Vector2 start,
        Vector2 dir,
        float step,
        float range,
        float halfAngleDeg)
    {
        var end = start + dir * step;
        if (Sight.InCone(pose.Position, pose.FacingRadians, end, range + 0.02f, halfAngleDeg))
            return step;
        var lo = 0f;
        var hi = step;
        for (var i = 0; i < 12; i++)
        {
            var mid = (lo + hi) * 0.5f;
            var point = start + dir * mid;
            if (Sight.InCone(pose.Position, pose.FacingRadians, point, range + 0.02f, halfAngleDeg))
                lo = mid;
            else
                hi = mid;
        }

        return lo;
    }
}
