using System.Numerics;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Sim;

internal sealed class NoiseBoard
{
    private readonly List<NoiseEvent> _events = new();

    public IReadOnlyList<NoiseEvent> Events => _events;
    public float LastRadiusM { get; private set; }
    public Vector2 LastAt { get; private set; }
    public float HeardRadiusM { get; private set; }
    public Vector2 HeardAt { get; private set; }
    public float HeardHeading { get; private set; }
    public bool HeardDirected { get; private set; }

    public void ClearTick()
    {
        _events.Clear();
        LastRadiusM = 0f;
    }

    public void Reset()
    {
        ClearTick();
        LastAt = default;
        HeardRadiusM = 0f;
        HeardAt = default;
        HeardHeading = 0f;
        HeardDirected = false;
    }

    public void Emit(Vector2 at, float radiusM, float heading = 0f, bool directed = false)
    {
        if (radiusM <= 0f)
            return;
        _events.Add(new NoiseEvent(at, radiusM));
        if (radiusM > LastRadiusM)
        {
            LastRadiusM = radiusM;
            LastAt = at;
        }

        HeardRadiusM = radiusM;
        HeardAt = at;
        HeardHeading = heading;
        HeardDirected = directed;
    }
}
