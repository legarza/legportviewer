// SPDX-License-Identifier: Apache-2.0
using System.Diagnostics;
using LEGPortViewer.Core.Models;

namespace LEGPortViewer.Core.Services;

/// <summary>Resolves PID to process name with a cache; the cache is pruned to live PIDs every cycle.</summary>
public sealed class ProcessNameResolver : IDisposable
{
    private readonly Dictionary<int, string> _cache = new();
    private readonly HashSet<int> _live = new();
    private readonly List<int> _stale = new();

    public string Resolve(int pid)
    {
        if (pid <= 0)
        {
            return "-";
        }

        _live.Add(pid);
        if (_cache.TryGetValue(pid, out string? name))
        {
            return name;
        }

        name = Lookup(pid);
        _cache[pid] = name;
        return name;
    }

    /// <summary>Drops cache entries for PIDs not resolved since the last call.</summary>
    public void EndCycle()
    {
        _stale.Clear();
        foreach (int pid in _cache.Keys)
        {
            if (!_live.Contains(pid))
            {
                _stale.Add(pid);
            }
        }

        foreach (int pid in _stale)
        {
            _cache.Remove(pid);
        }

        _live.Clear();
    }

    public void Clear()
    {
        _cache.Clear();
        _live.Clear();
        _stale.Clear();
        _stale.TrimExcess();
    }

    private static string Lookup(int pid)
    {
        try
        {
            if (OperatingSystem.IsLinux())
            {
                string path = "/proc/" + pid.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/comm";
                return File.ReadAllText(path).Trim();
            }

            string? native = null;
            if (OperatingSystem.IsMacOS())
            {
                native = NativeProcessNames.MacName(pid);
            }
            else if (OperatingSystem.IsWindows())
            {
                native = NativeProcessNames.WindowsName(pid);
            }

            if (native is not null)
            {
                return native;
            }

            using Process p = Process.GetProcessById(pid);
            return p.ProcessName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return pid == 4 && OperatingSystem.IsWindows() ? "System" : "(unknown)";
        }
    }

    public void Dispose() => Clear();
}
