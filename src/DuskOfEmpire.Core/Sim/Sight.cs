using System.Numerics;
using DuskOfEmpire.Core.Map;
using DuskOfEmpire.Core.Math;

namespace DuskOfEmpire.Core.Sim;

public static class Sight
{
    static Sight()
    {
        var open = Array.Empty<ICollider>();
        if (!IsTruth(Vector2.Zero, 0f, new Vector2(2f, 0f), 4f, 30f, open))
            throw new InvalidOperationException("an open point in the sector was hidden");
        if (IsTruth(Vector2.Zero, 0f, new Vector2(-2f, 0f), 4f, 30f, open))
            throw new InvalidOperationException("a point behind the view stayed true");
        if (IsTruth(Vector2.Zero, 0f, new Vector2(4.2f, 0f), 4f, 30f, open))
            throw new InvalidOperationException("a point past the sector radius stayed true");
        if (IsTruth(Vector2.Zero, 0f, new Vector2(2f, 2f), 4f, 30f, open))
            throw new InvalidOperationException("a point outside the sector angle stayed true");

        var wall = new ICollider[] { new BoxCollider(new Aabb(new Vector2(2f, -0.1f), new Vector2(2.2f, 0.1f))) };
        if (!IsTruth(Vector2.Zero, 0f, new Vector2(2.1f, 0f), 4f, 30f, wall))
            throw new InvalidOperationException("the wall being looked at stayed hidden");
        if (IsTruth(Vector2.Zero, 0f, new Vector2(3f, 0f), 4f, 30f, wall))
            throw new InvalidOperationException("a wall did not hide the point behind it");
        var stopped = Stop(Vector2.Zero, new Vector2(1f, 0f), 5f, wall);
        if (stopped < 1.9f || stopped > 2.05f)
            throw new InvalidOperationException("the lantern passed the first wall");

        var gap = new ICollider[]
        {
            new BoxCollider(new Aabb(new Vector2(2f, 0.4f), new Vector2(2.2f, 1.5f))),
            new BoxCollider(new Aabb(new Vector2(2f, -1.5f), new Vector2(2.2f, -0.4f))),
        };
        if (!IsTruth(Vector2.Zero, 0f, new Vector2(3f, 0f), 4f, 30f, gap))
            throw new InvalidOperationException("a gap blocked the view");

        var cabinet = new[] { new Aabb(new Vector2(1.5f, -0.4f), new Vector2(2.2f, 0.4f)) };
        var across = End(Vector2.Zero, new Vector2(1f, 0f), 5f, cabinet, cabinet[0]);
        if (across < 2.15f || across > 2.25f)
            throw new InvalidOperationException("the lantern shadow covered the cabinet");
        var face = End(Vector2.Zero, new Vector2(1f, 0f), 5f, cabinet, default);
        if (face < 1.45f || face > 1.55f)
            throw new InvalidOperationException("the lantern passed the wall");
    }

    public static bool InCone(Vector2 origin, float facingRadians, Vector2 point, float range, float halfAngleDeg)
    {
        var delta = point - origin;
        if (delta.Length() > range)
            return false;
        return CombatRules.InSector(facingRadians, origin, point, halfAngleDeg);
    }

    public static bool IsTruth(
        Vector2 origin,
        float facingRadians,
        Vector2 point,
        float range,
        float halfAngleDeg,
        IReadOnlyList<ICollider> colliders)
    {
        if (!InCone(origin, facingRadians, point, range, halfAngleDeg))
            return false;
        var delta = point - origin;
        var length = delta.Length();
        if (length < 0.0001f)
            return true;
        var direction = delta / length;
        for (var i = 0; i < colliders.Count; i++)
        {
            var bounds = colliders[i].Bounds;
            // shortcut: a sample inside a wall is that wall's surface, so the wall does not hide itself
            if (bounds.Contains(point))
                continue;
            if (Hits(bounds, origin, direction, length))
                return false;
        }

        return true;
    }

    public static float Stop(Vector2 origin, Vector2 direction, float length, IReadOnlyList<ICollider> colliders)
    {
        var best = length;
        for (var i = 0; i < colliders.Count; i++)
        {
            var bounds = colliders[i].Bounds;
            if (bounds.Contains(origin))
                continue;
            if (!Entry(bounds, origin, direction, length, out var near))
                continue;
            if (near < best)
                best = near;
        }

        return best;
    }

    public static bool Blocked(Vector2 from, Vector2 to, IReadOnlyList<ICollider> colliders)
    {
        var delta = to - from;
        var length = delta.Length();
        if (length < 0.0001f)
            return false;
        var direction = delta / length;
        for (var i = 0; i < colliders.Count; i++)
        {
            if (Hits(colliders[i].Bounds, from, direction, length))
                return true;
        }

        return false;
    }

    public static bool Blocked(Vector2 from, Vector2 to, IReadOnlyList<Aabb> boxes)
    {
        var delta = to - from;
        var length = delta.Length();
        if (length < 0.0001f || boxes == null)
            return false;
        var direction = delta / length;
        for (var i = 0; i < boxes.Count; i++)
        {
            var box = boxes[i];
            if (box.Contains(to) || box.Contains(from))
                continue;
            if (Hits(box, from, direction, length))
                return true;
        }

        return false;
    }

    public static float Stop(Vector2 origin, Vector2 direction, float length, IReadOnlyList<Aabb> boxes) =>
        End(origin, direction, length, boxes, default);

    public static float End(Vector2 origin, Vector2 direction, float length, IReadOnlyList<Aabb> boxes, Aabb through)
    {
        var best = length;
        if (boxes == null)
            return best;
        for (var i = 0; i < boxes.Count; i++)
        {
            var box = boxes[i];
            if (box.Contains(origin))
                continue;
            if (!Span(box, origin, direction, length, out var near, out var far) || near < 0f)
                continue;
            var stop = Same(box, through) ? far : near;
            if (stop < best)
                best = stop;
        }

        return best;
    }

    private static bool Same(Aabb box, Aabb through) =>
        through.Max.X > through.Min.X
        && MathF.Abs(box.Min.X - through.Min.X) < 0.001f
        && MathF.Abs(box.Min.Y - through.Min.Y) < 0.001f
        && MathF.Abs(box.Max.X - through.Max.X) < 0.001f
        && MathF.Abs(box.Max.Y - through.Max.Y) < 0.001f;

    private static bool Entry(Aabb box, Vector2 origin, Vector2 direction, float length, out float near)
    {
        var hit = Span(box, origin, direction, length, out near, out var far);
        return hit && near >= 0f && near < length && near <= far;
    }

    private static bool Span(Aabb box, Vector2 origin, Vector2 direction, float length, out float near, out float far)
    {
        near = 0f;
        far = length;
        if (!Slab(origin.X, direction.X, box.Min.X, box.Max.X, ref near, ref far))
            return false;
        if (!Slab(origin.Y, direction.Y, box.Min.Y, box.Max.Y, ref near, ref far))
            return false;
        return far >= 0f && near <= far && near < length;
    }

    private static bool Hits(Aabb box, Vector2 origin, Vector2 direction, float length)
    {
        var near = 0f;
        var far = length;
        if (!Slab(origin.X, direction.X, box.Min.X, box.Max.X, ref near, ref far))
            return false;
        if (!Slab(origin.Y, direction.Y, box.Min.Y, box.Max.Y, ref near, ref far))
            return false;
        return far >= 0f && near < length;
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
}
