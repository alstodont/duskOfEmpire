using System.Numerics;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Map;
using DuskOfEmpire.Core.Math;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Perception;

public sealed class ClientMemory : IClientMemory
{
    private readonly Dictionary<CellId, float> _age = new();
    private readonly List<CellId> _ids = new();
    private readonly List<Vector2> _static = new();
    private readonly List<HouseView> _roofs = new();
    private readonly List<MapMark> _visited = new();
    private readonly HashSet<MapMark> _visitedSet = new();

    private Vector2 _origin;
    private float _facing;
    private float _gaze;
    private float _reach;
    private float _near;
    private bool _lamp;
    private IReadOnlyList<Vector2> _allies = Array.Empty<Vector2>();
    private float _half;
    private float _roofHide;
    private IReadOnlyList<ICollider> _walls = Array.Empty<ICollider>();
    private IReadOnlyList<Aabb> _blocks = Array.Empty<Aabb>();
    private float _clear;
    private float _light;
    private float _strong;
    private float _shift;
    private readonly List<Vector2> _truth = new();
    private bool _hasPhantom;
    private Vector2 _phantomHome;
    private Vector2 _phantomPos;
    private float _phantomFacing;
    private float _phantomClock;
    private bool _phantomSwing;
    private bool _phantomShot;
    private bool _phantomWild;
    private bool _phantomHidden;
    private int _phantomClip;
    private float _phantomClipTime;
    private FigureLook _phantomLook;

    public bool HasPhantom => _hasPhantom;
    public Vector2 PhantomPosition => _phantomPos;
    public float PhantomFacing => _phantomFacing;
    public bool PhantomSwing => _phantomSwing;
    public bool PhantomShot => _phantomShot;
    public bool PhantomHidden => _phantomHidden;
    public int PhantomClip => _phantomClip;
    public float PhantomClipTime => _phantomClipTime;
    public FigureLook PhantomLook => _phantomLook;
    public IReadOnlyList<MapMark> Visited => _visited;

    public void Reset()
    {
        _age.Clear();
        _ids.Clear();
        _visited.Clear();
        _visitedSet.Clear();
        _truth.Clear();
        _static.Clear();
        _roofs.Clear();
        _hasPhantom = false;
        _phantomHidden = false;
        _phantomSwing = false;
        _phantomShot = false;
    }

    static ClientMemory()
    {
        var match = new MatchConfig(new GameConfig());
        var houses = Array.Empty<HouseView>();
        var blocks = Array.Empty<Aabb>();
        var bodies = Array.Empty<NpcView>();
        var walls = Array.Empty<ICollider>();
        var memory = new ClientMemory();
        memory.Advance(0.016f, Vector2.Zero, 0f, match, walls, houses, 1f, blocks, bodies, false, default, default);
        if (memory.StageAt(new Vector2(-0.3f, 0f)) != MemoryRules.Clear)
            throw new InvalidOperationException("the disk behind the player was not written");
        if (memory.StageAt(new Vector2(-0.9f, 0f)) != MemoryRules.Unseen)
            throw new InvalidOperationException("the street behind the disk was written");
        memory.Advance(0.016f, Vector2.Zero, 0f, match, walls, houses, 1f, blocks, bodies, false, default, default);
        if (memory.StageAt(new Vector2(-0.3f, 0f)) != MemoryRules.Clear)
            throw new InvalidOperationException("the disk behind the player was not refreshed");
        memory.Advance(0.016f, new Vector2(-30f, -30f), MathF.PI, match, walls, houses, 1f, blocks, bodies, false, default, default);
        if (memory.StageAt(new Vector2(2f, 0f)) == MemoryRules.Unseen)
            throw new InvalidOperationException("the street in the cone was forgotten");
        if (memory.StageAt(new Vector2(0f, 2f)) != MemoryRules.Unseen)
            throw new InvalidOperationException("the street beside the cone was remembered");
        if (memory.StageAt(new Vector2(-0.3f, 0f)) == MemoryRules.Unseen)
            throw new InvalidOperationException("the disk behind the player was dropped");

        var at = Shade.StreetAt;
        memory.Advance(0.016f, at, 0f, match, walls, houses, 1f, blocks, bodies, false, default, default);
        var beside = at + new Vector2(0f, 0.4f);
        var cover = new[] { new Aabb(new Vector2(5.9f, -3.82f), new Vector2(6.1f, -3.78f)) };
        memory.Advance(0.016f, new Vector2(-30f, -30f), 0f, match, walls, houses, 1f, cover, bodies, false, default, default);
        if (memory.StageAt(beside) == MemoryRules.Unseen)
            throw new InvalidOperationException("the disk beside the player was not written");

        var blocked = new ICollider[] { new BoxCollider(new Aabb(new Vector2(1f, -1f), new Vector2(1.2f, 1f))) };
        var hidden = new ClientMemory();
        hidden.Advance(0.016f, Vector2.Zero, 0f, match, blocked, houses, 1f, blocks, bodies, false, default, default);
        hidden.Advance(0.016f, Vector2.Zero, MathF.PI, match, blocked, houses, 1f, blocks, bodies, false, default, default);
        if (hidden.StageAt(new Vector2(3f, 0f)) != MemoryRules.Unseen)
            throw new InvalidOperationException("the cone wrote the street behind a wall");

        var shot = new ClientMemory();
        var stop = new[] { new Aabb(new Vector2(9f, -1f), new Vector2(9.2f, 1f)) };
        shot.Advance(0.016f, Vector2.Zero, 0f, match, walls, houses, 1f, stop, bodies, true, Vector2.Zero, new Vector2(14f, 0f));
        if (shot.StageAt(new Vector2(8f, 0f)) == MemoryRules.Unseen)
            throw new InvalidOperationException("the shot forgot the street past the sector");
        if (shot.StageAt(new Vector2(12f, 0f)) != MemoryRules.Unseen)
            throw new InvalidOperationException("the shot wrote the street behind the wall");
        if (memory.StageAt(new Vector2(7f, 0f)) != MemoryRules.Unseen)
            throw new InvalidOperationException("the dark part of the gaze was written");
        var dark = new ClientMemory();
        dark.Advance(0.016f, Vector2.Zero, 0f, match, walls, houses, 1f, blocks, bodies, false, default, default, false);
        if (dark.StageAt(new Vector2(-0.3f, 0f)) != MemoryRules.Unseen)
            throw new InvalidOperationException("the dark disk wrote the street");

        var cabinet = new[] { new Aabb(new Vector2(1.5f, -0.4f), new Vector2(2.2f, 0.4f)) };
        var shadow = new ClientMemory();
        shadow.Advance(0.016f, Vector2.Zero, 0f, match, walls, houses, 1f, cabinet, bodies, false, default, default);
        if (shadow.StageAt(new Vector2(2.4f, 0f)) != MemoryRules.Unseen)
            throw new InvalidOperationException("the cabinet shadow was written as truth");
        if (shadow.StageAt(new Vector2(1f, 0f)) != MemoryRules.Clear)
            throw new InvalidOperationException("the lit side of the cabinet was not seen");

        var aged = new ClientMemory();
        aged.Advance(0.016f, Vector2.Zero, 0f, match, walls, houses, 1f, blocks, bodies, false, default, default);
        aged.Advance(1f, Vector2.Zero, 0f, match, walls, houses, 1f, cabinet, bodies, false, default, default);
        var held = aged.StageAt(new Vector2(2.4f, 0f));
        if (held == MemoryRules.Clear || held == MemoryRules.Unseen)
            throw new InvalidOperationException("a seen cell in shadow did not age");
    }

    public void Advance(
        float dt,
        Vector2 player,
        float facing,
        IMatchConfig match,
        IReadOnlyList<ICollider> walls,
        IReadOnlyList<HouseView> houses,
        float mapCellM,
        IReadOnlyList<Aabb> blocks,
        IReadOnlyList<NpcView> bodies,
        bool shot,
        Vector2 shotFrom,
        Vector2 shotTo,
        bool lampOn = true,
        IReadOnlyList<Vector2>? allies = null)
    {
        if (dt < 0f)
            dt = 0f;
        _origin = player;
        _facing = facing;
        _gaze = FrameRules.GazeRangeM;
        _reach = match.StanceRangeM;
        _near = match.NearSightM;
        _lamp = lampOn;
        _allies = allies ?? Array.Empty<Vector2>();
        _half = match.StanceHalfAngleDeg;
        _roofHide = match.RoofHideRadiusM;
        _walls = walls;
        _blocks = blocks ?? Array.Empty<Aabb>();
        _clear = match.MemoryClearSec;
        _light = match.MemoryLightSec;
        _strong = match.MemoryStrongSec;
        _shift = match.MemoryClassShiftSec;
        if (_static.Count == 0)
            Build(houses, walls);

        for (var i = 0; i < _ids.Count; i++)
            _age[_ids[i]] += dt;

        _roofs.Clear();
        for (var i = 0; i < houses.Count; i++)
        {
            var house = houses[i];
            if (!house.Contains(_origin) && house.DistanceToWall(_origin) >= _roofHide)
                _roofs.Add(house);
        }

        for (var i = 0; i < _static.Count; i++)
            RememberSample(_static[i]);

        RememberCone();
        if (shot)
            RememberShot(shotFrom, shotTo);
        WatchBodies(bodies);
        StepPhantom(dt);
        MarkVisited(player, mapCellM);
    }

    public void PlacePhantom()
    {
        var back = _facing + MathF.PI;
        var distance = MathF.Min(3f, _gaze * 0.75f);
        var pos = _origin + new Vector2(MathF.Cos(back), MathF.Sin(back)) * distance;
        if (Seen(pos))
            return;
        PlaceAt(pos, back);
    }

    public int StageAt(Vector2 point)
    {
        if (Seen(point))
            return MemoryRules.Clear;
        if (!_age.TryGetValue(CellId.At(point), out var age))
            return MemoryRules.Unseen;
        // shortcut: no class is chosen until that phase, so the tank shift stays unused
        return MemoryRules.Stage(age, _clear, _light, _strong, _shift, false);
    }

    private void StepPhantom(float dt)
    {
        if (!_hasPhantom)
            return;
        _phantomClock += dt;
        var away = _phantomHome - _origin;
        if (away.LengthSquared() < 0.0001f)
            away = new Vector2(1f, 0f);
        else
            away /= away.Length();
        var side = new Vector2(-away.Y, away.X);
        var sway = MathF.Sin(_phantomClock * 2.5f);
        if (!_phantomWild)
        {
            _phantomPos = _phantomHome;
            _phantomFacing = MathF.Atan2(away.Y, away.X);
            _phantomHidden = false;
            _phantomSwing = false;
            _phantomShot = false;
            _phantomClip = 0;
            _phantomClipTime = 0f;
        }
        else
        {
            _phantomPos = _phantomHome + side * (sway * 0.35f);
            _phantomFacing = MathF.Atan2(side.Y, side.X);
            _phantomHidden = sway < -0.35f;
            var span = StrikeRules.ClipSec * 2f;
            var loop = _phantomClock % span;
            _phantomClip = loop < StrikeRules.ClipSec ? 0 : 1;
            _phantomClipTime = _phantomClip == 0 ? loop : loop - StrikeRules.ClipSec;
            _phantomSwing = _phantomClip == 0;
            _phantomShot = _phantomClip == 1;
        }

        if (Seen(_phantomPos))
            _hasPhantom = false;
    }

    private void RememberShot(Vector2 from, Vector2 to)
    {
        var delta = to - from;
        var length = delta.Length();
        if (length < 0.0001f)
            return;
        var dir = delta / length;
        var side = new Vector2(-dir.Y, dir.X);
        var step = MemoryRules.CellM;
        var half = MemoryRules.ShotStripM * 0.5f;
        for (var d = 0f; d <= length; d += step)
        {
            var center = from + dir * d;
            for (var s = -half; s <= half; s += step)
            {
                var point = center + side * s;
                if (Sight.Blocked(from, point, _blocks))
                    continue;
                Remember(point);
            }
        }
    }

    private void WatchBodies(IReadOnlyList<NpcView> bodies)
    {
        if (bodies == null)
            return;
        for (var i = 0; i < _truth.Count; i++)
        {
            var spot = _truth[i];
            var still = false;
            var left = false;
            for (var b = 0; b < bodies.Count; b++)
            {
                var pos = bodies[b].Position;
                // shortcut: 2 m ties a body to the point it occupied last frame
                if (Vector2.DistanceSquared(pos, spot) > 4f)
                    continue;
                if (Seen(pos))
                    still = true;
                else
                    left = true;
            }

            if (!still && left && !_hasPhantom)
                PlaceAt(spot, MathF.Atan2(_origin.Y - spot.Y, _origin.X - spot.X));
        }

        _truth.Clear();
        for (var b = 0; b < bodies.Count; b++)
        {
            if (Seen(bodies[b].Position))
                _truth.Add(bodies[b].Position);
        }
    }

    private void PlaceAt(Vector2 pos, float facing)
    {
        _hasPhantom = true;
        _phantomHome = pos;
        _phantomPos = pos;
        _phantomFacing = facing;
        _phantomClock = 0f;
        _phantomSwing = false;
        _phantomShot = false;
        _phantomClip = 0;
        _phantomClipTime = 0f;
        _phantomWild = MemoryRules.PhantomWanders(Random.Shared.Next(100));
        _phantomHidden = false;
        _phantomLook = FigureLook.For(NpcKind.Beast, 1);
    }

    private void RememberCone()
    {
        var step = MemoryRules.CellM;
        var minX = (int)MathF.Floor((_origin.X - _gaze) / step);
        var maxX = (int)MathF.Floor((_origin.X + _gaze) / step);
        var minY = (int)MathF.Floor((_origin.Y - _gaze) / step);
        var maxY = (int)MathF.Floor((_origin.Y + _gaze) / step);
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var point = new Vector2((x + 0.5f) * step, (y + 0.5f) * step);
                if (!Seen(point))
                    continue;
                Remember(point);
            }
        }
    }

    private void RememberSample(Vector2 point)
    {
        if (Seen(point))
        {
            Remember(point);
            return;
        }

        // The roof is the cap over the walls, so the gaze sees it without the wall test.
        var inDisk = Vector2.Distance(point, _origin) <= _near;
        if (!Lit(point) || (!inDisk && !Sight.InCone(_origin, _facing, point, _gaze, _half)))
            return;
        for (var i = 0; i < _roofs.Count; i++)
        {
            if (!_roofs[i].Contains(point))
                continue;
            Remember(point);
            return;
        }
    }

    private bool Seen(Vector2 point) => InGaze(point) && Lit(point);

    private bool InGaze(Vector2 point) =>
        Sight.IsTruth(_origin, _facing, point, _near, 180f, _walls)
        || Sight.IsTruth(_origin, _facing, point, _gaze, _half, _walls);

    private bool Lit(Vector2 point)
    {
        if (_lamp)
        {
            if (Vector2.Distance(point, _origin) <= _near && !Sight.Blocked(_origin, point, _blocks))
                return true;
            if (Shade.Reaches(Shade.Lantern(_origin, _facing, _reach, _half), point, _blocks))
                return true;
        }

        if (Shade.Reaches(Shade.Lamp(_reach), point, _blocks) || Shade.Reaches(Shade.Street(_reach), point, _blocks))
            return true;
        for (var i = 0; i < _allies.Count; i++)
        {
            var ally = new Glow
            {
                Origin = _allies[i],
                Range = _reach,
                HalfAngleDeg = 180f,
                Lit = true,
            };
            if (Shade.Reaches(ally, point, _blocks))
                return true;
        }

        return false;
    }

    private void Remember(Vector2 point)
    {
        var id = CellId.At(point);
        if (_age.ContainsKey(id))
        {
            _age[id] = 0f;
            return;
        }

        _age.Add(id, 0f);
        _ids.Add(id);
    }

    private void MarkVisited(Vector2 player, float mapCellM)
    {
        if (mapCellM <= 0f)
            return;
        var mark = new MapMark((int)MathF.Floor(player.X / mapCellM), (int)MathF.Floor(player.Y / mapCellM));
        if (_visitedSet.Add(mark))
            _visited.Add(mark);
    }

    private void Build(IReadOnlyList<HouseView> houses, IReadOnlyList<ICollider> walls)
    {
        foreach (var house in houses)
        {
            VisitHouse(house);
            foreach (var opening in house.Openings)
                MemoryGrid.Visit(opening.FloorStrip, _static);
        }

        foreach (var wall in walls)
            MemoryGrid.Visit(wall.Bounds, _static);
    }

    private void VisitHouse(HouseView house)
    {
        if (house.Contour.Length == 0 || house.CellSizeM <= 0f)
            return;
        var cell = house.CellSizeM;
        var minX = int.MaxValue;
        var minY = int.MaxValue;
        var maxX = int.MinValue;
        var maxY = int.MinValue;
        foreach (var point in house.Contour)
        {
            minX = global::System.Math.Min(minX, (int)MathF.Floor(point.X / cell));
            minY = global::System.Math.Min(minY, (int)MathF.Floor(point.Y / cell));
            maxX = global::System.Math.Max(maxX, (int)MathF.Floor(point.X / cell));
            maxY = global::System.Math.Max(maxY, (int)MathF.Floor(point.Y / cell));
        }

        for (var x = minX; x < maxX; x++)
        {
            for (var y = minY; y < maxY; y++)
            {
                var center = new Vector2((x + 0.5f) * cell, (y + 0.5f) * cell);
                if (!house.Contains(center))
                    continue;
                MemoryGrid.Visit(
                    new Aabb(new Vector2(x * cell, y * cell), new Vector2((x + 1) * cell, (y + 1) * cell)),
                    _static);
            }
        }
    }

    private readonly record struct CellId(int X, int Y)
    {
        public static CellId At(Vector2 point) =>
            new((int)MathF.Floor(point.X / MemoryRules.CellM), (int)MathF.Floor(point.Y / MemoryRules.CellM));
    }
}
