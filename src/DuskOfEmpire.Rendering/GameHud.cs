using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SimVec2 = System.Numerics.Vector2;

namespace DuskOfEmpire.Rendering;

public sealed class GameHud : IDisposable
{
    private readonly Texture2D _pixel;
    private readonly SpriteBatch _batch;

    public GameHud(GraphicsDevice device)
    {
        _pixel = new Texture2D(device, 1, 1);
        _pixel.SetData([Color.White]);
        _batch = new SpriteBatch(device);
    }

    public void Draw(
        int health,
        int healthMax,
        float noiseM,
        float noiseMaxM,
        SimVec2 player,
        SimVec2 noiseAt,
        float noiseHeading,
        bool noiseDirected,
        float capture,
        float captureNeed,
        int nodesCaptured,
        int waves,
        bool won,
        bool dead)
    {
        var device = _batch.GraphicsDevice;
        var width = device.Viewport.Width;
        var height = device.Viewport.Height;
        if (width <= 0 || height <= 0)
            return;

        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        DrawHealth(24, 24, health, healthMax);
        DrawNoise(24, 72, noiseM, noiseMaxM, player, noiseAt, noiseHeading, noiseDirected);
        DrawCapture(24, height - 56, capture, captureNeed, nodesCaptured, waves);
        if (won)
            DrawBanner(width, height, "WIN  R", new Color(196, 176, 96));
        else if (dead)
            DrawBanner(width, height, "DOWN  R", new Color(176, 72, 64));
        _batch.End();
    }

    public void Dispose()
    {
        _batch.Dispose();
        _pixel.Dispose();
    }

    private void DrawHealth(int x, int y, int health, int healthMax)
    {
        if (healthMax < 1)
            healthMax = 1;
        Fill(x, y, 220, 28, new Color(18, 16, 20, 200));
        var inner = 204;
        var fill = (int)(inner * (health < 0 ? 0 : health) / (float)healthMax);
        Fill(x + 8, y + 8, fill, 12, health * 3 <= healthMax ? new Color(168, 56, 48) : new Color(176, 148, 72));
        Glyphs(x + 228, y + 6, health.ToString(), new Color(220, 208, 180));
    }

    private void DrawNoise(
        int x,
        int y,
        float noiseM,
        float noiseMaxM,
        SimVec2 player,
        SimVec2 noiseAt,
        float noiseHeading,
        bool noiseDirected)
    {
        Fill(x, y, 220, 36, new Color(18, 16, 20, 200));
        var cap = noiseMaxM > 0.1f ? noiseMaxM : 1f;
        var share = noiseM / cap;
        if (share < 0f)
            share = 0f;
        if (share > 1f)
            share = 1f;
        Fill(x + 8, y + 22, (int)(140 * share), 8, new Color(168, 132, 64));
        Glyphs(x + 156, y + 6, ((int)MathF.Round(noiseM)).ToString(), new Color(220, 208, 180));

        var cx = x + 196;
        var cy = y + 18;
        Fill(cx - 2, cy - 2, 4, 4, new Color(220, 208, 180));
        var delta = noiseAt - player;
        float heading;
        if (delta.LengthSquared() > 0.16f)
            heading = MathF.Atan2(delta.Y, delta.X);
        else if (noiseDirected)
            heading = noiseHeading;
        else
            return;

        // screen Y grows down; world Y grows up
        var dx = MathF.Cos(heading);
        var dy = -MathF.Sin(heading);
        var len = 8f + 10f * share;
        DrawScreenLine(cx, cy, cx + dx * len, cy + dy * len, new Color(232, 196, 96));
    }

    private void DrawCapture(int x, int y, float capture, float captureNeed, int nodesCaptured, int waves)
    {
        Fill(x, y, 280, 32, new Color(18, 16, 20, 200));
        var need = captureNeed > 0.01f ? captureNeed : 1f;
        var share = capture / need;
        if (share < 0f)
            share = 0f;
        if (share > 1f)
            share = 1f;
        Fill(x + 8, y + 12, (int)(180 * share), 10, new Color(72, 112, 78));
        Glyphs(x + 196, y + 8, nodesCaptured.ToString() + "/3", new Color(220, 208, 180));
        Glyphs(x + 248, y + 8, waves.ToString(), new Color(168, 148, 112));
    }

    private void DrawBanner(int width, int height, string text, Color color)
    {
        var w = text.Length * 18 + 24;
        var x = (width - w) / 2;
        var y = height / 2 - 24;
        Fill(x, y, w, 48, new Color(12, 10, 14, 220));
        Glyphs(x + 12, y + 14, text, color, 3);
    }

    private void DrawScreenLine(float x0, float y0, float x1, float y1, Color color)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        var length = MathF.Sqrt(dx * dx + dy * dy);
        if (length < 0.001f)
            return;
        var angle = MathF.Atan2(dy, dx);
        _batch.Draw(_pixel, new Vector2(x0, y0), null, color, angle, Vector2.Zero, new Vector2(length, 2f), SpriteEffects.None, 0f);
    }

    private void Fill(int x, int y, int w, int h, Color color)
    {
        if (w <= 0 || h <= 0)
            return;
        _batch.Draw(_pixel, new Rectangle(x, y, w, h), color);
    }

    private void Glyphs(int x, int y, string text, Color color, int scale = 2)
    {
        var cursor = x;
        for (var i = 0; i < text.Length; i++)
        {
            DrawGlyph(cursor, y, text[i], color, scale);
            cursor += 6 * scale;
        }
    }

    private void DrawGlyph(int x, int y, char c, Color color, int scale)
    {
        var bits = Glyph(c);
        for (var row = 0; row < 7; row++)
        {
            var line = bits[row];
            for (var col = 0; col < 5; col++)
            {
                if (((line >> (4 - col)) & 1) == 0)
                    continue;
                Fill(x + col * scale, y + row * scale, scale, scale, color);
            }
        }
    }

    private static byte[] Glyph(char c) => c switch
    {
        '0' => [0b01110, 0b10001, 0b10011, 0b10101, 0b11001, 0b10001, 0b01110],
        '1' => [0b00100, 0b01100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110],
        '2' => [0b01110, 0b10001, 0b00001, 0b00010, 0b00100, 0b01000, 0b11111],
        '3' => [0b11110, 0b00001, 0b00001, 0b01110, 0b00001, 0b00001, 0b11110],
        '4' => [0b00010, 0b00110, 0b01010, 0b10010, 0b11111, 0b00010, 0b00010],
        '5' => [0b11111, 0b10000, 0b11110, 0b00001, 0b00001, 0b10001, 0b01110],
        '6' => [0b01110, 0b10000, 0b10000, 0b11110, 0b10001, 0b10001, 0b01110],
        '7' => [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b01000, 0b01000],
        '8' => [0b01110, 0b10001, 0b10001, 0b01110, 0b10001, 0b10001, 0b01110],
        '9' => [0b01110, 0b10001, 0b10001, 0b01111, 0b00001, 0b00001, 0b01110],
        '/' => [0b00001, 0b00010, 0b00010, 0b00100, 0b01000, 0b01000, 0b10000],
        'W' => [0b10001, 0b10001, 0b10001, 0b10101, 0b10101, 0b11011, 0b10001],
        'I' => [0b01110, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110],
        'N' => [0b10001, 0b11001, 0b10101, 0b10011, 0b10001, 0b10001, 0b10001],
        'D' => [0b11110, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b11110],
        'O' => [0b01110, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
        'R' => [0b11110, 0b10001, 0b10001, 0b11110, 0b10100, 0b10010, 0b10001],
        ' ' => [0, 0, 0, 0, 0, 0, 0],
        _ => [0b11111, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b11111],
    };
}
