// SPDX-License-Identifier: Apache-2.0
namespace LEGPortViewer.Core.Models;

/// <summary>Identity of a row: (Protocol, Port, Pid). Used to diff snapshots.</summary>
public readonly record struct PortKey(PortProtocol Protocol, ushort Port, int Pid)
{
    public static PortKey From(in PortEntry e) => new(e.Protocol, e.Port, e.Pid);
}
