// SPDX-License-Identifier: Apache-2.0
using System.IO.Enumeration;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Unicode;
using LEGPortViewer.Core.Models;
using LEGPortViewer.Core.Text;

namespace LEGPortViewer.Core.Scanning;

/// <summary>
/// Linux scanner. Re-reads long-lived handles on /proc/net/{tcp,tcp6,udp,udp6} (seek to 0) through one
/// reusable char buffer and parses spans in place. The inode to PID table is rebuilt only when a socket
/// shows up whose owner is not known yet.
/// </summary>
public sealed partial class LinuxPortScanner : IPortScanner
{
    private static readonly (string Path, PortProtocol Protocol, bool V6)[] Sources =
    [
        ("/proc/net/tcp", PortProtocol.Tcp, false),
        ("/proc/net/tcp6", PortProtocol.Tcp, true),
        ("/proc/net/udp", PortProtocol.Udp, false),
        ("/proc/net/udp6", PortProtocol.Udp, true),
    ];

    private readonly ProcFile?[] _files = new ProcFile?[Sources.Length];
    private readonly ChunkedLineReader _lines = new();
    private readonly List<ProcNetRow> _rows = new(256);
    private readonly Dictionary<long, int> _inodeToPid = new(256);
    private readonly HashSet<long> _unresolvable = new();
    private readonly HashSet<long> _seen = new();
    private bool _disposed;

    public ValueTask ScanAsync(List<PortEntry> results, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        results.Clear();
        _rows.Clear();

        for (int i = 0; i < Sources.Length; i++)
        {
            ReadSource(i);
        }

        bool needRebuild = false;
        _seen.Clear();
        foreach (ProcNetRow row in _rows)
        {
            if (row.Inode == 0)
            {
                continue;
            }

            _seen.Add(row.Inode);
            if (!_inodeToPid.ContainsKey(row.Inode) && !_unresolvable.Contains(row.Inode))
            {
                needRebuild = true;
            }
        }

        if (needRebuild)
        {
            RebuildInodeMap();
        }

        foreach (ProcNetRow row in _rows)
        {
            int pid = row.Inode != 0 && _inodeToPid.TryGetValue(row.Inode, out int p) ? p : 0;
            results.Add(row.Entry with { Pid = pid });
        }

        return ValueTask.CompletedTask;
    }

    private void ReadSource(int index)
    {
        var (path, protocol, v6) = Sources[index];
        try
        {
            ProcFile? file = _files[index] ??= ProcFile.TryOpen(path);
            if (file is null)
            {
                return; // e.g. IPv6 disabled
            }

            file.Rewind();
            LinuxProcNetParser.ParseAll(file.Reader, _lines, protocol, v6, _rows);
        }
        catch (IOException)
        {
            _files[index]?.Dispose();
            _files[index] = null;
        }
        catch (UnauthorizedAccessException)
        {
            _files[index]?.Dispose();
            _files[index] = null;
        }
    }

    private void RebuildInodeMap()
    {
        _inodeToPid.Clear();
        _unresolvable.Clear();

        var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = 0 };
        var pids = new FileSystemEnumerable<int>("/proc", static (ref FileSystemEntry e) => ParseNumber(e.FileName), options)
        {
            ShouldIncludePredicate = static (ref FileSystemEntry e) => e.IsDirectory && e.FileName.Length > 0 && char.IsAsciiDigit(e.FileName[0]),
        };

        Span<byte> path = stackalloc byte[64];
        Span<byte> target = stackalloc byte[64];
        string fdDir = string.Empty;
        foreach (int pid in pids)
        {
            if (pid <= 0)
            {
                continue;
            }

            fdDir = "/proc/" + pid.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/fd";
            var fds = new FileSystemEnumerable<int>(fdDir, static (ref FileSystemEntry e) => ParseNumber(e.FileName), options);
            foreach (int fd in fds)
            {
                if (fd < 0 || !Utf8.TryWrite(path, $"/proc/{pid}/fd/{fd}\0", out _))
                {
                    continue;
                }

                nint n = ReadLink(path, target, (nuint)target.Length);
                if (n > 0 && TryParseSocketInode(target[..(int)n], out long inode))
                {
                    _inodeToPid.TryAdd(inode, pid);
                }
            }
        }

        foreach (long inode in _seen)
        {
            if (!_inodeToPid.ContainsKey(inode))
            {
                _unresolvable.Add(inode);
            }
        }
    }

    /// <summary>Parses "socket:[12345]" bytes.</summary>
    internal static bool TryParseSocketInode(ReadOnlySpan<byte> link, out long inode)
    {
        inode = 0;
        ReadOnlySpan<byte> prefix = "socket:["u8;
        if (!link.StartsWith(prefix) || link[^1] != (byte)']')
        {
            return false;
        }

        return System.Buffers.Text.Utf8Parser.TryParse(link[prefix.Length..^1], out inode, out int consumed) &&
               consumed == link.Length - prefix.Length - 1;
    }

    private static int ParseNumber(ReadOnlySpan<char> name) =>
        int.TryParse(name, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int v) ? v : -1;

    [LibraryImport("libc", EntryPoint = "readlink")]
    private static partial nint ReadLink(ReadOnlySpan<byte> path, Span<byte> buffer, nuint size);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (ProcFile? f in _files)
        {
            f?.Dispose();
        }

        _lines.Dispose();
        _rows.Clear();
        _inodeToPid.Clear();
    }

    private sealed class ProcFile : IDisposable
    {
        private readonly FileStream _stream;
        public StreamReader Reader { get; }

        private ProcFile(FileStream stream)
        {
            _stream = stream;
            Reader = new StreamReader(stream, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);
        }

        public static ProcFile? TryOpen(string path)
        {
            try
            {
                return new ProcFile(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, bufferSize: 1));
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
        }

        public void Rewind()
        {
            Reader.DiscardBufferedData();
            _stream.Seek(0, SeekOrigin.Begin);
        }

        public void Dispose()
        {
            Reader.Dispose();
            _stream.Dispose();
        }
    }
}
