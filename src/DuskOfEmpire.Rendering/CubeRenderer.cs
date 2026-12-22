using System.Collections.Generic;
using Microsoft.Xna.Framework;
using SimVec2 = System.Numerics.Vector2;
using Microsoft.Xna.Framework.Graphics;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Map;
using DuskOfEmpire.Core.Math;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Rendering;

public sealed class CubeRenderer : IRenderSystem, IDisposable
{
    private static readonly Color Background = new(24, 22, 28);
    private const int MaxRim = 192;

    static CubeRenderer()
    {
        var blocks = new[] { new Aabb(new SimVec2(1.5f, -0.4f), new SimVec2(2.2f, 0.4f)) };
        var rim = new SimVec2[MaxRim];
        var n = FillRim(SimVec2.Zero, 0f, 0.5f, 5f, blocks, rim);
        var hit = false;
        var gap = false;
        for (var i = 0; i < n; i++)
        {
            if (rim[i].X > 1.45f && rim[i].X < 1.55f && MathF.Abs(rim[i].Y) < 0.35f)
                hit = true;
        }

        var door = new[]
        {
            new Aabb(new SimVec2(2f, 0.35f), new SimVec2(2.2f, 2f)),
            new Aabb(new SimVec2(2f, -2f), new SimVec2(2.2f, -0.35f)),
        };
        n = FillRim(SimVec2.Zero, 0f, 0.4f, 5f, door, rim);
        for (var i = 0; i < n; i++)
        {
            if (MathF.Abs(rim[i].Y) < 0.05f && rim[i].X > 4.5f)
                gap = true;
        }

        if (!hit)
            throw new InvalidOperationException("the lantern crossed the cabinet silhouette");
        if (!gap)
            throw new InvalidOperationException("the doorway pinched the lantern");
        if (Fall(true, 0f, 5f) <= Fall(true, 5f, 5f) || Fall(true, 5f, 5f) != 0f)
            throw new InvalidOperationException("the lantern did not fade to the rim");
        if (Fall(true, 2f, 5f) <= Fall(false, 2f, 5f))
            throw new InvalidOperationException("the lamp edge was harder than the lantern");
        if (StrongLight.R <= WeakLight.R || StrongLight.G <= WeakLight.G)
            throw new InvalidOperationException("the lantern was not the strongest light");
        if (StrongLight.R < 64)
            throw new InvalidOperationException("the lantern left the cone dark");
        if (ArtLibrary.GroundPeak + StrongLight.R > 255)
            throw new InvalidOperationException("the cone flattened the floor paint");
        var inside = Darken(new Color(180, 140, 90), 0);
        var outside = Darken(new Color(180, 140, 90), 2);
        if (inside.R != 180 || inside.G != 140 || outside.R >= inside.R || outside.B >= inside.B)
            throw new InvalidOperationException("the street outside the cone lost its paint");
        var body = BodyColor(new Color(180, 140, 90), 2);
        if (body.R >= outside.R || body.G >= outside.G)
            throw new InvalidOperationException("the body outside the cone was not darker than the floor");
        var unseen = GroundTint(new Color(180, 140, 90), MemoryRules.Unseen);
        var other = GroundTint(new Color(120, 90, 50), MemoryRules.Unseen);
        if (unseen.R < 70 || unseen.R == other.R)
            throw new InvalidOperationException("an unseen cell replaced the paint with a black rectangle");
        if (GroundTint(new Color(180, 140, 90), 1).R <= GroundTint(new Color(180, 140, 90), 3).R)
            throw new InvalidOperationException("seen ground did not darken by stage");
    }

    private static readonly Color StrongLight = new(96, 64, 24);
    private static readonly Color WeakLight = new(36, 26, 16);

    private readonly GraphicsDevice _device;
    private readonly PrimitivesRenderer _primitives;
    private readonly ArtLibrary _art;
    private readonly FigureDrawer _figures;
    private readonly Camera2D _camera;
    private readonly ViewTargets _targets;
    private readonly BasicEffect _fill;
    private readonly List<Aabb> _occluders = new();
    private readonly SimVec2[] _rim = new SimVec2[MaxRim];
    private readonly VertexPositionColor[] _fan = new VertexPositionColor[MaxRim + 1];
    private readonly short[] _fanIndex = FanIndices(MaxRim - 1);
    private static readonly float[] Angles = new float[MaxRim];
    private readonly short[] _quad = [0, 1, 2, 0, 2, 3];
    private readonly List<VertexPositionColorTexture> _tiles = new();
    private readonly List<short> _tileIndex = new();
    private Texture2D? _tileTex;
    private Effect? _memory;
    private Effect? _light;
    private int _pass;

    public CubeRenderer(GraphicsDevice device, Camera2D camera)
    {
        _device = device;
        _camera = camera;
        _primitives = new PrimitivesRenderer(device);
        _art = new ArtLibrary(device);
        _figures = new FigureDrawer(device, _art);
        _targets = new ViewTargets();
        _fill = new BasicEffect(device)
        {
            VertexColorEnabled = true,
            LightingEnabled = false,
            TextureEnabled = false,
        };
    }

    public ViewTargets Targets => _targets;

    public Aabb TableBlock
    {
        get
        {
            var tex = _art.Open("table/body/0.png");
            if (tex == null)
                return default;
            var half = new SimVec2(tex.Width, tex.Height) / ArtLibrary.PixelsPerMeter * 0.5f;
            return Aabb.FromCenter(Shade.TableAt, half);
        }
    }

    public void BindEffects(Effect memory, Effect light)
    {
        _memory = memory ?? throw new ArgumentNullException(nameof(memory));
        _light = light ?? throw new ArgumentNullException(nameof(light));
        if (_memory.Techniques["Body"] is null || _memory.Techniques["Sprite"] is null || _light.CurrentTechnique is null)
            throw new InvalidOperationException("effect stub has no technique");
        _figures.Bind(_memory);
    }

    public void Resize(int width, int height) => _targets.Resize(_device, width, height);

    public void Render(in RenderContext ctx)
    {
        if (_targets.Scene is null || _targets.MemoryMask is null || _targets.MemoryView is null || _targets.Light is null)
            throw new InvalidOperationException("render targets are missing");
        if (_memory is null || _light is null)
            throw new InvalidOperationException("effect stubs are missing");

        if (ctx.Memory is null)
            throw new InvalidOperationException("client memory is missing");

        var view = _camera.View(_device.Viewport.Width, _device.Viewport.Height);
        ClearTarget(_targets.MemoryMask);
        ClearTarget(_targets.Light);
        _device.SetRenderTarget(_targets.MemoryView);
        _device.Clear(Background);
        _pass = 0;
        DrawStreet(ctx);
        DrawQuarter(ctx, false);
        DrawSeams(ctx);
        FlushTiles();
        _pass = 1;
        DrawQuarter(ctx, false);
        DrawSeams(ctx);
        FlushTiles();
        _device.SetRenderTarget(_targets.Scene);
        _device.Clear(Color.Transparent);
        _pass = 2;
        DrawQuarter(ctx, false);
        DrawSeams(ctx);
        FlushTiles();
        _device.SetRenderTarget(_targets.MemoryView);
        BlurBodies();
        _primitives.Begin(view);
        DrawCaptures(ctx);
        DrawMarks(ctx);
        DrawAllies(ctx);
        _primitives.End();

        ClearTarget(_targets.Light);
        _device.SetRenderTarget(_targets.Light);
        _device.Clear(Color.Transparent);
        DrawLights(ctx);

        _device.SetRenderTarget(null);
        _primitives.DrawFullscreen(_targets.MemoryView);
        _primitives.DrawFullscreen(_targets.Light, blend: BlendState.Additive);
        _primitives.Begin(view, BlendState.Additive);
        DrawTracers(ctx);
        _primitives.End();
        DrawContactShadows(ctx);
        _figures.Draw(ctx, _camera);
        DrawMinimap(ctx);
    }

    private void DrawCaptures(in RenderContext ctx)
    {
        if (ctx.CaptureRadiusM <= 0f)
            return;
        DrawPad(ctx.Capture0, ctx.CaptureRadiusM, ctx.NodesCaptured > 0);
        DrawPad(ctx.Capture1, ctx.CaptureRadiusM, ctx.NodesCaptured > 1);
        DrawPad(ctx.Capture2, ctx.CaptureRadiusM, ctx.NodesCaptured > 2);
    }

    private void DrawPad(SimVec2 center, float radius, bool captured)
    {
        var half = new SimVec2(radius, radius);
        var color = captured ? new Color(72, 112, 78) : new Color(168, 132, 64);
        _primitives.DrawAabb(Aabb.FromCenter(center, half), color);
    }

    private void DrawMarks(in RenderContext ctx)
    {
        if (!ctx.PlayerPresent)
            return;
        if (ctx.ShowShot)
            _primitives.DrawLine(ctx.ShotFrom, ctx.ShotTo, 0.08f, new Color(255, 236, 160));
        if (ctx.ShowKick)
            _primitives.DrawLine(ctx.PlayerPosition, ctx.KickTo, 0.1f, new Color(140, 180, 220));
        var aim = new SimVec2(MathF.Cos(ctx.PlayerAimRadians), MathF.Sin(ctx.PlayerAimRadians));
        _primitives.DrawLine(ctx.PlayerPosition, ctx.PlayerPosition + aim * 1.5f, 0.04f, new Color(220, 200, 140));
    }

    private void DrawMinimap(in RenderContext ctx)
    {
        var marks = ctx.Memory.Visited;
        if (marks.Count == 0 || ctx.MapCellM <= 0f)
            return;
        var playerX = (int)MathF.Floor(ctx.PlayerPosition.X / ctx.MapCellM);
        var playerY = (int)MathF.Floor(ctx.PlayerPosition.Y / ctx.MapCellM);
        var paperMin = new SimVec2(16f, _device.Viewport.Height - 132f);
        var paperMax = paperMin + new SimVec2(116f, 116f);
        var memory = ctx.Memory;
        var mapCell = ctx.MapCellM;
        _primitives.Begin(Matrix.Identity);
        _primitives.DrawAabb(new Aabb(paperMin, paperMax), new Color(186, 168, 132));
        foreach (var house in ctx.Houses)
        {
            VisitCells(house, cell =>
            {
                var center = (cell.Min + cell.Max) * 0.5f;
                if (memory.StageAt(center) == MemoryRules.Unseen)
                    return;
                PlotMark(paperMin, paperMax, playerX, playerY, (int)MathF.Floor(center.X / mapCell), (int)MathF.Floor(center.Y / mapCell));
            });
        }

        foreach (var mark in marks)
            PlotMark(paperMin, paperMax, playerX, playerY, mark.X, mark.Y);
        _primitives.End();
    }

    private void PlotMark(SimVec2 paperMin, SimVec2 paperMax, int playerX, int playerY, int x, int y)
    {
        var dx = x - playerX;
        var dy = y - playerY;
        // shortcut: marks outside this paper stay stored and show again when the player comes back
        if (dx < -5 || dx > 5 || dy < -5 || dy > 5)
            return;
        var jitter = ((x * 13) ^ (y * 7)) & 3;
        var sx = paperMin.X + 54f + dx * 10f + (jitter - 1);
        var sy = paperMax.Y - 54f - dy * 10f + ((jitter & 1) == 0 ? -1f : 1f);
        _primitives.DrawAabb(new Aabb(new SimVec2(sx, sy), new SimVec2(sx + 7f, sy + 5f)), new Color(42, 36, 30));
    }

    public void Dispose()
    {
        _fill.Dispose();
        _figures.Dispose();
        _art.Dispose();
        _primitives.Dispose();
        _targets.Dispose();
    }

    private void DrawStreet(in RenderContext ctx)
    {
        var width = _device.Viewport.Width;
        var height = _device.Viewport.Height;
        var pixels = MathF.Min(width, height) / _camera.ViewSpanM;
        var halfW = width * 0.5f / pixels + 1f;
        var halfH = height * 0.5f / pixels + 1f;
        var origin = ctx.PlayerPosition;
        var step = 0.5f;
        for (var y = origin.Y - halfH; y < origin.Y + halfH; y += step)
        {
            for (var x = origin.X - halfW; x < origin.X + halfW; x += step)
                Paint(new Aabb(new SimVec2(x, y), new SimVec2(x + step, y + step)), Surface.Cobble, false, ctx);
        }

        SimVec2[] tufts =
        [
            new(6f, -6f),
            new(10f, -4f),
            new(2f, -5f),
            new(-2f, 2f),
        ];
        if (_art.Atlas != null && _art.TryRegion("трава", out var grass))
        {
            var tuft = new SimVec2(grass.Width / ArtLibrary.PixelsPerMeter, grass.Height / ArtLibrary.PixelsPerMeter);
            for (var i = 0; i < tufts.Length && i < FrameRules.GrassTufts; i++)
            {
                var at = tufts[i];
                var inside = false;
                foreach (var house in ctx.Houses)
                {
                    if (!house.Contains(at))
                        continue;
                    inside = true;
                    break;
                }

                if (inside)
                    continue;
                var stage = ctx.Memory.StageAt(at);
                PushTile(_art.Atlas, Aabb.FromCenter(at, tuft * 0.5f), grass, GroundTint(Color.White, stage));
            }
        }
    }

    private void DrawLights(in RenderContext ctx)
    {
        _occluders.Clear();
        var blocks = ctx.Blocks;
        if (blocks != null)
        {
            for (var i = 0; i < blocks.Count; i++)
                _occluders.Add(blocks[i]);
        }

        _figures.AppendBases(_occluders);
        if (ctx.LampOn)
        {
            DrawGlow(Shade.Lantern(ctx.PlayerPosition, ctx.PlayerFacingRadians, ctx.StanceRangeM, ctx.StanceHalfAngleDeg), _occluders);
            DrawGlow(new Glow
            {
                Origin = ctx.PlayerPosition,
                Range = ctx.NearSightM,
                HalfAngleDeg = 180f,
                Hard = false,
                Strong = true,
                Lit = true,
            }, _occluders);
        }
        if (!HouseView.RoofCovers(ctx.Houses, Shade.LampAt, ctx.PlayerPosition, ctx.RoofHideRadiusM))
            DrawGlow(Shade.Lamp(ctx.StanceRangeM), _occluders);
        DrawGlow(Shade.Street(ctx.StanceRangeM), _occluders);
    }

    private void DrawContactShadows(in RenderContext ctx)
    {
        var table = TableBlock;
        if (table.Max.X <= table.Min.X || HouseView.RoofCovers(ctx.Houses, Shade.TableAt, ctx.PlayerPosition, ctx.RoofHideRadiusM))
            return;
        var top = ShadeCast.BodyM * 0.5f;
        if (ctx.PlayerPresent)
            DrawPlane(ctx.PlayerPosition, table, top, ctx.StanceRangeM, new Color(0, 0, 0, 150));
        DrawPlane(Shade.LampAt, table, top, ctx.StanceRangeM, new Color(0, 0, 0, 40));
        DrawPlane(Shade.StreetAt, table, top, ctx.StanceRangeM, new Color(0, 0, 0, 40));
    }

    private void DrawPlane(SimVec2 light, Aabb top, float height, float range, Color color)
    {
        Span<SimVec2> corner = stackalloc SimVec2[4];
        corner[0] = new SimVec2(top.Min.X, top.Min.Y);
        corner[1] = new SimVec2(top.Max.X, top.Min.Y);
        corner[2] = new SimVec2(top.Max.X, top.Max.Y);
        corner[3] = new SimVec2(top.Min.X, top.Max.Y);
        Span<SimVec2> floor = stackalloc SimVec2[4];
        for (var i = 0; i < 4; i++)
        {
            if (!ShadeCast.OnFloor(light, ShadeCast.BodyM, corner[i], height, out var hit))
                return;
            var delta = hit - light;
            var length = delta.Length();
            if (length > range && length > 0.0001f)
                hit = light + delta * (range / length);
            floor[i] = hit;
        }

        DrawQuad(floor[0], floor[1], floor[2], floor[3], color);
    }

    private void DrawQuad(SimVec2 a, SimVec2 b, SimVec2 c, SimVec2 d, Color color)
    {
        var width = _device.Viewport.Width;
        var height = _device.Viewport.Height;
        if (width <= 0 || height <= 0)
            return;
        var pixels = MathF.Min(width, height) / _camera.ViewSpanM;
        var cam = _camera.Position;
        _fill.View = Matrix.CreateLookAt(new Vector3(cam.X, cam.Y, 12f), new Vector3(cam.X, cam.Y, 0f), Vector3.UnitY);
        _fill.Projection = Matrix.CreateOrthographic(width / pixels, height / pixels, 0.1f, 40f);
        _fill.World = Matrix.Identity;
        _fan[0] = new VertexPositionColor(new Vector3(a.X, a.Y, 0f), color);
        _fan[1] = new VertexPositionColor(new Vector3(b.X, b.Y, 0f), color);
        _fan[2] = new VertexPositionColor(new Vector3(c.X, c.Y, 0f), color);
        _fan[3] = new VertexPositionColor(new Vector3(d.X, d.Y, 0f), color);
        _device.BlendState = BlendState.AlphaBlend;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.DepthStencilState = DepthStencilState.None;
        _fill.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _fan, 0, 4, _quad, 0, 2);
    }

    private void DrawGlow(Glow glow, IReadOnlyList<Aabb> blocks)
    {
        if (!glow.Lit)
            return;
        DrawPool(glow, glow.Strong ? StrongLight : WeakLight, blocks);
    }

    private static float Fall(bool hard, float distance, float range)
    {
        if (range <= 0.0001f)
            return 0f;
        var t = distance / range;
        if (t < 0f)
            t = 0f;
        if (t > 1f)
            t = 1f;
        var left = 1f - t;
        return hard ? left : left * left;
    }

    private static Color Fade(Color color, float fall)
    {
        if (fall < 0f)
            fall = 0f;
        if (fall > 1f)
            fall = 1f;
        return new Color((byte)(color.R * fall), (byte)(color.G * fall), (byte)(color.B * fall));
    }

    private void DrawPool(Glow glow, Color color, IReadOnlyList<Aabb> blocks)
    {
        var omni = glow.HalfAngleDeg >= 179f;
        var half = omni ? MathF.PI : glow.HalfAngleDeg * MathF.PI / 180f;
        var facing = omni ? 0f : glow.Facing;
        var count = FillRim(glow.Origin, facing, half, glow.Range, blocks, _rim);
        var width = _device.Viewport.Width;
        var height = _device.Viewport.Height;
        if (width <= 0 || height <= 0 || count < 2)
            return;
        var pixels = MathF.Min(width, height) / _camera.ViewSpanM;
        var cam = _camera.Position;
        _fill.View = Matrix.CreateLookAt(new Vector3(cam.X, cam.Y, 12f), new Vector3(cam.X, cam.Y, 0f), Vector3.UnitY);
        _fill.Projection = Matrix.CreateOrthographic(width / pixels, height / pixels, 0.1f, 40f);
        _fill.World = Matrix.Identity;
        _fan[0] = new VertexPositionColor(new Vector3(glow.Origin.X, glow.Origin.Y, 0f), color);
        for (var i = 0; i < count; i++)
        {
            var fall = Fall(glow.Hard, SimVec2.Distance(_rim[i], glow.Origin), glow.Range);
            _fan[i + 1] = new VertexPositionColor(new Vector3(_rim[i].X, _rim[i].Y, 0f), Fade(color, fall));
        }

        _device.BlendState = BlendState.Additive;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.DepthStencilState = DepthStencilState.None;
        _fill.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _fan, 0, count + 1, _fanIndex, 0, count - 1);
    }

    private static int FillRim(SimVec2 origin, float facing, float half, float range, IReadOnlyList<Aabb> blocks, SimVec2[] rim)
    {
        var count = 0;
        void Add(float absolute)
        {
            if (count >= Angles.Length || count >= rim.Length)
                return;
            var rel = absolute - facing;
            var turn = MathF.PI * 2f;
            rel %= turn;
            if (rel > MathF.PI)
                rel -= turn;
            if (rel < -MathF.PI)
                rel += turn;
            if (rel < -half - 0.0001f || rel > half + 0.0001f)
                return;
            for (var i = 0; i < count; i++)
            {
                if (MathF.Abs(Angles[i] - rel) < 0.0008f)
                    return;
            }

            Angles[count++] = rel;
        }

        const int slices = 32;
        for (var i = 0; i <= slices; i++)
            Add(facing - half + half * 2f * i / slices);
        if (blocks != null)
        {
            const float edge = 0.012f;
            for (var i = 0; i < blocks.Count; i++)
            {
                var box = blocks[i];
                AddCorner(box.Min.X, box.Min.Y);
                AddCorner(box.Max.X, box.Min.Y);
                AddCorner(box.Max.X, box.Max.Y);
                AddCorner(box.Min.X, box.Max.Y);
            }

            void AddCorner(float x, float y)
            {
                var angle = MathF.Atan2(y - origin.Y, x - origin.X);
                Add(angle - edge);
                Add(angle);
                Add(angle + edge);
            }
        }

        for (var i = 1; i < count; i++)
        {
            var rel = Angles[i];
            var j = i - 1;
            while (j >= 0 && Angles[j] > rel)
            {
                Angles[j + 1] = Angles[j];
                j--;
            }

            Angles[j + 1] = rel;
        }

        var boxes = blocks ?? Array.Empty<Aabb>();
        for (var i = 0; i < count; i++)
        {
            var angle = facing + Angles[i];
            var dir = new SimVec2(MathF.Cos(angle), MathF.Sin(angle));
            rim[i] = origin + dir * Sight.Stop(origin, dir, range, boxes);
        }

        return count;
    }

    private static short[] FanIndices(int slices)
    {
        var index = new short[(slices + 1) * 3];
        for (var i = 0; i < slices; i++)
        {
            index[i * 3] = 0;
            index[i * 3 + 1] = (short)(i + 1);
            index[i * 3 + 2] = (short)(i + 2);
        }

        return index;
    }

    private void DrawTracers(in RenderContext ctx)
    {
        if (ctx.ShowShot)
            DrawShotLight(ctx, ctx.ShotFrom, ctx.ShotTo);
        var bodies = ctx.Bodies;
        for (var i = 0; i < bodies.Count; i++)
        {
            if (!bodies[i].Tracer)
                continue;
            if (ctx.Memory.StageAt(bodies[i].Position) != MemoryRules.Clear)
                continue;
            DrawTracer(ctx, bodies[i].TracerAt);
        }
    }

    private void DrawShotLight(in RenderContext ctx, SimVec2 from, SimVec2 to)
    {
        var delta = to - from;
        var length = delta.Length();
        if (length < 0.0001f)
            return;
        _primitives.DrawLine(from, to, FrameRules.TracerRadiusM * 0.16f, new Color(180, 140, 64));
    }

    private void DrawTracer(in RenderContext ctx, SimVec2 at)
    {
        var half = FrameRules.TracerRadiusM * 0.5f;
        var facing = ctx.PlayerFacingRadians;
        var dir = new SimVec2(MathF.Cos(facing), MathF.Sin(facing));
        _primitives.DrawLine(at - dir * half, at + dir * half, FrameRules.TracerRadiusM * 0.16f, new Color(140, 100, 48));
    }

    private void DrawAllies(in RenderContext ctx)
    {
        var allies = ctx.Allies;
        if (allies == null)
            return;
        for (var i = 0; i < allies.Count; i++)
        {
            var at = allies[i];
            var stage = ctx.Memory.StageAt(at);
            if (stage == MemoryRules.Clear || stage == MemoryRules.Unseen)
                continue;
            _primitives.DrawAabb(Aabb.FromCenter(at, new SimVec2(0.22f, 0.22f)), ApplyStage(new Color(176, 96, 72), stage));
        }
    }

    private void DrawQuarter(in RenderContext ctx, bool mask)
    {
        foreach (var house in ctx.Houses)
        {
            if (RoofHidden(house, ctx))
            {
                DrawCells(house, Surface.Wood, mask, ctx);
                DrawOpenings(house, ctx, true, mask, false);
            }
            else
            {
                DrawCells(house, Surface.Roof, mask, ctx);
                if (Peeking(house, ctx))
                    DrawOpenings(house, ctx, false, mask, true);
            }
        }

        foreach (var collider in ctx.Colliders)
            PaintStrip(collider.Bounds, Surface.Plaster, ctx);
        foreach (var house in ctx.Houses)
            DrawCorners(house, ctx);
    }

    private static bool RoofHidden(HouseView house, in RenderContext ctx) =>
        !house.RoofShown(ctx.PlayerPosition, ctx.RoofHideRadiusM);

    private static bool Peeking(HouseView house, in RenderContext ctx)
    {
        var distance = house.DistanceToWall(ctx.PlayerPosition);
        return !house.Contains(ctx.PlayerPosition)
            && distance >= ctx.RoofHideRadiusM
            && distance <= ctx.PeekRadiusM;
    }

    private void DrawCorners(HouseView house, in RenderContext ctx)
    {
        var half = MapFile.WallThicknessM * 0.5f;
        foreach (var point in house.Contour)
            PaintStrip(Aabb.FromCenter(point, new SimVec2(half, half)), Surface.Stone, ctx);
    }

    private void PaintStrip(Aabb box, Surface surface, in RenderContext ctx)
    {
        var stage = ctx.Memory.StageAt((box.Min + box.Max) * 0.5f);
        // walls stay on the memory view; the soft pass hid them until the cell was clear
        if (_pass != 1)
            return;
        Blit(box, surface, stage == MemoryRules.Clear ? Color.White : BodyColor(Color.White, stage));
    }

    private void DrawOpenings(HouseView house, in RenderContext ctx, bool includeDoor, bool mask, bool nearOnly)
    {
        foreach (var opening in house.Openings)
        {
            if (opening.Kind == "door" && !includeDoor)
                continue;
            if (opening.Kind is not ("window" or "gap" or "door"))
                continue;
            if (nearOnly && DistanceToAabb(ctx.PlayerPosition, opening.FloorStrip) > ctx.PeekRadiusM)
                continue;
            Paint(opening.FloorStrip, Surface.Wood, mask, ctx);
        }
    }

    private static float DistanceToAabb(SimVec2 point, Aabb box)
    {
        var closest = new SimVec2(
            global::System.Math.Clamp(point.X, box.Min.X, box.Max.X),
            global::System.Math.Clamp(point.Y, box.Min.Y, box.Max.Y));
        return SimVec2.Distance(point, closest);
    }

    private void DrawCells(HouseView house, Surface surface, bool mask, RenderContext ctx) =>
        VisitCells(house, cell => Paint(cell, surface, mask, ctx));

    private void Paint(Aabb box, Surface surface, bool mask, in RenderContext ctx)
    {
        var step = MemoryRules.CellM;
        var x0 = MathF.Floor(box.Min.X / step) * step;
        var y0 = MathF.Floor(box.Min.Y / step) * step;
        for (var y = y0; y < box.Max.Y; y += step)
        {
            for (var x = x0; x < box.Max.X; x += step)
            {
                var min = new SimVec2(MathF.Max(x, box.Min.X), MathF.Max(y, box.Min.Y));
                var max = new SimVec2(MathF.Min(x + step, box.Max.X), MathF.Min(y + step, box.Max.Y));
                if (max.X <= min.X || max.Y <= min.Y)
                    continue;
                var center = (min + max) * 0.5f;
                var stage = ctx.Memory.StageAt(center);
                var ground = surface is Surface.Cobble or Surface.Wood;
                if (ground)
                {
                    if (_pass != 0)
                        continue;
                }
                else if (_pass != 1)
                    continue;

                if (mask)
                {
                    _primitives.DrawAabb(new Aabb(min, max), StageTint(stage));
                    continue;
                }

                var cell = new Aabb(min, max);
                if (!ground)
                {
                    var tint = stage == MemoryRules.Clear ? Color.White : BodyColor(Color.White, stage);
                    Blit(cell, surface, tint);
                    continue;
                }

                // corner stages blend across the cell
                Blit(
                    cell,
                    surface,
                    GroundAt(min, ctx),
                    GroundAt(new SimVec2(max.X, min.Y), ctx),
                    GroundAt(max, ctx),
                    GroundAt(new SimVec2(min.X, max.Y), ctx));
            }
        }
    }

    private void PushTile(Texture2D tex, Aabb box, Rectangle source, Color tint) =>
        PushTile(tex, box, source, tint, tint, tint, tint);

    private void PushTile(Texture2D tex, Aabb box, Rectangle source, Color c00, Color c10, Color c11, Color c01)
    {
        if (_tileTex != null && !ReferenceEquals(_tileTex, tex) || _tiles.Count > 16000)
            FlushTiles();
        _tileTex = tex;
        var start = (short)_tiles.Count;
        var u0 = source.X / (float)tex.Width;
        var v0 = source.Y / (float)tex.Height;
        var u1 = source.Right / (float)tex.Width;
        var v1 = source.Bottom / (float)tex.Height;
        _tiles.Add(new VertexPositionColorTexture(new Vector3(box.Min.X, box.Min.Y, 0f), c00, new Vector2(u0, v0)));
        _tiles.Add(new VertexPositionColorTexture(new Vector3(box.Max.X, box.Min.Y, 0f), c10, new Vector2(u1, v0)));
        _tiles.Add(new VertexPositionColorTexture(new Vector3(box.Max.X, box.Max.Y, 0f), c11, new Vector2(u1, v1)));
        _tiles.Add(new VertexPositionColorTexture(new Vector3(box.Min.X, box.Max.Y, 0f), c01, new Vector2(u0, v1)));
        _tileIndex.Add(start);
        _tileIndex.Add((short)(start + 1));
        _tileIndex.Add((short)(start + 2));
        _tileIndex.Add(start);
        _tileIndex.Add((short)(start + 2));
        _tileIndex.Add((short)(start + 3));
    }

    private void FlushTiles()
    {
        if (_tiles.Count == 0 || _tileTex == null)
            return;
        var width = _device.Viewport.Width;
        var height = _device.Viewport.Height;
        if (width <= 0 || height <= 0)
            return;
        var pixels = MathF.Min(width, height) / _camera.ViewSpanM;
        var cam = _camera.Position;
        _fill.View = Matrix.CreateLookAt(new Vector3(cam.X, cam.Y, 12f), new Vector3(cam.X, cam.Y, 0f), Vector3.UnitY);
        _fill.Projection = Matrix.CreateOrthographic(width / pixels, height / pixels, 0.1f, 40f);
        _fill.World = Matrix.Identity;
        _fill.Texture = _tileTex;
        _fill.TextureEnabled = true;
        _fill.VertexColorEnabled = true;
        _device.SamplerStates[0] = SamplerState.PointClamp;
        _fill.CurrentTechnique.Passes[0].Apply();
        _device.BlendState = BlendState.AlphaBlend;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.DepthStencilState = DepthStencilState.None;
        _device.Textures[0] = _tileTex;
        _device.DrawUserIndexedPrimitives(
            PrimitiveType.TriangleList,
            _tiles.ToArray(),
            0,
            _tiles.Count,
            _tileIndex.ToArray(),
            0,
            _tileIndex.Count / 3);
        _fill.TextureEnabled = false;
        _tiles.Clear();
        _tileIndex.Clear();
        _tileTex = null;
    }

    private void Blit(Aabb box, Surface surface, Color tint) =>
        Blit(box, surface, tint, tint, tint, tint);

    private void Blit(Aabb box, Surface surface, Color c00, Color c10, Color c11, Color c01)
    {
        if (_art.Atlas == null)
            return;
        var name = GroundName(surface, box);
        if (!_art.TryRegion(name, out var region))
            return;
        BlitRegion(box, region, c00, c10, c11, c01);
    }

    // one stamp per 2 m, so a floor or a street patch is not a single repeat
    private string GroundName(Surface surface, Aabb box)
    {
        var name = surface switch
        {
            Surface.Wood => "пол",
            Surface.Roof => "черепица",
            Surface.Plaster => "штукатурка",
            Surface.Stone => "угол",
            _ => "брусчатка",
        };
        if (surface is not (Surface.Cobble or Surface.Wood))
            return name;
        var x = (int)MathF.Floor(box.Min.X * 0.5f);
        var y = (int)MathF.Floor(box.Min.Y * 0.5f);
        var hash = ((x * 73856093) ^ (y * 19349663)) & int.MaxValue;
        if (surface == Surface.Cobble)
        {
            var kind = hash % 16;
            if (kind == 0 && _art.TryRegion("почва", out _))
                return "почва";
            if (kind == 1 && _art.TryRegion("дерн", out _))
                return "дерн";
        }

        var variant = hash % 5;
        if (variant == 0)
            return name;
        var varied = name + "-" + variant;
        return _art.TryRegion(varied, out _) ? varied : name;
    }

    private void BlitNamed(Aabb box, string name, Color tint)
    {
        if (_art.Atlas == null || !_art.TryRegion(name, out var region))
            return;
        BlitRegion(box, region, tint);
    }

    private void BlitRegion(Aabb box, Rectangle region, Color tint) =>
        BlitRegion(box, region, tint, tint, tint, tint);

    private void BlitRegion(Aabb box, Rectangle region, Color c00, Color c10, Color c11, Color c01)
    {
        var atlas = _art.Atlas;
        if (atlas == null)
            return;
        var tileW = region.Width / ArtLibrary.PixelsPerMeter;
        var tileH = region.Height / ArtLibrary.PixelsPerMeter;
        if (tileW <= 0f || tileH <= 0f)
            return;
        var x0 = MathF.Floor(box.Min.X / tileW) * tileW;
        var y0 = MathF.Floor(box.Min.Y / tileH) * tileH;
        for (var y = y0; y < box.Max.Y; y += tileH)
        {
            for (var x = x0; x < box.Max.X; x += tileW)
            {
                var minX = MathF.Max(x, box.Min.X);
                var minY = MathF.Max(y, box.Min.Y);
                var maxX = MathF.Min(x + tileW, box.Max.X);
                var maxY = MathF.Min(y + tileH, box.Max.Y);
                if (maxX <= minX || maxY <= minY)
                    continue;
                var sx = region.X + (int)((minX - x) / tileW * region.Width);
                var sy = region.Y + (int)((minY - y) / tileH * region.Height);
                var sw = Math.Max(1, (int)((maxX - minX) / tileW * region.Width));
                var sh = Math.Max(1, (int)((maxY - minY) / tileH * region.Height));
                if (sx + sw > region.Right)
                    sw = region.Right - sx;
                if (sy + sh > region.Bottom)
                    sh = region.Bottom - sy;
                if (sw <= 0 || sh <= 0)
                    continue;
                PushTile(
                    atlas,
                    new Aabb(new SimVec2(minX, minY), new SimVec2(maxX, maxY)),
                    new Rectangle(sx, sy, sw, sh),
                    c00,
                    c10,
                    c11,
                    c01);
            }
        }
    }

    private void DrawSeams(in RenderContext ctx)
    {
        foreach (var house in ctx.Houses)
        {
            foreach (var opening in house.Openings)
            {
                var box = opening.FloorStrip;
                var stage = ctx.Memory.StageAt((box.Min + box.Max) * 0.5f);
                if (opening.Kind == "door")
                {
                    if (_pass != 0 || stage == MemoryRules.Unseen)
                        continue;
                    BlitNamed(box, "дверь", GroundTint(Color.White, stage));
                    continue;
                }

                var solid = stage == MemoryRules.Unseen || stage == MemoryRules.Gone;
                if (!solid)
                    continue;
                if (stage == MemoryRules.Unseen)
                {
                    if (_pass != 0)
                        continue;
                    Blit(box, Surface.Wood, GroundTint(Color.White, stage));
                    continue;
                }

                if (_pass != 2)
                    continue;
                Blit(box, Surface.Plaster, BodyColor(Color.White, stage));
            }
        }
    }

    private void BlurBodies()
    {
        var scene = _targets.Scene;
        if (scene == null || _memory == null)
            throw new InvalidOperationException("the body layer is missing");
        var body = _memory.Techniques["Body"];
        var pixel = _memory.Parameters["PixelSize"];
        var radius = _memory.Parameters["BlurTexels"];
        var premul = _memory.Parameters["PremulTap"];
        if (body == null || pixel == null || radius == null || premul == null)
            throw new InvalidOperationException("the body blur is missing");
        var image = _memory.Parameters["Texture"];
        if (image == null)
            throw new InvalidOperationException("the body blur has no scene");
        _memory.CurrentTechnique = body;
        image.SetValue(scene);
        pixel.SetValue(new Vector2(1f / scene.Width, 1f / scene.Height));
        radius.SetValue(16f);
        premul.SetValue(0f);
        _primitives.DrawFullscreen(scene, _memory, BlendState.AlphaBlend);
    }

    private static Color BodyColor(Color color, int stage) =>
        Color.Lerp(color, Color.Black, FrameRules.BodyDark(stage));

    // shortcut: 0.45 keeps the atlas readable; 0.82 read as a black cell
    private static Color GroundAt(SimVec2 point, in RenderContext ctx) =>
        GroundTint(Color.White, ctx.Memory.StageAt(point));

    private static Color GroundTint(Color color, int stage)
    {
        var dark = stage == MemoryRules.Unseen ? 0.45f : 0f;
        if (stage != MemoryRules.Unseen)
        {
            FrameRules.MemoryTint(stage, false, out _, out dark);
            if (dark > 0.65f)
                dark = 0.65f;
        }

        return Color.Lerp(color, Color.Black, dark);
    }

    private static Color Darken(Color color, int stage)
    {
        FrameRules.MemoryTint(stage, false, out _, out var dark);
        return Color.Lerp(color, Color.Black, dark);
    }

    private static Color ApplyStage(Color color, int stage, bool wall = false)
    {
        FrameRules.MemoryTint(stage, wall, out var fog, out var dark);
        var mixed = Color.Lerp(color, new Color(150, 156, 160), fog);
        return Color.Lerp(mixed, Color.Black, dark);
    }

    private static Color StageTint(int stage) => stage switch
    {
        0 => new Color(51, 0, 0, 255),
        1 => new Color(102, 0, 0, 255),
        2 => new Color(153, 0, 0, 255),
        3 => new Color(204, 0, 0, 255),
        _ => new Color(255, 0, 0, 255),
    };

    private void VisitCells(HouseView house, Action<Aabb> draw)
    {
        if (house.Contour.Length == 0 || house.CellSizeM <= 0f)
            return;
        var cell = house.CellSizeM;
        var minX = int.MaxValue;
        var minY = int.MaxValue;
        var maxX = int.MinValue;
        var maxY = int.MinValue;
        foreach (var point in house.Contour)
        {
            minX = global::System.Math.Min(minX, (int)MathF.Floor(point.X / cell));
            minY = global::System.Math.Min(minY, (int)MathF.Floor(point.Y / cell));
            maxX = global::System.Math.Max(maxX, (int)MathF.Floor(point.X / cell));
            maxY = global::System.Math.Max(maxY, (int)MathF.Floor(point.Y / cell));
        }

        for (var x = minX; x < maxX; x++)
        {
            for (var y = minY; y < maxY; y++)
            {
                var center = new SimVec2((x + 0.5f) * cell, (y + 0.5f) * cell);
                if (!house.Contains(center))
                    continue;
                draw(new Aabb(new SimVec2(x * cell, y * cell), new SimVec2((x + 1) * cell, (y + 1) * cell)));
            }
        }
    }

    private void ClearTarget(RenderTarget2D target)
    {
        _device.SetRenderTarget(target);
        _device.Clear(Color.Black);
    }
}
