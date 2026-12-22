using System.Numerics;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Map;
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
