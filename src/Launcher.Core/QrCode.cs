using System.Text;

namespace BlackOrbital.Core;

/// <summary>
/// Un QR code (ISO/IEC 18004) : octets UTF-8, correction de niveau M, qui résiste à 15 % de dégâts. Calculé ici, rien ne part sur le réseau.
/// </summary>
public sealed class QrCode
{
    /// <summary>Au-delà, les carrés seraient trop petits pour un téléphone tenu devant l'écran.</summary>
    private const int MostVersions = 20;

    // Par version, à partir de 1 : octets de correction par bloc, et nombre de blocs.
    private static readonly byte[] s_correction = [10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26],
        s_blocks = [1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16];

    private readonly bool[] _dark, _reserved;
    private readonly int _version;

    /// <summary>Nombre de carrés par côté.</summary>
    public int Size { get; }

    /// <summary>Vrai pour un carré noir.</summary>
    public bool this[int x, int y] => _dark[y * Size + x];

    /// <summary>Null si le texte est vide ou trop long.</summary>
    public static QrCode? Encode(string text)
    {
        var data = Encoding.UTF8.GetBytes(text);
        if (data.Length == 0) return null;
        for (var version = 1; version <= MostVersions; version++)
            if (4 + LengthBits(version) + data.Length * 8 <= DataBytes(version) * 8) return new(version, data);
        return null;
    }

    private QrCode(int version, byte[] data)
    {
        _version = version;
        Size = version * 4 + 17;
        _dark = new bool[Size * Size];
        _reserved = new bool[Size * Size];
        DrawPatterns();
        DrawData(WithCorrection(Pack(data)));

        // Huit masques possibles : le moins gênant pour un lecteur est gardé.
        int best = 0, least = int.MaxValue;
        for (var mask = 0; mask < 8; mask++)
        {
            Mask(mask);
            DrawFormat(mask);
            var penalty = Penalty();
            if (penalty < least) (best, least) = (mask, penalty);
            Mask(mask); // l'appliquer deux fois le retire
        }
        Mask(best);
        DrawFormat(best);
    }

    private static int LengthBits(int version) => version < 10 ? 8 : 16;

    /// <summary>Carrés libres une fois tous les repères posés.</summary>
    private static int RawBits(int version)
    {
        var bits = (16 * version + 128) * version + 64;
        if (version >= 2)
        {
            var marks = version / 7 + 2;
            bits -= (25 * marks - 10) * marks - 55;
            if (version >= 7) bits -= 36;
        }
        return bits;
    }

    private static int DataBytes(int version) => RawBits(version) / 8 - s_correction[version - 1] * s_blocks[version - 1];

    private byte[] Pack(byte[] data)
    {
        var bytes = new byte[DataBytes(_version)];
        var position = 0;
        Add(4, 4); // des octets
        Add(data.Length, LengthBits(_version));
        foreach (var value in data) Add(value, 8);
        position += Math.Min(4, bytes.Length * 8 - position); // quatre zéros de fin
        for (int i = (position + 7) / 8, pad = 0xEC; i < bytes.Length; i++, pad ^= 0xEC ^ 0x11) bytes[i] = (byte)pad;
        return bytes;

        void Add(int value, int bits)
        {
            for (var i = bits - 1; i >= 0; i--, position++) bytes[position >> 3] |= (byte)((value >> i & 1) << (7 - (position & 7)));
        }
    }

    /// <summary>Coupe les données en blocs, ajoute à chacun sa correction de Reed-Solomon, puis les entrelace.</summary>
    private byte[] WithCorrection(byte[] data)
    {
        int count = s_blocks[_version - 1], extra = s_correction[_version - 1], total = RawBits(_version) / 8;
        int shortBlocks = count - total % count, shortLength = total / count - extra;
        var divisor = Divisor(extra);
        var blocks = new (byte[] Data, byte[] Correction)[count];
        for (int i = 0, from = 0; i < count; i++)
        {
            var length = shortLength + (i < shortBlocks ? 0 : 1);
            var block = data.AsSpan(from, length).ToArray();
            blocks[i] = (block, Remainder(block, divisor));
            from += length;
        }
        var result = new List<byte>(total);
        for (var i = 0; i <= shortLength; i++)
            foreach (var (block, _) in blocks) if (i < block.Length) result.Add(block[i]);
        for (var i = 0; i < extra; i++)
            foreach (var (_, correction) in blocks) result.Add(correction[i]);
        return [.. result];
    }

    private static byte[] Divisor(int degree)
    {
        var result = new byte[degree];
        result[^1] = 1;
        var root = 1;
        for (var i = 0; i < degree; i++)
        {
            for (var j = 0; j < degree; j++) result[j] = (byte)(Multiply(result[j], root) ^ (j + 1 < degree ? result[j + 1] : 0));
            root = Multiply(root, 2);
        }
        return result;
    }

    private static byte[] Remainder(byte[] data, byte[] divisor)
    {
        var result = new byte[divisor.Length];
        foreach (var value in data)
        {
            var factor = value ^ result[0];
            Array.Copy(result, 1, result, 0, result.Length - 1);
            result[^1] = 0;
            for (var i = 0; i < result.Length; i++) result[i] ^= (byte)Multiply(divisor[i], factor);
        }
        return result;
    }

    /// <summary>Produit dans le corps à 256 éléments du QR code.</summary>
    private static int Multiply(int a, int b)
    {
        var product = 0;
        for (var i = 7; i >= 0; i--)
        {
            product = product << 1 ^ (product >> 7) * 0x11D;
            product ^= (b >> i & 1) * a;
        }
        return product;
    }

    private void DrawPatterns()
    {
        for (var i = 0; i < Size; i++)
        {
            Reserve(6, i, i % 2 == 0);
            Reserve(i, 6, i % 2 == 0);
        }
        Corner(3, 3);
        Corner(Size - 4, 3);
        Corner(3, Size - 4);
        if (_version > 1)
        {
            var places = Alignment();
            for (var i = 0; i < places.Length; i++)
                for (var j = 0; j < places.Length; j++)
                {
                    if (i == 0 && j == 0 || i == 0 && j == places.Length - 1 || i == places.Length - 1 && j == 0) continue; // trois coins sont déjà pris
                    for (var dy = -2; dy <= 2; dy++)
                        for (var dx = -2; dx <= 2; dx++) Reserve(places[i] + dx, places[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                }
        }
        DrawFormat(0); // réserve sa place
        if (_version < 7) return;
        var rest = _version;
        for (var i = 0; i < 12; i++) rest = rest << 1 ^ (rest >> 11) * 0x1F25;
        var bits = _version << 12 | rest;
        for (var i = 0; i < 18; i++)
        {
            int near = Size - 11 + i % 3, far = i / 3;
            Reserve(near, far, (bits >> i & 1) != 0);
            Reserve(far, near, (bits >> i & 1) != 0);
        }

        void Corner(int x, int y)
        {
            for (var dy = -4; dy <= 4; dy++)
                for (var dx = -4; dx <= 4; dx++)
                    if (x + dx >= 0 && x + dx < Size && y + dy >= 0 && y + dy < Size) Reserve(x + dx, y + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) is not (2 or 4));
        }
    }

    private int[] Alignment()
    {
        var count = _version / 7 + 2;
        var step = (_version * 8 + count * 3 + 5) / (count * 4 - 4) * 2;
        var places = new int[count];
        places[0] = 6;
        for (int i = count - 1, place = Size - 7; i > 0; i--, place -= step) places[i] = place;
        return places;
    }

    private void DrawFormat(int mask)
    {
        var rest = mask; // le niveau M s'écrit 00
        for (var i = 0; i < 10; i++) rest = rest << 1 ^ (rest >> 9) * 0x537;
        var bits = (mask << 10 | rest) ^ 0x5412;
        for (var i = 0; i < 15; i++)
        {
            var dark = (bits >> i & 1) != 0;
            // Deux copies : autour du premier coin, puis partagée entre les deux autres.
            if (i < 6) Reserve(8, i, dark);
            else if (i < 8) Reserve(8, i + 1, dark);
            else if (i == 8) Reserve(7, 8, dark);
            else Reserve(14 - i, 8, dark);
            if (i < 8) Reserve(Size - 1 - i, 8, dark);
            else Reserve(8, Size - 15 + i, dark);
        }
        Reserve(8, Size - 8, true);
    }

    private void DrawData(byte[] data)
    {
        var i = 0;
        for (var right = Size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5; // la colonne du repère ne contient rien
            for (var step = 0; step < Size; step++)
                for (var j = 0; j < 2; j++)
                {
                    int x = right - j, y = (right + 1 & 2) == 0 ? Size - 1 - step : step;
                    if (_reserved[y * Size + x] || i >= data.Length * 8) continue;
                    _dark[y * Size + x] = (data[i >> 3] >> (7 - (i & 7)) & 1) != 0;
                    i++;
                }
        }
    }

    private void Mask(int mask)
    {
        for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
            {
                var flip = mask switch
                {
                    0 => (x + y) % 2,
                    1 => y % 2,
                    2 => x % 3,
                    3 => (x + y) % 3,
                    4 => (x / 3 + y / 2) % 2,
                    5 => x * y % 2 + x * y % 3,
                    6 => (x * y % 2 + x * y % 3) % 2,
                    _ => ((x + y) % 2 + x * y % 3) % 2
                } == 0;
                _dark[y * Size + x] ^= flip && !_reserved[y * Size + x];
            }
    }

    /// <summary>Gêne pour un lecteur : longues suites, pavés, motifs proches d'un coin, déséquilibre entre noir et blanc.</summary>
    private int Penalty()
    {
        int penalty = 0, dark = _dark.Count(d => d);
        for (var line = 0; line < Size; line++)
            for (var side = 0; side < 2; side++)
            {
                int run = 0, history = 0;
                for (var i = 0; i < Size; i++)
                {
                    bool now = At(i), before = i > 0 && At(i - 1);
                    run = i > 0 && now == before ? run + 1 : 1;
                    if (run == 5) penalty += 3;
                    else if (run > 5) penalty++;
                    history = (history << 1 | (now ? 1 : 0)) & 0x7FF;
                    if (i >= 10 && history is 0b10111010000 or 0b00001011101) penalty += 40;
                }

                bool At(int i) => side == 0 ? this[i, line] : this[line, i];
            }
        for (var y = 0; y < Size - 1; y++)
            for (var x = 0; x < Size - 1; x++)
                if (this[x, y] == this[x + 1, y] && this[x, y] == this[x, y + 1] && this[x, y] == this[x + 1, y + 1]) penalty += 3;
        return penalty + Math.Abs(dark * 20 - Size * Size * 10) / (Size * Size) * 10;
    }

    private void Reserve(int x, int y, bool dark) => (_dark[y * Size + x], _reserved[y * Size + x]) = (dark, true);
}
