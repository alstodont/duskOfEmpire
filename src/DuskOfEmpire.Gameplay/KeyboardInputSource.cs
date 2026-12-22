using Microsoft.Xna.Framework.Input;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Sim;
using SimVec2 = System.Numerics.Vector2;

namespace DuskOfEmpire.Gameplay;

public sealed class KeyboardInputSource : IInputSource
{
    static KeyboardInputSource()
    {
        var src = new KeyboardInputSource();
        src.Keep(true);
        if (!src.Current.Fire)
            throw new InvalidOperationException("a click between ticks was dropped");
        src.Spent();
        src.Keep(false);
        if (src.Current.Fire)
            throw new InvalidOperationException("a spent click fired again");
    }

    private KeyboardState _keys;
    private MouseState _mouse;
    private bool _fire;
    private bool _kick;
    private bool _primary;
    private bool _secondary;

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
        _fire |= Edge(prefs.FireButton, keys, mouse);
        _kick |= Edge(prefs.KickKey, keys, mouse);
        _primary |= Edge(prefs.PrimaryKey, keys, mouse);
        _secondary |= Edge(prefs.SecondaryKey, keys, mouse);
        Current = new InputFrame(move, aimWorld, _fire, _kick, _primary, _secondary);
        _keys = keys;
        _mouse = mouse;
    }

    public void Spent()
    {
        _fire = false;
        _kick = false;
        _primary = false;
        _secondary = false;
    }

    private void Keep(bool edge)
    {
        _fire |= edge;
        Current = new InputFrame(default, default, _fire, false, false, false);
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
