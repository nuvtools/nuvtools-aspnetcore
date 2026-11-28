namespace NuvTools.AspNetCore.Blazor.Components.QrCode;

/// <summary>Appends bits most significant first and packs them into bytes.</summary>
internal sealed class BitWriter(int capacityBytes)
{
    private readonly byte[] _bytes = new byte[capacityBytes];

    public int Length { get; private set; }

    /// <summary>Appends the lowest <paramref name="count"/> bits of <paramref name="value"/>.</summary>
    public void Append(int value, int count)
    {
        for (var i = count - 1; i >= 0; i--, Length++)
            if (((value >> i) & 1) != 0) _bytes[Length >> 3] |= (byte)(0x80 >> (Length & 7));
    }

    public byte[] ToArray() => _bytes[..((Length + 7) / 8)];
}
