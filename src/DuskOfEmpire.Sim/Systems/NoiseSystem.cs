using System.Numerics;
using Arch.Core;
using DuskOfEmpire.Core.Config;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Sim.Systems;

internal sealed class NoiseSystem : ISimSystem
{
    private readonly IMatchConfig _match;
    private readonly NoiseBoard _board;
    private readonly CueBoard? _cues;
    private float _travel;
    private bool _shot;

    public NoiseSystem(IMatchConfig match, NoiseBoard board, CueBoard? cues = null)
    {
        _match = match;
        _board = board;
        _cues = cues;
    }

    public void Reset()
    {
        _travel = 0f;
        _shot = false;
        _board.Reset();
    }

    public void Update(in SimContext ctx)
    {
        _board.ClearTick();
        if (ctx.World.Get<Vital>(ctx.Player).Gone)
            return;

        var noise = _match.Snapshot.Noise;
        ref var arms = ref ctx.World.Get<Arms>(ctx.Player);
        var pose = ctx.World.Get<Pose>(ctx.Player);
        if (arms.Travel > _travel + 0.0001f)
        {
            _board.Emit(pose.Position, noise.StepRadiusM);
            _cues?.Add(CueKind.Step);
        }

        _travel = arms.Travel;

        // the stance ray can start and finish inside one Combat tick, so ShowShot is the lasting mark
        var shot = arms.ShotFlying || arms.ShowShot;
        if (shot && !_shot)
            _board.Emit(pose.Position, noise.ShotRadiusM, pose.AimRadians, true);
        _shot = shot;
    }
}
