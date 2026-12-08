// SPDX-License-Identifier: Apache-2.0
using System.Globalization;
using System.Net;
using LEGPortViewer.Core.Models;
using LEGPortViewer.Core.Text;

namespace LEGPortViewer.Core.Scanning;

/// <summary>
/// Parses `lsof -F` field output (one field per line, first char is the field id):
/// p=pid, f=fd (starts a new record), P=protocol, n=name, TST=TCP state.
/// </summary>
internal sealed class MacLsofParser
{
    private int _pid;
    private bool _inRecord;
    private PortProtocol _protocol;
    private bool _protocolKnown;
    private NetAddress _address;
    private ushort _port;
    private bool _nameKnown;
    private PortState _state;

    public void Feed(ReadOnlySpan<char> line, List<PortEntry> results)
    {
        if (line.Length < 2)
        {
            return;
        }

        ReadOnlySpan<char> value = line[1..];
        switch (line[0])
        {
            case 'p':
                Flush(results);
                _inRecord = false;
                _pid = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int pid) ? pid : 0;
                break;
            case 'f':
                Flush(results);
                _inRecord = true;
                _protocolKnown = false;
                _nameKnown = false;
                _state = PortState.None;
                break;
            case 'P':
                if (value.Equals("TCP", StringComparison.Ordinal)) { _protocol = PortProtocol.Tcp; _protocolKnown = true; }
                else if (value.Equals("UDP", StringComparison.Ordinal)) { _protocol = PortProtocol.Udp; _protocolKnown = true; }
                break;
            case 'n':
                _nameKnown = TryParseName(value, out _address, out _port);
                break;
            case 'T':
                if (value.StartsWith("ST=", StringComparison.Ordinal))
                {
                    _state = MapState(value[3..]);
                }

                break;
        }
    }

    public void Complete(List<PortEntry> results) => Flush(results);

    private void Flush(List<PortEntry> results)
    {
        if (_inRecord && _protocolKnown && _nameKnown && _state != PortState.TimeWait)
        {
            results.Add(new PortEntry(_protocol, _port, _address, _pid, _state));
        }

        _inRecord = false;
    }

    /// <summary>Parses "*:3000", "127.0.0.1:5432->10.0.0.2:5000", "[::1]:8080".</summary>
    internal static bool TryParseName(ReadOnlySpan<char> name, out NetAddress address, out ushort port)
    {
        address = default;
        port = 0;
        int arrow = name.IndexOf("->", StringComparison.Ordinal);
        ReadOnlySpan<char> local = arrow >= 0 ? name[..arrow] : name;
        int colon = local.LastIndexOf(':');
        if (colon < 0 || !ushort.TryParse(local[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out port))
        {
            return false; // also rejects "*:*" (UDP without a bound port)
        }

        ReadOnlySpan<char> host = local[..colon];
        if (host.Equals("*", StringComparison.Ordinal))
        {
            address = NetAddress.FromV4(0);
            return true;
        }

        if (host.Length >= 2 && host[0] == '[' && host[^1] == ']')
        {
            host = host[1..^1];
        }

        int pct = host.IndexOf('%');
        if (pct >= 0)
        {
            host = host[..pct];
        }

        if (!IPAddress.TryParse(host, out IPAddress? ip))
        {
            return false;
        }

        Span<byte> bytes = stackalloc byte[16];
        if (!ip.TryWriteBytes(bytes, out int written))
        {
            return false;
        }

        address = written == 4
            ? NetAddress.FromV4(System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes))
            : NetAddress.FromV6(bytes);
        return true;
    }

    private static PortState MapState(ReadOnlySpan<char> s)
    {
        if (s.Equals("LISTEN", StringComparison.Ordinal)) return PortState.Listen;
        if (s.Equals("ESTABLISHED", StringComparison.Ordinal)) return PortState.Established;
        if (s.Equals("SYN_SENT", StringComparison.Ordinal)) return PortState.SynSent;
        if (s.Equals("SYN_RCVD", StringComparison.Ordinal)) return PortState.SynReceived;
        if (s.Equals("FIN_WAIT_1", StringComparison.Ordinal)) return PortState.FinWait1;
        if (s.Equals("FIN_WAIT_2", StringComparison.Ordinal)) return PortState.FinWait2;
        if (s.Equals("CLOSE_WAIT", StringComparison.Ordinal)) return PortState.CloseWait;
        if (s.Equals("CLOSING", StringComparison.Ordinal)) return PortState.Closing;
        if (s.Equals("LAST_ACK", StringComparison.Ordinal)) return PortState.LastAck;
        if (s.Equals("TIME_WAIT", StringComparison.Ordinal)) return PortState.TimeWait;
        if (s.Equals("CLOSED", StringComparison.Ordinal)) return PortState.Closed;
        return PortState.None;
    }

    public static async ValueTask ParseAsync(TextReader reader, ChunkedLineReader lines, List<PortEntry> results, CancellationToken ct)
    {
        lines.Reset();
        var parser = new MacLsofParser();
        while (await lines.ReadLineAsync(reader, ct).ConfigureAwait(false))
        {
            parser.Feed(lines.Current, results);
        }

        parser.Complete(results);
    }
}
