using System.Numerics;
using DuskOfEmpire.Core.Math;

namespace DuskOfEmpire.Core.Sim;

public static class StreetBases
{
    public readonly record struct Piece(string Basis, string Crown, Vector2 At);

    public static readonly Piece[] All =
    [
        new("street/lamp/0.png", "street/lamp/top/0.png", Shade.StreetAt),
        new("street/lamp/1.png", "street/lamp/top/1.png", new Vector2(11f, -6f)),
        new("street/tree/0.png", "street/tree/top/0.png", new Vector2(2f, -6f)),
        new("street/tree/1.png", "street/tree/top/1.png", new Vector2(7f, -7f)),
    ];

    public static Aabb[] Boxes { get; }

    private static readonly Dictionary<string, SpritePaint.Bounds> _paint = new();

    static StreetBases()
    {
        Boxes = Read(FindArt());
        if (Boxes.Length != All.Length)
            throw new InvalidOperationException("a tree or a lamp base was dropped");
        for (var i = 0; i < Boxes.Length; i++)
        {
            var half = (Boxes[i].Max - Boxes[i].Min) * 0.5f;
            if (half.X <= 0f || half.Y <= 0f)
                throw new InvalidOperationException("a street base had no extent");
            if (MathF.Abs(half.X - 0.4f) < 0.0001f && MathF.Abs(half.Y - 0.4f) < 0.0001f)
                throw new InvalidOperationException("a street base used the player square");
            var paint = Cached(All[i].Basis);
            var canvas = Footprint(paint.Width, paint.Height, All[i].At);
            var center = (Boxes[i].Min + Boxes[i].Max) * 0.5f;
            if (!canvas.Contains(center))
                throw new InvalidOperationException("a street base left its place");
            if (All[i].Basis.Contains("lamp", StringComparison.Ordinal)
                && half.X * half.Y * 4f > (paint.Width * paint.Height) / (FrameRules.PixelsPerMeter * FrameRules.PixelsPerMeter) * 0.5f)
                throw new InvalidOperationException("the lamp plate stayed a collider");
        }
    }

    public static Aabb Paint(string relative, Vector2 at) => SpritePaint.World(Cached(relative), at);

    private static SpritePaint.Bounds Cached(string relative)
    {
        if (_paint.TryGetValue(relative, out var paint))
            return paint;
        paint = SpritePaint.Read(FileOf(FindArt(), relative));
        _paint[relative] = paint;
        return paint;
    }

    // texture height lies on world X and width on world Y, the same axes as a resting quad
    public static Aabb Footprint(int widthPx, int heightPx, Vector2 at)
    {
        var ppm = FrameRules.PixelsPerMeter;
        var along = heightPx / ppm * 0.5f;
        var side = widthPx / ppm * 0.5f;
        return Aabb.FromCenter(at, new Vector2(along, side));
    }

    private static Aabb[] Read(string artRoot)
    {
        var boxes = new Aabb[All.Length];
        for (var i = 0; i < All.Length; i++)
        {
            var path = FileOf(artRoot, All[i].Basis);
            if (!File.Exists(path))
                throw new InvalidOperationException("a street base file was missing");
            var paint = SpritePaint.Read(path);
            _paint[All[i].Basis] = paint;
            boxes[i] = SpritePaint.World(paint, All[i].At);
        }

        return boxes;
    }

    private static string FindArt()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 8 && dir != null; i++)
        {
            var output = Path.Combine(dir, "art");
            if (File.Exists(FileOf(output, All[0].Basis)))
                return output;
            var source = Path.Combine(dir, "src", "DuskOfEmpire.Rendering", "Content", "art");
            if (File.Exists(FileOf(source, All[0].Basis)))
                return source;
            dir = Path.GetDirectoryName(dir);
        }

        throw new InvalidOperationException("the street bases were not next to the host");
    }

    private static string FileOf(string root, string relative)
    {
        var path = root;
        var parts = relative.Split('/');
        for (var i = 0; i < parts.Length; i++)
            path = Path.Combine(path, parts[i]);
        return path;
    }
}
