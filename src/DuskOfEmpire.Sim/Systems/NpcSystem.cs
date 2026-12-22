using System.Numerics;
using Arch.Core;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Map;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Sim.Systems;

public sealed class NpcSystem : ISimSystem
{
    private readonly IMatchConfig _match;
    private readonly QueryDescription _npcs = new QueryDescription().WithAll<Npc, Pose>();
    private readonly List<Entity> _crabOwners = new();
    private readonly List<Birth> _births = new();
    private readonly List<Vector2> _zombies = new();
    private readonly List<Vector2> _stalkers = new();
    private readonly List<Entity> _ids = new();
    private readonly List<Vector2> _spots = new();
    private readonly List<float> _halves = new();

    private readonly CueBoard? _cues;

    public NpcSystem(IMatchConfig match, CueBoard? cues = null)
    {
        _match = match;
        _cues = cues;
    }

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
            var poisonBefore = vital.Health;
            NpcRules.TickPoison(ref vital, dt);
            if (vital.Health < poisonBefore)
                _cues?.Add(CueKind.Strike);
        }
        _crabOwners.Clear();
        world.Query(in _npcs, (ref Npc npc) =>
        {
            if (npc.Kind == NpcKind.Crab)
                _crabOwners.Add(npc.Owner);
        });

        _births.Clear();
        _zombies.Clear();
        _stalkers.Clear();
        var walls = ctx.Walls;
        var noise = _match.Snapshot.Noise;
        var noises = ctx.Noises;
        world.Query(in _npcs, (ref Npc npc, ref Pose pose) =>
        {
            if (npc.Kind == NpcKind.Zombie)
                _zombies.Add(pose.Position);
            if (npc.Kind == NpcKind.Stalker && npc.Health > 0)
                _stalkers.Add(pose.Position);
        });
        world.Query(in _npcs, (Entity entity, ref Npc npc, ref Pose pose) =>
        {
            var alive = !world.Get<Vital>(playerEntity).Gone;
            var half = NpcRules.Half(npc.Kind);
            switch (npc.Kind)
            {
                case NpcKind.Zombie:
                    if (Hunts(collision, walls, noise, noises, player, alive, Called(pose.Position), dt, ref npc, ref pose))
                        npc.Travel += ApproachAround(collision, player, dt, NpcRules.ApproachMps, half, ref pose);
                    else if (npc.Alert is NoiseRules.Hunt or NoiseRules.Search)
                        npc.Travel += ApproachAround(collision, npc.LastHeard, dt, NpcRules.ApproachMps, half, ref pose);
                    Strike(world, playerEntity, player, playerHalf, ref npc, pose, dt, alive, 1, false);
                    break;
                case NpcKind.Womb:
                    StepWomb(entity, ref npc, pose.Position, dt, womb);
                    if (!npc.Touched && NpcRules.Overlap(pose.Position, half, player, playerHalf))
                        npc.Touched = true;
                    npc.Travel += Approach(collision, NpcRules.WombPoint(pose.Position, player, npc.Touched), dt, NpcRules.ApproachMps, half, ref pose);
                    break;
                case NpcKind.Crab:
                    npc.Travel += Approach(collision, player, dt, NpcRules.ApproachMps, half, ref pose);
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
                    if (Hunts(collision, walls, noise, noises, player, alive, false, dt, ref npc, ref pose))
                        npc.Travel += ApproachAround(collision, player, dt, NpcRules.BeastMps, half, ref pose);
                    else if (npc.Alert is NoiseRules.Hunt or NoiseRules.Search)
                        npc.Travel += ApproachAround(collision, npc.LastHeard, dt, NpcRules.BeastMps, half, ref pose);
                    // the step clip is not an attack; 1 then 3 stay on spread and close
                    Strike(world, playerEntity, player, playerHalf, ref npc, pose, dt, alive, 2, true);
                    break;
                case NpcKind.Modest:
                    if (Hunts(collision, walls, noise, noises, player, alive, false, dt, ref npc, ref pose)
                        && NpcRules.ModestCloses(player, facing, pose.Position, stanceRange, stanceHalf))
                        npc.Travel += ApproachAround(collision, player, dt, NpcRules.ModestMps, half, ref pose);
                    else if (npc.Alert is NoiseRules.Hunt or NoiseRules.Search)
                        npc.Travel += ApproachAround(collision, npc.LastHeard, dt, NpcRules.ModestMps, half, ref pose);
                    // the pointing clip is not this strike; the back hit stays 1
                    Strike(world, playerEntity, player, playerHalf, ref npc, pose, dt, alive, 1, false);
                    break;
                case NpcKind.Stalker:
                    StepStalker(world, collision, walls, player, dt, ref npc, ref pose, half);
                    break;
                case NpcKind.Hunter:
                    if (Hunts(collision, walls, noise, noises, player, alive, false, dt, ref npc, ref pose))
                        npc.Travel += ApproachAround(collision, player, dt, NpcRules.ApproachMps, half, ref pose);
                    else if (npc.Alert is NoiseRules.Hunt or NoiseRules.Search)
                        npc.Travel += ApproachAround(collision, npc.LastHeard, dt, NpcRules.ApproachMps, half, ref pose);
                    StepHunter(world, collision, playerEntity, player, playerHalf, stanceRange, stanceHalf, tickRate, dt, ref npc, ref pose, alive);
                    break;
            }
        });
        Separate(collision, world);

        for (var i = 0; i < _births.Count; i++)
        {
            var birth = _births[i];
            NpcSpawn.Create(world, birth.Kind, birth.Position, birth.Facing, birth.Owner);
        }
    }

    private bool Called(Vector2 zombie)
    {
        for (var i = 0; i < _stalkers.Count; i++)
        {
            if (NpcRules.InCall(Vector2.Distance(_stalkers[i], zombie)))
                return true;
        }

        return false;
    }

    private static bool Hunts(
        ICollisionWorld collision,
        IReadOnlyList<ICollider>? walls,
        NoiseSection noise,
        IReadOnlyList<NoiseEvent>? events,
        Vector2 player,
        bool alive,
        bool called,
        float dt,
        ref Npc npc,
        ref Pose pose)
    {
        if (!alive)
        {
            npc.Alert = NoiseRules.Idle;
            npc.SearchClock = 0f;
            return false;
        }

        var seen = SeesPlayer(collision, walls, pose.Position, player, noise.SightM);
        var heard = TryHear(collision, walls, noise, events, pose.Position, out var source);
        if (npc.Horde || called || seen)
        {
            npc.Alert = NoiseRules.Hunt;
            npc.LastHeard = player;
            npc.SearchClock = 0f;
            return true;
        }

        if (heard)
        {
            npc.Alert = NoiseRules.Hunt;
            npc.LastHeard = source;
            npc.SearchClock = 0f;
            return false;
        }

        if (npc.Alert == NoiseRules.Idle)
            return false;

        npc.Alert = NoiseRules.Search;
        if (Vector2.Distance(pose.Position, npc.LastHeard) > 0.6f)
            return false;
        npc.SearchClock += dt;
        if (npc.SearchClock < noise.SearchSec + noise.LoseSec)
            return false;
        npc.Alert = NoiseRules.Idle;
        npc.SearchClock = 0f;
        return false;
    }

    private static bool TryHear(
        ICollisionWorld collision,
        IReadOnlyList<ICollider>? walls,
        NoiseSection noise,
        IReadOnlyList<NoiseEvent>? events,
        Vector2 ear,
        out Vector2 source)
    {
        source = ear;
        if (events == null)
            return false;
        var best = float.MaxValue;
        var found = false;
        for (var i = 0; i < events.Count; i++)
        {
            var noiseEvent = events[i];
            var distance = Vector2.Distance(ear, noiseEvent.At);
            var wall = walls != null && walls.Count > 0
                ? Sight.Blocked(ear, noiseEvent.At, walls)
                : CastBlocked(collision, ear, noiseEvent.At);
            if (!NoiseRules.Heard(distance, noiseEvent.RadiusM, wall, noise.WallHearShare))
                continue;
            if (distance >= best)
                continue;
            best = distance;
            source = noiseEvent.At;
            found = true;
        }

        return found;
    }

    private static bool SeesPlayer(
        ICollisionWorld collision,
        IReadOnlyList<ICollider>? walls,
        Vector2 from,
        Vector2 player,
        float sightM)
    {
        var distance = Vector2.Distance(from, player);
        var blocked = walls != null && walls.Count > 0
            ? Sight.Blocked(from, player, walls)
            : CastBlocked(collision, from, player);
        return NoiseRules.Sees(distance, sightM, blocked);
    }

    private static bool CastBlocked(ICollisionWorld collision, Vector2 from, Vector2 to)
    {
        var delta = to - from;
        var length = delta.Length();
        if (length < 0.05f)
            return false;
        return collision.Cast(from, delta / length, length) < length - 0.05f;
    }

    private static float ApproachAround(
        ICollisionWorld collision,
        Vector2 target,
        float dt,
        float mps,
        float half,
        ref Pose pose)
    {
        var delta = target - pose.Position;
        if (delta.LengthSquared() > 0.0001f)
        {
            var length = delta.Length();
            var probe = MathF.Min(mps * dt, length);
            if (probe > 0.0001f && collision.Cast(pose.Position, delta / length, probe) < probe - 0.001f)
            {
                var side = new Vector2(-delta.Y, delta.X);
                if (side.LengthSquared() > 0.0001f)
                    side /= side.Length();
                var left = pose.Position + side * 1.4f;
                var right = pose.Position - side * 1.4f;
                var leftFree = collision.Cast(pose.Position, side, 1.4f) >= 1.35f;
                var rightFree = collision.Cast(pose.Position, -side, 1.4f) >= 1.35f;
                if (leftFree && (!rightFree || Vector2.DistanceSquared(left, target) <= Vector2.DistanceSquared(right, target)))
                    return Approach(collision, left, dt, mps, half, ref pose);
                if (rightFree)
                    return Approach(collision, right, dt, mps, half, ref pose);
            }
        }

        return Approach(collision, target, dt, mps, half, ref pose);
    }

    private void Separate(ICollisionWorld collision, World world)
    {
        var gap = _match.Snapshot.Horde.SeparateM;
        if (gap <= 0f)
            return;
        _ids.Clear();
        _spots.Clear();
        _halves.Clear();
        world.Query(in _npcs, (Entity entity, ref Npc npc, ref Pose pose) =>
        {
            _ids.Add(entity);
            _spots.Add(pose.Position);
            _halves.Add(NpcRules.Half(npc.Kind));
        });
        for (var i = 0; i < _ids.Count; i++)
        {
            for (var j = i + 1; j < _ids.Count; j++)
            {
                var delta = _spots[j] - _spots[i];
                var dist = delta.Length();
                if (dist >= gap || dist < 0.0001f)
                    continue;
                var push = (gap - dist) * 0.5f;
                var dir = delta / dist;
                var halfI = new Vector2(_halves[i], _halves[i]);
                var halfJ = new Vector2(_halves[j], _halves[j]);
                ref var a = ref world.Get<Pose>(_ids[i]);
                ref var b = ref world.Get<Pose>(_ids[j]);
                a.Position = collision.Move(a.Position, halfI, -dir * push);
                b.Position = collision.Move(b.Position, halfJ, dir * push);
                _spots[i] = a.Position;
                _spots[j] = b.Position;
            }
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
            var step = mps * dt;
            var probe = step < length ? step : length;
            // a wall on the far line used to cancel the step; only the next step blocks
            blocked = probe > 0.0001f && collision.Cast(pose.Position, delta / length, probe) < probe - 0.001f;
            pose.FacingRadians = MathF.Atan2(delta.Y, delta.X);
        }

        var next = NpcRules.StepToward(pose.Position, target, dt, blocked, mps);
        pose.Position = collision.Move(pose.Position, new Vector2(half, half), next - pose.Position);
        var walked = pose.Position - before;
        if (walked.LengthSquared() > 0.0000001f)
            pose.FacingRadians = MathF.Atan2(walked.Y, walked.X);
        return walked.Length();
    }

    private void Strike(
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
        if (vital.Health < before)
            _cues?.Add(CueKind.Strike);
        if (!tick.Knock || vital.Health >= before)
            return;
        vital.Down = NpcRules.DownSec;
        vital.Rise = 0f;
    }

    private void StepStalker(
        World world,
        ICollisionWorld collision,
        IReadOnlyList<ICollider>? walls,
        Vector2 player,
        float dt,
        ref Npc npc,
        ref Pose pose,
        float half)
    {
        var sees = Sees(collision, pose.Position, player);
        if (sees)
            npc.Touched = true;
        if (npc.Touched)
            npc.Clock += dt;

        var nearby = 0;
        for (var i = 0; i < _zombies.Count; i++)
        {
            if (Vector2.Distance(_zombies[i], pose.Position) <= NpcRules.StalkerCallM)
                nearby++;
        }

        if (npc.Clock >= NpcRules.StalkerPursueSec || nearby < NpcRules.StalkerPack)
        {
            npc.ShotWait += dt;
            if (npc.ShotWait >= NpcRules.StalkerSpawnSec)
            {
                npc.ShotWait -= NpcRules.StalkerSpawnSec;
                var point = pose.Position + new Vector2(0.9f, 0f);
                if (Vector2.DistanceSquared(point, player) < 0.04f)
                    point += new Vector2(0f, 1f);
                var delta = player - point;
                var facing = delta.LengthSquared() < 0.0001f ? 0f : MathF.Atan2(delta.Y, delta.X);
                // shortcut: spawn points are phase 5.6, so the extra zombie stands beside the stalker
                _births.Add(new Birth(NpcKind.Zombie, point, facing, default));
            }
        }

        if (npc.Health < NpcRules.StalkerHealth)
        {
            var flee = NpcRules.StalkerFleeMps(npc.Flee);
            npc.Flee += dt;
            npc.Travel += Approach(collision, NpcRules.AwayPoint(pose.Position, player), dt, flee, half, ref pose);
            return;
        }

        if (Hide(walls, collision, pose.Position, player, half, out var spot))
            npc.Travel += Approach(collision, spot, dt, NpcRules.ApproachMps, half, ref pose);
        else if (!sees)
            npc.Travel += Approach(collision, player, dt, NpcRules.ApproachMps, half, ref pose);
    }

    private static bool Sees(ICollisionWorld collision, Vector2 from, Vector2 player)
    {
        var delta = player - from;
        var length = delta.Length();
        if (length < 0.05f)
            return true;
        return collision.Cast(from, delta / length, length) >= length - 0.05f;
    }

    private static bool Hide(
        IReadOnlyList<ICollider>? walls,
        ICollisionWorld collision,
        Vector2 from,
        Vector2 player,
        float half,
        out Vector2 spot)
    {
        spot = from;
        if (walls == null)
            return false;
        var best = float.MaxValue;
        var found = false;
        for (var i = 0; i < walls.Count; i++)
        {
            var box = walls[i].Bounds;
            var center = (box.Min + box.Max) * 0.5f;
            var c0 = new Vector2(box.Min.X, box.Min.Y);
            var c1 = new Vector2(box.Max.X, box.Min.Y);
            var c2 = new Vector2(box.Max.X, box.Max.Y);
            var c3 = new Vector2(box.Min.X, box.Max.Y);
            for (var c = 0; c < 4; c++)
            {
                var corner = c == 0 ? c0 : c == 1 ? c1 : c == 2 ? c2 : c3;
                var outDir = corner - center;
                if (outDir.LengthSquared() < 0.0001f)
                    continue;
                outDir /= outDir.Length();
                var candidate = corner + outDir * (half + 0.05f);
                if (!Sees(collision, candidate, player))
                    continue;
                var distance = Vector2.DistanceSquared(from, candidate);
                if (distance >= best)
                    continue;
                best = distance;
                spot = candidate;
                found = true;
            }
        }

        return found;
    }

    private void StepWomb(Entity entity, ref Npc npc, Vector2 position, float dt, WombSection womb)
    {
        if (npc.Clip >= 0)
        {
            npc.ClipTime += dt;
            if (npc.ClipTime >= 1f / FrameRules.MaxCycles)
            {
                npc.Clip = -1;
                npc.ClipTime = 0f;
            }
        }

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
        // the birth clip draws one crab; the litter and crab health stay on the host
        var litter = NpcRules.Litter(alive, cap, womb.Litter);
        if (litter > 0)
        {
            npc.Clip = 0;
            npc.ClipTime = 0f;
        }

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

    private void StepHunter(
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

        if (npc.ShotWait < 1f / FrameRules.MaxCycles)
            return;
        npc.Flashing = false;
        npc.ShotWait = 0f;
    }

    private void AdvanceHunter(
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
        {
            NpcRules.Hurt(ref vital, NpcRules.HunterDamage);
            _cues?.Add(CueKind.Hit);
        }
        if (hit || best < step - 0.0001f || npc.ShotTraveled >= range - 0.0001f)
            EndShot(ref npc);
    }

    private static void EndShot(ref Npc npc) => npc.ShotFlying = false;

    private readonly record struct Birth(NpcKind Kind, Vector2 Position, float Facing, Entity Owner);
}
