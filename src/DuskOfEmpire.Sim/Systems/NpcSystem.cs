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
        var player = world.Get<Pose>(ctx.Player).Position;
        var dt = ctx.FixedDt;
        var womb = _match.Snapshot.Womb;
        var herder = _match.Snapshot.Herder;
        _crabOwners.Clear();
        world.Query(in _npcs, (ref Npc npc) =>
        {
            if (npc.Kind == NpcKind.Crab)
                _crabOwners.Add(npc.Owner);
        });

        _births.Clear();
        world.Query(in _npcs, (Entity entity, ref Npc npc, ref Pose pose) =>
        {
            if (npc.Kind == NpcKind.Zombie)
                StepZombie(collision, dt, player, ref pose);
            else if (npc.Kind == NpcKind.Womb)
                StepWomb(entity, ref npc, pose.Position, dt, womb);
            else if (npc.Kind == NpcKind.Herder)
                StepHerder(ref npc, pose.Position, player, dt, herder);
        });

        for (var i = 0; i < _births.Count; i++)
        {
            var birth = _births[i];
            NpcSpawn.Create(world, birth.Kind, birth.Position, birth.Facing, birth.Owner);
        }
    }

    private static void StepZombie(ICollisionWorld collision, float dt, Vector2 player, ref Pose pose)
    {
        var delta = player - pose.Position;
        var length = delta.Length();
        var blocked = false;
        if (length > 0.0001f)
        {
            var direction = delta / length;
            blocked = collision.Cast(pose.Position, direction, length) < length - 0.001f;
            pose.FacingRadians = MathF.Atan2(delta.Y, delta.X);
        }

        var next = NpcRules.StepToward(pose.Position, player, dt, blocked);
        var half = NpcRules.Half(NpcKind.Zombie);
        pose.Position = collision.Move(pose.Position, new Vector2(half, half), next - pose.Position);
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

    private readonly record struct Birth(NpcKind Kind, Vector2 Position, float Facing, Entity Owner);
}
