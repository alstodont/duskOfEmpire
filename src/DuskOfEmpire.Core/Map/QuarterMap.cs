using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using DuskOfEmpire.Core.Math;

namespace DuskOfEmpire.Core.Map;

public sealed class GridPoint
{
    public int X { get; set; }
    public int Y { get; set; }
}

public sealed class Opening
{
    public int X { get; set; }
    public int Y { get; set; }
    public string Along { get; set; } = "x";
    public string Kind { get; set; } = "door";
}

public sealed class RoofSlot;

public sealed class HouseFile
{
    public List<Vector2> Footprint { get; set; } = new();
    public List<Opening> Openings { get; set; } = new();
    public RoofSlot Roof { get; set; } = new();
}

public sealed class OpeningView
{
    public required string Kind { get; init; }
    public required Aabb FloorStrip { get; init; }
}

public sealed class HouseView
{
    static HouseView()
    {
        var house = new HouseView
        {
            CellSizeM = 1f,
            Contour = [new(0f, 0f), new(4f, 0f), new(4f, 4f), new(0f, 4f)],
            Openings = Array.Empty<OpeningView>(),
        };
        var houses = new[] { house };
        if (!house.RoofShown(new Vector2(2f, -5f), 1.5f) || !RoofCovers(houses, new Vector2(2f, 2f), new Vector2(2f, -5f), 1.5f))
            throw new InvalidOperationException("the roof did not cover the interior");
        if (house.RoofShown(new Vector2(2f, 2f), 1.5f) || RoofCovers(houses, new Vector2(2f, 2f), new Vector2(2f, 2f), 1.5f))
            throw new InvalidOperationException("the roof covered the interior while the player was inside");
        if (house.RoofShown(new Vector2(2f, -1f), 1.5f) || RoofCovers(houses, new Vector2(2f, 2f), new Vector2(2f, -1f), 1.5f))
            throw new InvalidOperationException("the roof stayed up beside the wall");
        if (RoofCovers(houses, new Vector2(2f, -3f), new Vector2(2f, -5f), 1.5f))
            throw new InvalidOperationException("the roof covered the street");
    }

    public required float CellSizeM { get; init; }
    public required Vector2[] Contour { get; init; }
    public required IReadOnlyList<OpeningView> Openings { get; init; }

    public bool RoofShown(Vector2 player, float roofHideRadiusM) =>
        !Contains(player) && DistanceToWall(player) >= roofHideRadiusM;

    public static bool RoofCovers(IReadOnlyList<HouseView>? houses, Vector2 point, Vector2 player, float roofHideRadiusM)
    {
        if (houses == null)
            return false;
        for (var i = 0; i < houses.Count; i++)
        {
            var house = houses[i];
            if (!house.Contains(point))
                continue;
            return house.RoofShown(player, roofHideRadiusM);
        }

        return false;
    }

    public bool Contains(Vector2 point)
    {
        var inside = false;
        for (int i = 0, j = Contour.Length - 1; i < Contour.Length; j = i++)
        {
            var a = Contour[i];
            var b = Contour[j];
            if ((a.Y > point.Y) != (b.Y > point.Y) &&
                point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }

        return inside;
    }

    public float DistanceToWall(Vector2 point)
    {
        var best = float.MaxValue;
        for (var i = 0; i < Contour.Length; i++)
            best = MathF.Min(best, DistanceToSegment(point, Contour[i], Contour[(i + 1) % Contour.Length]));
        return best;
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var lengthSquared = ab.LengthSquared();
        if (lengthSquared < 0.000001f)
            return Vector2.Distance(point, a);
        var t = global::System.Math.Clamp(Vector2.Dot(point - a, ab) / lengthSquared, 0f, 1f);
        return Vector2.Distance(point, a + ab * t);
    }
}

public sealed class MapFile
{
    public const float WallThicknessM = 0.2f;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new Vector2JsonConverter() },
    };

    static MapFile() => SelfCheck();

    public float CellSizeM { get; set; } = 4f;
    public Vector2 Spawn { get; set; }
    public List<HouseFile> Houses { get; set; } = new();

    [JsonIgnore]
    public IReadOnlyList<HouseView> Views { get; private set; } = Array.Empty<HouseView>();

    public static MapFile Read(string path)
    {
        var file = JsonSerializer.Deserialize<MapFile>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException(path);
        if (file.Houses is null)
            throw new InvalidDataException($"{path} has no houses");
        return file;
    }

    public void Write(string path) =>
        File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));

    public MapData Build(float playerHalfM)
    {
        if (CellSizeM < 1f)
            throw new InvalidDataException("CellSizeM is below 1");
        if (Houses.Count == 0)
            throw new InvalidDataException("the quarter has no house");

        var walls = new List<ICollider>();
        var views = new List<HouseView>();
        var seen = new HashSet<(int X, int Y, string Along)>();
        foreach (var house in Houses)
        {
            if (house.Footprint is null || house.Footprint.Count < 4)
                throw new InvalidDataException("a house contour is missing");
            var edges = Edges(house.Footprint, CellSizeM);
            var openings = IndexOpenings(house, edges);
            var contour = house.Footprint.ToArray();

            var drawOpenings = new List<OpeningView>();
            foreach (var edge in edges)
            {
                if (!seen.Add((edge.X, edge.Y, edge.Along)))
                    continue;
                openings.TryGetValue((edge.X, edge.Y, edge.Along), out var kind);
                if (kind != "door")
                    walls.Add(new BoxCollider(ToAabb(edge.X, edge.Y, edge.Along, CellSizeM)));
                if (kind is "window" or "gap" or "door")
                    drawOpenings.Add(new OpeningView
                    {
                        Kind = kind,
                        FloorStrip = FloorStrip(edge, contour, CellSizeM),
                    });
            }

            views.Add(new HouseView { CellSizeM = CellSizeM, Contour = contour, Openings = drawOpenings });
        }

        if (walls.Count == 0)
            throw new InvalidDataException("the quarter has no walls");

        var body = Aabb.FromCenter(Spawn, new Vector2(playerHalfM, playerHalfM));
        foreach (var wall in walls)
        {
            if (wall.Bounds.Overlaps(body))
                throw new InvalidDataException("spawn intersects a wall");
        }

        Views = views;
        return new MapData { Spawn = Spawn, Colliders = walls };
    }

    public static List<GridPoint> FootprintFromCells(IReadOnlySet<(int X, int Y)> cells)
    {
        var directed = new Dictionary<(int X, int Y), (int X, int Y)>();
        foreach (var (x, y) in cells)
        {
            if (!cells.Contains((x, y - 1)))
                directed[(x, y)] = (x + 1, y);
            if (!cells.Contains((x, y + 1)))
                directed[(x + 1, y + 1)] = (x, y + 1);
            if (!cells.Contains((x - 1, y)))
                directed[(x, y + 1)] = (x, y);
            if (!cells.Contains((x + 1, y)))
                directed[(x + 1, y)] = (x + 1, y + 1);
        }

        if (directed.Count == 0)
            return new List<GridPoint>();

        var start = directed.Keys.OrderBy(p => p.Y).ThenBy(p => p.X).First();
        var loop = new List<GridPoint>();
        var cursor = start;
        do
        {
            if (!directed.TryGetValue(cursor, out var next))
                throw new InvalidDataException("the house contour is not one loop");
            loop.Add(new GridPoint { X = cursor.X, Y = cursor.Y });
            directed.Remove(cursor);
            cursor = next;
        }
        while (cursor != start);

        if (directed.Count != 0)
            throw new InvalidDataException("the house contour is not one loop");
        return loop;
    }

    public static Aabb ToAabb(int x, int y, string along, float cellSizeM)
    {
        var half = WallThicknessM * 0.5f;
        if (along == "x")
            return new Aabb(new Vector2(x * cellSizeM, y * cellSizeM - half), new Vector2((x + 1) * cellSizeM, y * cellSizeM + half));
        if (along == "y")
            return new Aabb(new Vector2(x * cellSizeM - half, y * cellSizeM), new Vector2(x * cellSizeM + half, (y + 1) * cellSizeM));
        throw new InvalidDataException("edge axis is not x or y");
    }

    private static List<Edge> Edges(List<Vector2> footprint, float cellSizeM)
    {
        var edges = new List<Edge>(footprint.Count);
        for (var i = 0; i < footprint.Count; i++)
        {
            var a = footprint[i];
            var b = footprint[(i + 1) % footprint.Count];
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            var alongX = MathF.Abs(dy) <= 0.001f && MathF.Abs(MathF.Abs(dx) - cellSizeM) <= 0.001f;
            var alongY = MathF.Abs(dx) <= 0.001f && MathF.Abs(MathF.Abs(dy) - cellSizeM) <= 0.001f;
            if (alongX == alongY)
                throw new InvalidDataException("an edge is not one grid step on x or y");
            if (alongX)
                edges.Add(new Edge(GridIndex(MathF.Min(a.X, b.X), cellSizeM), GridIndex(a.Y, cellSizeM), "x"));
            else
                edges.Add(new Edge(GridIndex(a.X, cellSizeM), GridIndex(MathF.Min(a.Y, b.Y), cellSizeM), "y"));
        }

        return edges;
    }

    private static int GridIndex(float meters, float cellSizeM)
    {
        var index = meters / cellSizeM;
        var rounded = MathF.Round(index);
        if (MathF.Abs(index - rounded) > 0.001f)
            throw new InvalidDataException("contour is off the grid");
        return (int)rounded;
    }

    private static Dictionary<(int X, int Y, string Along), string> IndexOpenings(HouseFile house, List<Edge> edges)
    {
        var onContour = edges.Select(edge => (edge.X, edge.Y, edge.Along)).ToHashSet();
        var openings = new Dictionary<(int X, int Y, string Along), string>();
        foreach (var opening in house.Openings ?? new List<Opening>())
        {
            var along = opening.Along;
            if (along is not ("x" or "y"))
                throw new InvalidDataException("edge axis is not x or y");
            if (opening.Kind is not ("door" or "window" or "gap"))
                throw new InvalidDataException("opening kind is not door, window, or gap");
            var key = (opening.X, opening.Y, along);
            if (!onContour.Contains(key))
                throw new InvalidDataException("an opening is not on the house contour");
            openings[key] = opening.Kind;
        }

        return openings;
    }

    private static Aabb FloorStrip(Edge edge, Vector2[] contour, float cellSizeM)
    {
        var a = edge.Along == "x"
            ? new Vector2(edge.X * cellSizeM, edge.Y * cellSizeM)
            : new Vector2(edge.X * cellSizeM, edge.Y * cellSizeM);
        var b = edge.Along == "x"
            ? new Vector2((edge.X + 1) * cellSizeM, edge.Y * cellSizeM)
            : new Vector2(edge.X * cellSizeM, (edge.Y + 1) * cellSizeM);
        var mid = (a + b) * 0.5f;
        var normal = edge.Along == "x" ? new Vector2(0f, 1f) : new Vector2(1f, 0f);
        var probe = new HouseView { CellSizeM = cellSizeM, Contour = contour, Openings = Array.Empty<OpeningView>() };
        if (!probe.Contains(mid + normal * 0.2f))
            normal = -normal;
        var depth = MathF.Min(cellSizeM * 0.45f, 1.5f);
        var halfThickness = WallThicknessM * 0.5f;
        if (edge.Along == "x")
        {
            var y0 = normal.Y > 0f ? mid.Y + halfThickness : mid.Y - halfThickness - depth;
            var y1 = normal.Y > 0f ? mid.Y + halfThickness + depth : mid.Y - halfThickness;
            return new Aabb(new Vector2(a.X, y0), new Vector2(b.X, y1));
        }

        var x0 = normal.X > 0f ? mid.X + halfThickness : mid.X - halfThickness - depth;
        var x1 = normal.X > 0f ? mid.X + halfThickness + depth : mid.X - halfThickness;
        return new Aabb(new Vector2(x0, a.Y), new Vector2(x1, b.Y));
    }

    private static void SelfCheck()
    {
        var wall = ToAabb(0, 0, "x", 4f);
        if (MathF.Abs(wall.Min.Y - (-0.1f)) > 0.0001f || MathF.Abs(wall.Max.X - 4f) > 0.0001f)
            throw new InvalidOperationException("wall thickness is not centered on the grid line");

        var cells = new HashSet<(int X, int Y)>
        {
            (0, 0), (1, 0), (2, 0), (0, 1), (1, 1), (2, 1),
        };
        var file = new MapFile
        {
            CellSizeM = 4f,
            Spawn = new Vector2(6f, -2f),
            Houses = new List<HouseFile>
            {
                new()
                {
                    Footprint = FootprintFromCells(cells).Select(point => new Vector2(point.X * 4f, point.Y * 4f)).ToList(),
                    Openings = new List<Opening>
                    {
                        new() { X = 1, Y = 0, Along = "x", Kind = "door" },
                        new() { X = 1, Y = 2, Along = "x", Kind = "window" },
                    },
                },
            },
        };
        var data = file.Build(0.4f);
        var door = Aabb.FromCenter(new Vector2(6f, 0f), new Vector2(0.3f, 0.05f));
        if (data.Colliders.Any(collider => collider.Bounds.Overlaps(door)))
            throw new InvalidOperationException("a door still blocks the player");
        var solid = Aabb.FromCenter(new Vector2(2f, 0f), new Vector2(0.3f, 0.05f));
        if (!data.Colliders.Any(collider => collider.Bounds.Overlaps(solid)))
            throw new InvalidOperationException("a solid edge produced no wall");
    }

    private readonly record struct Edge(int X, int Y, string Along);

    private sealed class Vector2JsonConverter : JsonConverter<Vector2>
    {
        public override Vector2 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
                throw new JsonException("a point must be an object");
            float x = 0f;
            float y = 0f;
            while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
            {
                var name = reader.GetString();
                reader.Read();
                var value = reader.GetSingle();
                if (string.Equals(name, "X", StringComparison.OrdinalIgnoreCase))
                    x = value;
                else if (string.Equals(name, "Y", StringComparison.OrdinalIgnoreCase))
                    y = value;
            }

            return new Vector2(x, y);
        }

        public override void Write(Utf8JsonWriter writer, Vector2 value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("X", value.X);
            writer.WriteNumber("Y", value.Y);
            writer.WriteEndObject();
        }
    }
}
