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
    private static readonly Color FloorColor = new(92, 74, 58);
    private static readonly Color WallColor = new(150, 142, 132);
    private static readonly Color RoofColor = new(62, 68, 78);
    private static readonly SimVec2 NoseHalf = new(0.12f, 0.12f);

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
        DrawQuarter(ctx, false);
        DrawPhantom(ctx, false);
        DrawSharp(ctx);
        _primitives.End();

        _device.SetRenderTarget(null);
        _primitives.DrawFullscreen(_targets.MemoryView);
        DrawMinimap(ctx);
    }

    private void DrawSharp(in RenderContext ctx)
    {
        DrawGrid(ctx);
        DrawSector(ctx);
        DrawBodies(ctx);
        if (ctx.PlayerPresent)
            DrawPlayer(ctx);
        if (ctx.ShowShot)
            _primitives.DrawLine(ctx.PlayerPosition, ctx.ShotTo, 0.08f, new Color(255, 236, 160));
        if (ctx.ShowKick)
            _primitives.DrawLine(ctx.PlayerPosition, ctx.KickTo, 0.1f, new Color(140, 180, 220));
    }

    private void DrawPlayer(in RenderContext ctx)
    {
        var half = new SimVec2(ctx.PlayerHalfM, ctx.PlayerHalfM);
        _primitives.DrawAabb(Aabb.FromCenter(ctx.PlayerPosition, half), new Color(196, 122, 58));
        var forward = new SimVec2(MathF.Cos(ctx.PlayerFacingRadians), MathF.Sin(ctx.PlayerFacingRadians));
        _primitives.DrawAabb(
            Aabb.FromCenter(ctx.PlayerPosition + forward * (ctx.PlayerHalfM + 0.15f), NoseHalf),
            new Color(240, 230, 210));
        // shortcut: the aim vector has no length; 1.5 m is only long enough to see it lag the cursor
        var aim = new SimVec2(MathF.Cos(ctx.PlayerAimRadians), MathF.Sin(ctx.PlayerAimRadians));
        _primitives.DrawLine(ctx.PlayerPosition, ctx.PlayerPosition + aim * 1.5f, 0.04f, new Color(220, 200, 140));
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
            var color = ApplyStage(ColorOf(body.Kind), stage);
            var half = new SimVec2(body.Half, body.Half);
            _primitives.DrawAabb(Aabb.FromCenter(body.Position, half), color);
            var forward = new SimVec2(MathF.Cos(body.FacingRadians), MathF.Sin(body.FacingRadians));
            _primitives.DrawAabb(Aabb.FromCenter(body.Position + forward * (body.Half + 0.12f), NoseHalf), color);
        }
    }

    private static Color ColorOf(NpcKind kind) => kind switch
    {
        NpcKind.Womb => new Color(150, 72, 96),
        NpcKind.Crab => new Color(190, 70, 48),
        NpcKind.Herder => new Color(196, 164, 72),
        NpcKind.Wailer => new Color(210, 220, 240),
        NpcKind.RoamingWailer => new Color(120, 80, 170),
        NpcKind.Barrel => new Color(176, 96, 32),
        NpcKind.Beast => new Color(140, 24, 24),
        NpcKind.Modest => new Color(150, 150, 160),
        NpcKind.Stalker => new Color(40, 150, 160),
        NpcKind.Hunter => new Color(230, 230, 210),
        _ => new Color(96, 128, 78),
    };

    private void DrawPhantom(in RenderContext ctx, bool mask)
    {
        if (!ctx.Memory.HasPhantom)
            return;
        var pos = ctx.Memory.PhantomPosition;
        var facing = ctx.Memory.PhantomFacing;
        var tint = mask ? StageTint(ctx.Memory.StageAt(pos)) : new Color(196, 122, 58);
        var half = new SimVec2(ctx.PlayerHalfM, ctx.PlayerHalfM);
        Paint(Aabb.FromCenter(pos, half), tint, mask, ctx);
        var forward = new SimVec2(MathF.Cos(facing), MathF.Sin(facing));
        Paint(Aabb.FromCenter(pos + forward * (ctx.PlayerHalfM + 0.15f), NoseHalf), mask ? tint : new Color(240, 230, 210), mask, ctx);
        if (ctx.Memory.PhantomSwing)
            _primitives.DrawLine(pos, pos + new SimVec2(-forward.Y, forward.X) * 0.7f, 0.08f, mask ? tint : new Color(170, 90, 50));
        if (ctx.Memory.PhantomShot)
            _primitives.DrawLine(pos, pos + forward * 1.2f, 0.06f, mask ? tint : new Color(255, 236, 160));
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
                DrawCells(house, FloorColor, mask, ctx);
        }

        foreach (var collider in ctx.Colliders)
            Paint(collider.Bounds, WallColor, mask, ctx);

        foreach (var house in ctx.Houses)
        {
            if (house.Contains(ctx.PlayerPosition))
                continue;
            if (RoofHidden(house, ctx))
            {
                DrawOpenings(house, ctx, true, mask);
                continue;
            }

            DrawCells(house, RoofColor, mask, ctx);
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
        var ground = new Color(42, 40, 46);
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

                Paint(new Aabb(new SimVec2(x, y), new SimVec2(x + step, y + step)), inside ? FloorColor : ground, mask, ctx);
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
            Paint(opening.FloorStrip, FloorColor, mask, ctx);
        }
    }

    private static float DistanceToAabb(SimVec2 point, Aabb box)
    {
        var closest = new SimVec2(
            global::System.Math.Clamp(point.X, box.Min.X, box.Max.X),
            global::System.Math.Clamp(point.Y, box.Min.Y, box.Max.Y));
        return SimVec2.Distance(point, closest);
    }

    private void DrawCells(HouseView house, Color color, bool mask, RenderContext ctx) =>
        VisitCells(house, cell => Paint(cell, color, mask, ctx));

    private void Paint(Aabb box, Color color, bool mask, in RenderContext ctx)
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
                _primitives.DrawAabb(new Aabb(min, max), ApplyStage(color, stage));
            }
        }
    }

    private static Color ApplyStage(Color color, int stage) => stage switch
    {
        MemoryRules.Light => Color.Lerp(color, new Color(150, 148, 140), 0.45f),
        MemoryRules.Strong => Color.Lerp(color, new Color(90, 88, 84), 0.75f),
        MemoryRules.Silhouette => new Color(48, 46, 44),
        _ => color,
    };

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
