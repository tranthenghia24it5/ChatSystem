using System.Buffers.Binary;

namespace ChatSystem.Shared.Protocol;

/// <summary>
/// Dong goi / giai goi frame TCP. Xu ly dinh goi va xe goi bang vong lap doc
/// du so byte (ReadExact) cho ca Header lan Payload.
/// Byte order: Big-Endian (network order) de Client/Server nhat quan.
/// </summary>
public static class PacketHelper
{
    public const int HeaderSize = 6;                       // 2 (cmd) + 4 (length)
    public const int MaxPayloadSize = 16 * 1024 * 1024;    // chan goi tin rac / tan cong cap phat RAM

    /// <summary>Pack: Packet -> byte[] san sang ghi len socket.</summary>
    public static byte[] Pack(Packet packet)
    {
        int len = packet.Payload.Length;
        if (len > MaxPayloadSize)
            throw new InvalidOperationException($"Payload {len} bytes vuot gioi han {MaxPayloadSize}.");

        var buffer = new byte[HeaderSize + len];
        BinaryPrimitives.WriteUInt16BigEndian(buffer.AsSpan(0, 2), packet.Command);
        BinaryPrimitives.WriteInt32BigEndian(buffer.AsSpan(2, 4), len);
        Buffer.BlockCopy(packet.Payload, 0, buffer, HeaderSize, len);
        return buffer;
    }

    /// <summary>
    /// Gui 1 packet. Truyen writeLock (1 SemaphoreSlim cho moi ket noi) neu nhieu
    /// luong co the cung gui, de cac frame khong bi tron lan vao nhau.
    /// </summary>
    public static async Task SendAsync(Stream stream, Packet packet,
        SemaphoreSlim? writeLock = null, CancellationToken ct = default)
    {
        byte[] data = Pack(packet);
        if (writeLock != null) await writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await stream.WriteAsync(data, ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
        }
        finally { writeLock?.Release(); }
    }

    /// <summary>
    /// Doc dung 1 packet hoan chinh tu stream.
    /// Tra ve null neu peer dong ket noi sach se (EOF ngay dau frame).
    /// Nem EndOfStreamException neu ngat giua chung frame, InvalidDataException neu Length sai.
    /// </summary>
    public static async Task<Packet?> ReadFromStreamAsync(Stream stream, CancellationToken ct = default)
    {
        var header = new byte[HeaderSize];
        if (!await ReadExactAsync(stream, header, HeaderSize, eofAllowedAtStart: true, ct).ConfigureAwait(false))
            return null;

        ushort command = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(0, 2));
        int length = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(2, 4));

        if (length < 0 || length > MaxPayloadSize)
            throw new InvalidDataException($"Length khong hop le: {length}. Dong ket noi.");

        if (length == 0) return new Packet(command);

        var payload = new byte[length];
        await ReadExactAsync(stream, payload, length, eofAllowedAtStart: false, ct).ConfigureAwait(false);
        return new Packet(command, payload);
    }

    /// <summary>Lap cho den khi doc du 'count' byte (giai quyet xe goi).</summary>
    private static async Task<bool> ReadExactAsync(Stream stream, byte[] buffer, int count,
        bool eofAllowedAtStart, CancellationToken ct)
    {
        int offset = 0;
        while (offset < count)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(offset, count - offset), ct).ConfigureAwait(false);
            if (n == 0)
            {
                if (offset == 0 && eofAllowedAtStart) return false;
                throw new EndOfStreamException("Ket noi bi ngat giua chung mot goi tin.");
            }
            offset += n;
        }
        return true;
    }
}