using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DuskOfEmpire.Core.Sim;

namespace DuskOfEmpire.Rendering;

public readonly struct PartPose
{
    public PartPose(float x, float y, float z, float yaw, float pitch)
    {
        X = x;
        Y = y;
        Z = z;
        Yaw = yaw;
        Pitch = pitch;
    }

    public float X { get; }
    public float Y { get; }
    public float Z { get; }
    public float Yaw { get; }
    public float Pitch { get; }
}

public sealed class ClipSet
{
    private readonly Dictionary<(int Frame, string Part), PartPose> _poses = new();

    public int Frames { get; private set; }

    public bool Try(int frame, string part, out PartPose pose) => _poses.TryGetValue((frame, part), out pose);

    public static int Frame(int frames, float phase)
    {
        if (frames <= 1)
            return 0;
        if (phase < 0f)
            phase = 0f;
        if (phase > 0.999f)
            phase = 0.999f;
        return (int)(phase * frames);
    }

    public static ClipSet? Parse(string text)
    {
        var set = new ClipSet();
        var max = -1;
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0)
                continue;
            var bits = line.Split(',');
            if (bits.Length < 7)
                continue;
            if (!int.TryParse(bits[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var frame))
                continue;
            if (!TryFloat(bits[2], out var x) || !TryFloat(bits[3], out var y) || !TryFloat(bits[4], out var z)
                || !TryFloat(bits[5], out var yaw) || !TryFloat(bits[6], out var pitch))
                continue;
            set._poses[(frame, bits[1].Trim())] = new PartPose(x, y, z, yaw, pitch);
            if (frame > max)
                max = frame;
        }

        if (max < 0)
            return null;
        set.Frames = max + 1;
        return set;
    }

    private static bool TryFloat(string text, out float value) =>
        float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}

public sealed class ArtLibrary : IDisposable
{
    public static float PixelsPerMeter => FrameRules.PixelsPerMeter;

    private readonly GraphicsDevice _device;
    private readonly string _root;
    private readonly Dictionary<string, Texture2D?> _textures = new();
    private readonly Dictionary<Texture2D, float> _front = new();
    private readonly Dictionary<string, ClipSet?> _clips = new();
    private readonly Dictionary<string, Rectangle> _regions = new();
    private readonly List<string> _gaps = new();
    private readonly HashSet<string> _gapSet = new();

    static ArtLibrary()
    {
        var clip = ClipSet.Parse("0, body, 0.10, -0.20, 0.30, -90.00, 8.00, flash\nzone sphere 1 2 3 4\n");
        if (clip == null || !clip.Try(0, "body", out var pose))
            throw new InvalidOperationException("the clip row did not pose the part");
        if (MathF.Abs(pose.X - 0.10f) > 0.001f || MathF.Abs(pose.Y + 0.20f) > 0.001f || MathF.Abs(pose.Z - 0.30f) > 0.001f)
            throw new InvalidOperationException("the clip row moved the part");
        if (MathF.Abs(pose.Yaw + 90f) > 0.001f || MathF.Abs(pose.Pitch - 8f) > 0.001f)
            throw new InvalidOperationException("the clip row turned the part");
        if (clip.Try(0, "zone", out _))
            throw new InvalidOperationException("the clip stored a zone");
        if (FileOf("zombie", "head", 0) == FileOf("zombie", "head", 1))
            throw new InvalidOperationException("two head indices opened one file");
    }

    public ArtLibrary(GraphicsDevice device)
    {
        _device = device;
        _root = FindRoot();
        LoadMap();
        Check();
    }

    public Texture2D? Atlas { get; private set; }
    public IReadOnlyList<string> Gaps => _gaps;

    public static string FileOf(string folder, string slot, int index) => $"{folder}/{slot}/{index}.png";

    public Texture2D? Open(string relative)
    {
        if (_textures.TryGetValue(relative, out var cached))
            return cached;
        var path = Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            Note(relative);
            _textures[relative] = null;
            return null;
        }

        using var stream = File.OpenRead(path);
        var texture = Texture2D.FromStream(_device, stream);
        if (!relative.StartsWith("surfaces/", StringComparison.Ordinal))
            Punch(
                texture,
                relative.StartsWith("street/tree", StringComparison.Ordinal),
                relative.StartsWith("street/lamp", StringComparison.Ordinal));
        _textures[relative] = texture;
        _front[texture] = relative.StartsWith("surfaces/", StringComparison.Ordinal)
            ? 0f
            : FrontShare(texture);
        return texture;
    }

    public float Front(Texture2D texture) => _front.TryGetValue(texture, out var share) ? share : 0f;

    // pixels above the inner contour are the front strip; a share past 0.28 is the plan itself
    internal static float FrontShare(Texture2D texture)
    {
        var width = texture.Width;
        var height = texture.Height;
        if (width < 1 || height < 3)
            return 0f;
        var pixels = new Color[width * height];
        texture.GetData(pixels);
        var span = new int[height];
        var sum = new float[height];
        var count = new int[height];
        for (var y = 0; y < height; y++)
        {
            var row = y * width;
            for (var x = 0; x < width; x++)
            {
                var pixel = pixels[row + x];
                if (pixel.A <= 20)
                    continue;
                span[y]++;
                if (pixel.R < 30 && pixel.G < 20 && pixel.B < 16)
                    continue;
                count[y]++;
                sum[y] += 0.3f * pixel.R + 0.6f * pixel.G + 0.1f * pixel.B;
            }
        }

        var first = -1;
        for (var y = 0; y < height; y++)
        {
            if (count[y] > 8)
            {
                first = y;
                break;
            }
        }

        if (first < 0)
            return 0f;
        var basis = sum[first] / count[first];
        for (var y = first + 2; y < height - 2; y++)
        {
            if (span[y] < 8 || count[y] > span[y] * 0.25f)
                continue;
            for (var next = y + 1; next < height && next < y + 6; next++)
            {
                if (count[next] <= span[y] * 0.4f)
                    continue;
                if (MathF.Abs(sum[next] / count[next] - basis) <= 10f)
                    break;
                var share = y / (float)height;
                return share < 0.04f || share > 0.28f ? 0f : share;
            }
        }

        return 0f;
    }

    public ClipSet? OpenClip(string folder, string name, bool recordMiss)
    {
        var relative = $"{folder}/clips/{name}.txt";
        if (_clips.TryGetValue(relative, out var cached))
            return cached;
        var path = Path.Combine(_root, folder, "clips", name + ".txt");
        if (!File.Exists(path))
        {
            if (recordMiss)
                Note(relative);
            _clips[relative] = null;
            return null;
        }

        var set = ClipSet.Parse(File.ReadAllText(path));
        _clips[relative] = set;
        return set;
    }

    public ClipSet? RestClip(string folder) => OpenClip(folder, "покой", false);

    public bool TryRegion(string name, out Rectangle region)
    {
        if (_regions.TryGetValue(name, out region))
            return true;
        Note("surfaces/map.txt:" + name);
        region = default;
        return false;
    }

    public void Note(string path)
    {
        if (_gapSet.Add(path))
            _gaps.Add(path);
    }

    public void Dispose()
    {
        foreach (var texture in _textures.Values)
            texture?.Dispose();
        _textures.Clear();
        Atlas?.Dispose();
        Atlas = null;
    }

    private void Check()
    {
        if (!File.Exists(Path.Combine(_root, "surfaces", "map.txt")))
            Note("surfaces/map.txt");
        var body = Open("player/body/0.png");
        var gun = Open("player/weapon/0.png");
        var pistol = Open("player/weapon/1.png");
        var cabinet = Open("cabinet/body/0.png");
        Open("cabinet/door/0.png");
        Open("cabinet/door/1.png");
        Open("cabinet/cornice/0.png");
        var arms = Open("beast/arms/0.png");
        var chest = Open("beast/chest/0.png");
        if (!Directory.Exists(Path.Combine(_root, "cabinet", "clips")))
            Note("cabinet/clips — нет файла, части в позе покоя");
        if (body != null && Front(body) != 0f)
            throw new InvalidOperationException("the player crown still had a face strip");

        if (gun != null && Front(gun) != 0f)
            throw new InvalidOperationException("the shotgun plan was cropped");
        var zombie = Open("zombie/head/0.png");
        if (zombie != null && Front(zombie) != 0f)
            throw new InvalidOperationException("the zombie crown still had a face strip");

        if (body != null && gun != null && gun.Width <= body.Width)
            throw new InvalidOperationException("the prepared shotgun is shorter than the torso");
        if (gun != null && pistol != null && pistol.Width >= gun.Width)
            throw new InvalidOperationException("the pistol is longer than the shotgun");
        if (body != null && cabinet != null && cabinet.Height <= body.Height)
            throw new InvalidOperationException("the cabinet is shorter than the player");
        if (arms != null && chest != null && arms.Width <= chest.Width)
            throw new InvalidOperationException("the beast arms are narrower than the chest");
        var womb = OpenClip("womb", "шаг", false);
        if (womb != null && womb.Try(0, "chest", out var chest0) && womb.Try(0, "head", out var head0)
            && womb.Try(0, "legs", out var legs0) && womb.Try(3, "legs", out var legs3)
            && (MathF.Abs(head0.Y) > 0.001f || MathF.Abs(chest0.Y) > 0.001f || MathF.Abs(legs0.Y) > 0.001f
                || head0.X >= chest0.X || legs0.X <= chest0.X || legs0.X - head0.X < 1f
                || MathF.Abs(legs3.X - legs0.X) < 0.02f || MathF.Abs(legs3.Yaw - 140f) > 8f || MathF.Abs(legs3.Y) > 0.001f))
            throw new InvalidOperationException("the womb step left the bridge");
        var walk = OpenClip("zombie", "шаг", false);
        if (walk != null && walk.Try(0, "legs", out var plant) && walk.Try(1, "legs", out var swing)
            && MathF.Abs(swing.X - plant.X) < 0.02f && MathF.Abs(swing.Yaw - plant.Yaw) < 1f)
            throw new InvalidOperationException("the zombie step spun in place");
        var strike = OpenClip("zombie", "удар", false);
        if (strike != null && strike.Try(1, "arms", out var hand) && strike.Try(1, "head", out var crown)
            && (hand.X <= crown.X || MathF.Abs(hand.Pitch) > 8f))
            throw new InvalidOperationException("the zombie hand did not reach forward");
        var close = OpenClip("beast", "сведение", false);
        if (close != null && close.Try(1, "arms", out var fists) && close.Try(1, "head", out var beastHead)
            && (fists.X <= beastHead.X || MathF.Abs(fists.Pitch) > 8f))
            throw new InvalidOperationException("the beast fists did not meet in front");
        var playerStep = OpenClip("player", "шаг", false);
        if (playerStep != null && playerStep.Try(0, "leg-l", out var leadL) && playerStep.Try(0, "leg-r", out var trailR)
            && playerStep.Try(2, "leg-l", out var trailL) && playerStep.Try(2, "leg-r", out var leadR)
            && (leadL.Y >= 0f || trailR.Y <= 0f || leadL.X <= trailR.X || leadR.X <= trailL.X
                || MathF.Abs(leadL.Y) < 0.05f || MathF.Abs(trailR.Y) < 0.05f))
            throw new InvalidOperationException("the player step kept both feet on one side");
        var born = OpenClip("womb", "роды", false);
        if (born != null && !born.Try(2, "crab", out _))
            throw new InvalidOperationException("the birth clip did not place the crab");
    }

    private void LoadMap()
    {
        Atlas = Open("surfaces/atlas.png");
        var path = Path.Combine(_root, "surfaces", "map.txt");
        if (!File.Exists(path))
            return;
        var lines = File.ReadAllLines(path);
        for (var i = 0; i < lines.Length; i++)
        {
            var bits = lines[i].Split(',');
            if (bits.Length < 5)
                continue;
            if (!int.TryParse(bits[1].Trim(), out var x) || !int.TryParse(bits[2].Trim(), out var y)
                || !int.TryParse(bits[3].Trim(), out var w) || !int.TryParse(bits[4].Trim(), out var h))
                continue;
            _regions[bits[0].Trim()] = new Rectangle(x, y, w, h);
        }

        LiftGround();
    }

    // the source range is about 0..48, so a lift that only multiplies stays a flat field under the cone
    private void LiftGround()
    {
        if (Atlas == null)
            return;
        var pixels = new Color[Atlas.Width * Atlas.Height];
        Atlas.GetData(pixels);
        // painted ground keeps its own dark range; stretching it turns stones white and gaps into ink
        string[] names = ["дверь"];
        for (var n = 0; n < names.Length; n++)
        {
            if (!_regions.TryGetValue(names[n], out var region))
                continue;
            Stretch(pixels, Atlas.Width, Atlas.Height, region);
        }

        Atlas.SetData(pixels);
    }

    private static void Stretch(Color[] pixels, int width, int height, Rectangle region)
    {
        var hist = new int[256];
        var seen = 0;
        var x1 = Math.Min(region.Right, width);
        var y1 = Math.Min(region.Bottom, height);
        for (var y = region.Y; y < y1; y++)
        {
            for (var x = region.X; x < x1; x++)
            {
                var pixel = pixels[y * width + x];
                if (pixel.A == 0)
                    continue;
                hist[Luma(pixel)]++;
                seen++;
            }
        }

        if (seen < 16)
            return;
        var lo = Percentile(hist, seen, 2);
        var hi = Percentile(hist, seen, 98);
        if (hi <= lo)
            hi = lo + 1;
        for (var y = region.Y; y < y1; y++)
        {
            for (var x = region.X; x < x1; x++)
            {
                var i = y * width + x;
                var pixel = pixels[i];
                if (pixel.A == 0)
                    continue;
                var lum = Luma(pixel);
                var t = (lum - lo) / (float)(hi - lo);
                if (t < 0f)
                    t = 0f;
                if (t > 1f)
                    t = 1f;
                var target = 32f + t * 100f;
                var scale = lum < 1 ? target : target / lum;
                pixels[i] = new Color(Scale(pixel.R, scale), Scale(pixel.G, scale), Scale(pixel.B, scale), pixel.A);
            }
        }
    }

    private static int Luma(Color pixel) => (pixel.R * 30 + pixel.G * 59 + pixel.B * 11) / 100;

    private static int Percentile(int[] hist, int seen, int percent)
    {
        var need = seen * percent / 100;
        if (need < 1)
            need = 1;
        var acc = 0;
        for (var i = 0; i < hist.Length; i++)
        {
            acc += hist[i];
            if (acc >= need)
                return i;
        }

        return 255;
    }

    // headroom under the lantern add; a higher peak plus the cone clips the boards to one color
    internal const int GroundPeak = 159;

    private static byte Scale(byte channel, float scale)
    {
        var value = (int)(channel * scale);
        return value > GroundPeak ? (byte)GroundPeak : (byte)value;
    }

    private static bool TryPlate(Color[] pixels, out int plate)
    {
        var counts = new Dictionary<int, int>();
        for (var i = 0; i < pixels.Length; i++)
        {
            var pixel = pixels[i];
            if (pixel.A == 0 || pixel.R >= 24 || pixel.G >= 24 || pixel.B >= 24)
                continue;
            var key = (pixel.R << 16) | (pixel.G << 8) | pixel.B;
            counts[key] = counts.TryGetValue(key, out var n) ? n + 1 : 1;
        }

        plate = 0;
        var best = 0;
        var next = 0;
        foreach (var pair in counts)
        {
            if (pair.Value > best)
            {
                next = best;
                best = pair.Value;
                plate = pair.Key;
            }
            else if (pair.Value > next)
                next = pair.Value;
        }

        return best >= 64 && best >= next * 8;
    }

    private static byte Lift(byte channel)
    {
        var lifted = 24 + channel * 4;
        return lifted > 255 ? (byte)255 : (byte)lifted;
    }

    private static void Punch(Texture2D texture, bool liftTree, bool lampPlate)
    {
        var pixels = new Color[texture.Width * texture.Height];
        texture.GetData(pixels);
        var changed = false;
        for (var i = 0; i < pixels.Length; i++)
        {
            var pixel = pixels[i];
            if (pixel.A == 0)
                continue;
            if (SpritePaint.Crimson(pixel.R, pixel.G, pixel.B))
            {
                pixels[i] = Color.Transparent;
                changed = true;
            }
        }

        // the lamp plate is a thin dark frame, not a quarter of the canvas
        if (lampPlate && TryPlate(pixels, out var plate))
        {
            var red = (byte)((plate >> 16) & 255);
            var green = (byte)((plate >> 8) & 255);
            var blue = (byte)(plate & 255);
            for (var i = 0; i < pixels.Length; i++)
            {
                var pixel = pixels[i];
                if (pixel.A == 0 || pixel.R != red || pixel.G != green || pixel.B != blue)
                    continue;
                pixels[i] = Color.Transparent;
                changed = true;
            }
        }

        if (liftTree)
        {
            for (var i = 0; i < pixels.Length; i++)
            {
                var pixel = pixels[i];
                if (pixel.A == 0)
                    continue;
                pixels[i] = new Color(Lift(pixel.R), Lift(pixel.G), Lift(pixel.B), pixel.A);
                changed = true;
            }
        }

        if (changed)
            texture.SetData(pixels);
    }

    private static string FindRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 6 && dir != null; i++)
        {
            var art = Path.Combine(dir, "art");
            if (File.Exists(Path.Combine(art, "surfaces", "map.txt")))
                return art;
            dir = Path.GetDirectoryName(dir);
        }

        return Path.Combine(AppContext.BaseDirectory, "art");
    }
}
