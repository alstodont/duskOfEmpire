using System.Numerics;
using Arch.Core;
using Arch.Core.Extensions;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Sim;

internal static class NpcSpawn
{
    private static int _placed;

    public static Entity Create(World world, NpcKind kind, Vector2 position, float facing, Entity owner)
    {
        var entity = world.Create(Component<Pose>.ComponentType, Component<Npc>.ComponentType);
        entity.Set(new Pose { Position = position, FacingRadians = facing, AimRadians = facing });
        entity.Set(new Npc
        {
            Kind = kind,
            Health = NpcRules.HealthOf(kind),
            Owner = owner,
            Clip = -1,
            Look = FigureLook.For(kind, _placed++),
        });
        return entity;
    }
}
