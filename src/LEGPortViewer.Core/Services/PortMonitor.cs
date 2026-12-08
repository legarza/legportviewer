// SPDX-License-Identifier: Apache-2.0
using LEGPortViewer.Core.Models;
using LEGPortViewer.Core.Scanning;

namespace LEGPortViewer.Core.Services;

/// <summary>
/// Polls an <see cref="IPortScanner"/> on a <see cref="PeriodicTimer"/>. Both snapshot lists are reused
/// across cycles; the snapshot passed to subscribers is only valid during the callback.
/// </summary>
public sealed class PortMonitor : IDisposable
{
    private readonly IPortScanner _scanner;
    private readonly List<PortEntry> _snapshot = new(512);
    private readonly TimeSpan _interval;
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private volatile bool _paused;
    private bool _disposed;

    public PortMonitor(IPortScanner scanner, TimeSpan interval)
    {
        _scanner = scanner;
        _interval = interval;
    }

    /// <summary>
    /// Invoked on a thread-pool thread after each scan and awaited before the next scan can start.
    /// The list is reused between scans and must not be retained after the returned task completes.
    /// </summary>
    public Func<IReadOnlyList<PortEntry>, Task>? SnapshotReady { get; set; }

    public bool IsPaused
    {
        get => _paused;
        set => _paused = value;
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_loop is not null)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _loop = Task.Run(() => RunAsync(_cts.Token));
    }

    /// <summary>Scans once, outside the timer cadence (used by Refresh).</summary>
    public async Task ScanNowAsync(CancellationToken ct = default)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await ScanOnceAsync(ct).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // monitor shut down while a manual refresh was in flight
        }
    }

    private async Task RunAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(_interval);
        try
        {
            await ScanOnceAsync(ct).ConfigureAwait(false);
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                if (!_paused)
                {
                    await ScanOnceAsync(ct).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // normal shutdown
        }
        finally
        {
            ReleaseResources();
        }
    }

    private void ReleaseResources()
    {
        _gate.Dispose();
        _scanner.Dispose();
        _snapshot.Clear();
        _snapshot.TrimExcess();
        SnapshotReady = null;
    }

    private readonly SemaphoreSlim _gate = new(1, 1);

    private async Task ScanOnceAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await _scanner.ScanAsync(_snapshot, ct).ConfigureAwait(false);
            Func<IReadOnlyList<PortEntry>, Task>? handler = SnapshotReady;
            if (handler is not null)
            {
                await handler(_snapshot).ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Cancels the loop without blocking the caller (the UI thread may be needed by an in-flight handler).
    /// The loop releases the scanner and the timer when it exits.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_cts is null)
        {
            ReleaseResources();
            return;
        }

        _cts.Cancel();
        _loop!.ContinueWith(static (_, state) => ((CancellationTokenSource)state!).Dispose(), _cts,
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }
}
