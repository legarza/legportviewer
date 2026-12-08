// SPDX-License-Identifier: Apache-2.0
namespace LEGPortViewer.Core.Models;

/// <summary>
/// One socket observed by a scanner. Pure value type: producing a snapshot allocates no objects.
/// </summary>
public readonly record struct PortEntry(
    PortProtocol Protocol,
    ushort Port,
    NetAddress LocalAddress,
    int Pid,
    PortState State);
