using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Rendering;

public static class PoseProjection
{
    public const float ActorSideMin = 0.45f;

    static PoseProjection()
    {
        Weights(0f, 9f, out var top, out var side);
        Weights(9f, 9f, out var edgeTop, out var edge);
        if (side != 0f || edge != 0f || top != edgeTop)
            throw new InvalidOperationException("a model took its own tilt");
        if (side + 0.001f >= ActorSideMin)
            throw new InvalidOperationException("the cabinet at the center still kept a side");
    }

    public static void Weights(float distance, float halfSpan, out float top, out float side)
    {
        _ = distance + halfSpan;
        top = 1f;
        side = 0f;
    }
}
