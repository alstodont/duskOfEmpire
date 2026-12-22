using System.Numerics;
using DuskOfEmpire.Core.Math;

namespace DuskOfEmpire.Core.Sim;

public static class MemoryRules
{
    public const int Clear = 0;
    public const int Light = 1;
    public const int Strong = 2;
    public const int Silhouette = 3;
    public const int Gone = 4;
    public const int Unseen = 5;
    public const float CellM = 0.25f;
    public const float ShotStripM = 0.5f;

    static MemoryRules()
    {
        if (Stage(0f, 20f, 30f, 45f, 5f, false) != Light)
            throw new InvalidOperationException("a fresh look was not level 1");
        if (Stage(19.9f, 20f, 30f, 45f, 5f, false) != Light)
            throw new InvalidOperationException("age under 20 left level 1");
        if (Stage(20f, 20f, 30f, 45f, 5f, false) != Strong)
            throw new InvalidOperationException("age 20 was not level 2");
        if (Stage(30f, 20f, 30f, 45f, 5f, false) != Silhouette)
            throw new InvalidOperationException("age 30 was not level 3");
        if (Stage(44.9f, 20f, 30f, 45f, 5f, false) != Silhouette)
            throw new InvalidOperationException("age under 45 was already level 4");
        if (Stage(45f, 20f, 30f, 45f, 5f, false) != Gone)
            throw new InvalidOperationException("age 45 was not level 4");
        if (Stage(15f, 20f, 30f, 45f, 5f, false) != Light)
            throw new InvalidOperationException("the tank shift applied before a class was chosen");
        if (Stage(14.9f, 20f, 30f, 45f, 5f, true) != Light)
            throw new InvalidOperationException("the tank left level 1 early");
        if (Stage(15f, 20f, 30f, 45f, 5f, true) != Strong)
            throw new InvalidOperationException("the tank did not start level 2 at 15 s");
        if (Stage(24.9f, 20f, 30f, 45f, 5f, true) != Strong)
            throw new InvalidOperationException("the tank left level 2 early");
        if (Stage(25f, 20f, 30f, 45f, 5f, true) != Silhouette)
            throw new InvalidOperationException("the tank did not start level 3 at 25 s");
        if (Stage(39.9f, 20f, 30f, 45f, 5f, true) != Silhouette)
            throw new InvalidOperationException("the tank left level 3 early");
        if (Stage(40f, 20f, 30f, 45f, 5f, true) != Gone)
            throw new InvalidOperationException("the tank did not start level 4 at 40 s");
        var wild = 0;
        for (var roll = 0; roll < 100; roll++)
        {
            if (PhantomWanders(roll))
                wild++;
        }

        if (wild != 5 || PhantomWanders(5))
            throw new InvalidOperationException("the wandering phantom was not 5 in 100");
    }

    public static int Stage(float age, float first, float second, float third, float tankShift, bool tank)
    {
        if (tank && tankShift > 0f)
        {
            first = MathF.Max(0f, first - tankShift);
            second = MathF.Max(0f, second - tankShift);
            third = MathF.Max(0f, third - tankShift);
        }

        if (age < first)
            return Light;
        if (age < second)
            return Strong;
        if (age < third)
            return Silhouette;
        return Gone;
    }

    public static bool PhantomWanders(int roll) => roll < 5;
}

public static class MemoryGrid
{
    public static void Visit(Aabb box, List<Vector2> centers)
    {
        var step = MemoryRules.CellM;
        var x0 = MathF.Floor(box.Min.X / step) * step;
        var y0 = MathF.Floor(box.Min.Y / step) * step;
        for (var y = y0; y < box.Max.Y; y += step)
        {
            for (var x = x0; x < box.Max.X; x += step)
            {
                var min = new Vector2(MathF.Max(x, box.Min.X), MathF.Max(y, box.Min.Y));
                var max = new Vector2(MathF.Min(x + step, box.Max.X), MathF.Min(y + step, box.Max.Y));
                if (max.X <= min.X || max.Y <= min.Y)
                    continue;
                centers.Add((min + max) * 0.5f);
            }
        }
    }
}
