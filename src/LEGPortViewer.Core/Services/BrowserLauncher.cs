// SPDX-License-Identifier: Apache-2.0
using System.Diagnostics;

namespace LEGPortViewer.Core.Services;

public static class BrowserLauncher
{
    /// <summary>Opens a URL in the default browser on Windows, macOS and Linux.</summary>
    public static bool TryOpen(string url)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using var _ = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            else
            {
                string opener = OperatingSystem.IsMacOS() ? "open" : "xdg-open";
                using var _ = Process.Start(new ProcessStartInfo(opener, url)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
            }

            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        {
            return false;
        }
    }
}
