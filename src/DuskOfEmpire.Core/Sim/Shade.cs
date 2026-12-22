using System.Numerics;
using DuskOfEmpire.Core.Math;

namespace DuskOfEmpire.Core.Sim;

public readonly struct Glow
{
    public Vector2 Origin { get; init; }
    public float Facing { get; init; }
    public float Range { get; init; }
    public float HalfAngleDeg { get; init; }
    public bool Hard { get; init; }
    public bool Strong { get; init; }
    public bool Lit { get; init; }
}

public static class Shade
{
    public static readonly Vector2 LampAt = new(4f, 4f);
    public static readonly Vector2 StreetAt = new(6f, -4f);
    public static readonly Vector2 TableAt = new(8f, 4f);

    static Shade()
    {
        var dark = new Glow { Origin = Vector2.Zero, Range = 4f, HalfAngleDeg = 180f, Lit = false };
        if (Reaches(dark, new Vector2(1f, 0f), Array.Empty<Aabb>()))
            throw new InvalidOperationException("a dark phase lit the point");

        var lamp = new Glow { Origin = Vector2.Zero, Range = 5f, HalfAngleDeg = 180f, Lit = true };
        var cabinet = new[] { new Aabb(new Vector2(1.5f, -0.4f), new Vector2(2.2f, 0.4f)) };
        if (Reaches(lamp, new Vector2(3f, 0f), cabinet))
            throw new InvalidOperationException("the cabinet shadow stayed visible");
        if (!Reaches(lamp, new Vector2(1f, 0f), cabinet))
            throw new InvalidOperationException("the lit side of the cabinet went dark");

        var cone = Lantern(Vector2.Zero, 0f, 4f, 30f);
        var open = Array.Empty<Aabb>();
        if (Fade(cone, new Vector2(2f, 0f), open) < 0.99f)
            throw new InvalidOperationException("the open cone did not cover its middle");
        if (Fade(cone, new Vector2(4f + MemoryRules.CellM + 0.02f, 0f), open) > 0.01f)
            throw new InvalidOperationException("the cone edge stayed a hard step");
    }

    public static Glow Lantern(Vector2 origin, float facing, float range, float halfAngleDeg) => new()
    {
        Origin = origin,
        Facing = facing,
        Range = range,
        HalfAngleDeg = halfAngleDeg,
        Hard = true,
        Strong = true,
        Lit = true,
    };

    public static Glow Lamp(float range) => new()
    {
        Origin = LampAt,
        Range = range,
        HalfAngleDeg = 180f,
        Hard = false,
        Strong = false,
        Lit = true,
    };

    public static Glow Street(float range) => new()
    {
        Origin = StreetAt,
        Range = range,
        HalfAngleDeg = 180f,
        Hard = true,
        Strong = false,
        Lit = true,
    };

    public static bool Reaches(Glow glow, Vector2 point, IReadOnlyList<Aabb> blocks)
    {
        if (!glow.Lit || glow.Range <= 0f)
            return false;
        var delta = point - glow.Origin;
        var length = delta.Length();
        if (length > glow.Range)
            return false;
        if (glow.HalfAngleDeg < 179f && length > 0.0001f
            && !CombatRules.InSector(glow.Facing, glow.Origin, point, glow.HalfAngleDeg))
            return false;
        return !Sight.Blocked(glow.Origin, point, blocks);
    }

    public static float Fade(Glow glow, Vector2 point, IReadOnlyList<Aabb> blocks)
    {
        if (!glow.Lit || glow.Range <= 0f)
            return 0f;
        var delta = point - glow.Origin;
        var dist = delta.Length();
        var band = MemoryRules.CellM;
        if (dist > glow.Range + band)
            return 0f;
        if (dist > 0.0001f && Sight.Blocked(glow.Origin, point, blocks))
            return 0f;
        var radial = dist <= glow.Range ? 1f : 1f - (dist - glow.Range) / band;
        if (glow.HalfAngleDeg >= 179f || dist <= 0.0001f)
            return radial;
        var facing = new Vector2(MathF.Cos(glow.Facing), MathF.Sin(glow.Facing));
        var dir = delta / dist;
        var dot = Vector2.Dot(facing, dir);
        if (dot > 1f)
            dot = 1f;
        if (dot < -1f)
            dot = -1f;
        var ang = MathF.Acos(dot);
        var half = glow.HalfAngleDeg * (MathF.PI / 180f);
        var arc = MathF.Atan2(band, MathF.Max(dist, band));
        if (ang > half + arc)
            return 0f;
        var angular = ang <= half ? 1f : 1f - (ang - half) / arc;
        return radial * angular;
    }
}
