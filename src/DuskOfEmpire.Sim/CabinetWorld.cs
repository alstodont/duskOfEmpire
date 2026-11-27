using System.Numerics;
using DuskOfEmpire.Core.Math;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Sim;

public sealed class CabinetWorld : ICollisionWorld
{
    private readonly ICollisionWorld _inner;
    private readonly Passage _passage;

    public CabinetWorld(ICollisionWorld inner, Passage passage)
    {
        _inner = inner;
        _passage = passage;
    }

    public Vector2 Move(Vector2 position, Vector2 halfExtents, Vector2 delta)
    {
        var next = _inner.Move(position, halfExtents, delta);
        var x = next.X;
        if (Overlaps(new Vector2(x, position.Y), halfExtents))
            x = position.X;
        var y = next.Y;
        if (Overlaps(new Vector2(x, y), halfExtents))
            y = position.Y;
        return new Vector2(x, y);
    }

    public float Cast(Vector2 origin, Vector2 direction, float length)
    {
        var wall = _inner.Cast(origin, direction, length);
        if (!Ray(origin, direction, wall, Box(), out var hit))
            return wall;
        return hit < wall ? hit : wall;
    }

    private bool Overlaps(Vector2 position, Vector2 half) =>
        Aabb.FromCenter(position, half).Overlaps(Box());

    private Aabb Box() => Aabb.FromCenter(_passage.Center, _passage.Half);

    private static bool Ray(Vector2 origin, Vector2 direction, float length, Aabb box, out float distance)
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
}
