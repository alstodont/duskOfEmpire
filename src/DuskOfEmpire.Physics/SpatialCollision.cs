using System.Numerics;
using DuskOfEmpire.Core.Math;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Physics;

public sealed class SpatialCollision : ICollisionWorld
{
    private readonly float _cell;
    private readonly Dictionary<long, List<int>> _cells = new();
    private readonly Dictionary<int, Aabb> _boxes = new();
    private readonly List<int> _hits = new();
    private int _nextId;

    static SpatialCollision()
    {
        var world = new SpatialCollision(2f);
        world.Add(new Aabb(new Vector2(0f, 0f), new Vector2(1f, 1f)));
        var blocked = world.Move(new Vector2(-1f, 0.5f), new Vector2(0.4f, 0.4f), new Vector2(2f, 0f));
        if (MathF.Abs(blocked.X - (-0.4f)) > 0.0001f || blocked.Y != 0.5f)
            throw new InvalidOperationException("spatial hash did not stop flush with the wall");
        var near = world.Move(new Vector2(-0.5f, 0.5f), new Vector2(0.4f, 0.4f), new Vector2(0.2f, 0f));
        if (MathF.Abs(near.X - (-0.4f)) > 0.0001f)
            throw new InvalidOperationException("spatial hash left a gap against the wall");
        var free = world.Move(new Vector2(-2f, 0.5f), new Vector2(0.2f, 0.2f), new Vector2(0.5f, 0f));
        if (MathF.Abs(free.X - (-1.5f)) > 0.0001f || MathF.Abs(free.Y - 0.5f) > 0.0001f)
            throw new InvalidOperationException("spatial hash rejected a free move");
        var along = world.Move(new Vector2(0.5f, -0.399f), new Vector2(0.4f, 0.4f), new Vector2(0.3f, 0f));
        if (MathF.Abs(along.X - 0.8f) > 0.0001f || MathF.Abs(along.Y - (-0.399f)) > 0.0001f)
            throw new InvalidOperationException("a graze against a wall blocked the slide");
        var hit = world.Cast(new Vector2(-1f, 0.5f), new Vector2(1f, 0f), 5f);
        if (MathF.Abs(hit - 1f) > 0.0001f)
            throw new InvalidOperationException("ray did not stop on the first wall");
        var miss = world.Cast(new Vector2(-1f, 2f), new Vector2(1f, 0f), 5f);
        if (MathF.Abs(miss - 5f) > 0.0001f)
            throw new InvalidOperationException("ray stopped with no wall ahead");
    }

    public SpatialCollision(float cellSize) => _cell = cellSize;

    public void Add(Aabb box)
    {
        var id = _nextId++;
        _boxes.Add(id, box);
        var x0 = Cell(box.Min.X);
        var y0 = Cell(box.Min.Y);
        var x1 = Cell(box.Max.X);
        var y1 = Cell(box.Max.Y);
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                var key = Key(x, y);
                if (!_cells.TryGetValue(key, out var list))
                {
                    list = new List<int>();
                    _cells.Add(key, list);
                }

                list.Add(id);
            }
        }
    }

    public Vector2 Move(Vector2 position, Vector2 halfExtents, Vector2 delta)
    {
        position = Slide(position, halfExtents, new Vector2(delta.X, 0f));
        return Slide(position, halfExtents, new Vector2(0f, delta.Y));
    }

    public float Cast(Vector2 origin, Vector2 direction, float length)
    {
        if (length <= 0f)
            return 0f;
        var best = length;
        foreach (var box in _boxes.Values)
        {
            if (RayHits(box, origin, direction, best, out var distance) && distance < best)
                best = distance;
        }

        return best;
    }

    private static bool RayHits(Aabb box, Vector2 origin, Vector2 direction, float length, out float distance)
    {
        distance = 0f;
        var near = 0f;
        var far = length;
        if (!Slab(origin.X, direction.X, box.Min.X, box.Max.X, ref near, ref far))
            return false;
        if (!Slab(origin.Y, direction.Y, box.Min.Y, box.Max.Y, ref near, ref far))
            return false;
        if (far < 0f || near > length)
            return false;
        distance = near < 0f ? 0f : near;
        return true;
    }

    private static bool Slab(float origin, float direction, float min, float max, ref float near, ref float far)
    {
        if (MathF.Abs(direction) < 0.0000001f)
            return origin >= min && origin <= max;
        var a = (min - origin) / direction;
        var b = (max - origin) / direction;
        if (a > b)
            (a, b) = (b, a);
        near = MathF.Max(near, a);
        far = MathF.Min(far, b);
        return near <= far;
    }

    private Vector2 Slide(Vector2 position, Vector2 halfExtents, Vector2 delta)
    {
        if (delta.X == 0f && delta.Y == 0f)
            return position;

        var alongX = delta.X != 0f;
        var deltaAxis = alongX ? delta.X : delta.Y;
        var sign = MathF.Sign(deltaAxis);
        var distance = MathF.Abs(deltaAxis);
        Query(Aabb.FromCenter(position + delta, halfExtents), _hits);
        if (_hits.Count == 0)
            return position + delta;

        var crossMin = alongX ? position.Y - halfExtents.Y : position.X - halfExtents.X;
        var crossMax = alongX ? position.Y + halfExtents.Y : position.X + halfExtents.X;
        var half = alongX ? halfExtents.X : halfExtents.Y;
        var origin = alongX ? position.X : position.Y;
        var leading = origin + sign * half;

        foreach (var id in _hits)
        {
            var wall = _boxes[id];
            var wallCrossMin = alongX ? wall.Min.Y : wall.Min.X;
            var wallCrossMax = alongX ? wall.Max.Y : wall.Max.X;
            if (wallCrossMax <= crossMin || wallCrossMin >= crossMax)
                continue;
            var overlap = MathF.Min(crossMax, wallCrossMax) - MathF.Max(crossMin, wallCrossMin);
            if (overlap <= 0.02f)
                continue;

            var face = alongX
                ? (sign > 0f ? wall.Min.X : wall.Max.X)
                : (sign > 0f ? wall.Min.Y : wall.Max.Y);
            var gap = sign > 0f ? face - leading : leading - face;
            if (gap < -0.0001f)
            {
                distance = 0f;
                continue;
            }

            if (gap < distance)
                distance = gap;
        }

        var moved = sign * distance;
        return alongX
            ? new Vector2(position.X + moved, position.Y)
            : new Vector2(position.X, position.Y + moved);
    }

    private void Query(Aabb box, List<int> hits)
    {
        hits.Clear();
        var x0 = Cell(box.Min.X);
        var y0 = Cell(box.Min.Y);
        var x1 = Cell(box.Max.X);
        var y1 = Cell(box.Max.Y);
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                if (!_cells.TryGetValue(Key(x, y), out var list))
                    continue;
                foreach (var id in list)
                {
                    if (hits.Contains(id))
                        continue;
                    if (_boxes[id].Overlaps(box))
                        hits.Add(id);
                }
            }
        }
    }

    private int Cell(float value) => (int)MathF.Floor(value / _cell);

    private static long Key(int x, int y) => ((long)x << 32) | (uint)y;
}
