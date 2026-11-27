using ImGuiNET;
using Microsoft.Xna.Framework;
using Monogame.Imgui.Renderer;
using DuskOfEmpire.Core.Config;

namespace DuskOfEmpire.Debug;

public sealed class DebugOverlay
{
    private readonly Game _game;
    private readonly ImGuiRenderer _imgui;

    public DebugOverlay(Game game)
    {
        _game = game;
        _imgui = new ImGuiRenderer(game);
        _imgui.RebuildFontAtlas();
    }

    public void Draw(
        GameTime time,
        int tick,
        string version,
        IClientPrefs prefs,
        IMatchConfig match,
        MemorySection memory,
        string weapon,
        Action reloadClientPrefs,
        Action placePhantom,
        Action placeZombie,
        Action placeWomb,
        Action placeHerder)
    {
        _imgui.BeforeLayout(_game, time);
        ImGui.Begin("duskOfEmpire");
        ImGui.Text($"FPS {ImGui.GetIO().Framerate:0}");
        ImGui.Text($"version {version}");
        ImGui.Text($"tick {tick} @ 30 Hz");
        ImGui.Text($"weapon {weapon}");
        ImGui.Text($"friendly fire {match.FriendlyFirePct}%");
        ImGui.Text($"volume {prefs.Volume:0.00}");
        ImGui.Text($"mouse {prefs.MouseSensitivity:0.00}");
        ImGui.Text($"brightness {prefs.Brightness:0.00}");
        ImGui.Text($"post {prefs.PostEffectQuality}");
        Slider("memory clear", () => memory.MemoryClearSec, value => memory.MemoryClearSec = value);
        Slider("memory light", () => memory.MemoryLightSec, value => memory.MemoryLightSec = value);
        Slider("memory strong", () => memory.MemoryStrongSec, value => memory.MemoryStrongSec = value);
        Slider("memory silhouette", () => memory.MemorySilhouetteSec, value => memory.MemorySilhouetteSec = value);
        Slider("class shift", () => memory.MemoryClassShiftSec, value => memory.MemoryClassShiftSec = value);
        ImGui.Text("class shift applied 0");
        if (ImGui.Button("reload client prefs"))
            reloadClientPrefs();
        if (ImGui.Button("place phantom"))
            placePhantom();
        if (ImGui.Button("place zombie"))
            placeZombie();
        if (ImGui.Button("place womb"))
            placeWomb();
        if (ImGui.Button("place herder"))
            placeHerder();
        ImGui.End();
        _imgui.AfterLayout();
    }

    private static void Slider(string label, Func<float> read, Action<float> write)
    {
        var value = read();
        if (ImGui.SliderFloat(label, ref value, 0f, 120f))
            write(value);
    }
}
