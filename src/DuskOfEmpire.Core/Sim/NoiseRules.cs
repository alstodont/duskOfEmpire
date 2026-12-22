using System.Numerics;

namespace DuskOfEmpire.Core.Sim;

public static class NoiseRules
{
    public const byte Idle = 0;
    public const byte Hunt = 1;
    public const byte Search = 2;

    static NoiseRules()
    {
        if (!Heard(6.5f, 7f, false, 0.4f))
            throw new InvalidOperationException("an open step inside its radius was missed");
        if (Heard(8f, 7f, false, 0.4f))
            throw new InvalidOperationException("an open step was heard past its radius");
        if (Heard(6.5f, 7f, true, 0.4f))
            throw new InvalidOperationException("a wall did not muffle the step");
        if (!Heard(2.5f, 7f, true, 0.4f))
            throw new InvalidOperationException("a muffled step beside the wall was missed");
        if (!Heard(12f, 32f, true, 0.4f))
            throw new InvalidOperationException("a muffled shot behind the house was missed");
        if (Heard(13.5f, 32f, true, 0.4f))
            throw new InvalidOperationException("a muffled shot reached past the share");
    }

    public static bool Heard(float distance, float radius, bool wall, float wallShare)
    {
        if (radius <= 0f || distance < 0f)
            return false;
        var reach = wall ? radius * wallShare : radius;
        return distance <= reach;
    }

    public static bool Sees(float distance, float sightM, bool blocked) =>
        !blocked && distance <= sightM;
}
