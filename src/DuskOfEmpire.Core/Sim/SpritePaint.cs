using System.IO.Compression;
using System.Numerics;
using DuskOfEmpire.Core.Math;

namespace DuskOfEmpire.Core.Sim;

public static class SpritePaint
{
    public readonly record struct Bounds(int Width, int Height, int MinX, int MinY, int MaxX, int MaxY);

    public static bool Crimson(byte r, byte g, byte b) =>
        g < 40 && r > g + 30 && b > g + 8 && r > 40 && b < r;

    public static Bounds Read(string path)
    {
        var pixels = Decode(File.ReadAllBytes(path), out var width, out var height);
        var col = new int[width];
        var rowCount = new int[height];
        for (var y = 0; y < height; y++)
        {
            var row = y * width * 4;
            for (var x = 0; x < width; x++)
            {
                var i = row + x * 4;
                if (pixels[i + 3] < 16 || Crimson(pixels[i], pixels[i + 1], pixels[i + 2]))
                    continue;
                col[x]++;
                rowCount[y]++;
            }
        }

        var minX = width;
        var minY = height;
        var maxX = -1;
        var maxY = -1;
        for (var x = 0; x < width; x++)
        {
            if (col[x] < 3)
                continue;
            if (x < minX)
                minX = x;
            if (x > maxX)
                maxX = x;
        }

        for (var y = 0; y < height; y++)
        {
            if (rowCount[y] < 3)
                continue;
            if (y < minY)
                minY = y;
            if (y > maxY)
                maxY = y;
        }

        if (maxX < 0)
            return new Bounds(width, height, 0, 0, width - 1, height - 1);
        return new Bounds(width, height, minX, minY, maxX, maxY);
    }

    // image Y grows toward world -X; image X grows toward world +Y. Same quad as the frame.
    public static Aabb World(Bounds paint, Vector2 at)
    {
        var ppm = FrameRules.PixelsPerMeter;
        var min = new Vector2(
            at.X + (paint.Height * 0.5f - (paint.MaxY + 1)) / ppm,
            at.Y + (paint.MinX - paint.Width * 0.5f) / ppm);
        var max = new Vector2(
            at.X + (paint.Height * 0.5f - paint.MinY) / ppm,
            at.Y + (paint.MaxX + 1 - paint.Width * 0.5f) / ppm);
        return new Aabb(min, max);
    }

    private static byte[] Decode(byte[] file, out int width, out int height)
    {
        ReadOnlySpan<byte> sig = [137, 80, 78, 71, 13, 10, 26, 10];
        if (file.Length < 8 || !file.AsSpan(0, 8).SequenceEqual(sig))
            throw new InvalidOperationException("a sprite was not a png");
        width = 0;
        height = 0;
        using var idat = new MemoryStream();
        var cursor = 8;
        while (cursor + 8 <= file.Length)
        {
            var length = ReadInt(file, cursor);
            var type = System.Text.Encoding.ASCII.GetString(file, cursor + 4, 4);
            var data = cursor + 8;
            if (data + length > file.Length)
                throw new InvalidOperationException("a sprite png was cut");
            if (type == "IHDR")
            {
                width = ReadInt(file, data);
                height = ReadInt(file, data + 4);
                if (file[data + 8] != 8 || file[data + 9] != 6)
                    throw new InvalidOperationException("a sprite png was not rgba");
            }
            else if (type == "IDAT")
            {
                idat.Write(file, data, length);
            }
            else if (type == "IEND")
            {
                break;
            }

            cursor = data + length + 4;
        }

        if (width < 1 || height < 1)
            throw new InvalidOperationException("a sprite png had no size");
        idat.Position = 0;
        using var zlib = new ZLibStream(idat, CompressionMode.Decompress);
        var raw = new byte[(width * 4 + 1) * height];
        var filled = 0;
        while (filled < raw.Length)
        {
            var n = zlib.Read(raw, filled, raw.Length - filled);
            if (n == 0)
                throw new InvalidOperationException("a sprite png ended early");
            filled += n;
        }

        var pixels = new byte[width * height * 4];
        var stride = width * 4;
        var prior = new byte[stride];
        var row = new byte[stride];
        for (var y = 0; y < height; y++)
        {
            var filter = raw[y * (stride + 1)];
            var start = y * (stride + 1) + 1;
            for (var i = 0; i < stride; i++)
            {
                var left = i >= 4 ? row[i - 4] : 0;
                var up = prior[i];
                var upLeft = i >= 4 ? prior[i - 4] : 0;
                var value = filter switch
                {
                    0 => raw[start + i],
                    1 => raw[start + i] + left,
                    2 => raw[start + i] + up,
                    3 => raw[start + i] + ((left + up) >> 1),
                    4 => raw[start + i] + Paeth(left, up, upLeft),
                    _ => throw new InvalidOperationException("a sprite png filter was unknown"),
                };
                row[i] = (byte)value;
            }

            Buffer.BlockCopy(row, 0, pixels, y * stride, stride);
            Buffer.BlockCopy(row, 0, prior, 0, stride);
        }

        return pixels;
    }

    private static int ReadInt(byte[] file, int at) =>
        (file[at] << 24) | (file[at + 1] << 16) | (file[at + 2] << 8) | file[at + 3];

    private static int Paeth(int left, int up, int upLeft)
    {
        var p = left + up - upLeft;
        var pa = System.Math.Abs(p - left);
        var pb = System.Math.Abs(p - up);
        var pc = System.Math.Abs(p - upLeft);
        if (pa <= pb && pa <= pc)
            return left;
        if (pb <= pc)
            return up;
        return upLeft;
    }
}
