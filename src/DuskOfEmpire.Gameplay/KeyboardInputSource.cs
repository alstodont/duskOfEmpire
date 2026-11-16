using Microsoft.Xna.Framework.Input;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Sim;
using SimVec2 = System.Numerics.Vector2;

namespace DuskOfEmpire.Gameplay;

public sealed class KeyboardInputSource : IInputSource
{
    private KeyboardState _keys;
    private MouseState _mouse;

    public InputFrame Current { get; private set; }

    public void Sample(SimVec2 aimWorld, IClientPrefs prefs)
    {
        var keys = Keyboard.GetState();
        var mouse = Mouse.GetState();
        var move = SimVec2.Zero;
        if (keys.IsKeyDown(Keys.W))
            move.Y += 1f;
        if (keys.IsKeyDown(Keys.S))
            move.Y -= 1f;
        if (keys.IsKeyDown(Keys.D))
            move.X += 1f;
        if (keys.IsKeyDown(Keys.A))
            move.X -= 1f;
        Current = new InputFrame(
            move,
            aimWorld,
            Edge(prefs.FireButton, keys, mouse),
            Edge(prefs.KickKey, keys, mouse),
            Edge(prefs.PrimaryKey, keys, mouse),
            Edge(prefs.SecondaryKey, keys, mouse));
        _keys = keys;
        _mouse = mouse;
    }

    private bool Edge(string name, KeyboardState keys, MouseState mouse) =>
        Down(name, keys, mouse) && !Down(name, _keys, _mouse);

    private static bool Down(string name, KeyboardState keys, MouseState mouse)
    {
        if (name.Equals("MouseLeft", StringComparison.OrdinalIgnoreCase))
            return mouse.LeftButton == ButtonState.Pressed;
        if (name.Equals("MouseRight", StringComparison.OrdinalIgnoreCase))
            return mouse.RightButton == ButtonState.Pressed;
        if (name.Equals("MouseMiddle", StringComparison.OrdinalIgnoreCase))
            return mouse.MiddleButton == ButtonState.Pressed;
        if (name.Equals("1", StringComparison.OrdinalIgnoreCase))
            name = "D1";
        if (name.Equals("2", StringComparison.OrdinalIgnoreCase))
            name = "D2";
        if (!Enum.TryParse<Keys>(name, true, out var key))
            throw new InvalidDataException($"unknown button {name}");
        return keys.IsKeyDown(key);
    }
}
