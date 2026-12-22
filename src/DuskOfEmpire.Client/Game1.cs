using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Map;
using DuskOfEmpire.Core.Math;
using DuskOfEmpire.Core.Sim;
using DuskOfEmpire.Debug;
using DuskOfEmpire.Gameplay;
using DuskOfEmpire.Net;
using DuskOfEmpire.Perception;
using DuskOfEmpire.Rendering;

namespace DuskOfEmpire.Client;

public sealed class Game1 : Game
{
    // shortcut: drop leftover time above 5 steps per frame until hitch budget is measured
    private const int MaxStepsPerFrame = 5;

    private bool _lampOn = true;
    private KeyboardState _lampKeys;

    private static readonly string Version =
        typeof(Game1).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "0.1.0";

    private readonly GraphicsDeviceManager _graphics;
    private readonly List<Aabb> _shade = new();
    private readonly string _dataRoot;
    private readonly KeyboardInputSource _input = new();
    private readonly Camera2D _camera = new();

    private JsonMapLoader? _maps;
    private ClientWorld? _client;
    private IClientPrefs? _prefs;
    private CubeRenderer? _renderer;
    private DebugOverlay? _overlay;
    private ClientMemory? _memory;
    private float _accumulator;
    private bool _reloadPrefs;

    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this);
        _graphics.PreferredBackBufferWidth = 1920;
        _graphics.PreferredBackBufferHeight = 1080;
        Content.RootDirectory = "Effects";
        IsMouseVisible = true;
        IsFixedTimeStep = false;
        Window.Title = "duskOfEmpire";
        _dataRoot = Path.Combine(AppContext.BaseDirectory, "data");
    }

    protected override void Initialize()
    {
        _graphics.PreferredBackBufferWidth = 1920;
        _graphics.PreferredBackBufferHeight = 1080;
        _graphics.ApplyChanges();
        base.Initialize();
    }

    protected override void LoadContent()
    {
        var match = new MatchConfig(ConfigLoader.LoadMatch(Path.Combine(_dataRoot, "config.json")));
        _prefs = ConfigLoader.LoadClient(Path.Combine(_dataRoot, "client.json"));
        _maps = new JsonMapLoader();
        var map = _maps.Load(Path.Combine(_dataRoot, "maps", "test_city.json"), match.PlayerHalfM);
        _client = new ClientWorld(match, map);
        _renderer = new CubeRenderer(GraphicsDevice, _camera);
        _renderer.Resize(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
        _renderer.BindEffects(Content.Load<Effect>("memory"), Content.Load<Effect>("light"));
        _memory = new ClientMemory();
        _overlay = new DebugOverlay(this);
        LanSocketCheck.Run();
        Window.ClientSizeChanged += (_, _) =>
            _renderer?.Resize(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
    }

    protected override void Update(GameTime gameTime)
    {
        var keys = Keyboard.GetState();
        if (keys.IsKeyDown(Keys.Escape))
            Exit();
        if (keys.IsKeyDown(Keys.F) && !_lampKeys.IsKeyDown(Keys.F))
            _lampOn = !_lampOn;
        _lampKeys = keys;
        if (_client is null || _prefs is null || _renderer is null)
            return;

        if (_reloadPrefs)
        {
            _reloadPrefs = false;
            _prefs = ConfigLoader.LoadClient(Path.Combine(_dataRoot, "client.json"));
        }

        var pose = _client.Host.PlayerPose;
        _camera.LookAt(pose.Position);
        var mouse = Mouse.GetState();
        var aim = _camera.ScreenToWorld(new Vector2(mouse.X, mouse.Y), GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
        _input.Sample(aim, _prefs);
        _client.Host.Input = _input.Current;
        _client.Host.BeginFrame();

        _accumulator += (float)gameTime.ElapsedGameTime.TotalSeconds;
        var fixedDt = 1f / _client.Host.TickRate;
        var steps = 0;
        while (_accumulator >= fixedDt && steps < MaxStepsPerFrame)
        {
            _client.Host.Step(fixedDt);
            _accumulator -= fixedDt;
            steps++;
        }

        if (steps == MaxStepsPerFrame)
            _accumulator = 0f;
        if (steps > 0)
            _input.Spent();

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        if (_client is null || _prefs is null || _renderer is null || _overlay is null || _maps is null || _memory is null)
        {
            GraphicsDevice.Clear(Color.Black);
            base.Draw(gameTime);
            return;
        }

        var pose = _client.Host.PlayerPose;
        var arms = _client.Host.PlayerArms;
        var vital = _client.Host.PlayerVital;
        _camera.LookAt(pose.Position);
        FillShade();
        _memory.Advance(
            (float)gameTime.ElapsedGameTime.TotalSeconds,
            pose.Position,
            pose.FacingRadians,
            _client.Host.Match,
            _client.Host.Colliders,
            _maps.File.Views,
            _maps.File.CellSizeM,
            _shade,
            _client.Host.Bodies,
            arms.ShowShot,
            arms.ShotFrom,
            arms.ShotTo,
            _lampOn);
        _renderer.Render(new RenderContext
        {
            PlayerPosition = pose.Position,
            PlayerFacingRadians = pose.FacingRadians,
            PlayerAimRadians = pose.AimRadians,
            PlayerHalfM = _client.Host.Match.PlayerHalfM,
            RoofHideRadiusM = _client.Host.Match.RoofHideRadiusM,
            PeekRadiusM = _client.Host.Match.PeekRadiusM,
            NearSightM = _client.Host.Match.NearSightM,
            StanceRangeM = _client.Host.Match.StanceRangeM,
            StanceHalfAngleDeg = _client.Host.Match.StanceHalfAngleDeg,
            LampOn = _lampOn,
            ShowShot = arms.ShowShot,
            ShotFrom = arms.ShotFrom,
            ShotTo = arms.ShotTo,
            ShowKick = arms.ShowKick,
            KickTo = arms.KickTo,
            Colliders = _client.Host.Colliders,
            Houses = _maps.File.Views,
            Memory = _memory,
            MapCellM = _maps.File.CellSizeM,
            Bodies = _client.Host.Bodies,
            PlayerPresent = !vital.Gone,
            MoveSpeedMps = _client.Host.Match.MoveSpeedMps,
            Weapon = arms.Weapon,
            PlayerTravel = arms.Travel,
            ShotFlying = arms.ShotFlying,
            Cabinet = _client.Host.Cabinet,
            CabinetHalf = _client.Host.CabinetHalf,
            PlayerFlashing = arms.Flashing,
            PlayerFlashTime = arms.FlashTime,
            PlayerKicking = arms.KickPlaying,
            PlayerKickTime = arms.KickTime,
            PlayerDown = vital.Down,
            PlayerRise = vital.Rise,
            Allies = System.Array.Empty<System.Numerics.Vector2>(),
            Blocks = _shade,
        });
        _overlay.Draw(
            gameTime,
            _client.Host.TickIndex,
            Version,
            _prefs,
            _client.Host.Match,
            _client.Host.Match.Snapshot.Memory,
            arms.Weapon == 0 ? "primary" : "secondary",
            vital.Health,
            () => _reloadPrefs = true,
            () => _memory.PlacePhantom(),
            kind => _client.Host.Place(kind));
        base.Draw(gameTime);
    }

    private void FillShade()
    {
        _shade.Clear();
        foreach (var collider in _client!.Host.Colliders)
            _shade.Add(collider.Bounds);
        var half = _client.Host.CabinetHalf;
        var player = _client.Host.PlayerPose.Position;
        if (half.X > 0f
            && !HouseView.RoofCovers(_maps!.File.Views, _client.Host.Cabinet, player, _client.Host.Match.RoofHideRadiusM))
            _shade.Add(Aabb.FromCenter(_client.Host.Cabinet, half));
        foreach (var body in _client.Host.Bodies)
        {
            if (_memory!.StageAt(body.Position) == MemoryRules.Unseen)
                continue;
            var bodyHalf = NpcRules.Half(body.Kind);
            _shade.Add(Aabb.FromCenter(body.Position, new System.Numerics.Vector2(bodyHalf, bodyHalf)));
        }
    }

    protected override void UnloadContent()
    {
        _client?.Host.Dispose();
        _renderer?.Dispose();
        base.UnloadContent();
    }
}
