namespace NuvTools.AspNetCore.Blazor.Components.QrCode;

/// <summary>
/// The module grid of one symbol while it is built: function patterns, data placement, masking,
/// format and version information, and the mask penalty. Indexed [row, column].
/// </summary>
internal sealed class QrGrid
{
    private readonly int _version;
    private readonly int _size;
    private readonly bool[,] _function;

    public QrGrid(int version)
    {
        _version = version;
        _size = version * 4 + 17;
        Modules = new bool[_size, _size];
        _function = new bool[_size, _size];
    }

    public bool[,] Modules { get; }

    public void DrawFunctionPatterns()
    {
        for (var i = 0; i < _size; i++)
        {
            Set(6, i, i % 2 == 0);
            Set(i, 6, i % 2 == 0);
        }

        DrawFinder(3, 3);
        DrawFinder(_size - 4, 3);
        DrawFinder(3, _size - 4);

        var positions = QrTables.AlignmentPositions(_version);
        var last = positions.Length - 1;

        for (var i = 0; i < positions.Length; i++)
            for (var j = 0; j < positions.Length; j++)
                if (!(i == 0 && j == 0) && !(i == 0 && j == last) && !(i == last && j == 0))
                    DrawAlignment(positions[i], positions[j]);

        DrawFormat(QrCodeErrorCorrection.Medium, 0); // reserves the area; drawn for real after masking
        DrawVersion();
    }

    /// <summary>Places the codewords in the two-column zigzag, bottom-right first, skipping function modules.</summary>
    public void DrawCodewords(byte[] codewords)
    {
        var bit = 0;
        var total = codewords.Length * 8;

        for (var right = _size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5; // the vertical timing column

            var upward = ((right + 1) & 2) == 0;

            for (var step = 0; step < _size; step++)
            {
                var y = upward ? _size - 1 - step : step;

                for (var j = 0; j < 2; j++)
                {
                    var x = right - j;
                    if (_function[y, x] || bit >= total) continue;

                    Modules[y, x] = ((codewords[bit >> 3] >> (7 - (bit & 7))) & 1) != 0;
                    bit++;
                }
            }
        }
    }

    /// <summary>XORs the mask over the data modules. Applying the same mask twice undoes it.</summary>
    public void ApplyMask(int mask)
    {
        for (var y = 0; y < _size; y++)
        {
            for (var x = 0; x < _size; x++)
            {
                if (_function[y, x]) continue;

                var invert = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => (x / 3 + y / 2) % 2 == 0,
                    5 => x * y % 2 + x * y % 3 == 0,
                    6 => (x * y % 2 + x * y % 3) % 2 == 0,
                    _ => ((x + y) % 2 + x * y % 3) % 2 == 0
                };

                if (invert) Modules[y, x] = !Modules[y, x];
            }
        }
    }

    /// <summary>Level and mask, BCH-protected, in both copies, plus the always-dark module.</summary>
    public void DrawFormat(QrCodeErrorCorrection level, int mask)
    {
        var data = QrTables.FormatBits[(int)level] << 3 | mask;
        var remainder = data;
        for (var i = 0; i < 10; i++) remainder = (remainder << 1) ^ ((remainder >> 9) * 0x537);
        var bits = (data << 10 | remainder) ^ 0x5412;

        bool Bit(int i) => ((bits >> i) & 1) != 0;

        // Around the top-left finder.
        for (var i = 0; i <= 5; i++) Set(i, 8, Bit(i));
        Set(7, 8, Bit(6));
        Set(8, 8, Bit(7));
        Set(8, 7, Bit(8));
        for (var i = 9; i < 15; i++) Set(8, 14 - i, Bit(i));

        // Split between the other two finders.
        for (var i = 0; i < 8; i++) Set(8, _size - 1 - i, Bit(i));
        for (var i = 8; i < 15; i++) Set(_size - 15 + i, 8, Bit(i));
        Set(_size - 8, 8, true);
    }

    /// <summary>Penalty of the current masked grid (ISO/IEC 18004, 7.8.3). Lower is easier to scan.</summary>
    public int Penalty()
    {
        var penalty = 0;

        // N1 runs of five or more, N3 finder-like patterns: rows and columns alike.
        for (var line = 0; line < _size; line++)
        {
            penalty += LinePenalty(i => Modules[line, i]);
            penalty += LinePenalty(i => Modules[i, line]);
        }

        // N2: 2x2 blocks of one colour.
        for (var y = 0; y < _size - 1; y++)
            for (var x = 0; x < _size - 1; x++)
            {
                var colour = Modules[y, x];
                if (colour == Modules[y, x + 1] && colour == Modules[y + 1, x] && colour == Modules[y + 1, x + 1])
                    penalty += 3;
            }

        // N4: distance of the dark share from 50%, in steps of 5%.
        var dark = 0;
        foreach (var module in Modules) if (module) dark++;
        var total = _size * _size;
        penalty += (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1 is var k and > 0 ? k * 10 : 0;

        return penalty;
    }

    private int LinePenalty(Func<int, bool> at)
    {
        var penalty = 0;
        var run = 1;

        for (var i = 1; i < _size; i++)
        {
            if (at(i) == at(i - 1))
            {
                run++;
                continue;
            }

            if (run >= 5) penalty += run - 2;
            run = 1;
        }

        if (run >= 5) penalty += run - 2;

        // 1:1:3:1:1 with four light modules on either side.
        for (var i = 0; i + 11 <= _size; i++)
        {
            if (Matches(at, i, Finder, LightRun) || Matches(at, i, LightRun, Finder))
                penalty += 40;
        }

        return penalty;
    }

    private static readonly bool[] Finder = [true, false, true, true, true, false, true];
    private static readonly bool[] LightRun = [false, false, false, false];

    private static bool Matches(Func<int, bool> at, int start, bool[] first, bool[] second)
    {
        for (var i = 0; i < first.Length; i++)
            if (at(start + i) != first[i]) return false;

        for (var i = 0; i < second.Length; i++)
            if (at(start + first.Length + i) != second[i]) return false;

        return true;
    }

    private void DrawVersion()
    {
        if (_version < 7) return;

        var remainder = _version;
        for (var i = 0; i < 12; i++) remainder = (remainder << 1) ^ ((remainder >> 11) * 0x1F25);
        var bits = _version << 12 | remainder;

        for (var i = 0; i < 18; i++)
        {
            var dark = ((bits >> i) & 1) != 0;
            var a = _size - 11 + i % 3;
            var b = i / 3;
            Set(b, a, dark);
            Set(a, b, dark);
        }
    }

    private void DrawFinder(int centreX, int centreY)
    {
        for (var dy = -4; dy <= 4; dy++)
            for (var dx = -4; dx <= 4; dx++)
            {
                var x = centreX + dx;
                var y = centreY + dy;
                if (x < 0 || x >= _size || y < 0 || y >= _size) continue;

                var distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
                Set(y, x, distance != 2 && distance != 4);
            }
    }

    private void DrawAlignment(int centreX, int centreY)
    {
        for (var dy = -2; dy <= 2; dy++)
            for (var dx = -2; dx <= 2; dx++)
                Set(centreY + dy, centreX + dx, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
    }

    private void Set(int row, int column, bool dark)
    {
        Modules[row, column] = dark;
        _function[row, column] = true;
    }
}
