using ImGuiNET;
using Microsoft.Xna.Framework;
using Monogame.Imgui.Renderer;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Ecs;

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
        int health,
        float noiseM,
        int waves,
        float capture,
        Action reloadClientPrefs,
        Action placePhantom,
        Action<NpcKind> place)
    {
        _imgui.BeforeLayout(_game, time);
        ImGui.Begin("duskOfEmpire");
        ImGui.Text($"FPS {ImGui.GetIO().Framerate:0}");
        ImGui.Text($"version {version}");
        ImGui.Text($"tick {tick} @ 30 Hz");
        ImGui.Text($"weapon {weapon}");
        ImGui.Text($"hp {health}");
        ImGui.Text($"noise {noiseM:0.0} m");
        ImGui.Text($"waves {waves} capture {capture:0.0}");
        ImGui.Text($"friendly fire {match.FriendlyFirePct}%");
        ImGui.Text($"volume {prefs.Volume:0.00}");
        ImGui.Text($"mouse {prefs.MouseSensitivity:0.00}");
        ImGui.Text($"brightness {prefs.Brightness:0.00}");
        ImGui.Text($"post {prefs.PostEffectQuality}");
        Slider("memory 1", () => memory.MemoryClearSec, value => memory.MemoryClearSec = value);
        Slider("memory 2", () => memory.MemoryLightSec, value => memory.MemoryLightSec = value);
        Slider("memory 3", () => memory.MemoryStrongSec, value => memory.MemoryStrongSec = value);
        Slider("tank shift", () => memory.MemoryClassShiftSec, value => memory.MemoryClassShiftSec = value);
        ImGui.Text("class shift applied 0");
        if (ImGui.Button("reload client prefs"))
            reloadClientPrefs();
        if (ImGui.Button("place phantom"))
            placePhantom();
        if (ImGui.Button("place zombie"))
            place(NpcKind.Zombie);
        if (ImGui.Button("place womb"))
            place(NpcKind.Womb);
        if (ImGui.Button("place herder"))
            place(NpcKind.Herder);
        if (ImGui.Button("place wailer"))
            place(NpcKind.Wailer);
        if (ImGui.Button("place roaming wailer"))
            place(NpcKind.RoamingWailer);
        if (ImGui.Button("place barrel"))
            place(NpcKind.Barrel);
        if (ImGui.Button("place beast"))
            place(NpcKind.Beast);
        if (ImGui.Button("place modest"))
            place(NpcKind.Modest);
        if (ImGui.Button("place stalker"))
            place(NpcKind.Stalker);
        if (ImGui.Button("place hunter"))
            place(NpcKind.Hunter);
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
