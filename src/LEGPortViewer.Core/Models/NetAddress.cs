// SPDX-License-Identifier: Apache-2.0
using System.Buffers.Binary;
using System.Net;

namespace LEGPortViewer.Core.Models;

/// <summary>
/// Allocation-free IP address value. Holds the address as a big-endian 128-bit number
/// (IPv4 addresses occupy the low 32 bits). Text is produced only on demand.
/// </summary>
public readonly record struct NetAddress(UInt128 Value, bool IsV6)
{
    public static NetAddress FromV4(uint hostOrderValue) => new(hostOrderValue, false);

    public static NetAddress FromV6(ReadOnlySpan<byte> sixteenBytes) =>
        new(BinaryPrimitives.ReadUInt128BigEndian(sixteenBytes), true);

    public bool IsAny => Value == UInt128.Zero;

    public bool IsLoopback => IsV6 ? Value == UInt128.One : ((uint)Value >> 24) == 127;

    /// <summary>Formats the address. Allocates; call only when creating a new view item.</summary>
    public override string ToString()
    {
        if (!IsV6)
        {
            Span<byte> b4 = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(b4, (uint)Value);
            return new IPAddress(b4).ToString();
        }

        Span<byte> b16 = stackalloc byte[16];
        BinaryPrimitives.WriteUInt128BigEndian(b16, Value);
        return new IPAddress(b16).ToString();
    }
}
