// SPDX-License-Identifier: Apache-2.0
namespace LEGPortViewer.Core.Scanning;

public static class PortScannerFactory
{
    public static IPortScanner Create()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsPortScanner();
        }

        if (OperatingSystem.IsMacOS())
        {
            return new MacLibprocScanner();
        }

        if (OperatingSystem.IsLinux())
        {
            return new LinuxPortScanner();
        }

        throw new PlatformNotSupportedException("LEGPortViewer supports Windows, macOS and Linux.");
    }
}
