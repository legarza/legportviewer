// SPDX-License-Identifier: Apache-2.0
namespace LEGPortViewer.Core.Models;

/// <summary>Normalized socket state across operating systems.</summary>
public enum PortState : byte
{
    None = 0,
    Listen,
    Established,
    SynSent,
    SynReceived,
    FinWait1,
    FinWait2,
    CloseWait,
    Closing,
    LastAck,
    TimeWait,
    Closed,
}

/// <summary>Display helpers for <see cref="PortState"/>. Returns interned constants only.</summary>
public static class PortStateText
{
    public static string ToDisplay(this PortState state) => state switch
    {
        PortState.Listen => "LISTEN",
        PortState.Established => "ESTABLISHED",
        PortState.SynSent => "SYN_SENT",
        PortState.SynReceived => "SYN_RECV",
        PortState.FinWait1 => "FIN_WAIT1",
        PortState.FinWait2 => "FIN_WAIT2",
        PortState.CloseWait => "CLOSE_WAIT",
        PortState.Closing => "CLOSING",
        PortState.LastAck => "LAST_ACK",
        PortState.TimeWait => "TIME_WAIT",
        PortState.Closed => "CLOSED",
        _ => "-",
    };
}
