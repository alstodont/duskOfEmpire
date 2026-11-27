using System.Numerics;
using DuskOfEmpire.Core.Config;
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
    private float _range;
    private float _half;
    private float _roofHide;
    private IReadOnlyList<ICollider> _walls = Array.Empty<ICollider>();
    private float _clear;
    private float _light;
    private float _strong;
    private float _silhouette;
    private float _shift;
    private bool _hasPhantom;
    private Vector2 _phantomHome;
    private Vector2 _phantomPos;
    private float _phantomFacing;
    private float _phantomClock;
    private bool _phantomSwing;
    private bool _phantomShot;
    private int _phantomClip;

    public bool HasPhantom => _hasPhantom;
    public Vector2 PhantomPosition => _phantomPos;
    public float PhantomFacing => _phantomFacing;
    public bool PhantomSwing => _phantomSwing;
    public bool PhantomShot => _phantomShot;
    public int PhantomClip => _phantomClip;
    public IReadOnlyList<MapMark> Visited => _visited;

    public void Advance(
        float dt,
        Vector2 player,
        float facing,
        IMatchConfig match,
        IReadOnlyList<ICollider> walls,
        IReadOnlyList<HouseView> houses,
        float mapCellM)
    {
        if (dt < 0f)
            dt = 0f;
        _origin = player;
        _facing = facing;
        _range = match.StanceRangeM;
        _half = match.StanceHalfAngleDeg;
        _roofHide = match.RoofHideRadiusM;
        _walls = walls;
        _clear = match.MemoryClearSec;
        _light = match.MemoryLightSec;
        _strong = match.MemoryStrongSec;
        _silhouette = match.MemorySilhouetteSec;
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

        RememberDisk(player, match.NearSightM, truthOnly: true);
        StepPhantom(dt);
        MarkVisited(player, mapCellM);
    }

    public void PlacePhantom()
    {
        var back = _facing + MathF.PI;
        var distance = MathF.Min(3f, _range * 0.75f);
        var pos = _origin + new Vector2(MathF.Cos(back), MathF.Sin(back)) * distance;
        if (Sight.IsTruth(_origin, _facing, pos, _range, _half, _walls))
            return;
        _hasPhantom = true;
        _phantomHome = pos;
        _phantomPos = pos;
        _phantomFacing = back;
        _phantomClock = 0f;
        _phantomSwing = false;
        _phantomShot = false;
        _phantomClip = 0;
        // shortcut: the button clears 1.5 m so the figure can be seen; spontaneous phantoms are a later phase
        RememberDisk(pos, 1.5f, truthOnly: false);
    }

    public int StageAt(Vector2 point)
    {
        if (Sight.IsTruth(_origin, _facing, point, _range, _half, _walls))
            return MemoryRules.Clear;
        if (!_age.TryGetValue(CellId.At(point), out var age))
            return MemoryRules.Gone;
        // shortcut: no class is chosen until that phase, so the stored shift stays unused
        return MemoryRules.Stage(age, _clear, _light, _strong, _silhouette, _shift, false);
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
        _phantomPos = _phantomHome + side * (MathF.Sin(_phantomClock * 2.5f) * 0.35f);
        _phantomFacing = MathF.Atan2(side.Y, side.X);

        var span = StrikeRules.ClipSec * 2f;
        var loop = _phantomClock % span;
        _phantomClip = loop < StrikeRules.ClipSec ? 0 : 1;
        _phantomSwing = _phantomClip == 0;
        _phantomShot = _phantomClip == 1;
        if (Sight.IsTruth(_origin, _facing, _phantomPos, _range, _half, _walls))
            _hasPhantom = false;
    }

    private void RememberDisk(Vector2 center, float radius, bool truthOnly)
    {
        if (radius <= 0f)
            return;
        var step = MemoryRules.CellM;
        var limit = radius * radius;
        for (var y = center.Y - radius; y <= center.Y + radius; y += step)
        {
            for (var x = center.X - radius; x <= center.X + radius; x += step)
            {
                var point = new Vector2(x, y);
                if (Vector2.DistanceSquared(point, center) > limit)
                    continue;
                if (truthOnly && !Sight.IsTruth(_origin, _facing, point, _range, _half, _walls))
                    continue;
                Remember(point);
            }
        }
    }

    private void RememberSample(Vector2 point)
    {
        if (Sight.IsTruth(_origin, _facing, point, _range, _half, _walls))
        {
            Remember(point);
            return;
        }

        // The roof is the cap over the walls, so the cone sees it without the wall test.
        if (!Sight.InCone(_origin, _facing, point, _range, _half))
            return;
        for (var i = 0; i < _roofs.Count; i++)
        {
            if (!_roofs[i].Contains(point))
                continue;
            Remember(point);
            return;
        }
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
