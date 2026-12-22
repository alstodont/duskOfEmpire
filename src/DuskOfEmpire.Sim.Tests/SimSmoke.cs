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
