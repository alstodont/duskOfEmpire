using System.Numerics;
using Arch.Core;
using Arch.Core.Extensions;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Map;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Sim.Systems;

internal sealed class HordeSystem : ISimSystem
{
    private readonly IMatchConfig _match;
    private readonly HordeBoard _board;
    private readonly CueBoard? _cues;
    private readonly List<Birth> _births = new();

    public HordeSystem(IMatchConfig match, HordeBoard board, CueBoard? cues = null)
    {
        _match = match;
        _board = board;
        _cues = cues;
    }

    public void Update(in SimContext ctx)
    {
        var horde = _match.Snapshot.Horde;
        var player = ctx.World.Get<Pose>(ctx.Player).Position;
        var gone = ctx.World.Get<Vital>(ctx.Player).Gone;
        _board.Active = ActiveIndex();
        var zone = Center(horde, _board.Active);
        var inside = !gone
            && !_board.Won
            && Vector2.Distance(player, zone) <= horde.CaptureRadiusM;
        _board.PlayerInside = inside;

        if (inside)
        {
            var node = _board.Nodes[_board.Active];
            if (!node.Started)
            {
                node.Started = true;
                SpawnWave(ctx, horde, _board.Active, zone, player, WaveCount(horde, _board.Active, 0));
                node.Waves = 1;
                node.Gap = 0f;
                if (_board.Active == 1 && !_board.WombPlaced)
                {
                    NpcSpawn.Create(ctx.World, NpcKind.Womb, new Vector2(horde.WombX, horde.WombY), 0f, default);
                    _board.WombPlaced = true;
                }
            }

            var need = CaptureNeed(horde, _board.Active);
            if (need > 0f && node.Progress < need)
                node.Progress = MathF.Min(need, node.Progress + ctx.FixedDt);
            if (need > 0f && node.Progress >= need && !node.Captured)
            {
                node.Captured = true;
                _cues?.Add(CueKind.Capture);
                if (_board.CapturedCount >= _board.Nodes.Length)
                    _board.Won = true;
            }
        }

        if (gone)
            return;

        for (var i = 0; i < _board.Nodes.Length; i++)
        {
            var node = _board.Nodes[i];
            var waves = WaveTotal(i);
            if (!node.Started || node.Waves >= waves)
                continue;
            node.Gap += ctx.FixedDt;
            if (node.Gap < horde.WaveGapSec)
                continue;
            node.Gap = 0f;
            var next = node.Waves;
            var at = Center(horde, i);
            SpawnWave(ctx, horde, i, at, player, WaveCount(horde, i, next));
            node.Waves = next + 1;
            if (i == 2 && node.Waves >= 3 && !_board.StalkerPlaced)
            {
                NpcSpawn.Create(ctx.World, NpcKind.Stalker, new Vector2(horde.StalkerX, horde.StalkerY), 0f, default);
                _board.StalkerPlaced = true;
            }
        }
    }

    private int ActiveIndex()
    {
        for (var i = 0; i < _board.Nodes.Length; i++)
        {
            if (!_board.Nodes[i].Captured)
                return i;
        }

        return _board.Nodes.Length - 1;
    }

    private static int WaveTotal(int node) => node == 2 ? 3 : 2;

    private static float CaptureNeed(HordeSection horde, int node) =>
        node == 2 && horde.Node3CaptureSec > 0f ? horde.Node3CaptureSec : horde.CaptureSec;

    private static Vector2 Center(HordeSection horde, int node) => node switch
    {
        1 => new Vector2(horde.Node2X, horde.Node2Y),
        2 => new Vector2(horde.Node3X, horde.Node3Y),
        _ => new Vector2(horde.CaptureX, horde.CaptureY),
    };

    private static Vector2 Approach(HordeSection horde, int node) => node switch
    {
        1 => new Vector2(horde.Node2FromX, horde.Node2FromY),
        2 => new Vector2(horde.Node3FromX, horde.Node3FromY),
        _ => new Vector2(horde.Node1FromX, horde.Node1FromY),
    };

    private static int WaveCount(HordeSection horde, int node, int wave) => (node, wave) switch
    {
        (0, 0) => horde.Wave1Count,
        (0, _) => horde.Wave2Count,
        (1, 0) => horde.Node2Wave1Count,
        (1, _) => horde.Node2Wave2Count,
        (2, 0) => horde.Node3Wave1Count,
        (2, 1) => horde.Node3Wave2Count,
        _ => horde.Node3Wave3Count,
    };

    private void SpawnWave(in SimContext ctx, HordeSection horde, int node, Vector2 zone, Vector2 player, int count)
    {
        if (count <= 0)
            return;
        _births.Clear();
        var walls = ctx.Walls ?? Array.Empty<ICollider>();
        var from = Approach(horde, node);
        for (var i = 0; i < count; i++)
        {
            var point = PickSpawn(horde, zone, from, player, walls, i, count);
            var delta = zone - point;
            var facing = delta.LengthSquared() < 0.0001f ? 0f : MathF.Atan2(delta.Y, delta.X);
            _births.Add(new Birth(point, facing));
        }

        for (var i = 0; i < _births.Count; i++)
        {
            var birth = _births[i];
            var entity = NpcSpawn.Create(ctx.World, NpcKind.Zombie, birth.Position, birth.Facing, default);
            ref var npc = ref ctx.World.Get<Npc>(entity);
            npc.Horde = true;
            npc.Alert = NoiseRules.Hunt;
            npc.LastHeard = zone;
        }
    }

    private static Vector2 PickSpawn(
        HordeSection horde,
        Vector2 zone,
        Vector2 from,
        Vector2 player,
        IReadOnlyList<ICollider> walls,
        int index,
        int count)
    {
        var radius = horde.WaveSpawnM > 1f ? horde.WaveSpawnM : 14f;
        var toward = from - zone;
        var basis = toward.LengthSquared() < 0.0001f ? 0f : MathF.Atan2(toward.Y, toward.X);
        var start = basis + index * (MathF.PI * 2f / Math.Max(count, 1));
        for (var n = 0; n < 12; n++)
        {
            var angle = start + n * 0.45f;
            var point = zone + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            if (Sight.Blocked(player, point, walls))
                return point;
            if (Vector2.Distance(player, point) > 9f)
                return point;
        }

        // shortcut: if every ring point is seen, the body still stands off the pad
        var fallback = start + MathF.PI;
        return zone + new Vector2(MathF.Cos(fallback), MathF.Sin(fallback)) * (radius + 2f);
    }

    private readonly record struct Birth(Vector2 Position, float Facing);
}
