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
    private readonly CabinetWorld _bodiesCollision;
    private readonly Passage _passage;
    private readonly List<ICollider> _colliders = new();
    private readonly List<NpcView> _bodies = new();
    private readonly QueryDescription _bodiesQuery = new QueryDescription().WithAll<Npc, Pose>();
    private readonly ISimSystem[] _systems;
    private readonly Entity[] _slot = new Entity[11];
    private readonly List<NpcView> _previousBodies = new();
    private readonly List<Entity> _doomed = new();
    private readonly Vector2 _spawn;
    private readonly NoiseBoard _noise = new();
    private readonly HordeBoard _horde = new();
    private readonly CueBoard _cues = new();
    private readonly NoiseSystem _noiseSystem;
    private readonly bool _quarter;
    private Pose _previousPose;
    private bool _disposed;

    public HostWorld(IMatchConfig match, MapData map)
    {
        Match = match;
        _spawn = map.Spawn;
        _world = World.Create();
        _player = _world.Create(
            Component<Pose>.ComponentType,
            Component<Arms>.ComponentType,
            Component<Vital>.ComponentType);
        _player.Set(new Pose { Position = _spawn });
        _player.Set(new Arms());
        _player.Set(new Vital { Health = NpcRules.PlayerHealth });
        _previousPose = PlayerPose;
        _collision = new SpatialCollision(4f);
        AddBases();
        foreach (var collider in map.Colliders)
            AddSolid(collider.Bounds);
        _passage = new Passage { Center = new Vector2(6f, 0.9f), Half = new Vector2(0.45f, 0.4f) };
        _bodiesCollision = new CabinetWorld(_collision, _passage);
        _noiseSystem = new NoiseSystem(match, _noise, _cues);
        _systems = [new MovementSystem(), new CombatSystem(_cues), _noiseSystem, new HordeSystem(match, _horde, _cues), new NpcSystem(match, _cues)];
        _quarter = MathF.Abs(map.Spawn.X - 6f) < 0.05f && MathF.Abs(map.Spawn.Y + 2f) < 0.05f;
        if (_quarter)
            PlaceCover();
        Remember();
        HoldPrevious();
    }

    public IMatchConfig Match { get; }
    public float TickRate => 30f;
    public int TickIndex { get; private set; }
    public InputFrame Input { get; set; }
    public IReadOnlyList<ICollider> Colliders => _colliders;
    public IReadOnlyList<NpcView> Bodies => _bodies;
    public IReadOnlyList<NpcView> PreviousBodies => _previousBodies;
    public Pose PlayerPose => _world.Get<Pose>(_player);
    public Pose PreviousPlayerPose => _previousPose;
    public Arms PlayerArms => _world.Get<Arms>(_player);
    public Vital PlayerVital => _world.Get<Vital>(_player);
    public float LastNoiseRadiusM => _noise.LastRadiusM;
    public Vector2 LastNoiseAt => _noise.LastAt;
    public float HeardNoiseRadiusM => _noise.HeardRadiusM;
    public Vector2 HeardNoiseAt => _noise.HeardAt;
    public float HeardNoiseHeading => _noise.HeardHeading;
    public bool HeardNoiseDirected => _noise.HeardDirected;
    public IReadOnlyList<SimCue> Cues => _cues.Items;
    public bool CaptureStarted => _horde.Started;
    public int WavesLaunched => _horde.Waves;
    public float CaptureProgress => _horde.Progress;
    public bool PlayerInCapture => _horde.PlayerInside;
    public Vector2 CaptureCenter => NodeCenter(_horde.Active);
    public float CaptureRadiusM => Match.Snapshot.Horde.CaptureRadiusM;
    public int ActiveNode => _horde.Active;
    public int NodesCaptured => _horde.CapturedCount;
    public bool AttemptWon => _horde.Won;
    public int NodeCount => _horde.Nodes.Length;

    public Vector2 NodeCenter(int node)
    {
        var horde = Match.Snapshot.Horde;
        return node switch
        {
            1 => new Vector2(horde.Node2X, horde.Node2Y),
            2 => new Vector2(horde.Node3X, horde.Node3Y),
            _ => new Vector2(horde.CaptureX, horde.CaptureY),
        };
    }

    public int NodeWaves(int node) =>
        (uint)node < (uint)_horde.Nodes.Length ? _horde.Nodes[node].Waves : 0;

    public bool NodeCaptured(int node) =>
        (uint)node < (uint)_horde.Nodes.Length && _horde.Nodes[node].Captured;

    public int HealthOf(NpcKind kind)
    {
        var health = -1;
        _world.Query(in _bodiesQuery, (ref Npc npc) =>
        {
            if (npc.Kind == kind)
                health = npc.Health;
        });
        return health;
    }
    public Vector2 Cabinet => _passage.Center;
    public Vector2 CabinetHalf => _passage.Half;

    public void BeginFrame()
    {
        ref var arms = ref _world.Get<Arms>(_player);
        arms.ShowKick = false;
    }

    public void Restart()
    {
        _doomed.Clear();
        _world.Query(in _bodiesQuery, (Entity entity, ref Npc npc) => _doomed.Add(entity));
        for (var i = 0; i < _doomed.Count; i++)
            _world.Destroy(_doomed[i]);
        _doomed.Clear();
        _player.Set(new Pose { Position = _spawn });
        _player.Set(new Arms());
        _player.Set(new Vital { Health = NpcRules.PlayerHealth });
        _passage.Center = new Vector2(6f, 0.9f);
        _passage.Half = new Vector2(0.45f, 0.4f);
        Array.Clear(_slot);
        TickIndex = 0;
        Input = default;
        _noiseSystem.Reset();
        _horde.Reset();
        _cues.Clear();
        if (_quarter)
            PlaceCover();
        Remember();
        HoldPrevious();
    }

    public void Step(float fixedDt)
    {
        HoldPrevious();
        _cues.Clear();
        var ctx = new SimContext
        {
            FixedDt = fixedDt,
            TickRate = TickRate,
            Input = Input,
            World = _world,
            Player = _player,
            Collision = _bodiesCollision,
            Passage = _passage,
            PlayerHalfM = Match.PlayerHalfM,
            MoveSpeedMps = Match.MoveSpeedMps,
            TurnRateDegPerSec = Match.TurnRateDegPerSec,
            StanceHalfAngleDeg = Match.StanceHalfAngleDeg,
            StanceRangeM = Match.StanceRangeM,
            KickContactM = Match.KickContactM,
            PrimaryRangeM = Match.PrimaryRangeM,
            SecondaryRangeM = Match.SecondaryRangeM,
            KickDamage = Match.KickDamage,
            Walls = _colliders,
            Noises = _noise.Events,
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

    public void PlaceAt(NpcKind kind, Vector2 point)
    {
        NpcSpawn.Create(_world, kind, point, 0f, default);
        Remember();
    }

    public int Count(NpcKind kind)
    {
        var n = 0;
        _world.Query(in _bodiesQuery, (ref Npc npc) =>
        {
            if (npc.Kind == kind)
                n++;
        });
        return n;
    }

    public void Place(NpcKind kind)
    {
        var index = (int)kind;
        if ((uint)index >= (uint)_slot.Length)
            return;
        Place(kind, Side(kind), ref _slot[index]);
    }

    private static float SpeedOf(in Npc npc) => npc.Kind switch
    {
        NpcKind.Beast => NpcRules.BeastMps,
        NpcKind.Modest => NpcRules.ModestMps,
        NpcKind.Stalker when npc.Health < NpcRules.StalkerHealth => NpcRules.StalkerFleeMps(npc.Flee),
        _ => NpcRules.ApproachMps,
    };

    private static float Side(NpcKind kind) => kind switch
    {
        NpcKind.Womb => 2f,
        NpcKind.Herder => -2f,
        NpcKind.Wailer => 3.4f,
        NpcKind.RoamingWailer => -3.4f,
        NpcKind.Barrel => 4.8f,
        NpcKind.Beast => -4.8f,
        NpcKind.Modest => 6.2f,
        NpcKind.Stalker => -6.2f,
        NpcKind.Hunter => 7.6f,
        _ => 0f,
    };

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

    private void HoldPrevious()
    {
        _previousPose = PlayerPose;
        _previousBodies.Clear();
        for (var i = 0; i < _bodies.Count; i++)
            _previousBodies.Add(_bodies[i]);
    }

    private void Remember()
    {
        _bodies.Clear();
        _world.Query(in _bodiesQuery, (ref Npc npc, ref Pose pose) =>
        {
            _bodies.Add(new NpcView(
                npc.Kind,
                pose.Position,
                pose.FacingRadians,
                NpcRules.Half(npc.Kind),
                npc.Travel,
                npc.Clip,
                npc.ShotFlying,
                npc.ShotFrom + npc.ShotDir * npc.ShotTraveled,
                npc.ClipTime,
                npc.Flashing,
                npc.ShotWait,
                npc.Health,
                SpeedOf(npc),
                npc.Look));
        });
    }

    private void PlaceCover()
    {
        var horde = Match.Snapshot.Horde;
        var count = horde.CoverCount;
        if (count <= 0)
            return;
        for (var i = 0; i < count; i++)
        {
            var x = horde.CoverX + (i - (count - 1) * 0.5f) * 1.6f;
            NpcSpawn.Create(_world, NpcKind.Zombie, new Vector2(x, horde.CoverY), -MathF.PI * 0.5f, default);
        }
    }

    private void AddBases()
    {
        var boxes = StreetBases.Boxes;
        for (var i = 0; i < boxes.Length; i++)
            AddSolid(boxes[i]);
        var half = new Vector2(0.05f, 0.05f);
        for (var i = 0; i < boxes.Length; i++)
        {
            var box = boxes[i];
            var center = (box.Min + box.Max) * 0.5f;
            var from = new Vector2(box.Min.X - 1f, center.Y);
            var hit = _collision.Cast(from, Vector2.UnitX, 4f);
            if (hit > box.Min.X - from.X + 0.001f)
                throw new InvalidOperationException("a shot crossed a street base");
            var pos = from;
            for (var n = 0; n < 40; n++)
                pos = _collision.Move(pos, half, new Vector2(0.1f, 0f));
            if (pos.X + half.X > box.Min.X + 0.001f)
                throw new InvalidOperationException("a body walked through a street base");
        }
    }

    private void AddSolid(Aabb box)
    {
        _colliders.Add(new BoxCollider(box));
        _collision.Add(box);
    }
}
