using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Ecs;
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
    // shortcut: cap catch-up at 5 steps per frame until hitch budget is measured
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
    private GameHud? _hud;
    private ClientAudio? _audio;
    private DebugOverlay? _overlay;
    private ClientMemory? _memory;
    private bool _debugOn;
    private float _heardNoiseM;
    private System.Numerics.Vector2 _heardNoiseAt;
    private float _heardNoiseHeading;
    private bool _heardNoiseDirected;
    private float _heardHold;
    private readonly int _measureFrames;
    private int _drawnFrames;
    private double _frameMsPeak;
    private double _frameMsSum;
    private double _stepMsPeak;
    private int _peakBodies;
    private const int MeasureWarmup = 30;
    private readonly List<NpcView> _drawBodies = new();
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
        _measureFrames = int.TryParse(Environment.GetEnvironmentVariable("DOE_MEASURE_FRAMES"), out var frames) ? frames : 0;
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
        _hud = new GameHud(GraphicsDevice);
        _audio = new ClientAudio(AppContext.BaseDirectory);
        _audio.SetVolume(_prefs.Volume);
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
        if (keys.IsKeyDown(Keys.F3) && !_lampKeys.IsKeyDown(Keys.F3))
            _debugOn = !_debugOn;
        if (_client is not null
            && _memory is not null
            && (_client.Host.PlayerVital.Gone || _client.Host.AttemptWon)
            && keys.IsKeyDown(Keys.R)
            && !_lampKeys.IsKeyDown(Keys.R))
        {
            _client.Host.Restart();
            _memory.Reset();
            _accumulator = 0f;
            _heardNoiseM = 0f;
            _heardHold = 0f;
        }

        _lampKeys = keys;
        if (_client is null || _prefs is null || _renderer is null)
            return;

        if (_reloadPrefs)
        {
            _reloadPrefs = false;
            _prefs = ConfigLoader.LoadClient(Path.Combine(_dataRoot, "client.json"));
            _audio?.SetVolume(_prefs.Volume);
        }

        var pose = BlendPose(_client.Host.PreviousPlayerPose, _client.Host.PlayerPose, Alpha());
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
            var stepWatch = System.Diagnostics.Stopwatch.StartNew();
            _client.Host.Step(fixedDt);
            stepWatch.Stop();
            if (stepWatch.Elapsed.TotalMilliseconds > _stepMsPeak)
                _stepMsPeak = stepWatch.Elapsed.TotalMilliseconds;
            _audio?.Play(_client.Host.Cues, fixedDt);
            NoteNoise();
            _accumulator -= fixedDt;
            steps++;
        }

        if (steps == MaxStepsPerFrame && _accumulator >= fixedDt)
            _accumulator %= fixedDt;
        if (steps > 0)
            _input.Spent();

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        if (_client is null || _prefs is null || _renderer is null || _overlay is null || _maps is null || _memory is null || _hud is null)
        {
            GraphicsDevice.Clear(Color.Black);
            base.Draw(gameTime);
            return;
        }

        var alpha = Alpha();
        var pose = BlendPose(_client.Host.PreviousPlayerPose, _client.Host.PlayerPose, alpha);
        BlendBodies(alpha);
        var arms = _client.Host.PlayerArms;
        var vital = _client.Host.PlayerVital;
        _camera.LookAt(pose.Position);
        FillShade(pose.Position);
        _memory.Advance(
            (float)gameTime.ElapsedGameTime.TotalSeconds,
            pose.Position,
            pose.FacingRadians,
            _client.Host.Match,
            _client.Host.Colliders,
            _maps.File.Views,
            _maps.File.CellSizeM,
            _shade,
            _drawBodies,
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
            Bodies = _drawBodies,
            PlayerPresent = !vital.Gone,
            MoveSpeedMps = _client.Host.Match.MoveSpeedMps,
            Weapon = arms.Weapon,
            PlayerTravel = arms.Travel,
            PlayerMoveRadians = arms.Travel > 0.0001f ? arms.MoveRadians : pose.FacingRadians,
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
            Capture0 = _client.Host.NodeCenter(0),
            Capture1 = _client.Host.NodeCenter(1),
            Capture2 = _client.Host.NodeCenter(2),
            CaptureRadiusM = _client.Host.CaptureRadiusM,
            NodesCaptured = _client.Host.NodesCaptured,
        });
        var horde = _client.Host.Match.Snapshot.Horde;
        var need = _client.Host.ActiveNode == 2 && horde.Node3CaptureSec > 0f ? horde.Node3CaptureSec : horde.CaptureSec;
        _hud.Draw(
            vital.Health,
            NpcRules.PlayerHealth,
            _heardNoiseM,
            hordeShotCap(),
            pose.Position,
            _heardNoiseAt,
            _heardNoiseHeading,
            _heardNoiseDirected,
            _client.Host.CaptureProgress,
            need,
            _client.Host.NodesCaptured,
            _client.Host.WavesLaunched,
            _client.Host.AttemptWon,
            vital.Gone);
        if (_debugOn)
        {
            _overlay.Draw(
                gameTime,
                _client.Host.TickIndex,
                Version,
                _prefs,
                _client.Host.Match,
                _client.Host.Match.Snapshot.Memory,
                arms.Weapon == 0 ? "primary" : "secondary",
                vital.Health,
                _client.Host.LastNoiseRadiusM,
                _client.Host.WavesLaunched,
                _client.Host.CaptureProgress,
                () => _reloadPrefs = true,
                () => _memory.PlacePhantom(),
                kind => _client.Host.Place(kind));
        }

        NoteFrame(gameTime);
        base.Draw(gameTime);
    }

    private float hordeShotCap()
    {
        var shot = _client!.Host.Match.Snapshot.Noise.ShotRadiusM;
        return shot > 0.1f ? shot : 1f;
    }

    private void NoteNoise()
    {
        if (_client is null)
            return;
        if (_client.Host.LastNoiseRadiusM > 0.01f)
        {
            _heardNoiseM = _client.Host.HeardNoiseRadiusM;
            _heardNoiseAt = _client.Host.HeardNoiseAt;
            _heardNoiseHeading = _client.Host.HeardNoiseHeading;
            _heardNoiseDirected = _client.Host.HeardNoiseDirected;
            _heardHold = 0.45f;
            return;
        }

        if (_heardHold > 0f)
            _heardHold -= 1f / _client.Host.TickRate;
        if (_heardHold <= 0f)
            _heardNoiseM = 0f;
    }

    private void NoteFrame(GameTime gameTime)
    {
        var bodies = _client!.Host.Bodies.Count;
        if (bodies > _peakBodies)
            _peakBodies = bodies;
        if (_measureFrames <= 0)
            return;
        _drawnFrames++;
        if (_drawnFrames <= MeasureWarmup)
            return;
        var frameMs = gameTime.ElapsedGameTime.TotalMilliseconds;
        _frameMsSum += frameMs;
        if (frameMs > _frameMsPeak)
            _frameMsPeak = frameMs;
        if (_drawnFrames < _measureFrames)
            return;
        var counted = _drawnFrames - MeasureWarmup;
        var path = Path.Combine(AppContext.BaseDirectory, "measure.txt");
        File.WriteAllText(
            path,
            $"frames {_drawnFrames}{Environment.NewLine}warmup {MeasureWarmup}{Environment.NewLine}frameMsPeak {_frameMsPeak:0.00}{Environment.NewLine}frameMsAvg {(counted > 0 ? _frameMsSum / counted : 0):0.00}{Environment.NewLine}stepMsPeak {_stepMsPeak:0.00}{Environment.NewLine}peakBodies {_peakBodies}{Environment.NewLine}viewport {GraphicsDevice.Viewport.Width}x{GraphicsDevice.Viewport.Height}{Environment.NewLine}");
        Exit();
    }

    private void FillShade(System.Numerics.Vector2 player)
    {
        _shade.Clear();
        foreach (var collider in _client!.Host.Colliders)
            _shade.Add(collider.Bounds);
        var half = _client.Host.CabinetHalf;
        if (half.X > 0f
            && !HouseView.RoofCovers(_maps!.File.Views, _client.Host.Cabinet, player, _client.Host.Match.RoofHideRadiusM))
            _shade.Add(Aabb.FromCenter(_client.Host.Cabinet, half));
        foreach (var body in _drawBodies)
        {
            if (_memory!.StageAt(body.Position) != MemoryRules.Clear)
                continue;
            var bodyHalf = NpcRules.Half(body.Kind);
            _shade.Add(Aabb.FromCenter(body.Position, new System.Numerics.Vector2(bodyHalf, bodyHalf)));
        }
    }

    private float Alpha()
    {
        var dt = 1f / _client!.Host.TickRate;
        if (dt <= 0f)
            return 1f;
        var alpha = _accumulator / dt;
        if (alpha < 0f)
            return 0f;
        return alpha > 1f ? 1f : alpha;
    }

    private static Pose BlendPose(Pose from, Pose to, float alpha) => new()
    {
        Position = System.Numerics.Vector2.Lerp(from.Position, to.Position, alpha),
        FacingRadians = LerpAngle(from.FacingRadians, to.FacingRadians, alpha),
        AimRadians = LerpAngle(from.AimRadians, to.AimRadians, alpha),
    };

    private void BlendBodies(float alpha)
    {
        _drawBodies.Clear();
        var previous = _client!.Host.PreviousBodies;
        var current = _client.Host.Bodies;
        if (previous.Count != current.Count)
        {
            for (var i = 0; i < current.Count; i++)
                _drawBodies.Add(current[i]);
            return;
        }

        for (var i = 0; i < current.Count; i++)
        {
            var from = previous[i];
            var to = current[i];
            if (from.Kind != to.Kind)
            {
                _drawBodies.Add(to);
                continue;
            }

            _drawBodies.Add(to with
            {
                Position = System.Numerics.Vector2.Lerp(from.Position, to.Position, alpha),
                FacingRadians = LerpAngle(from.FacingRadians, to.FacingRadians, alpha),
                Travel = from.Travel + (to.Travel - from.Travel) * alpha,
                TracerAt = System.Numerics.Vector2.Lerp(from.TracerAt, to.TracerAt, alpha),
            });
        }
    }

    private static float LerpAngle(float from, float to, float alpha)
    {
        var turn = MathF.PI * 2f;
        var delta = (to - from) % turn;
        if (delta > MathF.PI)
            delta -= turn;
        if (delta < -MathF.PI)
            delta += turn;
        return from + delta * alpha;
    }

    protected override void UnloadContent()
    {
        _client?.Host.Dispose();
        _renderer?.Dispose();
        _hud?.Dispose();
        _audio?.Dispose();
        base.UnloadContent();
    }
}
