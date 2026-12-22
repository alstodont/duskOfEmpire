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
    private readonly List<Birth> _births = new();

    public HordeSystem(IMatchConfig match, HordeBoard board)
    {
        _match = match;
        _board = board;
    }

    public void Update(in SimContext ctx)
    {
        var horde = _match.Snapshot.Horde;
        var player = ctx.World.Get<Pose>(ctx.Player).Position;
        var zone = new Vector2(horde.CaptureX, horde.CaptureY);
        var inside = Vector2.Distance(player, zone) <= horde.CaptureRadiusM
            && !ctx.World.Get<Vital>(ctx.Player).Gone;
        _board.PlayerInside = inside;

        if (inside)
        {
            if (!_board.Started)
            {
                _board.Started = true;
                SpawnWave(ctx, horde, zone, player, horde.Wave1Count);
                _board.Waves = 1;
                _board.Gap = 0f;
            }

            if (horde.CaptureSec > 0f && _board.Progress < horde.CaptureSec)
                _board.Progress = MathF.Min(horde.CaptureSec, _board.Progress + ctx.FixedDt);
        }

        if (!_board.Started || _board.Waves >= 2)
            return;

        _board.Gap += ctx.FixedDt;
        if (_board.Gap < horde.WaveGapSec)
            return;
        SpawnWave(ctx, horde, zone, player, horde.Wave2Count);
        _board.Waves = 2;
    }

    private void SpawnWave(in SimContext ctx, HordeSection horde, Vector2 zone, Vector2 player, int count)
    {
        if (count <= 0)
            return;
        _births.Clear();
        var walls = ctx.Walls ?? Array.Empty<ICollider>();
        for (var i = 0; i < count; i++)
        {
            var point = PickSpawn(horde, zone, player, walls, i, count);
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
        Vector2 player,
        IReadOnlyList<ICollider> walls,
        int index,
        int count)
    {
        var radius = horde.WaveSpawnM > 1f ? horde.WaveSpawnM : 14f;
        var start = index * (MathF.PI * 2f / Math.Max(count, 1));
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
