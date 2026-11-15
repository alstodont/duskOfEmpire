using System.Numerics;
using DuskOfEmpire.Core.Math;

namespace DuskOfEmpire.Core.Map;

public interface ICollider
{
    Aabb Bounds { get; }
}

public sealed class BoxCollider : ICollider
{
    public BoxCollider(Aabb bounds) => Bounds = bounds;

    public Aabb Bounds { get; }
}

public sealed class MapData
{
    public Vector2 Spawn { get; init; }
    public IReadOnlyList<ICollider> Colliders { get; init; } = Array.Empty<ICollider>();
}

public interface IMapLoader
{
    MapData Load(string path, float playerHalfM);
}

public sealed class JsonMapLoader : IMapLoader
{
    public MapFile File { get; private set; } = new();

    public MapData Load(string path, float playerHalfM)
    {
        File = MapFile.Read(path);
        return File.Build(playerHalfM);
    }
}
