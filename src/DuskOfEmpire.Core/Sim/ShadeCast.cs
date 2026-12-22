using System.Numerics;

namespace DuskOfEmpire.Core.Sim;

public static class ShadeCast
{
    public const float BodyM = 1.8f;

    static ShadeCast()
    {
        if (!OnFloor(Vector2.Zero, BodyM, new Vector2(2f, 0f), BodyM * 0.5f, out var floor))
            throw new InvalidOperationException("the table top missed the floor");
        if (MathF.Abs(floor.X - 4f) > 0.001f || MathF.Abs(floor.Y) > 0.001f)
            throw new InvalidOperationException("the half-height top did not project to twice the distance");
        if (OnFloor(Vector2.Zero, BodyM, new Vector2(2f, 0f), BodyM, out _))
            throw new InvalidOperationException("a full-height top met the floor");
    }

    public static bool OnFloor(Vector2 light, float lightZ, Vector2 point, float pointZ, out Vector2 floor)
    {
        floor = default;
        var drop = lightZ - pointZ;
        if (drop <= 0.02f)
            return false;
        var t = lightZ / drop;
        floor = light + (point - light) * t;
        return true;
    }
}
