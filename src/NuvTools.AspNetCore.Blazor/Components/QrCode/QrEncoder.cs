using System.Text;

namespace NuvTools.AspNetCore.Blazor.Components.QrCode;

/// <summary>
/// Encodes text as a QR code (ISO/IEC 18004, model 2): UTF-8 in byte mode, the smallest version that
/// fits, and the mask with the lowest penalty. Returns the module grid without the quiet zone,
/// indexed [row, column], <c>true</c> for dark.
/// </summary>
internal static class QrEncoder
{
    public const int MaxVersion = 40;

    public static bool[,] Encode(string text, QrCodeErrorCorrection level) => Encode(text, level, mask: null);

    /// <param name="text">The text to encode.</param>
    /// <param name="level">Error correction level.</param>
    /// <param name="mask">A fixed mask (0 to 7), or <c>null</c> to pick the best one.</param>
    public static bool[,] Encode(string text, QrCodeErrorCorrection level, int? mask)
    {
        var data = Encoding.UTF8.GetBytes(text);
        var version = ChooseVersion(data.Length, level);
        var codewords = AddErrorCorrection(DataCodewords(data, version, level), version, level);

        var grid = new QrGrid(version);
        grid.DrawFunctionPatterns();
        grid.DrawCodewords(codewords);

        if (mask is int fixedMask)
        {
            grid.ApplyMask(fixedMask);
            grid.DrawFormat(level, fixedMask);
            return grid.Modules;
        }

        var best = 0;
        var bestPenalty = int.MaxValue;

        for (var candidate = 0; candidate < 8; candidate++)
        {
            grid.ApplyMask(candidate);
            grid.DrawFormat(level, candidate);
            var penalty = grid.Penalty();

            if (penalty < bestPenalty)
            {
                best = candidate;
                bestPenalty = penalty;
            }

            grid.ApplyMask(candidate); // XOR again: back to unmasked
        }

        grid.ApplyMask(best);
        grid.DrawFormat(level, best);
        return grid.Modules;
    }

    private static int ChooseVersion(int length, QrCodeErrorCorrection level)
    {
        for (var version = 1; version <= MaxVersion; version++)
        {
            var bits = 4 + (version < 10 ? 8 : 16) + length * 8;
            if (bits <= QrTables.DataCodewords(version, level) * 8) return version;
        }

        throw new ArgumentException($"The text is too long for a QR code at {level} error correction.", "value");
    }

    /// <summary>Mode, length, data, terminator and padding, as the version's data codewords.</summary>
    private static byte[] DataCodewords(byte[] data, int version, QrCodeErrorCorrection level)
    {
        var capacity = QrTables.DataCodewords(version, level);
        var bits = new BitWriter(capacity);

        bits.Append(0b0100, 4); // byte mode
        bits.Append(data.Length, version < 10 ? 8 : 16);
        foreach (var value in data) bits.Append(value, 8);

        bits.Append(0, Math.Min(4, capacity * 8 - bits.Length));
        bits.Append(0, (8 - bits.Length % 8) % 8);

        for (var pad = 0xEC; bits.Length < capacity * 8; pad ^= 0xEC ^ 0x11)
            bits.Append(pad, 8);

        return bits.ToArray();
    }

    /// <summary>Splits the data into blocks, adds each block's error correction and interleaves them.</summary>
    private static byte[] AddErrorCorrection(byte[] data, int version, QrCodeErrorCorrection level)
    {
        var blockCount = QrTables.EccBlocks[(int)level][version];
        var eccLength = QrTables.EccCodewordsPerBlock[(int)level][version];
        var rawCodewords = QrTables.RawDataModules(version) / 8;
        var shortBlocks = blockCount - rawCodewords % blockCount;
        var shortDataLength = rawCodewords / blockCount - eccLength;
        var divisor = ReedSolomon.Divisor(eccLength);

        var dataBlocks = new byte[blockCount][];
        var eccBlocks = new byte[blockCount][];

        for (int i = 0, offset = 0; i < blockCount; i++)
        {
            var length = shortDataLength + (i < shortBlocks ? 0 : 1);
            dataBlocks[i] = data[offset..(offset + length)];
            eccBlocks[i] = ReedSolomon.Remainder(dataBlocks[i], divisor);
            offset += length;
        }

        var result = new List<byte>(rawCodewords);

        for (var i = 0; i <= shortDataLength; i++)
            foreach (var block in dataBlocks)
                if (i < block.Length) result.Add(block[i]);

        for (var i = 0; i < eccLength; i++)
            foreach (var block in eccBlocks)
                result.Add(block[i]);

        return [.. result];
    }
}
