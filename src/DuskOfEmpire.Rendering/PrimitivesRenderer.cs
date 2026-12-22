using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DuskOfEmpire.Core.Math;
using SimVec2 = System.Numerics.Vector2;
using XnaVec2 = Microsoft.Xna.Framework.Vector2;

namespace DuskOfEmpire.Rendering;

public sealed class PrimitivesRenderer : IDisposable
{
    private readonly Texture2D _pixel;
    private readonly SpriteBatch _batch;

    public PrimitivesRenderer(GraphicsDevice device)
    {
        _pixel = new Texture2D(device, 1, 1);
        _pixel.SetData([Color.White]);
        _batch = new SpriteBatch(device);
    }

    public void Begin(Matrix view, BlendState? blend = null)
    {
        // The camera scale is negative on Y. The sprite pass puts the cull back, so set it after Begin.
        _batch.Begin(
            SpriteSortMode.Immediate,
            blend ?? BlendState.AlphaBlend,
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view);
        _batch.GraphicsDevice.RasterizerState = RasterizerState.CullNone;
    }

    public void DrawAabb(Aabb box, Color color)
    {
        var position = new XnaVec2(box.Min.X, box.Min.Y);
        var scale = new XnaVec2(box.Max.X - box.Min.X, box.Max.Y - box.Min.Y);
        _batch.Draw(_pixel, position, null, color, 0f, XnaVec2.Zero, scale, SpriteEffects.None, 0f);
    }

    public void DrawTexture(Texture2D texture, Aabb box, Rectangle source, Color color)
    {
        var w = box.Max.X - box.Min.X;
        var h = box.Max.Y - box.Min.Y;
        if (w <= 0f || h <= 0f || source.Width <= 0 || source.Height <= 0)
            return;
        _batch.Draw(
            texture,
            new XnaVec2(box.Min.X, box.Min.Y),
            source,
            color,
            0f,
            XnaVec2.Zero,
            new XnaVec2(w / source.Width, h / source.Height),
            SpriteEffects.None,
            0f);
    }

    public void DrawLine(SimVec2 from, SimVec2 to, float thickness, Color color)
    {
        var delta = to - from;
        var length = delta.Length();
        if (length < 0.0001f)
            return;
        var angle = MathF.Atan2(delta.Y, delta.X);
        _batch.Draw(
            _pixel,
            new XnaVec2(from.X, from.Y),
            null,
            color,
            angle,
            XnaVec2.Zero,
            new XnaVec2(length, thickness),
            SpriteEffects.None,
            0f);
    }

    public void End() => _batch.End();

    public void DrawFullscreen(Texture2D texture, Effect? effect = null, BlendState? blend = null)
    {
        _batch.Begin(blendState: blend ?? BlendState.Opaque, samplerState: SamplerState.PointClamp, effect: effect);
        _batch.Draw(texture, texture.GraphicsDevice.Viewport.Bounds, Color.White);
        _batch.End();
    }

    public void Dispose()
    {
        _batch.Dispose();
        _pixel.Dispose();
    }
}
