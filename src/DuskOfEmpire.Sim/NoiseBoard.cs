using System.Numerics;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Sim;

internal sealed class NoiseBoard
{
    private readonly List<NoiseEvent> _events = new();

    public IReadOnlyList<NoiseEvent> Events => _events;
    public float LastRadiusM { get; private set; }

    public void ClearTick()
    {
        _events.Clear();
        LastRadiusM = 0f;
    }

    public void Reset()
    {
        ClearTick();
    }

    public void Emit(Vector2 at, float radiusM)
    {
        if (radiusM <= 0f)
            return;
        _events.Add(new NoiseEvent(at, radiusM));
        if (radiusM > LastRadiusM)
            LastRadiusM = radiusM;
    }
}
