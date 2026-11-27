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

    private readonly GraphicsDevice _device;
    private readonly PrimitivesRenderer _primitives;
    private readonly Camera2D _camera;
    private readonly ViewTargets _targets;
    private Effect? _memory;
    private Effect? _light;

    public CubeRenderer(GraphicsDevice device, Camera2D camera)
    {
        _device = device;
        _camera = camera;
        _primitives = new PrimitivesRenderer(device);
        _targets = new ViewTargets();
    }

    public ViewTargets Targets => _targets;

    public void BindEffects(Effect memory, Effect light)
    {
        _memory = memory ?? throw new ArgumentNullException(nameof(memory));
        _light = light ?? throw new ArgumentNullException(nameof(light));
        if (_memory.CurrentTechnique is null || _light.CurrentTechnique is null)
            throw new InvalidOperationException("effect stub has no technique");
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

        // shortcut: memory.fx was replacing the skeleton with the clear color, so stages are applied on the quads
        var view = _camera.View(_device.Viewport.Width, _device.Viewport.Height);
        ClearTarget(_targets.Scene);
        ClearTarget(_targets.MemoryMask);
        ClearTarget(_targets.Light);
        _device.SetRenderTarget(_targets.MemoryView);
        _device.Clear(Background);
        _primitives.Begin(view);
        DrawStreet(ctx);
        DrawQuarter(ctx, false);
        DrawPhantom(ctx, false);
        DrawSharp(ctx);
        _primitives.End();

        ClearTarget(_targets.Light);
        _device.SetRenderTarget(_targets.Light);
        _device.Clear(Color.Transparent);
        _primitives.Begin(view);
        DrawLantern(ctx);
        DrawTracers(ctx);
        _primitives.End();

        _device.SetRenderTarget(null);
        _primitives.DrawFullscreen(_targets.MemoryView);
        _primitives.DrawFullscreen(_targets.Light, blend: BlendState.Additive);
        DrawMinimap(ctx);
    }

    private void DrawSharp(in RenderContext ctx)
    {
        DrawGrid(ctx);
        DrawSector(ctx);
        DrawBodies(ctx);
        if (ctx.PlayerPresent)
            DrawPlayer(ctx);
        DrawCabinet(ctx);
        if (ctx.ShowShot)
            _primitives.DrawLine(ctx.PlayerPosition, ctx.ShotTo, 0.08f, new Color(255, 236, 160));
        if (ctx.ShowKick)
            _primitives.DrawLine(ctx.PlayerPosition, ctx.KickTo, 0.1f, new Color(140, 180, 220));
    }

    private void DrawPlayer(in RenderContext ctx)
    {
        var gray = new Color(118, 118, 120);
        var pos = ctx.PlayerPosition;
        var facing = ctx.PlayerFacingRadians;
        var phase = Gait(ctx.PlayerTravel, ctx.MoveSpeedMps);
        Part(pos, facing, 0.28f, 0.22f, 1.15f, phase, gray, ctx);
        Part(Forward(pos, facing, 0.18f), facing, 0.12f, 0.12f, 1.35f, 0f, gray, ctx);
        var gun = ctx.Weapon == 0 ? 0.34f : 0.2f;
        Part(Side(pos, facing, 0.22f), facing, gun, 0.05f, 0.9f, 0f, new Color(96, 90, 78), ctx);
        var aim = new SimVec2(MathF.Cos(ctx.PlayerAimRadians), MathF.Sin(ctx.PlayerAimRadians));
        _primitives.DrawLine(pos, pos + aim * 1.5f, 0.04f, new Color(220, 200, 140));
    }

    private void DrawBodies(in RenderContext ctx)
    {
        var bodies = ctx.Bodies;
        for (var i = 0; i < bodies.Count; i++)
        {
            var body = bodies[i];
            var stage = ctx.Memory.StageAt(body.Position);
            if (stage == MemoryRules.Gone)
                continue;
            var color = ApplyStage(new Color(118, 118, 120), stage);
            var speed = body.Kind == NpcKind.Beast ? NpcRules.BeastMps : NpcRules.ApproachMps;
            DrawKind(body.Kind, body.Position, body.FacingRadians, body.Travel, speed, body.Clip, color, ctx);
        }
    }

    private void DrawKind(NpcKind kind, SimVec2 pos, float facing, float travel, float speed, int clip, Color color, in RenderContext ctx)
    {
        var phase = Gait(travel, speed);
        switch (kind)
        {
            case NpcKind.Zombie:
                Part(pos, facing, 0.3f, 0.16f, 0.95f, phase, color, ctx);
                Part(Forward(pos, facing, 0.22f), facing, 0.14f, 0.12f, 0.7f, 0f, color, ctx);
                break;
            case NpcKind.Beast:
                Part(pos, facing, 0.42f, 0.2f, 1.3f, phase, color, ctx);
                var arm = clip == 1 ? 0.34f : 0.16f;
                Part(Side(pos, facing, 0.4f), facing, 0.1f, arm, 1.05f, 0f, color, ctx);
                Part(Side(pos, facing, -0.4f), facing, 0.1f, arm, 1.05f, 0f, color, ctx);
                break;
            case NpcKind.Barrel:
                Part(pos, facing, 0.32f, 0.32f, 0.7f, 0f, new Color(140, 92, 48), ctx);
                break;
            case NpcKind.Crab:
                Part(pos, facing, 0.12f, 0.16f, 0.28f, phase, color, ctx);
                break;
            default:
                Part(pos, facing, 0.22f, 0.16f, 1.05f, phase, color, ctx);
                Part(Forward(pos, facing, 0.14f), facing, 0.1f, 0.1f, 1.2f, 0f, color, ctx);
                break;
        }
    }

    private void DrawCabinet(in RenderContext ctx)
    {
        if (ctx.CabinetHalf.X <= 0f)
            return;
        Part(ctx.Cabinet, 0f, ctx.CabinetHalf.X, ctx.CabinetHalf.Y, 1.4f, 0f, new Color(92, 64, 40), ctx);
    }

    private void Part(SimVec2 pos, float facing, float halfX, float halfY, float height, float phase, Color color, in RenderContext ctx)
    {
        var side = new SimVec2(-MathF.Sin(facing), MathF.Cos(facing));
        var foot = pos + side * phase;
        _primitives.DrawAabb(Aabb.FromCenter(foot, new SimVec2(halfX, halfY)), color);
        var dist = SimVec2.Distance(foot, ctx.PlayerPosition);
        var frac = FrameRules.Side(dist, FrameRules.ViewSpanM * 0.5f);
        if (frac <= 0.001f)
            return;
        var to = ctx.PlayerPosition - foot;
        if (to.LengthSquared() < 0.0001f)
            return;
        to /= to.Length();
        var depth = height * frac;
        var edge = MathF.Abs(to.X) * halfX + MathF.Abs(to.Y) * halfY;
        var a = foot + to * edge;
        var b = foot + to * (edge + depth);
        var min = new SimVec2(MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y));
        var max = new SimVec2(MathF.Max(a.X, b.X), MathF.Max(a.Y, b.Y));
        var perp = MathF.Max(halfX, halfY);
        min -= new SimVec2(MathF.Abs(to.Y) * perp, MathF.Abs(to.X) * perp);
        max += new SimVec2(MathF.Abs(to.Y) * perp, MathF.Abs(to.X) * perp);
        if (max.X - min.X < 0.02f)
            max = new SimVec2(min.X + 0.02f, max.Y);
        if (max.Y - min.Y < 0.02f)
            max = new SimVec2(max.X, min.Y + 0.02f);
        _primitives.DrawAabb(new Aabb(min, max), Color.Lerp(color, Color.Black, 0.25f));
    }

    private static float Gait(float travel, float speed)
    {
        var stride = FrameRules.Stride(speed);
        return stride <= 0.001f ? 0f : MathF.Sin(travel / stride * MathF.Tau) * 0.08f;
    }

    private static SimVec2 Forward(SimVec2 pos, float facing, float distance) =>
        pos + new SimVec2(MathF.Cos(facing), MathF.Sin(facing)) * distance;

    private static SimVec2 Side(SimVec2 pos, float facing, float distance) =>
        pos + new SimVec2(-MathF.Sin(facing), MathF.Cos(facing)) * distance;

    private void DrawPhantom(in RenderContext ctx, bool mask)
    {
        if (mask || !ctx.Memory.HasPhantom)
            return;
        var pos = ctx.Memory.PhantomPosition;
        DrawKind(NpcKind.Beast, pos, ctx.Memory.PhantomFacing, 0f, NpcRules.BeastMps, ctx.Memory.PhantomClip, new Color(118, 118, 120), ctx);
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
                if (memory.StageAt(center) == MemoryRules.Gone)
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
        var blade = new Color(78, 92, 64);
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
            _primitives.DrawLine(at, at + new SimVec2(0.05f, 0.22f), 0.04f, blade);
            _primitives.DrawLine(at, at + new SimVec2(-0.08f, 0.18f), 0.03f, blade);
            _primitives.DrawLine(at, at + new SimVec2(0.1f, 0.16f), 0.03f, blade);
        }
    }

    private void DrawLantern(in RenderContext ctx)
    {
        var half = ctx.StanceHalfAngleDeg * MathF.PI / 180f;
        DrawBand(ctx, half, 0.45f, new Color(40, 24, 8));
        DrawBand(ctx, half, 0.75f, new Color(22, 12, 4));
        DrawBand(ctx, half, 1f, new Color(8, 4, 2));
    }

    private void DrawBand(in RenderContext ctx, float half, float scale, Color color)
    {
        var facing = ctx.PlayerFacingRadians;
        var range = ctx.StanceRangeM * scale;
        const int slices = 7;
        for (var i = 0; i < slices; i++)
        {
            var angle = facing - half + half * 2f * (i + 0.5f) / slices;
            var end = RayEnd(ctx.PlayerPosition, angle, range);
            _primitives.DrawLine(ctx.PlayerPosition, end, range * 0.35f, color);
        }
    }

    private void DrawTracers(in RenderContext ctx)
    {
        if (ctx.ShotFlying)
            DrawTracer(ctx, ctx.ShotTo);
        var bodies = ctx.Bodies;
        for (var i = 0; i < bodies.Count; i++)
        {
            if (bodies[i].Tracer)
                DrawTracer(ctx, bodies[i].TracerAt);
        }
    }

    private void DrawTracer(in RenderContext ctx, SimVec2 at)
    {
        var radius = FrameRules.TracerRadiusM;
        var step = radius * 0.5f;
        for (var y = -1; y <= 1; y++)
        {
            for (var x = -1; x <= 1; x++)
            {
                var point = at + new SimVec2(x * step, y * step);
                if (SimVec2.Distance(point, at) > radius)
                    continue;
                if (!Sight.InCone(ctx.PlayerPosition, ctx.PlayerFacingRadians, point, ctx.StanceRangeM, ctx.StanceHalfAngleDeg))
                    continue;
                _primitives.DrawAabb(Aabb.FromCenter(point, new SimVec2(step * 0.45f, step * 0.45f)), new Color(48, 32, 12));
            }
        }
    }

    private void DrawGrid(in RenderContext ctx)
    {
        var width = _device.Viewport.Width;
        var height = _device.Viewport.Height;
        var pixelsPerUnit = MathF.Min(width, height) / _camera.ViewSpanM;
        var halfW = width * 0.5f / pixelsPerUnit + 1f;
        var halfH = height * 0.5f / pixelsPerUnit + 1f;
        var origin = ctx.PlayerPosition;
        var x0 = (int)MathF.Floor(origin.X - halfW);
        var x1 = (int)MathF.Ceiling(origin.X + halfW);
        var y0 = (int)MathF.Floor(origin.Y - halfH);
        var y1 = (int)MathF.Ceiling(origin.Y + halfH);
        var minor = new Color(118, 126, 108);
        var major = new Color(186, 176, 132);
        for (var x = x0; x <= x1; x++)
            _primitives.DrawLine(new SimVec2(x, y0), new SimVec2(x, y1), x % 4 == 0 ? 0.035f : 0.02f, x % 4 == 0 ? major : minor);
        for (var y = y0; y <= y1; y++)
            _primitives.DrawLine(new SimVec2(x0, y), new SimVec2(x1, y), y % 4 == 0 ? 0.035f : 0.02f, y % 4 == 0 ? major : minor);
    }

    private void DrawSector(in RenderContext ctx)
    {
        var half = ctx.StanceHalfAngleDeg * MathF.PI / 180f;
        var left = ctx.PlayerFacingRadians + half;
        var right = ctx.PlayerFacingRadians - half;
        var color = new Color(186, 168, 120, 180);
        _primitives.DrawLine(ctx.PlayerPosition, RayEnd(ctx.PlayerPosition, left, ctx.StanceRangeM), 0.05f, color);
        _primitives.DrawLine(ctx.PlayerPosition, RayEnd(ctx.PlayerPosition, right, ctx.StanceRangeM), 0.05f, color);
        var previous = RayEnd(ctx.PlayerPosition, right, ctx.StanceRangeM);
        const int segments = 8;
        for (var i = 1; i <= segments; i++)
        {
            var angle = right + (left - right) * i / segments;
            var next = RayEnd(ctx.PlayerPosition, angle, ctx.StanceRangeM);
            _primitives.DrawLine(previous, next, 0.05f, color);
            previous = next;
        }
    }

    private static SimVec2 RayEnd(SimVec2 origin, float radians, float range) =>
        origin + new SimVec2(MathF.Cos(radians), MathF.Sin(radians)) * range;

    private void DrawQuarter(in RenderContext ctx, bool mask)
    {
        foreach (var house in ctx.Houses)
        {
            if (house.Contains(ctx.PlayerPosition))
                DrawCells(house, Surface.Wood, mask, ctx);
        }

        foreach (var collider in ctx.Colliders)
            Paint(collider.Bounds, Surface.Plaster, mask, ctx);

        foreach (var house in ctx.Houses)
        {
            if (house.Contains(ctx.PlayerPosition))
                continue;
            if (RoofHidden(house, ctx))
            {
                DrawOpenings(house, ctx, true, mask);
                continue;
            }

            DrawCells(house, Surface.Roof, mask, ctx);
            if (Peeking(house, ctx))
                DrawOpenings(house, ctx, false, mask);
        }

        DrawSight(ctx, mask);
    }

    private static bool RoofHidden(HouseView house, in RenderContext ctx) =>
        house.Contains(ctx.PlayerPosition) || house.DistanceToWall(ctx.PlayerPosition) < ctx.RoofHideRadiusM;

    private static bool Peeking(HouseView house, in RenderContext ctx)
    {
        var distance = house.DistanceToWall(ctx.PlayerPosition);
        return !house.Contains(ctx.PlayerPosition)
            && distance >= ctx.RoofHideRadiusM
            && distance <= ctx.PeekRadiusM;
    }

    private void DrawSight(in RenderContext ctx, bool mask)
    {
        var radius = ctx.NearSightM;
        if (radius <= 0f)
            return;
        var step = MemoryRules.CellM;
        var origin = ctx.PlayerPosition;
        for (var y = origin.Y - radius; y < origin.Y + radius; y += step)
        {
            for (var x = origin.X - radius; x < origin.X + radius; x += step)
            {
                var center = new SimVec2(x + step * 0.5f, y + step * 0.5f);
                if (SimVec2.Distance(center, origin) > radius || Sight.Blocked(origin, center, ctx.Colliders))
                    continue;
                var inside = false;
                foreach (var house in ctx.Houses)
                {
                    if (!house.Contains(center))
                        continue;
                    inside = true;
                    break;
                }

                Paint(new Aabb(new SimVec2(x, y), new SimVec2(x + step, y + step)), inside ? Surface.Wood : Surface.Cobble, mask, ctx);
            }
        }
    }

    private void DrawOpenings(HouseView house, in RenderContext ctx, bool includeDoor, bool mask)
    {
        foreach (var opening in house.Openings)
        {
            if (opening.Kind == "door" && !includeDoor)
                continue;
            if (opening.Kind is not ("window" or "gap" or "door"))
                continue;
            if (DistanceToAabb(ctx.PlayerPosition, opening.FloorStrip) > ctx.PeekRadiusM)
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
                if (mask)
                {
                    _primitives.DrawAabb(new Aabb(min, max), StageTint(stage));
                    continue;
                }

                if (stage == MemoryRules.Gone)
                    continue;
                var swatch = FrameRules.Swatch(Corner(surface, x, y), (int)(x * 4f), (int)(y * 4f));
                var tint = ApplyStage(new Color(swatch.R, swatch.G, swatch.B), stage);
                var midX = (min.X + max.X) * 0.5f;
                var midY = (min.Y + max.Y) * 0.5f;
                var next = FrameRules.Swatch(Corner(surface, x, y), (int)(x * 4f) + 1, (int)(y * 4f));
                var alt = ApplyStage(new Color(next.R, next.G, next.B), stage);
                _primitives.DrawAabb(new Aabb(min, new SimVec2(midX, midY)), tint);
                _primitives.DrawAabb(new Aabb(new SimVec2(midX, min.Y), new SimVec2(max.X, midY)), alt);
                _primitives.DrawAabb(new Aabb(new SimVec2(min.X, midY), new SimVec2(midX, max.Y)), alt);
                _primitives.DrawAabb(new Aabb(new SimVec2(midX, midY), max), tint);
            }
        }
    }

    private static Surface Corner(Surface surface, float x, float y) =>
        surface == Surface.Plaster && ((int)MathF.Floor(x) + (int)MathF.Floor(y)) % 8 == 0 ? Surface.Stone : surface;

    private static Color ApplyStage(Color color, int stage)
    {
        var index = stage < 0 ? 0 : stage > 3 ? 3 : stage;
        var mixed = Color.Lerp(color, new Color(150, 156, 160), FrameRules.Fog(index));
        return Color.Lerp(mixed, Color.Black, FrameRules.Dark(index));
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
