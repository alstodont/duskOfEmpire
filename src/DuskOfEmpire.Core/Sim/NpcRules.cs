using System.Numerics;
using DuskOfEmpire.Core.Ecs;

namespace DuskOfEmpire.Core.Sim;

public static class NpcRules
{
    public const int ZombieHealth = 3;
    public const int WombHealth = 5;
    public const int CrabHealth = 1;
    public const int HerderHealth = 3;

    // shortcut: metres per second are not set this phase; 1 is enough that two seconds close the gap
    public const float ApproachMps = 1f;

    static NpcRules()
    {
        var zombie = ZombieHealth;
        zombie = AfterRay(AfterRay(zombie));
        if (zombie <= 0)
            throw new InvalidOperationException("two hits removed a zombie");
        if (AfterRay(zombie) != 0)
            throw new InvalidOperationException("the third hit left the zombie");
        var womb = WombHealth;
        for (var i = 0; i < 4; i++)
            womb = AfterRay(womb);
        if (womb <= 0)
            throw new InvalidOperationException("four hits removed a womb");
        if (AfterRay(womb) != 0)
            throw new InvalidOperationException("the fifth hit left the womb");
        if (AfterRay(CrabHealth) != 0)
            throw new InvalidOperationException("one hit left a crab");
        var herder = HerderHealth;
        herder = AfterRay(AfterRay(herder));
        if (herder <= 0)
            throw new InvalidOperationException("two hits removed a herder");
        if (AfterRay(herder) != 0)
            throw new InvalidOperationException("the third hit left the herder");

        var kicked = ZombieHealth;
        for (var i = 0; i < 10; i++)
            kicked = AfterKick(kicked);
        if (kicked != ZombieHealth)
            throw new InvalidOperationException("a kick changed health");

        if (CrabCap(5, 5, 20, 50) != 20 || CrabCap(4, 5, 20, 50) != 50)
            throw new InvalidOperationException("the crab cap did not follow the womb's health");
        if (Litter(0, 20, 3) != 3 || Litter(19, 20, 3) != 1 || Litter(20, 20, 3) != 0 || Litter(48, 50, 3) != 2)
            throw new InvalidOperationException("a litter crossed the living cap");
        if (HerderBrought(29f, 30f, 60f) != 0 || HerderBrought(30f, 30f, 60f) != 1)
            throw new InvalidOperationException("the herder brought a zombie before 30 s");
        if (HerderBrought(89.9f, 30f, 60f) != 1 || HerderBrought(90f, 30f, 60f) != 2)
            throw new InvalidOperationException("the herder brought a second zombie before 60 s");
        if (MathF.Abs(RayStep(4f, 30f, 1f / 30f) - 4f) > 0.001f)
            throw new InvalidOperationException("the ray did not cover 4 m in one step");

        var pos = Vector2.Zero;
        var target = new Vector2(5f, 0f);
        for (var i = 0; i < 60; i++)
            pos = StepToward(pos, target, 1f / 30f, false);
        if (!(Vector2.Distance(pos, target) < Vector2.Distance(Vector2.Zero, target)))
            throw new InvalidOperationException("two seconds on a clear line did not close the gap");
        if (StepToward(new Vector2(1f, 0f), target, 2f, true) != new Vector2(1f, 0f))
            throw new InvalidOperationException("a blocked line still closed the gap");

        if (!BodyDistance(Vector2.Zero, Vector2.UnitX, 4f, new Vector2(2f, 0f), 0.4f, out var hit) || MathF.Abs(hit - 1.6f) > 0.001f)
            throw new InvalidOperationException("the ray missed a body on its line");
        if (BodyDistance(Vector2.Zero, Vector2.UnitX, 4f, new Vector2(2f, 2f), 0.4f, out _))
            throw new InvalidOperationException("the ray hit a body off its line");
    }

    public static int HealthOf(NpcKind kind) => kind switch
    {
        NpcKind.Womb => WombHealth,
        NpcKind.Crab => CrabHealth,
        NpcKind.Herder => HerderHealth,
        _ => ZombieHealth,
    };

    public static float Half(NpcKind kind) => kind switch
    {
        // shortcut: the phase does not set body sizes; these only keep the four apart
        NpcKind.Womb => 0.7f,
        NpcKind.Herder => 0.5f,
        NpcKind.Crab => 0.18f,
        _ => 0.4f,
    };

    public static int AfterRay(int health) => health > 0 ? health - 1 : 0;

    public static int AfterKick(int health) => health;

    public static int CrabCap(int health, int full, int capFull, int capHurt) =>
        health >= full ? capFull : capHurt;

    public static int Litter(int alive, int cap, int litter)
    {
        var room = cap - alive;
        if (room <= 0 || litter <= 0)
            return 0;
        return room < litter ? room : litter;
    }

    public static int HerderBrought(float clock, float firstSec, float repeatSec)
    {
        if (clock < firstSec || repeatSec <= 0f)
            return 0;
        return 1 + (int)MathF.Floor((clock - firstSec) / repeatSec);
    }

    public static float RayStep(float stanceRangeM, float tickRate, float dt) =>
        stanceRangeM * tickRate * dt;

    public static Vector2 StepToward(Vector2 from, Vector2 to, float dt, bool blocked)
    {
        if (blocked || dt <= 0f)
            return from;
        var delta = to - from;
        var length = delta.Length();
        var step = ApproachMps * dt;
        if (length <= 0.0001f || step <= 0f)
            return from;
        if (step >= length)
            return to;
        return from + delta / length * step;
    }

    public static bool BodyDistance(
        Vector2 origin,
        Vector2 direction,
        float length,
        Vector2 center,
        float half,
        out float distance)
    {
        distance = 0f;
        if (length <= 0f)
            return false;
        var near = 0f;
        var far = length;
        if (!Slab(origin.X, direction.X, center.X - half, center.X + half, ref near, ref far))
            return false;
        if (!Slab(origin.Y, direction.Y, center.Y - half, center.Y + half, ref near, ref far))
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
