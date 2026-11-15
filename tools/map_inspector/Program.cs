using Vector2 = System.Numerics.Vector2;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Map;
using DuskOfEmpire.Core.Math;
using DuskOfEmpire.Rendering;
using XnaVec2 = Microsoft.Xna.Framework.Vector2;

namespace DuskOfEmpire.MapInspector;

public static class Program
{
    public static void Main()
    {
        using var game = new InspectorGame();
        game.Run();
    }
}

public sealed class InspectorGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly Camera2D _camera = new();
    private readonly HashSet<(int X, int Y)> _cells = new();
    private readonly Dictionary<(int X, int Y, string Along), string> _openings = new();
    private readonly string _mapPath;
    private readonly float _playerHalfM;

    private PrimitivesRenderer? _draw;
    private MouseState _mouse;
    private KeyboardState _keys;
    private float _cellSize = 4f;
    private Vector2 _spawn;
    private string _status = "";

    public InspectorGame()
    {
        _graphics = new GraphicsDeviceManager(this);
        _graphics.PreferredBackBufferWidth = 1280;
        _graphics.PreferredBackBufferHeight = 720;
        IsMouseVisible = true;
        var root = RepoRoot();
        _mapPath = Path.Combine(root, "data", "maps", "test_city.json");
        _playerHalfM = ConfigLoader.LoadMatch(Path.Combine(root, "data", "config.json")).PlayerHalfM;
        Window.Title = "map inspector";
    }

    protected override void LoadContent()
    {
        _draw = new PrimitivesRenderer(GraphicsDevice);
        LoadMap();
    }

    protected override void Update(GameTime gameTime)
    {
        var mouse = Mouse.GetState();
        var keys = Keyboard.GetState();
        if (keys.IsKeyDown(Keys.Escape))
            Exit();
        if (Pressed(keys, Keys.S))
            Save();
        if (Pressed(keys, Keys.L))
            LoadMap();
        if (Pressed(keys, Keys.OemPlus) || Pressed(keys, Keys.Add))
            _cellSize = MathF.Max(1f, _cellSize + 1f);
        if (Pressed(keys, Keys.OemMinus) || Pressed(keys, Keys.Subtract))
            _cellSize = MathF.Max(1f, _cellSize - 1f);

        var left = mouse.LeftButton == ButtonState.Pressed && _mouse.LeftButton == ButtonState.Released;
        var right = mouse.RightButton == ButtonState.Pressed && _mouse.RightButton == ButtonState.Released;
        if (left || right)
        {
            var world = _camera.ScreenToWorld(new XnaVec2(mouse.X, mouse.Y), GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
            if (right)
                ToggleCell(CellOf(world));
            else
                LeftClick(world);
        }

        _mouse = mouse;
        _keys = keys;
        FrameCamera();
        Window.Title = $"map inspector | cell {_cellSize:0} m | {_status} | LMB edge: door/window/gap, LMB outside: spawn, RMB cell, +/- size, S save, L load";
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        if (_draw is null)
            return;
        GraphicsDevice.Clear(new Color(24, 22, 28));
        var view = _camera.View(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
        _draw.Begin(view);
        DrawGrid();
        foreach (var (x, y) in _cells)
            _draw.DrawAabb(CellBox(x, y), new Color(92, 74, 58));
        try
        {
            foreach (var wall in Draft().Build(_playerHalfM).Colliders)
                _draw.DrawAabb(wall.Bounds, new Color(150, 142, 132));
        }
        catch (Exception ex)
        {
            _status = ex.Message;
        }

        foreach (var (key, kind) in _openings)
            _draw.DrawAabb(OpeningMark(key), kind == "door" ? Color.DarkGreen : kind == "window" ? Color.SteelBlue : Color.Goldenrod);
        _draw.DrawAabb(Aabb.FromCenter(_spawn, new Vector2(_playerHalfM, _playerHalfM)), new Color(196, 122, 58));
        _draw.End();
        base.Draw(gameTime);
    }

    private void LeftClick(Vector2 world)
    {
        try
        {
            var footprint = MapFile.FootprintFromCells(_cells);
            if (NearestEdge(footprint, world, out var edge) && DistanceToEdge(edge, world) < _cellSize * 0.3f)
            {
                Cycle(edge);
                return;
            }
        }
        catch (Exception ex)
        {
            _status = ex.Message;
        }

        var cell = CellOf(world);
        if (_cells.Contains(cell))
            return;
        _spawn = new Vector2((cell.X + 0.5f) * _cellSize, (cell.Y + 0.5f) * _cellSize);
        _status = "spawn";
    }

    private void ToggleCell((int X, int Y) cell)
    {
        var next = _cells.ToHashSet();
        if (!next.Add(cell))
            next.Remove(cell);
        try
        {
            MapFile.FootprintFromCells(next);
            _cells.Clear();
            foreach (var item in next)
                _cells.Add(item);
            _status = "cell";
        }
        catch (Exception ex)
        {
            _status = ex.Message;
        }
    }

    private void Cycle((int X, int Y, string Along) edge)
    {
        if (!_openings.TryGetValue(edge, out var kind))
            _openings[edge] = "door";
        else if (kind == "door")
            _openings[edge] = "window";
        else if (kind == "window")
            _openings[edge] = "gap";
        else
            _openings.Remove(edge);
        _status = _openings.TryGetValue(edge, out var now) ? now : "wall";
    }

    private void Save()
    {
        try
        {
            var file = Draft();
            file.Build(_playerHalfM);
            file.Write(_mapPath);
            _status = "saved";
        }
        catch (Exception ex)
        {
            _status = ex.Message;
        }
    }

    private void LoadMap()
    {
        var file = MapFile.Read(_mapPath);
        _cellSize = file.CellSizeM;
        _spawn = file.Spawn;
        _cells.Clear();
        _openings.Clear();
        if (file.Houses.Count == 0)
        {
            _status = "empty";
            return;
        }

        var house = file.Houses[0];
        var grid = house.Footprint
            .Select(point => new GridPoint
            {
                X = (int)MathF.Round(point.X / _cellSize),
                Y = (int)MathF.Round(point.Y / _cellSize),
            })
            .ToList();
        var minX = grid.Min(point => point.X);
        var maxX = grid.Max(point => point.X);
        var minY = grid.Min(point => point.Y);
        var maxY = grid.Max(point => point.Y);
        for (var x = minX; x < maxX; x++)
        {
            for (var y = minY; y < maxY; y++)
            {
                if (Inside(grid, x + 0.5f, y + 0.5f))
                    _cells.Add((x, y));
            }
        }

        foreach (var opening in house.Openings)
            _openings[(opening.X, opening.Y, opening.Along)] = opening.Kind;
        _status = "loaded";
    }

    private MapFile Draft()
    {
        var houses = new List<HouseFile>();
        if (_cells.Count > 0)
        {
            var footprint = MapFile.FootprintFromCells(_cells);
            var openings = new List<Opening>();
            foreach (var (key, kind) in _openings)
            {
                if (OnContour(footprint, key))
                    openings.Add(new Opening { X = key.X, Y = key.Y, Along = key.Along, Kind = kind });
            }

            houses.Add(new HouseFile
            {
                Footprint = footprint.Select(point => new Vector2(point.X * _cellSize, point.Y * _cellSize)).ToList(),
                Openings = openings,
            });
        }

        return new MapFile { CellSizeM = _cellSize, Spawn = _spawn, Houses = houses };
    }

    private void FrameCamera()
    {
        var min = _spawn;
        var max = _spawn;
        foreach (var (x, y) in _cells)
        {
            min = Vector2.Min(min, new Vector2(x * _cellSize, y * _cellSize));
            max = Vector2.Max(max, new Vector2((x + 1) * _cellSize, (y + 1) * _cellSize));
        }

        _camera.LookAt((min + max) * 0.5f);
        _camera.ViewSpanM = MathF.Max(MathF.Max(max.X - min.X, max.Y - min.Y) + 8f, 16f);
    }

    private void DrawGrid()
    {
        var minX = 0;
        var minY = -2;
        var maxX = 4;
        var maxY = 3;
        foreach (var (x, y) in _cells)
        {
            minX = global::System.Math.Min(minX, x - 1);
            minY = global::System.Math.Min(minY, y - 1);
            maxX = global::System.Math.Max(maxX, x + 2);
            maxY = global::System.Math.Max(maxY, y + 2);
        }

        for (var x = minX; x <= maxX; x++)
            _draw!.DrawAabb(new Aabb(new Vector2(x * _cellSize, minY * _cellSize), new Vector2(x * _cellSize + 0.04f, maxY * _cellSize)), new Color(48, 46, 54));
        for (var y = minY; y <= maxY; y++)
            _draw!.DrawAabb(new Aabb(new Vector2(minX * _cellSize, y * _cellSize), new Vector2(maxX * _cellSize, y * _cellSize + 0.04f)), new Color(48, 46, 54));
    }

    private Aabb CellBox(int x, int y) =>
        new(new Vector2(x * _cellSize, y * _cellSize), new Vector2((x + 1) * _cellSize, (y + 1) * _cellSize));

    private Aabb OpeningMark((int X, int Y, string Along) edge)
    {
        var wall = MapFile.ToAabb(edge.X, edge.Y, edge.Along, _cellSize);
        var center = (wall.Min + wall.Max) * 0.5f;
        var half = edge.Along == "x" ? new Vector2(_cellSize * 0.25f, 0.25f) : new Vector2(0.25f, _cellSize * 0.25f);
        return Aabb.FromCenter(center, half);
    }

    private (int X, int Y) CellOf(Vector2 world) =>
        ((int)MathF.Floor(world.X / _cellSize), (int)MathF.Floor(world.Y / _cellSize));

    private bool NearestEdge(List<GridPoint> footprint, Vector2 world, out (int X, int Y, string Along) edge)
    {
        edge = default;
        var best = float.MaxValue;
        var found = false;
        for (var i = 0; i < footprint.Count; i++)
        {
            var key = EdgeKey(footprint[i], footprint[(i + 1) % footprint.Count]);
            var distance = DistanceToEdge(key, world);
            if (distance >= best)
                continue;
            best = distance;
            edge = key;
            found = true;
        }

        return found;
    }

    private float DistanceToEdge((int X, int Y, string Along) edge, Vector2 world)
    {
        var wall = MapFile.ToAabb(edge.X, edge.Y, edge.Along, _cellSize);
        var a = edge.Along == "x"
            ? new Vector2(wall.Min.X, (wall.Min.Y + wall.Max.Y) * 0.5f)
            : new Vector2((wall.Min.X + wall.Max.X) * 0.5f, wall.Min.Y);
        var b = edge.Along == "x"
            ? new Vector2(wall.Max.X, a.Y)
            : new Vector2(a.X, wall.Max.Y);
        var ab = b - a;
        var t = global::System.Math.Clamp(Vector2.Dot(world - a, ab) / ab.LengthSquared(), 0f, 1f);
        return Vector2.Distance(world, a + ab * t);
    }

    private bool Pressed(KeyboardState keys, Keys key) => keys.IsKeyDown(key) && _keys.IsKeyUp(key);

    private static (int X, int Y, string Along) EdgeKey(GridPoint a, GridPoint b)
    {
        if (b.X != a.X)
            return (global::System.Math.Min(a.X, b.X), a.Y, "x");
        return (a.X, global::System.Math.Min(a.Y, b.Y), "y");
    }

    private static bool OnContour(List<GridPoint> footprint, (int X, int Y, string Along) edge)
    {
        for (var i = 0; i < footprint.Count; i++)
        {
            if (EdgeKey(footprint[i], footprint[(i + 1) % footprint.Count]) == edge)
                return true;
        }

        return false;
    }

    private static bool Inside(List<GridPoint> footprint, float x, float y)
    {
        var inside = false;
        for (int i = 0, j = footprint.Count - 1; i < footprint.Count; j = i++)
        {
            var a = footprint[i];
            var b = footprint[j];
            if ((a.Y > y) != (b.Y > y) && x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }

        return inside;
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DuskOfEmpire.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new FileNotFoundException("DuskOfEmpire.sln");
    }
}
