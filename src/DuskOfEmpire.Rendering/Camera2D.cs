using Microsoft.Xna.Framework;
using SimVec2 = System.Numerics.Vector2;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Rendering;

public sealed class Camera2D
{
    public Vector2 Position;
    public float ViewSpanM = FrameRules.ViewSpanM;

    static Camera2D()
    {
        var camera = new Camera2D { Position = new Vector2(3f, 5f) };
        var world = camera.ScreenToWorld(new Vector2(100f, 80f), 200, 160);
        if (MathF.Abs(world.X - 3f) > 0.02f || MathF.Abs(world.Y - 5f) > 0.02f)
            throw new InvalidOperationException("the cursor missed the aim point");
    }

    public Matrix View(int screenWidth, int screenHeight)
    {
        var pixelsPerUnit = MathF.Min(screenWidth, screenHeight) / ViewSpanM;
        return Matrix.CreateTranslation(-Position.X, -Position.Y, 0f)
            * Matrix.CreateScale(pixelsPerUnit, -pixelsPerUnit, 1f)
            * Matrix.CreateTranslation(screenWidth * 0.5f, screenHeight * 0.5f, 0f);
    }

    public void LookAt(SimVec2 world) => Position = new Vector2(world.X, world.Y);

    public SimVec2 ScreenToWorld(Vector2 screen, int screenWidth, int screenHeight)
    {
        var world = Vector2.Transform(screen, Matrix.Invert(View(screenWidth, screenHeight)));
        return new SimVec2(world.X, world.Y);
    }
}
