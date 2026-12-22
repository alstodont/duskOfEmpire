using System.Numerics;

namespace DuskOfEmpire.Core.Sim;

public static class CombatRules
{
    static CombatRules()
    {
        var stepped = Approach(3f, -3f, 0.1f);
        if (stepped < 3f)
            throw new InvalidOperationException("turn took the long way around");

        var chord = 2f * 4f * MathF.Sin(30f * MathF.PI / 180f);
        if (MathF.Abs(chord - 4f) > 0.001f)
            throw new InvalidOperationException("stance chord is not 4 m");

        if (!InSector(0f, Vector2.Zero, new Vector2(4f, 0f), 30f))
            throw new InvalidOperationException("a point on the stance axis was rejected");
        if (!InSector(0f, Vector2.Zero, Direction(29f) * 4f, 30f))
            throw new InvalidOperationException("a point inside the stance was rejected");
        if (InSector(0f, Vector2.Zero, Direction(31f) * 4f, 30f))
            throw new InvalidOperationException("a point outside the stance was counted");

        if (MathF.Abs(KickImpulse(80f, 15f, 6f) - (1440f / 19f)) > 0.001f)
            throw new InvalidOperationException("kick impulse is not 1440/19");
        if (MathF.Abs(KickSpeed(80f, 15f, 6f) - (96f / 19f)) > 0.001f)
            throw new InvalidOperationException("crate speed after a kick is not 96/19");

        var waiting = false;
        if (!TakeFire(true, false, ref waiting) || waiting)
            throw new InvalidOperationException("a free gun ignored the press");
        if (TakeFire(true, true, ref waiting) || !waiting)
            throw new InvalidOperationException("a press during the shot was dropped");
        if (!TakeFire(false, false, ref waiting) || waiting)
            throw new InvalidOperationException("the stored press did not fire when the gun was free");
        if (TakeFire(false, false, ref waiting))
            throw new InvalidOperationException("the stored press fired twice");
    }

    public static bool TakeFire(bool pressed, bool busy, ref bool waiting)
    {
        if (pressed)
            waiting = true;
        if (busy || !waiting)
            return false;
        waiting = false;
        return true;
    }

    public static float Approach(float current, float target, float maxRadians)
    {
        var delta = Delta(current, target);
        if (MathF.Abs(delta) <= maxRadians)
            return target;
        return current + MathF.Sign(delta) * maxRadians;
    }

    public static bool InSector(float facingRadians, Vector2 origin, Vector2 point, float halfAngleDeg)
    {
        var delta = point - origin;
        if (delta.LengthSquared() < 0.000001f)
            return true;
        var angle = MathF.Atan2(delta.Y, delta.X);
        var half = halfAngleDeg * MathF.PI / 180f;
        return MathF.Abs(Delta(facingRadians, angle)) <= half + 0.0001f;
    }

    public static float KickImpulse(float playerMassKg, float bodyMassKg, float speedMps) =>
        playerMassKg * bodyMassKg / (playerMassKg + bodyMassKg) * speedMps;

    public static float KickSpeed(float playerMassKg, float bodyMassKg, float speedMps) =>
        speedMps * playerMassKg / (playerMassKg + bodyMassKg);

    private static float Delta(float from, float to)
    {
        var turn = MathF.PI * 2f;
        var delta = (to - from) % turn;
        if (delta > MathF.PI)
            delta -= turn;
        if (delta < -MathF.PI)
            delta += turn;
        return delta;
    }

    private static Vector2 Direction(float degrees)
    {
        var radians = degrees * MathF.PI / 180f;
        return new Vector2(MathF.Cos(radians), MathF.Sin(radians));
    }
}
