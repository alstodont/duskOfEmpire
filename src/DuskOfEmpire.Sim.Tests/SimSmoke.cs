using System.Numerics;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Map;
using DuskOfEmpire.Core.Math;
using DuskOfEmpire.Core.Sim;
using DuskOfEmpire.Perception;
using DuskOfEmpire.Sim;
using Xunit;

namespace DuskOfEmpire.Sim.Tests;

public sealed class SimSmoke
{
    [Fact]
    public void Disk_around_the_player_is_written()
    {
        _ = new ClientMemory();
    }

    [Fact]
    public void Zombie_closes_and_hits()
    {
        using var host = World();
        host.Place(NpcKind.Zombie);
        var start = One(host, NpcKind.Zombie).Position;
        Step(host, 30);
        var moved = One(host, NpcKind.Zombie).Position;
        Assert.True(Vector2.Distance(moved, host.PlayerPose.Position) < Vector2.Distance(start, host.PlayerPose.Position));

        var hurt = false;
        for (var i = 0; i < 30 * 8 && !hurt; i++)
        {
            Step(host, 1);
            hurt = host.PlayerVital.Health < NpcRules.PlayerHealth;
        }

        Assert.True(hurt);
    }

    [Fact]
    public void Ray_hurts_the_zombie()
    {
        using var host = World();
        host.Place(NpcKind.Zombie);
        var zombie = One(host, NpcKind.Zombie).Position;
        var before = host.HealthOf(NpcKind.Zombie);
        host.Input = new InputFrame(Vector2.Zero, zombie, fire: true);
        Step(host, 1);
        host.Input = new InputFrame(Vector2.Zero, zombie);
        Step(host, 30);
        Assert.True(host.HealthOf(NpcKind.Zombie) < before);
    }

    [Fact]
    public void Ray_stops_at_stance_range()
    {
        using var host = World();
        var aim = host.PlayerPose.Position + new Vector2(20f, 0f);
        host.Input = new InputFrame(Vector2.Zero, aim, fire: true);
        Step(host, 1);
        host.Input = new InputFrame(Vector2.Zero, aim);
        Step(host, 12);
        Assert.False(host.PlayerArms.ShotFlying);
        var traveled = Vector2.Distance(host.PlayerArms.ShotFrom, host.PlayerArms.ShotTo);
        Assert.True(traveled <= host.Match.StanceRangeM + 0.05f);
        Assert.True(traveled >= host.Match.StanceRangeM - 0.05f);
    }

    [Fact]
    public void Ray_does_not_hurt_beyond_stance()
    {
        using var host = World();
        host.Place(NpcKind.Zombie);
        var before = host.HealthOf(NpcKind.Zombie);
        for (var i = 0; i < 60; i++)
        {
            var zombie = One(host, NpcKind.Zombie).Position;
            host.Input = new InputFrame(new Vector2(-1f, 0f), zombie);
            Step(host, 1);
        }

        var far = One(host, NpcKind.Zombie).Position;
        Assert.True(Vector2.Distance(far, host.PlayerPose.Position) > host.Match.StanceRangeM + 0.5f);
        host.Input = new InputFrame(Vector2.Zero, far, fire: true);
        Step(host, 1);
        host.Input = new InputFrame(Vector2.Zero, far);
        Step(host, 12);
        Assert.Equal(before, host.HealthOf(NpcKind.Zombie));
    }

    [Fact]
    public void Restart_restores_the_attempt()
    {
        using var host = World();
        host.Place(NpcKind.Zombie);
        var gone = false;
        for (var i = 0; i < 30 * 40 && !gone; i++)
        {
            Step(host, 1);
            gone = host.PlayerVital.Gone;
        }

        Assert.True(gone);
        Assert.NotEmpty(host.Bodies);
        host.Restart();
        Assert.False(host.PlayerVital.Gone);
        Assert.Equal(NpcRules.PlayerHealth, host.PlayerVital.Health);
        Assert.Empty(host.Bodies);
        Assert.Equal(0, host.TickIndex);
        Assert.Equal(new Vector2(100f, 100f), host.PlayerPose.Position);
    }

    [Fact]
    public void Step_keeps_the_previous_pose()
    {
        using var host = World();
        var before = host.PlayerPose;
        host.Input = new InputFrame(new Vector2(1f, 0f), before.Position + new Vector2(4f, 0f));
        Step(host, 1);
        Assert.Equal(before.Position, host.PreviousPlayerPose.Position);
        Assert.NotEqual(before.Position, host.PlayerPose.Position);
    }

    [Fact]
    public void Quiet_walk_and_shot_split_the_fight()
    {
        using var quiet = Quarter();
        var quietStarts = Spots(quiet, NpcKind.Zombie);
        for (var i = 0; i < 45; i++)
        {
            quiet.Input = new InputFrame(new Vector2(1f, 0f), quiet.PlayerPose.Position + new Vector2(4f, 0f));
            Step(quiet, 1);
        }

        var quietMoved = Drift(quiet, NpcKind.Zombie, quietStarts);
        Assert.True(quietMoved < 0.4f);

        using var loud = Quarter();
        var loudStarts = Spots(loud, NpcKind.Zombie);
        var aim = loud.PlayerPose.Position + new Vector2(0f, 4f);
        var fired = false;
        for (var i = 0; i < 30 && !fired; i++)
        {
            loud.Input = new InputFrame(Vector2.Zero, aim, fire: true);
            Step(loud, 1);
            fired = loud.PlayerArms.ShowShot || loud.LastNoiseRadiusM >= loud.Match.Snapshot.Noise.ShotRadiusM - 0.01f;
        }

        Assert.True(fired);
        loud.Input = new InputFrame(Vector2.Zero, aim);
        Step(loud, 90);
        var loudMoved = Drift(loud, NpcKind.Zombie, loudStarts);
        Assert.True(loudMoved > 0.8f);
        Assert.True(loudMoved > quietMoved + 0.5f);
    }

    [Fact]
    public void Leave_and_return_does_not_repeat_waves()
    {
        using var host = Quarter();
        Assert.Equal(0, host.WavesLaunched);
        host.Input = new InputFrame(new Vector2(0f, 1f), host.PlayerPose.Position + new Vector2(0f, 4f));
        for (var i = 0; i < 40 && !host.CaptureStarted; i++)
            Step(host, 1);
        Assert.True(host.CaptureStarted);
        Assert.Equal(1, host.WavesLaunched);
        var afterFirst = host.Count(NpcKind.Zombie);

        host.Input = new InputFrame(new Vector2(0f, -1f), host.PlayerPose.Position + new Vector2(0f, -4f));
        for (var i = 0; i < 40 && host.PlayerInCapture; i++)
            Step(host, 1);
        Assert.False(host.PlayerInCapture);
        var paused = host.CaptureProgress;

        host.Input = new InputFrame(new Vector2(0f, 1f), host.PlayerPose.Position + new Vector2(0f, 4f));
        for (var i = 0; i < 40 && !host.PlayerInCapture; i++)
            Step(host, 1);
        Assert.True(host.PlayerInCapture);
        Assert.Equal(1, host.WavesLaunched);
        Assert.True(host.CaptureProgress >= paused);
        Assert.True(host.Count(NpcKind.Zombie) <= afterFirst + host.Match.Snapshot.Horde.Wave2Count + 1);

        Step(host, (int)(host.Match.Snapshot.Horde.WaveGapSec * host.TickRate) + 2);
        Assert.Equal(2, host.WavesLaunched);
        var afterSecond = host.Count(NpcKind.Zombie);
        host.Input = new InputFrame(new Vector2(0f, -1f), host.PlayerPose.Position);
        Step(host, 30);
        host.Input = new InputFrame(new Vector2(0f, 1f), host.PlayerPose.Position);
        Step(host, 30);
        Assert.Equal(2, host.WavesLaunched);
        Assert.Equal(afterSecond, host.Count(NpcKind.Zombie));
    }

    [Fact]
    public void Phantom_does_not_change_host_health()
    {
        using var host = World();
        var match = host.Match;
        var memory = new ClientMemory();
        var before = host.PlayerVital.Health;
        memory.Advance(
            0.016f,
            host.PlayerPose.Position,
            0f,
            match,
            Array.Empty<ICollider>(),
            Array.Empty<HouseView>(),
            1f,
            Array.Empty<Aabb>(),
            Array.Empty<NpcView>(),
            false,
            default,
            default);
        memory.PlacePhantom();
        Assert.True(memory.HasPhantom);
        memory.Advance(
            0.2f,
            host.PlayerPose.Position,
            0f,
            match,
            Array.Empty<ICollider>(),
            Array.Empty<HouseView>(),
            1f,
            Array.Empty<Aabb>(),
            Array.Empty<NpcView>(),
            false,
            default,
            default);
        Step(host, 10);
        Assert.Equal(before, host.PlayerVital.Health);
        Assert.Empty(host.Bodies);
        memory.Advance(
            0.016f,
            memory.PhantomPosition,
            0f,
            match,
            Array.Empty<ICollider>(),
            Array.Empty<HouseView>(),
            1f,
            Array.Empty<Aabb>(),
            Array.Empty<NpcView>(),
            false,
            default,
            default);
        Assert.False(memory.HasPhantom);
    }

    [Fact]
    public void Restart_clears_capture_waves_and_noise()
    {
        using var host = Quarter();
        host.Input = new InputFrame(new Vector2(0f, 1f), host.PlayerPose.Position + new Vector2(0f, 4f));
        for (var i = 0; i < 40 && !host.CaptureStarted; i++)
            Step(host, 1);
        host.Input = new InputFrame(Vector2.Zero, host.PlayerPose.Position + new Vector2(0f, 4f), fire: true);
        Step(host, 8);
        Assert.True(host.CaptureStarted);
        Assert.True(host.WavesLaunched >= 1);
        host.Restart();
        Assert.False(host.CaptureStarted);
        Assert.Equal(0, host.WavesLaunched);
        Assert.Equal(0f, host.CaptureProgress);
        Assert.Equal(0f, host.LastNoiseRadiusM);
        Assert.Equal(host.Match.Snapshot.Horde.CoverCount, host.Count(NpcKind.Zombie));
        var memory = new ClientMemory();
        memory.PlacePhantom();
        memory.Reset();
        Assert.False(memory.HasPhantom);
    }

    [Fact]
    public void Memory_reset_forgets_the_attempt()
    {
        var match = new MatchConfig(new GameConfig());
        var memory = new ClientMemory();
        memory.Advance(
            0.016f,
            Vector2.Zero,
            0f,
            match,
            Array.Empty<ICollider>(),
            Array.Empty<HouseView>(),
            1f,
            Array.Empty<Aabb>(),
            Array.Empty<NpcView>(),
            false,
            default,
            default);
        Assert.NotEmpty(memory.Visited);
        memory.Reset();
        Assert.Empty(memory.Visited);
        Assert.False(memory.HasPhantom);
        memory.Advance(
            0.016f,
            new Vector2(-30f, -30f),
            MathF.PI,
            match,
            Array.Empty<ICollider>(),
            Array.Empty<HouseView>(),
            1f,
            Array.Empty<Aabb>(),
            Array.Empty<NpcView>(),
            false,
            default,
            default);
        Assert.Equal(MemoryRules.Unseen, memory.StageAt(new Vector2(2f, 0f)));
    }

    private static HostWorld World()
    {
        var map = new MapData { Spawn = new Vector2(100f, 100f), Colliders = Array.Empty<ICollider>() };
        return new HostWorld(new MatchConfig(new GameConfig()), map);
    }

    private static HostWorld Quarter()
    {
        var map = new MapData { Spawn = new Vector2(6f, -2f), Colliders = Array.Empty<ICollider>() };
        return new HostWorld(new MatchConfig(new GameConfig()), map);
    }

    private static List<Vector2> Spots(HostWorld host, NpcKind kind)
    {
        var spots = new List<Vector2>();
        foreach (var body in host.Bodies)
        {
            if (body.Kind == kind)
                spots.Add(body.Position);
        }

        return spots;
    }

    private static float Drift(HostWorld host, NpcKind kind, List<Vector2> starts)
    {
        var now = Spots(host, kind);
        var moved = 0f;
        var n = now.Count < starts.Count ? now.Count : starts.Count;
        for (var i = 0; i < n; i++)
        {
            var best = float.MaxValue;
            for (var s = 0; s < starts.Count; s++)
            {
                var distance = Vector2.Distance(now[i], starts[s]);
                if (distance < best)
                    best = distance;
            }

            if (best > moved)
                moved = best;
        }

        return moved;
    }

    private static Vector2 Nearest(HostWorld host, NpcKind kind)
    {
        var best = float.MaxValue;
        var point = Vector2.Zero;
        var found = false;
        foreach (var body in host.Bodies)
        {
            if (body.Kind != kind)
                continue;
            var distance = Vector2.DistanceSquared(body.Position, host.PlayerPose.Position);
            if (distance >= best)
                continue;
            best = distance;
            point = body.Position;
            found = true;
        }

        if (!found)
            throw new InvalidOperationException("the body was not on the quarter");
        return point;
    }

    private static void Step(HostWorld host, int ticks)
    {
        var dt = 1f / host.TickRate;
        for (var i = 0; i < ticks; i++)
        {
            host.BeginFrame();
            host.Step(dt);
        }
    }

    private static NpcView One(HostWorld host, NpcKind kind)
    {
        foreach (var body in host.Bodies)
        {
            if (body.Kind == kind)
                return body;
        }

        throw new InvalidOperationException("the body was not on the quarter");
    }
}
