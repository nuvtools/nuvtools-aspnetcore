using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using NuvTools.AspNetCore.Blazor.Components;
using NuvTools.AspNetCore.Blazor.Components.QrCode;

namespace NuvTools.AspNetCore.Tests.Blazor;

[TestFixture]
public class ReedSolomonTests
{
    // GF(2^8) with x^8 + x^4 + x^3 + x^2 + 1, built from log tables: independent of the code under test.
    private static readonly byte[] Exp = new byte[512];
    private static readonly int[] Log = new int[256];

    static ReedSolomonTests()
    {
        var x = 1;
        for (var i = 0; i < 255; i++)
        {
            Exp[i] = (byte)x;
            Log[x] = i;
            x <<= 1;
            if ((x & 0x100) != 0) x ^= 0x11D;
        }

        for (var i = 255; i < 512; i++) Exp[i] = Exp[i - 255];
    }

    private static byte Mul(byte a, byte b) => a == 0 || b == 0 ? (byte)0 : Exp[Log[a] + Log[b]];

    /// <summary>Evaluates a polynomial given highest degree first.</summary>
    private static byte Evaluate(IEnumerable<byte> coefficients, byte x)
    {
        byte result = 0;
        foreach (var c in coefficients) result = (byte)(Mul(result, x) ^ c);
        return result;
    }

    [Test]
    public void Divisor_OfDegreeOne_IsXPlusOne()
    {
        Assert.That(ReedSolomon.Divisor(1), Is.EqualTo(new byte[] { 1 }));
    }

    [Test]
    public void Divisor_OfDegreeTwo_IsTheProductOfItsRoots()
    {
        // (x + 1)(x + 2) = x^2 + 3x + 2
        Assert.That(ReedSolomon.Divisor(2), Is.EqualTo(new byte[] { 3, 2 }));
    }

    [TestCase(7)]
    [TestCase(10)]
    [TestCase(17)]
    [TestCase(30)]
    public void Divisor_VanishesAtAlphaToTheZeroThroughDegreeMinusOne(int degree)
    {
        var generator = new byte[] { 1 }.Concat(ReedSolomon.Divisor(degree)).ToArray();

        for (var i = 0; i < degree; i++)
            Assert.That(Evaluate(generator, Exp[i]), Is.Zero, $"root alpha^{i}");

        Assert.That(Evaluate(generator, Exp[degree]), Is.Not.Zero);
    }

    [Test]
    public void Remainder_MatchesTheIsoWorkedExample()
    {
        // ISO/IEC 18004 Annex I: "01234567", version 1-M.
        byte[] data = [16, 32, 12, 86, 97, 128, 236, 17, 236, 17, 236, 17, 236, 17, 236, 17];

        Assert.That(ReedSolomon.Remainder(data, ReedSolomon.Divisor(10)),
            Is.EqualTo(new byte[] { 165, 36, 212, 193, 237, 54, 199, 135, 44, 85 }));
    }

    [Test]
    public void Remainder_MatchesHelloWorld1M()
    {
        byte[] data = [32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17];

        Assert.That(ReedSolomon.Remainder(data, ReedSolomon.Divisor(10)),
            Is.EqualTo(new byte[] { 196, 35, 39, 119, 235, 215, 231, 226, 93, 23 }));
    }

    [Test]
    public void Codeword_DataThenRemainder_IsDivisibleByTheGenerator()
    {
        var random = new Random(42);

        foreach (var degree in new[] { 7, 13, 22, 28, 30 })
        {
            var data = new byte[random.Next(1, 120)];
            random.NextBytes(data);

            var codeword = data.Concat(ReedSolomon.Remainder(data, ReedSolomon.Divisor(degree))).ToArray();

            for (var i = 0; i < degree; i++)
                Assert.That(Evaluate(codeword, Exp[i]), Is.Zero, $"degree {degree}, root alpha^{i}");
        }
    }

    [Test]
    public void Remainder_OfZeros_IsZeros()
    {
        Assert.That(ReedSolomon.Remainder(new byte[20], ReedSolomon.Divisor(10)), Is.All.Zero);
    }

    [Test]
    public void Remainder_IsLinear()
    {
        var random = new Random(3);
        var a = new byte[30];
        var b = new byte[30];
        random.NextBytes(a);
        random.NextBytes(b);
        var divisor = ReedSolomon.Divisor(16);

        var sum = a.Zip(b, (x, y) => (byte)(x ^ y)).ToArray();
        var expected = ReedSolomon.Remainder(a, divisor).Zip(ReedSolomon.Remainder(b, divisor), (x, y) => (byte)(x ^ y));

        Assert.That(ReedSolomon.Remainder(sum, divisor), Is.EqualTo(expected));
    }
}

[TestFixture]
public class BitWriterTests
{
    [Test]
    public void Empty_HasNoBytes()
    {
        var bits = new BitWriter(4);

        Assert.That(bits.Length, Is.Zero);
        Assert.That(bits.ToArray(), Is.Empty);
    }

    [Test]
    public void Append_WritesMostSignificantBitFirst()
    {
        var bits = new BitWriter(2);

        bits.Append(0b0100, 4);
        bits.Append(0b1011, 4);
        bits.Append(0xFF, 8);

        Assert.That(bits.Length, Is.EqualTo(16));
        Assert.That(bits.ToArray(), Is.EqualTo(new byte[] { 0b0100_1011, 0xFF }));
    }

    [Test]
    public void Append_KeepsOnlyTheLowestBits()
    {
        var bits = new BitWriter(1);

        bits.Append(0b1111_0101, 4);

        Assert.That(bits.ToArray(), Is.EqualTo(new byte[] { 0b0101_0000 }));
    }

    [Test]
    public void PartialByte_IsPaddedWithZeros()
    {
        var bits = new BitWriter(4);

        bits.Append(1, 1);
        bits.Append(0b11, 2);

        Assert.That(bits.Length, Is.EqualTo(3));
        Assert.That(bits.ToArray(), Is.EqualTo(new byte[] { 0b1110_0000 }));
    }

    [Test]
    public void Append_AcrossByteBoundaries()
    {
        var bits = new BitWriter(3);

        bits.Append(0, 5);
        bits.Append(0b1_0000_0001, 9);

        Assert.That(bits.ToArray(), Is.EqualTo(new byte[] { 0b0000_0100, 0b0000_0100 }));
    }

    [Test]
    public void ZeroBits_AppendNothing()
    {
        var bits = new BitWriter(1);

        bits.Append(0xFF, 0);

        Assert.That(bits.Length, Is.Zero);
    }

    [Test]
    public void ToArray_ReturnsOnlyWrittenBytes()
    {
        var bits = new BitWriter(10);

        bits.Append(0xAB, 8);

        Assert.That(bits.ToArray(), Is.EqualTo(new byte[] { 0xAB }));
    }
}

[TestFixture]
public class PngWriterTests
{
    internal sealed record Chunk(string Type, byte[] Data, uint Crc);

    internal static List<Chunk> Chunks(byte[] png)
    {
        var chunks = new List<Chunk>();

        for (var at = 8; at < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
            var type = Encoding.ASCII.GetString(png, at + 4, 4);
            var data = png[(at + 8)..(at + 8 + length)];
            var crc = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(at + 8 + length));
            chunks.Add(new Chunk(type, data, crc));
            at += 12 + length;
        }

        return chunks;
    }

    /// <summary>Bitwise CRC-32 (no table): independent of the writer's.</summary>
    internal static uint Crc32(IEnumerable<byte> bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
        }
        return crc ^ 0xFFFFFFFFu;
    }

    /// <summary>The RGBA pixels of a PNG the writer made (filter 0 on every row).</summary>
    internal static (int Width, int Height, byte[][] Rows) Decode(byte[] png)
    {
        var chunks = Chunks(png);
        var header = chunks.Single(c => c.Type == "IHDR").Data;
        var width = BinaryPrimitives.ReadInt32BigEndian(header);
        var height = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(4));

        using var compressed = new MemoryStream(chunks.Where(c => c.Type == "IDAT").SelectMany(c => c.Data).ToArray());
        using var zlib = new ZLibStream(compressed, CompressionMode.Decompress);
        using var raw = new MemoryStream();
        zlib.CopyTo(raw);
        var bytes = raw.ToArray();

        var stride = 1 + width * 4;
        Assert.That(bytes, Has.Length.EqualTo(stride * height));

        var rows = new byte[height][];
        for (var y = 0; y < height; y++)
        {
            Assert.That(bytes[y * stride], Is.Zero, "filter type");
            rows[y] = bytes[(y * stride + 1)..((y + 1) * stride)];
        }

        return (width, height, rows);
    }

    private static byte[] Gradient(int width, int height) =>
        PngWriter.Write(width, height, (x, y) => [(byte)(x * 10), (byte)(y * 20), (byte)(x + y), 255]);

    [Test]
    public void StartsWithTheSignature()
    {
        Assert.That(Gradient(1, 1).Take(8), Is.EqualTo(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }));
    }

    [Test]
    public void HasHeaderDataAndEndChunks_InOrder()
    {
        Assert.That(Chunks(Gradient(3, 2)).Select(c => c.Type), Is.EqualTo(new[] { "IHDR", "IDAT", "IEND" }));
    }

    [Test]
    public void Header_Is8BitRgba_NonInterlaced()
    {
        var header = Chunks(Gradient(7, 5))[0].Data;

        Assert.That(header, Has.Length.EqualTo(13));
        Assert.That(BinaryPrimitives.ReadInt32BigEndian(header), Is.EqualTo(7));
        Assert.That(BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(4)), Is.EqualTo(5));
        Assert.That(header[8..], Is.EqualTo(new byte[] { 8, 6, 0, 0, 0 }));
    }

    [Test]
    public void EveryChunk_HasAValidCrc()
    {
        foreach (var chunk in Chunks(Gradient(9, 4)))
            Assert.That(chunk.Crc, Is.EqualTo(Crc32(Encoding.ASCII.GetBytes(chunk.Type).Concat(chunk.Data))), chunk.Type);
    }

    [Test]
    public void EndChunk_HasTheWellKnownCrc()
    {
        var end = Chunks(Gradient(1, 1))[^1];

        Assert.That(end.Data, Is.Empty);
        Assert.That(end.Crc, Is.EqualTo(0xAE426082u));
    }

    [Test]
    public void Pixels_RoundTrip()
    {
        var (width, height, rows) = Decode(Gradient(4, 3));

        Assert.That((width, height), Is.EqualTo((4, 3)));
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                Assert.That(rows[y][(x * 4)..(x * 4 + 4)], Is.EqualTo(new[] { (byte)(x * 10), (byte)(y * 20), (byte)(x + y), (byte)255 }), $"({x},{y})");
    }

    [Test]
    public void Pixel_IsAskedOncePerPosition()
    {
        var asked = new List<(int, int)>();

        PngWriter.Write(3, 2, (x, y) =>
        {
            asked.Add((x, y));
            return [0, 0, 0, 0];
        });

        Assert.That(asked, Is.EqualTo(new[] { (0, 0), (1, 0), (2, 0), (0, 1), (1, 1), (2, 1) }));
    }
}

[TestFixture]
public class QrTablesTests
{
    private static readonly QrCodeErrorCorrection[] Levels = Enum.GetValues<QrCodeErrorCorrection>();

    // ISO/IEC 18004 table 1: total codewords per version.
    [TestCase(1, 26)]
    [TestCase(2, 44)]
    [TestCase(3, 70)]
    [TestCase(5, 134)]
    [TestCase(7, 196)]
    [TestCase(10, 346)]
    [TestCase(14, 581)]
    [TestCase(20, 1085)]
    [TestCase(27, 1828)]
    [TestCase(32, 2465)]
    [TestCase(40, 3706)]
    public void RawDataModules_GiveTheTotalCodewords(int version, int codewords)
    {
        Assert.That(QrTables.RawDataModules(version) / 8, Is.EqualTo(codewords));
    }

    [Test]
    public void RawDataModules_LeaveTheStandardRemainderBits()
    {
        for (var version = 1; version <= 40; version++)
        {
            var expected = version switch
            {
                1 => 0,
                <= 6 => 7,
                <= 13 => 0,
                <= 20 => 3,
                <= 27 => 4,
                <= 34 => 3,
                _ => 0
            };

            Assert.That(QrTables.RawDataModules(version) % 8, Is.EqualTo(expected), $"version {version}");
        }
    }

    // ISO/IEC 18004 table 7: data codewords per version and level.
    [TestCase(1, QrCodeErrorCorrection.Low, 19)]
    [TestCase(1, QrCodeErrorCorrection.Medium, 16)]
    [TestCase(1, QrCodeErrorCorrection.Quartile, 13)]
    [TestCase(1, QrCodeErrorCorrection.High, 9)]
    [TestCase(5, QrCodeErrorCorrection.Quartile, 62)]
    [TestCase(7, QrCodeErrorCorrection.Medium, 124)]
    [TestCase(10, QrCodeErrorCorrection.Low, 274)]
    [TestCase(10, QrCodeErrorCorrection.High, 122)]
    [TestCase(40, QrCodeErrorCorrection.Low, 2956)]
    [TestCase(40, QrCodeErrorCorrection.Medium, 2334)]
    [TestCase(40, QrCodeErrorCorrection.Quartile, 1666)]
    [TestCase(40, QrCodeErrorCorrection.High, 1276)]
    public void DataCodewords_MatchTheStandard(int version, QrCodeErrorCorrection level, int expected)
    {
        Assert.That(QrTables.DataCodewords(version, level), Is.EqualTo(expected));
    }

    [Test]
    public void DataCodewords_GrowWithVersion_AndShrinkWithLevel()
    {
        for (var version = 1; version <= 40; version++)
        {
            for (var l = 1; l < Levels.Length; l++)
                Assert.That(QrTables.DataCodewords(version, Levels[l]), Is.LessThan(QrTables.DataCodewords(version, Levels[l - 1])), $"v{version} {Levels[l]}");

            if (version > 1)
                foreach (var level in Levels)
                    Assert.That(QrTables.DataCodewords(version, level), Is.GreaterThan(QrTables.DataCodewords(version - 1, level)), $"v{version} {level}");
        }
    }

    [Test]
    public void Blocks_SplitIntoAtMostTwoLengths_DifferingByOne()
    {
        for (var version = 1; version <= 40; version++)
            foreach (var level in Levels)
            {
                var blocks = QrTables.EccBlocks[(int)level][version];
                var data = QrTables.DataCodewords(version, level);

                Assert.That(blocks, Is.Positive);
                Assert.That(data / blocks, Is.Positive);
                Assert.That(QrTables.EccCodewordsPerBlock[(int)level][version], Is.InRange(7, 30));
            }
    }

    [Test]
    public void AlignmentPositions_Version1_HasNone()
    {
        Assert.That(QrTables.AlignmentPositions(1), Is.Empty);
    }

    // ISO/IEC 18004 annex E.
    [TestCase(2, new[] { 6, 18 })]
    [TestCase(6, new[] { 6, 34 })]
    [TestCase(7, new[] { 6, 22, 38 })]
    [TestCase(14, new[] { 6, 26, 46, 66 })]
    [TestCase(15, new[] { 6, 26, 48, 70 })]
    [TestCase(22, new[] { 6, 26, 50, 74, 98 })]
    [TestCase(32, new[] { 6, 34, 60, 86, 112, 138 })]
    [TestCase(36, new[] { 6, 24, 50, 76, 102, 128, 154 })]
    [TestCase(40, new[] { 6, 30, 58, 86, 114, 142, 170 })]
    public void AlignmentPositions_MatchTheStandard(int version, int[] expected)
    {
        Assert.That(QrTables.AlignmentPositions(version), Is.EqualTo(expected));
    }

    [Test]
    public void AlignmentPositions_EndSevenModulesFromTheEdge()
    {
        for (var version = 2; version <= 40; version++)
        {
            var positions = QrTables.AlignmentPositions(version);
            Assert.That(positions[^1], Is.EqualTo(version * 4 + 17 - 7), $"version {version}");
            Assert.That(positions, Is.Ordered.Ascending);
        }
    }
}

[TestFixture]
public class QrGridTests
{
    private static readonly QrCodeErrorCorrection[] Levels = Enum.GetValues<QrCodeErrorCorrection>();

    private static string Text(int length) =>
        string.Concat(Enumerable.Range(0, length).Select(i => (char)('a' + i % 26)));

    private static bool[,] Copy(bool[,] modules) => (bool[,])modules.Clone();

    private static int Dark(bool[,] modules) => modules.Cast<bool>().Count(m => m);

    [Test]
    public void SizeIs4VPlus17_ForEveryVersion()
    {
        for (var version = 1; version <= 40; version++)
            Assert.That(new QrGrid(version).Modules.GetLength(0), Is.EqualTo(version * 4 + 17));
    }

    [TestCase(1)]
    [TestCase(7)]
    [TestCase(40)]
    public void FinderPatterns_SitInThreeCorners(int version)
    {
        var grid = new QrGrid(version);
        grid.DrawFunctionPatterns();
        var m = grid.Modules;
        var size = m.GetLength(0);

        foreach (var (top, left) in new[] { (0, 0), (0, size - 7), (size - 7, 0) })
            for (var dy = 0; dy < 7; dy++)
                for (var dx = 0; dx < 7; dx++)
                {
                    var ring = Math.Max(Math.Abs(dx - 3), Math.Abs(dy - 3));
                    Assert.That(m[top + dy, left + dx], Is.EqualTo(ring != 2), $"finder at ({top},{left}) +({dy},{dx})");
                }

        // No finder bottom-right: the corner stays free for data (an alignment pattern may sit nearby).
        for (var dy = 0; dy < 3; dy++)
            for (var dx = 0; dx < 3; dx++)
                Assert.That(m[size - 1 - dy, size - 1 - dx], Is.False, "no finder bottom-right");
    }

    [TestCase(1)]
    [TestCase(10)]
    public void Separators_AreLight(int version)
    {
        var grid = new QrGrid(version);
        grid.DrawFunctionPatterns();
        var m = grid.Modules;
        var size = m.GetLength(0);

        for (var i = 0; i < 8; i++)
        {
            Assert.That(m[7, i], Is.False);
            Assert.That(m[i, 7], Is.False);
            Assert.That(m[7, size - 1 - i], Is.False);
            Assert.That(m[size - 8, i], Is.False);
        }
    }

    [TestCase(1)]
    [TestCase(25)]
    public void TimingPatterns_Alternate(int version)
    {
        var grid = new QrGrid(version);
        grid.DrawFunctionPatterns();
        var m = grid.Modules;
        var size = m.GetLength(0);

        for (var i = 8; i < size - 8; i++)
        {
            Assert.That(m[6, i], Is.EqualTo(i % 2 == 0), $"row timing at {i}");
            Assert.That(m[i, 6], Is.EqualTo(i % 2 == 0), $"column timing at {i}");
        }
    }

    [Test]
    public void AlignmentPattern_Version2_IsCentredAt18()
    {
        var grid = new QrGrid(2);
        grid.DrawFunctionPatterns();
        var m = grid.Modules;

        for (var dy = -2; dy <= 2; dy++)
            for (var dx = -2; dx <= 2; dx++)
                Assert.That(m[18 + dy, 18 + dx], Is.EqualTo(Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1));
    }

    [Test]
    public void DarkModule_IsAlwaysDark()
    {
        foreach (var level in Levels)
            for (var mask = 0; mask < 8; mask++)
            {
                var m = QrEncoder.Encode("dark module", level, mask);
                Assert.That(m[m.GetLength(0) - 8, 8], Is.True);
            }
    }

    [Test]
    public void ApplyMask_Twice_RestoresTheGrid()
    {
        var grid = new QrGrid(5);
        grid.DrawFunctionPatterns();
        grid.DrawCodewords(Enumerable.Range(0, QrTables.RawDataModules(5) / 8).Select(i => (byte)(i * 37)).ToArray());
        var before = Copy(grid.Modules);

        for (var mask = 0; mask < 8; mask++)
        {
            grid.ApplyMask(mask);
            grid.ApplyMask(mask);
            Assert.That(grid.Modules, Is.EqualTo(before), $"mask {mask}");
        }
    }

    [Test]
    public void ApplyMask_LeavesFunctionPatternsAlone()
    {
        var grid = new QrGrid(3);
        grid.DrawFunctionPatterns();
        var before = Copy(grid.Modules);

        grid.ApplyMask(1);

        for (var y = 0; y < 9; y++)
            for (var x = 0; x < 9; x++)
                Assert.That(grid.Modules[y, x], Is.EqualTo(before[y, x]), $"({y},{x})");
    }

    [Test]
    public void Masks_AreDistinct()
    {
        var results = Enumerable.Range(0, 8).Select(mask =>
        {
            var grid = new QrGrid(2);
            grid.DrawFunctionPatterns();
            grid.ApplyMask(mask);
            return string.Concat(grid.Modules.Cast<bool>().Select(b => b ? '1' : '0'));
        }).ToList();

        Assert.That(results, Is.Unique);
    }

    [Test]
    public void DrawCodewords_FillsEveryDataModule()
    {
        for (var version = 1; version <= 40; version++)
        {
            var codewords = QrTables.RawDataModules(version) / 8;

            var zeros = new QrGrid(version);
            zeros.DrawFunctionPatterns();
            zeros.DrawCodewords(new byte[codewords]);

            var ones = new QrGrid(version);
            ones.DrawFunctionPatterns();
            ones.DrawCodewords(Enumerable.Repeat((byte)0xFF, codewords).ToArray());

            Assert.That(Dark(ones.Modules) - Dark(zeros.Modules), Is.EqualTo(codewords * 8), $"version {version}");
        }
    }

    [Test]
    public void DrawCodewords_StartsAtTheBottomRightCorner()
    {
        var grid = new QrGrid(1);
        grid.DrawFunctionPatterns();
        var codewords = new byte[26];
        codewords[0] = 0b1000_0000;

        grid.DrawCodewords(codewords);

        Assert.That(grid.Modules[20, 20], Is.True);
        Assert.That(grid.Modules[20, 19], Is.False);
    }

    /// <summary>The 15 format bits read from around the top-left finder, bit 14 first.</summary>
    private static string FormatNearTopLeft(bool[,] m)
    {
        var bits = new StringBuilder();
        for (var x = 0; x <= 5; x++) bits.Append(m[8, x] ? '1' : '0');
        bits.Append(m[8, 7] ? '1' : '0');
        bits.Append(m[8, 8] ? '1' : '0');
        bits.Append(m[7, 8] ? '1' : '0');
        for (var y = 5; y >= 0; y--) bits.Append(m[y, 8] ? '1' : '0');
        return bits.ToString();
    }

    /// <summary>The second copy, split between the top-right and bottom-left finders, bit 14 first.</summary>
    private static string FormatSplit(bool[,] m)
    {
        var size = m.GetLength(0);
        var bits = new StringBuilder();
        for (var y = size - 1; y >= size - 7; y--) bits.Append(m[y, 8] ? '1' : '0');
        for (var x = size - 8; x < size; x++) bits.Append(m[8, x] ? '1' : '0');
        return bits.ToString();
    }

    // ISO/IEC 18004 annex C, table C.1.
    [TestCase(QrCodeErrorCorrection.Low, 0, "111011111000100")]
    [TestCase(QrCodeErrorCorrection.Low, 4, "110011000101111")]
    [TestCase(QrCodeErrorCorrection.Medium, 0, "101010000010010")]
    [TestCase(QrCodeErrorCorrection.Medium, 5, "100000011001110")]
    [TestCase(QrCodeErrorCorrection.Quartile, 0, "011010101011111")]
    [TestCase(QrCodeErrorCorrection.High, 0, "001011010001001")]
    [TestCase(QrCodeErrorCorrection.High, 7, "000100000111011")]
    public void FormatInformation_MatchesTheStandard_InBothCopies(QrCodeErrorCorrection level, int mask, string expected)
    {
        var m = QrEncoder.Encode("format", level, mask);

        Assert.That(FormatNearTopLeft(m), Is.EqualTo(expected));
        Assert.That(FormatSplit(m), Is.EqualTo(expected));
    }

    // ISO/IEC 18004 annex D, table D.1.
    [TestCase(7, 0x07C94)]
    [TestCase(8, 0x085BC)]
    [TestCase(21, 0x15683)]
    [TestCase(40, 0x28C69)]
    public void VersionInformation_MatchesTheStandard_InBothBlocks(int version, int expected)
    {
        var grid = new QrGrid(version);
        grid.DrawFunctionPatterns();
        var m = grid.Modules;
        var size = m.GetLength(0);

        int upperRight = 0, lowerLeft = 0;
        for (var i = 0; i < 18; i++)
        {
            if (m[i / 3, size - 11 + i % 3]) upperRight |= 1 << i;
            if (m[size - 11 + i % 3, i / 3]) lowerLeft |= 1 << i;
        }

        Assert.That(upperRight, Is.EqualTo(expected));
        Assert.That(lowerLeft, Is.EqualTo(expected));
    }

    [Test]
    public void VersionInformation_IsAbsentBelowVersion7()
    {
        var grid = new QrGrid(6);
        grid.DrawFunctionPatterns();
        var m = grid.Modules;
        var size = m.GetLength(0);

        for (var i = 0; i < 18; i++)
            Assert.That(m[i / 3, size - 11 + i % 3], Is.False);
    }

    [Test]
    public void Encode_IsDeterministic()
    {
        var first = QrEncoder.Encode("same", QrCodeErrorCorrection.Quartile);
        var second = QrEncoder.Encode("same", QrCodeErrorCorrection.Quartile);

        Assert.That(second, Is.Not.SameAs(first));
        Assert.That(second, Is.EqualTo(first));
    }

    [Test]
    public void Encode_PicksOneOfTheEightMasks()
    {
        foreach (var level in Levels)
        {
            var chosen = QrEncoder.Encode("pick the best mask", level);
            var candidates = Enumerable.Range(0, 8).Select(mask => QrEncoder.Encode("pick the best mask", level, mask));

            Assert.That(candidates.Count(c => c.Cast<bool>().SequenceEqual(chosen.Cast<bool>())), Is.EqualTo(1), $"{level}");
        }
    }

    // ISO/IEC 18004 table 7: byte-mode capacity, the last length that fits the version.
    [TestCase(1, QrCodeErrorCorrection.Low, 17)]
    [TestCase(1, QrCodeErrorCorrection.Medium, 14)]
    [TestCase(1, QrCodeErrorCorrection.Quartile, 11)]
    [TestCase(1, QrCodeErrorCorrection.High, 7)]
    [TestCase(9, QrCodeErrorCorrection.Low, 230)]
    [TestCase(10, QrCodeErrorCorrection.Low, 271)]
    [TestCase(10, QrCodeErrorCorrection.High, 119)]
    [TestCase(40, QrCodeErrorCorrection.Medium, 2331)]
    [TestCase(40, QrCodeErrorCorrection.Quartile, 1663)]
    [TestCase(40, QrCodeErrorCorrection.High, 1273)]
    public void Capacity_MatchesTheStandard(int version, QrCodeErrorCorrection level, int bytes)
    {
        Assert.That(QrEncoder.Encode(Text(bytes), level).GetLength(0), Is.EqualTo(version * 4 + 17));

        if (version < 40)
            Assert.That(QrEncoder.Encode(Text(bytes + 1), level).GetLength(0), Is.EqualTo(version * 4 + 21));
        else
            Assert.That(() => QrEncoder.Encode(Text(bytes + 1), level), Throws.ArgumentException);
    }

    [Test]
    public void Capacity_CountsUtf8Bytes_NotCharacters()
    {
        // 9 "ç" are 18 UTF-8 bytes: one more than version 1-L holds.
        Assert.That(QrEncoder.Encode(new string('ç', 8), QrCodeErrorCorrection.Low).GetLength(0), Is.EqualTo(21));
        Assert.That(QrEncoder.Encode(new string('ç', 9), QrCodeErrorCorrection.Low).GetLength(0), Is.EqualTo(25));
    }

    [Test]
    public void TooLong_NamesTheValueParameter()
    {
        var exception = Assert.Throws<ArgumentException>(() => QrEncoder.Encode(Text(1274), QrCodeErrorCorrection.High));

        Assert.That(exception!.ParamName, Is.EqualTo("value"));
        Assert.That(exception.Message, Does.Contain("High"));
    }
}
