namespace DuskOfEmpire.Sim;

public enum CueKind : byte
{
    Step,
    Shot,
    Hit,
    Strike,
    Capture,
}

public readonly record struct SimCue(CueKind Kind);

public sealed class CueBoard
{
    private readonly List<SimCue> _items = new();

    public IReadOnlyList<SimCue> Items => _items;

    public void Clear() => _items.Clear();

    public void Add(CueKind kind) => _items.Add(new SimCue(kind));
}
