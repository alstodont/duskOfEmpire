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
    public const float CellM = 0.25f;

    static MemoryRules()
    {
        if (Stage(0f, 15f, 30f, 45f, 55f, 20f, false) != Clear)
            throw new InvalidOperationException("age 0 was not clear");
        if (Stage(14.9f, 15f, 30f, 45f, 55f, 20f, false) != Clear)
            throw new InvalidOperationException("age under 15 was not clear");
        if (Stage(15f, 15f, 30f, 45f, 55f, -20f, false) != Light)
            throw new InvalidOperationException("a class shift applied before a class was chosen");
        if (Stage(30f, 15f, 30f, 45f, 55f, 20f, false) != Strong)
            throw new InvalidOperationException("age 30 was not strong");
        if (Stage(45f, 15f, 30f, 45f, 55f, 20f, false) != Silhouette)
            throw new InvalidOperationException("age 45 was not a silhouette");
        if (Stage(54.9f, 15f, 30f, 45f, 55f, 20f, false) != Silhouette)
            throw new InvalidOperationException("age under 55 was already gone");
        if (Stage(55f, 15f, 30f, 45f, 55f, 20f, false) != Gone)
            throw new InvalidOperationException("age 55 still drew the skeleton");
        if (Boundary(15f, 20f, false) != 15f)
            throw new InvalidOperationException("the stored shift changed a boundary");
        if (Boundary(15f, 20f, true) != 35f)
            throw new InvalidOperationException("a chosen class did not shift the boundary");
        if (Boundary(10f, -20f, true) != 0f)
            throw new InvalidOperationException("a shifted boundary dropped below zero");
    }

    public static int Stage(
        float age,
        float clear,
        float light,
        float strong,
        float silhouette,
        float classShift,
        bool classChosen)
    {
        clear = Boundary(clear, classShift, classChosen);
        light = Boundary(light, classShift, classChosen);
        strong = Boundary(strong, classShift, classChosen);
        silhouette = Boundary(silhouette, classShift, classChosen);
        if (age < clear)
            return Clear;
        if (age < light)
            return Light;
        if (age < strong)
            return Strong;
        if (age < silhouette)
            return Silhouette;
        return Gone;
    }

    public static float Boundary(float seconds, float classShift, bool classChosen) =>
        classChosen ? MathF.Max(0f, seconds + classShift) : seconds;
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
