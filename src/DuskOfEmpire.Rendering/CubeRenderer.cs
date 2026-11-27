using Microsoft.Xna.Framework;
using SimVec2 = System.Numerics.Vector2;
using Microsoft.Xna.Framework.Graphics;
using DuskOfEmpire.Core.Map;
using DuskOfEmpire.Core.Math;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Rendering;

public sealed class CubeRenderer : IRenderSystem, IDisposable
{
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

        _device.SetRenderTarget(_targets.Scene);
        _device.Clear(new Color(24, 22, 28));
        var view = _camera.View(_device.Viewport.Width, _device.Viewport.Height);
        _primitives.Begin(view);
        DrawQuarter(ctx);
        DrawSector(ctx);
        var half = new SimVec2(ctx.PlayerHalfM, ctx.PlayerHalfM);
        _primitives.DrawAabb(Aabb.FromCenter(ctx.PlayerPosition, half), new Color(196, 122, 58));
        var forward = new SimVec2(MathF.Cos(ctx.PlayerFacingRadians), MathF.Sin(ctx.PlayerFacingRadians));
        _primitives.DrawAabb(
            Aabb.FromCenter(ctx.PlayerPosition + forward * (ctx.PlayerHalfM + 0.15f), NoseHalf),
            new Color(240, 230, 210));
        // shortcut: the aim vector has no length; 1.5 m is only long enough to see it lag the cursor
        var aim = new SimVec2(MathF.Cos(ctx.PlayerAimRadians), MathF.Sin(ctx.PlayerAimRadians));
        _primitives.DrawLine(ctx.PlayerPosition, ctx.PlayerPosition + aim * 1.5f, 0.04f, new Color(220, 200, 140));
        if (ctx.ShowShot)
            _primitives.DrawLine(ctx.PlayerPosition, ctx.ShotTo, 0.08f, new Color(255, 236, 160));
        if (ctx.ShowKick)
            _primitives.DrawLine(ctx.PlayerPosition, ctx.KickTo, 0.1f, new Color(140, 180, 220));
        _primitives.End();

        ClearTarget(_targets.MemoryMask);
        ClearTarget(_targets.MemoryView);
        ClearTarget(_targets.Light);

        _device.SetRenderTarget(null);
        _primitives.DrawFullscreen(_targets.Scene);
    }

    public void Dispose()
    {
        _primitives.Dispose();
        _targets.Dispose();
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

    private void DrawQuarter(in RenderContext ctx)
    {
        foreach (var house in ctx.Houses)
        {
            if (house.Contains(ctx.PlayerPosition))
                DrawCells(house, FloorColor);
        }

        foreach (var collider in ctx.Colliders)
            _primitives.DrawAabb(collider.Bounds, WallColor);

        foreach (var house in ctx.Houses)
        {
            if (house.Contains(ctx.PlayerPosition))
                continue;
            if (RoofHidden(house, ctx))
            {
                DrawOpenings(house, ctx, true);
                continue;
            }

            DrawCells(house, RoofColor);
            if (Peeking(house, ctx))
                DrawOpenings(house, ctx, false);
        }

        DrawSight(ctx);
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

    private void DrawSight(in RenderContext ctx)
    {
        var radius = ctx.NearSightM;
        if (radius <= 0f)
            return;
        const float step = 0.25f;
        var origin = ctx.PlayerPosition;
        var ground = new Color(42, 40, 46);
        for (var y = origin.Y - radius; y < origin.Y + radius; y += step)
        {
            for (var x = origin.X - radius; x < origin.X + radius; x += step)
            {
                var center = new SimVec2(x + step * 0.5f, y + step * 0.5f);
                if (SimVec2.Distance(center, origin) > radius || WallBlocks(ctx, origin, center))
                    continue;
                var inside = false;
                foreach (var house in ctx.Houses)
                {
                    if (!house.Contains(center))
                        continue;
                    inside = true;
                    break;
                }

                _primitives.DrawAabb(
                    new Aabb(new SimVec2(x, y), new SimVec2(x + step, y + step)),
                    inside ? FloorColor : ground);
            }
        }
    }

    private void DrawOpenings(HouseView house, in RenderContext ctx, bool includeDoor)
    {
        foreach (var opening in house.Openings)
        {
            if (opening.Kind == "door" && !includeDoor)
                continue;
            if (opening.Kind is not ("window" or "gap" or "door"))
                continue;
            if (DistanceToAabb(ctx.PlayerPosition, opening.FloorStrip) > ctx.PeekRadiusM)
                continue;
            _primitives.DrawAabb(opening.FloorStrip, FloorColor);
        }
    }

    private static bool WallBlocks(in RenderContext ctx, SimVec2 from, SimVec2 to)
    {
        var delta = to - from;
        var length = delta.Length();
        if (length < 0.0001f)
            return false;
        var direction = delta / length;
        foreach (var collider in ctx.Colliders)
        {
            if (RayHits(collider.Bounds, from, direction, length))
                return true;
        }

        return false;
    }

    private static bool RayHits(Aabb box, SimVec2 origin, SimVec2 direction, float length)
    {
        var near = 0f;
        var far = length;
        if (!Slab(origin.X, direction.X, box.Min.X, box.Max.X, ref near, ref far))
            return false;
        if (!Slab(origin.Y, direction.Y, box.Min.Y, box.Max.Y, ref near, ref far))
            return false;
        return far >= 0f && near < length;
    }

    private static bool Slab(float origin, float direction, float min, float max, ref float near, ref float far)
    {
        if (MathF.Abs(direction) < 0.0000001f)
            return origin >= min && origin <= max;
        var a = (min - origin) / direction;
        var b = (max - origin) / direction;
        if (a > b)
            (a, b) = (b, a);
        near = MathF.Max(near, a);
        far = MathF.Min(far, b);
        return near <= far;
    }

    private static float DistanceToAabb(SimVec2 point, Aabb box)
    {
        var closest = new SimVec2(
            global::System.Math.Clamp(point.X, box.Min.X, box.Max.X),
            global::System.Math.Clamp(point.Y, box.Min.Y, box.Max.Y));
        return SimVec2.Distance(point, closest);
    }

    private void DrawCells(HouseView house, Color color) =>
        VisitCells(house, cell => _primitives.DrawAabb(cell, color));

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
