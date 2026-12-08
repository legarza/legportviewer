// SPDX-License-Identifier: Apache-2.0
using System.ComponentModel;
using System.Diagnostics;

namespace LEGPortViewer.Core.Services;

/// <summary>Outcome of a kill attempt.</summary>
public enum KillResult
{
    Success,
    AccessDenied,
    NotFound,
    Failed,
}

public static class ProcessKiller
{
    /// <summary>Kills a process by PID, mapping OS errors to <see cref="KillResult"/>.</summary>
    public static KillResult Kill(int pid, out string message)
    {
        try
        {
            using Process p = Process.GetProcessById(pid);
            p.Kill(entireProcessTree: false);
            message = "Process terminated.";
            return KillResult.Success;
        }
        catch (UnauthorizedAccessException)
        {
            message = "Access denied. Run LEGPortViewer with elevated privileges to end this process.";
            return KillResult.AccessDenied;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 5)
        {
            message = "Access denied. Run LEGPortViewer with elevated privileges to end this process.";
            return KillResult.AccessDenied;
        }
        catch (ArgumentException)
        {
            message = "The process no longer exists.";
            return KillResult.NotFound;
        }
        catch (InvalidOperationException)
        {
            message = "The process has already exited.";
            return KillResult.NotFound;
        }
        catch (Exception ex) when (ex is Win32Exception or NotSupportedException)
        {
            message = ex.Message;
            return KillResult.Failed;
        }
    }
}
