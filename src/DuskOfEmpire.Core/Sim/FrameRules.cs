namespace DuskOfEmpire.Core.Sim;

public enum Surface : byte
{
    Cobble,
    Wood,
    Roof,
    Plaster,
    Stone,
}

public static class FrameRules
{
    public const float ViewSpanM = 18f;

    // the player is centered; the short side is ViewSpanM, so the gaze ends at 9 m
    public const float GazeRangeM = 9f;

    // the short side of the 1920×1080 frame, four times, is the art scale
    public static float PixelsPerMeter => 4f * (1080f / ViewSpanM);
    public const float TracerRadiusM = 0.5f;
    public const float MaxCycles = 2f;
    public const int GrassTufts = 4;

    // shortcut: the edge tilt is unset; the side grows to 0.4 of the height and stays smaller than the top
    public const float EdgeSide = 0.28f;

    static FrameRules()
    {
        if (ViewSpanM != 18f || GazeRangeM * 2f != ViewSpanM || TracerRadiusM != 0.5f)
            throw new InvalidOperationException("the frame span or the tracer radius drifted");
        if (Side(0f, 9f) != 0f)
            throw new InvalidOperationException("the center showed a side face");
        var edge = Side(9f, 9f);
        if (edge <= 0f || edge >= 1f)
            throw new InvalidOperationException("the edge hid the side or let it cover the top");
        if (!TopLarger(0.56f, 0.44f, 0.56f, 1.15f * edge))
            throw new InvalidOperationException("the side face outweighed the top");
        var shoved = 0.9f + KickShift(80f, 90f, 6f);
        if (shoved - 0.4f > 2f || shoved + 0.4f < 0.2f)
            throw new InvalidOperationException("the kick carried the cabinet out of the passage");

        if (Cycles(6f) > MaxCycles || Cycles(2f) > Cycles(6f))
            throw new InvalidOperationException("a body stepped faster than twice a second");
        if (!(Stride(2f) > Stride(1f)) || !(Stride(6f) > Stride(2f)))
            throw new InvalidOperationException("a faster body did not take a longer step");

        var a = Swatch(Surface.Cobble, 0, 0);
        var b = Swatch(Surface.Cobble, 1, 0);
        if (a == b)
            throw new InvalidOperationException("the cobbles were one flat color");
        if (Swatch(Surface.Roof, 0, 0) == Swatch(Surface.Roof, 2, 1))
            throw new InvalidOperationException("the roof was a flat fill");
        if (Swatch(Surface.Wood, 0, 1) == Swatch(Surface.Wood, 1, 0))
            throw new InvalidOperationException("the floor was a flat fill");
        if (!Grayer(118, 118, 120, Swatch(Surface.Plaster, 0, 0)) || !Grayer(118, 118, 120, Swatch(Surface.Wood, 0, 0)))
            throw new InvalidOperationException("a person was not grayer than plaster and wood");

        for (var stage = 0; stage < 4; stage++)
        {
            if (Fog(stage + 1) <= Fog(stage) || Dark(stage + 1) <= Dark(stage))
                throw new InvalidOperationException("a later memory stage was not foggier and darker");
        }

        MemoryTint(MemoryRules.Gone, true, out _, out var wallDark);
        MemoryTint(MemoryRules.Gone, false, out _, out var floorDark);
        if (!(wallDark < floorDark))
            throw new InvalidOperationException("level 4 hid the wall with the floor");
        MemoryTint(MemoryRules.Unseen, false, out _, out var unseen);
        if (!(unseen > Dark(1)))
            throw new InvalidOperationException("an unseen cell was brighter than level 1");
        if (BodyDark(MemoryRules.Clear) != 0f)
            throw new InvalidOperationException("a body inside the cone was fogged");
        for (var stage = 1; stage <= 4; stage++)
        {
            MemoryTint(stage, false, out _, out var floor);
            var body = BodyDark(stage);
            if (!(body > floor) || body >= 1f)
                throw new InvalidOperationException("a body outside the cone was not darker than the floor");
        }

        if (!(BodyDark(MemoryRules.Unseen) > unseen) || BodyDark(MemoryRules.Unseen) >= 1f)
            throw new InvalidOperationException("an unseen body was not darker than the floor");

        if (GrassTufts >= CobbleCells(ViewSpanM))
            throw new InvalidOperationException("grass was as common as the cobbles");

        var crate = KickShift(80f, 15f, 6f);
        var cabinet = KickShift(80f, 90f, 6f);
        if (!(cabinet < crate) || cabinet <= 0f)
            throw new InvalidOperationException("the cabinet moved as far as the crate");
    }

    public static float Side(float distance, float halfSpan)
    {
        if (halfSpan <= 0f)
            return 0f;
        var t = distance / halfSpan;
        if (t < 0f)
            t = 0f;
        if (t > 1f)
            t = 1f;
        return t * EdgeSide;
    }

    public static bool TopLarger(float topW, float topD, float sideW, float sideD) => topW * topD > sideW * sideD;

    public static float Stride(float speedMps) => speedMps <= 0f ? 0f : speedMps / MaxCycles;

    public static float Cycles(float speedMps) => speedMps <= 0f ? 0f : MaxCycles;

    public static (byte R, byte G, byte B) Swatch(Surface surface, int i, int j)
    {
        var n = (i * 3 + j * 5) & 3;
        return surface switch
        {
            Surface.Wood => ((byte)(132 + n * 6), (byte)(86 + n * 4), (byte)(48 + n * 2)),
            Surface.Roof => ((byte)(92 + n * 8), (byte)(48 + n * 3), (byte)(42 + n)),
            Surface.Stone => ((byte)(132 + n * 4), (byte)(128 + n * 3), (byte)(120 + n * 2)),
            Surface.Plaster => ((byte)(186 - n * 4), (byte)(170 - n * 3), (byte)(148 - n * 2)),
            _ => ((byte)(104 + n * 8), (byte)(102 + n * 6), (byte)(96 + n * 4)),
        };
    }

    public static float Fog(int stage) => stage switch
    {
        0 => 0f,
        1 => 0.22f,
        2 => 0.48f,
        3 => 0.68f,
        _ => 0.9f,
    };

    public static float Dark(int stage) => stage switch
    {
        0 => 0f,
        1 => 0.08f,
        2 => 0.28f,
        3 => 0.5f,
        _ => 0.82f,
    };

    public static float BodyDark(int stage)
    {
        if (stage == MemoryRules.Clear)
            return 0f;
        MemoryTint(stage, false, out _, out var floor);
        var body = floor + 0.16f;
        return body > 0.94f ? 0.94f : body;
    }

    public static void MemoryTint(int stage, bool wall, out float fog, out float dark)
    {
        if (stage == MemoryRules.Unseen)
        {
            fog = 0.45f;
            dark = wall ? 0.55f : 0.82f;
            return;
        }

        var index = stage < 0 ? 0 : stage > 4 ? 4 : stage;
        fog = Fog(index);
        dark = Dark(index);
        if (wall && stage == MemoryRules.Gone)
            dark = 0.35f;
    }

    public static int CobbleCells(float span) => (int)(span * span);

    // shortcut: one kick is an 0.08 s shove; the cabinet is heavier than the 15 kg crate
    public static float KickShift(float playerMass, float bodyMass, float speed) =>
        CombatRules.KickSpeed(playerMass, bodyMass, speed) * 0.08f;

    private static bool Grayer(byte r, byte g, byte b, (byte R, byte G, byte B) other)
    {
        var mine = Spread(r, g, b);
        var theirs = Spread(other.R, other.G, other.B);
        return mine < theirs;
    }

    private static int Spread(byte r, byte g, byte b)
    {
        var max = r > g ? r : g;
        if (b > max)
            max = b;
        var min = r < g ? r : g;
        if (b < min)
            min = b;
        return max - min;
    }
}
