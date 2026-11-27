using System.Numerics;
using Arch.Core;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Sim.Systems;

public sealed class NpcSystem : ISimSystem
{
    private readonly IMatchConfig _match;
    private readonly QueryDescription _npcs = new QueryDescription().WithAll<Npc, Pose>();
    private readonly List<Entity> _crabOwners = new();
    private readonly List<Birth> _births = new();

    public NpcSystem(IMatchConfig match) => _match = match;

    public void Update(in SimContext ctx)
    {
        var world = ctx.World;
        var collision = ctx.Collision;
        var playerPose = world.Get<Pose>(ctx.Player);
        var playerEntity = ctx.Player;
        var player = playerPose.Position;
        var facing = playerPose.FacingRadians;
        var playerHalf = ctx.PlayerHalfM;
        var stanceRange = ctx.StanceRangeM;
        var stanceHalf = ctx.StanceHalfAngleDeg;
        var tickRate = ctx.TickRate;
        var dt = ctx.FixedDt;
        var womb = _match.Snapshot.Womb;
        var herder = _match.Snapshot.Herder;
        {
            ref var vital = ref world.Get<Vital>(ctx.Player);
            NpcRules.TickPoison(ref vital, dt);
        }
        _crabOwners.Clear();
        world.Query(in _npcs, (ref Npc npc) =>
        {
            if (npc.Kind == NpcKind.Crab)
                _crabOwners.Add(npc.Owner);
        });

        _births.Clear();
        world.Query(in _npcs, (Entity entity, ref Npc npc, ref Pose pose) =>
        {
            var alive = !world.Get<Vital>(playerEntity).Gone;
            var half = NpcRules.Half(npc.Kind);
            switch (npc.Kind)
            {
                case NpcKind.Zombie:
                    npc.Travel += Approach(collision, player, dt, NpcRules.ApproachMps, half, ref pose);
                    Strike(world, playerEntity, player, playerHalf, ref npc, pose, dt, alive, 1, false);
                    break;
                case NpcKind.Womb:
                    StepWomb(entity, ref npc, pose.Position, dt, womb);
                    break;
                case NpcKind.Herder:
                    StepHerder(ref npc, pose.Position, player, dt, herder);
                    break;
                case NpcKind.Wailer:
                    if (NpcRules.Chases(npc.Health, NpcRules.WailerHealth, alive))
                        npc.Travel += Approach(collision, player, dt, NpcRules.ApproachMps, half, ref pose);
                    break;
                case NpcKind.RoamingWailer:
                    var roam = NpcRules.Chases(npc.Health, NpcRules.WailerHealth, alive)
                        ? player
                        : NpcRules.AsideTarget(pose.Position, player);
                    npc.Travel += Approach(collision, roam, dt, NpcRules.ApproachMps, half, ref pose);
                    break;
                case NpcKind.Beast:
                    npc.Travel += Approach(collision, player, dt, NpcRules.BeastMps, half, ref pose);
                    Strike(world, playerEntity, player, playerHalf, ref npc, pose, dt, alive, 2, true);
                    break;
                case NpcKind.Modest:
                    if (NpcRules.ModestCloses(player, facing, pose.Position, stanceRange, stanceHalf))
                        npc.Travel += Approach(collision, player, dt, NpcRules.ApproachMps, half, ref pose);
                    Strike(world, playerEntity, player, playerHalf, ref npc, pose, dt, alive, 1, false);
                    break;
                case NpcKind.Stalker:
                    if (npc.Health < NpcRules.StalkerHealth)
                        npc.Travel += Approach(collision, NpcRules.AwayPoint(pose.Position, player), dt, NpcRules.ApproachMps, half, ref pose);
                    break;
                case NpcKind.Hunter:
                    StepHunter(world, collision, playerEntity, player, playerHalf, stanceRange, stanceHalf, tickRate, dt, ref npc, ref pose, alive);
                    break;
            }
        });

        for (var i = 0; i < _births.Count; i++)
        {
            var birth = _births[i];
            NpcSpawn.Create(world, birth.Kind, birth.Position, birth.Facing, birth.Owner);
        }
    }

    private static float Approach(ICollisionWorld collision, Vector2 target, float dt, float mps, float half, ref Pose pose)
    {
        var before = pose.Position;
        var delta = target - pose.Position;
        var blocked = false;
        if (delta.LengthSquared() > 0.0001f)
        {
            var length = delta.Length();
            blocked = collision.Cast(pose.Position, delta / length, length) < length - 0.001f;
            pose.FacingRadians = MathF.Atan2(delta.Y, delta.X);
        }

        var next = NpcRules.StepToward(pose.Position, target, dt, blocked, mps);
        pose.Position = collision.Move(pose.Position, new Vector2(half, half), next - pose.Position);
        return Vector2.Distance(before, pose.Position);
    }

    private static void Strike(
        World world,
        Entity playerEntity,
        Vector2 player,
        float playerHalf,
        ref Npc npc,
        Pose pose,
        float dt,
        bool alive,
        int clips,
        bool hands)
    {
        var overlap = NpcRules.Overlap(pose.Position, NpcRules.Half(npc.Kind), player, playerHalf);
        var closing = hands && npc.Clip > 0;
        var zone = npc.Clip >= 0 && (hands
            ? StrikeRules.HandsHit(pose.Position, pose.FacingRadians, player, playerHalf)
            : StrikeRules.FrontHit(pose.Position, pose.FacingRadians, player, playerHalf, StrikeRules.FrontReach, StrikeRules.FrontHalf));
        var tick = StrikeRules.Tick(
            ref npc.Clip,
            ref npc.ClipTime,
            ref npc.Spent,
            dt,
            clips,
            overlap,
            zone,
            closing ? NpcRules.BeastHit : 1,
            closing,
            alive);
        if (tick.Damage <= 0)
            return;
        ref var vital = ref world.Get<Vital>(playerEntity);
        var before = vital.Health;
        NpcRules.Hurt(ref vital, tick.Damage);
        if (!tick.Knock || vital.Health >= before)
            return;
        vital.Down = NpcRules.DownSec;
        vital.Rise = 0f;
    }

    private void StepWomb(Entity entity, ref Npc npc, Vector2 position, float dt, WombSection womb)
    {
        if (womb.PeriodSec <= 0f)
            return;
        npc.Clock += dt;
        if (npc.Clock < womb.PeriodSec)
            return;
        npc.Clock -= womb.PeriodSec;
        var alive = 0;
        for (var i = 0; i < _crabOwners.Count; i++)
        {
            if (_crabOwners[i] == entity)
                alive++;
        }

        var cap = NpcRules.CrabCap(npc.Health, NpcRules.WombHealth, womb.CapFull, womb.CapHurt);
        var litter = NpcRules.Litter(alive, cap, womb.Litter);
        // shortcut: 0.3 m only separates the litter from the womb; the shield radius is unset, so hits stay on the womb
        var ring = NpcRules.Half(NpcKind.Womb) + NpcRules.Half(NpcKind.Crab) + 0.3f;
        for (var i = 0; i < litter; i++)
        {
            var angle = (alive + i) * (MathF.PI * 2f / 3f);
            var offset = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * ring;
            _births.Add(new Birth(NpcKind.Crab, position + offset, angle, entity));
        }
    }

    private void StepHerder(ref Npc npc, Vector2 position, Vector2 player, float dt, HerderSection herder)
    {
        npc.Clock += dt;
        if (npc.Brought >= NpcRules.HerderBrought(npc.Clock, herder.FirstSec, herder.RepeatSec))
            return;
        npc.Brought++;
        // shortcut: the pull-radius edge is unset, so the extra zombie appears beside the herder
        var point = position + new Vector2(0.9f, 0f);
        if (Vector2.DistanceSquared(point, player) < 0.04f)
            point += new Vector2(0f, 1f);
        var delta = player - point;
        var facing = delta.LengthSquared() < 0.0001f ? 0f : MathF.Atan2(delta.Y, delta.X);
        _births.Add(new Birth(NpcKind.Zombie, point, facing, default));
    }

    private static void StepHunter(
        World world,
        ICollisionWorld collision,
        Entity playerEntity,
        Vector2 player,
        float playerHalf,
        float stanceRange,
        float stanceHalf,
        float tickRate,
        float dt,
        ref Npc npc,
        ref Pose pose,
        bool alive)
    {
        var toPlayer = player - pose.Position;
        if (toPlayer.LengthSquared() > 0.0001f)
            pose.FacingRadians = MathF.Atan2(toPlayer.Y, toPlayer.X);
        if (npc.ShotFlying)
        {
            AdvanceHunter(world, collision, playerEntity, player, playerHalf, stanceRange, stanceHalf, tickRate, dt, ref npc, pose);
            return;
        }

        if (!npc.Flashing)
        {
            var range = NpcRules.HunterRange(stanceRange);
            if (alive && Sight.InCone(pose.Position, pose.FacingRadians, player, range, stanceHalf))
            {
                npc.Flashing = true;
                npc.ShotWait = 0f;
            }

            return;
        }

        var before = npc.ShotWait;
        npc.ShotWait += dt;
        if (StrikeRules.Flash(before, npc.ShotWait, StrikeRules.FlashAt))
        {
            npc.ShotFlying = true;
            npc.ShotFrom = pose.Position;
            npc.ShotDir = new Vector2(MathF.Cos(pose.FacingRadians), MathF.Sin(pose.FacingRadians));
            npc.ShotTraveled = 0f;
            AdvanceHunter(world, collision, playerEntity, player, playerHalf, stanceRange, stanceHalf, tickRate, dt, ref npc, pose);
        }

        if (npc.ShotWait < StrikeRules.ClipSec)
            return;
        npc.Flashing = false;
        npc.ShotWait = 0f;
    }

    private static void AdvanceHunter(
        World world,
        ICollisionWorld collision,
        Entity playerEntity,
        Vector2 player,
        float playerHalf,
        float stanceRange,
        float stanceHalf,
        float tickRate,
        float dt,
        ref Npc npc,
        Pose pose)
    {
        var range = NpcRules.HunterRange(stanceRange);
        var remain = range - npc.ShotTraveled;
        var step = MathF.Min(NpcRules.HunterStep(stanceRange, tickRate, dt), remain);
        if (step <= 0.0001f)
        {
            EndShot(ref npc);
            return;
        }

        var start = npc.ShotFrom + npc.ShotDir * npc.ShotTraveled;
        // 0.02 m keeps a step that lands on the 4 m rim from reading as outside the cone
        if (!Sight.InCone(pose.Position, pose.FacingRadians, start + npc.ShotDir * step, range + 0.02f, stanceHalf))
        {
            EndShot(ref npc);
            return;
        }

        var best = collision.Cast(start, npc.ShotDir, step);
        var hit = false;
        ref var vital = ref world.Get<Vital>(playerEntity);
        if (NpcRules.BodyDistance(start, npc.ShotDir, best, player, playerHalf, out var distance))
        {
            best = distance;
            hit = true;
        }

        npc.ShotTraveled += best;
        if (hit)
            NpcRules.Hurt(ref vital, NpcRules.HunterDamage);
        if (hit || best < step - 0.0001f || npc.ShotTraveled >= range - 0.0001f)
            EndShot(ref npc);
    }

    private static void EndShot(ref Npc npc) => npc.ShotFlying = false;

    private readonly record struct Birth(NpcKind Kind, Vector2 Position, float Facing, Entity Owner);
}
