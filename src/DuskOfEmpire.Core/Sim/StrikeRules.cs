using System.Numerics;
using DuskOfEmpire.Core.Ecs;

namespace DuskOfEmpire.Core.Sim;

public readonly struct StrikeTick
{
    public int Damage { get; init; }
    public bool Knock { get; init; }
}

public static class StrikeRules
{
    public const float ClipSec = 0.4f;
    public const float FlashAt = 0.2f;
    public const float HandReach = 0.55f;
    public const float HandSide = 0.62f;
    public const float HandRadius = 0.22f;
    public const float FrontReach = 0.85f;
    public const float FrontHalf = 0.4f;

    // shortcut: clip length is unset; 0.4 s keeps one swing readable and the flash sits mid-clip
    static StrikeRules()
    {
        if (HandsHit(Vector2.Zero, 0f, Vector2.Zero, 0.4f))
            throw new InvalidOperationException("the torso counted as a hand");
        var hand = Local(Vector2.Zero, 0f, HandReach, HandSide);
        if (!HandsHit(Vector2.Zero, 0f, hand, 0.4f))
            throw new InvalidOperationException("the hand missed the player");

        var clip = -1;
        var time = 0f;
        var spent = false;
        var open = Tick(ref clip, ref time, ref spent, 0f, 2, true, true, 1, false, true);
        if (open.Damage != 0 || clip != 0)
            throw new InvalidOperationException("overlap before the swing dealt damage");
        var hit = Tick(ref clip, ref time, ref spent, 0.1f, 2, true, true, 1, false, true);
        var again = Tick(ref clip, ref time, ref spent, 0.1f, 2, true, true, 1, false, true);
        if (hit.Damage != 1 || again.Damage != 0)
            throw new InvalidOperationException("one swing dealt its damage twice");

        time = ClipSec;
        var close = Tick(ref clip, ref time, ref spent, 0.01f, 2, true, true, 3, true, true);
        if (clip != 1 || close.Damage != 0)
            throw new InvalidOperationException("the close started on the same tick it became current");
        var heavy = Tick(ref clip, ref time, ref spent, 0.1f, 2, true, true, 3, true, true);
        if (heavy.Damage != 3 || !heavy.Knock || hit.Damage + heavy.Damage != 4)
            throw new InvalidOperationException("the beast sequence did not add 1 and 3");

        clip = -1;
        time = 0f;
        spent = false;
        Tick(ref clip, ref time, ref spent, 0f, 1, true, true, 1, false, true);
        Tick(ref clip, ref time, ref spent, ClipSec, 1, true, true, 1, false, true);
        var replay = Tick(ref clip, ref time, ref spent, 0f, 1, true, true, 1, false, true);
        var second = Tick(ref clip, ref time, ref spent, 0.05f, 1, true, true, 1, false, true);
        if (replay.Damage != 0 || second.Damage != 1)
            throw new InvalidOperationException("a new swing while still touching dealt nothing");

        if (Flash(0f, 0.1f, FlashAt) || !Flash(0.1f, 0.25f, FlashAt))
            throw new InvalidOperationException("the ray left before the flash tick");
        if (RayDamage(false) != 1 || RayDamage(true) != 2)
            throw new InvalidOperationException("the flash dealt the wrong ray damage");

        var ghost = Tick(ref clip, ref time, ref spent, 0.1f, 2, true, true, 3, true, false);
        if (ghost.Damage != 0 || ghost.Knock)
            throw new InvalidOperationException("the phantom swing changed health");
    }

    public static Vector2 Local(Vector2 origin, float facing, float forward, float side)
    {
        var f = new Vector2(MathF.Cos(facing), MathF.Sin(facing));
        var r = new Vector2(-f.Y, f.X);
        return origin + f * forward + r * side;
    }

    public static bool HandsHit(Vector2 origin, float facing, Vector2 target, float targetHalf)
    {
        var left = Local(origin, facing, HandReach, HandSide);
        var right = Local(origin, facing, HandReach, -HandSide);
        return Sphere(left, target, targetHalf) || Sphere(right, target, targetHalf);
    }

    public static bool FrontHit(Vector2 origin, float facing, Vector2 target, float targetHalf, float length, float halfWidth)
    {
        var delta = target - origin;
        var f = new Vector2(MathF.Cos(facing), MathF.Sin(facing));
        var r = new Vector2(-f.Y, f.X);
        var x = Vector2.Dot(delta, f);
        var y = Vector2.Dot(delta, r);
        return x + targetHalf >= 0f && x - targetHalf <= length && MathF.Abs(y) - targetHalf <= halfWidth;
    }

    public static StrikeTick Tick(
        ref int clip,
        ref float time,
        ref bool spent,
        float dt,
        int clips,
        bool canStart,
        bool zoneHit,
        int damage,
        bool knock,
        bool harms)
    {
        if (!harms)
            return default;
        if (clip < 0)
        {
            if (!canStart)
                return default;
            clip = 0;
            time = 0f;
            spent = false;
            return default;
        }

        var applied = 0;
        var didKnock = false;
        if (!spent && zoneHit && damage > 0)
        {
            spent = true;
            applied = damage;
            didKnock = knock;
        }

        time += dt;
        if (time < ClipSec)
            return new StrikeTick { Damage = applied, Knock = didKnock };
        clip++;
        time = 0f;
        spent = false;
        if (clip >= clips)
            clip = -1;
        return new StrikeTick { Damage = applied, Knock = didKnock };
    }

    public static bool Flash(float before, float after, float at) => before < at && after >= at;

    public static int RayDamage(bool hunter) => hunter ? 2 : 1;

    private static bool Sphere(Vector2 center, Vector2 target, float targetHalf)
    {
        var reach = HandRadius + targetHalf;
        return Vector2.DistanceSquared(center, target) <= reach * reach;
    }
}
