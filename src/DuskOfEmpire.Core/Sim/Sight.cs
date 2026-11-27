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

        var gap = new ICollider[]
        {
            new BoxCollider(new Aabb(new Vector2(2f, 0.4f), new Vector2(2.2f, 1.5f))),
            new BoxCollider(new Aabb(new Vector2(2f, -1.5f), new Vector2(2.2f, -0.4f))),
        };
        if (!IsTruth(Vector2.Zero, 0f, new Vector2(3f, 0f), 4f, 30f, gap))
            throw new InvalidOperationException("a gap blocked the view");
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
