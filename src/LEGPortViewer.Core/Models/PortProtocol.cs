// SPDX-License-Identifier: Apache-2.0
namespace LEGPortViewer.Core.Models;

/// <summary>Transport protocol of a socket.</summary>
public enum PortProtocol : byte
{
    Tcp = 0,
    Udp = 1,
}
