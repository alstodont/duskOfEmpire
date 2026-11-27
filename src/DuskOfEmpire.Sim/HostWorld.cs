using System.Numerics;
using Arch.Core;
using Arch.Core.Extensions;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Map;
using DuskOfEmpire.Core.Math;
using DuskOfEmpire.Core.Sim;
using DuskOfEmpire.Physics;
using DuskOfEmpire.Sim.Systems;

namespace DuskOfEmpire.Sim;

public sealed class HostWorld : ISimClock, IDisposable
{
    private readonly World _world;
    private readonly Entity _player;
    private readonly SpatialCollision _collision;
    private readonly List<ICollider> _colliders = new();
    private readonly List<NpcView> _bodies = new();
    private readonly QueryDescription _bodiesQuery = new QueryDescription().WithAll<Npc, Pose>();
    private readonly ISimSystem[] _systems;
    private Entity _zombie;
    private Entity _womb;
    private Entity _herder;
    private bool _disposed;

    public HostWorld(IMatchConfig match, MapData map)
    {
        Match = match;
        _world = World.Create();
        _player = _world.Create(Component<Pose>.ComponentType, Component<Arms>.ComponentType);
        _player.Set(new Pose { Position = map.Spawn });
        _player.Set(new Arms());
        _collision = new SpatialCollision(4f);
        foreach (var collider in map.Colliders)
            AddSolid(collider.Bounds);
        _systems = [new MovementSystem(), new CombatSystem(), new NpcSystem(match)];
    }

    public IMatchConfig Match { get; }
    public float TickRate => 30f;
    public int TickIndex { get; private set; }
    public InputFrame Input { get; set; }
    public IReadOnlyList<ICollider> Colliders => _colliders;
    public IReadOnlyList<NpcView> Bodies => _bodies;
    public Pose PlayerPose => _world.Get<Pose>(_player);
    public Arms PlayerArms => _world.Get<Arms>(_player);

    public void BeginFrame()
    {
        ref var arms = ref _world.Get<Arms>(_player);
        arms.ShowKick = false;
    }

    public void Step(float fixedDt)
    {
        var ctx = new SimContext
        {
            FixedDt = fixedDt,
            TickRate = TickRate,
            Input = Input,
            World = _world,
            Player = _player,
            Collision = _collision,
            PlayerHalfM = Match.PlayerHalfM,
            MoveSpeedMps = Match.MoveSpeedMps,
            TurnRateDegPerSec = Match.TurnRateDegPerSec,
            StanceHalfAngleDeg = Match.StanceHalfAngleDeg,
            StanceRangeM = Match.StanceRangeM,
            KickContactM = Match.KickContactM,
            PrimaryRangeM = Match.PrimaryRangeM,
            SecondaryRangeM = Match.SecondaryRangeM,
        };
        foreach (var system in _systems)
            system.Update(in ctx);
        Remember();
        Input = new InputFrame(Input.Move, Input.AimWorld);
        TickIndex++;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        World.Destroy(_world);
    }

    public void PlaceZombie() => Place(NpcKind.Zombie, 0f, ref _zombie);

    public void PlaceWomb() => Place(NpcKind.Womb, 2f, ref _womb);

    public void PlaceHerder() => Place(NpcKind.Herder, -2f, ref _herder);

    private void Place(NpcKind kind, float side, ref Entity slot)
    {
        if (_world.IsAlive(slot))
            return;
        var pose = _world.Get<Pose>(_player);
        var forward = new Vector2(MathF.Cos(pose.FacingRadians), MathF.Sin(pose.FacingRadians));
        var right = new Vector2(-forward.Y, forward.X);
        var point = pose.Position + forward * 2.2f + right * side;
        var delta = point - pose.Position;
        var distance = delta.Length();
        if (distance < 0.05f)
        {
            point = pose.Position + new Vector2(1f, 0f);
            delta = point - pose.Position;
            distance = delta.Length();
        }

        var direction = delta / distance;
        var hit = _collision.Cast(pose.Position, direction, distance);
        if (hit < distance - 0.05f)
            point = pose.Position + direction * MathF.Max(0.9f, hit - 0.6f);
        slot = NpcSpawn.Create(_world, kind, point, MathF.Atan2(-direction.Y, -direction.X), default);
        Remember();
    }

    private void Remember()
    {
        _bodies.Clear();
        _world.Query(in _bodiesQuery, (ref Npc npc, ref Pose pose) =>
        {
            _bodies.Add(new NpcView(npc.Kind, pose.Position, pose.FacingRadians, NpcRules.Half(npc.Kind)));
        });
    }

    private void AddSolid(Aabb box)
    {
        _colliders.Add(new BoxCollider(box));
        _collision.Add(box);
    }
}
