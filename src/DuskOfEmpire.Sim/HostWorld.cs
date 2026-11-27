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
    private readonly ISimSystem[] _systems;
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
        _systems = [new MovementSystem(), new CombatSystem()];
    }

    public IMatchConfig Match { get; }
    public float TickRate => 30f;
    public int TickIndex { get; private set; }
    public InputFrame Input { get; set; }
    public IReadOnlyList<ICollider> Colliders => _colliders;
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

    private void AddSolid(Aabb box)
    {
        _colliders.Add(new BoxCollider(box));
        _collision.Add(box);
    }
}
