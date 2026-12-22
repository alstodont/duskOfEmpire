using System.Numerics;
using DuskOfEmpire.Core.Ecs;

namespace DuskOfEmpire.Core.Sim;

public static class NpcRules
{
    public const int PlayerHealth = 10;
    public const int ZombieHealth = 3;
    public const int WombHealth = 5;
    public const int CrabHealth = 1;
    public const int HerderHealth = 3;
    public const int WailerHealth = 8;
    public const int BarrelHealth = 2;
    public const int BeastHealth = 7;
    public const int ModestHealth = 4;
    public const int StalkerHealth = 4;
    public const int HunterHealth = 5;
    public const int HunterDamage = 2;
    public const int ZombieHit = 1;
    public const int BeastHit = 3;
    public const int ModestHit = 1;
    public const int PoisonDamage = 2;

    // shortcut: the zombie step is unset; 1 closes a gap in two seconds
    public const float ApproachMps = 1f;
    public const float ModestMps = ApproachMps * 2f;
    public const float StalkerBurstSec = 1f;
    public const float WombHoldM = 30f;

    // shortcut: beast speed is unset; 2 m/s so two seconds beat a zombie at 1 m/s
    public const float BeastMps = 2f;

    public const float HunterRangeM = 4f;
    public const float PoisonRangeM = 3f;
    // shortcut: both poison points land at 10 s; the phase does not name the seconds inside the window
    public const float PoisonSec = 10f;
    public const float StalkerCallM = 50f;
    public const float StalkerPursueSec = 10f;
    public const float StalkerSpawnSec = 10f;
    public const int StalkerPack = 10;
    public const float DownSec = 1f;
    public const float RiseSec = 1f;

    // shortcut: the pause between hunter shots is unset; 1 s until the phase names it
    public const float HunterPauseS = 1f;

    static NpcRules()
    {
        var zombie = ZombieHealth;
        zombie = AfterRay(AfterRay(zombie));
        if (zombie <= 0)
            throw new InvalidOperationException("two hits removed a zombie");
        if (AfterRay(zombie) != 0)
            throw new InvalidOperationException("the third hit left the zombie");
        var womb = WombHealth;
        for (var i = 0; i < 4; i++)
            womb = AfterRay(womb);
        if (womb <= 0)
            throw new InvalidOperationException("four hits removed a womb");
        if (AfterRay(womb) != 0)
            throw new InvalidOperationException("the fifth hit left the womb");
        if (AfterRay(CrabHealth) != 0)
            throw new InvalidOperationException("one hit left a crab");
        var herder = HerderHealth;
        herder = AfterRay(AfterRay(herder));
        if (herder <= 0)
            throw new InvalidOperationException("two hits removed a herder");
        if (AfterRay(herder) != 0)
            throw new InvalidOperationException("the third hit left the herder");

        if (Spent(BarrelHealth, 1) <= 0 || Spent(BarrelHealth, 2) != 0)
            throw new InvalidOperationException("the barrel did not die on the second hit");
        if (Spent(BeastHealth, 6) <= 0 || Spent(BeastHealth, 7) != 0)
            throw new InvalidOperationException("the beast did not die on the seventh hit");
        if (Spent(ModestHealth, 3) <= 0 || Spent(ModestHealth, 4) != 0)
            throw new InvalidOperationException("the modest did not die on the fourth hit");
        if (Spent(StalkerHealth, 3) <= 0 || Spent(StalkerHealth, 4) != 0)
            throw new InvalidOperationException("the stalker did not die on the fourth hit");
        if (Spent(HunterHealth, 4) <= 0 || Spent(HunterHealth, 5) != 0)
            throw new InvalidOperationException("the hunter did not die on the fifth hit");
        if (Spent(WailerHealth, 7) <= 0 || Spent(WailerHealth, 8) != 0)
            throw new InvalidOperationException("the wailer did not die on the eighth hit");

        NpcKind[] seven =
        [
            NpcKind.Wailer, NpcKind.RoamingWailer, NpcKind.Barrel, NpcKind.Beast,
            NpcKind.Modest, NpcKind.Stalker, NpcKind.Hunter,
        ];
        foreach (var kind in seven)
        {
            var kicked = HealthOf(kind);
            for (var i = 0; i < 10; i++)
                kicked = AfterKick(kicked);
            if (kicked != HealthOf(kind))
                throw new InvalidOperationException("a kick changed health");
        }

        if (PlayerHealth != 10)
            throw new InvalidOperationException("the player does not start at 10");
        var body = new Vital { Health = PlayerHealth };
        Hurt(ref body, PlayerHealth);
        if (body.Health != 0 || !body.Gone)
            throw new InvalidOperationException("zero health left the player on the quarter");
        Hurt(ref body, 1);
        if (body.Health != 0)
            throw new InvalidOperationException("a removed player lost more health");

        if (AfterHunter(PlayerHealth) != 8)
            throw new InvalidOperationException("one hunter hit did not leave 8");

        if (CrabCap(5, 5, 20, 50) != 20 || CrabCap(4, 5, 20, 50) != 50)
            throw new InvalidOperationException("the crab cap did not follow the womb's health");
        if (Litter(0, 20, 3) != 3 || Litter(19, 20, 3) != 1 || Litter(20, 20, 3) != 0 || Litter(48, 50, 3) != 2)
            throw new InvalidOperationException("a litter crossed the living cap");
        if (HerderBrought(29f, 30f, 60f) != 0 || HerderBrought(30f, 30f, 60f) != 1)
            throw new InvalidOperationException("the herder brought a zombie before 30 s");
        if (HerderBrought(89.9f, 30f, 60f) != 1 || HerderBrought(90f, 30f, 60f) != 2)
            throw new InvalidOperationException("the herder brought a second zombie before 60 s");
        if (MathF.Abs(RayStep(4f, 30f, 1f / 30f) - 4f) > 0.001f)
            throw new InvalidOperationException("the ray did not cover 4 m in one step");
        if (HunterStep(4f, 30f, 1f / 30f) > 4f || HunterStep(12f, 30f, 1f / 30f) > 4f)
            throw new InvalidOperationException("the hunter ray stepped past 4 m");

        var pos = Vector2.Zero;
        var target = new Vector2(5f, 0f);
        for (var i = 0; i < 60; i++)
            pos = StepToward(pos, target, 1f / 30f, false, ApproachMps);
        if (!(Vector2.Distance(pos, target) < Vector2.Distance(Vector2.Zero, target)))
            throw new InvalidOperationException("two seconds on a clear line did not close the gap");
        if (StepToward(new Vector2(1f, 0f), target, 2f, true, ApproachMps) != new Vector2(1f, 0f))
            throw new InvalidOperationException("a blocked line still closed the gap");

        var beast = Vector2.Zero;
        var slower = Vector2.Zero;
        var far = new Vector2(10f, 0f);
        for (var i = 0; i < 60; i++)
        {
            beast = StepToward(beast, far, 1f / 30f, false, BeastMps);
            slower = StepToward(slower, far, 1f / 30f, false, ApproachMps);
        }

        if (!(Vector2.Distance(beast, far) < Vector2.Distance(slower, far)))
            throw new InvalidOperationException("two seconds did not put the beast closer than the zombie");

        var aside = StepAside(new Vector2(3f, 0f), Vector2.Zero, 0.5f, false, ApproachMps);
        if (Vector2.Distance(aside, Vector2.Zero) + 0.001f < 3f)
            throw new InvalidOperationException("the roaming wailer closed the gap before she was hit");
        var away = StepAway(new Vector2(3f, 0f), Vector2.Zero, 0.5f, false, ApproachMps);
        if (!(Vector2.Distance(away, Vector2.Zero) > 3f))
            throw new InvalidOperationException("the hurt stalker did not open the gap");
        if (StepAway(new Vector2(3f, 0f), Vector2.Zero, 0.5f, true, ApproachMps) != new Vector2(3f, 0f))
            throw new InvalidOperationException("a blocked line still opened the gap");

        if (Chases(WailerHealth, WailerHealth, true) || !Chases(WailerHealth - 1, WailerHealth, true) || Chases(WailerHealth - 1, WailerHealth, false))
            throw new InvalidOperationException("a wailer chased before the hit or after the player died");
        if (!ModestCloses(Vector2.Zero, 0f, new Vector2(-2f, 0f), 4f, 30f))
            throw new InvalidOperationException("the modest stood still behind the view");
        if (ModestCloses(Vector2.Zero, 0f, new Vector2(2f, 0f), 4f, 30f))
            throw new InvalidOperationException("the modest closed the gap inside the sector");
        if (ModestCloses(Vector2.Zero, 0f, new Vector2(2f, 2f), 4f, 30f))
            throw new InvalidOperationException("the modest closed the gap from the front half");
        if (ModestMps != ApproachMps * 2f)
            throw new InvalidOperationException("the modest was not twice the zombie");
        if (StalkerFleeMps(0f) != ApproachMps * 3f || StalkerFleeMps(0.999f) != ApproachMps * 3f || StalkerFleeMps(StalkerBurstSec) != ApproachMps)
            throw new InvalidOperationException("the stalker did not burst for one second");
        if (StalkerPursueSec != 10f || StalkerSpawnSec != 10f || StalkerPack != 10)
            throw new InvalidOperationException("the stalker pack was not one zombie each 10 s");
        var ring = WombPoint(new Vector2(10f, 0f), Vector2.Zero, true);
        var farther = WombPoint(new Vector2(40f, 0f), Vector2.Zero, true);
        var leaving = WombPoint(new Vector2(10f, 0f), Vector2.Zero, false);
        if (MathF.Abs(ring.X - WombHoldM) > 0.001f || MathF.Abs(farther.X - WombHoldM) > 0.001f || !(leaving.X > 10f))
            throw new InvalidOperationException("the womb did not hold 30 m after the touch");

        if (!InCall(50f) || InCall(50.1f))
            throw new InvalidOperationException("the stalker call was not 50 m");

        var touch = new Vital { Health = PlayerHealth };
        var held = false;
        Touch(ref held, true, ref touch, ZombieHit, false);
        Touch(ref held, true, ref touch, ZombieHit, false);
        if (touch.Health != PlayerHealth - 1)
            throw new InvalidOperationException("a held contact hit again");
        Touch(ref held, false, ref touch, ZombieHit, false);
        Touch(ref held, true, ref touch, ZombieHit, false);
        if (touch.Health != PlayerHealth - 2)
            throw new InvalidOperationException("a new contact did not hit");

        var downed = new Vital { Health = PlayerHealth };
        held = false;
        Touch(ref held, true, ref downed, BeastHit, true);
        Touch(ref held, true, ref downed, BeastHit, true);
        if (downed.Health != PlayerHealth - BeastHit || downed.Down != DownSec)
            throw new InvalidOperationException("the beast hit did not drop 3 and knock down");
        var lockedFor = 0f;
        while (WalkLocked(downed))
        {
            TickStun(ref downed, 1f / 30f);
            lockedFor += 1f / 30f;
            if (lockedFor > 2.2f)
                throw new InvalidOperationException("the knockdown lasted past two seconds");
        }

        if (lockedFor < 1.9f)
            throw new InvalidOperationException("the knockdown ended before two seconds");

        var poisoned = new Vital { Health = PlayerHealth };
        ArmPoison(ref poisoned, PoisonRangeM);
        var waited = 0f;
        while (poisoned.Health == PlayerHealth)
        {
            TickPoison(ref poisoned, 1f / 30f);
            waited += 1f / 30f;
            if (waited > 10.2f)
                throw new InvalidOperationException("poison did not take 2 at 10 s");
        }

        if (waited < 9.8f || poisoned.Health != PlayerHealth - PoisonDamage)
            throw new InvalidOperationException("poison did not take 2 at 10 s");
        TickPoison(ref poisoned, PoisonSec);
        if (poisoned.Health != PlayerHealth - PoisonDamage)
            throw new InvalidOperationException("poison took more than 2");
        var clear = new Vital { Health = PlayerHealth };
        ArmPoison(ref clear, PoisonRangeM + 1f);
        TickPoison(ref clear, PoisonSec);
        if (clear.Health != PlayerHealth)
            throw new InvalidOperationException("poison reached past 3 m");

        if (!BodyDistance(Vector2.Zero, Vector2.UnitX, 4f, new Vector2(2f, 0f), 0.4f, out var hit) || MathF.Abs(hit - 1.6f) > 0.001f)
            throw new InvalidOperationException("the ray missed a body on its line");
        if (BodyDistance(Vector2.Zero, Vector2.UnitX, 4f, new Vector2(2f, 2f), 0.4f, out _))
            throw new InvalidOperationException("the ray hit a body off its line");
    }

    public static int HealthOf(NpcKind kind) => kind switch
    {
        NpcKind.Womb => WombHealth,
        NpcKind.Crab => CrabHealth,
        NpcKind.Herder => HerderHealth,
        NpcKind.Wailer => WailerHealth,
        NpcKind.RoamingWailer => WailerHealth,
        NpcKind.Barrel => BarrelHealth,
        NpcKind.Beast => BeastHealth,
        NpcKind.Modest => ModestHealth,
        NpcKind.Stalker => StalkerHealth,
        NpcKind.Hunter => HunterHealth,
        _ => ZombieHealth,
    };

    public static float Half(NpcKind kind) => kind switch
    {
        // shortcut: the phase does not set body sizes; these only keep the kinds apart
        NpcKind.Womb => 0.7f,
        NpcKind.Herder => 0.5f,
        NpcKind.Crab => 0.18f,
        NpcKind.Wailer => 0.55f,
        NpcKind.RoamingWailer => 0.48f,
        NpcKind.Barrel => 0.8f,
        NpcKind.Beast => 0.7f,
        NpcKind.Modest => 0.32f,
        NpcKind.Stalker => 0.36f,
        NpcKind.Hunter => 0.42f,
        _ => 0.4f,
    };

    public static int AfterRay(int health) => health > 0 ? health - 1 : 0;

    public static int AfterKick(int health) => health;

    public static int AfterHunter(int health) => health > HunterDamage ? health - HunterDamage : 0;

    public static int CrabCap(int health, int full, int capFull, int capHurt) =>
        health >= full ? capFull : capHurt;

    public static int Litter(int alive, int cap, int litter)
    {
        var room = cap - alive;
        if (room <= 0 || litter <= 0)
            return 0;
        return room < litter ? room : litter;
    }

    public static int HerderBrought(float clock, float firstSec, float repeatSec)
    {
        if (clock < firstSec || repeatSec <= 0f)
            return 0;
        return 1 + (int)MathF.Floor((clock - firstSec) / repeatSec);
    }

    public static float RayStep(float stanceRangeM, float tickRate, float dt) =>
        stanceRangeM * tickRate * dt;

    public static float HunterStep(float stanceRangeM, float tickRate, float dt)
    {
        var step = RayStep(stanceRangeM, tickRate, dt);
        return step > HunterRangeM ? HunterRangeM : step;
    }

    public static float HunterRange(float stanceRangeM) =>
        stanceRangeM < HunterRangeM ? stanceRangeM : HunterRangeM;

    public static bool Chases(int health, int full, bool playerAlive) =>
        playerAlive && health > 0 && health < full;

    public static bool ModestCloses(Vector2 player, float facing, Vector2 modest, float range, float halfAngleDeg)
    {
        var delta = modest - player;
        if (delta.LengthSquared() < 0.000001f)
            return false;
        var forward = new Vector2(MathF.Cos(facing), MathF.Sin(facing));
        if (Vector2.Dot(forward, delta) >= 0f)
            return false;
        return !Sight.InCone(player, facing, modest, range, halfAngleDeg);
    }

    public static float StalkerFleeMps(float fledSec) =>
        fledSec < StalkerBurstSec ? ApproachMps * 3f : ApproachMps;

    public static Vector2 WombPoint(Vector2 womb, Vector2 player, bool touched)
    {
        if (!touched)
            return AwayPoint(womb, player);
        var delta = womb - player;
        if (delta.LengthSquared() < 0.0001f)
            delta = Vector2.UnitX;
        return player + Vector2.Normalize(delta) * WombHoldM;
    }

    public static bool InCall(float distance) => distance <= StalkerCallM;

    public static Vector2 StepToward(Vector2 from, Vector2 to, float dt, bool blocked, float mps)
    {
        if (blocked || dt <= 0f)
            return from;
        var delta = to - from;
        var length = delta.Length();
        var step = mps * dt;
        if (length <= 0.0001f || step <= 0f)
            return from;
        if (step >= length)
            return to;
        return from + delta / length * step;
    }

    public static Vector2 AsideTarget(Vector2 from, Vector2 other)
    {
        var delta = other - from;
        var side = new Vector2(-delta.Y, delta.X);
        if (side.LengthSquared() < 0.000001f)
            side = Vector2.UnitY;
        return from + side;
    }

    public static Vector2 StepAside(Vector2 from, Vector2 other, float dt, bool blocked, float mps) =>
        StepToward(from, AsideTarget(from, other), dt, blocked, mps);

    public static Vector2 AwayPoint(Vector2 from, Vector2 threat)
    {
        var delta = from - threat;
        if (delta.LengthSquared() < 0.0001f)
            return from + Vector2.UnitX;
        return from + delta;
    }

    public static Vector2 StepAway(Vector2 from, Vector2 threat, float dt, bool blocked, float mps) =>
        StepToward(from, AwayPoint(from, threat), dt, blocked, mps);

    public static bool Overlap(Vector2 a, float halfA, Vector2 b, float halfB)
    {
        var delta = a - b;
        var limit = halfA + halfB;
        return MathF.Abs(delta.X) <= limit && MathF.Abs(delta.Y) <= limit;
    }

    public static void Hurt(ref Vital vital, int amount)
    {
        if (vital.Gone || amount <= 0)
            return;
        vital.Health -= amount;
        if (vital.Health > 0)
            return;
        vital.Health = 0;
        vital.Gone = true;
    }

    public static void Touch(ref bool held, bool overlap, ref Vital vital, int damage, bool knockdown)
    {
        if (!overlap)
        {
            held = false;
            return;
        }

        if (held || vital.Gone || damage <= 0)
            return;
        held = true;
        Hurt(ref vital, damage);
        if (!knockdown)
            return;
        vital.Down = DownSec;
        vital.Rise = 0f;
    }

    public static void TickStun(ref Vital vital, float dt)
    {
        if (vital.Down > 0f)
        {
            vital.Down -= dt;
            if (vital.Down > 0f)
                return;
            vital.Down = 0f;
            vital.Rise = RiseSec;
            return;
        }

        if (vital.Rise > 0f)
            vital.Rise = MathF.Max(0f, vital.Rise - dt);
    }

    public static bool WalkLocked(in Vital vital) => vital.Down > 0f || vital.Rise > 0f;

    public static void ArmPoison(ref Vital vital, float distance)
    {
        if (vital.Gone || vital.PoisonDue > 0 || distance > PoisonRangeM)
            return;
        vital.Poison = PoisonSec;
        vital.PoisonDue = PoisonDamage;
    }

    public static void TickPoison(ref Vital vital, float dt)
    {
        if (vital.PoisonDue <= 0)
            return;
        vital.Poison -= dt;
        if (vital.Poison > 0f)
            return;
        var due = vital.PoisonDue;
        vital.PoisonDue = 0;
        vital.Poison = 0f;
        Hurt(ref vital, due);
    }

    public static bool BodyDistance(
        Vector2 origin,
        Vector2 direction,
        float length,
        Vector2 center,
        float half,
        out float distance)
    {
        distance = 0f;
        if (length <= 0f)
            return false;
        var near = 0f;
        var far = length;
        if (!Slab(origin.X, direction.X, center.X - half, center.X + half, ref near, ref far))
            return false;
        if (!Slab(origin.Y, direction.Y, center.Y - half, center.Y + half, ref near, ref far))
            return false;
        if (far < 0f || near > length)
            return false;
        distance = near < 0f ? 0f : near;
        return true;
    }

    private static int Spent(int health, int hits)
    {
        for (var i = 0; i < hits; i++)
            health = AfterRay(health);
        return health;
    }

    private static bool Slab(float origin, float direction, float min, float max, ref float near, ref float far)
    {
        if (MathF.Abs(direction) < 0.0000001f)
            return origin >= min && origin <= max;
        var a = (min - origin) / direction;
        var b = (max - origin) / direction;
        if (a > b)
            (a, b) = (b, a);
        near = MathF.Max(near, a);
        far = MathF.Min(far, b);
        return near <= far;
    }
}
